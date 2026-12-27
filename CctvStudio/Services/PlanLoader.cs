using System.Drawing.Imaging;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CctvStudio.Models;
using PDFtoImage;
using SkiaSharp;

namespace CctvStudio.Services;

public static class PlanLoader
{
    public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp" };

    public static int GetPdfPageCount(string path) => Conversion.GetPageCount(File.ReadAllBytes(path));

    /// <summary>رندر یک صفحه از PDF به تصویر (با PDFium)</summary>
    public static Bitmap LoadPdfPage(string path, int pageIndex, int dpi = 200)
    {
        byte[] bytes = File.ReadAllBytes(path);
        using var sk = Conversion.ToImage(bytes, pageIndex, null, new PDFtoImage.RenderOptions { Dpi = dpi });
        using var img = SKImage.FromBitmap(sk);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var ms = new MemoryStream(data.ToArray());
        using var tmp = new Bitmap(ms);
        return new Bitmap(tmp);
    }

    public static Bitmap LoadImageFile(string path)
    {
        using var fs = File.OpenRead(path);
        using var tmp = new Bitmap(fs);
        return new Bitmap(tmp);
    }
}

public static class ProjectStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static string Serialize(CctvProject p) => JsonSerializer.Serialize(p, Options);
    public static CctvProject Deserialize(string json) => JsonSerializer.Deserialize<CctvProject>(json, Options) ?? new CctvProject();

    public static void Save(CctvProject p, string path) => File.WriteAllText(path, Serialize(p), new UTF8Encoding(false));

    public static CctvProject Load(string path) => Deserialize(File.ReadAllText(path, Encoding.UTF8));

    public static CctvProject Clone(CctvProject p) => Deserialize(Serialize(p));

    /// <summary>عکس لحظه‌ای سبک برای واگرد/ازنو (بدون تصویر پلان)</summary>
    public static string Snapshot(CctvProject p)
    {
        var clone = Clone(p);
        clone.PlanImageBase64 = "";
        return JsonSerializer.Serialize(clone, Options);
    }

    public static CctvProject RestoreSnapshot(string snapshot, CctvProject current)
    {
        var p = Deserialize(snapshot);
        p.PlanImageBase64 = current.PlanImageBase64;
        return p;
    }

    public static Bitmap? DecodePlan(CctvProject p)
    {
        if (string.IsNullOrEmpty(p.PlanImageBase64)) return null;
        try
        {
            byte[] bytes = Convert.FromBase64String(p.PlanImageBase64);
            using var ms = new MemoryStream(bytes);
            using var tmp = new Bitmap(ms);
            return new Bitmap(tmp);
        }
        catch { return null; }
    }

    /// <summary>ذخیرهٔ تصویر پلان در پروژه (JPEG برای حجم کمتر)</summary>
    public static void SetPlan(CctvProject p, Bitmap bmp, string sourceName)
    {
        using var ms = new MemoryStream();
        var enc = GetEncoder(ImageFormat.Jpeg);
        var ep = new EncoderParameters(1);
        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
        using (var rgb = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb))
        {
            using (var g = Graphics.FromImage(rgb))
            {
                g.Clear(Color.White);
                g.DrawImage(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            }
            rgb.Save(ms, enc, ep);
        }
        p.PlanImageBase64 = Convert.ToBase64String(ms.ToArray());
        p.PlanWidth = bmp.Width;
        p.PlanHeight = bmp.Height;
        p.PlanSourceName = sourceName;
    }

    private static ImageCodecInfo GetEncoder(ImageFormat format)
    {
        foreach (var c in ImageCodecInfo.GetImageEncoders())
            if (c.FormatID == format.Guid) return c;
        throw new InvalidOperationException("JPEG encoder not found");
    }

    public static string? FindSampleProject()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "sample", "sample-project.json"),
            Path.Combine(AppContext.BaseDirectory, "sample-project.json"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "sample", "sample-project.json")),
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        return null;
    }
}
