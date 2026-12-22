using System;

namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 旧系统 Excel 中的一行结果
    /// </summary>
    public class OldExcelRecord
    {
        /// <summary>
        /// 唯一匹配键
        /// </summary>
        public DateTime Time { get; set; }

        /// <summary>
        /// 时间跨度，展示用，不参与对比
        /// </summary>
        public string TimeSpan { get; set; }

        /// <summary>
        /// 位置（cm），展示用，不参与对比
        /// </summary>
        public double? Position { get; set; }

        /// <summary>
        /// 覆盖率（%）
        /// </summary>
        public double? Coverage { get; set; }

        /// <summary>
        /// 沉积面积（mm²）
        /// </summary>
        public double? DepositArea { get; set; }

        /// <summary>
        /// 采样面积（mm²）
        /// </summary>
        public double? SamplingArea { get; set; }

        /// <summary>
        /// 雾滴密度（个/cm²）
        /// </summary>
        public double? Density { get; set; }

        /// <summary>
        /// 雾滴个数（个）
        /// </summary>
        public int? DropletCount { get; set; }

        /// <summary>
        /// DV10（μm）
        /// </summary>
        public double? Dv10 { get; set; }

        /// <summary>
        /// DV50（μm）
        /// </summary>
        public double? Dv50 { get; set; }

        /// <summary>
        /// DV90（μm）
        /// </summary>
        public double? Dv90 { get; set; }

        /// <summary>
        /// 总体积
        /// </summary>
        public double? Volume { get; set; }
    }
}