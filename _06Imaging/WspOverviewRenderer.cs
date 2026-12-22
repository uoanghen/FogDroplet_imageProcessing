using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Imaging
{
    public class PhysicalDropPoint
    {
        public double XCm;
        public double YCm;
        public double DiameterCm;
        public double DiameterUm;
        public double Density;
        public byte R, G, B;
    }

    public class WspOverviewData
    {
        public const double SliceWidthCm = 0.7;
        public const double BandHeightCm = 2.5;
        public const double RawWidthPx = 240.0;
        public const double RawHeightPx = 840.0;

        public List<PhysicalDropPoint> Points { get; private set; } = new List<PhysicalDropPoint>();
        public double MinXCm { get; private set; }
        public double MaxXCm { get; private set; }
        public double TotalLengthCm => Math.Max(0.1, MaxXCm - MinXCm);

        // 有效纸带纵向范围（裁剪掉黑边后的有效区域，映射到整条热力带/散点带）
        public double YMinCm { get; private set; } = 0.0;
        public double YMaxCm { get; private set; } = BandHeightCm;
        public double EffectiveYSpanCm => Math.Max(0.05, YMaxCm - YMinCm);

        // ===== 2D 热力网格（按有效纸带归一化纵向） =====
        public bool HasHeatData { get; private set; }
        public double HeatDxCm { get; private set; } = 0.25;
        public int HeatCols { get; private set; }
        public int HeatRows { get; private set; } = 25;
        public double[] HeatGrid { get; private set; } = new double[0];
        public double[] HeatIntegral { get; private set; } = new double[0];

        public bool HasData => Points.Count > 0 || HasHeatData;

        public static WspOverviewData Build(List<AnalysisResult> results)
        {
            var data = new WspOverviewData();
            if (results == null || results.Count == 0) return data;

            var valid = results
                .Where(r => r.Position.HasValue)
                .OrderBy(r => r.Position.Value)
                .ToList();

            if (valid.Count == 0) return data;

            double minPos = valid.First().Position.Value;
            double maxPos = valid.Last().Position.Value;

            data.MinXCm = minPos - SliceWidthCm / 2.0;
            data.MaxXCm = maxPos + SliceWidthCm / 2.0;

            // =================  物理坐标去重（0.45mm 容差） =================
            const double dedupDistCm = 0.045;
            const double dedupCellCm = 0.045;
            var grid = new Dictionary<long, List<int>>();
            var rawPoints = new List<PhysicalDropPoint>();

            foreach (var res in valid)
            {
                if (res.Droplets == null) continue;

                foreach (var d in res.Droplets)
                {
                    double localXcm = (d.CenterX / RawWidthPx - 0.5) * SliceWidthCm;
                    double gx = res.Position.Value + localXcm;
                    double gy = (d.CenterY / RawHeightPx) * BandHeightCm;

                    if (gy < 0) gy = 0;
                    if (gy > BandHeightCm) gy = BandHeightCm;

                    double diaCm = d.DiameterUm > 0
                        ? d.DiameterUm / 10000.0
                        : (d.DiameterPx / RawWidthPx * SliceWidthCm);
                    if (diaCm <= 0) diaCm = 0.01;

                    int cx = (int)Math.Floor(gx / dedupCellCm);
                    int cy = (int)Math.Floor(gy / dedupCellCm);

                    bool dup = false;
                    for (int dx = -1; dx <= 1 && !dup; dx++)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            long key = MakeKey(cx + dx, cy + dy);
                            if (grid.TryGetValue(key, out var list))
                            {
                                foreach (var idx in list)
                                {
                                    var p = rawPoints[idx];
                                    double ddx = p.XCm - gx;
                                    double ddy = p.YCm - gy;
                                    if (ddx * ddx + ddy * ddy <= dedupDistCm * dedupDistCm)
                                    {
                                        dup = true;
                                        break;
                                    }
                                }
                            }
                            if (dup) break;
                        }
                    }

                    if (dup) continue;

                    int newIdx = rawPoints.Count;
                    rawPoints.Add(new PhysicalDropPoint
                    {
                        XCm = gx,
                        YCm = gy,
                        DiameterCm = diaCm,
                        DiameterUm = d.DiameterUm
                    });

                    long ownKey = MakeKey(cx, cy);
                    if (!grid.TryGetValue(ownKey, out var ownList))
                    {
                        ownList = new List<int>();
                        grid[ownKey] = ownList;
                    }
                    ownList.Add(newIdx);
                }
            }

            // =================  计算有效纸带纵向范围（去掉黑边空白） =================
            if (rawPoints.Count > 0)
            {
                double yMin = rawPoints.Min(p => p.YCm);
                double yMax = rawPoints.Max(p => p.YCm);
                double span = yMax - yMin;

                // 加少量边缘余量，避免紧贴边界的雾滴被裁掉
                double padding = Math.Max(0.025, span * 0.015);
                yMin -= padding;
                yMax += padding;

                if (yMax - yMin < 0.8)
                {
                    double mid = (yMin + yMax) * 0.5;
                    yMin = mid - 0.4;
                    yMax = mid + 0.4;
                }

                yMin = Math.Max(0.0, yMin);
                yMax = Math.Min(BandHeightCm, yMax);

                if (yMax - yMin < 0.2)
                    yMax = Math.Min(BandHeightCm, yMin + 0.2);

                data.YMinCm = yMin;
                data.YMaxCm = yMax;
            }

            // =================  绝对局部密度（1cm² 邻域）与配色 =================
            const double densCell = 0.125;
            var densCounts = new Dictionary<long, int>();

            foreach (var p in rawPoints)
            {
                int cx = (int)Math.Floor(p.XCm / densCell);
                int cy = (int)Math.Floor(p.YCm / densCell);
                long k = MakeKey(cx, cy);
                if (!densCounts.ContainsKey(k)) densCounts[k] = 0;
                densCounts[k]++;
            }

            const double densRadius = 0.564;
            int maxSteps = (int)Math.Ceiling(densRadius / densCell);

            foreach (var p in rawPoints)
            {
                int cx = (int)Math.Floor(p.XCm / densCell);
                int cy = (int)Math.Floor(p.YCm / densCell);
                int count = 0;

                for (int dx = -maxSteps; dx <= maxSteps; dx++)
                {
                    for (int dy = -maxSteps; dy <= maxSteps; dy++)
                    {
                        double dist2 = (dx * densCell) * (dx * densCell) + (dy * densCell) * (dy * densCell);
                        if (dist2 > densRadius * densRadius) continue;

                        long k = MakeKey(cx + dx, cy + dy);
                        if (densCounts.TryGetValue(k, out int c)) count += c;
                    }
                }

                p.Density = count;
                GetDensityColorAbsolute(count, out byte r, out byte g, out byte b);
                p.R = r;
                p.G = g;
                p.B = b;
            }

            data.Points = rawPoints.OrderBy(p => p.XCm).ToList();

            // =================  2D 热力网格（按有效纸带纵向归一化） =================
            if (rawPoints.Count > 0)
            {
                data.HeatDxCm = 0.25;
                data.HeatRows = 25; // 把有效纸带高度分成 25 行

                double totalLen = data.TotalLengthCm;
                data.HeatCols = Math.Max(1, (int)Math.Ceiling(totalLen / data.HeatDxCm) + 1);

                var hGrid = new double[data.HeatCols * data.HeatRows];

                double effSpanCm = data.EffectiveYSpanCm;
                double cellHeightCm = effSpanCm / data.HeatRows;
                double cellAreaCm2 = data.HeatDxCm * Math.Max(0.01, cellHeightCm);

                foreach (var p in rawPoints)
                {
                    int c = (int)Math.Floor((p.XCm - data.MinXCm) / data.HeatDxCm);

                    double yNorm = (p.YCm - data.YMinCm) / effSpanCm;
                    if (yNorm < 0) yNorm = 0;
                    if (yNorm > 0.999999) yNorm = 0.999999;

                    int r = (int)Math.Floor(yNorm * data.HeatRows);

                    if (c < 0) c = 0;
                    if (c >= data.HeatCols) c = data.HeatCols - 1;
                    if (r < 0) r = 0;
                    if (r >= data.HeatRows) r = data.HeatRows - 1;

                    double radiusCm = p.DiameterCm * 0.5;
                    double areaCm2 = Math.PI * radiusCm * radiusCm;

                    hGrid[r * data.HeatCols + c] += areaCm2 / cellAreaCm2 * 100.0;
                }

                data.HeatGrid = hGrid;
                data.HeatIntegral = BuildIntegral(hGrid, data.HeatCols, data.HeatRows);
                data.HasHeatData = true;
            }

            return data;
        }

        private static double[] BuildIntegral(double[] grid, int cols, int rows)
        {
            int stride = cols + 1;
            var integral = new double[(rows + 1) * stride];

            for (int r = 0; r < rows; r++)
            {
                double rowSum = 0;
                int gridRow = r * cols;
                int prevRow = r * stride;
                int curRow = (r + 1) * stride;

                for (int c = 0; c < cols; c++)
                {
                    rowSum += grid[gridRow + c];
                    integral[curRow + c + 1] = integral[prevRow + c + 1] + rowSum;
                }
            }

            return integral;
        }

        private static double RectSum(double[] integral, int stride, int c0, int c1, int r0, int r1)
        {
            return integral[r1 * stride + c1]
                 - integral[r0 * stride + c1]
                 - integral[r1 * stride + c0]
                 + integral[r0 * stride + c0];
        }

        private static long MakeKey(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }

        private static void GetDensityColorAbsolute(double count, out byte r, out byte g, out byte b)
        {
            if (count <= 0)
            {
                r = 255; g = 255; b = 255;
                return;
            }

            double[] sx = { 0, 1, 10, 20, 35, 50, 80, 100 };
            int[,] rgb =
            {
                { 255, 255, 255 },
                { 180, 255, 190 },
                { 127, 255, 127 },
                { 0, 255, 0 },
                { 127, 255, 0 },
                { 255, 255, 0 },
                { 255, 0, 0 },
                { 128, 0, 128 }
            };

            if (count <= 0) { r = 255; g = 255; b = 255; return; }
            if (count >= 100) { r = 128; g = 0; b = 128; return; }

            for (int i = 0; i < sx.Length - 1; i++)
            {
                if (count >= sx[i] && count <= sx[i + 1])
                {
                    double t = (count - sx[i]) / (sx[i + 1] - sx[i]);
                    r = (byte)Math.Round(rgb[i, 0] * (1 - t) + rgb[i + 1, 0] * t);
                    g = (byte)Math.Round(rgb[i, 1] * (1 - t) + rgb[i + 1, 1] * t);
                    b = (byte)Math.Round(rgb[i, 2] * (1 - t) + rgb[i + 1, 2] * t);
                    return;
                }
            }

            r = 128; g = 0; b = 128;
        }

        // ================= 控件1：全景散点图 =================

        public static BitmapSource RenderOverviewViewport(
            WspOverviewData data,
            double offsetCm,
            double spanCm,
            int width,
            int height,
            int paddingY,
            int bandHeight)
        {
            if (width < 10) width = 10;
            if (height < 10) height = 10;

            var pixels = new byte[width * height * 4];
            byte bgB = 247, bgG = 245, bgR = 244;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = bgB;
                pixels[i + 1] = bgG;
                pixels[i + 2] = bgR;
                pixels[i + 3] = 255;
            }

            int y0 = Math.Max(0, paddingY);
            int y1 = Math.Min(height, paddingY + bandHeight);

            for (int y = y0; y < y1; y++)
            {
                int row = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    int idx = row + x * 4;
                    pixels[idx] = 255;
                    pixels[idx + 1] = 255;
                    pixels[idx + 2] = 255;
                    pixels[idx + 3] = 255;
                }
            }

            if (data != null && data.Points.Count > 0 && spanCm > 0)
            {
                double pxPerCm = width / spanCm;
                double startCm = offsetCm - 0.2;
                double endCm = offsetCm + spanCm + 0.2;

                int lo = LowerBound(data.Points, startCm);
                int hi = LowerBound(data.Points, endCm);

                double effYSpan = data.EffectiveYSpanCm;

                if (pxPerCm >= 8.0)
                {
                    for (int i = lo; i < hi; i++)
                    {
                        var p = data.Points[i];
                        double sx = (p.XCm - offsetCm) * pxPerCm;

                        double yNorm = (p.YCm - data.YMinCm) / effYSpan;
                        if (yNorm < 0) yNorm = 0;
                        if (yNorm > 1) yNorm = 1;
                        double sy = paddingY + yNorm * bandHeight;

                        if (sx < -10 || sx > width + 10) continue;

                        double rr = 1.2 + Math.Min(4.8, p.DiameterUm / 90.0);
                        int rad = (int)Math.Round(rr);
                        if (rad < 1) rad = 1;

                        DrawCircle(
                            pixels, width, height,
                            (int)Math.Round(sx), (int)Math.Round(sy),
                            rad, p.B, p.G, p.R, y0, y1);
                    }
                }
                else
                {
                    int cellPx = pxPerCm < 0.5 ? 6 : (pxPerCm < 2.0 ? 5 : 3);
                    int cols = width / cellPx + 1;
                    int rows = Math.Max(1, bandHeight / cellPx + 1);
                    int nCells = cols * rows;

                    int[] counts = new int[nCells];
                    double[] sumX = new double[nCells];
                    double[] sumY = new double[nCells];
                    double[] maxDens = new double[nCells];

                    for (int i = lo; i < hi; i++)
                    {
                        var p = data.Points[i];
                        double sx = (p.XCm - offsetCm) * pxPerCm;

                        double yNorm = (p.YCm - data.YMinCm) / effYSpan;
                        if (yNorm < 0) yNorm = 0;
                        if (yNorm > 1) yNorm = 1;
                        double sy = paddingY + yNorm * bandHeight;

                        if (sx < 0 || sx >= width) continue;

                        int c = (int)(sx / cellPx);
                        int r = (int)((sy - paddingY) / cellPx);
                        if (c < 0) c = 0;
                        if (c >= cols) c = cols - 1;
                        if (r < 0) r = 0;
                        if (r >= rows) r = rows - 1;

                        int idx = c * rows + r;
                        counts[idx]++;
                        sumX[idx] += sx;
                        sumY[idx] += sy;
                        if (p.Density > maxDens[idx]) maxDens[idx] = p.Density;
                    }

                    var items = new List<CellItem>();
                    for (int idx = 0; idx < nCells; idx++)
                    {
                        int cnt = counts[idx];
                        if (cnt <= 0) continue;

                        items.Add(new CellItem
                        {
                            X = (int)Math.Round(sumX[idx] / cnt),
                            Y = (int)Math.Round(sumY[idx] / cnt),
                            Count = cnt,
                            MaxDensity = maxDens[idx]
                        });
                    }

                    items.Sort((a, b) => a.MaxDensity.CompareTo(b.MaxDensity));

                    foreach (var item in items)
                    {
                        GetDensityColorAbsolute(item.MaxDensity, out byte r, out byte g, out byte b);
                        int rad = item.Count <= 2 ? 1 : (cellPx >= 5 ? 2 : 1);

                        DrawCircle(pixels, width, height, item.X, item.Y, rad, b, g, r, y0, y1);
                    }
                }
            }

            var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
            bmp.Freeze();
            return bmp;
        }

        private struct CellItem
        {
            public int X, Y, Count;
            public double MaxDensity;
        }

        // ================= 控件2：2D 物理热力图 =================

        public static BitmapSource RenderHeatmapViewport(
            WspOverviewData data,
            double offsetCm,
            double spanCm,
            int width,
            int height,
            int paddingY,
            int bandHeight)
        {
            if (width < 10) width = 10;
            if (height < 10) height = 10;

            var pixels = new byte[width * height * 4];
            byte bgB = 247, bgG = 245, bgR = 244;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = bgB;
                pixels[i + 1] = bgG;
                pixels[i + 2] = bgR;
                pixels[i + 3] = 255;
            }

            int y0 = Math.Max(0, paddingY);
            int y1 = Math.Min(height, paddingY + bandHeight);

            HeatColorAbsolute(0, out byte zeroR, out byte zeroG, out byte zeroB);

            for (int y = y0; y < y1; y++)
            {
                int row = y * width * 4;
                for (int x = 0; x < width; x++)
                {
                    int idx = row + x * 4;
                    pixels[idx] = zeroB;
                    pixels[idx + 1] = zeroG;
                    pixels[idx + 2] = zeroR;
                    pixels[idx + 3] = 255;
                }
            }

            int bH = y1 - y0;
            if (bH <= 0) return BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);

            if (data == null || !data.HasHeatData || spanCm <= 0 ||
                data.HeatIntegral == null || data.HeatIntegral.Length == 0)
            {
                var emptyBmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
                emptyBmp.Freeze();
                return emptyBmp;
            }

            //  按屏幕列汇总物理网格各行的覆盖率
            var colProfile = new double[width * data.HeatRows];
            int stride = data.HeatCols + 1;

            for (int x = 0; x < width; x++)
            {
                double xCm0 = offsetCm + (x / (double)width) * spanCm;
                double xCm1 = offsetCm + ((x + 1) / (double)width) * spanCm;

                double cf0 = (xCm0 - data.MinXCm) / data.HeatDxCm;
                double cf1 = (xCm1 - data.MinXCm) / data.HeatDxCm;

                if (cf1 - cf0 >= 1.0)
                {
                    int c0 = (int)Math.Floor(cf0);
                    int c1 = (int)Math.Ceiling(cf1);
                    if (c0 < 0) c0 = 0;
                    if (c1 > data.HeatCols) c1 = data.HeatCols;
                    if (c1 <= c0) c1 = Math.Min(data.HeatCols, c0 + 1);
                    if (c0 >= data.HeatCols) c0 = data.HeatCols - 1;

                    double inv = 1.0 / Math.Max(1, c1 - c0);

                    for (int r = 0; r < data.HeatRows; r++)
                    {
                        double sum = RectSum(data.HeatIntegral, stride, c0, c1, r, r + 1);
                        colProfile[x * data.HeatRows + r] = sum * inv;
                    }
                }
                else
                {
                    double cf = (cf0 + cf1) * 0.5;
                    int c0 = (int)Math.Floor(cf - 0.5);
                    double fc = (cf - 0.5) - c0;

                    int cA = Clamp(c0, 0, data.HeatCols - 1);
                    int cB = Clamp(c0 + 1, 0, data.HeatCols - 1);

                    for (int r = 0; r < data.HeatRows; r++)
                    {
                        double vA = data.HeatGrid[r * data.HeatCols + cA];
                        double vB = data.HeatGrid[r * data.HeatCols + cB];
                        colProfile[x * data.HeatRows + r] = vA * (1 - fc) + vB * fc;
                    }
                }
            }

            //  有效纸带高度归一化后铺满整条热力带
            var screenField = new double[width * bH];

            for (int localRow = 0; localRow < bH; localRow++)
            {
                double ty = (localRow + 0.5) / bH;
                double rf = ty * data.HeatRows - 0.5;

                int r0 = (int)Math.Floor(rf);
                double fr = rf - r0;

                int rA = Clamp(r0, 0, data.HeatRows - 1);
                int rB = Clamp(r0 + 1, 0, data.HeatRows - 1);

                int rowOffset = localRow * width;

                for (int x = 0; x < width; x++)
                {
                    double vA = colProfile[x * data.HeatRows + rA];
                    double vB = colProfile[x * data.HeatRows + rB];
                    screenField[rowOffset + x] = vA * (1 - fr) + vB * fr;
                }
            }

            //  屏幕空间 2D 平滑
            int blurX = Math.Max(2, Math.Min(30, (int)(width * 0.012)));
            int blurY = Math.Max(1, Math.Min(12, (int)(bH * 0.04)));

            BoxBlur2D(screenField, width, bH, blurX, blurY);
            BoxBlur2D(screenField, width, bH, blurX, blurY);

            //  绝对覆盖率色标
            for (int localRow = 0; localRow < bH; localRow++)
            {
                int y = y0 + localRow;
                int rowOffset = localRow * width;
                int pixelRow = y * width * 4;

                for (int x = 0; x < width; x++)
                {
                    double covPercent = screenField[rowOffset + x];
                    if (covPercent < 0) covPercent = 0;

                    HeatColorAbsolute(covPercent, out byte r, out byte g, out byte b);

                    int idx = pixelRow + x * 4;
                    pixels[idx] = b;
                    pixels[idx + 1] = g;
                    pixels[idx + 2] = r;
                    pixels[idx + 3] = 255;
                }
            }

            var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
            bmp.Freeze();
            return bmp;
        }

        private static void HeatColorAbsolute(double covPercent, out byte r, out byte g, out byte b)
        {
            double[] sx = { 0.0, 0.10, 0.30, 0.60, 1.20, 2.00, 3.00 };
            int[,] rgb =
            {
                { 8, 12, 120 },
                { 0, 90, 255 },
                { 0, 235, 255 },
                { 0, 255, 90 },
                { 255, 255, 0 },
                { 255, 0, 0 },
                { 160, 0, 110 }
            };

            if (covPercent <= 0)
            {
                r = (byte)rgb[0, 0];
                g = (byte)rgb[0, 1];
                b = (byte)rgb[0, 2];
                return;
            }

            if (covPercent >= sx[sx.Length - 1])
            {
                r = (byte)rgb[sx.Length - 1, 0];
                g = (byte)rgb[sx.Length - 1, 1];
                b = (byte)rgb[sx.Length - 1, 2];
                return;
            }

            for (int i = 0; i < sx.Length - 1; i++)
            {
                if (covPercent >= sx[i] && covPercent <= sx[i + 1])
                {
                    double t = (covPercent - sx[i]) / (sx[i + 1] - sx[i]);
                    r = (byte)Math.Round(rgb[i, 0] * (1 - t) + rgb[i + 1, 0] * t);
                    g = (byte)Math.Round(rgb[i, 1] * (1 - t) + rgb[i + 1, 1] * t);
                    b = (byte)Math.Round(rgb[i, 2] * (1 - t) + rgb[i + 1, 2] * t);
                    return;
                }
            }

            r = (byte)rgb[sx.Length - 1, 0];
            g = (byte)rgb[sx.Length - 1, 1];
            b = (byte)rgb[sx.Length - 1, 2];
        }

        private static void BoxBlur2D(double[] data, int width, int height, int rx, int ry)
        {
            if (data == null || data.Length == 0) return;

            if (rx > 0)
            {
                var temp = new double[data.Length];
                int win = rx * 2 + 1;

                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    double sum = 0;

                    for (int i = -rx; i <= rx; i++)
                        sum += data[row + Clamp(i, 0, width - 1)];

                    for (int x = 0; x < width; x++)
                    {
                        temp[row + x] = sum / win;

                        int removeIdx = row + Clamp(x - rx, 0, width - 1);
                        int addIdx = row + Clamp(x + rx + 1, 0, width - 1);
                        sum += data[addIdx] - data[removeIdx];
                    }
                }

                Array.Copy(temp, data, data.Length);
            }

            if (ry > 0)
            {
                var temp = new double[data.Length];
                int win = ry * 2 + 1;

                for (int x = 0; x < width; x++)
                {
                    double sum = 0;

                    for (int i = -ry; i <= ry; i++)
                        sum += data[Clamp(i, 0, height - 1) * width + x];

                    for (int y = 0; y < height; y++)
                    {
                        temp[y * width + x] = sum / win;

                        int removeIdx = Clamp(y - ry, 0, height - 1) * width + x;
                        int addIdx = Clamp(y + ry + 1, 0, height - 1) * width + x;
                        sum += data[addIdx] - data[removeIdx];
                    }
                }

                Array.Copy(temp, data, data.Length);
            }
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static int LowerBound(List<PhysicalDropPoint> points, double x)
        {
            int lo = 0, hi = points.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (points[mid].XCm < x) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        private static void DrawCircle(
            byte[] pixels, int width, int height,
            int cx, int cy, int r,
            byte b, byte g, byte red,
            int clipY0, int clipY1)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int y = cy + dy;
                if (y < clipY0 || y >= clipY1 || y < 0 || y >= height) continue;

                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r * r) continue;

                    int x = cx + dx;
                    if (x < 0 || x >= width) continue;

                    int idx = (y * width + x) * 4;
                    pixels[idx] = b;
                    pixels[idx + 1] = g;
                    pixels[idx + 2] = red;
                    pixels[idx + 3] = 255;
                }
            }
        }
    }
}