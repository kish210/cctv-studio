using CctvStudio.Models;

namespace CctvStudio.Services;

/// <summary>هندسهٔ مخروط دید یک دوربین (با برش توسط دیوارها/موانع).</summary>
public sealed class ConeGeometry
{
    public Camera Camera = null!;
    public double InnerM, OuterM;
    public bool Fisheye;
    public double[] Angles = Array.Empty<double>();   // درجه
    public double[] LenM = Array.Empty<double>();     // طول هر پرتو بر حسب متر (پس از برخورد با دیوار و محدود به برد)

    /// <summary>چندضلعی مخروط (مختصات پیکسل پلان) با شعاع بیرونی/درونی دلخواه.</summary>
    public List<Pt> Polygon(double mpp, double outerMeters = -1, double innerMeters = -1)
    {
        double rIn = innerMeters >= 0 ? innerMeters : InnerM;
        double rOut = outerMeters >= 0 ? outerMeters : OuterM;
        int n = Angles.Length;
        var outer = new List<Pt>(n);
        var inner = new List<Pt>(n);
        for (int i = 0; i < n; i++)
        {
            double len = Math.Min(LenM[i], rOut);
            double a = Angles[i] * Geo.Deg2Rad;
            double dx = Math.Cos(a), dy = Math.Sin(a);
            outer.Add(new Pt(Camera.X + dx * len / mpp, Camera.Y + dy * len / mpp));
            double li = Math.Min(rIn, len);
            inner.Add(new Pt(Camera.X + dx * li / mpp, Camera.Y + dy * li / mpp));
        }
        var poly = new List<Pt>(n * 2 + 2);
        if (rIn <= 1e-6)
        {
            poly.Add(new Pt(Camera.X, Camera.Y));
            poly.AddRange(outer);
        }
        else
        {
            poly.AddRange(outer);
            for (int i = n - 1; i >= 0; i--) poly.Add(inner[i]);
        }
        return poly;
    }
}

public sealed class ZoneCoverage
{
    public string ZoneId { get; set; } = "";
    public string ZoneName { get; set; } = "";
    public int Samples { get; set; }
    public int Covered { get; set; }
    public double AreaM2 { get; set; }
    public double Percent => Samples > 0 ? 100.0 * Covered / Samples : 0;
    public List<Pt> BlindPoints { get; set; } = new();
    public double CoveredAreaM2 => AreaM2 * Percent / 100.0;

    // ---- انطباق با سطح کیفیت تصویر (IEC 62676-4) ----
    /// <summary>کلید سطح موردنیاز ناحیه</summary>
    public string LevelKey { get; set; } = "";
    public string LevelName { get; set; } = "";
    /// <summary>تراکم لازم (پیکسل افقی بر متر)؛ صفر = بدون الزام سطحی</summary>
    public double RequiredPx { get; set; }
    /// <summary>تعداد نقاط نمونه که دست‌کم یک دوربین (غیر فیش‌آی) در آن‌ها تراکم لازم را تأمین می‌کند</summary>
    public int Meets { get; set; }
    /// <summary>درصد نمونه‌های منطبق با سطح موردنیاز</summary>
    public double MeetsPercent => Samples > 0 ? 100.0 * Meets / Samples : 0;
    public double MeetsAreaM2 => AreaM2 * MeetsPercent / 100.0;
    /// <summary>کم‌ترین تراکم ثبت‌شده در نقاط پوشش‌داده‌شده (px/m)</summary>
    public double WorstPx { get; set; }
    /// <summary>نقاطی که پوشش مخروطی دارند ولی تراکم آن‌ها به سطح موردنیاز نمی‌رسد (برای رسم روی پلان)</summary>
    public List<Pt> WeakPoints { get; set; } = new();
    /// <summary>درصد نمونه‌های منطبق با هر یک از سطح‌های استاندارد فعال (هم‌ترتیب با Standard.LevelsFor)</summary>
    public List<double> LevelPercents { get; set; } = new();
    public List<string> LevelNames { get; set; } = new();
    public int LevelMeets(int index) => Samples > 0 && index >= 0 && index < LevelPercents.Count ? (int)Math.Round(LevelPercents[index] * Samples / 100.0) : 0;
}

