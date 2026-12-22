namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 图像预处理参数
    /// </summary>
    public class PreprocessOptions
    {
        /// <summary>
        /// 灰度化
        /// </summary>
        public bool EnableGrayscale { get; set; } = true;

        /// <summary>
        /// 去噪（高斯模糊）
        /// </summary>
        public bool EnableDenoise { get; set; } = true;

        /// <summary>
        /// 增强（CLAHE，只对灰度图有效）
        /// </summary>
        public bool EnableEnhance { get; set; } = true;
    }
}