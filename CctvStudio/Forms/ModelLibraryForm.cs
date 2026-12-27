namespace CctvStudio.Forms;

public sealed class CameraModel
{
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Lens { get; set; } = "";
    public int Mp { get; set; } = 4;
    /// <summary>پیکسل افقی واقعی حسگر (از دیتاشیت)؛ صفر = محاسبه از مگاپیکسل</summary>
    public int HRes { get; set; }
    /// <summary>پیکسل عمودی واقعی حسگر (از دیتاشیت)؛ صفر = نامشخص</summary>
    public int VRes { get; set; }
    public double Fov { get; set; } = 100;
    public double Range { get; set; } = 10;
    public double PoeWatts { get; set; } = 6;
    public double Bitrate { get; set; } = 4;
    /// <summary>سال معرفی مدل/دیتاشیت (برای نمایش)</summary>
    public string Edition { get; set; } = "";
    public bool Fisheye { get; set; }
    /// <summary>بازهٔ زوم لنز موتورایز (mm)؛ صفر = لنز ثابت</summary>
    public double ZoomMin { get; set; }
    public double ZoomMax { get; set; }
    /// <summary>بازهٔ FOV افقی واقعی دیتاشیت برای لنز موتورایز (درجه)؛ صفر = FOV ثابت</summary>
    public double FovMin { get; set; }
    public double FovMax { get; set; }
    public bool VariFocal => ZoomMax > 0;
    /// <summary>مشخصات از دیتاشیت رسمی سازنده (۲۰۲۵)</summary>
    public bool Official => Edition == "۲۰۲۵";

    // مدل فیزیکی لنز زوم: tan(FOV/2) = k(f)/f که k(f) بین دو سر بازهٔ دیتاشیت خطی تغییر می‌کند
    // (k = فاصلهٔ تصویر مؤثر روی حسگر). دقیقاً در ۲.۷ mm و ۱۳.۵ mm همان FOV دیتاشیت را می‌دهد.
    private double Kw => ZoomMin * Math.Tan(FovMax * Math.PI / 360);
    private double Kt => ZoomMax * Math.Tan(FovMin * Math.PI / 360);

    /// <summary>FOV افقی معادل فاصلهٔ کانونی f (درون بازهٔ زوم)</summary>
    public double FovAtZoom(double focal)
    {
        if (!VariFocal) return Fov;
        double t = Math.Clamp((focal - ZoomMin) / (ZoomMax - ZoomMin), 0, 1);
        double k = Kw + (Kt - Kw) * t;
        double f = Math.Clamp(focal, ZoomMin, ZoomMax);
        return 2 * Math.Atan(k / f) * 180 / Math.PI;
    }

    /// <summary>فاصلهٔ کانونی (mm) که FOV افقی داده‌شده را می‌دهد (وارون رابطهٔ بالا؛ در بازهٔ زوم محدود می‌شود)</summary>
    public double FocalAtFov(double fov)
    {
        if (!VariFocal) return 0;
        double T = Math.Tan(Math.Clamp(fov, 1, 179) * Math.PI / 360);
        double den = (Kt - Kw) - T * (ZoomMax - ZoomMin);
        if (Math.Abs(den) < 1e-12) return fov >= FovMax ? ZoomMin : ZoomMax;
        double t = (T * ZoomMin - Kw) / den;
        return ZoomMin + Math.Clamp(t, 0, 1) * (ZoomMax - ZoomMin);
    }
}