public sealed class CoverageResult
{
    public List<ZoneCoverage> Zones { get; set; } = new();
    public int TotalSamples => Zones.Sum(z => z.Samples);
    public int TotalCovered => Zones.Sum(z => z.Covered);
    public double TotalPercent => TotalSamples > 0 ? 100.0 * TotalCovered / TotalSamples : 0;
    public double TotalAreaM2 => Zones.Sum(z => z.AreaM2);
    public double CoveredAreaM2 => Zones.Sum(z => z.CoveredAreaM2);
    public int TotalMeets => Zones.Sum(z => z.Meets);
    public double TotalMeetsPercent => TotalSamples > 0 ? 100.0 * TotalMeets / TotalSamples : 0;
    public double MeetsAreaM2 => Zones.Sum(z => z.MeetsAreaM2);
    public ZoneCoverage? Find(string? zoneId) => zoneId == null ? null : Zones.FirstOrDefault(z => z.ZoneId == zoneId);
}

public static class CoverageEngine
{
    /// <summary>گوشه‌های چهارگوشهٔ مانع در مختصات پیکسل پلان (ساعت‌گرد از بالا-چپ محلی).</summary>
    public static Pt[] ObstacleCorners(Obstacle o, double mpp)
    {
        double hw = Math.Max(0.01, o.Width) / mpp / 2.0, hd = Math.Max(0.01, o.Depth) / mpp / 2.0;
        double a = o.Angle * Geo.Deg2Rad, c = Math.Cos(a), s = Math.Sin(a);
        var local = new[] { (-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd) };
        var res = new Pt[4];
        for (int i = 0; i < 4; i++)
        {
            double lx = local[i].Item1, ly = local[i].Item2;
            res[i] = new Pt(o.X + lx * c - ly * s, o.Y + lx * s + ly * c);
        }
        return res;
    }

    /// <summary>همهٔ پاره‌خط‌های مسدودکنندهٔ دید: دیوارهای ترسیم‌شده + چهار ضلع هر مانع مستطیلی.</summary>
    public static List<Wall> BlockerSegments(CctvProject p)
    {
        var list = new List<Wall>(p.Walls.Count + p.Obstacles.Count * 4);
        list.AddRange(p.Walls);
        double mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;
        foreach (var o in p.Obstacles)
        {
            var c = ObstacleCorners(o, mpp);
            for (int i = 0; i < 4; i++)
                list.Add(new Wall { Id = o.Id + ":" + i, X1 = c[i].X, Y1 = c[i].Y, X2 = c[(i + 1) % 4].X, Y2 = c[(i + 1) % 4].Y });
        }
        return list;
    }

    public static bool IsFisheye(Camera c) => c.Fov >= 355 || (c.Kind ?? "").Contains("فیش");

    /// <summary>تعداد پیکسل افقی حسگر: اگر HRes (از دیتاشیت) وارد شده باشد همان، وگرنه بر مبنای مگاپیکسل (نسبت ۱۶:۹)</summary>
    public static double HorizontalPixels(Camera c) => c.HRes > 0 ? c.HRes : Math.Sqrt(Math.Max(c.Megapixels, 1) * 1_000_000.0 * 16.0 / 9.0);

    /// <summary>تراکم پیکسل افقی بر متر در فاصلهٔ داده‌شده: HRes ÷ (2·d·tan(HFOV÷2)).</summary>
    public static double PxPerMeter(Camera c, double distMeters)
    {
        if (IsFisheye(c) || distMeters <= 1e-6) return 0;
        double half = Math.Clamp(c.Fov, 1, 179) * Geo.Deg2Rad / 2.0;
        return HorizontalPixels(c) / (2.0 * distMeters * Math.Tan(half));
    }

    /// <summary>فاصله‌ای که در آن تراکم پیکسل به آستانهٔ DORI می‌رسد (متر).</summary>
    public static double DoriDistance(Camera c, double pxPerMeter)
    {
        if (IsFisheye(c) || pxPerMeter <= 0) return 0;
        double half = Math.Clamp(c.Fov, 1, 179) * Geo.Deg2Rad / 2.0;
        return HorizontalPixels(c) / (2.0 * Math.Tan(half) * pxPerMeter);
    }

