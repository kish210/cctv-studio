namespace CctvStudio.Forms;

public enum ExportFormat { Pdf, Png, Jpg }

public sealed class ExportSettings
{
    public ExportFormat Format = ExportFormat.Pdf;
    public int Dpi = 200;
    public bool Color = true;
    public bool ShowDori = false;
    public bool ShowBlind = false;
    public bool ShowCables = true;
    public bool AllPages = true;
}

/// <summary>پنجرهٔ تنظیمات خروجی (PDF سه‌صفحه‌ای / PNG / JPG)</summary>
public sealed class ExportForm : Form
{
    public ExportSettings Settings { get; } = new();
    private readonly ComboBox _format;
    private readonly ComboBox _dpi;
    private readonly ComboBox _pages;
    private readonly CheckBox _color, _dori, _blind, _cables;

    public ExportForm(CctvProjectRef info)
    {
        Text = "خروجی گرفتن از پروژه";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(500, 420);
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        BackColor = Theme.Panel;
        Font = Theme.UiFont;

        var lay = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(16, 12, 16, 8) };
        lay.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        lay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 12; i++) lay.RowStyles.Add(new RowStyle(SizeType.Absolute, i == 0 ? 40 : i == 1 ? 34 : 34));

        int r = 0;
        var head = Theme.Label("خروجی گزارش فنی", font: Theme.UiTitle, color: Theme.Navy); head.Dock = DockStyle.Fill; head.TextAlign = ContentAlignment.MiddleRight;
        lay.Controls.Add(head, 0, r); lay.SetColumnSpan(head, 2); r++;

        var infoLbl = Theme.Label(info.Summary, color: Theme.Muted, font: Theme.UiSmall);
        infoLbl.Dock = DockStyle.Fill; infoLbl.TextAlign = ContentAlignment.MiddleRight;
        lay.Controls.Add(infoLbl, 0, r); lay.SetColumnSpan(infoLbl, 2); r++;

        _format = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.UiFont, Dock = DockStyle.Fill, RightToLeft = RightToLeft.Yes };
        _format.Items.AddRange(new object[]
        {
            "PDF — چهار صفحه: پلان + جدول دوربین‌ها + رک‌ها + گزارش انطباق با استاندارد",
            "PNG — تصویر با کیفیت بالا",
            "JPG — تصویر کم‌حجم"
        });
        AddRow(lay, ref r, "قالب خروجی:", _format);

        _dpi = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.UiFont, Dock = DockStyle.Fill, RightToLeft = RightToLeft.Yes };
        _dpi.Items.AddRange(new object[] { "۱۵۰ — پیش‌نمایش سریع", "۲۰۰ — پیشنهادی برای A3", "۳۰۰ — چاپ با کیفیت" });
        AddRow(lay, ref r, "کیفیت / DPI:", _dpi);

        _pages = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.UiFont, Dock = DockStyle.Fill, RightToLeft = RightToLeft.Yes };
        _pages.Items.AddRange(new object[] { "هر چهار صفحه (کامل)", "فقط صفحهٔ ۱ (پلان)" });
        AddRow(lay, ref r, "صفحه‌ها:", _pages);

        _color = Theme.Check("رنگی (بر اساس رنگ رک / برند)", true, _ => { }); lay.Controls.Add(_color, 1, r); r++;
        _cables = Theme.Check("نمایش مسیر کابل‌ها روی پلان", true, _ => { }); lay.Controls.Add(_cables, 1, r); r++;
        _dori = Theme.Check("نمایش نوارهای سطح کیفیت تصویر (DORI) روی مخروط‌ها", false, _ => { }); lay.Controls.Add(_dori, 1, r); r++;
        _blind = Theme.Check("نمایش نقاط کور (قرمز) و نقاط زیر سطح لازم (کهربایی) روی پلان", false, _ => { }); lay.Controls.Add(_blind, 1, r); r++;

        var hint = Theme.Label("خروجی PDF شامل: صفحهٔ ۱ — پلان با مخروط‌های دید، مسیر کابل و راهنمای پلان؛ صفحهٔ ۲ — جدول مشخصات دوربین‌ها؛ صفحهٔ ۳ — مشخصات رک‌ها، تجهیزات و یادداشت‌های اجرایی؛ صفحهٔ ۴ — گزارش انطباق نواحی با سطح‌های کیفیت تصویر IEC 62676-4:2025 و فاصلهٔ هر دوربین تا هر سطح.\r\n\r\nتوجه: همهٔ خروجی‌ها (PDF / PNG / JPG) به‌صورت ثابت دارای واترمارک و امضای CctvStudio هستند؛ این واترمارک بخشی از موتور گزارش است و قابل حذف یا غیرفعال‌سازی نیست.");
        hint.Font = Theme.UiSmall; hint.ForeColor = Theme.Muted; hint.MaximumSize = new Size(440, 0);
        lay.Controls.Add(hint, 0, r); lay.SetColumnSpan(hint, 2); r++;

        _format.SelectedIndex = 1; // ۲۰۰
        _dpi.SelectedIndex = 1;
        _pages.SelectedIndex = 0;
        _format.SelectedIndexChanged += (_, _) => { _pages.Enabled = _format.SelectedIndex == 0; };

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 6, 12, 8), BackColor = Theme.PanelAlt };
        var ok = Theme.Button("خروجی بگیر...", (_, _) =>
        {
            Settings.Format = _format.SelectedIndex == 0 ? ExportFormat.Pdf : _format.SelectedIndex == 1 ? ExportFormat.Png : ExportFormat.Jpg;
            Settings.Dpi = _dpi.SelectedIndex == 0 ? 150 : _dpi.SelectedIndex == 2 ? 300 : 200;
            Settings.AllPages = _pages.SelectedIndex == 0;
            Settings.Color = _color.Checked;
            Settings.ShowCables = _cables.Checked;
            Settings.ShowDori = _dori.Checked;
            Settings.ShowBlind = _blind.Checked;
            DialogResult = DialogResult.OK; Close();
        }, primary: true);
        ok.Width = 130;
        var cancel = Theme.Button("انصراف", (_, _) => { DialogResult = DialogResult.Cancel; Close(); }); cancel.Width = 90;
        bottom.Controls.Add(ok); bottom.Controls.Add(cancel);
        AcceptButton = ok; CancelButton = cancel;

        Controls.Add(lay); Controls.Add(bottom);
    }

    private void AddRow(TableLayoutPanel lay, ref int r, string label, Control c)
    {
        var l = Theme.Label(label, bold: true); l.Dock = DockStyle.Fill; l.TextAlign = ContentAlignment.MiddleRight;
        lay.Controls.Add(l, 0, r);
        lay.Controls.Add(c, 1, r);
        r++;
    }
}

public sealed class CctvProjectRef
{
    public string Summary { get; set; } = "";
}
