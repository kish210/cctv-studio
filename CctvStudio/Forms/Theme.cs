using System.Drawing.Drawing2D;
using CctvStudio.Services;

namespace CctvStudio.Forms;

public static class Theme
{
    // ---------- پالت شرکتی CctvStudio (سرمه‌ای / آبی / فیروزه‌ای) ----------
    public static readonly Color Navy = Brand.Navy;                      // #0B2545
    public static readonly Color NavyHi = Brand.NavyHi;                  // #123A6B
    public static readonly Color Cyan = Brand.Cyan;                      // #22B8CF
    public static readonly Color Accent = Brand.Blue;                    // #1565C0
    public static readonly Color AccentHover = Brand.BlueHover;          // #0D4FA3
    public static readonly Color AccentSoft = Brand.BlueSoft;            // #E3EEFB
    public static readonly Color AccentSoft2 = Color.FromArgb(207, 226, 248); // #CFE2F8
    public static readonly Color Bg = Brand.Mist;                        // #EEF3F9
    public static readonly Color Panel = Color.White;
    public static readonly Color PanelAlt = Color.FromArgb(247, 250, 253); // #F7FAFD
    public static readonly Color Border = Color.FromArgb(215, 226, 238); // #D7E2EE
    public static readonly Color BorderStrong = Color.FromArgb(190, 206, 224); // #BECEE0
    public static readonly Color Ink = Color.FromArgb(11, 27, 51);       // #0B1B33
    public static readonly Color Muted = Color.FromArgb(91, 108, 134);   // #5B6C86
    public static readonly Color Danger = Color.FromArgb(185, 28, 28);
    public static readonly Color DangerHover = Color.FromArgb(153, 27, 27);
    public static readonly Color WarnBg = Color.FromArgb(255, 244, 236);
    public static readonly Color Warn = Color.FromArgb(180, 83, 9);
    public static readonly Color OkBg = Color.FromArgb(232, 246, 238);
    public static readonly Color Ok = Color.FromArgb(21, 128, 61);
    public static readonly Color CanvasBg = Color.FromArgb(206, 217, 230);

    // رنگ‌های روشن برای متن روی نوار وضعیت سرمه‌ای
    public static readonly Color StatusText = Color.FromArgb(226, 236, 247);
    public static readonly Color StatusMuted = Color.FromArgb(169, 196, 224);
    public static readonly Color StatusOk = Color.FromArgb(134, 239, 172);
    public static readonly Color StatusDanger = Color.FromArgb(253, 164, 175);

    public const string FontName = "Tahoma";
    public static readonly Font UiFont = new(FontName, 9f);
    public static readonly Font UiBold = new(FontName, 9f, FontStyle.Bold);
    public static readonly Font UiSmall = new(FontName, 8f);
    public static readonly Font UiTitle = new(FontName, 11f, FontStyle.Bold);
    public static readonly Font UiSection = new(FontName, 9.5f, FontStyle.Bold);
    public static readonly Font BrandFont = new("Segoe UI", 11.5f, FontStyle.Bold);
    public static readonly Font BrandSmall = new(FontName, 7.5f);

    private static Icon? _appIcon;

    /// <summary>آیکون رسمی برنامه (نشان CctvStudio از app.ico جاسازی‌شده).</summary>
    public static Icon AppIcon => _appIcon ??= Brand.LoadAppIcon();

    public static Label Label(string text, bool bold = false, Color? color = null, Font? font = null) => new()
    {
        Text = text,
        AutoSize = true,
        Font = font ?? (bold ? UiBold : UiFont),
        ForeColor = color ?? Ink,
        Margin = new Padding(3, 6, 3, 2),
        UseMnemonic = false
    };

