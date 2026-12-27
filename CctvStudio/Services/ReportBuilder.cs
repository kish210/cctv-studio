using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using CctvStudio.Models;

namespace CctvStudio.Services;

public sealed class ReportOptions
{
    public bool Color = true;
    public bool ShowDori = false;
    public bool ShowBlind = false;
    public bool ShowCables = true;
}

/// <summary>تولید سه صفحهٔ گزارش A3: (۱) پلان با لایه‌ها (۲) جدول مشخصات و جانمایی دوربین‌ها (۳) رک‌ها و یادداشت‌های اجرایی.</summary>
public static class ReportBuilder
{
    private const string Font = PlanRenderer.FontName;
    private static readonly Color Ink = Color.FromArgb(11, 27, 51);
    private static readonly Color Muted = Color.FromArgb(91, 108, 134);
    private static readonly Color Line = Color.FromArgb(215, 226, 238);
    private static readonly Color HeadBg = Brand.Navy;
    private static readonly Color AltBg = Color.FromArgb(247, 250, 253);
    private static readonly Color Border = Color.FromArgb(190, 206, 224);

    // ---------- ابزارهای متن راست‌به‌چپ ----------
    public static bool IsRtlChar(char c) =>
        (c >= 0x0590 && c <= 0x05FF) || (c >= 0x0600 && c <= 0x06FF) || (c >= 0x0750 && c <= 0x077F) ||
        (c >= 0xFB50 && c <= 0xFDFF) || (c >= 0xFE70 && c <= 0xFEFF) || (c >= 0x200C && c <= 0x200F);

