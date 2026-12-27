using System.Drawing.Imaging;
using System.Text;
using CctvStudio.Forms;
using CctvStudio.Services;

namespace CctvStudio;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        if (args.Length > 0 && args[0] == "--selftest")
            return SelfTest.Run(args.Length > 1 ? args[1] : Path.Combine(AppContext.BaseDirectory, "selftest"));
        if (args.Length > 0 && args[0] == "--shot")
            return RunShot(args.Length > 1 ? args[1] : "shot.png");
        if (args.Length > 0 && args[0] == "--simplesim")
            return RunSimpleSim(args.Length > 1 ? args[1] : "simplesim.png");
        if (args.Length > 0 && args[0] == "--biditest")
            return SelfTest.BidiTest(args.Length > 1 ? args[1] : "bidi.png");
        if (args.Length > 0 && args[0] == "--report")
            return SelfTest.ReportOnly(args.Length > 1 ? args[1] : "report.pdf");
        if (args.Length > 0 && args[0] == "--covmap")
            return CovMap.Run(args);

        string? open = args.Length > 0 && File.Exists(args[0]) ? args[0] : null;
        Application.Run(new MainForm(open));
        return 0;
    }

    /// <summary>اجرای برنامه، گرفتن عکس از پنجره و بستن (برای بررسی ظاهری)</summary>
    private static int RunShot(string outPng)
    {
        var form = new MainForm(null, autoSample: true);
        form.Shown += async (_, _) =>
        {
            form.TopMost = true;
            form.Activate();
            form.BringToFront();
            await Task.Delay(3800);
            try
            {
                File.WriteAllText(outPng + ".info.txt", form.DebugDump());
                var bounds = form.WindowState == FormWindowState.Maximized ? Screen.FromControl(form).WorkingArea : form.Bounds;
                using var bmp = new Bitmap(bounds.Width, bounds.Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                bmp.Save(outPng, ImageFormat.Png);
                // اسکرین‌شات دوم: انتخاب یک دوربین
                form.DebugSelectFirstCamera();
                await Task.Delay(1300);
                using var bmp2 = new Bitmap(bounds.Width, bounds.Height);
                using (var g = Graphics.FromImage(bmp2)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                bmp2.Save(Path.ChangeExtension(outPng, ".selected.png"), ImageFormat.Png);
                // اسکرین‌شات سوم: حالت ساده با یک دوربین وارِفوکال انتخاب‌شده (پوشش تک‌دوربینی + کابل)
                form.DebugOpenSimpleMode();
                await Task.Delay(2200);
                File.WriteAllText(outPng + ".simple.info.txt", form.DebugDump());
                using var bmp3 = new Bitmap(bounds.Width, bounds.Height);
                using (var g = Graphics.FromImage(bmp3)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                bmp3.Save(Path.ChangeExtension(outPng, ".simple.png"), ImageFormat.Png);
                // اسکرین‌شات چهارم: حالت «افزودن دوربین» (کارت دوربین جدید)
                form.DebugSimpleAddMode();
                await Task.Delay(900);
                File.WriteAllText(outPng + ".simple-add.info.txt", form.DebugDump());
                using (var bmp4 = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (var g = Graphics.FromImage(bmp4)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    bmp4.Save(Path.ChangeExtension(outPng, ".simple-add.png"), ImageFormat.Png);
                }
                // اسکرین‌شات پنجم: انتخاب رک + فهرست دوربین‌ها/رک‌ها
                form.DebugSimpleSelectRack();
                await Task.Delay(900);
                File.WriteAllText(outPng + ".simple-rack.info.txt", form.DebugDump());
                using (var bmp5 = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (var g = Graphics.FromImage(bmp5)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    bmp5.Save(Path.ChangeExtension(outPng, ".simple-rack.png"), ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                File.WriteAllText(outPng + ".err.txt", ex.ToString());
            }
            form.TopMost = false;
            form.Close();
        };
        Application.Run(form);
        return 0;
    }

    /// <summary>خودآزمایی تعاملی حالت ساده: شبیه‌سازی کلیک روی پلان برای افزودن رک/دوربین، تغییر رک، واگرد و تغییر مدل</summary>
    private static int RunSimpleSim(string outPng)
    {
        var form = new MainForm(null, autoSample: true);
        form.Shown += async (_, _) =>
        {
            form.TopMost = true;
            form.Activate();
            form.BringToFront();
            var log = new StringBuilder();
            try
            {
                await Task.Delay(3200);
                form.DebugOpenSimpleMode();
                await Task.Delay(400);

                form.DebugSimpleSimAdd();
                await Task.Delay(1800);
                log.AppendLine("=== 1) added rack R3 + camera (Dahua 3849 @ 6 mm) ===");
                log.AppendLine(form.DebugDump());
                log.AppendLine(form.SimpleSimCheck("add"));
                var bounds = form.WindowState == FormWindowState.Maximized ? Screen.FromControl(form).WorkingArea : form.Bounds;
                using (var b = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (var g = Graphics.FromImage(b)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    b.Save(Path.ChangeExtension(outPng, ".added.png"), ImageFormat.Png);
                }

                form.DebugSimpleSimUnassignRack();
                await Task.Delay(1500);
                log.AppendLine("=== 2) rack unassigned via combo (no rack) ===");
                log.AppendLine(form.DebugDump());
                log.AppendLine(form.SimpleSimCheck("unassign"));

                form.DebugUndo();
                await Task.Delay(1600);
                log.AppendLine("=== 3) after undo ===");
                log.AppendLine(form.DebugDump());
                log.AppendLine(form.SimpleSimCheck("undo"));

                form.DebugSimpleSimFixedModel();
                await Task.Delay(1800);
                log.AppendLine("=== 4) model changed to Hikvision 1347 2.8 mm (fixed lens) ===");
                log.AppendLine(form.DebugDump());
                log.AppendLine(form.SimpleSimCheck("fixed"));
                using (var b = new Bitmap(bounds.Width, bounds.Height))
                {
                    using (var g = Graphics.FromImage(b)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    b.Save(Path.ChangeExtension(outPng, ".fixed.png"), ImageFormat.Png);
                }

                string all = log.ToString();
                int pass = all.Split('\n').Count(l => l.Contains(": PASS "));
                int fail = all.Split('\n').Count(l => l.Contains(": FAIL "));
                log.AppendLine($"=== summary: PASS={pass} FAIL={fail} ===");
            }
            catch (Exception ex)
            {
                log.AppendLine("ERR " + ex);
            }
            File.WriteAllText(outPng + ".log.txt", log.ToString());
            form.TopMost = false;
            form.Close();
        };
        Application.Run(form);
        return 0;
    }
}

/// <summary>خودآزمایی بدون رابط گرافیکی: بارگذاری نمونه، محاسبهٔ پوشش و تولید خروجی‌ها</summary>
internal static class SelfTest
{
    public static int BidiTest(string outPng)
    {
        string[] lines =
        {
            "رک R1 – کنار ورودی سالن ۱ (اصلی)",
            "پلان جانمایی دوربین‌های مداربسته (CCTV) — صفحه ۱ از ۳ — کافی‌شاپ / رستوران",
            "ترکیب برند: رک R1: ۷ هایک‌ویژن ، رک R2: ۸ داهوا (جمع ۱۵ دوربین ۴ مگاپیکسل)",
            "اتصال R1 به R2: دو رشته فیبر نوری OM3 (LC) همراه با ۲ عدد مدیا کانورتر گیگابیت",
            "تورنت سقفی — ColorVu 4MP — 2.8 mm",
            "دام سقفی — WizMind 4MP — 2.7–12 mm موتورایز",
            "سالن ۲ – درب شرقی / خروجی ۲",
            "پوشش ۱۰۰٪ سالن‌ها (لانژ VIP، سالن ۱، بار، سالن وسط، سالن ۲)",
        };
        using var bmp = new Bitmap(1700, 60 + lines.Length * 2 * 44 + 20);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using var f = new Font("Tahoma", 15f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var fb = new Font("Tahoma", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var br = new SolidBrush(Color.Black);
        using var br2 = new SolidBrush(Color.FromArgb(200, 0, 0));
        using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        float y = 10;
        foreach (var ln in lines)
        {
            g.DrawString("plain:", fb, br2, 10, y + 8, sf);
            g.DrawString(ln, f, br, 70, y, sf);
            y += 40;
            g.DrawString("VIS:", fb, br2, 10, y + 8, sf);
            g.DrawString(CctvStudio.Services.ReportBuilder.Visual(ln), f, br, 70, y, sf);
            y += 48;
        }
        bmp.Save(outPng, ImageFormat.Png);
        return 0;
    }

    public static int ReportOnly(string pdfPath)
    {
        var sample = ProjectStore.FindSampleProject();
        if (sample == null) return 2;
        var p = ProjectStore.Load(sample);
        var cov = CoverageEngine.ComputeZones(p);
        var sum = Calc.Build(p, cov);
        using var plan = ProjectStore.DecodePlan(p);
        var pages = ReportBuilder.RenderAll(p, plan, sum, cov, 300, new ReportOptions());
        ReportBuilder.SavePdf(p, pages, pdfPath, 92);
        foreach (var b in pages) b.Dispose();
        return 0;
    }

    public static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var log = new StringBuilder();
        void L(string s) { log.AppendLine(s); Console.WriteLine(s); }
        try
        {
            string? sample = ProjectStore.FindSampleProject();
            L("sample: " + (sample ?? "NOT FOUND"));
            if (sample == null) return 2;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var p = ProjectStore.Load(sample);
            L($"loaded: plan {p.PlanWidth}x{p.PlanHeight} mpp={p.MetersPerPixel:0.000000} cams={p.Cameras.Count} racks={p.Racks.Count} zones={p.Zones.Count} ({sw.ElapsedMilliseconds} ms)");
            sw.Restart();
            var cov = CoverageEngine.ComputeZones(p);
            L($"coverage computed in {sw.ElapsedMilliseconds} ms:");
            L($"standard: {Standard.RefName(p.Settings)}");
            foreach (var z in cov.Zones) L($"  zone {z.ZoneName}: cone {z.Percent:0.0}% meets {z.LevelName} ({z.RequiredPx:0} px/m) = {z.MeetsPercent:0.0}% worst={z.WorstPx:0} px/m samples={z.Samples} area={z.AreaM2:0.0} m2 blindStored={z.BlindPoints.Count} weakStored={z.WeakPoints.Count} | " + string.Join(" ", z.LevelNames.Zip(z.LevelPercents, (n, v) => $"{n}:{v:0}%")));
            L($"  TOTAL cone {cov.TotalPercent:0.0}% meets {cov.TotalMeetsPercent:0.0}%");
            var sum = Calc.Build(p, cov);
            foreach (var rs in sum.Racks)
            {
                L($"  rack {rs.Rack.Name}: cams={rs.CameraCount} poe={rs.PoeWatts:0.0}/{rs.PoeBudgetW:0} ports={rs.PortsUsed}/{rs.Rack.SwitchPoePorts} cableSum={rs.CableSum:0} cableMax={rs.CableMax:0} storage={rs.StorageTbNeeded:0.0}/{rs.StorageTbCapacity:0} warnings={rs.Warnings.Count}");
                foreach (var w in rs.Warnings) L("    WARN " + w);
            }
            foreach (var c in p.Cameras)
            {
                var rack = Calc.RackOf(p, c);
                L($"  cam {c.Code}: cable={Calc.CableMeters(p, c, rack):0.0} m, hres={(c.HRes > 0 ? c.HRes.ToString() : "auto~" + CoverageEngine.HorizontalPixels(c).ToString("0"))}, dPerceive={CoverageEngine.DoriDistance(c, 125):0.0} m, dCharacterise={CoverageEngine.DoriDistance(c, 250):0.0} m, dValidate={CoverageEngine.DoriDistance(c, 500):0.0} m, dScrutinise={CoverageEngine.DoriDistance(c, 1500):0.0} m, angle={c.Angle:0} fov={c.Fov:0.#} range={c.RangeMeters:0.0} coneArea={CoverageEngine.ConeAreaM2(c, p.MetersPerPixel, CoverageEngine.BlockerSegments(p), p.Settings):0.0} m2");
            }

            using var plan = ProjectStore.DecodePlan(p);
            L("plan decoded: " + (plan != null ? $"{plan.Width}x{plan.Height}" : "NULL"));

            // ۱) خروجی کامل چهار صفحه‌ای PDF با ۳۰۰ DPI
            sw.Restart();
            var pages = ReportBuilder.RenderAll(p, plan, sum, cov, 300, new ReportOptions());
            L($"render {pages.Count} pages @300dpi in {sw.ElapsedMilliseconds} ms; sizes: " + string.Join(", ", pages.Select(b => $"{b.Width}x{b.Height}")));
            string pdf = Path.Combine(outDir, "گزارش-نمونه.pdf");
            ReportBuilder.SavePdf(p, pages, pdf, 92);
            L($"pdf: {pdf} ({new FileInfo(pdf).Length / 1024} KB)");
            pages[0].Save(Path.Combine(outDir, "sheet-1-plan.png"), ImageFormat.Png);
            pages[1].Save(Path.Combine(outDir, "sheet-2-schedule.png"), ImageFormat.Png);
            pages[2].Save(Path.Combine(outDir, "sheet-3-racks.png"), ImageFormat.Png);
            if (pages.Count > 3) pages[3].Save(Path.Combine(outDir, "sheet-4-compliance.png"), ImageFormat.Png);
            foreach (var b in pages) b.Dispose();

            // ۲) نسخهٔ DORI + نقاط کور
            var optDori = new ReportOptions { ShowDori = true, ShowBlind = true };
            using (var pg = ReportBuilder.RenderPage1(p, plan, cov, 150, optDori))
                pg.Save(Path.Combine(outDir, "sheet-1-dori-blind.png"), ImageFormat.Png);

            // ۳) تست بارگذاری PDF واقعی پلان (اگر موجود بود)
            string srcPdf = @"C:\Users\admin\Desktop\sky-kazemi\SALON ASLI.3 Model (1) (1) (1).pdf";
            if (File.Exists(srcPdf))
            {
                sw.Restart();
                int cnt = PlanLoader.GetPdfPageCount(srcPdf);
                using var page = PlanLoader.LoadPdfPage(srcPdf, 0, 100);
                L($"pdf import test: pages={cnt} page0={page.Width}x{page.Height} in {sw.ElapsedMilliseconds} ms");
                page.Save(Path.Combine(outDir, "pdf-import-page0.jpg"), ImageFormat.Jpeg);
            }

            // ۴) تست رفت‌وبرگشت ذخیره/بازکردن پروژه
            string projPath = Path.Combine(outDir, "sample-roundtrip.cctv.json");
            ProjectStore.Save(p, projPath);
            var p2 = ProjectStore.Load(projPath);
            L($"roundtrip: cams={p2.Cameras.Count} zones={p2.Zones.Count} planB64={(p2.PlanImageBase64.Length == p.PlanImageBase64.Length)} covEqual={CoverageEngine.ComputeZones(p2).TotalPercent:0.0}");
            // ۵) تست واگرد
            string snap = ProjectStore.Snapshot(p);
            var p3 = ProjectStore.RestoreSnapshot(snap, p);
            L($"undo snapshot: cams={p3.Cameras.Count} planKept={p3.PlanImageBase64.Length == p.PlanImageBase64.Length}");
            // ۶) تست افزودن دوربین/رک و دیوار
            var p4 = ProjectStore.Clone(p);
            p4.PlanImageBase64 = "";
            var nc = Factory.NewCamera(p4, 2000, 1500);
            p4.Cameras.Add(nc);
            var nr = Factory.NewRack(p4, 1000, 1000);
            p4.Racks.Add(nr);
            p4.Walls.Add(new Models.Wall { X1 = 1800, Y1 = 300, X2 = 2400, Y2 = 300 });
            var cov4 = CoverageEngine.ComputeZones(p4);
            L($"mutate test: newCam={nc.Code} newRack={nr.Name} coverageAfterWall={cov4.TotalPercent:0.0}% (was {cov.TotalPercent:0.0}%)");
            // ۷) تست مانع مستطیلی (ستون/میز) جلوی دوربین: باید مخروط پشت آن بریده و نقطهٔ کور محاسبه شود
            var p5 = ProjectStore.Clone(p); p5.PlanImageBase64 = "";
            var h06 = p5.Cameras.First(c => c.Code == "H-06");
            double mpp5 = p5.MetersPerPixel;
            double dist5 = 2.0 / mpp5; // میز ۲ متر جلوتر از دوربین روی مسیر دید
            double ax = h06.X + Math.Cos(h06.Angle * Math.PI / 180) * dist5, ay = h06.Y + Math.Sin(h06.Angle * Math.PI / 180) * dist5;
            p5.Obstacles.Add(new Models.Obstacle { Kind = "میز", X = ax, Y = ay, Width = 2.6, Depth = 0.8, Angle = h06.Angle });
            var cov5 = CoverageEngine.ComputeZones(p5);
            double areaBefore = CoverageEngine.ConeAreaM2(h06, mpp5, CoverageEngine.BlockerSegments(p), p.Settings);
            double areaAfter = CoverageEngine.ConeAreaM2(h06, mpp5, CoverageEngine.BlockerSegments(p5), p.Settings);
            L($"obstacle test: table 2.6x0.8m at 2m in front of H-06 → coverage {cov5.TotalPercent:0.0}% (was {cov.TotalPercent:0.0}%), meets {cov5.TotalMeetsPercent:0.0}% (was {cov.TotalMeetsPercent:0.0}%), blind points stored={cov5.Zones.Sum(z => z.BlindPoints.Count)}, weak points stored={cov5.Zones.Sum(z => z.WeakPoints.Count)}; H-06 cone area {areaBefore:0.0} -> {areaAfter:0.0} m2");
            foreach (var z in cov5.Zones) if (z.Percent < 99.95 || z.MeetsPercent < 99.95) L($"   zone {z.ZoneName}: cone {z.Percent:0.0}% meets {z.LevelName} {z.MeetsPercent:0.0}% blind={z.Samples - z.Covered} weak={z.WeakPoints.Count}");
            // خروجی تصویری نمونه با مانع
            if (plan != null)
            {
                using var pg2 = ReportBuilder.RenderPage1(p5, plan, cov5, 150, new ReportOptions { ShowBlind = true });
                pg2.Save(Path.Combine(outDir, "sheet-1-with-obstacle-blind.png"), ImageFormat.Png);
            }
            // ۸) بررسی مدل لنز واقعی (دیتاشیت ۲۰۲۵): FOV و برد Perceive هر مدل رسمی + رفت‌وبرگشت زوم↔FOV
            int lensChecked = 0;
            bool lensOk = true;
            foreach (var m in CctvStudio.Forms.ModelLibrary.All.Where(x => x.Official))
            {
                var lc = new Models.Camera { Megapixels = m.Mp, HRes = m.HRes, Fov = m.Fov, RangeMeters = 1 };
                if (m.Fisheye) { L($"lens {m.Model} [{m.Lens}]: fisheye 360°"); lensChecked++; continue; }
                if (m.VariFocal)
                {
                    var parts = new List<string>();
                    foreach (var f in new[] { m.ZoomMin, 4.0, 6.0, 9.0, m.ZoomMax }.Where(f => f >= m.ZoomMin - 1e-9 && f <= m.ZoomMax + 1e-9))
                    {
                        lc.FocalMm = f; lc.Fov = m.FovAtZoom(f);
                        parts.Add($"{f:0.0}mm→FOV {lc.Fov:0.0}°/P {CoverageEngine.DoriDistance(lc, 125):0.0}m");
                        double back = m.FocalAtFov(lc.Fov);
                        if (Math.Abs(back - f) > 0.02) { lensOk = false; L($"   ROUNDTRIP MISMATCH zoom f={f:0.0} back={back:0.000}"); }
                    }
                    foreach (var fov in new[] { m.FovMax, 90.0, 60.0, m.FovMin }.Where(v => v <= m.FovMax + 1e-9 && v >= m.FovMin - 1e-9))
                    {
                        double back = m.FovAtZoom(m.FocalAtFov(fov));
                        if (Math.Abs(back - fov) > 0.05) { lensOk = false; L($"   ROUNDTRIP MISMATCH fov={fov:0.0} back={back:0.000}"); }
                    }
                    L($"lens {m.Model} [{m.Lens}] varifocal {m.ZoomMin}–{m.ZoomMax}mm, datasheet FOV {m.FovMax}°–{m.FovMin}°, HRes {m.HRes}x{m.VRes}, PoE {m.PoeWatts}W: " + string.Join(" · ", parts));
                }
                else
                {
                    lc.Fov = m.Fov;
                    L($"lens {m.Model} [{m.Lens}] fixed FOV {m.Fov}°, HRes {m.HRes}x{m.VRes}, PoE {m.PoeWatts}W → Perceive {CoverageEngine.DoriDistance(lc, 125):0.0} m");
                }
                lensChecked++;
            }
            L($"lens model: checked {lensChecked} official models, zoom↔FOV roundtrip {(lensOk ? "OK" : "FAILED")}");
            L("OK");
            return 0;
        }
        catch (Exception ex)
        {
            L("FAILED: " + ex);
            return 1;
        }
        finally
        {
            File.WriteAllText(Path.Combine(outDir, "selftest.log"), log.ToString(), new UTF8Encoding(false));
        }
    }
}