    public static Button Button(string text, EventHandler? onClick = null, bool primary = false, bool danger = false)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = false,
            Height = 30,
            FlatStyle = FlatStyle.Flat,
            Font = primary || danger ? UiBold : UiFont,
            BackColor = primary ? Accent : danger ? Danger : Panel,
            ForeColor = primary || danger ? Color.White : Ink,
            Cursor = Cursors.Hand,
            UseMnemonic = false,
            Margin = new Padding(3)
        };
        b.FlatAppearance.BorderSize = primary || danger ? 0 : 1;
        b.FlatAppearance.BorderColor = BorderStrong;
        b.FlatAppearance.MouseOverBackColor = primary ? AccentHover : danger ? DangerHover : AccentSoft;
        b.FlatAppearance.MouseDownBackColor = primary ? AccentHover : danger ? DangerHover : AccentSoft2;
        if (onClick != null) b.Click += onClick;
        return b;
    }

    public static TextBox TextBox(string value, Action<string> onChanged, bool multiline = false, bool rtl = true, bool readOnly = false)
    {
        var t = new TextBox
        {
            Text = value ?? "",
            Multiline = multiline,
            RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
            Font = UiFont,
            BorderStyle = BorderStyle.FixedSingle,
            Dock = DockStyle.Fill,
            ReadOnly = readOnly,
            BackColor = readOnly ? PanelAlt : Panel,
            ForeColor = Ink,
            Margin = new Padding(3, 2, 3, 2)
        };
        if (multiline)
        {
            t.Height = 58; t.ScrollBars = ScrollBars.Vertical; t.AcceptsReturn = true;
            t.HandleCreated += (_, _) => { try { t.SelectionStart = 0; t.SelectionLength = 0; t.ScrollToCaret(); } catch { } };
        }
        else t.Height = 25;
        t.TextChanged += (_, _) => onChanged(t.Text);
        return t;
    }

    public static NumericUpDown Number(decimal value, decimal min, decimal max, decimal inc, int decimals, Action<decimal> onChanged, string? suffix = null)
    {
        var n = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Increment = inc,
            DecimalPlaces = decimals,
            Value = Math.Clamp(value, min, max),
            Font = UiFont,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Dock = DockStyle.Fill,
            Margin = new Padding(3, 3, 3, 3),
            UseWaitCursor = false,
            RightToLeft = RightToLeft.No
        };
        n.ValueChanged += (_, _) => onChanged(n.Value);
        return n;
    }

    public static CheckBox Check(string text, bool value, Action<bool> onChanged, Color? fore = null)
    {
        var c = new CheckBox
        {
            Text = text,
            Checked = value,
            AutoSize = true,
            Font = UiFont,
            ForeColor = fore ?? Ink,
            Margin = new Padding(3, 6, 3, 4),
            UseMnemonic = false,
            Cursor = Cursors.Hand
        };
        c.CheckedChanged += (_, _) => onChanged(c.Checked);
        return c;
    }

    public static ComboBox Combo(IEnumerable<string> items, string? value, Action<string> onChanged)
    {
        var cb = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiFont,
            Dock = DockStyle.Fill,
            Margin = new Padding(3, 3, 3, 3),
            RightToLeft = RightToLeft.Yes
        };
        foreach (var it in items) cb.Items.Add(it);
        string v = value ?? "";
        if (cb.Items.Count > 0 && !cb.Items.Contains(v)) cb.Items.Add(v);
        if (cb.Items.Count > 0) cb.SelectedItem = v;
        cb.SelectedIndexChanged += (_, _) => { if (cb.SelectedItem != null) onChanged(cb.SelectedItem.ToString() ?? ""); };
        return cb;
    }

    public static Button ColorSwatch(Color color, Action<Color> onPicked)
    {
        var b = new Button
        {
            BackColor = color,
            Height = 26,
            Width = 70,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(3, 2, 3, 2),
            Text = "■",
            ForeColor = color,
            UseMnemonic = false
        };
        b.FlatAppearance.BorderColor = BorderStrong;
        b.Click += (_, _) =>
        {
            using var dlg = new ColorDialog { Color = b.BackColor, FullOpen = true };
            if (dlg.ShowDialog(b.FindForm()) == DialogResult.OK)
            {
                b.BackColor = dlg.Color;
                b.ForeColor = dlg.Color;
                onPicked(dlg.Color);
            }
        };
        return b;
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static void StyleGrid(DataGridView g)
    {
        g.BackgroundColor = Panel;
        g.BorderStyle = BorderStyle.None;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.EnableHeadersVisualStyles = false;
        g.GridColor = Border;
        g.RightToLeft = RightToLeft.Yes;
        g.ReadOnly = true;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.RowHeadersVisible = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.MultiSelect = false;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.ColumnHeadersHeight = 32;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.RowTemplate.Height = 28;
        g.ColumnHeadersDefaultCellStyle.BackColor = AccentSoft;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Navy;
        g.ColumnHeadersDefaultCellStyle.Font = UiBold;
        g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.DefaultCellStyle.Font = UiFont;
        g.DefaultCellStyle.ForeColor = Ink;
        g.DefaultCellStyle.SelectionBackColor = AccentSoft;
        g.DefaultCellStyle.SelectionForeColor = Navy;
        g.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        g.AlternatingRowsDefaultCellStyle.BackColor = PanelAlt;
        g.Cursor = Cursors.Hand;
    }

    public static void Rtl(Control c)
    {
        c.RightToLeft = RightToLeft.Yes;
        c.Font = UiFont;
        c.BackColor = Panel;
        c.ForeColor = Ink;
    }

    public static GraphicsPath Round(RectangleF r, float radius) => PlanRenderer.RoundedRect(r, radius);

    // ======================= تم سفارشی کنترل‌ها =======================

    /// <summary>تب‌های سفارشی: نوار عنوان روشن، تب انتخاب‌شده سفید با متن و خط زیرین آبی شرکتی.</summary>
    public static void StyleTabs(TabControl tabs)
    {
        int w = 92;
        foreach (TabPage p in tabs.TabPages)
        {
            var sz = TextRenderer.MeasureText(p.Text, UiBold);
            w = Math.Max(w, sz.Width + 34);
        }
        tabs.ItemSize = new Size(w, 34);
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.Appearance = TabAppearance.Normal;
        tabs.BackColor = PanelAlt;
        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabs.DrawItem += (s, e) =>
        {
            var g = e.Graphics;
            var r = e.Bounds;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected || e.Index == tabs.SelectedIndex;
            using (var bg = new SolidBrush(sel ? Panel : PanelAlt)) g.FillRectangle(bg, r);
            if (!sel)
            {
                using var hl = new Pen(AccentSoft2);
                g.DrawLine(hl, r.Right - 1, r.Top + 9, r.Right - 1, r.Bottom - 9);
            }
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix |
                        TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            if (tabs.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            var tr = new Rectangle(r.X, r.Y - 1, r.Width, r.Height - 3);
            TextRenderer.DrawText(g, tabs.TabPages[e.Index].Text, sel ? UiBold : UiFont, tr, sel ? Accent : Muted, flags);
            if (sel)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var pen = new Pen(Accent, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                float y = r.Bottom - 4.5f;
                g.DrawLine(pen, r.X + 10, y, r.Right - 10, y);
            }
        };
    }

    public static void StyleStatusLabel(ToolStripStatusLabel l, Color color) => l.ForeColor = color;
}

/// <summary>رنگ‌های جدول رنگ منوی اصلی (سرمه‌ای).</summary>
public sealed class BrandMenuColors : ProfessionalColorTable
{
    public override Color MenuStripGradientBegin => Brand.Navy;
    public override Color MenuStripGradientEnd => Brand.NavyHi;
    public override Color MenuItemSelected => Brand.Blue;
    public override Color MenuItemSelectedGradientBegin => Brand.Blue;
    public override Color MenuItemSelectedGradientEnd => Brand.Blue;
    public override Color MenuItemPressedGradientBegin => Brand.NavyHi;
    public override Color MenuItemPressedGradientEnd => Brand.NavyHi;
    public override Color MenuItemPressedGradientMiddle => Brand.NavyHi;
    public override Color MenuItemBorder => Brand.Blue;
    public override Color MenuBorder => Theme.Border;
    public override Color ToolStripDropDownBackground => Color.White;
    public override Color ImageMarginGradientBegin => Theme.PanelAlt;
    public override Color ImageMarginGradientMiddle => Theme.PanelAlt;
    public override Color ImageMarginGradientEnd => Theme.PanelAlt;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Color.White;
    public override Color CheckBackground => Theme.AccentSoft;
    public override Color CheckSelectedBackground => Theme.AccentSoft;
    public override Color CheckPressedBackground => Theme.AccentSoft2;
}

/// <summary>رندرر منوی اصلی: نوار سرمه‌ای با متن سفید و خط فیروزه‌ای زیر آیتم فعال؛ منوهای کشویی سفید با انتخاب آبی.</summary>
public sealed class BrandMenuRenderer : ToolStripProfessionalRenderer
{
    public BrandMenuRenderer() : base(new BrandMenuColors()) { RoundedEdges = false; }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        var ts = e.ToolStrip;
        if (ts is MenuStrip)
        {
            var r = new Rectangle(0, 0, ts.Width, ts.Height);
            using var lg = new LinearGradientBrush(r, Brand.Navy, Brand.NavyHi, LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(lg, r);
            return;
        }
        base.OnRenderToolStripBackground(e);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is MenuStrip)
        {
            using var pen = new Pen(Brand.NavyLine);
            e.Graphics.DrawLine(pen, 0, e.ToolStrip.Height - 1, e.ToolStrip.Width, e.ToolStrip.Height - 1);
            return;
        }
        base.OnRenderToolStripBorder(e);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item;
        if (item.Owner is not MenuStrip)
        {
            base.OnRenderMenuItemBackground(e);
            return;
        }
        if (!item.Enabled) return;
        bool hot = item.Selected || item.Pressed;
        if (!hot) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(2, 2, item.Width - 4, item.Height - 4);
        using (var path = Theme.Round(r, 6))
        using (var b = new SolidBrush(Brand.NavyHi))
            g.FillPath(b, path);
        // خط فیروزه‌ای زیر آیتم فعال
        using var pen = new Pen(Brand.Cyan, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float y = item.Height - 3.2f;
        g.DrawLine(pen, 8, y, item.Width - 8, y);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var item = e.Item;
        if (e.ToolStrip is MenuStrip)
        {
            e.TextColor = item.Enabled ? Color.White : Theme.StatusMuted;
        }
        else if (e.ToolStrip is ToolStripDropDownMenu)
        {
            bool sel = item.Selected || item.Pressed;
            e.TextColor = !item.Enabled ? Theme.Muted : sel ? Color.White : Theme.Ink;
        }
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        if (e.Item != null && e.Item.Owner is MenuStrip) e.ArrowColor = Color.White;
        base.OnRenderArrow(e);
    }
}

/// <summary>جدول رنگ نوار ابزار (سفید / آبی روشن).</summary>
public sealed class BrandToolColors : ProfessionalColorTable
{
    public override Color ToolStripGradientBegin => Color.White;
    public override Color ToolStripGradientMiddle => Color.White;
    public override Color ToolStripGradientEnd => Color.White;
    public override Color ToolStripBorder => Theme.Border;
    public override Color ButtonSelectedHighlight => Theme.AccentSoft;
    public override Color ButtonSelectedGradientBegin => Theme.AccentSoft;
    public override Color ButtonSelectedGradientMiddle => Theme.AccentSoft;
    public override Color ButtonSelectedGradientEnd => Theme.AccentSoft;
    public override Color ButtonSelectedBorder => Theme.AccentSoft;
    public override Color ButtonCheckedGradientBegin => Theme.AccentSoft;
    public override Color ButtonCheckedGradientMiddle => Theme.AccentSoft;
    public override Color ButtonCheckedGradientEnd => Theme.AccentSoft;
    public override Color ButtonCheckedHighlight => Theme.AccentSoft;
    public override Color ButtonPressedGradientBegin => Theme.AccentSoft2;
    public override Color ButtonPressedGradientMiddle => Theme.AccentSoft2;
    public override Color ButtonPressedGradientEnd => Theme.AccentSoft2;
    public override Color ButtonPressedBorder => Theme.AccentSoft2;
    public override Color ButtonPressedHighlight => Theme.AccentSoft2;
    public override Color SeparatorDark => Theme.BorderStrong;
    public override Color SeparatorLight => Color.White;
    public override Color ToolStripDropDownBackground => Color.White;
    public override Color ImageMarginGradientBegin => Theme.PanelAlt;
    public override Color ImageMarginGradientMiddle => Theme.PanelAlt;
    public override Color ImageMarginGradientEnd => Theme.PanelAlt;
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemSelected => Brand.Blue;
    public override Color MenuItemBorder => Brand.Blue;
}

/// <summary>رندرر نوار ابزار: دکمه‌های گرد، حالت فعال آبی روشن با متن آبی، دکمهٔ اصلی (خروجی) آبی با متن سفید.</summary>
public sealed class BrandToolStripRenderer : ToolStripProfessionalRenderer
{
    private readonly Color _bg;
    private readonly Color _line;
    private readonly Color _sep;

    public BrandToolStripRenderer(Color background, Color line, Color separator) : base(new BrandToolColors())
    {
        RoundedEdges = false;
        _bg = background;
        _line = line;
        _sep = separator;
    }

    public static bool IsPrimary(ToolStripItem item) => (item.Tag as string) == "primary";

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(_bg);
        e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.ToolStrip.Size));
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var r = e.ToolStrip.ClientRectangle;
        using var pen = new Pen(_line);
        e.Graphics.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
    }

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item is not ToolStripButton b)
        {
            base.OnRenderButtonBackground(e);
            return;
        }
        var g = e.Graphics;
        var r = new RectangleF(1.5f, 1.5f, b.Width - 3.5f, b.Height - 3.5f);
        if (r.Width < 2 || r.Height < 2) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (IsPrimary(b))
        {
            using var path = Theme.Round(r, 7);
            using var fill = new SolidBrush(!b.Enabled ? Theme.BorderStrong : (b.Pressed || b.Selected) ? Brand.BlueHover : Brand.Blue);
            g.FillPath(fill, path);
            return;
        }
        if (!b.Enabled || !(b.Selected || b.Pressed || b.Checked)) return;
        using (var path = Theme.Round(r, 7))
        using (var fill = new SolidBrush(b.Pressed ? Theme.AccentSoft2 : Theme.AccentSoft))
            g.FillPath(fill, path);
        if (b.Checked)
        {
            using var pen = new Pen(Brand.Blue, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float y = b.Height - 3.6f;
            g.DrawLine(pen, 8f, y, b.Width - 8f, y);
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        var item = e.Item;
        if (item is ToolStripButton b)
        {
            if (IsPrimary(b)) e.TextColor = Color.White;
            else if (!b.Enabled) e.TextColor = Theme.Muted;
            else if (b.Checked) e.TextColor = Theme.Accent;
            else if (b.Selected || b.Pressed) e.TextColor = Theme.Navy;
            else e.TextColor = item.ForeColor;
        }
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var g = e.Graphics;
        var r = e.Item.Bounds;
        using var pen = new Pen(_sep);
        if (e.Vertical) g.DrawLine(pen, r.Width / 2, 6, r.Width / 2, r.Height - 6);
        else g.DrawLine(pen, 6, r.Height / 2, r.Width - 6, r.Height / 2);
    }

    /// <summary>دکمهٔ سرریز نوار ابزار: کپسول آبی روشن با پیکان — در فضای آینه‌ای راست‌به‌چپ به شکل «»» دیده می‌شود.</summary>
    protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
    {
        var b = e.Item;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(2, 3, Math.Max(4, b.Width - 5), Math.Max(4, b.Height - 6));
        using (var path = Theme.Round(r, 6))
        using (var fill = new SolidBrush(b.Selected || b.Pressed ? Theme.AccentSoft2 : Theme.AccentSoft))
            g.FillPath(fill, path);
        try
        {
            using var img = Brand.MarkBitmap(14);
            g.DrawImage(img, r.X + (r.Width - 14) / 2f, r.Y + (r.Height - 14) / 2f, 14, 14);
        }
        catch { }
    }
}

/// <summary>رندرر نوار وضعیت سرمه‌ای.</summary>
public sealed class BrandStatusRenderer : ToolStripProfessionalRenderer
{
    public BrandStatusRenderer() : base(new BrandToolColors()) { RoundedEdges = false; }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        var g = e.Graphics;
        g.FillRectangle(new SolidBrush(Brand.Navy), new Rectangle(Point.Empty, e.ToolStrip.Size));
        using var pen = new Pen(Brand.NavyLine);
        g.DrawLine(pen, 0, 0, e.ToolStrip.Width, 0);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

    protected override void OnRenderGrip(ToolStripGripRenderEventArgs e) { }
}
