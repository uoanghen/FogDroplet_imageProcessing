using System;
using System.IO;
using FogDroplet_imageProcessing.Helpers;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;
using OpenCvSharp;

namespace FogDroplet_imageProcessing.Imaging
{
    /// <summary>
    /// 基于 OpenCV 的图像预处理：灰度化、去噪、增强
    /// </summary>
    public class OpenCvPreprocessService : IPreprocessService
    {
        public PreprocessResult Preprocess(string imagePath, PreprocessOptions options)
        {
            var result = new PreprocessResult();

            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            {
                result.IsSuccess = false;
                result.Message = "图像文件不存在：" + (imagePath ?? "(空)");
                return result;
            }

            if (options == null)
                options = new PreprocessOptions();

            Mat mat = null;
            try
            {
                mat = Cv2.ImRead(imagePath, ImreadModes.Color);
                if (mat == null || mat.Empty())
                {
                    result.IsSuccess = false;
                    result.Message = "OpenCV 无法读取图像（可能是格式不支持）";
                    return result;
                }

                // 1. 灰度化
                if (options.EnableGrayscale && mat.Channels() == 3)
                {
                    var gray = new Mat();
                    Cv2.CvtColor(mat, gray, ColorConversionCodes.BGR2GRAY);
                    mat.Dispose();
                    mat = gray;
                }

                // 2. 去噪
                if (options.EnableDenoise)
                {
                    var denoised = new Mat();
                    Cv2.GaussianBlur(mat, denoised, new Size(3, 3), 0);
                    mat.Dispose();
                    mat = denoised;
                }

                // 3. 增强（CLAHE，只对灰度图）
                bool enhanced = false;
                if (options.EnableEnhance)
                {
                    if (mat.Channels() == 1)
                    {
                        var clahe = Cv2.CreateCLAHE(2.0, new Size(8, 8));
                        var dst = new Mat();
                        clahe.Apply(mat, dst);
                        mat.Dispose();
                        mat = dst;
                        enhanced = true;
                    }
                }

                result.IsSuccess = true;
                result.ProcessedMat = mat;
                result.Width = mat.Cols;
                result.Height = mat.Rows;
                result.Preview = MatConverter.ToBitmapSource(mat);
                result.Message = BuildMessage(options, enhanced);
                return result;
            }
            catch (Exception ex)
            {
                if (mat != null)
                {
                    try { mat.Dispose(); } catch { }
                }
                result.IsSuccess = false;
                result.Message = "预处理失败：" + ex.Message;
                return result;
            }
        }

        private static string BuildMessage(PreprocessOptions options, bool enhanced)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (options.EnableGrayscale) parts.Add("灰度化");
            if (options.EnableDenoise) parts.Add("高斯去噪");
            if (options.EnableEnhance)
                parts.Add(enhanced ? "CLAHE 增强" : "增强跳过（非灰度图）");

            if (parts.Count == 0)
                return "未应用任何预处理";

            return "已应用：" + string.Join(" + ", parts);
        }
    }
}