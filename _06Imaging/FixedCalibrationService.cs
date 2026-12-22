using System;
using System.IO;
using System.Windows.Media.Imaging;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;


/// <summary>
/// 需求文档里“图像宽度对应 7mm、图像高度对应 25mm”，所以图像理想比例是 高 : 宽 ≈ 25 : 7 ≈ 3.57（竖图）。
/// 如果你拿真实图像测试时比例不是这个，会显示“标定异常”，那是正确的——它正在告诉你“这张图的拍摄条件不符合 25×7 的取样区”。
/// 等有真实纸带扫描图时再验证
/// 
namespace FogDroplet_imageProcessing.Imaging
{
    /// <summary>
    /// 固定系数像素标定：
    /// 取样区实际尺寸 7 mm × 25 mm（宽度方向 7mm，高度方向 25mm）
    /// 每像素微米数 = 7 × 1000 / 图像宽度（px）
    ///              = 25 × 1000 / 图像高度（px）
    /// 两向应一致，差异超过阈值视为标定异常
    /// </summary>
    public class FixedCalibrationService : ICalibrationService
    {
        /// <summary>
        /// 图像宽度方向对应的实际尺寸（mm）
        /// </summary>
        public const double SamplingWidthMm = 7.0;

        /// <summary>
        /// 图像高度方向对应的实际尺寸（mm）
        /// </summary>
        public const double SamplingHeightMm = 25.0;

        /// <summary>
        /// 两种方式差异阈值（%），超过则标记标定异常
        /// </summary>
        private const double AbnormalThresholdPercent = 5.0;

        public CalibrationResult Calibrate(string imagePath)
        {
            var result = new CalibrationResult();

            if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
            {
                result.IsSuccess = false;
                result.Message = "图像文件不存在：" + (imagePath ?? "(空)");
                return result;
            }

            int width, height;
            try
            {
                // 只读图像头，不解码全部像素
                using (var stream = File.OpenRead(imagePath))
                {
                    var decoder = BitmapDecoder.Create(
                        stream,
                        BitmapCreateOptions.DelayCreation,
                        BitmapCacheOption.None);
                    width = decoder.Frames[0].PixelWidth;
                    height = decoder.Frames[0].PixelHeight;
                }
            }
            catch (Exception ex)
            {
                result.IsSuccess = false;
                result.Message = "读取图像尺寸失败：" + ex.Message;
                return result;
            }

            result.ImageWidth = width;
            result.ImageHeight = height;

            if (width <= 0 || height <= 0)
            {
                result.IsSuccess = false;
                result.Message = "图像尺寸非法：" + width + "×" + height;
                return result;
            }

            // 两种方式
            result.UmPerPixelByWidth = SamplingWidthMm * 1000.0 / width;
            result.UmPerPixelByHeight = SamplingHeightMm * 1000.0 / height;

            double avg = (result.UmPerPixelByWidth + result.UmPerPixelByHeight) / 2.0;
            double diffPercent = Math.Abs(result.UmPerPixelByWidth - result.UmPerPixelByHeight) / avg * 100.0;

            result.UmPerPixel = avg;
            result.DifferencePercent = diffPercent;

            // 实际覆盖物理尺寸
            result.WidthMm = width * result.UmPerPixel / 1000.0;
            result.HeightMm = height * result.UmPerPixel / 1000.0;

            // 采样面积（cm²）
            result.SamplingAreaCm2 = result.WidthMm * result.HeightMm / 100.0;

            result.IsSuccess = true;

            if (diffPercent > AbnormalThresholdPercent)
            {
                result.IsAbnormal = true;
                result.Message = string.Format(
                    "标定异常：宽度方向 {0:F4} μm/px，高度方向 {1:F4} μm/px，差异 {2:F2}%（阈值 {3}%）",
                    result.UmPerPixelByWidth, result.UmPerPixelByHeight,
                    diffPercent, AbnormalThresholdPercent);
            }
            else
            {
                result.Message = string.Format(
                    "标定成功：{0:F4} μm/px，采样面积 {1:F4} cm²",
                    result.UmPerPixel, result.SamplingAreaCm2);
            }

            return result;
        }
    }
}