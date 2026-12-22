using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Services
{
    /// <summary>
    /// 像素标定服务
    /// </summary>
    public interface ICalibrationService
    {
        /// <summary>
        /// 对指定图像做固定系数标定
        /// </summary>
        CalibrationResult Calibrate(string imagePath);
    }
}