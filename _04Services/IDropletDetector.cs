using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Services
{
    /// <summary>
    /// 雾滴识别服务
    /// </summary>
    public interface IDropletDetector
    {
        DropletDetectionResult Detect(
            string imagePath,
            PreprocessOptions preOptions,
            DetectOptions detectOptions);
    }
}