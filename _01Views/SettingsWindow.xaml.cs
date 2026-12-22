using System.Windows;
using FogDroplet_imageProcessing.Configs;
using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Views
{
    public partial class SettingsWindow : Window
    {
        public SettingsWindow()
        {
            InitializeComponent();
            LoadSettings();
        }

        private void LoadSettings()
        {
            var s = ConfigManager.Load();

            txtCoverage.Text = s.CoverageThreshold.ToString("F2");
            txtDepositArea.Text = s.DepositAreaThreshold.ToString("F2");
            txtDensity.Text = s.DensityThreshold.ToString("F2");
            txtDropletCount.Text = s.DropletCountThreshold.ToString("F2");
            txtDv10.Text = s.Dv10Threshold.ToString("F2");
            txtDv50.Text = s.Dv50Threshold.ToString("F2");
            txtDv90.Text = s.Dv90Threshold.ToString("F2");
            txtVolume.Text = s.VolumeThreshold.ToString("F2");
            chkEnableVolume.IsChecked = s.EnableVolumeComparison;
        }

        private void btnSave_Click(object sender, RoutedEventArgs e)
        {
            var s = ConfigManager.Load();

            s.CoverageThreshold = ParseDouble(txtCoverage.Text, s.CoverageThreshold);
            s.DepositAreaThreshold = ParseDouble(txtDepositArea.Text, s.DepositAreaThreshold);
            s.DensityThreshold = ParseDouble(txtDensity.Text, s.DensityThreshold);
            s.DropletCountThreshold = ParseDouble(txtDropletCount.Text, s.DropletCountThreshold);
            s.Dv10Threshold = ParseDouble(txtDv10.Text, s.Dv10Threshold);
            s.Dv50Threshold = ParseDouble(txtDv50.Text, s.Dv50Threshold);
            s.Dv90Threshold = ParseDouble(txtDv90.Text, s.Dv90Threshold);
            s.VolumeThreshold = ParseDouble(txtVolume.Text, s.VolumeThreshold);
            s.EnableVolumeComparison = chkEnableVolume.IsChecked == true;

            ConfigManager.Save(s);
            MessageBox.Show("保存成功！");
            Close();
        }

        private static double ParseDouble(string text, double fallback)
        {
            if (double.TryParse(text, out double val) && val >= 0)
                return val;
            return fallback;
        }

        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}