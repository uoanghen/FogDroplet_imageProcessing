using System;
using System.Collections.Generic;
using System.Linq;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;

namespace FogDroplet_imageProcessing.Metrics
{
    public class DropletMetricsService : IMetricsService
    {
        public AnalysisResult Calculate(List<Droplet> droplets, CalibrationResult calibration)
        {
            var res = new AnalysisResult();
            if (calibration == null || !calibration.IsSuccess || droplets == null)
                return res;

            // 1. 转换每个雾滴的直径和面积
            double umPerPx = calibration.UmPerPixel;
            double pxAreaToCm2 = (umPerPx * umPerPx) / 100000000.0; // 1 cm² = 1e8 μm²

            foreach (var d in droplets)
            {
                if (d.DiameterUm == 0) // 如果没被真实算法修正过，才去乘
                {
                    d.DiameterUm = d.DiameterPx * umPerPx;
                }
            }

            // 2. 基础指标
            res.DropletCount = droplets.Count;
            res.SamplingArea = calibration.SamplingAreaCm2;

            // 沉积面积（cm²）= 所有像素面积之和 * 每像素面积
            res.DepositArea = droplets.Sum(d => d.AreaPx) * pxAreaToCm2;

            // 覆盖率（%）
            res.Coverage = res.SamplingArea > 0 ? (res.DepositArea / res.SamplingArea) * 100.0 : 0;

            // 雾滴密度（个/cm²）
            res.Density = res.SamplingArea > 0 ? res.DropletCount / res.SamplingArea : 0;

            // 3. 体积计算与分布 (DV10, DV50, DV90)
            if (droplets.Count > 0)
            {
                // 按直径从小到大排序
                var sorted = droplets.OrderBy(d => d.DiameterUm).ToList();

                // 计算每个雾滴的体积 (按照球体近似 V = (PI/6) * D^3)
                // 这里单位是 μm³
                var volumes = sorted.Select(d => (Math.PI / 6.0) * Math.Pow(d.DiameterUm, 3)).ToList();
                double totalVolume = volumes.Sum();

                res.Volume = totalVolume;

                res.Dv10 = CalculatePercentile(sorted, volumes, totalVolume, 0.10);
                res.Dv50 = CalculatePercentile(sorted, volumes, totalVolume, 0.50);
                res.Dv90 = CalculatePercentile(sorted, volumes, totalVolume, 0.90);
            }

            res.Status = "处理成功";
            return res;
        }

        /// <summary>
        /// 计算体积累积百分位对应的直径
        /// </summary>
        private double CalculatePercentile(List<Droplet> sortedDroplets, List<double> volumes, double totalVol, double targetPercent)
        {
            if (totalVol <= 0) return 0;
            double targetVol = totalVol * targetPercent;
            double accum = 0;

            for (int i = 0; i < sortedDroplets.Count; i++)
            {
                accum += volumes[i];
                if (accum >= targetVol)
                    return sortedDroplets[i].DiameterUm;
            }
            return sortedDroplets.Last().DiameterUm;
        }
    }
}