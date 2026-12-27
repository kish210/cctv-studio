using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using CctvStudio.Models;
using CctvStudio.Services;

namespace CctvStudio;

/// <summary>
/// ابزار تشخیصی نقشهٔ پوشش: برای یک فایل پروژهٔ JSON، وضعیت هر نمونهٔ نواحی (پوشش/زیر سطح/کور) را
/// محاسبه می‌کند، خوشه‌های نقاط کور و ضعیف را گزارش می‌دهد و یک تصویر رنگی از نتیجه می‌سازد.
/// استفاده: CctvStudio.exe --covmap project.json out.png [x0,y0,x1,y1] [scale]
/// </summary>
internal static class CovMap
{
    private sealed class Sample
    {
        public double X, Y;
        public int Zone = -1;
        public int State;      // 0 = کور، 1 = زیر سطح لازم، 2 = منطبق با سطح
        public int BestCam = -1;
        public double BestPx;
        public int CoverCount;
    }

    public static int Run(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("usage: --covmap <project.json> <out.png> [x0,y0,x1,y1] [scale]");
            return 2;
        }
        var p = ProjectStore.Load(args[1]);
        string outPng = args[2];
        int cx0 = 2300, cy0 = 340, cx1 = 4620, cy1 = 2860;
        if (args.Length > 3)
        {
            var q = args[3].Split(',');
            if (q.Length == 4)
            {
                cx0 = int.Parse(q[0]); cy0 = int.Parse(q[1]); cx1 = int.Parse(q[2]); cy1 = int.Parse(q[3]);
            }
        }
        double scale = args.Length > 4 ? double.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 0.5;

        double mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;
        var walls = CoverageEngine.BlockerSegments(p);
        var cams = p.Cameras.Where(c => c.Enabled).ToList();
        var s = p.Settings;
        double stepM = Math.Clamp(s.SampleSpacingMeters, 0.02, 2.0);
        double stepPx = stepM / mpp;

        var samples = new List<Sample>();
        var zoneReq = new List<double>();
        var sb = new StringBuilder();
        sb.AppendLine($"project: {p.Name} | cams={cams.Count} walls={walls.Count} step={stepM:0.###} m ({stepPx:0.#} px) mpp={mpp:0.00000}");
        var camCover = new int[cams.Count];
        var camBest = new int[cams.Count];

