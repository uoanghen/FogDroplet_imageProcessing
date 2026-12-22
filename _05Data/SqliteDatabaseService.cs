using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using FogDroplet_imageProcessing.Models;
using FogDroplet_imageProcessing.Services;

namespace FogDroplet_imageProcessing.Data
{
    public class SqliteDatabaseService : IDatabaseService
    {
        private readonly object _lock = new object();
        private SQLiteConnection _connection;

        public void Open(string dbPath)
        {
            if (string.IsNullOrWhiteSpace(dbPath))
                throw new ArgumentException("数据库路径不能为空");

            if (!File.Exists(dbPath))
                throw new FileNotFoundException("数据库文件不存在：" + dbPath);

            lock (_lock)
            {
                CloseInternal();

                _connection = new SQLiteConnection(
                    "Data Source=" + dbPath + ";Version=3;BusyTimeout=5000;");
                _connection.Open();
            }
        }

        public void Close()
        {
            lock (_lock)
            {
                CloseInternal();
            }
        }

        private void CloseInternal()
        {
            if (_connection != null)
            {
                try
                {
                    if (_connection.State != System.Data.ConnectionState.Closed)
                        _connection.Close();
                }
                finally
                {
                    _connection.Dispose();
                    _connection = null;
                }
            }
        }

