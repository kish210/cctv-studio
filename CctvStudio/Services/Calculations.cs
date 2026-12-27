using CctvStudio.Models;

namespace CctvStudio.Services;

public sealed class RackSummary
{
    public Rack Rack { get; set; } = null!;
    public int CameraCount { get; set; }
    public int EnabledCount { get; set; }
    public double PoeWatts { get; set; }
    public double PoeBudgetW { get; set; }
    public double PoeUtilizationPercent { get; set; }
    public int PortsUsed { get; set; }
    public int PortsAvailable { get; set; }
    public int ChannelsAvailable { get; set; }
    public double CableSum { get; set; }
    public double CableMax { get; set; }
    public int OverlongCables { get; set; }
    public double StorageTbNeeded { get; set; }
    public double StorageTbCapacity { get; set; }
    public List<string> Warnings { get; set; } = new();
    public List<Camera> Cameras { get; set; } = new();
}

public sealed class ProjectSummary
{
    public List<RackSummary> Racks { get; set; } = new();
    public CoverageResult Coverage { get; set; } = new();
    public int CameraCount { get; set; }
    public int EnabledCount { get; set; }
    public double TotalPoeWatts { get; set; }
    public double TotalCableMeters { get; set; }
    public double TotalStorageTb { get; set; }
    public double StorageDays { get; set; }
    public int UnassignedCameras { get; set; }
    public Dictionary<string, int> BrandCounts { get; set; } = new();
    public Dictionary<string, int> KindCounts { get; set; } = new();
    /// <summary>هشدارهای مربوط به پوشش و انطباق سطح کیفیت نواحی</summary>
    public List<string> CoverageWarnings { get; set; } = new();
}

public static class Calc
{
    public static Rack? RackOf(CctvProject p, Camera c) => p.Racks.FirstOrDefault(r => r.Id == c.RackId);

    /// <summary>طول تقریبی کابل از دوربین تا رک (متر)</summary>
    public static double CableMeters(CctvProject p, Camera c, Rack? rack = null)
    {
        if (c.CableOverride is > 0) return c.CableOverride.Value;
        rack ??= RackOf(p, c);
        if (rack == null) return 0;
        double distM = Geo.Dist(c.X, c.Y, rack.X, rack.Y) * p.MetersPerPixel;
        return distM * p.Settings.RoutingFactor + p.Settings.SlackMeters;
    }

    /// <summary>طول مسیر کابل بین دو رک (متر)</summary>
    public static double RackLinkMeters(CctvProject p, Rack a, Rack b)
    {
        double distM = Geo.Dist(a.X, a.Y, b.X, b.Y) * p.MetersPerPixel;
        return distM * p.Settings.RoutingFactor + p.Settings.SlackMeters;
    }

    /// <summary>حجم ذخیره‌سازی مورد نیاز (ترابایت) — 1 Mbps ≈ 10.8 GB در روز</summary>
    public static double StorageTb(double bitrateMbps, double days) => bitrateMbps * 10.8 / 1000.0 * days;

