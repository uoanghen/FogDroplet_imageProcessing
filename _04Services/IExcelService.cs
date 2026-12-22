using System.Collections.Generic;
using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Services
{
    public interface IExcelService
    {
        void ExportNewResults(string filePath, List<AnalysisResult> results);
        List<OldExcelRecord> ImportOldResults(string filePath);
        List<AnalysisResult> ImportNewResults(string filePath); 
    }
}