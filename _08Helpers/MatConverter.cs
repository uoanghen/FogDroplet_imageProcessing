using System.Windows.Media.Imaging;
using OpenCvSharp;

namespace FogDroplet_imageProcessing.Helpers
{
    /// <summary>
    /// OpenCvSharp Mat 与 WPF BitmapSource 互转
    /// </summary>
    public static class MatConverter
    {
        public static BitmapSource ToBitmapSource(Mat mat)
        {
            if (mat == null || mat.Empty())
                return null;

            using (var ms = mat.ToMemoryStream(".png"))
            {
                ms.Position = 0;
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = ms;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
        }
    }
}