using System;
using System.Collections.Generic;
using FogDroplet_imageProcessing.Helpers;
using FogDroplet_imageProcessing.Models;
using OpenCvSharp;

namespace FogDroplet_imageProcessing.Imaging
{
    public class RealWspDetector
    {
        private const double SpreadFactorM = 0.877;
        private const double SpreadFactorN = 1.0428;

        public DropletDetectionResult Detect(
            byte[] imageBytes,
            bool autoCrop,
            double umPerPx,
            bool generatePreviews = true)
        {
            var result = new DropletDetectionResult();

            if (imageBytes == null || imageBytes.Length == 0)
            {
                result.IsSuccess = false;
                result.Message = "图像数据为空";
                return result;
            }

            try
            {
                using (var src = Mat.FromImageData(imageBytes, ImreadModes.Color))
                {
                    if (src == null || src.Empty())
                        throw new Exception("无法解析图像数据");

                    double actualUmPerPx = umPerPx > 0 ? umPerPx : 7000.0 / src.Width;

                    result.RawWidth = src.Width;
                    result.UsedUmPerPx = actualUmPerPx;

                    int topOffset = 0;
                    using (var cropped = autoCrop ? AutoCropBlackBorders(src, out topOffset) : src.Clone())
                    {
                        result.CroppedHeight = cropped.Rows;

                        Mat[] channels = cropped.Split();
                        try
                        {
                            using (var mask = new Mat())
                            using (var binary = new Mat())
                            {
                                Cv2.Subtract(channels[2], channels[1], mask);

                                Cv2.AdaptiveThreshold(
                                    mask, binary, 255,
                                    AdaptiveThresholdTypes.GaussianC,
                                    ThresholdTypes.Binary, 11, -5);

                                using (var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3)))
                                {
                                    Cv2.MorphologyEx(binary, binary, MorphTypes.Close, kernel);
                                }

                                using (var labels = new Mat())
                                using (var stats = new Mat())
                                using (var centroids = new Mat())
                                {
                                    int count = Cv2.ConnectedComponentsWithStats(binary, labels, stats, centroids);

                                    var droplets = new List<Droplet>();
                                    double pixelAreaUm2 = actualUmPerPx * actualUmPerPx;
                                    int id = 0;

                                    Mat labeled = null;
                                    try
                                    {
                                        if (generatePreviews)
                                            labeled = cropped.Clone();

                                        for (int i = 1; i < count; i++)
                                        {
                                            int areaPx = stats.At<int>(i, (int)ConnectedComponentsTypes.Area);
                                            if (areaPx < 3) continue;

                                            double areaUm2 = areaPx * pixelAreaUm2;
                                            double diameterUm = Math.Sqrt(4 * areaUm2 / Math.PI);
                                            double correctedDiameter = Math.Pow(diameterUm, SpreadFactorM) * SpreadFactorN;

                                            if (correctedDiameter > 1000 || correctedDiameter < 5) continue;

                                            double cx = centroids.At<double>(i, 0);
                                            double cy = centroids.At<double>(i, 1);

                                            id++;
                                            droplets.Add(new Droplet
                                            {
                                                Id = id,
                                                CenterX = cx,
                                                CenterY = cy + topOffset,
                                                AreaPx = areaPx,
                                                DiameterPx = Math.Sqrt(4 * areaPx / Math.PI),
                                                DiameterUm = correctedDiameter
                                            });

                                            if (generatePreviews && labeled != null)
                                            {
                                                Cv2.Circle(labeled, (int)cx, (int)cy, 2, new Scalar(0, 255, 0), -1);
                                            }
                                        }

                                        result.IsSuccess = true;
                                        result.Droplets = droplets;

                                        if (generatePreviews)
                                        {
                                            result.BinaryPreview = MatConverter.ToBitmapSource(binary);
                                            result.LabeledPreview = MatConverter.ToBitmapSource(labeled);
                                        }

                                        result.Message = $"真实图识别完成：{droplets.Count} 个雾滴";
                                    }
                                    finally
                                    {
                                        if (labeled != null)
                                            labeled.Dispose();
                                    }
                                }
                            }
                        }
                        finally
                        {
                            foreach (var ch in channels)
                            {
                                if (ch != null)
                                    ch.Dispose();
                            }
                        }
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                result.IsSuccess = false;
                result.Message = "真实算法识别失败：" + ex.Message;
                return result;
            }
        }

        private Mat AutoCropBlackBorders(Mat mat, out int topOffset, int threshold = 30)
        {
            using (var gray = mat.CvtColor(ColorConversionCodes.BGR2GRAY))
            {
                int top = 0;
                for (int row = 0; row < gray.Rows; row++)
                {
                    using (var rowMat = gray.Row(row))
                    {
                        if (Cv2.Mean(rowMat).Val0 > threshold)
                        {
                            top = row;
                            break;
                        }
                    }
                }

                int bottom = gray.Rows - 1;
                for (int row = gray.Rows - 1; row >= 0; row--)
                {
                    using (var rowMat = gray.Row(row))
                    {
                        if (Cv2.Mean(rowMat).Val0 > threshold)
                        {
                            bottom = row;
                            break;
                        }
                    }
                }

                top = Math.Max(0, top) + 5;
                int height = bottom - top - 5;

                if (height <= 10)
                {
                    topOffset = 0;
                    return mat.Clone();
                }

                topOffset = top;
                return new Mat(mat, new Rect(0, top, mat.Width, height));
            }
        }
    }
}