    /// <summary>شعاع درونی (ناحیه کور پایه) و بیرونی پوشش مفید بر حسب متر. اگر شیب صفر باشد: (0, برد).</summary>
    public static (double inner, double outer) RadiiMeters(Camera c, ProjectSettings? s = null)
    {
        double range = Math.Max(0.1, c.RangeMeters);
        if (c.TiltDown <= 0.05) return (0, range);
        double hfov = Math.Clamp(c.Fov, 1, 179);
        double vfov = 2.0 * Math.Atan(Math.Tan(hfov * Geo.Deg2Rad / 2.0) * 9.0 / 16.0);
        double tilt = c.TiltDown * Geo.Deg2Rad;
        double h = Math.Max(0.1, c.MountHeight);
        double bottom = Math.Min(tilt + vfov / 2.0, 89.5 * Geo.Deg2Rad);
        double inner = h / Math.Tan(bottom);
        double top = tilt - vfov / 2.0;
        double outerGround = top > 0.2 * Geo.Deg2Rad ? h / Math.Tan(top) : double.PositiveInfinity;
        double outer = Math.Min(range, outerGround);
        if (outer < inner + 0.05) outer = inner + 0.05;
        return (inner, outer);
    }

    /// <summary>ساخت هندسهٔ مخروط دید با برش پرتوها روی دیوارها/موانع.</summary>
    public static ConeGeometry BuildCone(Camera c, double mpp, IList<Wall> walls, ProjectSettings? s = null)
    {
        var (rIn, rOut) = RadiiMeters(c, s);
        bool fish = IsFisheye(c);
        double fov = fish ? 360 : Math.Clamp(c.Fov, 5, 359);
        double start = fish ? 0 : c.Angle - fov / 2.0;
        int n = fish ? 96 : Math.Clamp((int)Math.Ceiling(fov / 2.5), 24, 170);
        var angles = new double[n + 1];
        var lens = new double[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double a = start + fov * i / n;
            angles[i] = a;
            double dx = Math.Cos(a * Geo.Deg2Rad), dy = Math.Sin(a * Geo.Deg2Rad);
            double len = rOut;
            for (int w = 0; w < walls.Count; w++)
            {
                var wl = walls[w];
                if (Geo.RaySegment(c.X, c.Y, dx, dy, wl.X1, wl.Y1, wl.X2, wl.Y2, out double t, out _))
                {
                    double hm = t * mpp;
                    if (hm < len) len = hm;
                }
            }
            lens[i] = len;
        }
        return new ConeGeometry { Camera = c, InnerM = rIn, OuterM = rOut, Fisheye = fish, Angles = angles, LenM = lens };
    }

    /// <summary>آیا نقطهٔ (x,y) در پیکسل پلان تحت پوشش دوربین است؟</summary>
    public static bool Covers(Camera c, double x, double y, double mpp, IList<Wall> walls, ProjectSettings? s = null)
    {
        if (!c.Enabled) return false;
        var (rIn, rOut) = RadiiMeters(c, s);
        double dx = x - c.X, dy = y - c.Y;
        double distPx = Math.Sqrt(dx * dx + dy * dy);
        if (distPx < 1e-9) return false;
        double distM = distPx * mpp;
        if (distM < rIn || distM > rOut) return false;
        if (!IsFisheye(c))
        {
            double a = Math.Atan2(dy, dx) * Geo.Rad2Deg;
            if (Math.Abs(Geo.Norm180(a - c.Angle)) > c.Fov / 2.0 + 1e-6) return false;
        }
        if (walls.Count > 0)
        {
            // پرتو تا نقطه: اگر دیواری پیش از نقطه قطع کند، پوشش وجود ندارد
            for (int i = 0; i < walls.Count; i++)
            {
                var w = walls[i];
                if (Geo.RaySegment(c.X, c.Y, dx, dy, w.X1, w.Y1, w.X2, w.Y2, out double t, out _) && t < 1.0)
                    return false;
            }
        }
        return true;
    }

    public static double ConeAreaM2(Camera c, double mpp, IList<Wall> walls, ProjectSettings? s = null)
    {
        var cone = BuildCone(c, mpp, walls, s);
        return Geo.Area(cone.Polygon(mpp)) * mpp * mpp;
    }

