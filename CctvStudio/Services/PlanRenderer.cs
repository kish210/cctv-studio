using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CctvStudio.Models;

namespace CctvStudio.Services;

public class RenderOptions
{
    public bool ShowCones = true;
    public bool ShowDori = false;
    public bool ShowCables = true;
    public bool ShowZones = true;
    public bool ShowWalls = true;
    public bool ShowLabels = true;
    public bool ShowBlind = false;
    public bool ShowHandles = false;
    public bool ForExport = false;
    public string? SelectedId = null;
    public CoverageResult? Coverage = null;
    /// <summary>اگر مقدار داشته باشد فقط مخروط دید همین دوربین رسم می‌شود (حالت ساده)</summary>
    public string? OnlyCameraId = null;
    /// <summary>مسیر کابل همین دوربین پررنگ رسم می‌شود (حالت ساده)</summary>
    public string? HighlightCableCameraId = null;
    /// <summary>دستگیره‌های FOV را نشان نده (لنز ثابت)</summary>
    public bool LockFov = false;

    public RenderOptions Clone() => (RenderOptions)MemberwiseClone();
}

/// <summary>رسم پلان و لایه‌های دوربین/رک/ناحیه/پوشش روی یک مقصد مشخص (بوم برنامه یا برگهٔ خروجی).</summary>
public static class PlanRenderer
{
    public const string FontName = "Tahoma";
    private const double RefPlanWidth = 5953.0; // عرض مرجع پلان نمونه؛ برای مقیاس‌بندی آیکون‌ها نسبت به پلان