        for (int zi = 0; zi < p.Zones.Count; zi++)
        {
            var z = p.Zones[zi];
            double reqPx = Standard.RequiredPx(s, z);
            zoneReq.Add(reqPx);
            var zs = new List<Sample>();
            if (z.Points.Count >= 3)
            {
                double minX = z.Points.Min(q => q.X), maxX = z.Points.Max(q => q.X);
                double minY = z.Points.Min(q => q.Y), maxY = z.Points.Max(q => q.Y);
                double st = stepPx;
                double est = ((maxX - minX) / st + 1) * ((maxY - minY) / st + 1);
                if (est > 400_000) st *= Math.Sqrt(est / 400_000);
                for (double y = minY + st * 0.5; y <= maxY; y += st)
                {
                    for (double x = minX + st * 0.5; x <= maxX; x += st)
                    {
                        if (!Geo.PointInPolygon(x, y, z.Points)) continue;
                        var sm = new Sample { X = x, Y = y, Zone = zi };
                        bool ok = false;
                        double best = 0; int bestI = -1; int cc = 0;
                        for (int i = 0; i < cams.Count; i++)
                        {
                            var c = cams[i];
                            if (!CoverageEngine.Covers(c, x, y, mpp, walls, s)) continue;
                            ok = true; cc++;
                            if (!CoverageEngine.IsFisheye(c))
                            {
                                double dM = Math.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) * mpp;
                                double px = CoverageEngine.PxPerMeter(c, dM);
                                if (px > best) { best = px; bestI = i; }
                            }
                        }
                        sm.CoverCount = cc;
                        sm.BestCam = bestI;
                        sm.BestPx = best;
                        sm.State = !ok ? 0 : (best >= reqPx ? 2 : 1);
                        if (ok)
                        {
                            for (int i = 0; i < cams.Count; i++)
                                if (CoverageEngine.Covers(cams[i], x, y, mpp, walls, s)) camCover[i]++;
                            if (bestI >= 0) camBest[bestI]++;
                        }
                        zs.Add(sm);
                    }
                }
            }
            int n = zs.Count, cov = zs.Count(q => q.State >= 1), met = zs.Count(q => q.State == 2);
            double worst = zs.Where(q => q.State >= 1).Select(q => q.BestPx).DefaultIfEmpty(0).Min();
            double area = Geo.Area(z.Points) * mpp * mpp;
            sb.AppendLine($"zone {z.Name} [{z.Level}/{reqPx:0}px]: cone={(n > 0 ? 100.0 * cov / n : 0):0.0}% meets={(n > 0 ? 100.0 * met / n : 0):0.0}% worst={(cov > 0 ? worst : 0):0.0}px samples={n} area={area:0.0}m2 blind={n - cov} weak={cov - met}");
            // خوشه‌های کور و ضعیف
            ReportClusters(sb, zs, stepPx, mpp, "blind", 0);
            ReportClusters(sb, zs, stepPx, mpp, "weak", 1);
            samples.AddRange(zs);
        }
        int tn = samples.Count, tc = samples.Count(q => q.State >= 1), tm = samples.Count(q => q.State == 2);
        sb.AppendLine($"TOTAL: cone={(tn > 0 ? 100.0 * tc / tn : 0):0.00}% meets={(tn > 0 ? 100.0 * tm / tn : 0):0.00}% samples={tn}");
        sb.AppendLine("per-camera (covered samples / best-contribution):");
        for (int i = 0; i < cams.Count; i++)
        {
            var c = cams[i];
            sb.AppendLine($"  {c.Code,-5} ({c.X:0},{c.Y:0}) ang={c.Angle:0.#} fov={c.Fov:0.#} range={c.RangeMeters:0.#} hres={c.HRes} rack={c.RackId}: cover={camCover[i]} best={camBest[i]}");
        }
        string txt = sb.ToString();
        File.WriteAllText(outPng + ".txt", txt, new UTF8Encoding(false));
        Console.Write(txt);
        try { Render(p, samples, walls, cams, cx0, cy0, cx1, cy1, scale, outPng); }
        catch (Exception ex) { Console.WriteLine("render failed: " + ex.Message); }
        return 0;
    }

    private static void ReportClusters(StringBuilder sb, List<Sample> zs, double stepPx, double mpp, string title, int state)
    {
        var idx = new Dictionary<long, int>();
        var list = new List<Sample>();
        for (int i = 0; i < zs.Count; i++)
        {
            if (zs[i].State != state) continue;
            idx[Key(zs[i].X, zs[i].Y, stepPx)] = list.Count; list.Add(zs[i]);
        }
        if (list.Count == 0) return;
        var seen = new bool[list.Count];
        var clusters = new List<(int count, double x0, double y0, double x1, double y1)>();
        var q = new Queue<int>();
        for (int i = 0; i < list.Count; i++)
        {
            if (seen[i]) continue;
            seen[i] = true; q.Enqueue(i);
            int cnt = 0; double x0 = 1e18, y0 = 1e18, x1 = -1e18, y1 = -1e18;
            while (q.Count > 0)
            {
                int k = q.Dequeue(); var a = list[k]; cnt++;
                x0 = Math.Min(x0, a.X); y0 = Math.Min(y0, a.Y); x1 = Math.Max(x1, a.X); y1 = Math.Max(y1, a.Y);
                long kx = Key(a.X, a.Y, stepPx);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        if (idx.TryGetValue(kx + dx * 1_000_000_007L + dy, out int j) && !seen[j]) { seen[j] = true; q.Enqueue(j); }
                    }
            }
            clusters.Add((cnt, x0, y0, x1, y1));
        }
        clusters.Sort((a, b) => b.count.CompareTo(a.count));
        for (int i = 0; i < Math.Min(12, clusters.Count); i++)
        {
            var c = clusters[i];
            sb.AppendLine($"    {title} cluster #{i + 1}: n={c.count} area~{c.count * stepPx * stepPx * mpp * mpp:0.00}m2 bbox=({c.x0:0},{c.y0:0})-({c.x1:0},{c.y1:0}) center=({(c.x0 + c.x1) / 2:0},{(c.y0 + c.y1) / 2:0})");
        }
    }

    private static long Key(double x, double y, double step) => (long)Math.Round(x / step) * 1_000_000_007L + (long)Math.Round(y / step);

    private static void Render(CctvProject p, List<Sample> samples, List<Wall> walls, List<Camera> cams, int x0, int y0, int x1, int y1, double sc, string outPng)
    {
        int W = (int)((x1 - x0) * sc), H = (int)((y1 - y0) * sc);
        using var bmp = new Bitmap(W, H);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            using (var plan = ProjectStore.DecodePlan(p))
            {
                if (plan != null)
                {
                    // پس‌زمینهٔ کم‌رنگ برای خوانایی نقاط
                    var ia = new ImageAttributes();
                    ia.SetColorMatrix(new ColorMatrix(new[] { new[] { 1f, 0, 0, 0, 0 }, new[] { 0, 1f, 0, 0, 0 }, new[] { 0, 0, 1f, 0, 0 }, new[] { 0, 0, 0, 0.55f, 0 }, new[] { 0, 0, 0, 0, 1f } }));
                    g.DrawImage(plan, new Rectangle(0, 0, W, H), x0, y0, x1 - x0, y1 - y0, GraphicsUnit.Pixel, ia);
                }
            }
            double mpp = p.MetersPerPixel;
            // دیوارها و موانع
            using (var pen = new Pen(Color.FromArgb(150, 0, 0, 160), 1.2f))
                foreach (var w in walls)
                    g.DrawLine(pen, (float)((w.X1 - x0) * sc), (float)((w.Y1 - y0) * sc), (float)((w.X2 - x0) * sc), (float)((w.Y2 - y0) * sc));
            // نواحی
            var zcols = new[] { Color.FromArgb(120, 180, 230), Color.FromArgb(120, 220, 180), Color.FromArgb(230, 200, 120), Color.FromArgb(220, 160, 220), Color.FromArgb(160, 200, 250), Color.FromArgb(250, 170, 170) };
            for (int zi = 0; zi < p.Zones.Count; zi++)
            {
                var z = p.Zones[zi];
                if (z.Points.Count < 3) continue;
                var pts = z.Points.Select(q => new PointF((float)((q.X - x0) * sc), (float)((q.Y - y0) * sc))).ToArray();
                using var pen = new Pen(Color.FromArgb(40, 90, 200), 2.2f);
                g.DrawPolygon(pen, pts);
            }
            // نقاط نمونه
            float r = Math.Max(1.3f, (float)(0.5 * (0.1 / mpp) * sc));
            using var bBlind = new SolidBrush(Color.FromArgb(225, 230, 20, 20));
            using var bWeak = new SolidBrush(Color.FromArgb(215, 255, 150, 0));
            using var bOk = new SolidBrush(Color.FromArgb(150, 0, 170, 60));
            foreach (var sm in samples)
            {
                float X = (float)((sm.X - x0) * sc), Y = (float)((sm.Y - y0) * sc);
                if (X < -3 || Y < -3 || X > W + 3 || Y > H + 3) continue;
                var br = sm.State == 0 ? bBlind : (sm.State == 1 ? bWeak : bOk);
                g.FillEllipse(br, X - r, Y - r, 2 * r, 2 * r);
            }
            // مخروط دوربین‌ها
            using var conePen = new Pen(Color.FromArgb(110, 0, 110, 200), 1.3f);
            using var font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            foreach (var c in cams)
            {
                try
                {
                    var cone = CoverageEngine.BuildCone(c, mpp, walls, p.Settings);
                    var poly = cone.Polygon(mpp).Select(q => new PointF((float)((q.X - x0) * sc), (float)((q.Y - y0) * sc))).ToArray();
                    if (poly.Length > 2) g.DrawPolygon(conePen, poly);
                }
                catch { }
                float X = (float)((c.X - x0) * sc), Y = (float)((c.Y - y0) * sc);
                using var cb = new SolidBrush(Color.FromArgb(200, 0, 0));
                g.FillEllipse(cb, X - 4, Y - 4, 8, 8);
                using var tb = new SolidBrush(Color.FromArgb(160, 0, 0));
                g.DrawString(c.Code, font, tb, X + 5, Y - 14);
            }
            // واترمارک سخت‌کدشدهٔ برند روی خروجی نقشهٔ پوشش
            Brand.DrawWatermark(g, W, H, W / 1190.55f);
        }
        bmp.Save(outPng, ImageFormat.Png);
    }
}
