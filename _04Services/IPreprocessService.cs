using System.Windows.Media.Imaging;
using FogDroplet_imageProcessing.Models;
using OpenCvSharp;

namespace FogDroplet_imageProcessing.Services
{
    /// <summary>
    /// 预处理结果
    /// </summary>
    public class PreprocessResult
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; }

        /// <summary>
        /// 预处理后的 OpenCV Mat，后续识别会用
        /// </summary>
        public Mat ProcessedMat { get; set; }

        /// <summary>
        /// 预处理后的预览图
        /// </summary>
        public BitmapSource Preview { get; set; }

        public int Width { get; set; }
        public int Height { get; set; }
    }

    /// <summary>
    /// 图像预处理服务
    /// </summary>
    public interface IPreprocessService
    {
        PreprocessResult Preprocess(string imagePath, PreprocessOptions options);
    }
}