    private static readonly StringFormat SfCenter = new(StringFormat.GenericTypographic)
    { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
    private static readonly StringFormat SfFar = new(StringFormat.GenericTypographic)
    { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
    private static readonly StringFormat SfNear = new(StringFormat.GenericTypographic)
    { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };

    public static RectangleF PlanDest(CctvProject p, float zoom, float offX, float offY)
        => new(offX, offY, (float)(p.PlanWidth * zoom), (float)(p.PlanHeight * zoom));

    public static void Draw(Graphics g, CctvProject p, Bitmap? plan, RectangleF dest, RenderOptions o)
    {
        if (p.PlanWidth <= 0 || p.PlanHeight <= 0) return;
        float s = dest.Width / (float)p.PlanWidth;          // پیکسل دستگاه به ازای هر پیکسل پلان
        float unit = (float)(p.PlanWidth / RefPlanWidth);   // مقیاس نسبی پلان
        double mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;

        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        PointF D(double x, double y) => new(dest.X + (float)(x * s), dest.Y + (float)(y * s));
        float Fz(float pt) => o.ForExport ? pt * 5f * s : pt * 1.34f;   // اندازه فونت دستگاه
        float Lw(float pt) => o.ForExport ? Math.Max(1f, pt * 5f * s) : Math.Max(1f, pt);

        // ---------- تصویر پلان ----------
        if (plan != null)
        {
            g.DrawImage(plan, dest);
        }
        else
        {
            using var wb = new SolidBrush(Color.White);
            g.FillRectangle(wb, dest);
        }

        // ---------- ۱) نواحی پوشش ----------
        if (o.ShowZones)
        {
            foreach (var z in p.Zones)
            {
                if (z.Points.Count < 3) continue;
                var pts = z.Points.Select(q => D(q.X, q.Y)).ToArray();
                var col = Palette.Parse(z.Color, Color.FromArgb(14, 165, 233));
                using (var b = new SolidBrush(Color.FromArgb(18, col)))
                    g.FillPolygon(b, pts);
                bool sel = o.SelectedId == z.Id;
                using var pen = new Pen(Color.FromArgb(sel ? 255 : (o.ForExport ? 130 : 160), sel ? Color.FromArgb(37, 99, 235) : col), Lw(sel ? 2.0f : 1.2f))
                { DashStyle = DashStyle.Dash, DashPattern = new[] { 4f, 3f }, LineJoin = LineJoin.Round };
                g.DrawPolygon(pen, pts);
            }
        }

        // ---------- ۲) نقاط کور ----------
        if (o.ShowBlind && o.Coverage != null)
        {
            float stepPx = (float)(Math.Clamp(p.Settings.SampleSpacingMeters, 0.02, 2.0) / mpp);
            float size = Math.Max(1.2f, stepPx * s * 0.9f);
            using var bb = new SolidBrush(Color.FromArgb(o.ForExport ? 150 : 120, 239, 68, 68));
            using var wb2 = new SolidBrush(Color.FromArgb(o.ForExport ? 170 : 140, 245, 158, 11));
            foreach (var zc in o.Coverage.Zones)
            {
                foreach (var bp in zc.BlindPoints)
                {
                    var pt = D(bp.X, bp.Y);
                    g.FillRectangle(bb, pt.X - size / 2f, pt.Y - size / 2f, size, size);
                }
                // نقاطی که پوشش دارند ولی تراکم پیکسل‌شان به سطح کیفی موردنیاز ناحیه نمی‌رسد
                foreach (var wp in zc.WeakPoints)
                {
                    var pt = D(wp.X, wp.Y);
                    g.FillRectangle(wb2, pt.X - size / 2f, pt.Y - size / 2f, size, size);
                }
            }
        }

        var rackById = p.Racks.ToDictionary(r => r.Id);

        // ---------- ۳) مسیر کابل‌ها ----------
        if (o.ShowCables)
        {
            foreach (var c in p.Cameras)
            {
                if (!c.Enabled || !rackById.TryGetValue(c.RackId, out var rack)) continue;
                var rc = Palette.Parse(rack.Color, Color.FromArgb(46, 125, 50));
                using var pen = new Pen(Color.FromArgb(o.ForExport ? 170 : 190, rc), Lw(0.95f))
                { DashStyle = DashStyle.Custom, DashPattern = new[] { 4.5f, 3f } };
                g.DrawLine(pen, D(c.X, c.Y), D(rack.X, rack.Y));
            }
            if (!string.IsNullOrEmpty(o.HighlightCableCameraId))
            {
                var hc = p.Cameras.FirstOrDefault(x => x.Id == o.HighlightCableCameraId);
                if (hc != null && hc.Enabled && rackById.TryGetValue(hc.RackId, out var hrk))
                {
                    var a = D(hc.X, hc.Y); var b = D(hrk.X, hrk.Y);
                    var gc = Color.FromArgb(22, 163, 74);
                    using (var hp = new Pen(Color.FromArgb(70, gc), Lw(5.5f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(hp, a, b);
                    using (var hp2 = new Pen(gc, Lw(2.4f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(hp2, a, b);
                    using var dot = new SolidBrush(gc);
                    g.FillEllipse(dot, b.X - 5, b.Y - 5, 10, 10);
                    double meters = Calc.CableMeters(p, hc, hrk);
                    using var cf = new Font(FontName, Fz(7.6f), FontStyle.Bold, GraphicsUnit.Pixel);
                    var mid = new PointF((a.X + b.X) / 2f, (a.Y + b.Y) / 2f);
                    DrawChip(g, $"کابل ≈ {Fa.Num(meters, "0.#")} متر", cf, gc, mid, StringAlignment.Center, 0.94f, 6f);
                }
            }
        }

        // ---------- ۴) مخروط‌های دید (با انسداد دیوارها و موانع) ----------
        if (o.ShowCones)
        {
            var blockers = CoverageEngine.BlockerSegments(p);
            foreach (var c in p.Cameras)
            {
                if (!c.Enabled) continue;
                if (!string.IsNullOrEmpty(o.OnlyCameraId) && c.Id != o.OnlyCameraId) continue;
                var col = Palette.Parse(c.Color, Color.FromArgb(232, 89, 12));
                var cone = CoverageEngine.BuildCone(c, mpp, blockers, p.Settings);
                if (o.ShowDori && !cone.Fisheye && c.Megapixels > 0)
                {
                    // نوارهای سطح کیفیت تصویر طبق استاندارد فعال (IEC 62676-4:2025 یا DORI ۲۰۱۴)
                    // از درون به بیرون: پرارزش‌ترین سطح (نزدیک دوربین) تا کم‌ارزش‌ترین سطح
                    var levels = Standard.LevelsFor(p.Settings);
                    var dists = new List<double>(levels.Count);
                    for (int li = levels.Count - 1; li >= 0; li--)
                        dists.Add(CoverageEngine.DoriDistance(c, levels[li].PxPerM));
                    double outerDrawn = cone.InnerM;
                    for (int i = 0; i < dists.Count; i++)
                    {
                        double a = i == 0 ? cone.InnerM : dists[i - 1];
                        double b = dists[i];
                        if (b <= a) continue;
                        int alpha = Math.Max(20, 112 - i * 15);
                        var poly = cone.Polygon(mpp, b, a);
                        if (poly.Count < 3) continue;
                        using var br = new SolidBrush(Color.FromArgb(alpha, col));
                        g.FillPolygon(br, poly.Select(q => D(q.X, q.Y)).ToArray());
                        outerDrawn = Math.Max(outerDrawn, b);
                    }
                    var outerPoly = cone.Polygon(mpp, outerDrawn, cone.InnerM).Select(q => D(q.X, q.Y)).ToArray();
                    using var pen = new Pen(Color.FromArgb(150, col), Lw(1.0f));
                    g.DrawPolygon(pen, outerPoly);
                }
                else
                {
                    var poly = cone.Polygon(mpp).Select(q => D(q.X, q.Y)).ToArray();
                    if (poly.Length >= 3)
                    {
                        using var br = new SolidBrush(Color.FromArgb(o.ForExport ? 46 : 40, col));
                        g.FillPolygon(br, poly);
                        using var pen = new Pen(Color.FromArgb(150, col), Lw(1.05f));
                        g.DrawPolygon(pen, poly);
                    }
                }
            }
        }

        // ---------- ۵) دیوارها / موانع ----------
        if (o.ShowWalls)
        {
            foreach (var w in p.Walls)
            {
                bool sel = o.SelectedId == w.Id;
                using var pen = new Pen(sel ? Color.FromArgb(37, 99, 235) : Color.FromArgb(215, 30, 41, 59), Lw(sel ? 3.2f : 2.3f))
                { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(pen, D(w.X1, w.Y1), D(w.X2, w.Y2));
            }
        }

        // ---------- ۵.۵) موانع مستطیلی (ستون، میز، کنسول ...) ----------
        foreach (var ob in p.Obstacles)
        {
            var corners = CoverageEngine.ObstacleCorners(ob, mpp).Select(q => D(q.X, q.Y)).ToArray();
            var oc = Palette.Parse(ob.Color, Color.FromArgb(71, 85, 105));
            bool sel = o.SelectedId == ob.Id;
            using (var fill = new SolidBrush(Color.FromArgb(150, oc)))
                g.FillPolygon(fill, corners);
            using (var hatch = new Pen(Color.FromArgb(110, 255, 255, 255), Lw(0.9f)))
            {
                // هاشور مورب داخل مانع (با برش به مستطیل محلی)
                var st = g.Save();
                using var clipPath = new GraphicsPath();
                clipPath.AddPolygon(corners);
                g.SetClip(clipPath, CombineMode.Replace);
                var minX = corners.Min(q => q.X); var maxX = corners.Max(q => q.X);
                var minY = corners.Min(q => q.Y); var maxY = corners.Max(q => q.Y);
                float stepH = Math.Max(3f, Lw(o.ForExport ? 0 : 0) + (float)(0.45 / mpp * s)); // ≈ هر ۴۵ سانتی‌متر
                for (float hx = minX - (maxY - minY); hx < maxX; hx += stepH)
                    g.DrawLine(hatch, hx, maxY, hx + (maxY - minY), minY);
                g.Restore(st);
            }
            using (var pen = new Pen(sel ? Color.FromArgb(37, 99, 235) : oc, Lw(sel ? 2.6f : 1.8f)) { LineJoin = LineJoin.Round })
                g.DrawPolygon(pen, corners);
            if (o.ShowLabels && !string.IsNullOrWhiteSpace(ob.Kind))
            {
                var cen = D(ob.X, ob.Y);
                using var f = new Font(FontName, Fz(5.6f), FontStyle.Bold, GraphicsUnit.Pixel);
                DrawChip(g, ob.Kind, f, Color.FromArgb(15, 23, 42), cen, StringAlignment.Center, o.ForExport ? 0.70f : 0.86f, o.ForExport ? 1.8f : 3f);
            }
        }

        // ---------- ۶) رک‌ها ----------
        float rwWorld = 124f * unit, rhWorld = 156f * unit;
        foreach (var r in p.Racks)
        {
            var col = Palette.Parse(r.Color, Color.FromArgb(46, 125, 50));
            var center = D(r.X, r.Y);
            float w = rwWorld * s, h = rhWorld * s;
            if (!o.ForExport) { w = Math.Max(w, 20f); h = Math.Max(h, 24f); }
            var rect = new RectangleF(center.X - w / 2, center.Y - h / 2, w, h);
            using (var path = RoundedRect(rect, Math.Min(w, h) * 0.16f))
            {
                using var b = new SolidBrush(Color.FromArgb(248, 255, 255, 255));
                g.FillPath(b, path);
                using var pen = new Pen(col, Lw(2.1f));
                g.DrawPath(pen, path);
                // سه واحد رک
                using var sb = new SolidBrush(col);
                float bw = w * 0.46f, bh = h * 0.14f, gap = h * 0.09f;
                float totalH = bh * 3 + gap * 2;
                float by = center.Y - totalH / 2;
                for (int i = 0; i < 3; i++)
                    g.FillRectangle(sb, center.X - bw / 2, by + i * (bh + gap), bw, bh);
            }
            if (o.SelectedId == r.Id)
            {
                var hr = RectangleF.Inflate(rect, 6, 6);
                using var sp = new Pen(Color.FromArgb(37, 99, 235), 1.6f) { DashStyle = DashStyle.Dash };
                using var hp = RoundedRect(hr, Math.Min(hr.Width, hr.Height) * 0.16f);
                g.DrawPath(sp, hp);
            }
            if (o.ShowLabels)
            {
                using var f = new Font(FontName, Fz(7.4f), FontStyle.Bold, GraphicsUnit.Pixel);
                var anchor = new PointF(center.X, rect.Bottom + Fz(7.4f) * 0.95f);
                DrawChip(g, r.Name, f, col, anchor, StringAlignment.Center, o.ForExport ? 0.55f : 0.85f, o.ForExport ? 1.6f : 3f);
            }
        }

        // ---------- ۷) دوربین‌ها ----------
        float camRWorld = 46f * unit;
        foreach (var c in p.Cameras)
        {
            var col = c.Enabled ? Palette.Parse(c.Color, Color.FromArgb(232, 89, 12)) : Color.FromArgb(148, 163, 184);
            var center = D(c.X, c.Y);
            float R = o.ForExport ? camRWorld * s : Math.Max(camRWorld * s, 7f);
            using (var b = new SolidBrush(Color.FromArgb(250, 255, 255, 255)))
                g.FillEllipse(b, center.X - R, center.Y - R, R * 2, R * 2);
            using (var pen = new Pen(col, Lw(2.15f)))
                g.DrawEllipse(pen, center.X - R, center.Y - R, R * 2, R * 2);
            // نشانگر جهت دید
            double ar = c.Angle * Geo.Deg2Rad;
            using (var tp = new Pen(col, Lw(1.7f)) { EndCap = LineCap.Round })
                g.DrawLine(tp, center.X, center.Y, center.X + (float)Math.Cos(ar) * R * 0.92f, center.Y + (float)Math.Sin(ar) * R * 0.92f);

            if (o.ForExport)
            {
                using var f = new Font(FontName, Fz(5.6f), FontStyle.Bold, GraphicsUnit.Pixel);
                using var tb = new SolidBrush(col);
                g.DrawString(c.Code, f, tb, new RectangleF(center.X - R, center.Y - R, R * 2, R * 2), SfCenter);
            }
            else if (o.ShowLabels)
            {
                using var f = new Font(FontName, Fz(8.2f), FontStyle.Bold, GraphicsUnit.Pixel);
                var anchor = new PointF(center.X + R + 4, center.Y - R - Fz(8.2f) * 0.5f);
                DrawChip(g, c.Code, f, col, anchor, StringAlignment.Near, 0.86f, 3f);
            }
            if (!c.Enabled && !o.ForExport)
            {
                using var xp = new Pen(Color.FromArgb(180, 100, 116, 139), 1.5f);
                float q = R * 0.55f;
                g.DrawLine(xp, center.X - q, center.Y - q, center.X + q, center.Y + q);
                g.DrawLine(xp, center.X - q, center.Y + q, center.X + q, center.Y - q);
            }
        }

        // ---------- ۸) برچسب نواحی (نام + درصد پوشش) ----------
        if (o.ShowZones)
        {
            var placed = new List<RectangleF>();
            using var f = new Font(FontName, Fz(6.0f), FontStyle.Bold, GraphicsUnit.Pixel);
            float pad = o.ForExport ? 2.2f : 3.5f;
            float bgAlpha = o.ForExport ? 0.74f : 0.84f;
            foreach (var z in p.Zones.OrderByDescending(z => Geo.Area(z.Points)))
            {
                if (z.Points.Count < 3 || z.Name.Length == 0) continue;
                var cen = Geo.Centroid(z.Points);
                var pt = D(cen.X, cen.Y);
                var zc = o.Coverage?.Find(z.Id);
                string text = zc != null
                    ? $"{z.Name}  |  {Fa.Num(zc.Percent, "0.#")}٪" + (zc.RequiredPx > 0 ? (zc.MeetsPercent < 99.95 ? $"  |  {zc.LevelName} {Fa.Num(zc.MeetsPercent, "0.#")}٪ ⚠" : $"  |  {zc.LevelName} ✓") : "")
                    : z.Name;
                var size = g.MeasureString(text, f, 4000, StringFormat.GenericTypographic);
                float w = size.Width + pad * 2, h = size.Height + pad * 0.9f;
                float bx = pt.X - w / 2, by = pt.Y - h / 2;
                // پرهیز از هم‌پوشانی برچسب نواحی: جابه‌جایی عمودی
                for (int k = 0; k < 9; k++)
                {
                    float off = k == 0 ? 0 : ((k % 2 == 1) ? -1 : 1) * ((k + 1) / 2) * (h + 2f);
                    var cand = new RectangleF(bx, by + off, w, h);
                    if (!placed.Any(r => r.IntersectsWith(cand))) { by += off; break; }
                    if (k == 8) by += 0;
                }
                placed.Add(new RectangleF(bx, by, w, h));
                DrawChip(g, text, f, Color.FromArgb(15, 23, 42), new PointF(bx + w / 2, by + h / 2), StringAlignment.Center, bgAlpha, pad);
            }
        }

        // ---------- ۹) دستگیره‌های ویرایش (فقط بوم) ----------
        if (o.ShowHandles && !o.ForExport && o.SelectedId != null)
        {
            var c = p.Cameras.FirstOrDefault(x => x.Id == o.SelectedId);
            if (c != null)
            {
                var col = Palette.Parse(c.Color, Color.FromArgb(232, 89, 12));
                var center = D(c.X, c.Y);
                float R = Math.Max(camRWorld * s, 7f);
                using (var sp = new Pen(Color.FromArgb(37, 99, 235), 1.4f) { DashStyle = DashStyle.Dash })
                    g.DrawEllipse(sp, center.X - R - 4, center.Y - R - 4, (R + 4) * 2, (R + 4) * 2);

                // دستگیره چرخش
                double ar = c.Angle * Geo.Deg2Rad;
                var hp = new PointF(center.X + (float)Math.Cos(ar) * (R + 30), center.Y + (float)Math.Sin(ar) * (R + 30));
                using (var lp = new Pen(Color.FromArgb(37, 99, 235), 1.3f) { DashStyle = DashStyle.Dot })
                    g.DrawLine(lp, center.X + (float)Math.Cos(ar) * R, center.Y + (float)Math.Sin(ar) * R, hp.X, hp.Y);
                using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, hp.X - 6, hp.Y - 6, 12, 12);
                using (var pen = new Pen(Color.FromArgb(37, 99, 235), 2f)) g.DrawEllipse(pen, hp.X - 6, hp.Y - 6, 12, 12);
                using (var pen = new Pen(Color.FromArgb(37, 99, 235), 1.6f))
                {
                    g.DrawLine(pen, hp.X - 3, hp.Y, hp.X + 3, hp.Y);
                    g.DrawLine(pen, hp.X, hp.Y - 3, hp.X, hp.Y + 3);
                }

                // دستگیره‌های زاویه دید
                if (!CoverageEngine.IsFisheye(c) && !o.LockFov)
                {
                    foreach (double sign in new[] { -1.0, 1.0 })
                    {
                        double fa = (c.Angle + sign * c.Fov / 2.0) * Geo.Deg2Rad;
                        var fp = new PointF(center.X + (float)Math.Cos(fa) * (R + 15), center.Y + (float)Math.Sin(fa) * (R + 15));
                        using var b = new SolidBrush(Color.White);
                        g.FillRectangle(b, fp.X - 4, fp.Y - 4, 8, 8);
                        using var pen = new Pen(Color.FromArgb(37, 99, 235), 1.8f);
                        g.DrawRectangle(pen, fp.X - 4, fp.Y - 4, 8, 8);
                    }
                }
            }
        }

        g.Restore(state);
    }

    public static void DrawChip(Graphics g, string text, Font font, Color fore, PointF anchor, StringAlignment align, float bgAlpha, float padPx)
    {
        if (string.IsNullOrEmpty(text)) return;
        var size = g.MeasureString(text, font, 4000, StringFormat.GenericTypographic);
        float w = size.Width + padPx * 2, h = size.Height + padPx * 0.9f;
        float x = align == StringAlignment.Center ? anchor.X - w / 2 : align == StringAlignment.Near ? anchor.X : anchor.X - w;
        float y = anchor.Y - h / 2;
        var rect = new RectangleF(x, y, w, h);
        using (var path = RoundedRect(rect, h * 0.28f))
        using (var b = new SolidBrush(Color.FromArgb((int)(bgAlpha * 255), 255, 255, 255)))
            g.FillPath(b, path);
        using var tb = new SolidBrush(fore);
        g.DrawString(text, font, tb, new RectangleF(rect.X, rect.Y - 0.5f, rect.Width, rect.Height),
            align == StringAlignment.Center ? SfCenter : align == StringAlignment.Near ? SfNear : SfFar);
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        if (d <= 0.1f) { p.AddRectangle(r); return p; }
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>ترکیب برگهٔ خروجی A3: پلان + لایه‌ها + عنوان + راهنمای پلان + پاصفحه.</summary>
public static class PlanSheet
{
    public const int TotalPages = 4;

    public static string FooterText(CctvProject p, int pageNo, int totalPages = TotalPages)
    {
        string name = string.IsNullOrWhiteSpace(p.Name) ? "پروژه" : p.Name;
        string sub = string.IsNullOrWhiteSpace(p.Subtitle) ? "" : "  —  " + p.Subtitle;
        string date = string.IsNullOrWhiteSpace(p.DateText) ? "" : "  —  " + p.DateText;
        // امضای ثابت برند در پاصفحهٔ همهٔ برگه‌های خروجی (سخت‌کدشده)
        return $"پلان جانمایی دوربین‌های مداربسته (CCTV)  —  صفحه {Fa.Num(pageNo, "0")} از {Fa.Num(totalPages, "0")}  —  {name}{date}{sub}{Brand.FooterSuffix}";
    }

    public static Bitmap Render(CctvProject p, Bitmap? plan, CoverageResult? cov, int dpi, RenderOptions? baseOpt = null)
    {
        int W = (int)Math.Round(420.0 / 25.4 * dpi);
        int H = (int)Math.Round(297.0 / 25.4 * dpi);
        var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        var opt = (baseOpt ?? new RenderOptions()).Clone();
        opt.ForExport = true;
        opt.ShowHandles = false;
        opt.SelectedId = null;
        opt.OnlyCameraId = null;
        opt.HighlightCableCameraId = null;
        opt.LockFov = false;
        opt.Coverage = cov;

        if (p.PlanWidth > 0 && p.PlanHeight > 0)
        {
            var dest = new RectangleF(0, 0, W, H);
            PlanRenderer.Draw(g, p, plan, dest, opt);
        }
        else
        {
            using var f = new Font(PlanRenderer.FontName, 16, FontStyle.Bold, GraphicsUnit.Pixel);
            using var b = new SolidBrush(Color.FromArgb(100, 116, 139));
            g.DrawString("تصویر پلان بارگذاری نشده است.", f, b, new RectangleF(0, 0, W, H), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
        }

        DrawTitleAndLegend(g, p, cov, W, H, dpi);
        return bmp;
    }

    private static void DrawTitleAndLegend(Graphics g, CctvProject p, CoverageResult? cov, int W, int H, float dpi)
    {
        float u = W / 1190.55f;       // پیکسل دستگاه به ازای هر pt روی برگهٔ A3
        float F(float pt) => pt * u;

        // ---------- عنوان (بالا سمت چپ محدودهٔ خالی برگه) ----------
        float xr = 0.298f * W, y = 0.024f * H;
        using (var fTitle = new Font(PlanRenderer.FontName, F(13.2f), FontStyle.Bold, GraphicsUnit.Pixel))
        using (var fSub = new Font(PlanRenderer.FontName, F(7.8f), FontStyle.Regular, GraphicsUnit.Pixel))
        using (var fTiny = new Font(PlanRenderer.FontName, F(6.6f), FontStyle.Regular, GraphicsUnit.Pixel))
        using (var bDark = new SolidBrush(Color.FromArgb(17, 24, 39)))
        using (var bMid = new SolidBrush(Color.FromArgb(55, 65, 81)))
        using (var bGray = new SolidBrush(Color.FromArgb(100, 116, 139)))
        using (var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near, FormatFlags = StringFormatFlags.NoWrap })
        {
            float lh = F(19f);
            g.DrawString(string.IsNullOrWhiteSpace(p.Title) ? "پلان جانمایی دوربین‌های مداربسته (CCTV)" : p.Title, fTitle, bDark, new RectangleF(0.03f * W, y, xr - 0.03f * W, lh), sf);
            y += lh;
            if (!string.IsNullOrWhiteSpace(p.Subtitle))
            {
                g.DrawString(p.Subtitle, fSub, bMid, new RectangleF(0.03f * W, y, xr - 0.03f * W, F(12f)), sf);
                y += F(12.5f);
            }
            string pageLine = $"صفحه {Fa.Num(1, "0")} از {Fa.Num(TotalPages, "0")}" + (string.IsNullOrWhiteSpace(p.ProjectLabel) ? "" : $"  —  {p.ProjectLabel}");
            g.DrawString(pageLine, fTiny, bGray, new RectangleF(0.03f * W, y, xr - 0.03f * W, F(10f)), sf);
        }

        // ---------- راهنمای پلان (پایین-چپ) ----------
        var rows = new List<(string kind, string text, Color color)>();
        int rackIdx = 0;
        foreach (var r in p.Racks)
        {
            var rc = Palette.Parse(r.Color, Color.FromArgb(46, 125, 50));
            var cam = p.Cameras.FirstOrDefault(c => c.RackId == r.Id);
            string brand = cam != null && !string.IsNullOrWhiteSpace(cam.Brand) ? cam.Brand : "دوربین";
            var cc = cam != null ? Palette.Parse(cam.Color, rc) : rc;
            // عنوان برند با نام رک: مثلا «دوربین هایک‌ویژن (رک ۱)»
            rows.Add(("cam", $"دوربین {brand} (رک {r.Name})", cc));
            rackIdx++;
        }
        foreach (var r in p.Racks)
            rows.Add(("rack", string.IsNullOrWhiteSpace(r.Location) ? $"رک {r.Name}" : $"رک {r.Name} – {r.Location}", Palette.Parse(r.Color, Color.FromArgb(46, 125, 50))));
        rows.Add(("fov", "محدوده پوشش (FOV)", Color.FromArgb(59, 130, 246)));
        rows.Add(("cable", "مسیر کابل Cat6 تا رک", Color.FromArgb(100, 116, 139)));
        if (p.Zones.Count > 0) rows.Add(("zone", "ناحیهٔ هدف (پوشش کامل + سطح کیفی استاندارد)", Color.FromArgb(14, 165, 233)));
        if (p.Walls.Count > 0) rows.Add(("wall", "دیوار / خط مانع (انسداد دید)", Color.FromArgb(30, 41, 59)));
        if (p.Obstacles.Count > 0) rows.Add(("obstacle", "مانع: ستون / میز / کنسول (نقطهٔ کور پشت آن)", Color.FromArgb(71, 85, 105)));

        var notes = new List<string>();
        if (p.LegendNotes.Count > 0) notes.AddRange(p.LegendNotes);
        else
        {
            if (p.Cameras.Count > 0) notes.Add($"جمع: {Fa.Num(p.Cameras.Count, "0")} دوربین" + (cov != null && cov.Zones.Count > 0 ? $" — پوشش نواحی: {Fa.Num(cov.TotalPercent, "0.#")}٪" : ""));
        }

        float boxX = 20.4f * u, boxY = 483.9f * u, boxW = 139.9f * u;
        float padX = 11f * u;
        float headerH = 22f * u, rowH = 19.5f * u, sepH = 10f * u, noteLineH = 10.6f * u;
        using (var fHead = new Font(PlanRenderer.FontName, F(8.4f), FontStyle.Bold, GraphicsUnit.Pixel))
        using (var fRow = new Font(PlanRenderer.FontName, F(6.6f), FontStyle.Regular, GraphicsUnit.Pixel))
        using (var fNote = new Font(PlanRenderer.FontName, F(5.7f), FontStyle.Regular, GraphicsUnit.Pixel))
        {
            var noteSizes = notes.Select(n => g.MeasureString(n, fNote, (int)(boxW - padX * 2), StringFormat.GenericTypographic)).ToList();
            float notesH = noteSizes.Sum(s => Math.Max(s.Height, noteLineH));
            float boxH = headerH + rows.Count * rowH + (notes.Count > 0 ? sepH + notesH : 0) + 10f * u;

            using (var path = PlanRenderer.RoundedRect(new RectangleF(boxX, boxY, boxW, boxH), 6f * u))
            {
                using var wb = new SolidBrush(Color.FromArgb(240, 255, 255, 255));
                g.FillPath(wb, path);
                using var pen = new Pen(Color.FromArgb(203, 213, 225), Math.Max(1f, 0.8f * u));
                g.DrawPath(pen, path);
            }

            using var bHead = new SolidBrush(Color.FromArgb(51, 65, 85));
            using var bText = new SolidBrush(Color.FromArgb(30, 41, 59));
            using var bNote = new SolidBrush(Color.FromArgb(100, 116, 139));
            using var sfR = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            using var sfWrap = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near };

            float cy = boxY + 6f * u + headerH / 2f;
            g.DrawString("راهنمای پلان", fHead, bHead, new RectangleF(boxX, cy - headerH / 2, boxW - padX, headerH), sfR);
            cy = boxY + 6f * u + headerH - 5f * u;
            using (var lp = new Pen(Color.FromArgb(226, 232, 240), Math.Max(1f, 0.7f * u)))
                g.DrawLine(lp, boxX + padX - 2 * u, cy, boxX + boxW - padX + 2 * u, cy);
            cy += 4f * u;

            float iconX = boxX + padX + 8f * u;
            float textRight = boxX + boxW - padX;
            float textLeft = boxX + padX + 21f * u;
            foreach (var (kind, text, color) in rows)
            {
                float midY = cy + rowH / 2f;
                float ic = Math.Min(rowH, 15f * u);
                switch (kind)
                {
                    case "cam":
                        using (var wb = new SolidBrush(Color.White)) g.FillEllipse(wb, iconX - ic / 2, midY - ic / 2, ic, ic);
                        using (var pen = new Pen(color, Math.Max(1f, 1.3f * u))) g.DrawEllipse(pen, iconX - ic / 2, midY - ic / 2, ic, ic);
                        using (var fMini = new Font(PlanRenderer.FontName, F(4.6f), FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var mb = new SolidBrush(color))
                            g.DrawString("H", fMini, mb, new RectangleF(iconX - ic / 2, midY - ic / 2, ic, ic), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                        break;
                    case "rack":
                        {
                            float rw = ic * 0.78f, rh = ic;
                            var rr = new RectangleF(iconX - rw / 2, midY - rh / 2, rw, rh);
                            using var rp = PlanRenderer.RoundedRect(rr, rw * 0.18f);
                            using (var wb = new SolidBrush(Color.White)) g.FillPath(wb, rp);
                            using (var pen = new Pen(color, Math.Max(1f, 1.1f * u))) g.DrawPath(pen, rp);
                            using var sb = new SolidBrush(color);
                            g.FillRectangle(sb, rr.X + rw * 0.22f, rr.Y + rh * 0.2f, rw * 0.56f, rh * 0.16f);
                            g.FillRectangle(sb, rr.X + rw * 0.22f, rr.Y + rh * 0.42f, rw * 0.56f, rh * 0.16f);
                            g.FillRectangle(sb, rr.X + rw * 0.22f, rr.Y + rh * 0.64f, rw * 0.56f, rh * 0.16f);
                            break;
                        }
                    case "fov":
                        {
                            var pts = new PointF[18];
                            float rad = ic * 0.72f;
                            pts[0] = new PointF(iconX - ic * 0.45f, midY);
                            for (int i = 0; i < 17; i++)
                            {
                                double a = -38 + 76.0 * i / 16;
                                pts[i + 1] = new PointF(pts[0].X + (float)Math.Cos(a * Geo.Deg2Rad) * rad, pts[0].Y + (float)Math.Sin(a * Geo.Deg2Rad) * rad);
                            }
                            using var fb = new SolidBrush(Color.FromArgb(46, color));
                            g.FillPolygon(fb, pts);
                            using var pen = new Pen(Color.FromArgb(150, color), Math.Max(1f, 0.8f * u));
                            g.DrawPolygon(pen, pts);
                            break;
                        }
                    case "cable":
                        using (var pen = new Pen(color, Math.Max(1f, 1.1f * u)) { DashStyle = DashStyle.Custom, DashPattern = new[] { 4.5f, 3f } })
                            g.DrawLine(pen, iconX - ic * 0.6f, midY, iconX + ic * 0.6f, midY);
                        break;
                    case "zone":
                        using (var pen = new Pen(Color.FromArgb(200, color), Math.Max(1f, 1.0f * u)) { DashStyle = DashStyle.Dash })
                        using (var fb = new SolidBrush(Color.FromArgb(26, color)))
                        {
                            var zr = new RectangleF(iconX - ic * 0.6f, midY - ic * 0.42f, ic * 1.2f, ic * 0.84f);
                            g.FillRectangle(fb, zr); g.DrawRectangle(pen, zr.X, zr.Y, zr.Width, zr.Height);
                        }
                        break;
                    case "wall":
                        using (var pen = new Pen(color, Math.Max(1f, 2.2f * u)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawLine(pen, iconX - ic * 0.55f, midY + ic * 0.3f, iconX + ic * 0.55f, midY - ic * 0.3f);
                        break;
                    case "obstacle":
                        {
                            var or = new RectangleF(iconX - ic * 0.5f, midY - ic * 0.42f, ic, ic * 0.84f);
                            using (var fb = new SolidBrush(Color.FromArgb(190, color))) g.FillRectangle(fb, or);
                            using (var pen = new Pen(color, Math.Max(1f, 1.0f * u))) g.DrawRectangle(pen, or.X, or.Y, or.Width, or.Height);
                            using (var hp = new Pen(Color.FromArgb(170, 255, 255, 255), Math.Max(1f, 0.7f * u)))
                            {
                                g.DrawLine(hp, or.X + 2 * u, or.Bottom - 1 * u, or.Right - 2 * u, or.Y + 1 * u);
                                g.DrawLine(hp, or.X + 2 * u, or.Y + ic * 0.2f, or.X + ic * 0.5f, or.Y + 1 * u);
                            }
                            break;
                        }
                }
                g.DrawString(text, fRow, bText, new RectangleF(textLeft, cy, textRight - textLeft, rowH), sfR);
                cy += rowH;
            }

            if (notes.Count > 0)
            {
                cy += 3f * u;
                using (var lp = new Pen(Color.FromArgb(226, 232, 240), Math.Max(1f, 0.7f * u)))
                    g.DrawLine(lp, boxX + padX - 2 * u, cy, boxX + boxW - padX + 2 * u, cy);
                cy += 4f * u;
                for (int i = 0; i < notes.Count; i++)
                {
                    var sz = noteSizes[i];
                    float h = Math.Max(sz.Height, noteLineH);
                    g.DrawString(notes[i], fNote, bNote, new RectangleF(boxX + padX, cy, boxW - padX * 2, h + 2), sfWrap);
                    cy += h;
                }
            }
        }

        // ---------- واترمارک سخت‌کدشدهٔ برند (روی همهٔ محتوای پلان، زیر پاصفحه) ----------
        Brand.DrawWatermark(g, W, H, u);

        // ---------- پاصفحه ----------
        using (var fFoot = new Font(PlanRenderer.FontName, F(5.9f), FontStyle.Regular, GraphicsUnit.Pixel))
        using (var bFoot = new SolidBrush(Color.FromArgb(100, 116, 139)))
        {
            string foot = FooterText(p, 1);
            var sz = g.MeasureString(foot, fFoot, 4000, StringFormat.GenericTypographic);
            float fx = 0.5f * W, fy = 0.938f * H;
            var chip = new RectangleF(fx - sz.Width / 2 - 6 * u, fy - sz.Height / 2 - 1 * u, sz.Width + 12 * u, sz.Height + 2 * u);
            using (var path = PlanRenderer.RoundedRect(chip, 3 * u))
            using (var wb = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
                g.FillPath(wb, path);
            using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            g.DrawString(foot, fFoot, bFoot, chip, sf);
        }
    }
}
