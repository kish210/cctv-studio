using CctvStudio.Models;

namespace CctvStudio.Services;

public static class Geo
{
    public const double Deg2Rad = Math.PI / 180.0;
    public const double Rad2Deg = 180.0 / Math.PI;

    /// <summary>نرمال‌سازی زاویه به بازه (-180, 180]</summary>
    public static double Norm180(double a)
    {
        a %= 360.0;
        if (a > 180) a -= 360;
        if (a <= -180) a += 360;
        return a;
    }

    public static double Norm360(double a)
    {
        a %= 360.0;
        if (a < 0) a += 360;
        return a;
    }

    public static double Dist(double x1, double y1, double x2, double y2)
        => Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));

    public static bool PointInPolygon(double x, double y, IList<Pt> poly)
    {
        int n = poly.Count;
        if (n < 3) return false;
        bool inside = false;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            double xi = poly[i].X, yi = poly[i].Y, xj = poly[j].X, yj = poly[j].Y;
            if ((yi > y) != (yj > y) &&
                x < (xj - xi) * (y - yi) / (yj - yi) + xi)
                inside = !inside;
        }
        return inside;
    }

    public static Pt Centroid(IList<Pt> poly)
    {
        double sx = 0, sy = 0;
        foreach (var p in poly) { sx += p.X; sy += p.Y; }
        return poly.Count == 0 ? new Pt(0, 0) : new Pt(sx / poly.Count, sy / poly.Count);
    }

    /// <summary>مساحت چندضلعی با فرمول وتر (واحد مربعِ مختصات ورودی؛ برای پیکسل منفی برمی‌گرداند).</summary>
    public static double SignedArea(IList<Pt> poly)
    {
        int n = poly.Count;
        if (n < 3) return 0;
        double a = 0;
        for (int i = 0; i < n; i++)
        {
            var p = poly[i];
            var q = poly[(i + 1) % n];
            a += p.X * q.Y - q.X * p.Y;
        }
        return a / 2.0;
    }

    public static double Area(IList<Pt> poly) => Math.Abs(SignedArea(poly));

    /// <summary>برخورد پرتو (ox,oy)+t*(dx,dy) با پاره‌خط a→b. dx,dy لازم نیست واحد باشد؛ t بر حسب ضریب پرتو است.</summary>
    public static bool RaySegment(double ox, double oy, double dx, double dy,
        double ax, double ay, double bx, double by, out double t, out double u)
    {
        t = u = 0;
        double sx = bx - ax, sy = by - ay;
        double denom = dx * sy - dy * sx;
        if (Math.Abs(denom) < 1e-12) return false;
        double qx = ax - ox, qy = ay - oy;
        t = (qx * sy - qy * sx) / denom;
        u = (qx * dy - qy * dx) / denom;
        return t > 1e-9 && u >= 0 && u <= 1;
    }

    /// <summary>آیا پاره‌خط p→q یکی از دیوارها را قطع می‌کند؟</summary>
    public static bool SegmentBlocked(double px, double py, double qx, double qy, IList<Wall> walls)
    {
        double dx = qx - px, dy = qy - py;
        for (int i = 0; i < walls.Count; i++)
        {
            var w = walls[i];
            if (RaySegment(px, py, dx, dy, w.X1, w.Y1, w.X2, w.Y2, out double t, out _) && t < 1.0)
                return true;
        }
        return false;
    }
}
