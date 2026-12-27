using CctvStudio.Models;

namespace CctvStudio.Services;

/// <summary>یک سطح کیفیت تصویر (تراکم پیکسل افقی بر متر) طبق استاندارد.</summary>
public sealed class QualityLevel
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string NameFa { get; init; } = "";
    public double PxPerM { get; init; }
    /// <summary>کاربرد / آنچه در این سطح قابل تشخیص است</summary>
    public string Use { get; init; } = "";
    public string Label => $"{Name} ({Fa.Num(PxPerM, "0.#")} px/m) — {NameFa}";
    public string Short => $"{Name} {Fa.Num(PxPerM, "0")}";
}

/// <summary>
/// جدول سطوح کیفیت تصویر: IEC 62676-4:2025 (ویرایش ۲، هفت سطح) و DORI نسخهٔ ۲۰۱۴ (چهار سطح).
/// مقادیر بر حسب پیکسل افقی بر متر (px/m) در سطح صحنه هستند.
/// </summary>
public static class Standard
{
    public const string Id2025 = "IEC62676-4:2025";
    public const string Id2014 = "IEC62676-4:2014";
    public const string Ref2025 = "IEC 62676-4:2025 (Ed. 2.0)";
    public const string Ref2014 = "IEC 62676-4:2014 (DORI)";

    /// <summary>سطوح استاندارد IEC 62676-4:2025 از کم‌ترین به بیش‌ترین تراکم.</summary>
    public static readonly IReadOnlyList<QualityLevel> Levels2025 = new[]
    {
        new QualityLevel { Key = "overview",     Name = "Overview",     NameFa = "نمای کلی",       PxPerM = 20,   Use = "تشخیص حرکت جسم در صحنه (آیا چیزی جابه‌جا می‌شود)" },
        new QualityLevel { Key = "outline",      Name = "Outline",      NameFa = "خطوط کلی",       PxPerM = 40,   Use = "خطوط کلی جسم و جهت حرکت آن" },
        new QualityLevel { Key = "discern",      Name = "Discern",      NameFa = "تفکیک",          PxPerM = 80,   Use = "تفکیک انسان، خودرو و حیوان از یکدیگر" },
        new QualityLevel { Key = "perceive",     Name = "Perceive",     NameFa = "ادراک",          PxPerM = 125,  Use = "تشخیص جسم و حرکت، بدون جزئیات شناسه" },
        new QualityLevel { Key = "characterise", Name = "Characterise", NameFa = "شناسایی مشخصه",  PxPerM = 250,  Use = "نوع فرد، نحوهٔ راه‌رفتن و رفتار" },
        new QualityLevel { Key = "validate",     Name = "Validate",     NameFa = "اعتبارسنجی",     PxPerM = 500,  Use = "تأیید هویت افراد شناخته‌شده، خواندن پلاک خودرو" },
        new QualityLevel { Key = "scrutinise",   Name = "Scrutinise",   NameFa = "بررسی دقیق",     PxPerM = 1500, Use = "احراز هویت با قطعیت بالا (شرایط نوری و زاویهٔ ویژه)" },
    };

    public static bool IsLegacy(string? standard) => string.Equals(standard, Id2014, StringComparison.OrdinalIgnoreCase);

    /// <summary>سطوح فعال بر اساس استاندارد انتخاب‌شدهٔ پروژه.</summary>
    public static IReadOnlyList<QualityLevel> LevelsFor(ProjectSettings s)
    {
        if (!IsLegacy(s.Standard)) return Levels2025;
        return new[]
        {
            new QualityLevel { Key = "detect",    Name = "Detect",    NameFa = "کشف",            PxPerM = s.DetectPxPerM,    Use = "کشف حضور جسم" },
            new QualityLevel { Key = "observe",   Name = "Observe",   NameFa = "مشاهده",         PxPerM = s.ObservePxPerM,   Use = "مشاهدهٔ جزئیات کلی" },
            new QualityLevel { Key = "recognise", Name = "Recognise", NameFa = "تشخیص هویت",     PxPerM = s.RecognizePxPerM, Use = "تشخیص اینکه فرد آشناست" },
            new QualityLevel { Key = "identify",  Name = "Identify",  NameFa = "شناسایی",        PxPerM = s.IdentifyPxPerM,  Use = "شناسایی فرد ناشناس با اطمینان" },
        };
    }

    /// <summary>یافتن سطح با کلید؛ در صورت نبودن، نزدیک‌ترین سطح به تراکم لازم یا سطح Perceive.</summary>
    public static QualityLevel? Find(ProjectSettings s, string? key)
    {
        var levels = LevelsFor(s);
        if (string.IsNullOrWhiteSpace(key)) return levels.FirstOrDefault(l => l.Key == "perceive") ?? levels[0];
        key = key.Trim().ToLowerInvariant();
        var hit = levels.FirstOrDefault(l => l.Key == key);
        if (hit != null) return hit;
        // سازگاری: اگر پروژه با استاندارد قدیمی سطح ۲۰۲۵ داشته باشد
        var all = Levels2025.Concat(new[] { new QualityLevel { Key = "detect", PxPerM = 25, Name = "Detect" }, new QualityLevel { Key = "observe", PxPerM = 62.5, Name = "Observe" }, new QualityLevel { Key = "recognise", PxPerM = 125, Name = "Recognise" }, new QualityLevel { Key = "identify", PxPerM = 250, Name = "Identify" } });
        var any = all.FirstOrDefault(l => l.Key == key);
        if (any == null) return levels.FirstOrDefault(l => l.Key == "perceive") ?? levels[0];
        // تبدیل به نزدیک‌ترین سطح در جدول فعال
        return levels.OrderBy(l => Math.Abs(l.PxPerM - any.PxPerM)).First();
    }

    /// <summary>تراکم لازم ناحیه (px/m)؛ صفر = بدون الزام سطحی.</summary>
    public static double RequiredPx(ProjectSettings s, Zone z)
    {
        if (string.Equals(z.Level, "none", StringComparison.OrdinalIgnoreCase)) return 0;
        return Find(s, z.Level)?.PxPerM ?? 125;
    }

    public static string RefName(ProjectSettings s) => IsLegacy(s.Standard) ? Ref2014 : Ref2025;
}
