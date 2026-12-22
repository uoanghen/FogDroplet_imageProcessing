using System.Windows.Media.Imaging;

namespace FogDroplet_imageProcessing.Services
{
    /// <summary>
    /// 图像加载服务
    /// </summary>
    public interface IImageLoadService
    {
        /// <summary>
        /// 加载图像
        /// </summary>
        /// <param name="path">图像绝对路径</param>
        /// <param name="decodePixelWidth">缩放宽（0 表示原尺寸）</param>
        BitmapImage LoadImage(string path, int decodePixelWidth = 0);

        /// <summary>
        /// 加载缩略图
        /// </summary>
        BitmapImage LoadThumbnail(string path, int width = 80);

        /// <summary>
        /// 升级图像加载服务
        /// </summary>
        BitmapImage LoadImageFromBytes(byte[] bytes);
    }
}