using System;
using System.Collections.Generic;
using System.IO;
using FogDroplet_imageProcessing.Helpers;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;
using OpenCvSharp;

namespace FogDroplet_imageProcessing.Imaging
{
    public class OpenCvDropletDetector : IDropletDetector
    {
        public DropletDetectionResult Detect(
    string imagePath,
    PreprocessOptions preOptions,
    DetectOptions detectOptions)
        {
            var result = new DropletDetectionResult();

            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            {
                result.IsSuccess = false;
                result.Message = "图像文件不存在：" + (imagePath ?? "(空)");
                return result;
            }

            if (detectOptions == null) detectOptions = new DetectOptions();
            if (preOptions == null) preOptions = new PreprocessOptions();

            try
            {
                using (var src = Cv2.ImRead(imagePath, ImreadModes.Color))
                {
                    if (src == null || src.Empty()) throw new Exception("OpenCV 无法读取图像");

                    using (var gray = new Mat())
                    {
                        if (src.Channels() == 3) Cv2.CvtColor(src, gray, ColorConversionCodes.BGR2GRAY);
                        else src.CopyTo(gray);

                        if (preOptions.EnableDenoise)
                        {
                            var denoised = new Mat();
                            Cv2.GaussianBlur(gray, denoised, new Size(3, 3), 0);
                            denoised.CopyTo(gray);
                            denoised.Dispose();
                        }

                        if (preOptions.EnableEnhance)
                        {
                            using (var clahe = Cv2.CreateCLAHE(2.0, new Size(8, 8)))
                            {
                                var enhanced = new Mat();
                                clahe.Apply(gray, enhanced);
                                enhanced.CopyTo(gray);
                                enhanced.Dispose();
                            }
                        }

                        using (var binary = new Mat())
                        {
                            var threshType = detectOptions.ForegroundIsDark
                                ? (ThresholdTypes.BinaryInv | ThresholdTypes.Otsu)
                                : (ThresholdTypes.Binary | ThresholdTypes.Otsu);
                            double threshVal = Cv2.Threshold(gray, binary, 0, 255, threshType);
                            result.ThresholdValue = threshVal;

                            // 强制切断边缘连通（涂黑最外圈）
                            Cv2.Rectangle(binary, new Rect(0, 0, binary.Cols, binary.Rows), new Scalar(0), 2);

                            Mat finalBinary = new Mat();

                            // ================= 核心：优化版分水岭 =================
                            using (var dist = new Mat())
                            {
                                Cv2.DistanceTransform(binary, dist, DistanceTypes.L2, DistanceTransformMasks.Mask5);

                                // 1. 寻找局部的中心点（峰值），而不是全局一刀切
                                // 用膨胀后的图与原图做差，保留局部最高点，这样连极小的雾滴也能保留自己的中心
                                using (var dilated = new Mat())
                                using (var localMax = new Mat())
                                {
                                    var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
                                    Cv2.Dilate(dist, dilated, kernel);

                                    // 比较，如果膨胀后等于自己，说明是局部最大值（中心点）
                                    Cv2.Compare(dist, dilated, localMax, CmpTypes.EQ);

                                    // 只有距离大于 1.0 的才算中心点（排除纯噪点）
                                    using (var validDist = new Mat())
                                    {
                                        Cv2.Threshold(dist, validDist, 1.0, 255, ThresholdTypes.Binary);
                                        validDist.ConvertTo(validDist, MatType.CV_8U);
                                        Cv2.BitwiseAnd(localMax, validDist, localMax);
                                    }

                                    localMax.ConvertTo(localMax, MatType.CV_8U, 255);

                                    using (var sureBg = new Mat())
                                    using (var unknown = new Mat())
                                    using (var markers = new Mat())
                                    using (var colorForWs = new Mat())
                                    {
                                        // 背景稍微膨胀一点（不要太大，否则吃掉小雾滴）
                                        using (var bgKernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3)))
                                        {
                                            Cv2.Dilate(binary, sureBg, bgKernel, iterations: 1);
                                        }

                                        Cv2.Subtract(sureBg, localMax, unknown);

                                        Cv2.ConnectedComponents(localMax, markers);
                                        markers.ConvertTo(markers, MatType.CV_32S);

                                        // 背景设为 1，未知区域设为 0
                                        Cv2.Add(markers, new Scalar(1), markers);
                                        markers.SetTo(new Scalar(0), unknown);

                                        Cv2.CvtColor(binary, colorForWs, ColorConversionCodes.GRAY2BGR);
                                        Cv2.Watershed(colorForWs, markers);

                                        // 提取分水岭结果（> 1 的是雾滴，1 是背景，-1 是边界）
                                        Cv2.Compare(markers, new Scalar(1), finalBinary, CmpTypes.GT);
                                        finalBinary.ConvertTo(finalBinary, MatType.CV_8U, 255);
                                    }
                                }
                            }
                            // =========================================================

                            Cv2.FindContours(
                                finalBinary,
                                out Point[][] contours,
                                out _,
                                RetrievalModes.External,
                                ContourApproximationModes.ApproxSimple);

                            var droplets = new List<Droplet>();
                            using (var labeled = src.Clone())
                            {
                                int nextId = 0;

                                foreach (var contour in contours)
                                {
                                    double area = Cv2.ContourArea(contour);

                                    // 【关键】小雾滴能不能留下来，全靠这一行。如果界面传进来的最小面积是 10，2x2的小点就没了
                                    if (area < detectOptions.MinAreaPx) continue;
                                    if (detectOptions.MaxAreaPx > 0 && area > detectOptions.MaxAreaPx) continue;

                                    // 对于小雾滴，长宽比/圆度算出来往往非常奇怪，所以把阈值降到 0.15，网开一面
                                    double perimeter = Cv2.ArcLength(contour, true);
                                    double circularity = perimeter > 0 ? (4 * Math.PI * area) / (perimeter * perimeter) : 0;
                                    if (circularity < 0.15) continue;

                                    var moments = Cv2.Moments(contour);
                                    double cx = moments.M00 > 0 ? moments.M10 / moments.M00 : 0;
                                    double cy = moments.M00 > 0 ? moments.M01 / moments.M00 : 0;
                                    double diameterPx = Math.Sqrt(4.0 * area / Math.PI);

                                    nextId++;
                                    droplets.Add(new Droplet
                                    {
                                        Id = nextId,
                                        CenterX = cx,
                                        CenterY = cy,
                                        AreaPx = area,
                                        DiameterPx = diameterPx,
                                        DiameterUm = 0
                                    });

                                    var rect = Cv2.BoundingRect(contour);
                                    Cv2.Rectangle(labeled, rect, new Scalar(0, 0, 255), 1);
                                    Cv2.PutText(labeled, nextId.ToString(),
                                        new Point(rect.X, Math.Max(rect.Y - 2, 10)),
                                        HersheyFonts.HersheySimplex, 0.3, new Scalar(0, 255, 0), 1);
                                }

                                result.IsSuccess = true;
                                result.Droplets = droplets;
                                result.LabeledPreview = MatConverter.ToBitmapSource(labeled);
                                result.BinaryPreview = MatConverter.ToBitmapSource(finalBinary);
                                result.Message = string.Format("识别完成：{0} 个雾滴，Otsu 阈值 {1:F1}", droplets.Count, threshVal);
                            }

                            finalBinary.Dispose();
                        }
                    }
                }
                return result;
            }
            catch (Exception ex)
            {
                result.IsSuccess = false;
                result.Message = "识别失败：" + ex.Message;
                return result;
            }
        }
    }
}