        public List<string> GetTables()
        {
            lock (_lock)
            {
                EnsureOpen();

                var tables = new List<string>();
                string sql = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";

                using (var cmd = new SQLiteCommand(sql, _connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        tables.Add(reader.GetString(0));
                }

                return tables;
            }
        }

        public List<ColumnInfo> GetColumns(string tableName)
        {
            lock (_lock)
            {
                EnsureOpen();

                var columns = new List<ColumnInfo>();
                string sql = "PRAGMA table_info(" + QuoteIdentifier(tableName) + ");";

                using (var cmd = new SQLiteCommand(sql, _connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        columns.Add(new ColumnInfo
                        {
                            Name = reader["name"].ToString(),
                            Type = reader["type"].ToString()
                        });
                    }
                }

                return columns;
            }
        }

        public int GetRowCount(string tableName)
        {
            lock (_lock)
            {
                EnsureOpen();

                string sql = "SELECT COUNT(*) FROM " + QuoteIdentifier(tableName) + ";";

                using (var cmd = new SQLiteCommand(sql, _connection))
                {
                    object result = cmd.ExecuteScalar();
                    return Convert.ToInt32(result);
                }
            }
        }

        public List<ImageRecord> ReadImageRecords(string tableName, string timeColumn, string pathColumn)
        {
            lock (_lock)
            {
                EnsureOpen();

                var list = new List<ImageRecord>();

                string sql = "SELECT " + QuoteIdentifier(timeColumn) + ", " + QuoteIdentifier(pathColumn) +
                             " FROM " + QuoteIdentifier(tableName) + ";";

                using (var cmd = new SQLiteCommand(sql, _connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var record = new ImageRecord();

                        var timeValue = reader[0];
                        if (timeValue != null && timeValue != DBNull.Value)
                        {
                            record.TimeString = timeValue.ToString();
                            if (DateTime.TryParse(record.TimeString, out DateTime dt))
                                record.Time = dt;
                        }

                        var pathValue = reader[1];
                        record.ImagePath = (pathValue == null || pathValue == DBNull.Value)
                            ? string.Empty
                            : pathValue.ToString();

                        try
                        {
                            record.FileName = string.IsNullOrEmpty(record.ImagePath)
                                ? string.Empty
                                : Path.GetFileName(record.ImagePath);
                        }
                        catch
                        {
                            record.FileName = string.Empty;
                        }

                        record.Status = string.IsNullOrEmpty(record.ImagePath) || !File.Exists(record.ImagePath)
                            ? "文件缺失"
                            : "未处理";

                        list.Add(record);
                    }
                }

                return list;
            }
        }

        // ================= 真实水敏纸数据库 =================

        public bool IsRealWspDatabase()
        {
            lock (_lock)
            {
                var tables = GetTables();
                return tables.Contains("ScannedImage") && tables.Contains("DepositionParameters");
            }
        }

        public List<ImageRecord> ReadRealWspRecords()
        {
            lock (_lock)
            {
                EnsureOpen();

                var list = new List<ImageRecord>();

                string sql = @"
SELECT d.Time, d.Position, d.TimeSpan
FROM DepositionParameters d
ORDER BY d.Time ASC";

                using (var cmd = new SQLiteCommand(sql, _connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var record = new ImageRecord();

                        string timeStr = reader["Time"].ToString();
                        record.TimeString = timeStr;

                        if (DateTime.TryParse(timeStr, out DateTime dt))
                            record.Time = dt;

                        record.Position = reader["Position"] != DBNull.Value
                            ? Convert.ToDouble(reader["Position"])
                            : (double?)null;

                        record.TimeSpan = reader["TimeSpan"] != DBNull.Value
                            ? reader["TimeSpan"].ToString()
                            : null;

                        record.ImagePath = "数据库内置";
                        record.FileName = "切片_" + record.Time.ToString("HHmmss");
                        record.Status = "未处理";

                        list.Add(record);
                    }
                }

                return list;
            }
        }

        /// <summary>
        /// 按数据库原始 Time 字符串精确读取 BLOB
        /// </summary>
        public byte[] GetImageBytes(string timeString)
        {
            if (string.IsNullOrEmpty(timeString))
                return null;

            lock (_lock)
            {
                EnsureOpen();

                string sql = "SELECT Slice FROM ScannedImage WHERE Time = @time LIMIT 1;";

                using (var cmd = new SQLiteCommand(sql, _connection))
                {
                    cmd.Parameters.AddWithValue("@time", timeString);

                    object result = cmd.ExecuteScalar();
                    if (result != null && result != DBNull.Value)
                        return (byte[])result;
                }

                return null;
            }
        }

        public List<OldExcelRecord> ReadOldResultsFromDb()
        {
            lock (_lock)
            {
                EnsureOpen();

                var list = new List<OldExcelRecord>();

                string sql = @"
SELECT Time, TimeSpan, Position, Coverage, DepositionArea, SampleArea,
       Density, TotalSpots, DV1, DV5, DV9, Volume
FROM DepositionParameters";

                using (var cmd = new SQLiteCommand(sql, _connection))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var record = new OldExcelRecord();

                        if (DateTime.TryParse(reader["Time"].ToString(), out DateTime dt))
                            record.Time = dt;

                        record.TimeSpan = reader["TimeSpan"] != DBNull.Value
                            ? reader["TimeSpan"].ToString()
                            : null;

                        record.Position = reader["Position"] != DBNull.Value
                            ? Convert.ToDouble(reader["Position"])
                            : (double?)null;

                        record.Coverage = reader["Coverage"] != DBNull.Value
                            ? Convert.ToDouble(reader["Coverage"]) * 100.0
                            : (double?)null;

                        record.DepositArea = reader["DepositionArea"] != DBNull.Value
                            ? Convert.ToDouble(reader["DepositionArea"])
                            : (double?)null;

                        record.SamplingArea = reader["SampleArea"] != DBNull.Value
                            ? Convert.ToDouble(reader["SampleArea"])
                            : (double?)null;

                        record.Density = reader["Density"] != DBNull.Value
                            ? Convert.ToDouble(reader["Density"])
                            : (double?)null;

                        record.DropletCount = reader["TotalSpots"] != DBNull.Value
                            ? (int)Convert.ToDouble(reader["TotalSpots"])
                            : (int?)null;

                        record.Dv10 = reader["DV1"] != DBNull.Value
                            ? Convert.ToDouble(reader["DV1"])
                            : (double?)null;

                        record.Dv50 = reader["DV5"] != DBNull.Value
                            ? Convert.ToDouble(reader["DV5"])
                            : (double?)null;

                        record.Dv90 = reader["DV9"] != DBNull.Value
                            ? Convert.ToDouble(reader["DV9"])
                            : (double?)null;

                        record.Volume = reader["Volume"] != DBNull.Value
                            ? Convert.ToDouble(reader["Volume"])
                            : (double?)null;

                        list.Add(record);
                    }
                }

                return list;
            }
        }

        private void EnsureOpen()
        {
            if (_connection == null)
                throw new InvalidOperationException("数据库未打开，请先调用 Open()");
        }

        private static string QuoteIdentifier(string name)
        {
            return "\"" + name.Replace("\"", "\"\"") + "\"";
        }
    }
}