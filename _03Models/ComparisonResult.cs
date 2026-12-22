using System;

namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 新旧结果对比的一行
    /// </summary>
    public class ComparisonResult
    {
        public DateTime Time { get; set; }

        public string TimeSpan { get; set; }

        public double? Position { get; set; }

        /// <summary>
        /// 覆盖率 - 旧值
        /// </summary>
        public double? OldCoverage { get; set; }

        /// <summary>
        /// 覆盖率 - 新值
        /// </summary>
        public double? NewCoverage { get; set; }

        /// <summary>
        /// 覆盖率 - 相对差（%）
        /// </summary>
        public double? CoverageDiffPercent { get; set; }

        public double? OldDepositArea { get; set; }
        public double? NewDepositArea { get; set; }
        public double? DepositAreaDiffPercent { get; set; }

        public double? OldDensity { get; set; }
        public double? NewDensity { get; set; }
        public double? DensityDiffPercent { get; set; }

        public int? OldDropletCount { get; set; }
        public int? NewDropletCount { get; set; }
        public double? DropletCountDiffPercent { get; set; }

        public double? OldDv10 { get; set; }
        public double? NewDv10 { get; set; }
        public double? Dv10DiffPercent { get; set; }

        public double? OldDv50 { get; set; }
        public double? NewDv50 { get; set; }
        public double? Dv50DiffPercent { get; set; }

        public double? OldDv90 { get; set; }
        public double? NewDv90 { get; set; }
        public double? Dv90DiffPercent { get; set; }

        public double? OldVolume { get; set; }
        public double? NewVolume { get; set; }
        public double? VolumeDiffPercent { get; set; }

        /// <summary>
        /// 校验结论：旧结果正确 / 旧结果错误 / 存疑，需人工复核
        /// </summary>
        public string Conclusion { get; set; }
    }
}