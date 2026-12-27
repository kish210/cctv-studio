using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Reflection;

namespace CctvStudio.Services;

/// <summary>
/// هویت بصری CctvStudio: پالت رنگ شرکتی، نشان (لوگو) و واترمارک سخت‌کدشدهٔ خروجی‌ها.
/// واترمارک بخشی ثابت از موتور گزارش است — هیچ گزینه یا تنظیمی برای حذف آن وجود ندارد
/// و روی تصویر نهایی (JPEG/PNG داخل PDF) حک می‌شود، نه به‌صورت یک لایهٔ جدا.
/// </summary>
public static class Brand
{
    public const string Name = "CctvStudio";
    public const string Tagline = "استودیو طراحی شبکه و دوربین مداربسته";
    public const string TaglineEn = "CCTV & NETWORK DESIGN STUDIO";
    public const string Copyright = "© 2026 CctvStudio";
    public const string Version = "1.2.0";
    public const string WatermarkId = "CctvStudio";

    // ---------- پالت شرکتی ----------
    public static readonly Color Navy = Color.FromArgb(11, 37, 69);          // #0B2545
    public static readonly Color NavyHi = Color.FromArgb(18, 58, 107);      // #123A6B
    public static readonly Color NavyLine = Color.FromArgb(31, 78, 128);    // #1F4E80
    public static readonly Color Cyan = Color.FromArgb(34, 184, 207);       // #22B8CF
    public static readonly Color CyanLight = Color.FromArgb(103, 232, 249); // #67E8F9
    public static readonly Color Blue = Color.FromArgb(21, 101, 192);       // #1565C0
    public static readonly Color BlueHover = Color.FromArgb(13, 79, 163);   // #0D4FA3
    public static readonly Color BlueSoft = Color.FromArgb(227, 238, 251);  // #E3EEFB
    public static readonly Color Mist = Color.FromArgb(238, 243, 249);      // #EEF3F9

    // ---------- نشان (لوگو) ----------
    /// <summary>نشان برداری CctvStudio: حلقهٔ «C» سفید با عدسی و پرتو پوشش که از دهانهٔ آن بیرون می‌زند.</summary>
    public static void DrawMark(Graphics g, RectangleF r)
    {
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = r.Width / 64f;
        float X(float v) => r.X + v * s;
        float Y(float v) => r.Y + v * s;
        var tile = PlanRenderer.RoundedRect(new RectangleF(X(1), Y(1), 62 * s, 62 * s), 15 * s);
        using (var lg = new LinearGradientBrush(new PointF(r.X, r.Y), new PointF(r.Right, r.Bottom), Color.FromArgb(11, 37, 69), Color.FromArgb(18, 115, 196)))
            g.FillPath(lg, tile);
        var oldClip = g.Clip;
        g.SetClip(tile, CombineMode.Intersect);
        using (var beam = new LinearGradientBrush(new PointF(X(25), 0), new PointF(X(63), 0), Color.FromArgb(139, 237, 250), Color.FromArgb(110, 25, 195, 221)))
            g.FillPolygon(beam, new[] { new PointF(X(25), Y(32)), new PointF(X(63), Y(13.5f)), new PointF(X(63), Y(50.5f)) });
        using (var hi = new SolidBrush(Color.FromArgb(52, 255, 255, 255)))
            g.FillPolygon(hi, new[] { new PointF(X(25), Y(32)), new PointF(X(63), Y(23.5f)), new PointF(X(63), Y(40.5f)) });
        using (var pen = new Pen(Color.White, 6.6f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(pen, X(25 - 15.5f), Y(32 - 15.5f), 31 * s, 31 * s, 52f, 256f);
        using (var wb = new SolidBrush(Color.White)) g.FillEllipse(wb, X(25 - 6.2f), Y(32 - 6.2f), 12.4f * s, 12.4f * s);
        using (var nb = new SolidBrush(Color.FromArgb(11, 37, 69))) g.FillEllipse(nb, X(25 - 2.9f), Y(32 - 2.9f), 5.8f * s, 5.8f * s);
        g.Clip = oldClip;
        g.Restore(st);
    }

    /// <summary>تصویر نشان برای آیکون منو/نوار ابزار (پس‌زمینهٔ شفاف).</summary>
    public static Bitmap MarkBitmap(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        DrawMark(g, new RectangleF(0, 0, size, size));
        return bmp;
    }

    /// <summary>آیکون برنامه (app.ico چندسایز، embed شده در exe)؛ در صورت نبود، نشان رسمی ساخته می‌شود.</summary>
    public static Icon LoadAppIcon()
    {
        try
        {
            using var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("CctvStudio.app.ico");
            if (st != null) return new Icon(st);
            string p = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(p)) return new Icon(p);
        }
        catch { /* آیکون جایگزین زیر */ }
        using var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Transparent); DrawMark(g, new RectangleF(0, 0, 64, 64)); }
        return Icon.FromHandle(bmp.GetHicon());
    }

    // ---------- واترمارک سخت‌کدشده ----------
    /// <summary>
    /// واترمارک کاشی‌کاری‌شدهٔ برند روی کل برگه. پارامتر u = W / 1190.55 (یک pt روی A3).
    /// این تابع در همهٔ مسیرهای خروجی (هر چهار صفحهٔ PDF/PNG/JPG و نقشهٔ پوشش) صدا زده می‌شود و رشتهٔ آن ثابت است.
    /// </summary>
    public static void DrawWatermark(Graphics g, float W, float H, float u)
    {
        if (W < 40 || H < 40) return;
        u = Math.Max(0.35f, u);
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        using var fBig = new Font("Tahoma", 40f * u, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fSmall = new Font("Tahoma", 13.5f * u, FontStyle.Regular, GraphicsUnit.Pixel);
        using var bBig = new SolidBrush(Color.FromArgb(34, 11, 37, 69));     // سرمه‌ای ~۱۳٪
        using var bSmall = new SolidBrush(Color.FromArgb(46, 21, 101, 192)); // آبی ~۱۸٪
        using var sf = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap
        };
        string small = ReportBuilder.Visual(Tagline);
        g.TranslateTransform(W / 2f, H / 2f);
        g.RotateTransform(-24f);
        float diag = (float)Math.Sqrt(W * W + H * H);
        float stepX = 330f * u, stepY = 170f * u;
        int row = 0;
        for (float y = -diag / 2f; y <= diag / 2f; y += stepY, row++)
        {
            float off = (row % 2 == 0) ? 0 : stepX / 2f;
            for (float x = -diag / 2f - stepX + off; x <= diag / 2f + stepX; x += stepX)
            {
                g.DrawString(Name, fBig, bBig, x, y, sf);
                g.DrawString(small, fSmall, bSmall, x, y + 29f * u, sf);
            }
        }
        g.Restore(st);
    }

    /// <summary>متن ثابت پای‌برگ خروجی‌ها (به پاصفحهٔ همهٔ برگه‌ها اضافه می‌شود).</summary>
    public static string FooterSuffix => "  —  " + Name;
}