    public static string NextCode(CctvProject p, string prefix)
    {
        int max = 0;
        foreach (var c in p.Cameras)
        {
            if (string.IsNullOrEmpty(c.Code)) continue;
            var parts = c.Code.Split('-');
            if (parts.Length == 2 && int.TryParse(parts[1], out int n))
                max = Math.Max(max, n);
        }
        string code;
        do
        {
            max++;
            code = $"{prefix}-{max:00}";
        } while (p.Cameras.Any(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)));
        return code;
    }

    public static string NextRackName(CctvProject p)
    {
        int max = 0;
        foreach (var r in p.Racks)
        {
            if (r.Name.Length > 1 && r.Name[0] == 'R' && int.TryParse(r.Name[1..], out int n)) max = Math.Max(max, n);
        }
        return "R" + (max + 1);
    }

    public static ProjectSummary Build(CctvProject p, CoverageResult? coverage)
    {
        var s = p.Settings;
        var sum = new ProjectSummary { Coverage = coverage ?? new CoverageResult(), StorageDays = s.StorageDays };
        sum.CameraCount = p.Cameras.Count;
        sum.EnabledCount = p.Cameras.Count(c => c.Enabled);

        foreach (var c in p.Cameras)
        {
            string brand = string.IsNullOrWhiteSpace(c.Brand) ? "—" : c.Brand.Trim();
            sum.BrandCounts[brand] = sum.BrandCounts.GetValueOrDefault(brand) + 1;
            string kind = string.IsNullOrWhiteSpace(c.Kind) ? "—" : c.Kind.Trim();
            sum.KindCounts[kind] = sum.KindCounts.GetValueOrDefault(kind) + 1;
            if (c.Enabled)
            {
                sum.TotalPoeWatts += c.PoeWatts;
                sum.TotalStorageTb += StorageTb(c.BitrateMbps, s.StorageDays);
            }
            var rack = RackOf(p, c);
            if (rack == null) { sum.UnassignedCameras++; continue; }
            sum.TotalCableMeters += CableMeters(p, c, rack);
        }

        foreach (var r in p.Racks)
        {
            var rs = new RackSummary { Rack = r, PoeBudgetW = r.PoeBudgetW, PortsAvailable = r.SwitchPoePorts, ChannelsAvailable = r.NvrChannels };
            rs.Cameras = p.Cameras.Where(c => c.RackId == r.Id).ToList();
            rs.CameraCount = rs.Cameras.Count;
            foreach (var c in rs.Cameras)
            {
                if (!c.Enabled) continue;
                rs.EnabledCount++;
                rs.PoeWatts += c.PoeWatts;
                double cable = CableMeters(p, c, r);
                rs.CableSum += cable;
                rs.CableMax = Math.Max(rs.CableMax, cable);
                if (cable > s.MaxCableMeters) rs.OverlongCables++;
                rs.StorageTbNeeded += StorageTb(c.BitrateMbps, s.StorageDays);
            }
            rs.PortsUsed = rs.EnabledCount;
            rs.StorageTbCapacity = r.HddCount * r.HddTbEach;
            rs.PoeUtilizationPercent = r.PoeBudgetW > 0 ? 100.0 * rs.PoeWatts / r.PoeBudgetW : 0;

            if (rs.EnabledCount > r.SwitchPoePorts)
                rs.Warnings.Add($"تعداد دوربین‌ها ({rs.EnabledCount}) از پورت‌های سوئیچ ({r.SwitchPoePorts}) بیشتر است.");
            if (r.PoeBudgetW > 0 && rs.PoeWatts > r.PoeBudgetW * s.MaxPoeUtilization)
                rs.Warnings.Add($"بار PoE ({rs.PoeWatts:0.#} وات) از سقف مجاز سوئیچ ({r.PoeBudgetW * s.MaxPoeUtilization:0} وات) بیشتر است.");
            if (rs.EnabledCount > r.NvrChannels)
                rs.Warnings.Add($"تعداد کانال‌های NVR ({r.NvrChannels}) برای {rs.EnabledCount} دوربین کافی نیست.");
            if (rs.StorageTbNeeded > rs.StorageTbCapacity)
                rs.Warnings.Add($"ظرفیت هارد دیسک‌ها ({rs.StorageTbCapacity:0.#} ترابایت) برای {s.StorageDays:0} روز ضبط کافی نیست (نیاز: {rs.StorageTbNeeded:0.#} ترابایت).");
            if (rs.OverlongCables > 0)
                rs.Warnings.Add($"{rs.OverlongCables} لینک بیش از حد مجاز Cat6 ({s.MaxCableMeters:0} متر) است.");
            sum.Racks.Add(rs);
        }

        // ---- هشدارهای پوشش و سطح کیفیت تصویر ----
        foreach (var z in p.Zones)
        {
            var zc = sum.Coverage.Find(z.Id);
            if (zc == null || zc.Samples == 0) continue;
            if (z.Target100 && zc.Percent < 99.95)
                sum.CoverageWarnings.Add($"ناحیهٔ «{z.Name}»: پوشش مخروطی {Fa.Num(zc.Percent, "0.#")}٪ — {Fa.Num(100 - zc.Percent, "0.#")}٪ بدون پوشش.");
            if (zc.RequiredPx > 0 && zc.MeetsPercent < 99.95)
                sum.CoverageWarnings.Add($"ناحیهٔ «{z.Name}»: انطباق با سطح {zc.LevelName} ({Fa.Num(zc.RequiredPx, "0")} px/m) برابر {Fa.Num(zc.MeetsPercent, "0.#")}٪ است (کمترین تراکم: {Fa.Num(zc.WorstPx, "0")} px/m).");
        }
        return sum;
    }
}

public static class Factory
{
    public static Camera NewCamera(CctvProject p, double x, double y)
    {
        var c = new Camera { X = x, Y = y, Angle = 45, Fov = 110, RangeMeters = 8 };
        if (p.Racks.Count > 0)
        {
            var r = p.Racks.OrderBy(r => Geo.Dist(r.X, r.Y, x, y)).First();
            c.RackId = r.Id;
            c.Color = r.Color;
        }
        c.Code = Calc.NextCode(p, "H");
        return c;
    }

    public static Camera Duplicate(CctvProject p, Camera src)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(src);
        var c = System.Text.Json.JsonSerializer.Deserialize<Camera>(json)!;
        c.Id = Guid.NewGuid().ToString("N")[..8];
        c.X = src.X + 30 / Math.Max(p.MetersPerPixel, 1e-6) * 0.2;
        c.Y = src.Y + 30 / Math.Max(p.MetersPerPixel, 1e-6) * 0.2;
        string prefix = (src.Code.Length >= 2 && src.Code.Contains('-')) ? src.Code[..src.Code.IndexOf('-')] : "C";
        c.Code = Calc.NextCode(p, prefix);
        return c;
    }

    public static Rack NewRack(CctvProject p, double x, double y)
    {
        int idx = p.Racks.Count;
        var r = new Rack
        {
            Name = Calc.NextRackName(p),
            X = x,
            Y = y,
            Color = Palette.RackColors[idx % Palette.RackColors.Length],
            Equipment = new List<EquipmentItem>()
        };
        return r;
    }

    public static ProjectSettings DefaultSettings() => new();
}

public static class Fa
{
    private const string Digits = "۰۱۲۳۴۵۶۷۸۹";
    /// <summary>تبدیل ارقام لاتین به فارسی برای متن‌های توضیحی</summary>
    public static string DigitsFa(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char ch in s)
            sb.Append(ch >= '0' && ch <= '9' ? Digits[ch - '0'] : ch);
        return sb.ToString();
    }

    public static string Num(double v, string format = "0.#") => DigitsFa(v.ToString(format, System.Globalization.CultureInfo.InvariantCulture));
}
