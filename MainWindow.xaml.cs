using FogDroplet_imageProcessing.Data;
using FogDroplet_imageProcessing.Imaging;
using FogDroplet_imageProcessing.Metrics;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace FogDroplet_imageProcessing
{
    public partial class MainWindow : Window
    {
        private readonly SqliteDatabaseService _databaseService = new SqliteDatabaseService();
        private readonly IImageLoadService _imageLoadService = new ImageLoadService();
        private readonly ILogService _logService = new NLogService();
        private readonly IMetricsService _metricsService = new DropletMetricsService();
        private readonly IExcelService _excelService = new NpoiExcelService();
        private readonly RealWspDetector _realDetector = new RealWspDetector();
        private readonly DropletComparisonService _comparisonService = new DropletComparisonService();

        private List<ImageRecord> _allRecords = new List<ImageRecord>();
        private List<AnalysisResult> _batchResults = new List<AnalysisResult>();

        private DropletDetectionResult _currentDetection;
        private CalibrationResult _currentCalibration;
        private AnalysisResult _currentAnalysisResult;

        private WspOverviewData _overviewData;
        private double _chartOffsetCm = 0;
        private double _chartSpanCm = 5000;
        private bool _updatingScroll = false;

        private ImageRecord _lastSelectedRecord;
        private Point _lastMousePos;
        private bool _isPreviewDragging;

        private bool _isBusy = false;

        public MainWindow()
        {
            InitializeComponent();
            ResetChartState("请生成全局图表");
        }

        private void SetBusy(bool busy, string message)
        {
            _isBusy = busy;
            this.IsEnabled = !busy;
            txtProgress.Text = busy ? message : "就绪";
        }

        // ================= 打开数据库 =================
        private void btnOpenDb_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            var dialog = new OpenFileDialog
            {
                Filter = "数据库文件|*.db;*.prj;*.sqlite|所有文件|*.*"
            };

            if (dialog.ShowDialog() != true) return;

            try
            {
                if (_lastSelectedRecord != null)
                {
                    _lastSelectedRecord.ImageBytes = null;
                    _lastSelectedRecord = null;
                }

                _databaseService.Open(dialog.FileName);

                if (!_databaseService.IsRealWspDatabase())
                {
                    _databaseService.Close();
                    MessageBox.Show("该数据库不是真实水敏纸数据库（缺少 ScannedImage 或 DepositionParameters 表）。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                txtDbPath.Text = dialog.FileName;

                _allRecords = _databaseService.ReadRealWspRecords();
                _batchResults.Clear();

                txtFilter.Text = "";
                txtFilterInfo.Text = "";
                txtSelectedInfo.Text = "已选 0 条";

                ClearPreview();
                ResetChartState("请点击“生成全局图表”");
                ApplyFilter();

                _logService.Info($"打开数据库: {dialog.FileName}，记录数 {_allRecords.Count}");
                MessageBox.Show($"成功加载 {_allRecords.Count} 条真实数据！");
            }
            catch (Exception ex)
            {
                _logService.Error("打开数据库失败", ex);
                MessageBox.Show("打开失败: " + ex.Message);
            }
        }

        // ================= 筛选 =================
        private void txtFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!this.IsEnabled) return;
            ApplyFilter();
        }

        private void btnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            txtFilter.Text = "";
        }

        private void ApplyFilter()
        {
            string keyword = (txtFilter.Text ?? "").Trim();
            IEnumerable<ImageRecord> filtered = _allRecords;

            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = _allRecords.Where(r =>
                    (r.TimeString ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (r.FileName ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (r.Position.HasValue &&
                     r.Position.Value.ToString("F3").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (r.Status ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            var list = filtered.ToList();
            dgRecords.ItemsSource = list;
            txtFilterInfo.Text = $"显示 {list.Count} / {_allRecords.Count} 条";
            UpdateSelectedInfo();
        }

        // ================= 列表选择与预览 =================
        private void dgRecords_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var record = dgRecords.SelectedItem as ImageRecord;

            _currentDetection = null;
            _currentAnalysisResult = null;
            ResetPreviewZoom();

            if (_lastSelectedRecord != null && _lastSelectedRecord != record)
                _lastSelectedRecord.ImageBytes = null;

            _lastSelectedRecord = record;

            if (record == null)
            {
                ClearPreview();
                return;
            }

            var existing = _batchResults.FirstOrDefault(r => r.Time == record.Time);

            if (record.ImageBytes == null)
                record.ImageBytes = _databaseService.GetImageBytes(record.TimeString);

            if (record.ImageBytes == null)
            {
                imgPreview.Source = null;
                txtPreviewInfo.Visibility = Visibility.Visible;
                txtPreviewInfo.Text = "无法读取 BLOB";
                txtCalibrationInfo.Text = "等待识别...";
                return;
            }

            SelectPreviewMode("原图");
            var bitmap = _imageLoadService.LoadImageFromBytes(record.ImageBytes);
            imgPreview.Source = bitmap;
            txtPreviewInfo.Visibility = Visibility.Collapsed;

            int width = bitmap.PixelWidth;
            int height = bitmap.PixelHeight;

            _currentCalibration = new CalibrationResult
            {
                IsSuccess = true,
                UmPerPixel = 7000.0 / width,
                ImageWidth = width,
                ImageHeight = height,
                SamplingAreaCm2 = 1.75
            };

            if (existing != null)
            {
                _currentAnalysisResult = existing;
                UpdateInfoText();
            }
            else
            {
                txtCalibrationInfo.Text = "等待识别...";
            }
        }

        // ================= 单图识别 =================
        private void btnDetectSingle_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            var record = dgRecords.SelectedItem as ImageRecord;
            if (record == null)
            {
                MessageBox.Show("请先选择一条记录。");
                return;
            }

            if (record.ImageBytes == null)
                record.ImageBytes = _databaseService.GetImageBytes(record.TimeString);

            if (record.ImageBytes == null)
            {
                MessageBox.Show("无法读取该记录的图像数据。");
                return;
            }

            bool autoCrop = chkAutoCrop.IsChecked == true;
            var bitmap = _imageLoadService.LoadImageFromBytes(record.ImageBytes);
            int width = bitmap.PixelWidth;
            double umPerPx = 7000.0 / width;

            _currentDetection = _realDetector.Detect(record.ImageBytes, autoCrop, umPerPx, true);

            if (_currentDetection.IsSuccess)
            {
                double heightCm = _currentDetection.CroppedHeight * umPerPx / 10000.0;
                double samplingArea = Math.Max(0.01, 0.7 * heightCm);

                _currentCalibration = new CalibrationResult
                {
                    IsSuccess = true,
                    UmPerPixel = umPerPx,
                    ImageWidth = width,
                    ImageHeight = _currentDetection.CroppedHeight,
                    SamplingAreaCm2 = samplingArea
                };

                _currentAnalysisResult = _metricsService.Calculate(
                    _currentDetection.Droplets, _currentCalibration);

                var res = new AnalysisResult
                {
                    Time = record.Time,
                    Coverage = _currentAnalysisResult.Coverage,
                    DepositArea = _currentAnalysisResult.DepositArea,
                    SamplingArea = _currentAnalysisResult.SamplingArea,
                    Density = _currentAnalysisResult.Density,
                    DropletCount = _currentAnalysisResult.DropletCount,
                    Dv10 = _currentAnalysisResult.Dv10,
                    Dv50 = _currentAnalysisResult.Dv50,
                    Dv90 = _currentAnalysisResult.Dv90,
                    Volume = _currentAnalysisResult.Volume,
                    Conclusion = "未对比",
                    Position = record.Position,
                    TimeSpan = record.TimeSpan,
                    Droplets = _currentDetection.Droplets
                };

                var exist = _batchResults.FirstOrDefault(r => r.Time == record.Time);
                if (exist != null)
                    _batchResults.Remove(exist);
                _batchResults.Add(res);

                SelectPreviewMode("标注");
                UpdateInfoText();
                RefreshPreviewDisplay(record);

                record.Status = "处理成功";
                dgRecords.Items.Refresh();
                UpdateSelectedInfo();

                ResetChartState("数据已更新，请重新生成全局图表");
            }
            else
            {
                record.Status = "处理失败";
                record.ErrorMessage = _currentDetection.Message;
                dgRecords.Items.Refresh();
                MessageBox.Show(_currentDetection.Message);
            }
        }

        // ================= 批量处理 =================
        private async void btnBatchProcess_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            var toProcess = _allRecords.Where(r => r.IsSelected).ToList();
            if (toProcess.Count == 0)
                toProcess = _allRecords.ToList();

            if (toProcess.Count == 0)
            {
                MessageBox.Show("没有可处理的记录。");
                return;
            }

            SetBusy(true, "准备处理...");
            progressBatch.Value = 0;

            var resultDict = new Dictionary<DateTime, AnalysisResult>();
            foreach (var r in _batchResults)
                resultDict[r.Time] = r;

            int success = 0;
            int fail = 0;
            int total = toProcess.Count;

            try
            {
                await Task.Run(() =>
                {
                    for (int i = 0; i < total; i++)
                    {
                        var record = toProcess[i];

                        if (i % 20 == 0 || i == total - 1)
                        {
                            int percent = (int)((i + 1) * 100.0 / total);
                            try
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    progressBatch.Value = percent;
                                    txtProgress.Text = $"处理中 {i + 1}/{total}";
                                });
                            }
                            catch
                            {
                            }
                        }

                        try
                        {
                            byte[] imgBytes = _databaseService.GetImageBytes(record.TimeString);
                            if (imgBytes == null)
                            {
                                record.Status = "文件缺失";
                                fail++;
                                continue;
                            }

                            var detect = _realDetector.Detect(imgBytes, true, 0, false);
                            imgBytes = null;

                            if (!detect.IsSuccess)
                            {
                                record.Status = "处理失败";
                                record.ErrorMessage = detect.Message;
                                fail++;
                                continue;
                            }

                            double umPerPx = detect.UsedUmPerPx;
                            double heightCm = detect.CroppedHeight * umPerPx / 10000.0;
                            double samplingArea = Math.Max(0.01, 0.7 * heightCm);

                            var calib = new CalibrationResult
                            {
                                IsSuccess = true,
                                UmPerPixel = umPerPx,
                                ImageWidth = detect.RawWidth,
                                ImageHeight = detect.CroppedHeight,
                                SamplingAreaCm2 = samplingArea
                            };

                            var metrics = _metricsService.Calculate(detect.Droplets, calib);

                            var res = new AnalysisResult
                            {
                                Time = record.Time,
                                Coverage = metrics.Coverage,
                                DepositArea = metrics.DepositArea,
                                SamplingArea = metrics.SamplingArea,
                                Density = metrics.Density,
                                DropletCount = metrics.DropletCount,
                                Dv10 = metrics.Dv10,
                                Dv50 = metrics.Dv50,
                                Dv90 = metrics.Dv90,
                                Volume = metrics.Volume,
                                Conclusion = "未对比",
                                Position = record.Position,
                                TimeSpan = record.TimeSpan,
                                Droplets = detect.Droplets
                            };

                            resultDict[record.Time] = res;
                            record.Status = "处理成功";
                            success++;
                        }
                        catch (Exception ex)
                        {
                            record.Status = "处理失败";
                            record.ErrorMessage = ex.Message;
                            fail++;
                            _logService.Error("批量处理异常：" + record.TimeString, ex);
                        }
                    }
                });

                _batchResults = resultDict.Values.OrderBy(r => r.Time).ToList();

                dgRecords.Items.Refresh();
                UpdateSelectedInfo();
                progressBatch.Value = 100;
                ResetChartState("数据已更新，请重新生成全局图表");

                MessageBox.Show($"批量处理完成！\n成功：{success} 张\n失败：{fail} 张\n当前结果总数：{_batchResults.Count}");
            }
            catch (Exception ex)
            {
                _logService.Error("批量处理整体异常", ex);
                MessageBox.Show("批量处理失败：" + ex.Message);
            }
            finally
            {
                SetBusy(false, "就绪");
            }
        }

        // ================= 一键校验旧数据 =================
        private async void btnCompareDb_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            if (_batchResults == null || _batchResults.Count == 0)
            {
                MessageBox.Show("请先识别或批量处理数据。");
                return;
            }

            SetBusy(true, "正在校验旧数据...");

            try
            {
                var snapshot = _batchResults;
                List<AnalysisResult> compared = null;
                int oldCount = 0;

                await Task.Run(() =>
                {
                    var oldRecords = _databaseService.ReadOldResultsFromDb();
                    oldCount = oldRecords.Count;
                    if (oldCount > 0)
                        compared = _comparisonService.Compare(snapshot, oldRecords);
                });

                if (oldCount == 0)
                {
                    MessageBox.Show("数据库中无旧数据。");
                    return;
                }

                _batchResults = compared;

                int correct = _batchResults.Count(r => r.Conclusion == "旧结果正确");
                int error = _batchResults.Count(r => r.Conclusion == "旧结果错误");
                int doubt = _batchResults.Count(r => r.Conclusion == "存疑，需人工复核");
                int none = _batchResults.Count(r => r.Conclusion == "无旧数据");

                var selected = dgRecords.SelectedItem as ImageRecord;
                if (selected != null)
                {
                    var matched = _batchResults.FirstOrDefault(r => r.Time == selected.Time);
                    if (matched != null)
                    {
                        _currentAnalysisResult = matched;
                        UpdateInfoText();
                    }
                }

                MessageBox.Show(
                    $"校验完成！\n正确: {correct}\n错误: {error}\n存疑: {doubt}\n无旧数据: {none}");
            }
            catch (Exception ex)
            {
                _logService.Error("校验旧数据失败", ex);
                MessageBox.Show(ex.Message);
            }
            finally
            {
                SetBusy(false, "就绪");
            }
        }

        // ================= 导出 Excel =================
        private async void btnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            if (_batchResults == null || _batchResults.Count == 0)
            {
                MessageBox.Show("当前没有可导出的新结果。");
                return;
            }

            var dialog = new SaveFileDialog
            {
                Filter = "Excel|*.xlsx",
                FileName = "对比结果_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".xlsx"
            };

            if (dialog.ShowDialog() != true) return;

            SetBusy(true, "正在导出 Excel...");

            try
            {
                string filePath = dialog.FileName;
                var snapshot = _batchResults;

                await Task.Run(() => _excelService.ExportNewResults(filePath, snapshot));
                _logService.Info("导出 Excel：" + filePath);
                MessageBox.Show("导出成功！\n" + filePath);
            }
            catch (Exception ex)
            {
                _logService.Error("导出 Excel 失败", ex);
                MessageBox.Show("导出失败: " + ex.Message);
            }
            finally
            {
                SetBusy(false, "就绪");
            }
        }

        // ================= 保存 / 加载分析结果 =================
        private async void btnSaveAnalysis_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            if (_batchResults == null || _batchResults.Count == 0)
            {
                MessageBox.Show("当前没有已处理的数据。");
                return;
            }

            var dialog = new SaveFileDialog
            {
                Filter = "分析数据 (*.json;*.json.gz)|*.json;*.json.gz",
                FileName = "WSP_Analysis_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".json.gz"
            };

            if (dialog.ShowDialog() != true) return;

            SetBusy(true, "正在保存分析数据...");

            try
            {
                string filePath = dialog.FileName;
                var snapshot = _batchResults;

                await Task.Run(() => SaveResultsToFile(filePath, snapshot));
                _logService.Info("保存分析数据：" + filePath);
                MessageBox.Show("保存成功！\n" + filePath);
            }
            catch (Exception ex)
            {
                _logService.Error("保存分析数据失败", ex);
                MessageBox.Show("保存失败：" + ex.Message);
            }
            finally
            {
                SetBusy(false, "就绪");
            }
        }

        private async void btnLoadAnalysis_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            var dialog = new OpenFileDialog
            {
                Filter = "分析数据 (*.json;*.json.gz)|*.json;*.json.gz|所有文件|*.*"
            };

            if (dialog.ShowDialog() != true) return;

            SetBusy(true, "正在加载分析数据...");

            try
            {
                string filePath = dialog.FileName;
                List<AnalysisResult> loaded = null;

                await Task.Run(() => loaded = LoadResultsFromFile(filePath));

                if (loaded == null || loaded.Count == 0)
                {
                    MessageBox.Show("文件中没有读取到有效数据。");
                    return;
                }

                _batchResults = loaded;

                if (_allRecords != null)
                {
                    var map = _batchResults.ToDictionary(r => r.Time);
                    foreach (var record in _allRecords)
                    {
                        if (map.ContainsKey(record.Time))
                            record.Status = "处理成功";
                    }
                    dgRecords.Items.Refresh();
                    UpdateSelectedInfo();
                }

                var selected = dgRecords.SelectedItem as ImageRecord;
                if (selected != null)
                {
                    var matched = _batchResults.FirstOrDefault(r => r.Time == selected.Time);
                    if (matched != null)
                    {
                        _currentAnalysisResult = matched;
                        UpdateInfoText();
                    }
                }

                ResetChartState("数据已加载，请重新生成全局图表");
                _logService.Info("加载分析数据：" + filePath);
                MessageBox.Show($"成功加载 {_batchResults.Count} 条分析数据！");
            }
            catch (Exception ex)
            {
                _logService.Error("加载分析数据失败", ex);
                MessageBox.Show("加载失败：" + ex.Message);
            }
            finally
            {
                SetBusy(false, "就绪");
            }
        }

        private static void SaveResultsToFile(string filePath, List<AnalysisResult> results)
        {
            // Formatting.None 可显著减小 3 万条带 Droplet 坐标时的文件体积
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(
                results, Newtonsoft.Json.Formatting.None);
            byte[] bytes = Encoding.UTF8.GetBytes(json);

            if (filePath.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var gz = new System.IO.Compression.GZipStream(
                    fs, System.IO.Compression.CompressionLevel.Optimal))
                {
                    gz.Write(bytes, 0, bytes.Length);
                }
            }
            else
            {
                File.WriteAllBytes(filePath, bytes);
            }
        }

        private static List<AnalysisResult> LoadResultsFromFile(string filePath)
        {
            byte[] bytes;

            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                bool isGzip = false;

                if (fs.Length >= 2)
                {
                    int b1 = fs.ReadByte();
                    int b2 = fs.ReadByte();
                    fs.Position = 0;
                    isGzip = (b1 == 0x1F && b2 == 0x8B);
                }

                if (isGzip)
                {
                    using (var gz = new System.IO.Compression.GZipStream(
                        fs, System.IO.Compression.CompressionMode.Decompress))
                    using (var ms = new MemoryStream())
                    {
                        gz.CopyTo(ms);
                        bytes = ms.ToArray();
                    }
                }
                else
                {
                    bytes = new byte[fs.Length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int n = fs.Read(bytes, offset, bytes.Length - offset);
                        if (n <= 0) break;
                        offset += n;
                    }
                }
            }

            string json = Encoding.UTF8.GetString(bytes);
            var list = Newtonsoft.Json.JsonConvert.DeserializeObject<List<AnalysisResult>>(json)
                       ?? new List<AnalysisResult>();

            foreach (var r in list)
            {
                if (r.Droplets == null)
                    r.Droplets = new List<Droplet>();
            }

            return list;
        }

        // ================= 生成全局图表 =================
        private async void btnGenerateOverview_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;

            if (_batchResults == null || _batchResults.Count == 0)
            {
                MessageBox.Show("请先执行批量处理或加载分析数据。");
                return;
            }

            SetBusy(true, "正在构建全局图表...");

            try
            {
                var snapshot = _batchResults;
                var built = await Task.Run(() => WspOverviewData.Build(snapshot));

                if (!built.HasData)
                {
                    MessageBox.Show("没有可用于生成图表的数据。");
                    return;
                }

                _overviewData = built;

                double total = _overviewData.TotalLengthCm;
                _chartSpanCm = Math.Min(total, 5000.0);
                if (_chartSpanCm < 1.0) _chartSpanCm = Math.Max(1.0, total);
                _chartOffsetCm = 0;

                ApplyChartView();
                MessageBox.Show("全局图表生成成功！可用鼠标滚轮缩放、拖动滚动条查看细节。");
            }
            catch (Exception ex)
            {
                _logService.Error("生成全局图表失败", ex);
                MessageBox.Show("生成失败：" + ex.Message);
            }
            finally
            {
                SetBusy(false, "就绪");
            }
        }

        private void ResetChartState(string message)
        {
            _overviewData = null;
            _chartOffsetCm = 0;
            _chartSpanCm = 5000;

            _updatingScroll = true;
            sbOverview.Minimum = 0;
            sbOverview.Maximum = 0;
            sbOverview.Value = 0;
            sbOverview.IsEnabled = false;

            sbHeat.Minimum = 0;
            sbHeat.Maximum = 0;
            sbHeat.Value = 0;
            sbHeat.IsEnabled = false;
            _updatingScroll = false;

            imgGlobalOverview.Source = null;
            imgHeatmap.Source = null;
            txtOverviewSpan.Text = message;
            txtHeatSpan.Text = message;
        }

        private void ApplyChartView()
        {
            if (_overviewData == null || !_overviewData.HasData) return;

            double total = _overviewData.TotalLengthCm;
            double minSpan = Math.Min(total, 5.0);
            if (minSpan < 1.0) minSpan = 1.0;

            if (_chartSpanCm > total) _chartSpanCm = total;
            if (_chartSpanCm < minSpan) _chartSpanCm = minSpan;

            double maxOffset = Math.Max(0, total - _chartSpanCm);
            if (_chartOffsetCm < 0) _chartOffsetCm = 0;
            if (_chartOffsetCm > maxOffset) _chartOffsetCm = maxOffset;

            _updatingScroll = true;
            sbOverview.IsEnabled = true;
            sbHeat.IsEnabled = true;
            ConfigureScrollBar(sbOverview, total, _chartSpanCm, _chartOffsetCm);
            ConfigureScrollBar(sbHeat, total, _chartSpanCm, _chartOffsetCm);
            _updatingScroll = false;

            txtOverviewSpan.Text = $"显示跨度：{_chartSpanCm / 100.0:F1} m（总长 {total / 100.0:F1} m）";
            txtHeatSpan.Text = $"显示跨度：{_chartSpanCm / 100.0:F1} m（总长 {total / 100.0:F1} m）";

            RenderCharts();
        }

        private void ConfigureScrollBar(ScrollBar sb, double total, double span, double offset)
        {
            sb.Minimum = 0;
            sb.Maximum = Math.Max(0.001, total - span);
            sb.ViewportSize = span;
            sb.LargeChange = Math.Max(0.1, span * 0.5);
            sb.SmallChange = Math.Max(0.05, span * 0.1);
            sb.Value = Math.Min(sb.Maximum, Math.Max(0, offset));
        }

        private void RenderCharts()
        {
            if (_overviewData == null || !_overviewData.HasData) return;

            int w1 = (int)Math.Max(400, imgGlobalOverview.ActualWidth);
            int h1 = (int)Math.Max(160, imgGlobalOverview.ActualHeight);
            int pad1 = Math.Max(16, (h1 - 140) / 2);
            int band1 = Math.Max(80, h1 - 2 * pad1);

            imgGlobalOverview.Source = WspOverviewData.RenderOverviewViewport(
                _overviewData, _chartOffsetCm, _chartSpanCm, w1, h1, pad1, band1);

            int w2 = (int)Math.Max(400, imgHeatmap.ActualWidth);
            int h2 = (int)Math.Max(160, imgHeatmap.ActualHeight);
            int pad2 = Math.Max(16, (h2 - 110) / 2);
            int band2 = Math.Max(60, h2 - 2 * pad2);

            imgHeatmap.Source = WspOverviewData.RenderHeatmapViewport(
                _overviewData, _chartOffsetCm, _chartSpanCm, w2, h2, pad2, band2);
        }

        private void sbOverview_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingScroll) return;
            _chartOffsetCm = sbOverview.Value;
            _updatingScroll = true;
            sbHeat.Value = Math.Min(sbHeat.Maximum, Math.Max(0, _chartOffsetCm));
            _updatingScroll = false;
            RenderCharts();
        }

        private void sbHeat_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingScroll) return;
            _chartOffsetCm = sbHeat.Value;
            _updatingScroll = true;
            sbOverview.Value = Math.Min(sbOverview.Maximum, Math.Max(0, _chartOffsetCm));
            _updatingScroll = false;
            RenderCharts();
        }

        private void Overview_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            ZoomChart(imgGlobalOverview, e);
        }

        private void Heat_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            ZoomChart(imgHeatmap, e);
        }

        private void ZoomChart(Image img, MouseWheelEventArgs e)
        {
            if (_overviewData == null || !_overviewData.HasData) return;

            double ratio = img.ActualWidth > 0 ? e.GetPosition(img).X / img.ActualWidth : 0.5;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;

            double cursorCm = _chartOffsetCm + ratio * _chartSpanCm;
            double factor = e.Delta > 0 ? 0.8 : 1.25;
            double total = _overviewData.TotalLengthCm;
            double minSpan = Math.Min(total, 5.0);
            if (minSpan < 1.0) minSpan = 1.0;

            double newSpan = _chartSpanCm * factor;
            if (newSpan < minSpan) newSpan = minSpan;
            if (newSpan > total) newSpan = total;

            double newOffset = cursorCm - ratio * newSpan;
            double maxOffset = Math.Max(0, total - newSpan);
            if (newOffset < 0) newOffset = 0;
            if (newOffset > maxOffset) newOffset = maxOffset;

            _chartSpanCm = newSpan;
            _chartOffsetCm = newOffset;

            ApplyChartView();
            e.Handled = true;
        }

        private void Overview_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RenderCharts();
        }

        private void Heat_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RenderCharts();
        }

        private void imgGlobalOverview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_overviewData == null || !_overviewData.HasData) return;
            if (imgGlobalOverview.ActualWidth <= 0) return;

            double ratio = e.GetPosition(imgGlobalOverview).X / imgGlobalOverview.ActualWidth;
            double cm = _chartOffsetCm + ratio * _chartSpanCm;
            JumpToRecordAtCm(cm);
        }

        private void imgHeatmap_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_overviewData == null || !_overviewData.HasData) return;
            if (imgHeatmap.ActualWidth <= 0) return;

            double ratio = e.GetPosition(imgHeatmap).X / imgHeatmap.ActualWidth;
            double cm = _chartOffsetCm + ratio * _chartSpanCm;
            JumpToRecordAtCm(cm);
        }

        private void JumpToRecordAtCm(double cm)
        {
            if (_allRecords == null || _allRecords.Count == 0)
            {
                MessageBox.Show("请先打开对应的真实数据库，再点击图表联动跳转。");
                return;
            }

            var record = _allRecords
                .Where(r => r.Position.HasValue)
                .OrderBy(r => Math.Abs(r.Position.Value - cm))
                .FirstOrDefault();

            if (record != null)
            {
                dgRecords.SelectedItem = record;
                dgRecords.ScrollIntoView(record);
            }
        }

        // ================= 单图预览缩放与拖拽 =================
        private void ResetPreviewZoom()
        {
            if (imgScale != null)
            {
                imgScale.ScaleX = 1;
                imgScale.ScaleY = 1;
            }
            if (imgTranslate != null)
            {
                imgTranslate.X = 0;
                imgTranslate.Y = 0;
            }
            _isPreviewDragging = false;
        }

        private void imgPreview_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (imgPreview.Source == null) return;

            double zoom = e.Delta > 0 ? 0.1 : -0.1;
            double newScale = imgScale.ScaleX + zoom;
            newScale = Math.Max(0.2, Math.Min(10.0, newScale));
            imgScale.ScaleX = newScale;
            imgScale.ScaleY = newScale;
            e.Handled = true;
        }

        private void imgPreview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (imgPreview.Source == null) return;
            _lastMousePos = e.GetPosition(imgPreview);
            _isPreviewDragging = true;
            imgPreview.CaptureMouse();
        }

        private void imgPreview_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _isPreviewDragging = false;
            imgPreview.ReleaseMouseCapture();
        }

        private void imgPreview_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPreviewDragging) return;

            Point current = e.GetPosition(imgPreview);
            imgTranslate.X += current.X - _lastMousePos.X;
            imgTranslate.Y += current.Y - _lastMousePos.Y;
            _lastMousePos = current;
        }

        // ================= 辅助 UI 方法 =================
        private void RefreshPreviewDisplay(ImageRecord record)
        {
            if (record == null) return;
            string mode = GetCurrentPreviewMode();

            if (mode == "原图")
                imgPreview.Source = _imageLoadService.LoadImageFromBytes(record.ImageBytes);
            else if (mode == "标注" && _currentDetection != null)
                imgPreview.Source = _currentDetection.LabeledPreview;
            else if (mode == "二值" && _currentDetection != null)
                imgPreview.Source = _currentDetection.BinaryPreview;

            txtPreviewInfo.Visibility = Visibility.Collapsed;
        }

        private void UpdateInfoText()
        {
            if (_currentAnalysisResult == null)
            {
                txtCalibrationInfo.Text = "等待识别...";
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("==== 核心指标 ====");
            sb.AppendLine($"雾滴个数: {_currentAnalysisResult.DropletCount} 个");
            sb.AppendLine($"覆盖率: {_currentAnalysisResult.Coverage:F2} %");
            sb.AppendLine($"沉积面积: {_currentAnalysisResult.DepositArea:F4} cm²");
            sb.AppendLine($"采样面积: {_currentAnalysisResult.SamplingArea:F4} cm²");
            sb.AppendLine($"雾滴密度: {_currentAnalysisResult.Density:F1} 个/cm²");
            sb.AppendLine($"DV10: {_currentAnalysisResult.Dv10:F1} μm");
            sb.AppendLine($"DV50: {_currentAnalysisResult.Dv50:F1} μm");
            sb.AppendLine($"DV90: {_currentAnalysisResult.Dv90:F1} μm");
            sb.AppendLine($"总体积: {_currentAnalysisResult.Volume:F1} μm³");

            if (!string.IsNullOrEmpty(_currentAnalysisResult.Conclusion) &&
                _currentAnalysisResult.Conclusion != "未对比")
            {
                sb.AppendLine();
                sb.AppendLine("==== 对比结论 ====");
                sb.AppendLine(_currentAnalysisResult.Conclusion);
            }

            txtCalibrationInfo.Text = sb.ToString();
        }

        private void SelectPreviewMode(string tag)
        {
            foreach (ComboBoxItem item in cmbPreviewMode.Items)
            {
                if ((item.Tag as string) == tag)
                {
                    item.IsSelected = true;
                    return;
                }
            }
        }

        private string GetCurrentPreviewMode()
        {
            return (cmbPreviewMode.SelectedItem as ComboBoxItem)?.Tag as string ?? "原图";
        }

        private void cmbPreviewMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RefreshPreviewDisplay(dgRecords.SelectedItem as ImageRecord);
        }

        private void ClearPreview()
        {
            imgPreview.Source = null;
            txtPreviewInfo.Visibility = Visibility.Visible;
            txtPreviewInfo.Text = "请选择记录";
            txtCalibrationInfo.Text = "等待识别...";
            ResetPreviewZoom();
        }

        private void btnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            var displayed = dgRecords.ItemsSource as IEnumerable<ImageRecord>;
            if (displayed == null) return;

            foreach (var r in displayed)
                r.IsSelected = true;

            dgRecords.Items.Refresh();
            UpdateSelectedInfo();
        }

        private void btnUnselectAll_Click(object sender, RoutedEventArgs e)
        {
            var displayed = dgRecords.ItemsSource as IEnumerable<ImageRecord>;
            if (displayed == null) return;

            foreach (var r in displayed)
                r.IsSelected = false;

            dgRecords.Items.Refresh();
            UpdateSelectedInfo();
        }

        private void RecordCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            UpdateSelectedInfo();
        }

        private void UpdateSelectedInfo()
        {
            int count = _allRecords.Count(r => r.IsSelected);
            txtSelectedInfo.Text = $"已选 {count} 条";
        }

        private void btnSettings_Click(object sender, RoutedEventArgs e)
        {
            var win = new Views.SettingsWindow();
            win.Owner = this;
            win.ShowDialog();
        }

        private void btnOpenLog_Click(object sender, RoutedEventArgs e)
        {
            var win = new Views.LogViewerWindow();
            win.Owner = this;
            win.ShowDialog();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            try
            {
                if (_lastSelectedRecord != null)
                    _lastSelectedRecord.ImageBytes = null;

                _databaseService.Close();
            }
            catch
            {
            }
        }
    }
}