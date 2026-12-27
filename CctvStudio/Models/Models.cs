using System.Text.Json.Serialization;

namespace CctvStudio.Models;

/// <summary>نقطه در مختصات پیکسلی تصویر پلان (مبدا: گوشهٔ بالا-چپ پلان).</summary>
public class Pt
{
    public double X { get; set; }
    public double Y { get; set; }
    public Pt() { }
    public Pt(double x, double y) { X = x; Y = y; }
}

public class Camera
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Code { get; set; } = "H-01";
    /// <summary>محل نصب / زون</summary>
    public string Name { get; set; } = "";
    /// <summary>کاربرد و پوشش</summary>
    public string Purpose { get; set; } = "";
    public string Brand { get; set; } = "هایک‌ویژن";
    public string Model { get; set; } = "DS-2CD2347G2-LU";
    /// <summary>نوع نصب: تورنت سقفی، دام سقفی، بولت، PTZ، فیش‌آی ۳۶۰ ...</summary>
    public string Kind { get; set; } = "تورنت سقفی";
    /// <summary>توضیح لنز / حسگر، مثلا: ColorVu 4MP — 2.8 mm</summary>
    public string Lens { get; set; } = "ColorVu 4MP — 2.8 mm";

    // هندسه روی پلان (پیکسل پلان)
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>زاویهٔ دید (سمت نگاه دوربین) بر حسب درجه؛ صفر = سمت راست، مثبت = ساعت‌گرد.</summary>
    public double Angle { get; set; }
    /// <summary>زاویه دید افقی (FOV) بر حسب درجه؛ ۳۶۰ = فیش‌آی.</summary>
    public double Fov { get; set; } = 110;
    /// <summary>برد مفید پوشش (متر)</summary>
    public double RangeMeters { get; set; } = 8;

    public double MountHeight { get; set; } = 3.0;
    /// <summary>شیب رو به پایین (درجه). صفر یعنی بدون محاسبهٔ ناحیه کور پایه.</summary>
    public double TiltDown { get; set; }
    public int Megapixels { get; set; } = 4;
    /// <summary>تعداد پیکسل افقی واقعی حسگر (از دیتاشیت، مثلاً ۲۵۶۰ یا ۳۸۴۰). صفر = محاسبه خودکار از مگاپیکسل (نسبت ۱۶:۹).</summary>
    public int HRes { get; set; }
    public double BitrateMbps { get; set; } = 3;
    public double PoeWatts { get; set; } = 6.5;
    public string RackId { get; set; } = "";
    /// <summary>فاصلهٔ کانونی لنز موتورایز (mm)؛ صفر = لنز ثابت</summary>
    public double FocalMm { get; set; }
    /// <summary>طول کابل دستی (متر). خالی = محاسبه خودکار</summary>
    public double? CableOverride { get; set; }
    public string Color { get; set; } = "#e8590c";
    public bool Enabled { get; set; } = true;
}

public class EquipmentItem
{
    public string Name { get; set; } = "";
    public string Spec { get; set; } = "";
    public int Qty { get; set; } = 1;
}

public class Rack
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "R1";
    public string Location { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public string Color { get; set; } = "#2e7d32";
    public int RackUnits { get; set; } = 24;

    // NVR / ضبط
    public string NvrModel { get; set; } = "DS-7616NI-K2";
    public int NvrChannels { get; set; } = 16;
    public int HddCount { get; set; } = 2;
    public double HddTbEach { get; set; } = 10;

    // سوئیچ PoE
    public string SwitchModel { get; set; } = "PFS4226-24GT-370";
    public int SwitchPoePorts { get; set; } = 24;
    public double PoeBudgetW { get; set; } = 370;

    public string UpsNote { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<EquipmentItem> Equipment { get; set; } = new();
}

/// <summary>مانع مستطیلی (ستون، میز، کنسول، گیشه ...) که دید دوربین‌ها را می‌بندد و پشت آن نقطهٔ کور ایجاد می‌کند.</summary>
public class Obstacle
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "ستون";
    /// <summary>مرکز مانع (پیکسل پلان)</summary>
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>عرض (متر)</summary>
    public double Width { get; set; } = 0.6;
    /// <summary>عمق (متر)</summary>
    public double Depth { get; set; } = 0.6;
    /// <summary>زاویهٔ چرخش حول مرکز (درجه، ساعت‌گرد)</summary>
    public double Angle { get; set; }
    public string Color { get; set; } = "#475569";
}