public static class ModelLibrary
{
    // برد «نمونه» هر مدل = فاصله‌ای که تراکم پیکسل افقی به سطح Perceive (۱۲۵ px/m) می‌رسد: HRes ÷ (۲·tan(HFOV/2)·۱۲۵)
    public static readonly List<CameraModel> All = new()
    {
        // ---------- مدل‌های ۲۰۲۵ (دیتاشیت رسمی سازنده) ----------
        new() { Edition = "۲۰۲۵", Brand = "هایک‌ویژن", Model = "DS-2CD1347G3-LIU", Kind = "تورنت سقفی", Lens = "ColorVu 3.0 4MP — 2.8 mm (FOV ۹۵٫۷°)", Mp = 4, HRes = 2560, VRes = 1440, Fov = 95.7, Range = 9.3, PoeWatts = 7.3, Bitrate = 4 },
        new() { Edition = "۲۰۲۵", Brand = "هایک‌ویژن", Model = "DS-2CD1347G3-LIU", Kind = "تورنت سقفی", Lens = "ColorVu 3.0 4MP — 4 mm (FOV ۷۹٫۶°)", Mp = 4, HRes = 2560, VRes = 1440, Fov = 79.6, Range = 12.3, PoeWatts = 7.3, Bitrate = 4 },
        new() { Edition = "۲۰۲۵", Brand = "هایک‌ویژن", Model = "DS-2CD2387G3-LI(2U)Y", Kind = "تورنت سقفی", Lens = "ColorVu 3.0 8MP — 2.8 mm (FOV ۱۰۸٫۸°)", Mp = 8, HRes = 3840, VRes = 2160, Fov = 108.8, Range = 11.0, PoeWatts = 11, Bitrate = 6 },
        new() { Edition = "۲۰۲۵", Brand = "هایک‌ویژن", Model = "DS-2CD2387G3-LI(2U)Y", Kind = "تورنت سقفی", Lens = "ColorVu 3.0 8MP — 4 mm (FOV ۹۳٫۳°)", Mp = 8, HRes = 3840, VRes = 2160, Fov = 93.3, Range = 14.5, PoeWatts = 11, Bitrate = 6 },
        new() { Edition = "۲۰۲۵", Brand = "داهوا", Model = "IPC-HDBW3449R-ZAS-IL", Kind = "دام سقفی", Lens = "WizSense 3 4MP — 2.7–13.5 mm موتورایز (FOV ۱۰۴–۲۹°)", Mp = 4, HRes = 2688, VRes = 1520, Fov = 100, Range = 9.0, PoeWatts = 11.0, Bitrate = 4, ZoomMin = 2.7, ZoomMax = 13.5, FovMin = 29, FovMax = 104 },
        new() { Edition = "۲۰۲۵", Brand = "داهوا", Model = "IPC-HDBW3849R-ZAS-IL", Kind = "دام سقفی", Lens = "WizSense 3 8MP — 2.7–13.5 mm موتورایز (FOV ۱۱۴–۳۲°)", Mp = 8, HRes = 3840, VRes = 2160, Fov = 100, Range = 12.9, PoeWatts = 11.3, Bitrate = 6, ZoomMin = 2.7, ZoomMax = 13.5, FovMin = 32, FovMax = 114 },
        // ---------- مدل‌های پیشین ----------
        new() { Brand = "هایک‌ویژن", Model = "DS-2CD2347G2-LU", Kind = "تورنت سقفی", Lens = "ColorVu 4MP — 2.8 mm", Mp = 4, Fov = 108, Range = 10, PoeWatts = 5.5 },
        new() { Brand = "هایک‌ویژن", Model = "DS-2CD2347G2-LU", Kind = "تورنت سقفی", Lens = "ColorVu 4MP — 4 mm", Mp = 4, Fov = 84, Range = 16, PoeWatts = 5.5 },
        new() { Brand = "هایک‌ویژن", Model = "DS-2CD2387G2-LU", Kind = "تورنت سقفی", Lens = "ColorVu 8MP — 2.8 mm", Mp = 8, Fov = 106, Range = 10, PoeWatts = 7 },
        new() { Brand = "هایک‌ویژن", Model = "DS-2CD2143G2-I", Kind = "دام سقفی", Lens = "AcuSense 4MP — 2.8 mm", Mp = 4, Fov = 104, Range = 10, PoeWatts = 6 },
        new() { Brand = "هایک‌ویژن", Model = "DS-2CD2T47G2-L", Kind = "بولت", Lens = "ColorVu 4MP — 4 mm", Mp = 4, Fov = 84, Range = 18, PoeWatts = 6.5 },
        new() { Brand = "هایک‌ویژن", Model = "DS-2CD2T87G2-L", Kind = "بولت", Lens = "ColorVu 8MP — 4 mm", Mp = 8, Fov = 82, Range = 18, PoeWatts = 8 },
        new() { Brand = "هایک‌ویژن", Model = "DS-2DE4A425IW-DE", Kind = "دام PTZ", Lens = "PTZ 4MP — 4.8–120 mm (۲۵×)", Mp = 4, Fov = 58, Range = 30, PoeWatts = 12 },
        new() { Brand = "داهوا", Model = "IPC-HDBW5442E-ZE", Kind = "دام سقفی", Lens = "WizMind 4MP — 2.7–12 mm موتورایز", Mp = 4, Fov = 95, Range = 10, PoeWatts = 9 },
        new() { Brand = "داهوا", Model = "IPC-HDBW5442E-ZE", Kind = "دام سقفی", Lens = "WizMind 4MP — 2.8 mm", Mp = 4, Fov = 106, Range = 10, PoeWatts = 7 },
        new() { Brand = "داهوا", Model = "IPC-HDBW5842E-ZE", Kind = "دام سقفی", Lens = "WizMind 8MP — 2.7–12 mm موتورایز", Mp = 8, Fov = 95, Range = 10, PoeWatts = 10 },
        new() { Brand = "داهوا", Model = "IPC-HDW2431T-AS-S2", Kind = "تورنت سقفی", Lens = "4MP — 2.8 mm", Mp = 4, Fov = 104, Range = 10, PoeWatts = 5.5 },
        new() { Brand = "داهوا", Model = "IPC-HDBW2431E-S-S2", Kind = "دام سقفی", Lens = "4MP — 2.8 mm", Mp = 4, Fov = 102, Range = 10, PoeWatts = 5.5 },
        new() { Brand = "داهوا", Model = "IPC-HFW5442E-ZE", Kind = "بولت", Lens = "WizMind 4MP — 2.7–12 mm موتورایز", Mp = 4, Fov = 95, Range = 16, PoeWatts = 9.5 },
        new() { Brand = "داهوا", Model = "IPC-EBW81242", Kind = "فیش‌آی ۳۶۰°", Lens = "فیش‌آی 12MP — 1.98 mm", Mp = 12, Fov = 360, Range = 6, PoeWatts = 10, Fisheye = true },
        new() { Brand = "داهوا", Model = "SD49425XB-HNR", Kind = "دام PTZ", Lens = "PTZ 4MP — 4.8–120 mm (۲۵×)", Mp = 4, Fov = 58, Range = 30, PoeWatts = 13 },
    };
}

