using System.Collections.Generic;
using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Services
{
    public interface IComparisonService
    {
        List<AnalysisResult> Compare(List<AnalysisResult> newResults, List<OldExcelRecord> oldResults);
    }
}