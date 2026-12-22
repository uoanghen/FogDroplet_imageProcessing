using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using OpenCvSharp;

namespace FogDroplet_imageProcessing.Tools
{
    /// <summary>
    /// 测试数据生成器：
    /// 生成 5 张模拟纸带雾滴图像 + 配套 SQLite 数据库
    /// 图像比例严格按 25mm × 7mm（高:宽 ≈ 3.57），便于验证标定
    /// </summary>
    public static class TestDataGenerator
    {
        // 图像尺寸：宽 700px × 高 2500px
        // 高宽比 = 2500 / 700 ≈ 3.571（正好 25:7）
        // 每像素 ≈ 10 μm，1mm ≈ 100px
        private const int ImageWidth = 700;
        private const int ImageHeight = 2500;

        /// <summary>
        /// 生成测试图像和数据库
        /// </summary>
        /// <param name="imageFolder">图像输出文件夹</param>
        /// <param name="dbPath">数据库输出路径（.db）</param>
        public static void Generate(string imageFolder, string dbPath)
        {
            Directory.CreateDirectory(imageFolder);

            var images = new List<Tuple<DateTime, string>>();
            var random = new Random(20240627); // 固定种子，保证每次生成一样

            // 5 张图，参数不同，模拟不同喷头/不同时间
            var configs = new[]
            {
                new { Count = 500, MinD = 6,  MaxD = 20, Name = "001" }, // 密集小雾滴
                new { Count = 350, MinD = 8,  MaxD = 25, Name = "002" }, // 中等
                new { Count = 200, MinD = 12, MaxD = 35, Name = "003" }, // 稀疏大雾滴
                new { Count = 400, MinD = 7,  MaxD = 22, Name = "004" }, // 混合
                new { Count = 150, MinD = 10, MaxD = 30, Name = "005" }, // 稀疏
            };

            for (int i = 0; i < configs.Length; i++)
            {
                var cfg = configs[i];
                string path = Path.Combine(imageFolder, "droplet_" + cfg.Name + ".jpg");
                GenerateImage(path, cfg.Count, cfg.MinD, cfg.MaxD, random);

                var time = new DateTime(2024, 6, 27, 10, i * 5, 0);
                images.Add(Tuple.Create(time, path));
            }

            CreateDatabase(dbPath, images);
        }

        private static void GenerateImage(string path, int count, int minD, int maxD, Random random)
        {
            using (var mat = new Mat(ImageHeight, ImageWidth, MatType.CV_8UC3))
            {
                // 1. 亮背景（模拟白纸带）
                mat.SetTo(new Scalar(200, 230, 240));

                // 黑背景（模拟背光拍摄）
                //mat.SetTo(new Scalar(30, 30, 30));

                // 2. 轻微背景纹理（纸带纤维的噪声）
                using (var noise = new Mat(ImageHeight, ImageWidth, MatType.CV_8UC1))
                {
                    Cv2.Randu(noise, new Scalar(200), new Scalar(235));
                    using (var noiseColor = new Mat())
                    {
                        Cv2.CvtColor(noise, noiseColor, ColorConversionCodes.GRAY2BGR);
                        Cv2.AddWeighted(mat, 0.7, noiseColor, 0.3, 0, mat);
                    }
                }

                // 3. 撒雾滴
                for (int i = 0; i < count; i++)
                {
                    int diameter = random.Next(minD, maxD + 1);
                    int radius = Math.Max(1, diameter / 2);

                    int cx = random.Next(radius + 5, ImageWidth - radius - 5);
                    int cy = random.Next(radius + 5, ImageHeight - radius - 5);

                    int dark = random.Next(60, 150);

                    var color = new Scalar(dark, dark, dark);
                    // 亮雾滴
                    //var color = new Scalar(200, 200, 200);

                    Cv2.Circle(mat, new Point(cx, cy), radius, color, -1, LineTypes.AntiAlias);

                    // 30% 概率叠一个椭圆，模拟不规则形状
                    if (random.NextDouble() < 0.3)
                    {
                        int ea = radius + random.Next(0, 3);
                        int eb = radius - random.Next(0, Math.Max(1, radius / 2));
                        if (eb < 1) eb = 1;
                        int darker = Math.Max(30, dark - 20);
                        var ellipseColor = new Scalar(darker, darker, darker);
                        Cv2.Ellipse(mat, new Point(cx, cy), new Size(ea, eb),
                            random.Next(0, 180), 0, 360, ellipseColor, -1, LineTypes.AntiAlias);
                    }
                }

                // 4. 轻微高斯模糊（模拟扫描）
                using (var blur = new Mat())
                {
                    Cv2.GaussianBlur(mat, blur, new Size(3, 3), 0.5);
                    blur.CopyTo(mat);
                }

                Cv2.ImWrite(path, mat, new ImageEncodingParam(ImwriteFlags.JpegQuality, 92));
            }
        }

        private static void CreateDatabase(string dbPath, List<Tuple<DateTime, string>> images)
        {
            if (File.Exists(dbPath))
                File.Delete(dbPath);

            SQLiteConnection.CreateFile(dbPath);

            using (var conn = new SQLiteConnection("Data Source=" + dbPath))
            {
                conn.Open();

                string createSql = @"
CREATE TABLE ImageRecords (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Time TEXT,
    ImagePath TEXT
);";

                using (var cmd = new SQLiteCommand(createSql, conn))
                    cmd.ExecuteNonQuery();

                string insertSql = "INSERT INTO ImageRecords (Time, ImagePath) VALUES (@t, @p);";
                foreach (var item in images)
                {
                    using (var cmd = new SQLiteCommand(insertSql, conn))
                    {
                        cmd.Parameters.AddWithValue("@t", item.Item1.ToString("yyyy-MM-dd HH:mm:ss"));
                        cmd.Parameters.AddWithValue("@p", item.Item2);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }
    }
}