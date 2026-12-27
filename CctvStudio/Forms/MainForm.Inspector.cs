using System.Text;
using CctvStudio.Models;
using CctvStudio.Services;

namespace CctvStudio.Forms;

public sealed partial class MainForm
{
    // ======================= کمک‌های ساخت بازرس =======================
    private static TableLayoutPanel NewInspectorTable()
    {
        var tl = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Padding = new Padding(8, 6, 8, 16),
            BackColor = Theme.Panel,
            RightToLeft = RightToLeft.Yes
        };
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122));
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return tl;
    }

    private static void Section(TableLayoutPanel tl, string title)
    {
        var l = Theme.Label(title, font: Theme.UiSection, color: Theme.Accent);
        l.Margin = new Padding(2, 14, 2, 5);
        int r = tl.RowCount;
        tl.RowCount = r + 1;
        tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tl.Controls.Add(l, 0, r);
        tl.SetColumnSpan(l, 2);
    }

    private static void Row(TableLayoutPanel tl, string label, Control c)
    {
        var l = Theme.Label(label);
        l.Dock = DockStyle.Fill;
        l.TextAlign = ContentAlignment.MiddleRight;
        l.Margin = new Padding(2, 6, 2, 2);
        int r = tl.RowCount;
        tl.RowCount = r + 1;
        tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tl.Controls.Add(l, 0, r);
        c.Dock = DockStyle.Fill;
        tl.Controls.Add(c, 1, r);
    }

    private static void Wide(TableLayoutPanel tl, Control c)
    {
        int r = tl.RowCount;
        tl.RowCount = r + 1;
        tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        c.Dock = DockStyle.Fill;
        tl.Controls.Add(c, 0, r);
        tl.SetColumnSpan(c, 2);
    }

    private Label InfoLabel(string text, Color? color = null)
    {
        var l = new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(318, 0),
            Font = Theme.UiFont,
            ForeColor = color ?? Theme.Ink,
            BackColor = Theme.PanelAlt,
            Padding = new Padding(8, 6, 8, 6),
            Margin = new Padding(3, 6, 3, 6),
            UseMnemonic = false
        };
        return l;
    }

    private Label HintLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(318, 0),
            Font = Theme.UiSmall,
            ForeColor = Theme.Muted,
            Margin = new Padding(3, 1, 3, 6),
            UseMnemonic = false
        };
    }

    private FlowLayoutPanel ButtonBar(params Control[] buttons)
    {
        var fl = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = true, Margin = new Padding(0, 4, 0, 4), BackColor = Theme.Panel };
        foreach (var b in buttons) fl.Controls.Add(b);
        return fl;
    }

    // ======================= ویرایش از بازرس =======================
    private void BeginEdit(string tag)
    {
        if (_suppress) return;
        var now = DateTime.UtcNow;
        if (_editTag != tag || (now - _editTime).TotalMilliseconds > 1500) PushUndo();
        _editTag = tag;
        _editTime = now;
    }

    private void AfterInspectorEdit(bool rebuild = false)
    {
        if (_suppress) return;
        _canvas.Invalidate();
        RefreshLists();
        _summary = Calc.Build(_p, _coverage);
        UpdateSummaryPanel();
        UpdateStatus();
        MarkDirty();
        ScheduleCoverage();
        if (rebuild) BuildInspector();
    }

    // ======================= ساخت بازرس =======================
    private void BuildInspector()
    {
        if (_designMode) return;
        _inspector.SuspendLayout();
        _inspector.Controls.Clear();
        bool prev = _suppress;
        _suppress = true;
        try
        {
            switch (_canvas.SelectedKind)
            {
                case "cam" when _canvas.SelectedCamera != null:
                    _inspector.Controls.Add(BuildCameraInspector(_canvas.SelectedCamera)); break;
                case "rack" when _canvas.SelectedRack != null:
                    _inspector.Controls.Add(BuildRackInspector(_canvas.SelectedRack)); break;
                case "zone" when _canvas.SelectedZone != null:
                    _inspector.Controls.Add(BuildZoneInspector(_canvas.SelectedZone)); break;
                case "wall":
                    _inspector.Controls.Add(BuildWallInspector()); break;
                case "obstacle" when _canvas.SelectedObstacle != null:
                    _inspector.Controls.Add(BuildObstacleInspector(_canvas.SelectedObstacle)); break;
                default:
                    _inspector.Controls.Add(BuildProjectInspector()); break;
            }
        }
        finally
        {
            _suppress = prev;
            _inspector.ResumeLayout(true);
            _inspector.AutoScrollPosition = new Point(0, _inspector.VerticalScroll.Value);
        }
    }

    private Button BackToProjectButton() => Theme.Button("← تنظیمات پروژه", (_, _) => _canvas.Select(null, null));

    // ---------- بازرس دوربین ----------
    private Control BuildCameraInspector(Camera c)
    {
        var tl = NewInspectorTable();
        string id = c.Id;

        string brand = c.Brand;
        var head = Theme.Label($"دوربین {c.Code}" + (c.Enabled ? "" : " (غیرفعال)"), font: Theme.UiTitle, color: Palette.Parse(c.Color, Theme.Accent));
        head.Margin = new Padding(2, 4, 2, 0);
        Wide(tl, head);

        Section(tl, "مشخصات");
        Row(tl, "کد:", Theme.TextBox(c.Code, v => { if (_suppress) return; BeginEdit(id + ":code"); c.Code = v.Trim(); AfterInspectorEdit(); }));
        Row(tl, "نام / محل نصب:", Theme.TextBox(c.Name, v => { if (_suppress) return; BeginEdit(id + ":name"); c.Name = v; AfterInspectorEdit(); }, multiline: true));
        Row(tl, "کاربرد و پوشش:", Theme.TextBox(c.Purpose, v => { if (_suppress) return; BeginEdit(id + ":purpose"); c.Purpose = v; AfterInspectorEdit(); }, multiline: true));
        Row(tl, "برند:", Theme.TextBox(c.Brand, v => { if (_suppress) return; BeginEdit(id + ":brand"); c.Brand = v; AfterInspectorEdit(); }));
        Row(tl, "مدل:", Theme.TextBox(c.Model, v => { if (_suppress) return; BeginEdit(id + ":model"); c.Model = v; AfterInspectorEdit(); }));
        var btnLib = Theme.Button("کتابخانهٔ مدل‌ها...", (_, _) =>
        {
            using var dlg = new ModelLibraryForm();
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.Selected != null)
            {
                var m = dlg.Selected;
                BeginEdit(id + ":model");
                // FOV واقعی و برد Perceive طبق HRes و لنز دیتاشیت (لنز موتورایز: از کم‌ترین فاصلهٔ کانونی شروع می‌شود)
                ApplyModelToCamera(c, m, null);
                _editTag = "";
                AfterInspectorEdit(rebuild: true);
                _stHint.Text = $"مدل {m.Model} اعمال شد.";
            }
        });
        btnLib.Height = 28;
        Wide(tl, ButtonBar(btnLib));
        Row(tl, "نوع نصب:", Theme.Combo(new[] { "تورنت سقفی", "دام سقفی", "بولت", "دام PTZ", "فیش‌آی ۳۶۰°" }.Append(c.Kind).Distinct(), c.Kind, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":kind"); c.Kind = v;
            if (v.Contains("فیش")) c.Fov = 360; else if (CoverageEngine.IsFisheye(c) && v != "فیش‌آی ۳۶۰°") c.Fov = 110;
            AfterInspectorEdit(rebuild: true);
        }));
        Row(tl, "لنز / حسگر:", Theme.TextBox(c.Lens, v => { if (_suppress) return; BeginEdit(id + ":lens"); c.Lens = v; AfterInspectorEdit(); }));
        Row(tl, "رنگ:", Theme.ColorSwatch(Palette.Parse(c.Color, Color.FromArgb(232, 89, 12)), col =>
        {
            BeginEdit(id + ":color"); c.Color = Theme.Hex(col); AfterInspectorEdit();
        }));
        Row(tl, "رک مربوطه:", Theme.Combo(new[] { "— بدون رک —" }.Concat(_p.Racks.Select(r => "رک " + r.Name)), Calc.RackOf(_p, c) is Rack rr ? "رک " + rr.Name : "— بدون رک —", v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":rack");
            var rack = _p.Racks.FirstOrDefault(r => "رک " + r.Name == v);
            c.RackId = rack?.Id ?? "";
            if (rack != null) c.Color = rack.Color;
            _editTag = "";
            AfterInspectorEdit(rebuild: true);
        }));
        Row(tl, "فعال:", Theme.Check("دوربین فعال است (در پوشش و محاسبات لحاظ شود)", c.Enabled, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":enabled"); c.Enabled = v; _editTag = "";
            AfterInspectorEdit(rebuild: true);
        }));

        Section(tl, "جانمایی و زاویه دید");
        Row(tl, "زاویه دید (°):", Theme.Number((decimal)c.Angle, 0, 359.9m, 5, 1, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":angle"); c.Angle = Geo.Norm360((double)v); AfterInspectorEdit();
        }));
        var b1 = Theme.Button("−45°", (_, _) => { _canvas.RotateSelected(-45); BuildInspector(); }); b1.Width = 62; b1.RightToLeft = RightToLeft.No;
        var b2 = Theme.Button("−15°", (_, _) => { _canvas.RotateSelected(-15); BuildInspector(); }); b2.Width = 62; b2.RightToLeft = RightToLeft.No;
        var b3 = Theme.Button("+15°", (_, _) => { _canvas.RotateSelected(15); BuildInspector(); }); b3.Width = 62; b3.RightToLeft = RightToLeft.No;
        var b4 = Theme.Button("+45°", (_, _) => { _canvas.RotateSelected(45); BuildInspector(); }); b4.Width = 62; b4.RightToLeft = RightToLeft.No;
        Wide(tl, ButtonBar(b1, b2, b3, b4));
        Wide(tl, HintLabel("همچنین می‌توانید دستگیرهٔ دایره‌ای جلوی دوربین را روی پلان بچرخانید (Shift = گام ۱۵°) یا کلید R را بزنید."));
        Row(tl, "زاویه دید افقی FOV (°):", Theme.Number((decimal)c.Fov, 15, 360, 5, 1, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":fov"); c.Fov = (double)v; AfterInspectorEdit();
        }));
        Row(tl, "برد مفید پوشش (متر):", Theme.Number((decimal)c.RangeMeters, 0.5m, 150, 0.5m, 1, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":range"); c.RangeMeters = (double)v; AfterInspectorEdit();
        }));
        Row(tl, "ارتفاع نصب (متر):", Theme.Number((decimal)c.MountHeight, 0.5m, 20, 0.1m, 1, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":mount"); c.MountHeight = (double)v; AfterInspectorEdit();
        }));
        Row(tl, "شیب رو به پایین (°):", Theme.Number((decimal)c.TiltDown, 0, 80, 1, 0, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":tilt"); c.TiltDown = (double)v; AfterInspectorEdit();
        }));
        Wide(tl, HintLabel("شیب ۰ = پوشش از پایهٔ نصب تا انتهای برد. با شیب بیشتر از صفر، ناحیهٔ کور پایه (زیر دوربین) محاسبه و از پوشش کم می‌شود."));

        Wide(tl, InfoLabel(CameraInfo(c)));

        Section(tl, "شبکه و ضبط");
        Row(tl, "مگاپیکسل:", Theme.Number(c.Megapixels, 1, 60, 1, 0, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":mp"); c.Megapixels = (int)v; AfterInspectorEdit();
        }));
        Row(tl, "پیکسل افقی HRes:", Theme.Number(c.HRes, 0, 16000, 32, 0, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":hres"); c.HRes = (int)v; AfterInspectorEdit();
        }));
        Wide(tl, HintLabel("۰ = محاسبهٔ خودکار از مگاپیکسل (نسبت ۱۶:۹). برای دقت استاندارد، پیکسل افقی واقعی حسگر را از دیتاشیت وارد کنید (مثلاً ۲۵۶۰×۱۴۴۰ ← ۲۵۶۰ یا ۳۸۴۰×۲۱۶۰ ← ۳۸۴۰). با انتخاب مدل از کتابخانه خودکار پر می‌شود."));
        Row(tl, "بیت‌ریت (Mbps):", Theme.Number((decimal)c.BitrateMbps, 0.5m, 100, 0.5m, 1, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":bitrate"); c.BitrateMbps = (double)v; AfterInspectorEdit(rebuild: true);
        }));
        Row(tl, "توان PoE (وات):", Theme.Number((decimal)c.PoeWatts, 0, 90, 0.5m, 1, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":poe"); c.PoeWatts = (double)v; AfterInspectorEdit();
        }));
        var rackNow = Calc.RackOf(_p, c);
        double autoCable = Calc.CableMeters(_p, c, rackNow);
        Row(tl, "طول کابل دستی (متر):", Theme.Number((decimal)(c.CableOverride ?? 0), 0, 500, 1, 0, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":cable"); c.CableOverride = v > 0 ? (double)v : null; AfterInspectorEdit(rebuild: true);
        }));
        Wide(tl, HintLabel(c.CableOverride is > 0
            ? $"طول دستی فعال است. (محاسبهٔ خودکار: ≈ {Fa.Num(autoCable, "0")} متر)"
            : $"۰ = محاسبهٔ خودکار بر اساس فاصله تا رک: ≈ {Fa.Num(autoCable, "0")} متر (مسیر {Fa.Num(_p.Settings.RoutingFactor * 100, "0")}٪ + {Fa.Num(_p.Settings.SlackMeters, "0")} متر پرت)"));

        Section(tl, "عملیات");
        var bDup = Theme.Button("کپی از دوربین", (_, _) => { DuplicateSelected(); BuildInspector(); }); bDup.Width = 118;
        var bDel = Theme.Button("حذف دوربین", (_, _) => { DeleteSelected(); }, danger: true); bDel.Width = 100;
        var bBack = BackToProjectButton(); bBack.Width = 120;
        Wide(tl, ButtonBar(bDup, bDel));
        Wide(tl, ButtonBar(bBack));
        return tl;
    }

    private string CameraInfo(Camera c)
    {
        var s = _p.Settings;
        var sb = new StringBuilder();
        bool fish = CoverageEngine.IsFisheye(c);
        if (fish)
        {
            sb.Append($"فیش‌آی ۳۶۰° — برد {Fa.Num(c.RangeMeters, "0.#")} متر");
        }
        else
        {
            sb.Append($"زاویهٔ دید {Fa.Num(c.Fov, "0.#")}° — برد {Fa.Num(c.RangeMeters, "0.#")} متر — پیکسل افقی {Fa.Num(Math.Round(CoverageEngine.HorizontalPixels(c), 0), "0")}{(c.HRes > 0 ? " (دیتاشیت)" : " (تخمینی از مگاپیکسل)")}");
            if (Standard.IsLegacy(s.Standard))
            {
                double dId = CoverageEngine.DoriDistance(c, s.IdentifyPxPerM);
                double dRec = CoverageEngine.DoriDistance(c, s.RecognizePxPerM);
                double dObs = CoverageEngine.DoriDistance(c, s.ObservePxPerM);
                double dDet = CoverageEngine.DoriDistance(c, s.DetectPxPerM);
                sb.Append($"\nDORI ۲۰۱۴: شناسایی تا {Fa.Num(dId, "0.#")} م — تشخیص هویت تا {Fa.Num(dRec, "0.#")} م — مشاهده تا {Fa.Num(dObs, "0.#")} م — کشف تا {Fa.Num(dDet, "0.#")} م");
            }
            else
            {
                // سطوح IEC 62676-4:2025 (فاصله‌ای که تراکم به سطح می‌رسد)
                var parts = new List<string>();
                foreach (var lv in Standard.Levels2025.Where(l => l.PxPerM >= 80))
                    parts.Add($"{lv.Name} ({Fa.Num(lv.PxPerM, "0")}) تا {Fa.Num(CoverageEngine.DoriDistance(c, lv.PxPerM), "0.#")} م");
                sb.Append("\nسطوح IEC 62676-4:2025: " + string.Join(" — ", parts));
            }
        }
        var rack = Calc.RackOf(_p, c);
        double cable = Calc.CableMeters(_p, c, rack);
        if (rack == null) sb.Append("\nرک: بدون رک — کابل محاسبه نمی‌شود");
        else
        {
            sb.Append($"\nکابل تا رک {rack.Name}: ≈ {Fa.Num(cable, "0")} متر");
            if (cable > s.MaxCableMeters) sb.Append($"  ⚠ بیش از حد مجاز ({Fa.Num(s.MaxCableMeters, "0")} متر)");
        }
        if (c.TiltDown > 0.05)
        {
            var (inner, outer) = CoverageEngine.RadiiMeters(c, s);
            sb.Append($"\nناحیهٔ کور پایه (زیر دوربین): تا شعاع {Fa.Num(inner, "0.#")} متر — پوشش مؤثر از {Fa.Num(inner, "0.#")} تا {Fa.Num(outer, "0.#")} متر");
        }
        double storage = Calc.StorageTb(c.BitrateMbps, s.StorageDays);
        sb.Append($"\nذخیره‌سازی این دوربین ({Fa.Num(s.StorageDays, "0")} روز، {Fa.Num(c.BitrateMbps, "0.#")} Mbps): ≈ {Fa.Num(storage, "0.#")} ترابایت");
        return sb.ToString();
    }

    // ---------- بازرس رک ----------
    private Control BuildRackInspector(Rack r)
    {
        var tl = NewInspectorTable();
        string id = r.Id;
        var head = Theme.Label($"رک {r.Name}", font: Theme.UiTitle, color: Palette.Parse(r.Color, Theme.Accent));
        head.Margin = new Padding(2, 4, 2, 0);
        Wide(tl, head);

        Section(tl, "مشخصات رک");
        Row(tl, "نام رک:", Theme.TextBox(r.Name, v => { if (_suppress) return; BeginEdit(id + ":name"); r.Name = v.Trim(); AfterInspectorEdit(); }));
        Row(tl, "محل نصب:", Theme.TextBox(r.Location, v => { if (_suppress) return; BeginEdit(id + ":loc"); r.Location = v; AfterInspectorEdit(); }, multiline: true));
        Row(tl, "رنگ:", Theme.ColorSwatch(Palette.Parse(r.Color, Color.FromArgb(46, 125, 50)), col => { BeginEdit(id + ":color"); r.Color = Theme.Hex(col); AfterInspectorEdit(rebuild: true); }));
        Row(tl, "اندازهٔ رک (یونیت):", Theme.Number(r.RackUnits, 6, 48, 1, 0, v => { if (_suppress) return; BeginEdit(id + ":ru"); r.RackUnits = (int)v; AfterInspectorEdit(); }));

        Section(tl, "دستگاه ضبط NVR");
        Row(tl, "مدل NVR:", Theme.TextBox(r.NvrModel, v => { if (_suppress) return; BeginEdit(id + ":nvr"); r.NvrModel = v; AfterInspectorEdit(); }));
        Row(tl, "تعداد کانال:", Theme.Number(r.NvrChannels, 4, 128, 4, 0, v => { if (_suppress) return; BeginEdit(id + ":ch"); r.NvrChannels = (int)v; AfterInspectorEdit(); }));
        Row(tl, "تعداد هارد:", Theme.Number(r.HddCount, 0, 16, 1, 0, v => { if (_suppress) return; BeginEdit(id + ":hddn"); r.HddCount = (int)v; AfterInspectorEdit(rebuild: true); }));
        Row(tl, "ظرفیت هر هارد (TB):", Theme.Number((decimal)r.HddTbEach, 0, 30, 1, 1, v => { if (_suppress) return; BeginEdit(id + ":hddtb"); r.HddTbEach = (double)v; AfterInspectorEdit(rebuild: true); }));

        Section(tl, "سوئیچ PoE و تغذیه");
        Row(tl, "مدل سوئیچ:", Theme.TextBox(r.SwitchModel, v => { if (_suppress) return; BeginEdit(id + ":sw"); r.SwitchModel = v; AfterInspectorEdit(); }));
        Row(tl, "پورت PoE:", Theme.Number(r.SwitchPoePorts, 1, 96, 1, 0, v => { if (_suppress) return; BeginEdit(id + ":ports"); r.SwitchPoePorts = (int)v; AfterInspectorEdit(rebuild: true); }));
        Row(tl, "بودجهٔ PoE (وات):", Theme.Number((decimal)r.PoeBudgetW, 0, 2000, 5, 0, v => { if (_suppress) return; BeginEdit(id + ":budget"); r.PoeBudgetW = (double)v; AfterInspectorEdit(rebuild: true); }));
        Row(tl, "UPS:", Theme.TextBox(r.UpsNote, v => { if (_suppress) return; BeginEdit(id + ":ups"); r.UpsNote = v; AfterInspectorEdit(); }));
        Row(tl, "یادداشت رک:", Theme.TextBox(r.Notes, v => { if (_suppress) return; BeginEdit(id + ":notes"); r.Notes = v; AfterInspectorEdit(); }, multiline: true));

        Section(tl, "تجهیزات اضافه (هر خط: نام | مشخصات | تعداد)");
        string eqText = string.Join("\r\n", r.Equipment.Select(e => $"{e.Name} | {e.Spec} | {e.Qty}"));
        Wide(tl, Theme.TextBox(eqText, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":equip");
            var list = new List<EquipmentItem>();
            foreach (var line in v.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split('|');
                var it = new EquipmentItem { Name = parts[0].Trim(), Spec = parts.Length > 1 ? parts[1].Trim() : "", Qty = 1 };
                if (parts.Length > 2 && int.TryParse(parts[2].Trim(), out int q) && q > 0) it.Qty = q;
                if (it.Name.Length > 0) list.Add(it);
            }
            r.Equipment = list;
            AfterInspectorEdit();
        }, multiline: true));

        Section(tl, "وضعیت رک");
        var rs = _summary.Racks.FirstOrDefault(x => x.Rack.Id == r.Id);
        if (rs != null)
        {
            string info =
                $"دوربین‌های این رک: {Fa.Num(rs.CameraCount, "0")} (فعال {Fa.Num(rs.EnabledCount, "0")})\n" +
                $"بار PoE: {Fa.Num(rs.PoeWatts, "0.#")} از {Fa.Num(r.PoeBudgetW, "0")} وات ({Fa.Num(rs.PoeUtilizationPercent, "0")}٪)\n" +
                $"پورت PoE: {Fa.Num(rs.PortsUsed, "0")} از {Fa.Num(r.SwitchPoePorts, "0")} — کانال NVR: {Fa.Num(rs.EnabledCount, "0")} از {Fa.Num(r.NvrChannels, "0")}\n" +
                $"کابل: جمع {Fa.Num(rs.CableSum, "0")} متر — بیشترین {Fa.Num(rs.CableMax, "0")} متر\n" +
                $"ذخیره‌سازی ({Fa.Num(_p.Settings.StorageDays, "0")} روز): نیاز {Fa.Num(rs.StorageTbNeeded, "0.#")} از {Fa.Num(rs.StorageTbCapacity, "0.#")} ترابایت";
            Wide(tl, InfoLabel(info));
            if (rs.Warnings.Count > 0)
                foreach (var w in rs.Warnings) Wide(tl, InfoLabel("⚠ " + w, Theme.Danger));
            else Wide(tl, InfoLabel("✓ وضعیت: مناسب", Theme.Ok));
        }

        Section(tl, "عملیات");
        var bDel = Theme.Button("حذف رک", (_, _) => { DeleteSelected(); }, danger: true); bDel.Width = 100;
        var bBack = BackToProjectButton(); bBack.Width = 120;
        Wide(tl, ButtonBar(bDel, bBack));
        return tl;
    }

    // ---------- بازرس ناحیه ----------
    private Control BuildZoneInspector(Zone z)
    {
        var tl = NewInspectorTable();
        string id = z.Id;
        var head = Theme.Label($"ناحیهٔ «{z.Name}»", font: Theme.UiTitle, color: Palette.Parse(z.Color, Theme.Accent));
        head.Margin = new Padding(2, 4, 2, 0);
        Wide(tl, head);

        Section(tl, "مشخصات ناحیه");
        Row(tl, "نام ناحیه:", Theme.TextBox(z.Name, v => { if (_suppress) return; BeginEdit(id + ":name"); z.Name = v; AfterInspectorEdit(rebuild: false); _canvas.Invalidate(); }));
        Row(tl, "رنگ:", Theme.ColorSwatch(Palette.Parse(z.Color, Color.FromArgb(14, 165, 233)), col => { BeginEdit(id + ":color"); z.Color = Theme.Hex(col); AfterInspectorEdit(rebuild: true); }));
        Row(tl, "هدف:", Theme.Check("پوشش ۱۰۰٪ الزامی است (هشدار در صورت نقص پوشش)", z.Target100, v => { if (_suppress) return; BeginEdit(id + ":target"); z.Target100 = v; _editTag = ""; AfterInspectorEdit(rebuild: true); }));

        var ps = _p.Settings;
        var lvls = Standard.LevelsFor(ps).ToList();
        var lvlNames = new List<string> { "بدون الزام سطح کیفی (فقط پوشش مخروطی)" };
        lvlNames.AddRange(lvls.Select(l => l.Label));
        bool noLevel = string.Equals(z.Level, "none", StringComparison.OrdinalIgnoreCase);
        var curLv = noLevel ? null : Standard.Find(ps, z.Level);
        string curName = noLevel ? lvlNames[0] : (lvlNames.FirstOrDefault(n => curLv != null && n.StartsWith(curLv.Name + " ")) ?? lvlNames[0]);
        Row(tl, "سطح کیفیت لازم:", Theme.Combo(lvlNames, curName, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":level");
            var hit = lvls.FirstOrDefault(l => l.Label == v);
            z.Level = hit?.Key ?? "none";
            _editTag = "";
            AfterInspectorEdit(rebuild: true);
        }));
        Wide(tl, HintLabel(Standard.IsLegacy(ps.Standard)
            ? "سطح هر ناحیه را بر اساس کاربری‌اش انتخاب کنید (DORI ۲۰۱۴: Observe ۶۲٫۵، Recognise ۱۲۵، Identify ۲۵۰ و Detect ۲۵ پیکسل بر متر)."
            : "طبق IEC 62676-4:2025 سطح هر ناحیه را بر اساس کاربری‌اش انتخاب کنید: Perceive (۱۲۵) برای پوشش عمومی سالن، Characterise (۲۵۰) برای لانژ VIP و بار، Validate (۵۰۰) برای صندوق (POS)."));

        Section(tl, "پوشش و انطباق ناحیه");
        var zc = _coverage?.Find(z.Id);
        if (zc == null) Wide(tl, InfoLabel("در حال محاسبهٔ پوشش...", Theme.Muted));
        else
        {
            bool coneOk = zc.Percent >= 99.95;
            bool hasReq = zc.RequiredPx > 0;
            bool lvlOk = !hasReq || zc.MeetsPercent >= 99.95;
            bool ok = coneOk && lvlOk;
            string info = $"پوشش مخروطی: {Fa.Num(zc.Percent, "0.#")}٪" + (coneOk ? "  ✓ کامل" : z.Target100 ? "  ⚠ نقص پوشش" : "") + "\n" +
                          (hasReq
                              ? $"سطح لازم: {zc.LevelName} ({Fa.Num(zc.RequiredPx, "0")} px/m) — انطباق: {Fa.Num(zc.MeetsPercent, "0.#")}٪" + (lvlOk ? "  ✓ منطبق" : "  ⚠ زیر سطح") + "\n" +
                                $"کمترین تراکم در نقاط پوشش‌داده: {Fa.Num(zc.WorstPx, "0")} px/m — {Fa.Num(zc.Samples - zc.Meets, "0")} نقطه زیر سطح لازم\n"
                              : "بدون الزام سطح کیفی برای این ناحیه\n") +
                          $"مساحت: {Fa.Num(zc.AreaM2, "0.#")} مترمربع — پوشش‌داده: {Fa.Num(zc.CoveredAreaM2, "0.#")} مترمربع\n" +
                          $"{Fa.Num(zc.Samples, "0")} نقطه نمونه — {Fa.Num(zc.Samples - zc.Covered, "0")} نقطه بدون پوشش\n" +
                          $"فاصله نمونه‌برداری: {Fa.Num(_p.Settings.SampleSpacingMeters, "0.##")} متر";
            Wide(tl, InfoLabel(info, ok ? Theme.Ok : Theme.Danger));
            if (!ok && (z.Target100 || hasReq))
                Wide(tl, HintLabel("راه‌حل: یک دوربین نزدیک ناحیه اضافه کنید، مدل با رزولوشن بالاتر (HRes بیشتر) یا لنز باریک‌تر (FOV کمتر) انتخاب کنید، برد/زاویهٔ دید دوربین‌های مجاور را افزایش دهید، یا دوربین را بچرخانید. با روشن‌کردن لایهٔ «نقاط کور»، نقاط بدون پوشش (قرمز) و نقاط زیر سطح لازم (کهربایی) نمایش داده می‌شوند."));
        }

        Section(tl, "عملیات");
        var bDel = Theme.Button("حذف ناحیه", (_, _) => { DeleteSelected(); }, danger: true); bDel.Width = 100;
        var bBack = BackToProjectButton(); bBack.Width = 120;
        Wide(tl, ButtonBar(bDel, bBack));
        return tl;
    }

    // ---------- بازرس مانع (ستون / میز / کنسول) ----------
    private Control BuildObstacleInspector(Obstacle o)
    {
        var tl = NewInspectorTable();
        string id = o.Id;
        var head = Theme.Label(string.IsNullOrWhiteSpace(o.Name) ? $"مانع: {o.Kind}" : $"مانع: {o.Name}", font: Theme.UiTitle, color: Palette.Parse(o.Color, Theme.Accent));
        head.Margin = new Padding(2, 4, 2, 0);
        Wide(tl, head);
        Wide(tl, HintLabel("این مانع دید دوربین‌ها را می‌بندد: هر پرتوی مخروط که به آن برخورد کند پیش از مانع قطع می‌شود و سطح پشت مانع به‌عنوان «نقطهٔ کور» در محاسبهٔ پوشش ناحیه‌ها لحاظ می‌شود."));

        Section(tl, "مشخصات مانع");
        Row(tl, "نوع مانع:", Theme.Combo(new[] { "ستون", "میز", "کنسول / بار", "گیشه / صندوق", "دیوار کوتاه / تیغه", "گیاه / المان دکور", "سایر" }.Append(o.Kind).Distinct(), o.Kind, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":kind"); o.Kind = v; _editTag = "";
            AfterInspectorEdit(rebuild: true);
        }));
        Row(tl, "نام / توضیح:", Theme.TextBox(o.Name, v => { if (_suppress) return; BeginEdit(id + ":name"); o.Name = v; AfterInspectorEdit(); }));
        Row(tl, "عرض (متر):", Theme.Number((decimal)o.Width, 0.05m, 100m, 0.1m, 2, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":w"); o.Width = (double)v; AfterInspectorEdit();
        }));
        Row(tl, "عمق (متر):", Theme.Number((decimal)o.Depth, 0.05m, 100m, 0.1m, 2, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":d"); o.Depth = (double)v; AfterInspectorEdit();
        }));
        Row(tl, "زاویهٔ چرخش (°):", Theme.Number((decimal)o.Angle, 0m, 359m, 5m, 0, v =>
        {
            if (_suppress) return;
            BeginEdit(id + ":a"); o.Angle = (double)v; AfterInspectorEdit();
        }));
        Row(tl, "رنگ:", Theme.ColorSwatch(Palette.Parse(o.Color, Color.FromArgb(71, 85, 105)), col => { BeginEdit(id + ":color"); o.Color = Theme.Hex(col); AfterInspectorEdit(rebuild: true); }));

        Section(tl, "اثر روی پوشش");
        double mpp = _p.MetersPerPixel > 0 ? _p.MetersPerPixel : 0.01;
        double areaM2 = o.Width * o.Depth;
        var corners = CoverageEngine.ObstacleCorners(o, mpp);
        double cx = corners.Average(q => q.X) * mpp, cy = corners.Average(q => q.Y) * mpp;
        Wide(tl, InfoLabel($"محل مرکز: X ≈ {Fa.Num(cx, "0.0")} متر ، Y ≈ {Fa.Num(cy, "0.0")} متر\nمساحت سایه‌انداز مانع: {Fa.Num(areaM2, "0.##")} مترمربع — سایهٔ (نقطهٔ کور) پشت آن تا انتهای برد دوربین‌های مقابل ادامه دارد."));
        if (_coverage != null && _coverage.Zones.Count > 0)
        {
            bool anyShort = _p.Zones.Any(z => { var zc0 = _coverage.Find(z.Id); return zc0 != null && ((z.Target100 && zc0.Percent < 99.95) || (zc0.RequiredPx > 0 && zc0.MeetsPercent < 99.95)); });
            if (anyShort) Wide(tl, InfoLabel("⚠ با این مانع، برخی نواحی هدف دیگر پوشش کامل یا سطح کیفی موردنیاز ندارند. لایهٔ «نقاط کور» را روشن کنید تا محدودهٔ سایه (قرمز) و نقاط زیر سطح لازم (کهربایی) را ببینید؛ سپس دوربین را بچرخانید/جابه‌جا کنید، دوربین دیگری اضافه کنید یا اندازه/محل مانع را اصلاح کنید.", Theme.Danger));
            else Wide(tl, InfoLabel("✓ نواحی هدف همچنان پوشش کامل و انطباق سطح کیفی دارند (یا نقطهٔ کور با دوربین دیگری پوشش داده شده است).", Theme.Ok));
        }

        Section(tl, "عملیات");
        var bDel = Theme.Button("حذف مانع", (_, _) => { DeleteSelected(); }, danger: true); bDel.Width = 100;
        var bBack = BackToProjectButton(); bBack.Width = 120;
        Wide(tl, ButtonBar(bDel, bBack));
        return tl;
    }

    private Control BuildWallInspector()
    {
        var tl = NewInspectorTable();
        var head = Theme.Label("دیوار / مانع", font: Theme.UiTitle, color: Theme.Ink);
        head.Margin = new Padding(2, 4, 2, 0);
        Wide(tl, head);
        Wide(tl, HintLabel("این پاره‌خط مانع دید دوربین‌هاست: هر پرتویی که به آن برخورد کند، پیش از آن قطع می‌شود. برای حذف از دکمهٔ زیر یا کلید Delete استفاده کنید."));
        var bDel = Theme.Button("حذف دیوار/مانع", (_, _) => { DeleteSelected(); }, danger: true); bDel.Width = 120;
        var bBack = BackToProjectButton(); bBack.Width = 120;
        Wide(tl, ButtonBar(bDel, bBack));
        return tl;
    }

    // ---------- بازرس پروژه ----------
    private Control BuildProjectInspector()
    {
        var tl = NewInspectorTable();
        var head = Theme.Label("تنظیمات پروژه", font: Theme.UiTitle, color: Theme.Ink);
        head.Margin = new Padding(2, 4, 2, 0);
        Wide(tl, head);
        Wide(tl, HintLabel("برای ویرایش دوربین، رک یا ناحیه، آن را روی پلان یا از فهرست کنار انتخاب کنید. اگر چیزی انتخاب نشده باشد، این تنظیمات نمایش داده می‌شود."));

        Section(tl, "پلان و مقیاس");
        string planInfo = _p.PlanWidth > 0
            ? $"تصویر پلان: {Fa.Num(_p.PlanWidth, "0")}×{Fa.Num(_p.PlanHeight, "0")} پیکسل\nمنبع: {_p.PlanSourceName}\nهر پیکسل ≈ {Fa.Num(_p.MetersPerPixel * 1000, "0.###")} میلی‌متر روی زمین"
            : "پلانی بارگذاری نشده است.";
        Wide(tl, InfoLabel(planInfo, _p.PlanWidth > 0 ? Theme.Ink : Theme.Muted));
        if (_p.PlanWidth > 0)
        {
            Row(tl, "عرض واقعی پلان (متر):", Theme.Number((decimal)(_p.PlanWidth * _p.MetersPerPixel), 0.5m, 5000, 1, 2, v =>
            {
                if (_suppress) return;
                BeginEdit("proj:width"); _p.MetersPerPixel = (double)v / _p.PlanWidth; _editTag = "";
                AfterInspectorEdit(rebuild: true);
            }));
            Wide(tl, HintLabel("با تغییر عرض واقعی، مقیاس همهٔ بردها، کابل‌ها و مساحت‌ها به‌روز می‌شود (مثلاً A3 در ۱:۱۰۰ = ۴۲ متر، A2 در ۱:۱۰۰ = ۵۹٫۴ متر)."));
        }
        var bPlan = Theme.Button("بارگذاری پلان جدید (تصویر یا PDF)...", (_, _) => ImportPlan()); bPlan.Height = 30;
        Wide(tl, ButtonBar(bPlan));

        Section(tl, "مشخصات برگهٔ خروجی");
        Row(tl, "نام پروژه:", Theme.TextBox(_p.Name, v => { if (_suppress) return; BeginEdit("proj:name"); _p.Name = v; AfterInspectorEdit(); }));
        Row(tl, "عنوان برگه:", Theme.TextBox(_p.Title, v => { if (_suppress) return; BeginEdit("proj:title"); _p.Title = v; AfterInspectorEdit(); }));
        Row(tl, "زیرعنوان:", Theme.TextBox(_p.Subtitle, v => { if (_suppress) return; BeginEdit("proj:subtitle"); _p.Subtitle = v; AfterInspectorEdit(); }));
        Row(tl, "برچسب پروژه:", Theme.TextBox(_p.ProjectLabel, v => { if (_suppress) return; BeginEdit("proj:label"); _p.ProjectLabel = v; AfterInspectorEdit(); }));
        Row(tl, "تاریخ:", Theme.TextBox(_p.DateText, v => { if (_suppress) return; BeginEdit("proj:date"); _p.DateText = v; AfterInspectorEdit(); }));
        Row(tl, "مقیاس:", Theme.TextBox(_p.ScaleLabel, v => { if (_suppress) return; BeginEdit("proj:scale"); _p.ScaleLabel = v; AfterInspectorEdit(); }));

        Section(tl, "یادداشت‌های راهنمای پلان (هر خط یک مورد)");
        Wide(tl, Theme.TextBox(string.Join("\r\n", _p.LegendNotes), v =>
        {
            if (_suppress) return; BeginEdit("proj:legend");
            _p.LegendNotes = v.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            AfterInspectorEdit();
        }, multiline: true));

        Section(tl, "یادداشت‌های زیر جدول دوربین‌ها (هر خط یک مورد)");
        Wide(tl, Theme.TextBox(string.Join("\r\n", _p.ScheduleNotes), v =>
        {
            if (_suppress) return; BeginEdit("proj:sched");
            _p.ScheduleNotes = v.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            AfterInspectorEdit();
        }, multiline: true));

        Section(tl, "یادداشت‌های اجرایی و پیکربندی (هر خط یک مورد)");
        Wide(tl, Theme.TextBox(string.Join("\r\n", _p.ExecNotes), v =>
        {
            if (_suppress) return; BeginEdit("proj:exec");
            _p.ExecNotes = v.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            AfterInspectorEdit();
        }, multiline: true));

        Section(tl, "یادداشت ارتباط بین رک‌ها");
        Wide(tl, Theme.TextBox(_p.RackConnectionNote, v => { if (_suppress) return; BeginEdit("proj:rackconn"); _p.RackConnectionNote = v; AfterInspectorEdit(); }, multiline: true));

        Section(tl, "تنظیمات محاسبات شبکه");
        var s = _p.Settings;
        Row(tl, "ضریب مسیر کابل:", Theme.Number((decimal)s.RoutingFactor, 1.0m, 3.0m, 0.05m, 2, v => { if (_suppress) return; BeginEdit("proj:rf"); s.RoutingFactor = (double)v; AfterInspectorEdit(); }));
        Row(tl, "پرت هر لینک (متر):", Theme.Number((decimal)s.SlackMeters, 0, 50, 1, 1, v => { if (_suppress) return; BeginEdit("proj:slack"); s.SlackMeters = (double)v; AfterInspectorEdit(); }));
        Row(tl, "حداکثر طول کابل (متر):", Theme.Number((decimal)s.MaxCableMeters, 10, 200, 5, 0, v => { if (_suppress) return; BeginEdit("proj:maxcable"); s.MaxCableMeters = (double)v; AfterInspectorEdit(); }));
        Row(tl, "مدت ضبط (روز):", Theme.Number((decimal)s.StorageDays, 1, 365, 1, 0, v => { if (_suppress) return; BeginEdit("proj:days"); s.StorageDays = (double)v; AfterInspectorEdit(); }));
        Row(tl, "سقف بهره‌برداری PoE (٪):", Theme.Number((decimal)(s.MaxPoeUtilization * 100), 30, 100, 5, 0, v => { if (_suppress) return; BeginEdit("proj:poeutil"); s.MaxPoeUtilization = (double)v / 100.0; AfterInspectorEdit(); }));
        Row(tl, "فاصله نمونه‌برداری پوشش (متر):", Theme.Number((decimal)s.SampleSpacingMeters, 0.02m, 1.0m, 0.02m, 2, v => { if (_suppress) return; BeginEdit("proj:step"); s.SampleSpacingMeters = (double)v; AfterInspectorEdit(rebuild: true); }));
        Wide(tl, HintLabel("هرچه فاصلهٔ نمونه‌برداری کمتر باشد، درصد پوشش دقیق‌تر و محاسبه کندتر است (پیش‌فرض ۰٫۱ متر)."));

        Section(tl, "استاندارد کیفیت تصویر");
        string std2025 = "IEC 62676-4:2025 — هفت سطح (جدید)";
        string std2014 = "IEC 62676-4:2014 — DORI چهارسطحی (قدیمی)";
        Row(tl, "استاندارد:", Theme.Combo(new[] { std2025, std2014 }, Standard.IsLegacy(s.Standard) ? std2014 : std2025, v =>
        {
            if (_suppress) return;
            BeginEdit("proj:std"); s.Standard = v == std2014 ? Standard.Id2014 : Standard.Id2025; _editTag = "";
            AfterInspectorEdit(rebuild: true);
        }));
        if (Standard.IsLegacy(s.Standard))
        {
            Row(tl, "شناسایی (Identify):", Theme.Number((decimal)s.IdentifyPxPerM, 20, 2000, 10, 0, v => { if (_suppress) return; BeginEdit("proj:d1"); s.IdentifyPxPerM = (double)v; AfterInspectorEdit(); }));
            Row(tl, "تشخیص هویت (Recognise):", Theme.Number((decimal)s.RecognizePxPerM, 10, 1000, 5, 0, v => { if (_suppress) return; BeginEdit("proj:d2"); s.RecognizePxPerM = (double)v; AfterInspectorEdit(); }));
            Row(tl, "مشاهده (Observe):", Theme.Number((decimal)s.ObservePxPerM, 5, 500, 2.5m, 1, v => { if (_suppress) return; BeginEdit("proj:d3"); s.ObservePxPerM = (double)v; AfterInspectorEdit(); }));
            Row(tl, "کشف (Detect):", Theme.Number((decimal)s.DetectPxPerM, 1, 250, 1, 0, v => { if (_suppress) return; BeginEdit("proj:d4"); s.DetectPxPerM = (double)v; AfterInspectorEdit(); }));
        }
        else
        {
            string table = string.Join("\n", Standard.Levels2025.Select(l => $"• {l.Name} ({Fa.Num(l.PxPerM, "0")} px/m) — {l.NameFa}: {l.Use}"));
            Wide(tl, InfoLabel(table));
            Wide(tl, HintLabel("تراکم پیکسل افقی = HRes ÷ (۲ × d × tan(HFOV÷2)). سطح موردنیاز هر ناحیه را در بازرس همان ناحیه تنظیم کنید؛ گزارش صفحهٔ ۴ خروجی، جدول انطباق را نشان می‌دهد."));
        }

        Section(tl, "یادداشت‌های مبنای طراحی و استاندارد (صفحهٔ ۴ گزارش — هر خط یک مورد)");
        Wide(tl, Theme.TextBox(string.Join("\r\n", _p.StandardNotes), v =>
        {
            if (_suppress) return; BeginEdit("proj:stdnotes");
            _p.StandardNotes = v.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            AfterInspectorEdit();
        }, multiline: true));
        Wide(tl, HintLabel("اگر خالی باشد، صفحهٔ ۴ گزارش از متن پیش‌فرض مبنای استاندارد IEC 62676-4:2025 استفاده می‌کند."));

        return tl;
    }
}
