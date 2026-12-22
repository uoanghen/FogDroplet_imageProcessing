using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 雾滴识别结果
    /// </summary>
    public class DropletDetectionResult
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; }

        /// <summary>
        /// 识别到的雾滴列表
        /// </summary>
        public List<Droplet> Droplets { get; set; } = new List<Droplet>();

        /// <summary>
        /// 标注后的预览图（原图上画轮廓和编号）
        /// </summary>
        public BitmapSource LabeledPreview { get; set; }

        /// <summary>
        /// 二值化预览图
        /// </summary>
        public BitmapSource BinaryPreview { get; set; }

        /// <summary>
        /// Otsu 自动阈值
        /// </summary>
        public double ThresholdValue { get; set; }

        /// <summary>
        /// 裁剪黑边后的实际高度（像素）
        /// </summary>
        public int CroppedHeight { get; set; }

        /// <summary>
        /// 原图宽度（像素）
        /// </summary>
        public int RawWidth { get; set; }

        /// <summary>
        /// 本次识别实际采用的像素标定值（μm/px）
        /// </summary>
        public double UsedUmPerPx { get; set; }
    }
}