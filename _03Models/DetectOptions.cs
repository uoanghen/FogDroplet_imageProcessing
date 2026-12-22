namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 雾滴识别参数
    /// </summary>
    public class DetectOptions
    {
        /// <summary>
        /// 最小面积（像素²），小于它的当作噪点丢弃
        /// </summary>
        public double MinAreaPx { get; set; } = 10;

        /// <summary>
        /// 最大面积（像素²），0 表示不限制
        /// </summary>
        public double MaxAreaPx { get; set; } = 0;

        /// <summary>
        /// 前景是否是暗的（纸带扫描常见：亮背景、暗雾滴）
        /// true = 暗雾滴；false = 亮雾滴
        /// </summary>
        public bool ForegroundIsDark { get; set; } = true;

        /// <summary>
        /// 是否启用形态学开闭运算去噪
        /// </summary>
        public bool EnableMorphology { get; set; } = true;

        /// <summary>
        /// 形态学核大小
        /// </summary>
        public int MorphKernelSize { get; set; } = 3;
    }
}