    public static bool IsNeutral(char c) => char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);

    public enum Dir { Rtl, Ltr, Neutral }

    public static Dir CharDir(char c)
    {
        if (IsRtlChar(c)) return Dir.Rtl;
        if (c >= 0x30 && c <= 0x39) return Dir.Ltr;
        if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return Dir.Ltr;
        return Dir.Neutral;
    }

    public static Dir ParaDir(string s)
    {
        foreach (char c in s)
        {
            var d = CharDir(c);
            if (d != Dir.Neutral) return d;
        }
        return Dir.Rtl;
    }

    private static bool Strong(Dir d) => d == Dir.Rtl || d == Dir.Ltr;

    /// <summary>تقسیم متن به قطعه‌های هم‌جهت (RTL / LTR / خنثی) برای اعمال الگوریتم دوجهته.</summary>
    private static List<(Dir dir, string text)> Segments(string s)
    {
        var list = new List<(Dir, string)>();
        if (s.Length == 0) return list;
        var cur = new StringBuilder();
        Dir curDir = CharDir(s[0]);
        bool hasStrong = Strong(curDir);
        foreach (char ch in s)
        {
            var d = CharDir(ch);
            if (d != Dir.Neutral)
            {
                if (Strong(curDir) && d != curDir)
                {
                    list.Add((curDir, cur.ToString())); cur.Clear(); curDir = d;
                }
                else if (!hasStrong) { curDir = d; hasStrong = true; }
            }
            cur.Append(ch);
        }
        list.Add((curDir, cur.ToString()));
        return list;
    }

    /// <summary>پاک‌سازی متن از نشانه‌های کنترلی دوجهته. GDI+ (Uniscribe) خودش الگوریتم دوجهته را اعمال می‌کند.</summary>
    public static string Visual(string? text, bool rtlDefault = true)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (char ch in text)
        {
            if (ch == '\u200E' || ch == '\u200F' || ch == '\u202A' || ch == '\u202B' || ch == '\u202C' || ch == '\u202D' || ch == '\u202E' || ch == '\u2066' || ch == '\u2067' || ch == '\u2068' || ch == '\u2069') continue;
            sb.Append(ch);
        }
        return sb.ToString();
    }

    /// <summary>پوشش‌دهی ساده: اگر متن از چند خط بیشتر شود، انتهای آن با «…» قطع می‌شود.</summary>
    public static void FitLines(Graphics g, string text, Font f, float width, int maxLines, out List<string> lines, out bool truncated)
    {
        lines = new List<string>();
        truncated = false;
        if (string.IsNullOrEmpty(text)) return;
        var sf = StringFormat.GenericTypographic;
        var words = text.Replace("\r", "").Split(new[] { ' ', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var cur = new StringBuilder();
        foreach (var w in words)
        {
            string cand = cur.Length == 0 ? w : cur + " " + w;
            if (g.MeasureString(cand, f, 100000, sf).Width <= width) { cur.Clear().Append(cand); }
            else
            {
                if (cur.Length > 0) lines.Add(cur.ToString());
                cur.Clear().Append(w);
                if (lines.Count == maxLines) break;
            }
        }
        if (cur.Length > 0 && lines.Count < maxLines) lines.Add(cur.ToString());
        if (lines.Count == maxLines)
        {
            // بررسی اینکه آیا متن بیشتری مانده است
            string joined = string.Join(" ", lines);
            if (joined.Length < text.Replace("\r", "").Replace("\n", " ").Trim().Length - 1)
            {
                truncated = true;
                if (lines[^1].Length > 2) lines[^1] = lines[^1][..^1] + "…";
            }
        }
    }

    private static void DrawText(Graphics g, string text, Font f, Color color, RectangleF rect, bool wrap, int maxLines = 1, float dy = 0)
    {
        using var b = new SolidBrush(color);
        using var sf = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Far,
            LineAlignment = maxLines == 1 || !wrap ? StringAlignment.Center : StringAlignment.Near,
            FormatFlags = StringFormatFlags.NoWrap
        };
        string v = Visual(text);
        var fr = new RectangleF(rect.X + 2, rect.Y + dy, rect.Width - 2, rect.Height);
        if (!wrap || maxLines == 1)
        {
            // اندازه‌گیری برای وسط‌چین عمودی دقیق
            var sz = g.MeasureString(v, f, (int)rect.Width + 50, sf);
            float ty = rect.Y + (rect.Height - Math.Min(sz.Height, rect.Height)) / 2f + dy;
            g.DrawString(v, f, b, new RectangleF(rect.X, ty, rect.Width, sz.Height + 2), sf);
        }
        else
        {
            FitLines(g, text, f, rect.Width - 4, maxLines, out var lines, out _);
            float lh = f.GetHeight(g) * 1.02f;
            float total = lines.Count * lh;
            float ty = rect.Y + Math.Max(0, (rect.Height - total) / 2f) + dy;
            foreach (var ln in lines)
            {
                g.DrawString(Visual(ln), f, b, new RectangleF(rect.X, ty, rect.Width, lh + 2), sf);
                ty += lh;
            }
        }
    }

    // ---------- چارچوب برگه ----------
    private sealed class Canvas : IDisposable
    {
        public Bitmap Bmp;
        public Graphics G;
        public float U;       // pt → pixel
        public float W, H;
        public Canvas(int dpi, float ptsW, float ptsH)
        {
            W = ptsW / 72f * dpi; H = ptsH / 72f * dpi;
            Bmp = new Bitmap((int)Math.Round(W), (int)Math.Round(H), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            G = Graphics.FromImage(Bmp);
            G.Clear(Color.White);
            G.SmoothingMode = SmoothingMode.AntiAlias;
            G.TextRenderingHint = TextRenderingHint.AntiAlias;
            G.InterpolationMode = InterpolationMode.HighQualityBicubic;
            U = W / 1190.55f;
        }
        public float F(float pt) => pt * U;
        public void Dispose() { G.Dispose(); Bmp.Dispose(); }
    }

    private static void DrawFooter(Canvas c, CctvProject p, int pageNo, int total)
    {
        var g = c.G;
        using var f = new Font(Font, c.F(5.9f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var b = new SolidBrush(Muted);
        string foot = PlanSheet.FooterText(p, pageNo, total);
        string v = Visual(foot);
        using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        var sz = g.MeasureString(v, f, 4000, sf);
        float fx = 0.5f * c.W, fy = 0.958f * c.H;
        var chip = new RectangleF(fx - sz.Width / 2 - 4 * c.U, fy - sz.Height / 2, sz.Width + 8 * c.U, sz.Height);
        using (var path = PlanRenderer.RoundedRect(chip, 3 * c.U))
        using (var wb = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
            g.FillPath(wb, path);
        g.DrawString(v, f, b, chip, sf);
    }

    /// <summary>
    /// واترمارک سخت‌کدشدهٔ CctvStudio روی برگه. بخش ثابت موتور گزارش است: هیچ گزینه‌ای در تنظیمات خروجی
    /// وجود ندارد که آن را خاموش کند و مستقیماً روی تصویر نهایی حک می‌شود.
    /// </summary>
    private static void Stamp(Canvas c) => Brand.DrawWatermark(c.G, c.W, c.H, c.U);

    /// <summary>سربرگ بالای صفحه‌های جدولی</summary>
    private static float DrawPageHeader(Canvas c, CctvProject p, string heading, string? subline = null)
    {
        var g = c.G;
        float x1 = 0.04f * c.W, x2 = 0.96f * c.W;
        float y = 0.035f * c.H;
        using (var f = new Font(Font, c.F(15f), FontStyle.Bold, GraphicsUnit.Pixel))
            DrawText(g, heading, f, Ink, new RectangleF(x1, y, x2 - x1, c.F(22f)), false);
        y += c.F(22f);
        string line2 = string.IsNullOrWhiteSpace(subline) ? "" : subline;
        if (!string.IsNullOrWhiteSpace(line2))
        {
            using var f2 = new Font(Font, c.F(8f), FontStyle.Regular, GraphicsUnit.Pixel);
            DrawText(g, line2, f2, Color.FromArgb(51, 65, 85), new RectangleF(x1, y, x2 - x1, c.F(14f)), true, 1);
            y += c.F(14f);
        }
        // خط جداکننده
        using var pen = new Pen(HeadBg, Math.Max(1f, c.U * 1.6f));
        g.DrawLine(pen, x1, y + 4 * c.U, x2, y + 4 * c.U);
        return y + 8 * c.U;
    }

    private static string JoinCounts(Dictionary<string, int> d)
    {
        return string.Join(" + ", d.Select(kv => $"{Fa.Num(kv.Value, "0")} {kv.Key}"));
    }

    private static string StatsLine(CctvProject p, ProjectSummary sum, CoverageResult cov)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(p.ProjectLabel)) parts.Add(p.ProjectLabel);
        var brands = sum.BrandCounts.Where(kv => kv.Key != "—").ToList();
        if (brands.Count > 0 && p.Racks.Count >= 2)
        {
            string detail = string.Join(" ، ", sum.Racks.Where(r => r.CameraCount > 0).Select(r =>
            {
                var first = r.Cameras.FirstOrDefault();
                return $"رک {r.Rack.Name}: {Fa.Num(r.CameraCount, "0")} {first?.Brand ?? ""}";
            }));
            parts.Add($"ترکیب برند: {detail} (جمع {Fa.Num(sum.CameraCount, "0")} دوربین {Fa.Num(4, "0")} مگاپیکسل)");
        }
        else if (sum.CameraCount > 0)
        {
            parts.Add($"جمع {Fa.Num(sum.CameraCount, "0")} دوربین {Fa.Num(4, "0")} مگاپیکسل");
        }
        if (cov.Zones.Count > 0) parts.Add($"پوشش نواحی هدف: {Fa.Num(cov.TotalPercent, "0.#")}٪");
        if (cov.Zones.Count > 0) parts.Add($"انطباق سطح کیفیت {Standard.RefName(p.Settings)}: {Fa.Num(cov.TotalMeetsPercent, "0.#")}٪");
        return string.Join("  |  ", parts);
    }

    // ---------- صفحه ۱: پلان ----------
    public static Bitmap RenderPage1(CctvProject p, Bitmap? plan, CoverageResult cov, int dpi, ReportOptions ro)
    {
        var opt = new RenderOptions
        {
            ForExport = true,
            ShowCones = true, ShowCables = ro.ShowCables, ShowZones = true, ShowWalls = true, ShowLabels = true,
            ShowBlind = ro.ShowBlind,
            ShowDori = ro.ShowDori,
            Coverage = cov
        };
        // PlanSheet.Render خودش واترمارک سخت‌کدشده را پیش از پاصفحه روی برگه حک می‌کند
        var bmp = PlanSheet.Render(p, plan, cov, dpi, opt);
        return bmp;
    }

    // ---------- صفحه ۲: جدول دوربین‌ها ----------
    public static Bitmap RenderPage2(CctvProject p, ProjectSummary sum, CoverageResult cov, int dpi, ReportOptions ro)
    {
        using var c = new Canvas(dpi, 1190.55f, 841.92f);
        var g = c.G;
        float y = DrawPageHeader(c, p, "جدول مشخصات و جانمایی دوربین‌های مداربسته", StatsLine(p, sum, cov));

        var rackById = p.Racks.ToDictionary(r => r.Id);
        string[] headers = { "کد", "برند", "مدل پیشنهادی", "نوع / لنز", "محل نصب (زون)", "کاربرد و پوشش", "رک", "طول تقریبی کابل" };
        float[] w = { 46, 64, 128, 146, 168, 196, 44, 96 };          // جمع = 888
        float totalW = w.Sum();
        float x0 = (c.W - totalW * c.U) / 2f;
        float xs = x0;

        var cameras = p.Cameras.OrderBy(c2 => RackOrder(p, c2)).ThenBy(c2 => c2.Code, StringComparer.OrdinalIgnoreCase).ToList();

        float headH = c.F(26f);
        float baseRowH = c.F(27f);
        float extraNoteH = !string.IsNullOrWhiteSpace(p.RackConnectionNote) ? c.F(16f) : 0;

        // محاسبهٔ ارتفاع ردیف‌ها بر اساس متن
        var fCell = new Font(Font, c.F(6.7f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var fHead = new Font(Font, c.F(6.9f), FontStyle.Bold, GraphicsUnit.Pixel);
        float lh = fCell.GetHeight(g) * 1.2f;
        var rowHeights = new List<float>();
        foreach (var cam in cameras)
        {
            int maxL = 1;
            for (int col = 1; col < headers.Length; col++)
            {
                string txt = CellText(p, cam, col, rackById, out _);
                FitLines(g, txt, fCell, w[col] * c.U - 8 * c.U, 6, out var lines, out _);
                maxL = Math.Max(maxL, lines.Count);
            }
            rowHeights.Add(Math.Max(baseRowH, maxL * lh + 8 * c.U));
        }
        float avail = 0.905f * c.H - y;
        float tableH = headH + rowHeights.Sum();
        float notesH = c.F(p.ScheduleNotes.Count > 0 ? 16f + p.ScheduleNotes.Count * 11.2f : 0);
        if (tableH + notesH + extraNoteH > avail)
        {
            // کوچک‌کردن فونت در صورت سرریز
            float scale = Math.Max(0.72f, (avail - headH - notesH - extraNoteH) / Math.Max(1, tableH - headH));
            fCell.Dispose();
            fCell = new Font(Font, c.F(6.7f * scale), FontStyle.Regular, GraphicsUnit.Pixel);
            lh = fCell.GetHeight(g) * 1.2f;
            rowHeights.Clear();
            foreach (var cam in cameras)
            {
                int maxL = 1;
                for (int col = 1; col < headers.Length; col++)
                {
                    string txt = CellText(p, cam, col, rackById, out _);
                    FitLines(g, txt, fCell, w[col] * c.U - 8 * c.U, 6, out var lines, out _);
                    maxL = Math.Max(maxL, lines.Count);
                }
                rowHeights.Add(Math.Max(baseRowH * scale, maxL * lh + 7 * c.U));
            }
        }

        // سربرگ جدول
        float x = xs;
        using (var hb = new SolidBrush(HeadBg))
            g.FillRectangle(hb, x, y, totalW * c.U, headH);
        for (int i = 0; i < headers.Length; i++)
        {
            var r = new RectangleF(x + 3 * c.U, y, w[i] * c.U - 6 * c.U, headH);
            DrawText(g, headers[i], fHead, Color.White, r, false);
            x += w[i] * c.U;
        }
        y += headH;

        // ردیف‌ها
        int ri = 0;
        foreach (var cam in cameras)
        {
            float rh = rowHeights[ri];
            x = xs;
            bool disabled = !cam.Enabled;
            // رنگ زمینهٔ ردیف: بر اساس برند/رک
            Color? tint = BrandTint(cam, rackById, ro.Color, disabled);
            using (var alt = new SolidBrush(ri % 2 == 0 ? Color.White : AltBg))
                g.FillRectangle(alt, x, y, totalW * c.U, rh);
            if (tint is Color t)
            {
                using var tb = new SolidBrush(Color.FromArgb(disabled ? 14 : 26, t));
                g.FillRectangle(tb, x, y, totalW * c.U, rh);
            }
            Color codeColor = BrandColor(cam, rackById, ro.Color);
            for (int col = 0; col < headers.Length; col++)
            {
                string txt = CellText(p, cam, col, rackById, out bool showDot);
                var cell = new RectangleF(x + 4 * c.U, y, w[col] * c.U - 8 * c.U, rh);
                if (col == 0)
                {
                    using var fCode = new Font(Font, c.F(7.6f), FontStyle.Bold, GraphicsUnit.Pixel);
                    DrawText(g, txt, fCode, disabled ? Muted : codeColor, cell, false);
                }
                else if (col == 7 && txt.Length > 0)
                {
                    // طول کابل
                    bool over = showDot;
                    DrawText(g, txt, fCell, over ? Color.FromArgb(185, 28, 28) : Ink, cell, false);
                }
                else if (col == 6)
                {
                    using var fb = new Font(Font, c.F(8.2f), FontStyle.Bold, GraphicsUnit.Pixel);
                    DrawText(g, txt, fb, disabled ? Muted : codeColor, cell, false);
                }
                else
                {
                    DrawText(g, txt, fCell, disabled ? Muted : Ink, cell, true, 5);
                }
                x += w[col] * c.U;
            }
            // خطوط جدول
            using (var pen = new Pen(Line, Math.Max(1f, c.U * 0.6f)))
            {
                g.DrawRectangle(pen, xs, y, totalW * c.U, rh);
                float gx = xs;
                for (int i = 0; i < headers.Length - 1; i++) { gx += w[i] * c.U; g.DrawLine(pen, gx, y, gx, y + rh); }
            }
            y += rh;
            ri++;
        }
        if (cameras.Count == 0)
        {
            var r = new RectangleF(xs, y, totalW * c.U, baseRowH * 1.6f);
            using var pen = new Pen(Line, Math.Max(1f, c.U * 0.6f));
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            DrawText(g, "هنوز دوربینی به پروژه اضافه نشده است.", fCell, Muted, r, false);
            y += r.Height;
        }
        using (var pen = new Pen(HeadBg, Math.Max(1f, c.U * 1.4f)))
            g.DrawRectangle(pen, xs, (0.905f * c.H) - 0, 0, 0);

        // یادداشت ارتباط دو رک (زیر جدول)
        if (extraNoteH > 0 && p.Racks.Count >= 2)
        {
            y += 4 * c.U;
            using var fn = new Font(Font, c.F(6.4f), FontStyle.Regular, GraphicsUnit.Pixel);
            DrawText(g, p.RackConnectionNote, fn, Color.FromArgb(55, 65, 81), new RectangleF(xs, y, totalW * c.U, extraNoteH), true, 1);
            y += extraNoteH;
        }

        // یادداشت‌های جدول
        if (p.ScheduleNotes.Count > 0)
        {
            y += 5 * c.U;
            using var fn = new Font(Font, c.F(6.1f), FontStyle.Regular, GraphicsUnit.Pixel);
            float ny = 0.905f * c.H - (p.ScheduleNotes.Count * 11.2f + 2) * c.U;
            foreach (var note in p.ScheduleNotes)
            {
                // نقطهٔ گلوله‌ای در سمت راست
                using var db = new SolidBrush(Muted);
                g.FillEllipse(db, xs + totalW * c.U - 3.2f * c.U, ny + 4.3f * c.U, 2.6f * c.U, 2.6f * c.U);
                DrawText(g, note, fn, Color.FromArgb(55, 65, 81), new RectangleF(xs + 4 * c.U, ny, totalW * c.U - 12 * c.U, 11.2f * c.U), true, 1);
                ny += 11.2f * c.U;
            }
        }
        fCell.Dispose();
        Stamp(c);
        DrawFooter(c, p, 2, PlanSheet.TotalPages);
        return (Bitmap)c.Bmp.Clone();
    }

    private static int RackOrder(CctvProject p, Camera cam)
    {
        int i = p.Racks.FindIndex(r => r.Id == cam.RackId);
        return i < 0 ? 999 : i;
    }

    private static Color BrandColor(Camera cam, Dictionary<string, Rack> racks, bool color)
    {
        if (!color) return Ink;
        if (racks.TryGetValue(cam.RackId, out var r)) return Palette.Parse(r.Color, Color.FromArgb(30, 41, 59));
        return Palette.Parse(cam.Color, Color.FromArgb(232, 89, 12));
    }

    private static Color? BrandTint(Camera cam, Dictionary<string, Rack> racks, bool color, bool disabled)
    {
        if (!color || disabled) return null;
        return BrandColor(cam, racks, color);
    }

    private static string CellText(CctvProject p, Camera cam, int col, Dictionary<string, Rack> racks, out bool flag)
    {
        flag = false;
        racks.TryGetValue(cam.RackId, out var rack);
        switch (col)
        {
            case 0: return cam.Code + (cam.Enabled ? "" : " (غیرفعال)");
            case 1: return cam.Brand;
            case 2: return cam.Model;
            case 3: return string.IsNullOrWhiteSpace(cam.Kind) ? cam.Lens : $"{cam.Kind} — {cam.Lens}";
            case 4: return cam.Name;
            case 5: return cam.Purpose;
            case 6: return rack?.Name ?? "—";
            case 7:
                {
                    if (rack == null) return "—";
                    double meters = Calc.CableMeters(p, cam, rack);
                    flag = meters > p.Settings.MaxCableMeters;
                    return $"≈ {Fa.Num(meters, "0")} متر";
                }
        }
        return "";
    }

    // ---------- صفحه ۳: رک‌ها و یادداشت‌های اجرایی ----------
    public static Bitmap RenderPage3(CctvProject p, ProjectSummary sum, CoverageResult cov, int dpi, ReportOptions ro)
    {
        using var c = new Canvas(dpi, 1190.55f, 841.92f);
        var g = c.G;
        string heading = "مشخصات رک‌ها، تجهیزات و یادداشت‌های اجرایی";
        float y = DrawPageHeader(c, p, heading, null);

        float x1 = 0.04f * c.W, x2 = 0.96f * c.W, colW = x2 - x1;
        float bottomNotesStart = 0.905f * c.H;

        using var fBody = new Font(Font, c.F(7.0f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var fBold = new Font(Font, c.F(7.4f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var fHead = new Font(Font, c.F(7.2f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var fTitle = new Font(Font, c.F(8.8f), FontStyle.Bold, GraphicsUnit.Pixel);
        float lh = fBody.GetHeight(g) * 1.28f;

        // جمع‌بندی رک‌ها
        if (sum.Racks.Count > 0)
        {
            var parts = new List<string>();
            foreach (var rs in sum.Racks)
            {
                var first = rs.Cameras.FirstOrDefault();
                parts.Add($"رک {rs.Rack.Name}: {Fa.Num(rs.CameraCount, "0")} {(first?.Brand ?? "دوربین")} — بار PoE {Fa.Num(rs.PoeWatts, "0.#")} وات از {Fa.Num(rs.PoeBudgetW, "0")} وات — کابل‌ها تا {Fa.Num(rs.CableMax, "0")} متر");
            }
            string summary = string.Join("  ،  ", parts);
            DrawText(g, summary, fBold, Ink, new RectangleF(x1, y, colW, c.F(14f)), true, 1);
            y += c.F(16f);
        }

        // جدول‌ها برای هر رک (ردیف‌های ثابت و ردیف‌های تجهیزات)
        float[] cw = { 40, 520, 70, 244 }; // جمع 874
        float tw = cw.Sum() * c.U;
        float tx = (c.W - tw) / 2f;
        string[] hdr = { "ردیف", "شرح تجهیز", "تعداد", "توضیح" };

        foreach (var rs in sum.Racks)
        {
            var r = rs.Rack;
            string rackTitle = $"رک {r.Name}" + (string.IsNullOrWhiteSpace(r.Location) ? "" : $" — {r.Location}");
            using (var tb = new SolidBrush(Color.FromArgb(30, 41, 59)))
                g.FillRectangle(tb, tx, y, tw, c.F(16f));
            DrawText(g, rackTitle + $"   ({Fa.Num(rs.CameraCount, "0")} دوربین)", fTitle, Color.White, new RectangleF(tx + 4 * c.U, y, tw - 8 * c.U, c.F(16f)), false);
            y += c.F(16f);

            // ردیف عنوان ستون‌ها
            float hh = c.F(15f);
            using (var hb = new SolidBrush(Color.FromArgb(71, 85, 105)))
                g.FillRectangle(hb, tx, y, tw, hh);
            float cx = tx;
            for (int i = 0; i < hdr.Length; i++)
            {
                DrawText(g, hdr[i], fHead, Color.White, new RectangleF(cx + 3 * c.U, y, cw[i] * c.U - 6 * c.U, hh), false);
                cx += cw[i] * c.U;
            }
            y += hh;

            var rows = RackRows(r, rs, p);
            int idx = 0;
            foreach (var (desc, qty, note) in rows)
            {
                FitLines(g, desc, fBody, cw[1] * c.U - 8 * c.U, 2, out var lines, out _);
                float rh = Math.Max(c.F(16f), lines.Count * lh + 5 * c.U);
                using (var alt = new SolidBrush(idx % 2 == 0 ? Color.White : AltBg))
                    g.FillRectangle(alt, tx, y, tw, rh);
                cx = tx;
                DrawText(g, Fa.Num(idx + 1, "0"), fBody, Ink, new RectangleF(cx + 3 * c.U, y, cw[0] * c.U - 6 * c.U, rh), false); cx += cw[0] * c.U;
                DrawText(g, desc, fBody, Ink, new RectangleF(cx + 3 * c.U, y, cw[1] * c.U - 8 * c.U, rh), true, 2); cx += cw[1] * c.U;
                DrawText(g, qty, fBold, Ink, new RectangleF(cx + 3 * c.U, y, cw[2] * c.U - 6 * c.U, rh), false); cx += cw[2] * c.U;
                DrawText(g, note, fBody, Color.FromArgb(71, 85, 105), new RectangleF(cx + 3 * c.U, y, cw[3] * c.U - 8 * c.U, rh), true, 2);
                using (var pen = new Pen(Line, Math.Max(1f, c.U * 0.65f)))
                {
                    g.DrawRectangle(pen, tx, y, tw, rh);
                    float gx = tx;
                    for (int i = 0; i < cw.Length - 1; i++) { gx += cw[i] * c.U; g.DrawLine(pen, gx, y, gx, y + rh); }
                }
                y += rh;
                idx++;
            }
            y += 5 * c.U;
            if (rs.Warnings.Count > 0)
            {
                foreach (var wn in rs.Warnings)
                {
                    using var wb = new SolidBrush(Color.FromArgb(185, 28, 28));
                    g.FillEllipse(wb, tx + tw - 4 * c.U, y + 3.2f * c.U, 2.8f * c.U, 2.8f * c.U);
                    DrawText(g, "هشدار: " + wn, fBody, Color.FromArgb(185, 28, 28), new RectangleF(tx + 4 * c.U, y, tw - 12 * c.U, lh + 2 * c.U), true, 1);
                    y += lh * 0.95f;
                }
                y += 4 * c.U;
            }
        }

        // هشدارهای پوشش / انطباق سطح کیفیت نواحی
        if (sum.CoverageWarnings.Count > 0)
        {
            foreach (var wn in sum.CoverageWarnings)
            {
                using var wb = new SolidBrush(Color.FromArgb(185, 28, 28));
                g.FillEllipse(wb, tx + tw - 4 * c.U, y + 3.2f * c.U, 2.8f * c.U, 2.8f * c.U);
                DrawText(g, "هشدار: " + wn, fBody, Color.FromArgb(185, 28, 28), new RectangleF(tx + 4 * c.U, y, tw - 12 * c.U, lh + 2 * c.U), true, 1);
                y += lh * 0.95f;
            }
            y += 4 * c.U;
        }

        // یادداشت‌های اجرایی (پایین صفحه)
        var notes = new List<string>();
        if (p.Racks.Count >= 2)
        {
            // ارتباط رک‌ها: پاراگراف ویژه در ابتدای یادداشت‌ها
            string link = string.IsNullOrWhiteSpace(p.RackConnectionNote)
                ? "ارتباط بین دو رک: کابل ارتباطی نباید موازی کابل برق فشار قوی اجرا شود."
                : p.RackConnectionNote;
            notes.Add(link);
        }
        notes.AddRange(p.ExecNotes);

        var fNote = new Font(Font, c.F(7.2f), FontStyle.Regular, GraphicsUnit.Pixel);
        float nlh = fNote.GetHeight(g) * 1.26f;
        float limitBottom = 0.948f * c.H;
        float notesStart = y + 4 * c.U;
        if (limitBottom - notesStart < 120 * c.U) notesStart = bottomNotesStart;   // اگر جدول‌ها بلند بودند، از پایین صفحه
        // خط جداکننده و عنوان
        using (var pen = new Pen(HeadBg, Math.Max(1f, c.U * 1.3f)))
            g.DrawLine(pen, x1, notesStart, x2, notesStart);
        float ny = notesStart + 4 * c.U;
        DrawText(g, "یادداشت‌های اجرایی و پیکربندی", fTitle, Ink, new RectangleF(x1, ny, colW, c.F(13f)), false);
        ny += c.F(15f);
        // اگر جا کم بود، فونت کوچک‌تر
        while (true)
        {
            float total = notes.Sum(n => CountWrappedLines(g, n, fNote, colW - 10 * c.U) * nlh);
            if (ny + total <= limitBottom || fNote.Size <= 4.2f * c.U) break;
            fNote.Dispose();
            fNote = new Font(Font, fNote.Size * 0.93f, FontStyle.Regular, GraphicsUnit.Pixel);
            nlh = fNote.GetHeight(g) * 1.26f;
        }
        foreach (var n in notes)
        {
            using var db = new SolidBrush(Color.FromArgb(51, 65, 81));
            g.FillEllipse(db, x2 - 3.4f * c.U, ny + (nlh - 2.6f * c.U) / 2f, 2.6f * c.U, 2.6f * c.U);
            using var sfWrap = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near };
            var lines = WrapLines(g, n, fNote, colW - 10 * c.U);
            using var sb = new SolidBrush(Color.FromArgb(30, 41, 59));
            foreach (var ln in lines)
            {
                g.DrawString(Visual(ln), fNote, sb, new RectangleF(x1, ny, colW - 8 * c.U, nlh + 2), sfWrap);
                ny += nlh;
            }
            ny += 1.5f * c.U;
        }

        fNote.Dispose();
        Stamp(c);
        DrawFooter(c, p, 3, PlanSheet.TotalPages);
        return (Bitmap)c.Bmp.Clone();
    }

    private static float CountWrappedLines(Graphics g, string text, Font f, float width)
        => WrapLines(g, text, f, width).Count;

    /// <summary>شکستن متن فارسی به خطوط با عرض مشخص — بدون تغییر در توکن‌های لاتین.</summary>
    private static List<string> WrapLines(Graphics g, string? text, Font f, float width)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var sf = StringFormat.GenericTypographic;
        var raw = text.Replace("\r", "").Split('\n');
        foreach (var para in raw)
        {
            var tokens = Tokenize(para);
            var cur = new StringBuilder();
            foreach (var tk in tokens)
            {
                if (tk == " ")
                {
                    if (cur.Length > 0) cur.Append(' ');
                    continue;
                }
                string cand = cur.ToString() + tk;
                float wd = g.MeasureString(Visual(cand), f, 100000, sf).Width;
                if (wd > width && cur.Length > 0)
                {
                    lines.Add(cur.ToString().TrimEnd());
                    cur.Clear();
                    cur.Append(tk);
                }
                else cur.Append(tk);
            }
            lines.Add(cur.ToString().TrimEnd());
        }
        return lines;
    }

    /// <summary>توکن‌ها: کلمه‌های فارسی/لاتین و واحدهای لاتین (عدد+حرف) نشکن.</summary>
    private static List<string> Tokenize(string s)
    {
        var list = new List<string>();
        var cur = new StringBuilder();
        foreach (char ch in s)
        {
            if (ch == ' ') { if (cur.Length > 0) { list.Add(cur.ToString()); cur.Clear(); } list.Add(" "); }
            else cur.Append(ch);
        }
        if (cur.Length > 0) list.Add(cur.ToString());
        return list;
    }

    private static List<(string desc, string qty, string note)> RackRows(Rack r, RackSummary rs, CctvProject p)
    {
        var rows = new List<(string, string, string)>();
        string rackSize = r.RackUnits >= 15 ? $"{Fa.Num(r.RackUnits, "0")} یونیت" : $"{Fa.Num(r.RackUnits, "0")} یونیت";
        rows.Add(($"رک دیواری {rackSize}، عمق ۶۰۰ میلی‌متر، با درب شیشه‌ای و فن", "۱", $"تعداد دوربین این رک: {Fa.Num(rs.CameraCount, "0")}"));
        rows.Add(($"دستگاه ضبط NVR مدل {r.NvrModel}", "۱", $"{Fa.Num(r.NvrChannels, "0")} کانال — استفاده‌شده: {Fa.Num(rs.EnabledCount, "0")} کانال"));
        double needTb = rs.StorageTbNeeded;
        double capTb = r.HddCount * r.HddTbEach;
        string storageNote = $"ظرفیت {Fa.Num(capTb, "0.#")} ترابایت — نیاز {Fa.Num(p.Settings.StorageDays, "0")} روز: ≈ {Fa.Num(needTb, "0.#")} ترابایت";
        rows.Add(($"هارد دیسک {Fa.Num(r.HddTbEach, "0.#")} ترابایتی (ذخیره‌سازی نظارتی WD Purple)", Fa.Num(r.HddCount, "0"), storageNote));
        rows.Add(($"سوئیچ PoE مدل {r.SwitchModel}", "۱", $"{Fa.Num(r.SwitchPoePorts, "0")} پورت — مصرف‌شده: {Fa.Num(rs.PoeWatts, "0.#")} از {Fa.Num(r.PoeBudgetW, "0")} وات"));
        rows.Add(("پچ پنل ۲۴ پورت + پچ‌کورد Cat6", "۱", "برای مرتب‌سازی لینک‌ها"));
        if (!string.IsNullOrWhiteSpace(r.UpsNote))
            rows.Add(($"UPS آنلاین {r.UpsNote}", "۱", ""));
        else
            rows.Add(("PDU، مدیریت کابل، ارت", "۱", ""));
        foreach (var it in r.Equipment)
            if (!string.IsNullOrWhiteSpace(it.Name)) rows.Add((it.Name, Fa.Num(it.Qty, "0"), it.Spec));
        if (!string.IsNullOrWhiteSpace(r.Notes))
            rows.Add(("یادداشت رک: " + r.Notes, "—", ""));
        return rows;
    }

    // ---------- صفحه ۴: گزارش انطباق با استاندارد کیفیت تصویر ----------
    private static readonly string[] DefaultStandardNotes =
    {
        "استاندارد مرجع: IEC 62676-4:2025 (ویرایش ۲، انتشار ۲۰۲۵-۱۰) با هفت سطح کیفیت تصویر Overview (۲۰)، Outline (۴۰)، Discern (۸۰)، Perceive (۱۲۵)، Characterise (۲۵۰)، Validate (۵۰۰) و Scrutinise (۱۵۰۰) پیکسل افقی بر متر؛ جایگزین طرح چهارسطحی DORI در IEC 62676-4:2014 (Detect ۲۵، Observe ۶۲٫۵، Recognise ۱۲۵، Identify ۲۵۰).",
        "مبنای محاسبه: تراکم پیکسل افقی در فاصلهٔ d برابر است با HRes ÷ (۲ × d × tan(HFOV÷۲))؛ مقادیر HRes (پیکسل افقی واقعی) و HFOV از دیتاشیت رسمی سازندهٔ هر مدل برداشته شده است.",
        "سطح موردنیاز هر ناحیه بر اساس کاربری آن تعیین شده است؛ ناحیه‌هایی که وضعیت «✓ منطبق» دارند در تمام نقاط نمونه به سطح تعیین‌شده می‌رسند.",
        "تغذیه: دوربین‌ها PoE طبق IEEE 802.3af (حداکثر ۱۲٫۹۵ وات در هر پورت PSE)؛ بار هر سوئیچ با ضریب اطمینان ۸۰٪ بودجه بررسی شده است.",
        "کابل‌کشی: کانال Cat6 حداکثر ۱۰۰ متر (۹۰ متر کابل دائم + ۱۰ متر پچ‌کورد) طبق ANSI/TIA-568؛ طول‌های جدول با ضریب مسیر و پرت محاسبه شده‌اند.",
        "ذخیره‌سازی: ۳۰ روز ضبط پیوسته با کدک H.265+ بر مبنای بیت‌ریت هر دوربین.",
    };

    public static Bitmap RenderPage4(CctvProject p, ProjectSummary sum, CoverageResult cov, int dpi, ReportOptions ro)
    {
        using var c = new Canvas(dpi, 1190.55f, 841.92f);
        var g = c.G;
        var s = p.Settings;
        var levels = Standard.LevelsFor(s);
        string heading = "گزارش انطباق با استاندارد کیفیت تصویر — " + Standard.RefName(s);
        string sub = "تراکم پیکسل افقی در سطح صحنه: px/m = HRes ÷ (۲ × d × tan(HFOV ÷ ۲)) — هر ناحیه باید دست‌کم در سطح کیفی تعیین‌شدهٔ خود پوشش داشته باشد؛ مخروط دوربین‌های فیش‌آی در محاسبهٔ تراکم لحاظ نمی‌شود.";
        float y = DrawPageHeader(c, p, heading, sub);
        float x1 = 0.04f * c.W, x2 = 0.96f * c.W, colW = x2 - x1;
        var okCol = Color.FromArgb(21, 128, 61);
        var badCol = Color.FromArgb(185, 28, 28);
        var inkCol = Color.FromArgb(17, 24, 39);
        var mutedCol = Color.FromArgb(100, 116, 139);

        using var fBody = new Font(Font, c.F(6.9f), FontStyle.Regular, GraphicsUnit.Pixel);
        using var fBold = new Font(Font, c.F(6.9f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var fHead = new Font(Font, c.F(6.6f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var fTitle = new Font(Font, c.F(8.4f), FontStyle.Bold, GraphicsUnit.Pixel);
        float lh = fBody.GetHeight(g) * 1.2f;

        // ترسیم یک جدول ساده؛ خروجی: y پس از جدول
        float SectionTitle(string title, float yy)
        {
            DrawText(g, title, fTitle, inkCol, new RectangleF(x1, yy, colW, c.F(13f)), false);
            return yy + c.F(14.5f);
        }
        float Table(string[] headers, float[] w, List<(string[] cells, Color?[] colors, bool bold, Color? tint)> rows, float rowH, float yy)
        {
            float totalW = w.Sum() * c.U;
            float xs = (c.W - totalW) / 2f;
            float hh = c.F(19f);
            using (var hb = new SolidBrush(HeadBg)) g.FillRectangle(hb, xs, yy, totalW, hh);
            float cx = xs;
            for (int i = 0; i < headers.Length; i++) { DrawText(g, headers[i], fHead, Color.White, new RectangleF(cx + 3 * c.U, yy, w[i] * c.U - 6 * c.U, hh), false); cx += w[i] * c.U; }
            yy += hh;
            int ri = 0;
            foreach (var row in rows)
            {
                using (var alt = new SolidBrush(ri % 2 == 0 ? Color.White : AltBg)) g.FillRectangle(alt, xs, yy, totalW, rowH);
                if (row.tint is Color tn) { using var tb = new SolidBrush(Color.FromArgb(38, tn)); g.FillRectangle(tb, xs, yy, totalW, rowH); }
                cx = xs;
                for (int i = 0; i < headers.Length; i++)
                {
                    string txt = i < row.cells.Length ? row.cells[i] : "";
                    var col = row.colors != null && i < row.colors.Length && row.colors[i] is Color cc ? cc : inkCol;
                    DrawText(g, txt, row.bold ? fBold : fBody, col, new RectangleF(cx + 4 * c.U, yy, w[i] * c.U - 8 * c.U, rowH), false);
                    cx += w[i] * c.U;
                }
                using (var pen = new Pen(Line, Math.Max(1f, c.U * 0.6f)))
                {
                    g.DrawRectangle(pen, xs, yy, totalW, rowH);
                    float gx = xs;
                    for (int i = 0; i < headers.Length - 1; i++) { gx += w[i] * c.U; g.DrawLine(pen, gx, yy, gx, yy + rowH); }
                }
                yy += rowH; ri++;
            }
            return yy;
        }

        // ---- ۱) انطباق نواحی ----
        y = SectionTitle("۱) انطباق نواحی هدف با سطح کیفیت موردنیاز", y);
        var zrows = new List<(string[] cells, Color?[] colors, bool bold, Color? tint)>();
        int zoneOk = 0, zoneReq = 0;
        foreach (var z in p.Zones)
        {
            var zc = cov.Find(z.Id);
            if (zc == null) continue;
            bool hasReq = zc.RequiredPx > 0;
            var lv = Standard.Find(s, z.Level);
            bool coneOk = zc.Percent >= 99.95;
            bool lvlOk = !hasReq || zc.MeetsPercent >= 99.95;
            bool ok = coneOk && lvlOk;
            if (hasReq) { zoneReq++; if (ok) zoneOk++; }
            string status = ok ? (hasReq ? "✓ منطبق" : "✓ پوشش کامل") : "⚠ ناقص";
            var cols = new Color?[] { null, null, null, null, coneOk ? okCol : badCol, lvlOk ? okCol : badCol, null, ok ? okCol : badCol };
            zrows.Add((new[]
            {
                z.Name,
                Fa.Num(zc.AreaM2, "0.#"),
                hasReq && lv != null ? $"{lv.Name} — {lv.NameFa}" : "بدون الزام سطح",
                hasReq ? Fa.Num(zc.RequiredPx, "0") : "—",
                Fa.Num(zc.Percent, "0.#") + "٪",
                hasReq ? Fa.Num(zc.MeetsPercent, "0.#") + "٪" : "—",
                zc.Covered > 0 ? Fa.Num(zc.WorstPx, "0") : "—",
                status
            }, cols, false, !ok ? (Color?)badCol : (coneOk && lvlOk ? (Color?)okCol : null)));
        }
        {
            string[] zh = { "ناحیه", "مساحت (m²)", "سطح موردنیاز", "تراکم لازم (px/m)", "پوشش مخروطی", "انطباق با سطح", "کمترین تراکم (px/m)", "وضعیت" };
            float[] zw = { 160, 66, 130, 78, 68, 68, 88, 96 };
            y = Table(zh, zw, zrows, c.F(19.5f), y);
            if (zrows.Count == 0) y += c.F(4f);
        }
        y += c.F(7f);

        // ---- ۲) فاصلهٔ دوربین‌ها تا هر سطح ----
        y = SectionTitle("۲) فاصلهٔ هر دوربین تا هر سطح کیفی (متر) — مقدار * بیرون از برد مفید تنظیم‌شدهٔ دوربین است", y);
        var showLevels = levels.OrderByDescending(l => l.PxPerM).Take(4).ToList();   // پرارزش‌ترین سطوح
        var headers2 = new List<string> { "کد", "مدل — لنز / حسگر", "پیکسل افقی (HRes)", "HFOV (°)", "برد مفید (m)", "بیشترین سطح در انتهای برد" };
        var w2 = new List<float> { 40, 288, 66, 50, 54, 116 };
        foreach (var lv in showLevels) { headers2.Add($"{lv.Name} {Fa.Num(lv.PxPerM, "0")}"); w2.Add(lv.PxPerM >= 500 ? 70 : 76); }
        var crows = new List<(string[] cells, Color?[] colors, bool bold, Color? tint)>();
        var rackById = p.Racks.ToDictionary(r => r.Id);
        var cams = p.Cameras.OrderBy(c2 => RackOrder(p, c2)).ThenBy(c2 => c2.Code, StringComparer.OrdinalIgnoreCase).ToList();
        float baseRow = c.F(18.5f);
        var rowHeights = new List<float>();
        foreach (var cam in cams)
        {
            FitLines(g, cam.Model + " — " + cam.Lens, fBody, w2[1] * c.U - 8 * c.U, 2, out var lines, out _);
            rowHeights.Add(Math.Max(baseRow, lines.Count * lh + 4 * c.U));
        }
        {
            float totalW = w2.Sum() * c.U, xs = (c.W - totalW) / 2f, hh = c.F(19f);
            using (var hb = new SolidBrush(HeadBg)) g.FillRectangle(hb, xs, y, totalW, hh);
            float cx = xs;
            for (int i = 0; i < headers2.Count; i++) { DrawText(g, headers2[i], fHead, Color.White, new RectangleF(cx + 3 * c.U, y, w2[i] * c.U - 6 * c.U, hh), false); cx += w2[i] * c.U; }
            y += hh;
            int ri = 0;
            foreach (var cam in cams)
            {
                float rh = rowHeights[ri];
                bool fish = CoverageEngine.IsFisheye(cam);
                var cc = BrandColor(cam, rackById, ro.Color);
                using (var alt = new SolidBrush(ri % 2 == 0 ? Color.White : AltBg)) g.FillRectangle(alt, xs, y, totalW, rh);
                string hresTxt = cam.HRes > 0 ? Fa.Num(cam.HRes, "0") : "≈ " + Fa.Num(Math.Round(CoverageEngine.HorizontalPixels(cam), -1), "0");
                double pxAtRange = CoverageEngine.PxPerMeter(cam, Math.Max(0.1, cam.RangeMeters));
                var achieved = levels.Where(l => pxAtRange >= l.PxPerM * 0.995).OrderByDescending(l => l.PxPerM).FirstOrDefault();   // ۰٫۵٪ تلورانس گردکردن برد
                string achTxt = fish ? "—" : (achieved != null ? achieved.Name : "کمتر از " + levels[0].Name);
                var cells = new List<string> { cam.Code, cam.Model + " — " + cam.Lens, hresTxt, Fa.Num(cam.Fov, "0.#"), Fa.Num(cam.RangeMeters, "0.#"), achTxt };
                var cols = new List<Color?> { cam.Enabled ? cc : mutedCol, cam.Enabled ? (Color?)null : mutedCol, null, null, null, null };
                foreach (var lv in showLevels)
                {
                    if (fish) { cells.Add("—"); cols.Add(mutedCol); continue; }
                    double d = CoverageEngine.DoriDistance(cam, lv.PxPerM);
                    bool beyond = d > cam.RangeMeters + 1e-6;
                    cells.Add(Fa.Num(d, "0.#") + (beyond ? "*" : ""));
                    cols.Add(beyond ? (Color?)mutedCol : null);
                }
                float x = xs;
                for (int i = 0; i < cells.Count; i++)
                {
                    bool codeCol = i == 0;
                    using var fCode = codeCol ? new Font(Font, c.F(7.4f), FontStyle.Bold, GraphicsUnit.Pixel) : null;
                    DrawText(g, cells[i], codeCol ? fCode! : fBody, cols[i] ?? inkCol, new RectangleF(x + 4 * c.U, y, w2[i] * c.U - 8 * c.U, rh), !codeCol && i == 1, 3);
                    x += w2[i] * c.U;
                }
                using (var pen = new Pen(Line, Math.Max(1f, c.U * 0.6f)))
                {
                    g.DrawRectangle(pen, xs, y, totalW, rh);
                    float gx = xs;
                    for (int i = 0; i < w2.Count - 1; i++) { gx += w2[i] * c.U; g.DrawLine(pen, gx, y, gx, y + rh); }
                }
                y += rh; ri++;
            }
            if (cams.Count == 0) y += c.F(6f);
        }
        y += c.F(7f);

        // ---- ۳) جدول سطوح استاندارد ----
        y = SectionTitle("۳) سطوح کیفیت تصویر " + Standard.RefName(s) + " — سطوح رنگی، سطح موردنیاز یکی از نواحی هستند", y);
        var usedKeys = new HashSet<string>(p.Zones.Select(z => Standard.Find(s, z.Level)?.Key ?? ""));
        var lrows = new List<(string[] cells, Color?[] colors, bool bold, Color? tint)>();
        foreach (var lv in levels)
        {
            bool used = usedKeys.Contains(lv.Key);
            lrows.Add((new[] { lv.Name, Fa.Num(lv.PxPerM, "0.#"), lv.NameFa, lv.Use }, new Color?[] { null, null, null, null }, used, used ? (Color?)okCol : null));
        }
        {
            string[] lhdr = { "سطح", "px/m", "نام فارسی", "آنچه در این سطح قابل تشخیص است" };
            float[] lw = { 92, 46, 100, 500 };
            y = Table(lhdr, lw, lrows, c.F(16.5f), y);
        }
        y += c.F(7f);

        // ---- ۴) مبنا و مفروضات طراحی ----
        var notes = p.StandardNotes.Count > 0 ? p.StandardNotes : DefaultStandardNotes.ToList();
        string verdict = zoneReq > 0
            ? $"نتیجهٔ کلی: {Fa.Num(zoneOk, "0")} از {Fa.Num(zoneReq, "0")} ناحیهٔ دارای سطح موردنیاز، در تمام نقاط نمونه با آن سطح منطبق است" + (zoneOk == zoneReq ? " ✓" : " ⚠")
            : "برای هیچ ناحیه‌ای سطح کیفی تعیین نشده است؛ فقط پوشش مخروطی سنجیده شده است.";
        if (y + c.F(60f) > 0.948f * c.H) y = Math.Max(y, 0.948f * c.H - c.F(60f));
        using (var pen = new Pen(HeadBg, Math.Max(1f, c.U * 1.3f))) g.DrawLine(pen, x1, y, x2, y);
        y += 3 * c.U;
        using var fVerdict = new Font(Font, c.F(7.6f), FontStyle.Bold, GraphicsUnit.Pixel);
        DrawText(g, verdict, fVerdict, zoneReq > 0 && zoneOk < zoneReq ? badCol : okCol, new RectangleF(x1, y, colW, c.F(12f)), false);
        y += c.F(13f);
        var fNote = new Font(Font, c.F(6.8f), FontStyle.Regular, GraphicsUnit.Pixel);
        float nlh = fNote.GetHeight(g) * 1.24f;
        float limitBottom = 0.948f * c.H;
        while (true)
        {
            float total = notes.Sum(n => CountWrappedLines(g, n, fNote, colW - 10 * c.U) * nlh);
            if (y + total <= limitBottom || fNote.Size <= 4.2f * c.U) break;
            fNote.Dispose();
            fNote = new Font(Font, fNote.Size * 0.93f, FontStyle.Regular, GraphicsUnit.Pixel);
            nlh = fNote.GetHeight(g) * 1.24f;
        }
        foreach (var n in notes)
        {
            using var db = new SolidBrush(Color.FromArgb(51, 65, 81));
            g.FillEllipse(db, x2 - 3.4f * c.U, y + (nlh - 2.6f * c.U) / 2f, 2.6f * c.U, 2.6f * c.U);
            using var sfWrap = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Near };
            var lines = WrapLines(g, n, fNote, colW - 10 * c.U);
            using var sb = new SolidBrush(Color.FromArgb(30, 41, 59));
            foreach (var ln in lines)
            {
                g.DrawString(Visual(ln), fNote, sb, new RectangleF(x1, y, colW - 8 * c.U, nlh + 2), sfWrap);
                y += nlh;
            }
            y += 1.5f * c.U;
        }
        fNote.Dispose();
        Stamp(c);
        DrawFooter(c, p, 4, PlanSheet.TotalPages);
        return (Bitmap)c.Bmp.Clone();
    }

    // ---------- رندر هر چهار صفحه ----------
    public static List<Bitmap> RenderAll(CctvProject p, Bitmap? plan, ProjectSummary sum, CoverageResult cov, int dpi, ReportOptions ro)
    {
        return new List<Bitmap>
        {
            RenderPage1(p, plan, cov, dpi, ro),
            RenderPage2(p, sum, cov, dpi, ro),
            RenderPage3(p, sum, cov, dpi, ro),
            RenderPage4(p, sum, cov, dpi, ro)
        };
    }

    public static void SavePdf(CctvProject p, IList<Bitmap> pages, string path, int jpegQuality = 90)
    {
        var jpegs = pages.Select(b => PdfWriter.ToJpeg(b, jpegQuality)).ToList();
        PdfWriter.WriteImagePages(path, jpegs, 1190.55, 841.92);
    }

    public static void SavePng(CctvProject p, IList<Bitmap> pages, string basePath)
        => SaveImages(pages, basePath, System.Drawing.Imaging.ImageFormat.Png, ".png");

    public static void SaveJpg(CctvProject p, IList<Bitmap> pages, string basePath)
        => SaveImages(pages, basePath, System.Drawing.Imaging.ImageFormat.Jpeg, ".jpg");

    private static void SaveImages(IList<Bitmap> pages, string basePath, System.Drawing.Imaging.ImageFormat fmt, string ext)
    {
        if (pages.Count == 1)
        {
            pages[0].Save(basePath, fmt);
            return;
        }
        string dir = Path.GetDirectoryName(basePath) ?? ".";
        string name = Path.GetFileNameWithoutExtension(basePath);
        for (int i = 0; i < pages.Count; i++)
            pages[i].Save(Path.Combine(dir, $"{name}-page{i + 1}{ext}"), fmt);
    }
}
