using System;
using System.IO;
using System.Windows.Media.Imaging;
using FogDroplet_imageProcessing.Services;

namespace FogDroplet_imageProcessing.Imaging
{
    public class ImageLoadService : IImageLoadService
    {
        public BitmapImage LoadImage(string path, int decodePixelWidth = 0)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);

            if (decodePixelWidth > 0)
                bitmap.DecodePixelWidth = decodePixelWidth;

            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        public BitmapImage LoadThumbnail(string path, int width = 80)
        {
            return LoadImage(path, width);
        }
        public BitmapImage LoadImageFromBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                using (var ms = new System.IO.MemoryStream(bytes))
                {
                    bitmap.StreamSource = ms;
                    bitmap.EndInit();
                }
                bitmap.Freeze();
                return bitmap;
            }
            catch { return null; }
        }
    }
}