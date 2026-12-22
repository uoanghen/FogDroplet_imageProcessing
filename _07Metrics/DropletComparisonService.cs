using System;
using System.Collections.Generic;
using System.Linq;
using FogDroplet_imageProcessing.Configs;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;

namespace FogDroplet_imageProcessing.Metrics
{
    public class DropletComparisonService : IComparisonService
    {
        public List<AnalysisResult> Compare(
            List<AnalysisResult> newResults,
            List<OldExcelRecord> oldResults)
        {
            if (newResults == null) return newResults;
            if (oldResults == null) return newResults;

            var settings = ConfigManager.Load();

            // 必须保留毫秒：真实切片间隔约 0.19 秒，同一秒内有多张图
            var oldDict = new Dictionary<DateTime, OldExcelRecord>();
            foreach (var old in oldResults)
            {
                if (old.Time == DateTime.MinValue) continue;
                DateTime key = TrimToMillisecond(old.Time);
                if (!oldDict.ContainsKey(key))
                    oldDict[key] = old;
            }

            foreach (var newRes in newResults)
            {
                if (newRes.Time == DateTime.MinValue)
                {
                    newRes.Conclusion = "无旧数据";
                    continue;
                }

                DateTime newKey = TrimToMillisecond(newRes.Time);

                if (!oldDict.TryGetValue(newKey, out var oldRes))
                {
                    newRes.Conclusion = "无旧数据";
                    continue;
                }

                // 带出旧数据的展示字段
                if (string.IsNullOrEmpty(newRes.TimeSpan))
                    newRes.TimeSpan = oldRes.TimeSpan;
                if (!newRes.Position.HasValue)
                    newRes.Position = oldRes.Position;

                int failCount = 0;

                if (oldRes.Coverage.HasValue &&
                    IsDiffExceeded(newRes.Coverage, oldRes.Coverage.Value, settings.CoverageThreshold))
                    failCount++;

                if (oldRes.DepositArea.HasValue &&
                    IsDiffExceeded(newRes.DepositArea, oldRes.DepositArea.Value, settings.DepositAreaThreshold))
                    failCount++;

                if (oldRes.Density.HasValue &&
                    IsDiffExceeded(newRes.Density, oldRes.Density.Value, settings.DensityThreshold))
                    failCount++;

                if (oldRes.DropletCount.HasValue &&
                    IsDiffExceeded(newRes.DropletCount, oldRes.DropletCount.Value, settings.DropletCountThreshold))
                    failCount++;

                if (oldRes.Dv10.HasValue &&
                    IsDiffExceeded(newRes.Dv10, oldRes.Dv10.Value, settings.Dv10Threshold))
                    failCount++;

                if (oldRes.Dv50.HasValue &&
                    IsDiffExceeded(newRes.Dv50, oldRes.Dv50.Value, settings.Dv50Threshold))
                    failCount++;

                if (oldRes.Dv90.HasValue &&
                    IsDiffExceeded(newRes.Dv90, oldRes.Dv90.Value, settings.Dv90Threshold))
                    failCount++;

                // Volume 默认不参与判错，避免旧库公式不同导致全错
                if (settings.EnableVolumeComparison &&
                    oldRes.Volume.HasValue &&
                    IsDiffExceeded(newRes.Volume, oldRes.Volume.Value, settings.VolumeThreshold))
                    failCount++;

                if (failCount == 0)
                    newRes.Conclusion = "旧结果正确";
                else if (failCount == 1)
                    newRes.Conclusion = "存疑，需人工复核";
                else
                    newRes.Conclusion = "旧结果错误";
            }

            return newResults;
        }

        private static DateTime TrimToMillisecond(DateTime dt)
        {
            return new DateTime(
                dt.Year, dt.Month, dt.Day,
                dt.Hour, dt.Minute, dt.Second,
                dt.Millisecond);
        }

        private static bool IsDiffExceeded(double newVal, double oldVal, double thresholdPercent)
        {
            if (double.IsNaN(newVal) || double.IsInfinity(newVal)) return true;

            if (Math.Abs(oldVal) < 1e-9)
                return Math.Abs(newVal) > 1e-9;

            double diffPercent = Math.Abs(newVal - oldVal) / Math.Abs(oldVal) * 100.0;
            return diffPercent > thresholdPercent;
        }
    }
}