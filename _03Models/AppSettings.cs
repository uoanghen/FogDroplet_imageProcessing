namespace FogDroplet_imageProcessing.Models
{
    public class AppSettings
    {
        // 取样区物理尺寸（mm）
        public double SamplingWidthMm { get; set; } = 7.0;
        public double SamplingHeightMm { get; set; } = 25.0;

        // 差异阈值（%）
        public double CoverageThreshold { get; set; } = 10.0;
        public double DepositAreaThreshold { get; set; } = 10.0;
        public double DensityThreshold { get; set; } = 15.0;
        public double DropletCountThreshold { get; set; } = 15.0;
        public double Dv10Threshold { get; set; } = 15.0;
        public double Dv50Threshold { get; set; } = 10.0;
        public double Dv90Threshold { get; set; } = 15.0;

        // Volume 公式与旧系统存在差异，默认不参与判错；需要参与时把阈值改小并设置 EnableVolumeComparison = true
        public double VolumeThreshold { get; set; } = 9999.0;
        public bool EnableVolumeComparison { get; set; } = false;

        // 预处理/识别历史参数（保留兼容）
        public bool PreGrayscale { get; set; } = true;
        public bool PreDenoise { get; set; } = true;
        public bool PreEnhance { get; set; } = true;
        public double DetectMinArea { get; set; } = 10;
        public bool DetectForegroundIsDark { get; set; } = true;
    }
}