/// <summary>پنجرهٔ انتخاب مدل دوربین از کتابخانه</summary>
public sealed class ModelLibraryForm : Form
{
    private readonly TextBox _filter;
    private readonly DataGridView _grid;
    private readonly List<CameraModel> _shown = new();
    public CameraModel? Selected { get; private set; }

    public ModelLibraryForm()
    {
        Text = "کتابخانهٔ مدل‌های دوربین";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(1040, 500);
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        BackColor = Theme.Panel;
        Font = Theme.UiFont;

        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 46, ColumnCount = 2, Padding = new Padding(10, 8, 10, 4), BackColor = Theme.Panel };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.Controls.Add(Theme.Label("جست‌وجو:", true), 0, 0);
        _filter = new TextBox { Dock = DockStyle.Fill, Font = Theme.UiFont, RightToLeft = RightToLeft.Yes, PlaceholderText = "برند، مدل، نوع یا لنز..." };
        _filter.TextChanged += (_, _) => RefreshList();
        top.Controls.Add(_filter, 1, 0);

        _grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoGenerateColumns = false };
        Theme.StyleGrid(_grid);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "دوره", DataPropertyName = "Edition", FillWeight = 36 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "برند", DataPropertyName = "Brand", FillWeight = 62 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "مدل", DataPropertyName = "Model", FillWeight = 118 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "نوع نصب", DataPropertyName = "Kind", FillWeight = 64 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "لنز / حسگر", DataPropertyName = "Lens", FillWeight = 180 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "مگاپیکسل", DataPropertyName = "Mp", FillWeight = 46 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "HRes", DataPropertyName = "HRes", FillWeight = 44 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "FOV نمونه", DataPropertyName = "Fov", FillWeight = 52 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "برد نمونه (م)", DataPropertyName = "Range", FillWeight = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PoE (وات)", DataPropertyName = "PoeWatts", FillWeight = 50 });
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Accept(); };

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10, 6, 10, 6), BackColor = Theme.Panel };
        var ok = Theme.Button("انتخاب مدل", (_, _) => Accept(), primary: true); ok.Width = 120;
        var cancel = Theme.Button("انصراف", (_, _) => { DialogResult = DialogResult.Cancel; Close(); }); cancel.Width = 90;
        bottom.Controls.Add(ok); bottom.Controls.Add(cancel);

        Controls.Add(_grid); Controls.Add(top); Controls.Add(bottom);
        RefreshList();
        Load += (_, _) => _filter.Focus();
    }

    private void RefreshList()
    {
        string q = _filter.Text.Trim();
        _shown.Clear();
        foreach (var m in ModelLibrary.All)
        {
            if (q.Length == 0 || m.Brand.Contains(q, StringComparison.OrdinalIgnoreCase) || m.Model.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Kind.Contains(q, StringComparison.OrdinalIgnoreCase) || m.Lens.Contains(q, StringComparison.OrdinalIgnoreCase) || m.Mp.ToString() == q || m.Edition.Contains(q))
                _shown.Add(m);
        }
        _grid.DataSource = null;
        _grid.DataSource = _shown.Select(m => new { m.Edition, m.Brand, m.Model, m.Kind, m.Lens, m.Mp, m.HRes, m.Fov, m.Range, m.PoeWatts }).ToList();
        _grid.ClearSelection();
        if (_grid.Rows.Count > 0) _grid.Rows[0].Selected = true;
    }

    private void Accept()
    {
        if (_grid.CurrentRow == null) { DialogResult = DialogResult.Cancel; return; }
        int i = _grid.CurrentRow.Index;
        if (i < 0 || i >= _shown.Count) i = _grid.Rows[0].Index;
        if (i < 0 || i >= _shown.Count) { DialogResult = DialogResult.Cancel; return; }
        Selected = _shown[i];
        DialogResult = DialogResult.OK;
        Close();
    }
}
