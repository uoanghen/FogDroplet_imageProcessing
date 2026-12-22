using System.Collections.Generic;
using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Services
{
    public interface IMetricsService
    {
        /// <summary>
        /// 计算单张图的所有指标
        /// </summary>
        AnalysisResult Calculate(List<Droplet> droplets, CalibrationResult calibration);
    }
}