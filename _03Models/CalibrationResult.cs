namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 像素标定结果
    /// </summary>
    public class CalibrationResult
    {
        /// <summary>
        /// 是否标定成功（能读到图像尺寸就算成功）
        /// </summary>
        public bool IsSuccess { get; set; }

        /// <summary>
        /// 是否标定异常（两种方式差异过大）
        /// </summary>
        public bool IsAbnormal { get; set; }

        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }

        /// <summary>
        /// 按 7mm 边（图像宽度）算出的每像素微米数
        /// </summary>
        public double UmPerPixelByWidth { get; set; }

        /// <summary>
        /// 按 25mm 边（图像高度）算出的每像素微米数
        /// </summary>
        public double UmPerPixelByHeight { get; set; }

        /// <summary>
        /// 最终采用的每像素微米数（两向平均）
        /// </summary>
        public double UmPerPixel { get; set; }

        /// <summary>
        /// 两种方式差异百分比
        /// </summary>
        public double DifferencePercent { get; set; }

        /// <summary>
        /// 实际覆盖物理宽度（mm）
        /// </summary>
        public double WidthMm { get; set; }

        /// <summary>
        /// 实际覆盖物理高度（mm）
        /// </summary>
        public double HeightMm { get; set; }

        /// <summary>
        /// 采样面积（cm²）
        /// </summary>
        public double SamplingAreaCm2 { get; set; }

        /// <summary>
        /// 说明信息
        /// </summary>
        public string Message { get; set; }
    }
}