using System;
using System.Collections.Generic;

namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 单张图像的处理结果，对应需求文档第 7 节数据字典
    /// </summary>
    public class AnalysisResult
    {
        /// <summary>
        /// 唯一匹配键
        /// </summary>
        public DateTime Time { get; set; }

        /// <summary>
        /// 来自旧 Excel，展示用，不参与对比
        /// </summary>
        public string TimeSpan { get; set; }

        /// <summary>
        /// 位置（cm），来自旧 Excel，展示用，不参与对比
        /// </summary>
        public double? Position { get; set; }

        /// <summary>
        /// 覆盖率（%）
        /// </summary>
        public double Coverage { get; set; }

        /// <summary>
        /// 沉积面积（cm²）
        /// </summary>
        public double DepositArea { get; set; }

        /// <summary>
        /// 采样面积（cm²），默认 1.75
        /// </summary>
        public double SamplingArea { get; set; } = 1.75;

        /// <summary>
        /// 雾滴密度（个/cm²）
        /// </summary>
        public double Density { get; set; }

        /// <summary>
        /// 雾滴个数（个）
        /// </summary>
        public int DropletCount { get; set; }

        /// <summary>
        /// DV10（μm）
        /// </summary>
        public double Dv10 { get; set; }

        /// <summary>
        /// DV50（μm）
        /// </summary>
        public double Dv50 { get; set; }

        /// <summary>
        /// DV90（μm）
        /// </summary>
        public double Dv90 { get; set; }

        /// <summary>
        /// 总体积
        /// </summary>
        public double Volume { get; set; }

        /// <summary>
        /// 对比结论：旧结果正确 / 旧结果错误 / 存疑，需人工复核 / 未对比
        /// </summary>
        public string Conclusion { get; set; } = "未对比";

        /// <summary>
        /// 处理状态：未处理 / 处理成功 / 处理失败 / 标定异常
        /// </summary>
        public string Status { get; set; } = "未处理";

        /// <summary>
        /// 失败原因
        /// </summary>
        public string ErrorMessage { get; set; }

        //让对比数据里能存下每个点的坐标
        public List<Droplet> Droplets { get; set; } = new List<Droplet>();
    }
}