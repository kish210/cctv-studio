namespace CctvStudio.Forms;

/// <summary>پنجرهٔ سادهٔ دریافت یک عدد (مثلاً عرض واقعی پلان یا شمارهٔ صفحهٔ PDF)</summary>
public sealed class NumberPromptForm : Form
{
    private readonly NumericUpDown _num;

    private NumberPromptForm(string title, string message, decimal value, decimal min, decimal max, int decimals, string label)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        ClientSize = new Size(440, 190);
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        BackColor = Theme.Panel;
        Font = Theme.UiFont;

        var msg = new Label
        {
            Text = message, AutoSize = false, Dock = DockStyle.Top, Height = 86, Padding = new Padding(16, 14, 16, 4),
            Font = Theme.UiFont, ForeColor = Theme.Ink, UseMnemonic = false
        };
        var row = new TableLayoutPanel { Dock = DockStyle.Top, Height = 36, ColumnCount = 2, Padding = new Padding(16, 2, 16, 2), RightToLeft = RightToLeft.Yes };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var lbl = Theme.Label(label, bold: true); lbl.Dock = DockStyle.Fill; lbl.TextAlign = ContentAlignment.MiddleRight;
        _num = new NumericUpDown
        {
            Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = decimals > 0 ? 0.5m : 1m, Value = Math.Clamp(value, min, max),
            Font = Theme.UiFont, Dock = DockStyle.Fill, TextAlign = HorizontalAlignment.Center, RightToLeft = RightToLeft.No
        };
        row.Controls.Add(lbl, 0, 0);
        row.Controls.Add(_num, 1, 0);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(14, 6, 14, 8), BackColor = Theme.PanelAlt };
        var ok = Theme.Button("تأیید", (_, _) => { DialogResult = DialogResult.OK; Close(); }, primary: true); ok.Width = 90;
        var cancel = Theme.Button("انصراف", (_, _) => { DialogResult = DialogResult.Cancel; Close(); }); cancel.Width = 90;
        bottom.Controls.Add(ok); bottom.Controls.Add(cancel);
        CancelButton = cancel;
        AcceptButton = ok;

        Controls.Add(row);
        Controls.Add(msg);
        Controls.Add(bottom);
        Shown += (_, _) => { _num.Focus(); _num.Select(0, _num.Text.Length); };
    }

    public static NumberPromptForm? Show(IWin32Window owner, string title, string message, decimal value, decimal min, decimal max, int decimals, string label)
    {
        using var f = new NumberPromptForm(title, message, value, min, max, decimals, label);
        if (f.ShowDialog(owner) != DialogResult.OK) return null;
        return f;
    }

    public decimal Value => _num.Value;
}