public class Zone
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "ناحیه";
    public bool Target100 { get; set; } = true;
    /// <summary>سطح کیفیت تصویر موردنیاز ناحیه (کلید سطح در جدول استاندارد؛ مثلاً perceive یا characterise).</summary>
    public string Level { get; set; } = "perceive";
    public string Color { get; set; } = "#0ea5e9";
    public List<Pt> Points { get; set; } = new();
}

public class Wall
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
}

public class ProjectSettings
{
    /// <summary>ضریب پرت مسیر کابل نسبت به مسیر مستقیم</summary>
    public double RoutingFactor { get; set; } = 1.3;
    /// <summary>پرت اضافه (متر) برای هر لینک</summary>
    public double SlackMeters { get; set; } = 5;
    public double MaxCableMeters { get; set; } = 90;
    public double StorageDays { get; set; } = 30;
    /// <summary>فاصله نمونه‌برداری رستر پوشش (متر)</summary>
    public double SampleSpacingMeters { get; set; } = 0.1;
    /// <summary>حداکثر بهره‌برداری مجاز از بودجه PoE سوئیچ</summary>
    public double MaxPoeUtilization { get; set; } = 0.8;

    /// <summary>استاندارد سنجش کیفیت تصویر: IEC62676-4:2025 (هفت سطحی) یا IEC62676-4:2014 (DORI چهارسطحی)</summary>
    public string Standard { get; set; } = "IEC62676-4:2025";

    // آستانه‌های DORI نسخهٔ ۲۰۱۴ (پیکسل بر متر) — فقط در حالت استاندارد قدیمی استفاده می‌شود
    public double DetectPxPerM { get; set; } = 25;
    public double ObservePxPerM { get; set; } = 62.5;
    public double RecognizePxPerM { get; set; } = 125;
    public double IdentifyPxPerM { get; set; } = 250;
}

public class CctvProject
{
    public string Version { get; set; } = "1";
    public string Name { get; set; } = "پروژه جدید";
    public string Title { get; set; } = "پلان جانمایی دوربین‌های مداربسته (CCTV)";
    public string Subtitle { get; set; } = "";
    public string Client { get; set; } = "";
    public string ProjectLabel { get; set; } = "";
    public string SheetNo { get; set; } = "۱";
    public string ScaleLabel { get; set; } = "۱:۱۰۰";
    public string DateText { get; set; } = "";

    // پلان
    public double PlanWidth { get; set; }
    public double PlanHeight { get; set; }
    public double MetersPerPixel { get; set; } = 0.01;
    public string PlanSourceName { get; set; } = "";
    public string PlanImageBase64 { get; set; } = "";

    public List<Camera> Cameras { get; set; } = new();
    public List<Rack> Racks { get; set; } = new();
    public List<Zone> Zones { get; set; } = new();
    public List<Wall> Walls { get; set; } = new();
    public List<Obstacle> Obstacles { get; set; } = new();

    public List<string> ScheduleNotes { get; set; } = new();
    public List<string> ExecNotes { get; set; } = new();
    public List<string> LegendNotes { get; set; } = new();
    /// <summary>یادداشت‌های مبنای طراحی و مراجع استاندارد (صفحهٔ گزارش انطباق)</summary>
    public List<string> StandardNotes { get; set; } = new();
    public string RackConnectionNote { get; set; } = "";
    public ProjectSettings Settings { get; set; } = new();

    [JsonIgnore] public bool HasPlan => PlanWidth > 0 && PlanHeight > 0 && !string.IsNullOrEmpty(PlanImageBase64);
}

public static class Palette
{
    public static readonly string[] CameraColors = { "#e8590c", "#1565c0", "#2e7d32", "#6a1b9a", "#c62828", "#00838f", "#ad1457", "#4e342e" };
    public static readonly string[] RackColors = { "#2e7d32", "#6a1b9a", "#b45309", "#0f766e", "#be123c", "#1d4ed8" };
    public static readonly string[] ZoneColors = { "#0ea5e9", "#14b8a6", "#a855f7", "#f59e0b", "#ef4444", "#22c55e" };

    public static Color Parse(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try { return ColorTranslator.FromHtml(hex.Trim()); } catch { return fallback; }
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
