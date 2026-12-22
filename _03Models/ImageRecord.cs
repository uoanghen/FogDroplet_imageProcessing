using System;
using System.Windows.Media.Imaging;

namespace FogDroplet_imageProcessing.Models
{
    /// <summary>
    /// 一条图像记录，对应数据库中的一行
    /// </summary>
    public class ImageRecord
    {
        /// <summary>
        /// 数据库中的主键，可能没有，没有就默认 0
        /// </summary>
        public long Id { get; set; }

        /// <summary>
        /// 唯一匹配键，解析后的时间，用于排序和展示
        /// </summary>
        public DateTime Time { get; set; }

        /// <summary>
        /// 数据库中的原始时间字符串，用于精确反查 BLOB
        /// </summary>
        public string TimeString { get; set; }

        /// <summary>
        /// 图像在本地磁盘的绝对路径
        /// </summary>
        public string ImagePath { get; set; }

        /// <summary>
        /// 文件名，从 ImagePath 解析出来
        /// </summary>
        public string FileName { get; set; }

        /// <summary>
        /// 处理状态：未处理 / 处理成功 / 处理失败 / 标定异常 / 文件缺失
        /// </summary>
        public string Status { get; set; } = "未处理";

        /// <summary>
        /// 失败原因，处理失败时填写
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// 是否被勾选（用于批量处理）
        /// </summary>
        public bool IsSelected { get; set; }

        /// <summary>
        /// 缩略图，懒加载
        /// </summary>
        public BitmapImage Thumbnail { get; set; }

        public double? Position { get; set; }
        public string TimeSpan { get; set; }

        // 内存中的 BLOB 图像数据（从数据库读出后暂存在这里，供预览和识别使用）
        public byte[] ImageBytes { get; set; }

        // 标记这张图是否来自 BLOB
        public bool IsBlobData => !string.IsNullOrEmpty(TimeString);
    }
}