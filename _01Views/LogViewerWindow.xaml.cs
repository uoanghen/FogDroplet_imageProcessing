using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;

namespace FogDroplet_imageProcessing.Views
{
    public partial class LogViewerWindow : Window
    {
        private string _logDir;

        public LogViewerWindow()
        {
            InitializeComponent();
            _logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
            LoadLogFiles();
        }

        private void LoadLogFiles()
        {
            if (!Directory.Exists(_logDir)) return;
            var files = Directory.GetFiles(_logDir, "*.log").OrderByDescending(f => f).ToList();
            cmbLogFiles.ItemsSource = files.Select(Path.GetFileName).ToList();
            if (cmbLogFiles.Items.Count > 0) cmbLogFiles.SelectedIndex = 0;
        }

        private void cmbLogFiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbLogFiles.SelectedItem == null) return;
            string file = Path.Combine(_logDir, cmbLogFiles.SelectedItem.ToString());
            try
            {
                // 使用 FileShare.ReadWrite 防止文件被占用无法读取
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs))
                {
                    txtLogContent.Text = sr.ReadToEnd();
                }
                txtLogContent.ScrollToEnd();
            }
            catch (Exception ex)
            {
                txtLogContent.Text = "读取日志失败：" + ex.Message;
            }
        }

        private void btnRefresh_Click(object sender, RoutedEventArgs e) { LoadLogFiles(); }

        private void btnOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            if (Directory.Exists(_logDir)) Process.Start("explorer.exe", _logDir);
        }
    }
}