    /// <summary>راستری‌سازی مخروط‌های دید روی نواحی پوشش و محاسبهٔ درصد پوشش هر ناحیه.</summary>
    public static CoverageResult ComputeZones(CctvProject p, CancellationToken ct = default)
    {
        var result = new CoverageResult();
        double mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;
        var walls = BlockerSegments(p);   // دیوارها + موانع (ستون/میز/کنسول) دید را می‌بندند
        var cams = p.Cameras.Where(c => c.Enabled).ToList();
        var s = p.Settings;
        double stepM = Math.Clamp(s.SampleSpacingMeters, 0.02, 2.0);
        var levels = Standard.LevelsFor(s);

        foreach (var z in p.Zones)
        {
            ct.ThrowIfCancellationRequested();
            var req = Standard.Find(s, z.Level);
            double reqPx = Standard.RequiredPx(s, z);
            var zc = new ZoneCoverage { ZoneId = z.Id, ZoneName = z.Name, LevelKey = req?.Key ?? "", LevelName = req?.Name ?? "", RequiredPx = reqPx };
            foreach (var lv in levels) { zc.LevelNames.Add(lv.Name); zc.LevelPercents.Add(0); }
            if (z.Points.Count < 3) { result.Zones.Add(zc); continue; }
            zc.AreaM2 = Geo.Area(z.Points) * mpp * mpp;
            double minX = z.Points.Min(q => q.X), maxX = z.Points.Max(q => q.X);
            double minY = z.Points.Min(q => q.Y), maxY = z.Points.Max(q => q.Y);
            double stepPx = stepM / mpp;
            double est = ((maxX - minX) / stepPx + 1) * ((maxY - minY) / stepPx + 1);
            if (est > 400_000) stepPx *= Math.Sqrt(est / 400_000); // سقف تعداد نمونه برای پلان‌های بزرگ

            var blind = new List<Pt>();
            var weak = new List<Pt>();
            var lvlCount = new int[levels.Count];
            int total = 0, covered = 0, uncovered = 0, meets = 0;
            double worst = double.PositiveInfinity;
            for (double y = minY + stepPx * 0.5; y <= maxY; y += stepPx)
            {
                for (double x = minX + stepPx * 0.5; x <= maxX; x += stepPx)
                {
                    if (!Geo.PointInPolygon(x, y, z.Points)) continue;
                    total++;
                    bool ok = false;
                    double best = 0;
                    for (int i = 0; i < cams.Count; i++)
                    {
                        var c = cams[i];
                        if (!Covers(c, x, y, mpp, walls, s)) continue;
                        ok = true;
                        if (!IsFisheye(c))
                        {
                            double dM = Math.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) * mpp;
                            double px = PxPerMeter(c, dM);
                            if (px > best) best = px;
                        }
                    }
                    if (ok)
                    {
                        covered++;
                        if (best < worst) worst = best;
                        if (best >= reqPx) meets++;
                        else weak.Add(new Pt(x, y));
                        for (int li = 0; li < levels.Count; li++)
                            if (best >= levels[li].PxPerM) lvlCount[li]++;
                    }
                    else
                    {
                        uncovered++;
                        blind.Add(new Pt(x, y));
                    }
                }
            }
            zc.Samples = total;
            zc.Covered = covered;
            zc.Meets = meets;
            zc.WorstPx = covered > 0 && !double.IsInfinity(worst) ? worst : 0;
            for (int li = 0; li < levels.Count; li++) zc.LevelPercents[li] = total > 0 ? 100.0 * lvlCount[li] / total : 0;
            // برای رسم روی پلان، نقاط کور (و نقاط زیر سطح) را رقیق می‌کنیم
            int stride = Math.Max(1, uncovered / 6000);
            if (stride == 1) zc.BlindPoints = blind;
            else for (int i = 0; i < blind.Count; i += stride) zc.BlindPoints.Add(blind[i]);
            int wstride = Math.Max(1, weak.Count / 6000);
            if (wstride == 1) zc.WeakPoints = weak;
            else for (int i = 0; i < weak.Count; i += wstride) zc.WeakPoints.Add(weak[i]);
            result.Zones.Add(zc);
        }
        return result;
    }
}
