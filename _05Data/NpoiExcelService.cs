using System;
using System.Collections.Generic;
using System.IO;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;
using NPOI.XSSF.UserModel;

namespace FogDroplet_imageProcessing.Data
{
    public class NpoiExcelService : IExcelService
    {
        public void ExportNewResults(string filePath, List<AnalysisResult> results)
        {
            var workbook = new XSSFWorkbook();
            var sheet = workbook.CreateSheet("雾滴分析结果");

            // 表头（严格按照需求文档）
            var headerRow = sheet.CreateRow(0);
            string[] headers = {
                "Time", "TimeSpan", "位置（cm）", "覆盖率（%）", "沉积面积（cm²）",
                "采样面积（cm²）", "雾滴密度（个/cm²）", "雾滴个数（个）",
                "DV10（μm）", "DV50（μm）", "DV90（μm）", "Volume", "对比结论"
            };

            for (int i = 0; i < headers.Length; i++)
            {
                headerRow.CreateCell(i).SetCellValue(headers[i]);
            }

            // 填数据
            int rowIndex = 1;
            foreach (var res in results)
            {
                var row = sheet.CreateRow(rowIndex++);
                row.CreateCell(0).SetCellValue(res.Time.ToString("yyyy-MM-dd HH:mm:ss"));
                row.CreateCell(1).SetCellValue(res.TimeSpan ?? "");
                row.CreateCell(2).SetCellValue(res.Position.HasValue ? res.Position.Value : 0);
                row.CreateCell(3).SetCellValue(res.Coverage);
                row.CreateCell(4).SetCellValue(res.DepositArea);
                row.CreateCell(5).SetCellValue(res.SamplingArea);
                row.CreateCell(6).SetCellValue(res.Density);
                row.CreateCell(7).SetCellValue(res.DropletCount);
                row.CreateCell(8).SetCellValue(res.Dv10);
                row.CreateCell(9).SetCellValue(res.Dv50);
                row.CreateCell(10).SetCellValue(res.Dv90);
                row.CreateCell(11).SetCellValue(res.Volume);
                row.CreateCell(12).SetCellValue(res.Conclusion ?? "未对比");
            }

            using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                workbook.Write(fs);
            }
        }
        public List<OldExcelRecord> ImportOldResults(string filePath)
        {
            var list = new List<OldExcelRecord>();
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
            {
                var workbook = new XSSFWorkbook(fs);
                var sheet = workbook.GetSheetAt(0);

                // 假设第一行是表头，从第二行开始读
                for (int i = 1; i <= sheet.LastRowNum; i++)
                {
                    var row = sheet.GetRow(i);
                    if (row == null) continue;

                    var record = new OldExcelRecord();

                    // 读取 Time (如果格式不对，这里可能会抛出异常或解析失败)
                    var timeCell = row.GetCell(0);
                    if (timeCell != null)
                    {
                        if (timeCell.CellType == NPOI.SS.UserModel.CellType.Numeric)
                        {
                            // DateCellValue 是 DateTime? 类型，需要判断是否有值再取 Value
                            if (timeCell.DateCellValue.HasValue)
                            {
                                record.Time = timeCell.DateCellValue.Value;
                            }
                        }
                        else
                        {
                            // 如果是文本格式，尝试解析，解析失败默认是 DateTime.MinValue
                            DateTime.TryParse(timeCell.StringCellValue, out DateTime parsedTime);
                            record.Time = parsedTime;
                        }

                        record.TimeSpan = row.GetCell(1)?.ToString() ?? "";

                        // 读取数值列，做个非空判断
                        record.Position = GetCellDouble(row, 2);
                        record.Coverage = GetCellDouble(row, 3);
                        record.DepositArea = GetCellDouble(row, 4);
                        record.SamplingArea = GetCellDouble(row, 5);
                        record.Density = GetCellDouble(row, 6);

                        var countCell = row.GetCell(7);
                        if (countCell != null && double.TryParse(countCell.ToString(), out double cnt))
                            record.DropletCount = (int)cnt;

                        record.Dv10 = GetCellDouble(row, 8);
                        record.Dv50 = GetCellDouble(row, 9);
                        record.Dv90 = GetCellDouble(row, 10);
                        record.Volume = GetCellDouble(row, 11);

                        if (record.Time != DateTime.MinValue) // 过滤无效行
                            list.Add(record);
                    }
                }
                return list;
            }
        }
        public List<AnalysisResult> ImportNewResults(string filePath)
        {
            var list = new List<AnalysisResult>();
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
            {
                var workbook = new XSSFWorkbook(fs);
                var sheet = workbook.GetSheetAt(0);

                for (int i = 1; i <= sheet.LastRowNum; i++)
                {
                    var row = sheet.GetRow(i);
                    if (row == null) continue;

                    var res = new AnalysisResult();

                    // 按导出时的列顺序读取
                    var timeCell = row.GetCell(0);
                    if (timeCell != null)
                    {
                        if (timeCell.CellType == NPOI.SS.UserModel.CellType.Numeric && timeCell.DateCellValue.HasValue)
                        {
                            res.Time = timeCell.DateCellValue.Value;
                        }
                        else
                        {
                            // 先解析到局部变量，再赋值
                            DateTime.TryParse(timeCell.StringCellValue, out DateTime parsedTime);
                            res.Time = parsedTime;
                        }
                    }

                    res.TimeSpan = row.GetCell(1)?.ToString() ?? "";
                    res.Position = GetCellDouble(row, 2);
                    res.Coverage = GetCellDouble(row, 3) ?? 0;
                    res.DepositArea = GetCellDouble(row, 4) ?? 0;
                    res.SamplingArea = GetCellDouble(row, 5) ?? 0;
                    res.Density = GetCellDouble(row, 6) ?? 0;
                    res.DropletCount = (int)(GetCellDouble(row, 7) ?? 0);
                    res.Dv10 = GetCellDouble(row, 8) ?? 0;
                    res.Dv50 = GetCellDouble(row, 9) ?? 0;
                    res.Dv90 = GetCellDouble(row, 10) ?? 0;
                    res.Volume = GetCellDouble(row, 11) ?? 0;
                    res.Conclusion = row.GetCell(12)?.ToString() ?? "未对比";

                    if (res.Time != DateTime.MinValue)
                        list.Add(res);
                }
            }
            return list;
        }

        private double? GetCellDouble(NPOI.SS.UserModel.IRow row, int colIndex)
        {
            var cell = row.GetCell(colIndex);
            if (cell == null) return null;

            // 1. 如果是纯数字类型，直接取
            if (cell.CellType == NPOI.SS.UserModel.CellType.Numeric)
            {
                return cell.NumericCellValue;
            }

            // 2. 如果是文本类型，清洗掉 % 和 各种单位再解析
            string raw = cell.ToString().Trim();
            if (string.IsNullOrEmpty(raw)) return null;

            // 去除百分号、常见单位、空格
            raw = raw.Replace("%", "")
                     .Replace("cm²", "")
                     .Replace("cm2", "")
                     .Replace("μm", "")
                     .Replace("um", "")
                     .Replace("个", "")
                     .Replace("/cm²", "")
                     .Trim();

            if (double.TryParse(raw, out double val)) return val;
            return null;
        }
    }
}