using FogDroplet_imageProcessing.Models;
using System.Collections.Generic;
using System.Windows.Media;

namespace FogDroplet_imageProcessing.Services
{
    /// <summary>
    /// 数据库字段信息
    /// </summary>
    public class ColumnInfo
    {
        public string Name { get; set; }
        public string Type { get; set; }
    }

    /// <summary>
    /// SQLite 数据库操作接口
    /// </summary>
    public interface IDatabaseService
    {
        /// <summary>
        /// 打开数据库
        /// </summary>
        void Open(string dbPath);

        /// <summary>
        /// 关闭数据库
        /// </summary>
        void Close();

        /// <summary>
        /// 获取所有表名
        /// </summary>
        List<string> GetTables();

        /// <summary>
        /// 获取某张表的所有字段
        /// </summary>
        List<ColumnInfo> GetColumns(string tableName);

        /// <summary>
        /// 获取某张表的记录数
        /// </summary>
        int GetRowCount(string tableName);

        /// <summary>
        /// 读取图像记录
        /// </summary>
        /// <param name="tableName">表名</param>
        /// <param name="timeColumn">时间列名</param>
        /// <param name="pathColumn">图像路径列名</param>
        List<ImageRecord> ReadImageRecords(string tableName, string timeColumn, string pathColumn);
    }
}