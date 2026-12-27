using System.Text;
using CctvStudio.Models;
using CctvStudio.Services;

namespace CctvStudio.Forms;

public sealed partial class MainForm
{
    // ======================= حالت ساده (استودیوی ساده) =======================
    // هدف: رابط ساده — افزودن رک و دوربین روی پلان، محاسبهٔ خودکار طول کابل، و نمایش پوشش همان دوربینِ انتخاب‌شده
    // طبق مشخصات واقعی لنز (HRes و FOV افقی از دیتاشیت رسمی سازنده).

    private const double PerceivePx = 125;   // آستانهٔ Perceive در IEC 62676-4:2025 (px/m)
    private const int SimpleRightWidth = 440;
    private const int SimpleCardWidth = 384;
    private const int SimpleInner = SimpleCardWidth - 20;
    private const int FocalTrackMin = 27;    // 2.7 mm × ۱۰
    private const int FocalTrackMax = 135;   // 13.5 mm × ۱۰

    private TableLayoutPanel _content = null!;
    private Panel _canvasHost = null!;
    private Panel _rightHost = null!;
    private Panel _leftHost = null!;

    private bool _simpleMode;
    private bool _simpleUpdating;
    private ToolStrip _simpleBar = null!;
    private ToolStripButton _sbSelect = null!, _sbCam = null!, _sbRack = null!, _tbSimple = null!;
    private Panel _simplePanel = null!;
    private FlowLayoutPanel _spFlow = null!;
    private Panel _cardNew = null!, _cardLists = null!, _scCamCard = null!, _scRackCard = null!;

    // ---- کارت «دوربین جدید» ----
    private ComboBox _cmbNewModel = null!;
    private Label _lblNewFocalCap = null!, _lblNewFocal = null!, _lblNewSpec = null!;
    private TrackBar _trkNewFocal = null!;
    private int _simpleModelIdx;
    private double _simpleNewFocal;

    // ---- کارت دوربین انتخاب‌شده ----
    private Label _scCamTitle = null!, _lblScFocalCap = null!, _scFocalOut = null!, _scSpec = null!, _scLevels = null!, _scAngleOut = null!, _scCable = null!;
    private ComboBox _scModel = null!, _scRack = null!;
    private TrackBar _scFocal = null!, _scAngle = null!;
    private RichTextBox _scCov = null!;
    private readonly List<string> _scRackIds = new();

    // ---- کارت رک انتخاب‌شده ----
    private Label _scRackTitle = null!, _scRackInfo = null!;

    // ---- فهرست‌ها ----
    private ListBox _lstRacks = null!, _lstCams = null!;
    private Label _lblCntRacks = null!, _lblCntCams = null!, _lblListSum = null!;
    private readonly List<string> _simpleRackIds = new(), _simpleCamIds = new();

    // ---- پیام شناور و پوشش تک‌دوربینی ----
    private Label _toast = null!;
    private System.Windows.Forms.Timer _toastTimer = null!, _singleTimer = null!;
    private CancellationTokenSource? _singleCts;
    private CoverageResult? _singleCoverage;
    private string? _singleCovCamId;
    private int _singleCovVersion;
    private string _covShownKey = "";

    // ======================= نوار حالت ساده و پیام شناور =======================
    private void BuildSimpleChrome()
    {
        _simpleBar = new ToolStrip
        {
            RightToLeft = RightToLeft.Yes,
            Font = Theme.UiBold,
            GripStyle = ToolStripGripStyle.Hidden,
            BackColor = Theme.AccentSoft,
            Padding = new Padding(8, 6, 8, 6),
            Renderer = new BrandToolStripRenderer(Theme.AccentSoft, Theme.AccentSoft2, Theme.AccentSoft2),
            Visible = false
        };
        _sbRack = Tb("۱)  ＋ افزودن رک", "گام ۱: روی محل رک (محل NVR و سوئیچ PoE) روی پلان کلیک کنید", (_, _) => SetMode(CanvasMode.AddRack), true);
        _sbCam = Tb("۲)  ＋ افزودن دوربین", "گام ۲: مدل و لنز را از پنل کنار انتخاب کنید، بعد روی محل نصب روی پلان کلیک کنید — طول کابل خودکار حساب می‌شود", (_, _) => SetMode(CanvasMode.AddCamera), true);
        _sbSelect = Tb("۳)  ● انتخاب / جابه‌جایی", "گام ۳: روی دوربین یا رک کلیک کنید — دوربین = نمایش پوشش طبق لنز واقعی؛ کشیدن = جابه‌جایی (طول کابل زنده به‌روز می‌شود)", (_, _) => SetMode(CanvasMode.Select), true);
        foreach (var b in new[] { _sbRack, _sbCam, _sbSelect }) { b.Padding = new Padding(9, 3, 9, 4); b.Font = Theme.UiBold; }

        var sbSample = Tb("★ نمونه", "باز کردن پروژهٔ نمونه (۱۸ دوربین، ۲ رک)", (_, _) => LoadSample(true));
        var sbPlan = Tb("🖼 پلان جدید", "بارگذاری تصویر یا PDF پلان", (_, _) => ImportPlan());
        var sbOpen = Tb("📂 باز کردن", "باز کردن پروژهٔ ذخیره‌شده", (_, _) => OpenProject());
        var sbSave = Tb("💾 ذخیره", "ذخیرهٔ پروژه (Ctrl+S)", (_, _) => SaveProject(false));
        var sbUndo = Tb("↶ واگرد", "واگرد (Ctrl+Z)", (_, _) => Undo());
        var sbRedo = Tb("↷ ازنو", "ازنو (Ctrl+Y)", (_, _) => Redo());
        var sbMinus = Tb("−", "کوچک‌نمایی", (_, _) => _canvas.ZoomStep(0.8f));
        var sbPlus = Tb("＋", "بزرگ‌نمایی", (_, _) => _canvas.ZoomStep(1.25f));
        var sbFit = Tb("تناسب", "تناسب پلان با پنجره", (_, _) => { _canvas.Fit(); _canvas.Invalidate(); });
        var sbFull = Tb("↩ حالت کامل", "بازگشت به محیط کامل (بازرس، نواحی، دیوارها، خروجی PDF)", (_, _) => ToggleSimpleMode(false));
        sbFull.Font = Theme.UiFont;
        sbFull.ForeColor = Theme.Muted;
        _simpleBar.Items.AddRange(new ToolStripItem[]
        {
            _sbRack, _sbCam, _sbSelect, new ToolStripSeparator(),
            sbSample, sbPlan, sbOpen, sbSave, new ToolStripSeparator(),
            sbUndo, sbRedo, sbMinus, sbPlus, sbFit, new ToolStripSeparator(), sbFull
        });

        _toastTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); if (_toast != null) _toast.Visible = false; };
        _singleTimer = new System.Windows.Forms.Timer { Interval = 60 };
        _singleTimer.Tick += (_, _) => RunSimpleCoverage();
    }

    private Control CreateSimpleToast()
    {
        _toast = new Label
        {
            AutoSize = false,
            Visible = false,
            BackColor = Theme.Navy,
            ForeColor = Color.White,
            Font = Theme.UiBold,
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(10, 4, 10, 6),
            UseMnemonic = false
        };
        return _toast;
    }

    private void PositionSimpleToast()
    {
        if (_toast == null || _canvas == null) return;
        int w = Math.Min(_toast.Width, Math.Max(80, _canvas.Width - 24));
        int x = Math.Max(4, (_canvas.Width - w) / 2);
        int y = Math.Max(4, _canvas.Height - _toast.Height - 14);
        _toast.Location = new Point(x, y);
    }

    private void ShowSimpleToast(string msg, int ms = 5000)
    {
        if (_toast == null) return;
        _toast.Text = msg;
        var sz = TextRenderer.MeasureText(msg, Theme.UiBold);
        int maxW = Math.Max(120, _canvas.Width - 24);
        int w = Math.Min(sz.Width + 32, maxW);
        int lines = Math.Max(1, Math.Min(3, (int)Math.Ceiling(sz.Width / (double)Math.Max(1, w - 24))));
        _toast.Size = new Size(w, Math.Max(32, sz.Height + 16) * lines);
        _toast.Visible = true;
        _toast.BringToFront();
        PositionSimpleToast();
        _toastTimer.Stop();
        _toastTimer.Interval = ms;
        _toastTimer.Start();
    }

    private static string SimpleHintFor(CanvasMode m) => m switch
    {
        CanvasMode.AddCamera => "گام ۲ — دوربین جدید: روی محل نصب روی پلان کلیک کنید؛ دوربین با مدل/لنز انتخاب‌شده اضافه می‌شود، به نزدیک‌ترین رک وصل می‌شود و طول کابل فوراً حساب می‌شود.",
        CanvasMode.AddRack => "گام ۱ — رک جدید: روی محل رک (محل NVR و سوئیچ PoE) روی پلان کلیک کنید.",
        _ => "گام ۳ — انتخاب: روی دوربین یا رک کلیک کنید (دوربین = نمایش پوشش طبق لنز واقعی) · کشیدن = جابه‌جایی (طول کابل زنده به‌روز می‌شود) · دستگیرهٔ ＋ = چرخش · کلیدها: R / [ / ] چرخش، Delete حذف، Ctrl+Z واگرد، چرخ ماوس = زوم."
    };

    // ======================= ساخت پنل حالت ساده =======================
    private static Panel SimpleCard()
    {
        var card = new Panel
        {
            Width = SimpleCardWidth,
            Height = 60,
            BackColor = Theme.Panel,
            Margin = new Padding(4, 4, 8, 4),
            Padding = new Padding(10, 8, 10, 10)
        };
        card.Paint += (s, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };
        return card;
    }

    private static TableLayoutPanel SimpleCardBody(Panel card)
    {
        var tl = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Theme.Panel,
            Margin = new Padding(0),
            Padding = new Padding(0),
            RightToLeft = RightToLeft.Yes
        };
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.Controls.Add(tl);
        return tl;
    }

    private static void SAdd(TableLayoutPanel tl, Control c, int top = 0)
    {
        c.Margin = new Padding(0, top, 0, 2);
        int r = tl.RowCount;
        tl.RowCount = r + 1;
        tl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tl.Controls.Add(c, 0, r);
    }

    private static Label SLabel(string text, Font? font = null, Color? color = null) => new()
    {
        Text = text,
        AutoSize = true,
        Font = font ?? Theme.UiFont,
        ForeColor = color ?? Theme.Ink,
        BackColor = Color.Transparent,
        MaximumSize = new Size(SimpleInner, 0),
        Margin = new Padding(0, 2, 0, 2),
        UseMnemonic = false
    };

    private static Label SInfoLabel(Color bg) => new()
    {
        Text = "",
        AutoSize = true,
        Font = Theme.UiFont,
        ForeColor = Theme.Ink,
        BackColor = bg,
        MaximumSize = new Size(SimpleInner, 0),
        Padding = new Padding(8, 6, 8, 6),
        Margin = new Padding(0, 3, 0, 3),
        UseMnemonic = false
    };

    private static Label SCaption(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.UiSmall,
        ForeColor = Theme.Muted,
        BackColor = Color.Transparent,
        MaximumSize = new Size(SimpleInner, 0),
        Margin = new Padding(0, 6, 0, 0),
        UseMnemonic = false
    };

    private static TrackBar STrack(int min, int max) => new()
    {
        Minimum = min,
        Maximum = max,
        AutoSize = false,
        Height = 28,
        TickStyle = TickStyle.None,
        Dock = DockStyle.Fill,
        BackColor = Theme.Panel,
        Margin = new Padding(0),
        RightToLeft = RightToLeft.No,
        SmallChange = 1,
        LargeChange = 10
    };

    private static ComboBox SCombo() => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Font = Theme.UiFont,
        Dock = DockStyle.Fill,
        Margin = new Padding(0, 1, 0, 1),
        RightToLeft = RightToLeft.Yes,
        IntegralHeight = false,
        MaxDropDownItems = 16
    };

    private static void FitSimpleCard(Panel card)
    {
        if (card == null || card.Controls.Count == 0 || card.Controls[0] is not TableLayoutPanel tl) return;
        int w = Math.Max(50, card.Width - card.Padding.Horizontal);
        int h = tl.GetPreferredSize(new Size(w, 0)).Height;
        card.Height = Math.Max(24, h + card.Padding.Vertical + 2);
    }

    private Panel BuildSimplePanel()
    {
        _simplePanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg, Margin = new Padding(0) };
        _spFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 4, 0, 10)
        };
        _spFlow.SuspendLayout();

        var head = new Label { Text = "استودیوی ساده", Font = Theme.UiTitle, ForeColor = Theme.Accent, AutoSize = true, Margin = new Padding(4, 2, 8, 0), UseMnemonic = false };
        var guide = new Label
        {
            Text = "۱) رک را روی پلان بگذارید   ۲) دوربین را اضافه کنید   ۳) دوربین را انتخاب کنید تا پوششش طبق لنز واقعی روی پلان دیده شود",
            Font = Theme.UiSmall,
            ForeColor = Theme.Muted,
            AutoSize = true,
            MaximumSize = new Size(SimpleCardWidth + 4, 0),
            Margin = new Padding(4, 0, 8, 2),
            UseMnemonic = false
        };
        _spFlow.Controls.Add(head);
        _spFlow.Controls.Add(guide);

        _cardNew = BuildSimpleNewCard();
        _scCamCard = BuildSimpleCamCard();
        _scRackCard = BuildSimpleRackCard();
        _cardLists = BuildSimpleListsCard();
        _scCamCard.Visible = false;
        _scRackCard.Visible = false;
        _spFlow.Controls.Add(_cardNew);
        _spFlow.Controls.Add(_scCamCard);
        _spFlow.Controls.Add(_scRackCard);
        _spFlow.Controls.Add(_cardLists);
        _spFlow.ResumeLayout();

        _simplePanel.Controls.Add(_spFlow);
        FillSimpleModelCombo();
        FitSimpleCard(_cardNew);
        FitSimpleCard(_cardLists);
        return _simplePanel;
    }

    private Panel BuildSimpleNewCard()
    {
        var card = SimpleCard();
        var tl = SimpleCardBody(card);
        SAdd(tl, SLabel("دوربین جدید", Theme.UiTitle, Theme.Accent));
        SAdd(tl, SCaption("مدل و لنز — کتابخانهٔ دیتاشیت رسمی سازنده (۲۰۲۵):"));
        _cmbNewModel = SCombo();
        _cmbNewModel.SelectedIndexChanged += (_, _) =>
        {
            if (_simpleUpdating || _cmbNewModel.SelectedIndex < 0) return;
            _simpleModelIdx = _cmbNewModel.SelectedIndex;
            _simpleNewFocal = 0;
            UpdateNewCameraUi();
        };
        SAdd(tl, _cmbNewModel);

        _lblNewFocalCap = SCaption("فاصلهٔ کانونی لنز موتورایز (زوم) — اسلایدر:");
        SAdd(tl, _lblNewFocalCap);
        _trkNewFocal = STrack(FocalTrackMin, FocalTrackMax);
        _trkNewFocal.Value = FocalTrackMin;
        _trkNewFocal.ValueChanged += (_, _) =>
        {
            if (_simpleUpdating) return;
            var m = SimpleNewModel();
            if (!m.VariFocal) return;
            _simpleNewFocal = TrackToFocal(m, _trkNewFocal.Value);
            UpdateNewCameraUi();
        };
        SAdd(tl, _trkNewFocal);
        _lblNewFocal = SLabel("", Theme.UiBold, Theme.Ink);
        SAdd(tl, _lblNewFocal);

        _lblNewSpec = SInfoLabel(Theme.PanelAlt);
        SAdd(tl, _lblNewSpec, 4);
        SAdd(tl, SLabel("برای افزودن: دکمهٔ «۲) افزودن دوربین» را بزنید و روی محل نصب روی پلان کلیک کنید. دوربین خودکار به نزدیک‌ترین رک وصل می‌شود و طول کابل محاسبه می‌گردد.", Theme.UiSmall, Theme.Muted), 2);
        return card;
    }

    private Panel BuildSimpleCamCard()
    {
        var card = SimpleCard();
        var tl = SimpleCardBody(card);
        _scCamTitle = SLabel("دوربین", Theme.UiTitle, Theme.Accent);
        SAdd(tl, _scCamTitle);

        SAdd(tl, SCaption("مدل و لنز (دیتاشیت رسمی سازنده):"));
        _scModel = SCombo();
        _scModel.SelectedIndexChanged += (_, _) => SimpleModelPicked();
        SAdd(tl, _scModel);

        _lblScFocalCap = SCaption("فاصلهٔ کانونی لنز موتورایز (زوم) — اسلایدر:");
        SAdd(tl, _lblScFocalCap);
        _scFocal = STrack(FocalTrackMin, FocalTrackMax);
        _scFocal.Value = FocalTrackMin;
        _scFocal.ValueChanged += (_, _) =>
        {
            if (_simpleUpdating) return;
            var cam = _canvas.SelectedCamera;
            if (cam == null) return;
            var m = FindModelForCamera(cam);
            if (m == null || !m.VariFocal) return;
            BeginEdit("simple:focal:" + cam.Id);
            SetCameraZoom(cam, m, TrackToFocal(m, _scFocal.Value));
            OnProjectChanged();
        };
        SAdd(tl, _scFocal);
        _scFocalOut = SLabel("", Theme.UiBold, Theme.Ink);
        SAdd(tl, _scFocalOut);

        _scSpec = SInfoLabel(Theme.PanelAlt);
        SAdd(tl, _scSpec, 4);
        _scLevels = SLabel("", Theme.UiSmall, Theme.Muted);
        SAdd(tl, _scLevels);

        _scAngleOut = SCaption("زاویهٔ دید (چرخش دوربین):");
        SAdd(tl, _scAngleOut, 4);
        _scAngle = STrack(0, 359);
        _scAngle.LargeChange = 10;
        _scAngle.SmallChange = 1;
        _scAngle.ValueChanged += (_, _) =>
        {
            if (_simpleUpdating) return;
            var cam = _canvas.SelectedCamera;
            if (cam == null) return;
            double a = _scAngle.Value;
            if (Math.Abs(Geo.Norm360(cam.Angle) - a) < 0.5) return;
            BeginEdit("simple:angle:" + cam.Id);
            cam.Angle = Geo.Norm360(a);
            OnProjectChanged();
        };
        SAdd(tl, _scAngle);
        var angBtns = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = new Padding(0, 0, 0, 2) };
        foreach (double delta in new[] { -45.0, -15.0, 15.0, 45.0 })
        {
            double d = delta;
            var b = Theme.Button((d > 0 ? "+" : "−") + Fa.Num(Math.Abs(d), "0") + "°", (_, _) => { if (_canvas.SelectedCamera != null) _canvas.RotateSelected(d); });
            b.Height = 28;
            b.Width = 72;
            b.Margin = new Padding(3, 1, 3, 1);
            angBtns.Controls.Add(b);
        }
        SAdd(tl, angBtns);

        SAdd(tl, SCaption("رک متصل (طول کابل از این رک حساب می‌شود):"), 4);
        _scRack = SCombo();
        _scRack.SelectedIndexChanged += (_, _) => SimpleRackPicked();
        SAdd(tl, _scRack);
        _scCable = SInfoLabel(Theme.OkBg);
        SAdd(tl, _scCable, 3);

        SAdd(tl, SCaption("پوشش فقط همین دوربین روی نواحی هدف (طبق HRes و FOV واقعی لنز):"), 4);
        _scCov = new RichTextBox
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Ink,
            Font = Theme.UiFont,
            RightToLeft = RightToLeft.Yes,
            DetectUrls = false,
            ScrollBars = RichTextBoxScrollBars.None,
            Dock = DockStyle.Fill,
            Height = 40,
            Margin = new Padding(0, 2, 0, 2)
        };
        SAdd(tl, _scCov);

        var del = Theme.Button("حذف این دوربین", (_, _) => SimpleDeleteCamera(), danger: true);
        del.Height = 28;
        del.Dock = DockStyle.Top;
        SAdd(tl, del, 8);
        return card;
    }

    private Panel BuildSimpleRackCard()
    {
        var card = SimpleCard();
        var tl = SimpleCardBody(card);
        _scRackTitle = SLabel("رک", Theme.UiTitle, Theme.Ok);
        SAdd(tl, _scRackTitle);
        _scRackInfo = SInfoLabel(Theme.PanelAlt);
        SAdd(tl, _scRackInfo, 4);
        SAdd(tl, SLabel("دوربین تازه‌اضافه‌شده خودکار به نزدیک‌ترین رک وصل می‌شود. برای عوض‌کردن رکِ یک دوربین، آن را انتخاب کنید و از کارت «رک متصل» تغییر دهید.", Theme.UiSmall, Theme.Muted), 2);
        var del = Theme.Button("حذف این رک", (_, _) => SimpleDeleteRack(), danger: true);
        del.Height = 28;
        del.Dock = DockStyle.Top;
        SAdd(tl, del, 8);
        return card;
    }

    private Panel BuildSimpleListsCard()
    {
        var card = SimpleCard();
        var tl = SimpleCardBody(card);
        _lblCntRacks = SLabel("رک‌ها", Theme.UiSection, Theme.Ok);
        SAdd(tl, _lblCntRacks);
        _lstRacks = new ListBox
        {
            Dock = DockStyle.Fill, Height = 76, Font = Theme.UiFont, BackColor = Theme.Panel, ForeColor = Theme.Ink,
            BorderStyle = BorderStyle.FixedSingle, RightToLeft = RightToLeft.Yes, IntegralHeight = false, HorizontalScrollbar = false, Margin = new Padding(0, 2, 0, 4)
        };
        _lstRacks.SelectedIndexChanged += (_, _) => SimpleListPicked(false);
        SAdd(tl, _lstRacks);
        _lblCntCams = SLabel("دوربین‌ها", Theme.UiSection, Theme.Accent);
        SAdd(tl, _lblCntCams, 6);
        _lstCams = new ListBox
        {
            Dock = DockStyle.Fill, Height = 264, Font = Theme.UiFont, BackColor = Theme.Panel, ForeColor = Theme.Ink,
            BorderStyle = BorderStyle.FixedSingle, RightToLeft = RightToLeft.Yes, IntegralHeight = false, HorizontalScrollbar = false, Margin = new Padding(0, 2, 0, 4)
        };
        _lstCams.SelectedIndexChanged += (_, _) => SimpleListPicked(true);
        SAdd(tl, _lstCams);
        _lblListSum = SLabel("", Theme.UiBold, Theme.Ink);
        SAdd(tl, _lblListSum, 4);
        return card;
    }

    // ======================= مدل‌ها و لنز واقعی =======================
    /// <summary>متن فشردهٔ آیتم کمبوی مدل: برند مدل · لنز (mm) + نشان دیتاشیت رسمی</summary>
    private static string ModelItemText(CameraModel m)
    {
        string lens;
        if (m.Fisheye) lens = "فیش‌آی ۳۶۰°";
        else if (m.VariFocal) lens = $"{Fa.Num(m.ZoomMin, "0.#")}–{Fa.Num(m.ZoomMax, "0.#")} mm موتورایز";
        else
        {
            var mm = System.Text.RegularExpressions.Regex.Match(m.Lens ?? "", @"\d+(?:\.\d+)?(?:\s*[–\-]\s*\d+(?:\.\d+)?)?\s*mm");
            lens = mm.Success ? Fa.DigitsFa(mm.Value) : (m.Lens ?? "");
        }
        return $"{m.Brand} {m.Model} · {lens}" + (m.Official ? " ✓" : " (تقریبی)");
    }

    private CameraModel SimpleNewModel() => ModelLibrary.All[Math.Clamp(_simpleModelIdx, 0, ModelLibrary.All.Count - 1)];

    private static int FocalToTrack(CameraModel m, double focal) => (int)Math.Round(Math.Clamp(focal, m.ZoomMin, m.ZoomMax) * 10);
    private static double TrackToFocal(CameraModel m, int v) => Math.Round(Math.Clamp(v / 10.0, m.ZoomMin, m.ZoomMax), 1);

    private static string LensKey(string lens)
    {
        if (string.IsNullOrEmpty(lens)) return "";
        var m = System.Text.RegularExpressions.Regex.Match(lens, @"\d+(?:\.\d+)?(?:\s*[–\-]\s*\d+(?:\.\d+)?)?\s*mm");
        return m.Success ? m.Value : "";
    }

    /// <summary>مدل کتابخانه‌ای متناظر با دوربین (بر اساس مدل + رشتهٔ لنز)؛ null = مدل خارج از کتابخانه</summary>
    private static CameraModel? FindModelForCamera(Camera c)
    {
        string model = (c.Model ?? "").Trim(), lens = (c.Lens ?? "").Trim();
        var all = ModelLibrary.All;
        var exact = all.FirstOrDefault(m => string.Equals(m.Model, model, StringComparison.OrdinalIgnoreCase) && string.Equals(m.Lens.Trim(), lens, StringComparison.Ordinal));
        if (exact != null) return exact;
        var byModel = all.Where(m => string.Equals(m.Model, model, StringComparison.OrdinalIgnoreCase)).ToList();
        if (byModel.Count == 1) return byModel[0];
        if (byModel.Count > 1 && lens.Length > 0)
        {
            foreach (var m in byModel)
            {
                var k = LensKey(m.Lens);
                if (k.Length > 0 && lens.Contains(k, StringComparison.OrdinalIgnoreCase)) return m;
            }
        }
        return null;
    }

    /// <summary>اعمال مدل کتابخانه‌ای روی دوربین: حسگر، PoE، لنز، FOV واقعی و برد Perceive</summary>
    private static void ApplyModelToCamera(Camera c, CameraModel m, double? focal)
    {
        c.Brand = m.Brand;
        c.Model = m.Model;
        c.Kind = m.Kind;
        c.Lens = m.Lens;
        c.Megapixels = m.Mp;
        c.PoeWatts = m.PoeWatts;
        c.HRes = m.HRes;
        if (m.Bitrate > 0) c.BitrateMbps = m.Bitrate;
        if (m.Fisheye)
        {
            c.Fov = 360;
            c.Kind = "فیش‌آی ۳۶۰°";
            c.FocalMm = 0;
            c.RangeMeters = m.Range > 0 ? m.Range : 6;
            return;
        }
        if (m.VariFocal)
        {
            SetCameraZoom(c, m, focal ?? m.ZoomMin);
            return;
        }
        c.FocalMm = 0;
        c.Fov = m.Fov;
        double r = CoverageEngine.DoriDistance(c, PerceivePx);
        c.RangeMeters = Math.Round(r > 0 ? r : (m.Range > 0 ? m.Range : 8), 1);
    }

    /// <summary>تنظیم زوم لنز موتورایز: FOV از مدل فیزیکی لنز و برد = فاصلهٔ Perceive طبق HRes و FOV واقعی</summary>
    private static void SetCameraZoom(Camera c, CameraModel m, double focal)
    {
        if (!m.VariFocal) return;
        double f = Math.Round(Math.Clamp(focal, m.ZoomMin, m.ZoomMax), 1);
        c.FocalMm = f;
        c.Fov = Math.Round(m.FovAtZoom(f), 1);
        double r = CoverageEngine.DoriDistance(c, PerceivePx);
        c.RangeMeters = Math.Round(r > 0 ? r : 8, 1);
    }

    private static string SpecText(Camera c, CameraModel? m)
    {
        int hres = (int)Math.Round(CoverageEngine.HorizontalPixels(c));
        string sensor = m != null && m.VRes > 0 ? $"{Fa.Num(hres, "0")}×{Fa.Num(m.VRes, "0")}" : $"{Fa.Num(hres, "0")}";
        var sb = new StringBuilder();
        sb.Append($"حسگر: {sensor} · {Fa.Num(c.Megapixels, "0")} مگاپیکسل");
        if (m != null && m.VariFocal)
        {
            // فاصلهٔ کانونی واقعی: مقدار ذخیره‌شده، یا معادل FOV فعلی روی منحنی لنز همان مدل
            double f = c.FocalMm > 0 ? c.FocalMm : m.FocalAtFov(c.Fov);
            sb.Append($"\nFOV افقی: {Fa.Num(c.Fov, "0.0")}° · فاصلهٔ کانونی: {Fa.Num(f, "0.0")} mm");
            sb.Append($"\nلنز موتورایز {Fa.Num(m.ZoomMin, "0.0")} تا {Fa.Num(m.ZoomMax, "0.0")} mm");
            sb.Append($"\nFOV دیتاشیت: {Fa.Num(m.FovMax, "0")}° واید تا {Fa.Num(m.FovMin, "0")}° تله");
        }
        else if (m != null && m.Official)
            sb.Append($"\nFOV افقی: {Fa.Num(c.Fov, "0.0")}° · لنز ثابت (مقدار دیتاشیت)");
        else if (CoverageEngine.IsFisheye(c))
            sb.Append("\nفیش‌آی ۳۶۰°");
        else
            sb.Append($"\nFOV افقی: {Fa.Num(c.Fov, "0.0")}° · مقدار تقریبی (مدل عمومی)");
        sb.Append($"\nPoE {Fa.Num(c.PoeWatts, "0.0")} وات · " + (m != null && m.Official ? "✓ دیتاشیت رسمی ۲۰۲۵" : "⚠ دیتاشیت رسمی بررسی نشده"));
        return sb.ToString();
    }

    private static string LevelsText(Camera c)
    {
        if (CoverageEngine.IsFisheye(c)) return "فیش‌آی — بدون محاسبهٔ تراکم پیکسل";
        double pr = CoverageEngine.DoriDistance(c, PerceivePx), ch = CoverageEngine.DoriDistance(c, 250), va = CoverageEngine.DoriDistance(c, 500);
        return $"برد Perceive (۱۲۵ px/m): {Fa.Num(pr, "0.0")} م\nCharacterise (۲۵۰ px/m): {Fa.Num(ch, "0.0")} م\nValidate (۵۰۰ px/m): {Fa.Num(va, "0.0")} م";
    }

    private string CableText(Camera cam)
    {
        var s = _p.Settings;
        var rack = Calc.RackOf(_p, cam);
        if (rack == null) return "بدون رک — ابتدا رک اضافه کنید تا طول کابل حساب شود";
        double m = Calc.CableMeters(_p, cam, rack);
        if (cam.CableOverride is > 0) return $"≈ {Fa.Num(m, "0.0")} متر (طول دستی) تا رک {rack.Name}";
        double direct = Geo.Dist(cam.X, cam.Y, rack.X, rack.Y) * _p.MetersPerPixel;
        string t = $"≈ {Fa.Num(m, "0.0")} متر تا رک {rack.Name} — فاصلهٔ مستقیم {Fa.Num(direct, "0.0")} م × {Fa.Num(s.RoutingFactor, "0.00")} + {Fa.Num(s.SlackMeters, "0.0")} م پرت";
        if (m > s.MaxCableMeters) t += $" ⚠ بیش از حد مجاز Cat6 ({Fa.Num(s.MaxCableMeters, "0")} متر)";
        return t;
    }

    // ======================= کارت «دوربین جدید» =======================
    private void FillSimpleModelCombo()
    {
        bool prev = _simpleUpdating;
        _simpleUpdating = true;
        try
        {
            if (_cmbNewModel.Items.Count != ModelLibrary.All.Count)
            {
                _cmbNewModel.Items.Clear();
                foreach (var m in ModelLibrary.All) _cmbNewModel.Items.Add(ModelItemText(m));
            }
            if (_simpleModelIdx < 0 || _simpleModelIdx >= ModelLibrary.All.Count) _simpleModelIdx = 0;
            _cmbNewModel.SelectedIndex = _simpleModelIdx;
            if (!SimpleNewModel().VariFocal) _simpleNewFocal = 0;
        }
        finally { _simpleUpdating = prev; }
        UpdateNewCameraUi();
    }

    private void UpdateNewCameraUi()
    {
        var m = SimpleNewModel();
        bool prev = _simpleUpdating;
        _simpleUpdating = true;
        try
        {
            bool vf = m.VariFocal;
            _lblNewFocalCap.Visible = vf;
            _trkNewFocal.Visible = vf;
            _lblNewFocal.Visible = vf;
            var c = new Camera { Megapixels = m.Mp, HRes = m.HRes, PoeWatts = m.PoeWatts, Fov = m.Fov, Kind = m.Kind };
            if (vf)
            {
                if (_simpleNewFocal <= 0) _simpleNewFocal = m.ZoomMin;
                _simpleNewFocal = Math.Round(Math.Clamp(_simpleNewFocal, m.ZoomMin, m.ZoomMax), 1);
                _trkNewFocal.Value = FocalToTrack(m, _simpleNewFocal);
                c.FocalMm = _simpleNewFocal;
                c.Fov = Math.Round(m.FovAtZoom(_simpleNewFocal), 1);
                _lblNewFocal.Text = $"کانونی {Fa.Num(c.FocalMm, "0.0")} mm · FOV {Fa.Num(c.Fov, "0.0")}° · Perceive تا {Fa.Num(CoverageEngine.DoriDistance(c, PerceivePx), "0.0")} م";
            }
            else _simpleNewFocal = 0;
            if (m.Fisheye) c.Fov = 360;
            _lblNewSpec.Text = SpecText(c, m);
        }
        finally { _simpleUpdating = prev; }
        FitSimpleCard(_cardNew);
    }

    // ======================= کارت دوربین انتخاب‌شده =======================
    private void SimpleModelPicked()
    {
        if (_simpleUpdating) return;
        var cam = _canvas.SelectedCamera;
        if (cam == null) return;
        int idx = _scModel.SelectedIndex;
        if (idx <= 0 || idx - 1 >= ModelLibrary.All.Count) { UpdateSimplePanel(); return; }
        var m = ModelLibrary.All[idx - 1];
        PushUndo();
        ApplyModelToCamera(cam, m, null);
        OnProjectChanged();
        UpdateSimplePanel();
        ShowSimpleToast($"دوربین {cam.Code}: مدل {m.Model} اعمال شد — FOV {Fa.Num(cam.Fov, "0.0")}° · برد Perceive {Fa.Num(cam.RangeMeters, "0.0")} م", 3500);
    }

    private void SimpleRackPicked()
    {
        if (_simpleUpdating) return;
        var cam = _canvas.SelectedCamera;
        if (cam == null) return;
        int idx = _scRack.SelectedIndex;
        if (idx < 0 || idx >= _scRackIds.Count) return;
        string id = _scRackIds[idx];
        if ((cam.RackId ?? "") == id) return;
        PushUndo();
        cam.RackId = id;
        OnProjectChanged();
        var rack = Calc.RackOf(_p, cam);
        ShowSimpleToast(rack != null
            ? $"دوربین {cam.Code} به رک {rack.Name} وصل شد — طول کابل: ≈ {Fa.Num(Calc.CableMeters(_p, cam, rack), "0.0")} متر"
            : $"رک دوربین {cam.Code} برداشته شد — بدون رک کابل حساب نمی‌شود", 3500);
    }

    private void SimpleDeleteCamera()
    {
        var cam = _canvas.SelectedCamera;
        if (cam == null) return;
        string code = cam.Code;
        _canvas.DeleteSelected();   // BeforeEdit → PushUndo داخل خودش
        ShowSimpleToast($"دوربین {code} حذف شد", 2500);
    }

    private void SimpleDeleteRack()
    {
        var rack = _canvas.SelectedRack;
        if (rack == null) return;
        int n = _p.Cameras.Count(c => c.RackId == rack.Id);
        string name = rack.Name;
        _canvas.DeleteSelected();
        ShowSimpleToast(n > 0 ? $"رک {name} حذف شد — {Fa.Num(n, "0")} دوربین بدون رک شدند؛ برای هر دوربین یک رک جدید انتخاب کنید" : $"رک {name} حذف شد", 4500);
    }

    private void SimpleListPicked(bool camList)
    {
        if (_simpleUpdating || !_simpleMode) return;
        if (_canvas.Mode != CanvasMode.Select) SetMode(CanvasMode.Select);
        if (camList)
        {
            int i = _lstCams.SelectedIndex;
            if (i < 0 || i >= _simpleCamIds.Count) return;
            _canvas.Select(_simpleCamIds[i], "cam");
        }
        else
        {
            int i = _lstRacks.SelectedIndex;
            if (i < 0 || i >= _simpleRackIds.Count) return;
            _canvas.Select(_simpleRackIds[i], "rack");
        }
        _canvas.Focus();
    }

    private void SyncSimpleRackCombo(Camera cam)
    {
        bool same = _scRackIds.Count == _p.Racks.Count + 1 && _scRackIds[0] == "";
        if (same)
        {
            for (int i = 0; i < _p.Racks.Count; i++)
                if (_scRackIds[i + 1] != _p.Racks[i].Id) { same = false; break; }
        }
        if (!same)
        {
            _scRackIds.Clear();
            _scRack.Items.Clear();
            _scRack.Items.Add("— بدون رک (کابل محاسبه نمی‌شود) —");
            _scRackIds.Add("");
            foreach (var r in _p.Racks)
            {
                _scRack.Items.Add("رک " + r.Name);
                _scRackIds.Add(r.Id);
            }
        }
        int ri = _scRackIds.IndexOf(cam.RackId ?? "");
        _scRack.SelectedIndex = ri >= 0 ? ri : 0;
    }

    /// <summary>ساخت دوبارهٔ کارت انتخاب‌شده (لیست مدل‌ها و رک‌ها) + به‌روزرسانی متن‌ها</summary>
    private void UpdateSimplePanel()
    {
        if (!_simpleMode || _simplePanel == null) return;
        var cam = _canvas.SelectedCamera;
        var rack = _canvas.SelectedRack;
        _scCamCard.Visible = cam != null;
        _scRackCard.Visible = rack != null;
        if (cam == null && rack == null) return;
        if (cam != null)
        {
            bool prev = _simpleUpdating;
            _simpleUpdating = true;
            try
            {
                var m = FindModelForCamera(cam);
                _scModel.Items.Clear();
                _scModel.Items.Add("— مدل فعلی (خارج از کتابخانه — FOV تقریبی) —");
                foreach (var mm in ModelLibrary.All) _scModel.Items.Add(ModelItemText(mm));
                _scModel.SelectedIndex = m != null ? ModelLibrary.All.IndexOf(m) + 1 : 0;
            }
            finally { _simpleUpdating = prev; }
        }
        UpdateSimpleDynTexts();
    }

    /// <summary>به‌روزرسانی متن‌ها و اسلایدرهای کارت انتخاب‌شده (بدون تغییر فهرست مدل‌ها)</summary>
    private void UpdateSimpleDynTexts()
    {
        if (!_simpleMode) return;
        var cam = _canvas.SelectedCamera;
        var rack = _canvas.SelectedRack;
        if (cam == null && rack == null) return;
        bool prev = _simpleUpdating;
        _simpleUpdating = true;
        try
        {
            if (cam != null)
            {
                var m = FindModelForCamera(cam);
                bool vf = m?.VariFocal == true;
                _lblScFocalCap.Visible = vf;
                _scFocal.Visible = vf;
                _scFocalOut.Visible = vf;
                if (vf)
                {
                    double f = cam.FocalMm > 0 ? cam.FocalMm : m!.FocalAtFov(cam.Fov);
                    _scFocal.Value = FocalToTrack(m!, f);
                    _scFocalOut.Text = $"کانونی {Fa.Num(f, "0.0")} mm · FOV {Fa.Num(cam.Fov, "0.0")}° · Perceive تا {Fa.Num(cam.RangeMeters, "0.0")} م";
                }
                _scCamTitle.Text = $"دوربین {cam.Code}" + (cam.Enabled ? "" : " (غیرفعال)");
                _scCamTitle.ForeColor = Palette.Parse(cam.Color, Theme.Accent);
                _scSpec.Text = SpecText(cam, m);
                _scLevels.Text = LevelsText(cam);
                double ang = Geo.Norm360(cam.Angle);
                _scAngle.Value = ((int)Math.Round(ang)) % 360;
                _scAngleOut.Text = $"زاویهٔ دید (چرخش دوربین): {Fa.Num(ang, "0")}°";
                SyncSimpleRackCombo(cam);
                _scCable.Text = CableText(cam);
                bool warn = false;
                var cr = Calc.RackOf(_p, cam);
                if (cr == null || Calc.CableMeters(_p, cam, cr) > _p.Settings.MaxCableMeters) warn = true;
                _scCable.BackColor = warn ? Theme.WarnBg : Theme.OkBg;
                _scCable.ForeColor = warn ? Theme.Danger : Theme.Ink;
                UpdateSimpleCovLabels();
            }
            else if (rack != null)
            {
                UpdateRackCard(rack);
            }
        }
        finally { _simpleUpdating = prev; }
        FitSimpleCard(_scCamCard);
        FitSimpleCard(_scRackCard);
    }

    private void UpdateRackCard(Rack rack)
    {
        var cams = _p.Cameras.Where(c => c.RackId == rack.Id).ToList();
        var en = cams.Where(c => c.Enabled).ToList();
        double poe = en.Sum(c => c.PoeWatts);
        double cabSum = cams.Sum(c => Calc.CableMeters(_p, c, rack));
        double cabMax = cams.Count > 0 ? cams.Max(c => Calc.CableMeters(_p, c, rack)) : 0;
        double util = rack.PoeBudgetW > 0 ? 100.0 * poe / rack.PoeBudgetW : 0;
        bool overPoe = rack.PoeBudgetW > 0 && poe > rack.PoeBudgetW * _p.Settings.MaxPoeUtilization;
        var sb = new StringBuilder();
        _scRackTitle.Text = $"رک {rack.Name}";
        _scRackTitle.ForeColor = Palette.Parse(rack.Color, Theme.Ok);
        sb.Append($"موقعیت: ({Fa.Num(rack.X, "0")}، {Fa.Num(rack.Y, "0")}) پیکسل");
        sb.Append($"\nدوربین‌ها: {Fa.Num(cams.Count, "0")} (فعال {Fa.Num(en.Count, "0")}) · پورت PoE: {Fa.Num(en.Count, "0")} از {Fa.Num(rack.SwitchPoePorts, "0")}");
        sb.Append($"\nکانال NVR: {Fa.Num(en.Count, "0")} از {Fa.Num(rack.NvrChannels, "0")}");
        sb.Append($"\nجمع کابل: ≈ {Fa.Num(cabSum, "0.0")} متر · بیشترین: {Fa.Num(cabMax, "0.0")} متر");
        sb.Append($"\nتوان PoE: {Fa.Num(poe, "0.0")} از {Fa.Num(rack.PoeBudgetW, "0")} وات ({Fa.Num(util, "0")}٪)" + (overPoe ? " ⚠" : " ✓"));
        if (overPoe) sb.Append("\n⚠ توان PoE بیش از سقف مجاز ۸۰٪ است");
        if (en.Count > rack.SwitchPoePorts) sb.Append($"\n⚠ تعداد دوربین‌ها از پورت‌های سوئیچ ({Fa.Num(rack.SwitchPoePorts, "0")}) بیشتر است");
        if (en.Count > rack.NvrChannels) sb.Append($"\n⚠ تعداد کانال‌های NVR ({Fa.Num(rack.NvrChannels, "0")}) کافی نیست");
        if (cams.Any(c => Calc.CableMeters(_p, c, rack) > _p.Settings.MaxCableMeters)) sb.Append($"\n⚠ یک یا چند کابل بیش از حد مجاز Cat6 ({Fa.Num(_p.Settings.MaxCableMeters, "0")} متر) است");
        _scRackInfo.Text = sb.ToString();
    }

    // ======================= فهرست‌ها =======================
    private void UpdateSimpleLists()
    {
        if (!_simpleMode || _lstRacks == null) return;
        bool prev = _simpleUpdating;
        _simpleUpdating = true;
        try
        {
            string? selId = _canvas.SelectedId;
            string? selKind = _canvas.SelectedKind;

            _lstRacks.BeginUpdate();
            _simpleRackIds.Clear();
            _lstRacks.Items.Clear();
            foreach (var r in _p.Racks)
            {
                var cams = _p.Cameras.Where(c => c.RackId == r.Id && c.Enabled).ToList();
                double sum = cams.Sum(c => Calc.CableMeters(_p, c, r));
                _simpleRackIds.Add(r.Id);
                _lstRacks.Items.Add($"▣ {r.Name} — {Fa.Num(cams.Count, "0")} دوربین · کابل {Fa.Num(sum, "0.0")} م");
            }
            _lstRacks.EndUpdate();
            _lstRacks.SelectedIndex = selKind == "rack" ? _simpleRackIds.IndexOf(selId ?? "") : -1;
            _lblCntRacks.Text = _p.Racks.Count > 0 ? $"رک‌ها ({Fa.Num(_p.Racks.Count, "0")})" : "رک‌ها — هنوز رکی اضافه نشده";

            var rackOrder = _p.Racks.Select((r, i) => (r.Id, i)).ToDictionary(x => x.Id, x => x.i);
            var camsSorted = _p.Cameras
                .OrderBy(c => rackOrder.TryGetValue(c.RackId, out int i) ? i : 999)
                .ThenBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
                .ToList();
            _lstCams.BeginUpdate();
            _simpleCamIds.Clear();
            _lstCams.Items.Clear();
            foreach (var c in camsSorted)
            {
                var rack = Calc.RackOf(_p, c);
                _simpleCamIds.Add(c.Id);
                _lstCams.Items.Add(rack != null
                    ? $"● {c.Code} · {c.Model} · {rack.Name} · {Fa.Num(Calc.CableMeters(_p, c, rack), "0.0")} م"
                    : $"● {c.Code} · {c.Model} · بدون رک · —");
            }
            _lstCams.EndUpdate();
            _lstCams.SelectedIndex = selKind == "cam" ? _simpleCamIds.IndexOf(selId ?? "") : -1;
            _lblCntCams.Text = _p.Cameras.Count > 0 ? $"دوربین‌ها ({Fa.Num(_p.Cameras.Count, "0")})" : "دوربین‌ها — هنوز دوربینی اضافه نشده";

            double tot = 0;
            int un = 0;
            foreach (var c in _p.Cameras)
            {
                var r = Calc.RackOf(_p, c);
                if (r != null) tot += Calc.CableMeters(_p, c, r); else un++;
            }
            double poe = _p.Cameras.Where(c => c.Enabled).Sum(c => c.PoeWatts);
            _lblListSum.Text = $"جمع کابل همهٔ دوربین‌ها: ≈ {Fa.Num(tot, "0.0")} متر · توان PoE: {Fa.Num(poe, "0.0")} وات" + (un > 0 ? $" · {Fa.Num(un, "0")} دوربین بدون رک ⚠" : "");
        }
        finally
        {
            _simpleUpdating = prev;
            FitSimpleCard(_cardLists);
        }
    }

    // ======================= رویدادهای بوم در حالت ساده =======================
    /// <summary>کارت «دوربین جدید» فقط در حالت افزودن دوربین (یا پروژهٔ بدون دوربین) دیده می‌شود تا پنل شلوغ نشود</summary>
    /// <param name="deselectInAdd">هنگام ورود کاربر به حالت افزودن، انتخاب فعلی برداشته شود (نه هنگام افزودن دوربین جدید که خودش انتخاب می‌شود)</param>
    private void SimpleOnModeChanged(bool deselectInAdd = true)
    {
        if (!_simpleMode || _cardNew == null) return;
        bool showNew = _canvas.Mode == CanvasMode.AddCamera || _p.Cameras.Count == 0;
        if (_cardNew.Visible != showNew)
        {
            _cardNew.Visible = showNew;
            if (showNew) FitSimpleCard(_cardNew);
            _spFlow.PerformLayout();
        }
        // در حالت افزودن، انتخاب فعلی برداشته می‌شود تا کارت جزئیات جای کارت «دوربین جدید» را نگیرد
        if (deselectInAdd && _canvas.Mode == CanvasMode.AddCamera && _canvas.SelectedId != null) _canvas.Select(null, null);
    }

    private void OnSimpleSelectionChanged()
    {
        if (!_simpleMode) return;
        var cam = _canvas.SelectedCamera;
        _singleTimer.Stop();
        _canvas.Options.OnlyCameraId = cam?.Id ?? "__none__";
        _canvas.Options.HighlightCableCameraId = cam?.Id;
        if (cam == null)
        {
            _singleCts?.Cancel();
            _singleCoverage = null;
            _singleCovCamId = null;
            _singleCovVersion++;
        }
        _canvas.Coverage = cam != null && _singleCovCamId == cam.Id ? _singleCoverage : null;
        UpdateSimplePanel();
        UpdateSimpleLists();
        if (cam != null) SimpleScheduleCoverage(); else UpdateSimpleStatus();
        _canvas.Invalidate();
    }

    /// <summary>تغییر پروژه در حالت ساده (کشیدن دوربین، تغییر زوم، چرخش، افزودن/حذف ...)</summary>
    private void OnSimpleChanged()
    {
        if (!_simpleMode) return;
        _summary = Calc.Build(_p, null);
        UpdateSimpleLists();
        UpdateSimpleDynTexts();
        SimpleOnModeChanged(deselectInAdd: false);
        UpdateStatus();
        _canvas.Invalidate();
        SimpleScheduleCoverage();
    }

    /// <summary>پس از بارگذاری پروژه/نمونه، پلان جدید یا واگرد</summary>
    private void OnSimpleProjectLoaded()
    {
        if (!_simpleMode) return;
        _singleTimer.Stop();
        _singleCts?.Cancel();
        _singleCoverage = null;
        _singleCovCamId = null;
        _singleCovVersion++;
        _canvas.Options.OnlyCameraId = "__none__";
        _canvas.Options.HighlightCableCameraId = null;
        _canvas.Coverage = null;
        _canvas.FovEditable = SimpleFovEditable;
        _canvas.ApplyFov = SimpleApplyFov;
        _canvas.ConfigureNewCamera = SimpleConfigureNewCamera;
        UpdateSimplePanel();
        UpdateSimpleLists();
        SimpleOnModeChanged();
        UpdateStatus();
        _canvas.Invalidate();
    }

    private void OnSimpleCameraAdded(Camera cam)
    {
        if (!_simpleMode) return;
        var rack = Calc.RackOf(_p, cam);
        string cable = rack != null ? $"≈ {Fa.Num(Calc.CableMeters(_p, cam, rack), "0.0")} متر" : "—";
        SetMode(CanvasMode.Select);
        ShowSimpleToast($"دوربین {cam.Code} اضافه شد — {cam.Model} (FOV {Fa.Num(cam.Fov, "0.0")}°) · رک {rack?.Name ?? "—"} · طول کابل: {cable}", 5200);
    }

    private void OnSimpleRackAdded(Rack rack)
    {
        if (!_simpleMode) return;
        ShowSimpleToast($"رک {rack.Name} اضافه شد — حالا «۲) افزودن دوربین» را بزنید", 4000);
    }

    // ======================= قلاب‌های مدل/لنز روی بوم =======================
    /// <summary>مدل و لنز دوربین تازه‌اضافه‌شده (انتخاب‌شده در کارت «دوربین جدید») + زاویهٔ پیش‌فرض</summary>
    private void SimpleConfigureNewCamera(Camera cam)
    {
        var m = SimpleNewModel();
        double focal = m.VariFocal ? (_simpleNewFocal > 0 ? _simpleNewFocal : m.ZoomMin) : 0;
        ApplyModelToCamera(cam, m, focal);
        // کد دوربین تازه بر اساس برند مدل: داهوا → D-xx، هایک‌ویژن → H-xx
        cam.Code = Calc.NextCode(_p, (m.Brand ?? "").Contains("داهوا") ? "D" : "H");
        cam.Angle = SimpleDefaultAngle(cam);
    }

    private double SimpleDefaultAngle(Camera cam)
    {
        Pt? best = null;
        double bd = double.MaxValue;
        foreach (var z in _p.Zones)
        {
            if (z.Points == null || z.Points.Count < 3) continue;
            var q = Geo.Centroid(z.Points);
            double d = Geo.Dist(cam.X, cam.Y, q.X, q.Y);
            if (d > 1e-6 && d < bd) { bd = d; best = q; }
        }
        if (best != null) return Geo.Norm360(Math.Atan2(best.Y - cam.Y, best.X - cam.X) * Geo.Rad2Deg);
        var rack = Calc.RackOf(_p, cam);
        if (rack != null && Geo.Dist(cam.X, cam.Y, rack.X, rack.Y) > 1) return Geo.Norm360(Math.Atan2(rack.Y - cam.Y, rack.X - cam.X) * Geo.Rad2Deg);
        return 45;
    }

    /// <summary>آیا کشیدن دستگیره‌های FOV مجاز است؟ لنز ثابتِ دیتاشیت رسمی = قفل؛ لنز موتورایز و مدل‌های تقریبی = آزاد</summary>
    private bool SimpleFovEditable(Camera c)
    {
        var m = FindModelForCamera(c);
        if (m == null) return true;
        if (m.VariFocal) return true;
        if (m.Official) return false;
        return true;
    }

    /// <summary>اعمال FOV از دستگیره‌ها: لنز موتورایز → معادل فاصلهٔ کانونی واقعی (محدود به بازهٔ دیتاشیت)؛ لنز ثابت رسمی → بی‌تغییر</summary>
    private void SimpleApplyFov(Camera c, double fov)
    {
        var m = FindModelForCamera(c);
        if (m != null && m.VariFocal)
        {
            SetCameraZoom(c, m, m.FocalAtFov(fov));
            return;
        }
        if (m != null && m.Official) return;
        c.FocalMm = 0;
        c.Fov = Math.Clamp(fov, 15, 360);
        if (!CoverageEngine.IsFisheye(c))
        {
            double r = CoverageEngine.DoriDistance(c, PerceivePx);
            if (r > 0) c.RangeMeters = Math.Round(r, 1);
        }
    }

    // ======================= پوشش فقط همین دوربین (ناهمگام) =======================
    private void SimpleScheduleCoverage()
    {
        if (_designMode || !_simpleMode || _singleTimer == null) return;
        _singleTimer.Stop();
        _singleTimer.Start();
    }

    private async void RunSimpleCoverage()
    {
        _singleTimer.Stop();
        if (!_simpleMode) return;
        var cam = _canvas.SelectedCamera;
        _singleCts?.Cancel();
        if (cam == null || _p.Zones.Count == 0)
        {
            _singleCoverage = null;
            _singleCovCamId = cam?.Id;
            _singleCovVersion++;
            _canvas.Coverage = null;
            _canvas.Invalidate();
            UpdateSimpleCovLabels();
            UpdateSimpleStatus();
            return;
        }
        var cts = new CancellationTokenSource();
        _singleCts = cts;
        string id = cam.Id;
        // عکس فوری سبک: فقط همین دوربین فعال، بدون تصویر پلان
        string img = _p.PlanImageBase64;
        string snapStr;
        _p.PlanImageBase64 = "";
        try { snapStr = ProjectStore.Snapshot(_p); }
        finally { _p.PlanImageBase64 = img; }
        var snap = ProjectStore.RestoreSnapshot(snapStr, _p);
        snap.PlanImageBase64 = "";
        foreach (var k in snap.Cameras) k.Enabled = k.Id == id;
        try
        {
            UpdateSimpleStatus();
            var res = await Task.Run(() => CoverageEngine.ComputeZones(snap, cts.Token), cts.Token);
            if (cts.IsCancellationRequested || !ReferenceEquals(_singleCts, cts) || !_simpleMode) return;
            if (_canvas.SelectedCamera?.Id != id) return;
            _singleCoverage = res;
            _singleCovCamId = id;
            _singleCovVersion++;
            _canvas.Coverage = res;
            _canvas.Invalidate();
            UpdateSimpleCovLabels();
            UpdateSimpleStatus();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private void UpdateSimpleCovLabels()
    {
        if (_scCov == null) return;
        var cam = _canvas.SelectedCamera;
        string key = $"{cam?.Id}|{_singleCovVersion}|{(_singleCoverage == null ? 0 : 1)}";
        if (key == _covShownKey) return;
        _covShownKey = key;
        if (cam == null) return;

        var lines = new List<(string text, Color color, bool bold)>();
        if (_p.Zones.Count == 0)
        {
            lines.Add(("ناحیهٔ هدفی تعریف نشده — فقط مخروط دید دوربین روی پلان رسم می‌شود.", Theme.Muted, false));
        }
        else if (_singleCoverage == null || _singleCovCamId != cam.Id)
        {
            lines.Add(("در حال محاسبهٔ پوشش این دوربین…", Theme.Muted, false));
        }
        else
        {
            foreach (var z in _p.Zones)
            {
                var zc = _singleCoverage.Find(z.Id);
                if (zc == null || zc.Samples == 0) { lines.Add(($"• {z.Name}: —", Theme.Muted, true)); continue; }
                bool hasReq = zc.RequiredPx > 0;
                bool coneOk = zc.Percent >= 99.95;
                bool lvlOk = !hasReq || zc.MeetsPercent >= 99.95;
                bool ok = coneOk && lvlOk;
                bool required = z.Target100 || hasReq;
                string t = $"• {z.Name}: پوشش {Fa.Num(zc.Percent, "0.#")}٪";
                if (hasReq) t += $" · انطباق {zc.LevelName}: {Fa.Num(zc.MeetsPercent, "0.#")}٪";
                if (zc.Covered > 0 && !CoverageEngine.IsFisheye(cam)) t += $" · کمینه {Fa.Num(zc.WorstPx, "0")} px/m";
                t += ok ? "  ✓" : "  ⚠";
                lines.Add((t, ok ? Theme.Ok : (required ? Theme.Danger : Theme.Muted), true));
            }
        }

        _scCov.Clear();
        int textW = SimpleInner - 14;
        int total = 8;
        foreach (var (text, color, bold) in lines)
        {
            _scCov.SelectionColor = color;
            _scCov.SelectionFont = bold ? Theme.UiBold : Theme.UiFont;
            _scCov.AppendText(text + "\n");
            total += TextRenderer.MeasureText(text, bold ? Theme.UiBold : Theme.UiFont, new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 3;
        }
        _scCov.SelectionStart = 0;
        _scCov.Height = Math.Min(360, Math.Max(24, total + 6));
        FitSimpleCard(_scCamCard);
    }

    private void UpdateSimpleStatus()
    {
        if (!_simpleMode) return;
        var cam = _canvas.SelectedCamera;
        if (cam == null)
        {
            _stCoverage.Text = "دوربین را انتخاب کنید تا پوشش آن طبق لنز واقعی روی پلان نمایش داده شود";
            _stCoverage.ForeColor = Theme.StatusMuted;
            return;
        }
        if (_p.Zones.Count == 0)
        {
            _stCoverage.Text = "ناحیهٔ هدفی تعریف نشده";
            _stCoverage.ForeColor = Theme.StatusMuted;
            return;
        }
        if (_singleCoverage == null || _singleCovCamId != cam.Id)
        {
            _stCoverage.Text = $"در حال محاسبهٔ پوشش {cam.Code}...";
            _stCoverage.ForeColor = Theme.StatusMuted;
            return;
        }
        bool allOk = _singleCoverage.Zones.All(z =>
        {
            var zz = _p.Zones.FirstOrDefault(x => x.Id == z.ZoneId);
            if (zz == null) return true;
            return (!zz.Target100 || z.Percent >= 99.95) && (z.RequiredPx <= 0 || z.MeetsPercent >= 99.95);
        });
        _stCoverage.Text = $"پوشش {cam.Code} (FOV {Fa.Num(cam.Fov, "0.0")}°، برد {Fa.Num(cam.RangeMeters, "0.0")} م): {Fa.Num(_singleCoverage.TotalPercent, "0.#")}٪ از نواحی هدف · انطباق سطح {Fa.Num(_singleCoverage.TotalMeetsPercent, "0.#")}٪" + (allOk ? " ✓" : " ⚠");
        _stCoverage.ForeColor = allOk ? Theme.StatusOk : Theme.StatusDanger;
    }

    // ======================= ورود/خروج حالت ساده =======================
    private void ApplySimpleCanvasOptions()
    {
        var o = _canvas.Options;
        o.ShowCones = true;
        o.ShowDori = true;
        o.ShowCables = true;
        o.ShowZones = true;
        o.ShowWalls = true;
        o.ShowLabels = true;
        o.ShowBlind = false;
        var cam = _canvas.SelectedCamera;
        o.OnlyCameraId = cam?.Id ?? "__none__";
        o.HighlightCableCameraId = cam?.Id;
        _canvas.FovEditable = SimpleFovEditable;
        _canvas.ApplyFov = SimpleApplyFov;
        _canvas.ConfigureNewCamera = SimpleConfigureNewCamera;
        _canvas.SimplePick = true;
        _canvas.Coverage = cam != null && _singleCovCamId == cam.Id ? _singleCoverage : null;
    }

    private void ToggleSimpleMode(bool on)
    {
        if (_simpleMode == on || _designMode) return;
        _simpleMode = on;
        _toastTimer?.Stop();
        if (on)
        {
            _singleTimer.Stop();
            _singleCts?.Cancel();
            _singleCoverage = null;
            _singleCovCamId = null;
            _singleCovVersion++;
            _canvas.CancelDraft();
            _canvas.Mode = CanvasMode.Select;

            _leftHost.Visible = false;
            _rightTabs.Visible = false;
            _simplePanel.Visible = true;
            _content.ColumnStyles[0].Width = SimpleRightWidth;
            _content.ColumnStyles[2].Width = 0;
            _tool.Visible = false;
            _simpleBar.Visible = true;
            _tbSimple.Checked = true;
            _coverage = null;
            _covCts?.Cancel();

            ApplySimpleCanvasOptions();
            FillSimpleModelCombo();
            UpdateSimplePanel();
            UpdateSimpleLists();
            SimpleOnModeChanged();
            UpdateStatus();
            SyncModeButtons();
            _stHint.Text = SimpleHintFor(CanvasMode.Select);
            _canvas.Invalidate();
            ShowSimpleToast("حالت ساده فعال شد — گام ۱: «۱) افزودن رک» را بزنید و روی محل رک کلیک کنید", 4500);
            SimpleScheduleCoverage();
        }
        else
        {
            _singleTimer.Stop();
            _singleCts?.Cancel();
            if (_toast != null) _toast.Visible = false;
            _canvas.FovEditable = null;
            _canvas.ApplyFov = null;
            _canvas.ConfigureNewCamera = null;
            _canvas.SimplePick = false;
            var o = _canvas.Options;
            o.OnlyCameraId = null;
            o.HighlightCableCameraId = null;
            o.LockFov = false;
            o.ShowCones = _tbCones.Checked;
            o.ShowDori = _tbDori.Checked;
            o.ShowCables = _tbCables.Checked;
            o.ShowZones = _tbZones.Checked;
            o.ShowWalls = _tbWalls.Checked;
            o.ShowLabels = _tbLabels.Checked;
            o.ShowBlind = _tbBlind.Checked;

            _simplePanel.Visible = false;
            _rightTabs.Visible = true;
            _leftHost.Visible = true;
            _content.ColumnStyles[0].Width = 384;
            _content.ColumnStyles[2].Width = 306;
            _tool.Visible = true;
            _simpleBar.Visible = false;
            _tbSimple.Checked = false;

            _singleCoverage = null;
            _singleCovCamId = null;
            _singleCovVersion++;
            _canvas.Coverage = null;
            _coverage = null;
            BuildInspector();
            RefreshLists();
            _summary = Calc.Build(_p, null);
            UpdateSummaryPanel();
            UpdateStatus();
            ScheduleCoverage();
            _canvas.Invalidate();
        }
        _canvas.Focus();
    }

    // ======================= قلاب‌های آزمایش/خودآزمایی =======================
    /// <summary>فقط برای بررسی ظاهری/خودکار: ورود به حالت ساده و انتخاب یک دوربین وارِفوکال</summary>
    public void DebugOpenSimpleMode()
    {
        ToggleSimpleMode(true);
        var cam = _p.Cameras.FirstOrDefault(c => c.Model.Contains("3849")) ?? _p.Cameras.FirstOrDefault();
        if (cam != null) _canvas.SelectById(cam.Id);
    }

    /// <summary>فقط برای بررسی ظاهری: حالت «۲) افزودن دوربین» (کارت دوربین جدید)</summary>
    public void DebugSimpleAddMode() => SetMode(CanvasMode.AddCamera);

    /// <summary>فقط برای بررسی ظاهری: انتخاب رک (کارت رک + فهرست‌ها) و اسکرول پنل تا پایین</summary>
    public void DebugSimpleSelectRack()
    {
        SetMode(CanvasMode.Select);
        if (_p.Racks.Count > 0) _canvas.SelectById(_p.Racks[0].Id);
        _simplePanel.AutoScrollPosition = new Point(0, _spFlow.Height);
    }

    /// <summary>فقط برای خودآزمایی: شبیه‌سازی افزودن رک روی پلان و سپس افزودن دوربین وارِفوکال داهوا 3849 با زوم ۶ mm</summary>
    public void DebugSimpleSimAdd()
    {
        SetMode(CanvasMode.AddRack);
        _canvas.DebugClickPlan(3150, 3800);
        SetMode(CanvasMode.AddCamera);
        int idx = ModelLibrary.All.ToList().FindIndex(m => m.Model.Contains("3849"));
        if (idx >= 0) _cmbNewModel.SelectedIndex = idx;
        _trkNewFocal.Value = 60; // 6.0 mm
        _canvas.DebugClickPlan(2500, 3950);
    }

    /// <summary>فقط برای خودآزمایی: برداشتن رک از دوربین انتخاب‌شده از طریق کمبوی «رک متصل»</summary>
    public void DebugSimpleSimUnassignRack() => _scRack.SelectedIndex = 0;

    /// <summary>فقط برای خودآزمایی: تغییر مدل دوربین انتخاب‌شده به اولین مدل کتابخانه (لنز ثابت رسمی)</summary>
    public void DebugSimpleSimFixedModel() => _scModel.SelectedIndex = 1;

    public void DebugUndo() => Undo();

    /// <summary>فقط برای خودآزمایی: بررسی نتایج هر مرحله از شبیه‌سازی حالت ساده</summary>
    public string SimpleSimCheck(string stage)
    {
        var sb = new StringBuilder();
        void Chk(string name, bool ok, string detail = "") => sb.AppendLine($"[sim] {stage}: {(ok ? "PASS" : "FA" + "IL")} {name}{(detail.Length > 0 ? " — " + detail : "")}");
        var cam = _canvas.SelectedCamera;
        var lastRack = _p.Racks.Count > 0 ? _p.Racks[^1] : null;
        switch (stage)
        {
            case "add":
                Chk("new rack added (R3)", _p.Racks.Count == 3 && lastRack?.Name == "R3", $"racks={_p.Racks.Count} last={lastRack?.Name}");
                int dCount = _p.Cameras.Count(c => c.Code.StartsWith("D-"));
                string want = $"D-{dCount:00}";
                Chk($"new camera added (code {want} for Dahua, total {_p.Cameras.Count})", cam != null && cam.Code == want && _p.Cameras.Count(c => c.Code == want) == 1 && _p.Cameras.Select(c => c.Code).Distinct().Count() == _p.Cameras.Count, $"cams={_p.Cameras.Count} sel={cam?.Code}");
                if (cam != null)
                {
                    Chk("model = Dahua 3849", cam.Model == "IPC-HDBW3849R-ZAS-IL", cam.Model);
                    Chk("zoom 6.0 mm", Math.Abs(cam.FocalMm - 6.0) < 1e-6, $"focal={cam.FocalMm:0.0}");
                    Chk("FOV ≈ 68.3° (physical lens)", Math.Abs(cam.Fov - 68.3) < 0.05, $"fov={cam.Fov:0.0}");
                    Chk("Perceive range ≈ 22.6 m", Math.Abs(cam.RangeMeters - 22.6) < 0.05, $"range={cam.RangeMeters:0.0}");
                    Chk("attached to nearest (new) rack", cam.RackId == lastRack?.Id, $"rack={Calc.RackOf(_p, cam)?.Name}");
                    var rk = Calc.RackOf(_p, cam);
                    double cable = rk != null ? Calc.CableMeters(_p, cam, rk) : 0;
                    double direct = rk != null ? Geo.Dist(cam.X, cam.Y, rk.X, rk.Y) * _p.MetersPerPixel : 0;
                    Chk("cable ≈ direct×1.3+5", rk != null && Math.Abs(cable - (direct * _p.Settings.RoutingFactor + _p.Settings.SlackMeters)) < 1e-6, $"cable={cable:0.00} m (direct {direct:0.00} m)");
                    Chk("cable text shown in card", _scCable.Visible && _scCable.Text.StartsWith("≈") && _scCable.Text.Contains("متر"), _scCable.Text);
                    Chk("solo coverage computed for new cam", _singleCoverage != null && _singleCovCamId == cam.Id, _singleCoverage != null ? $"total={_singleCoverage.TotalPercent:0.0}% meets={_singleCoverage.TotalMeetsPercent:0.0}%" : "pending");
                    Chk("only this camera drawn on map", _canvas.Options.OnlyCameraId == cam.Id && ReferenceEquals(_canvas.Coverage, _singleCoverage), $"only={_canvas.Options.OnlyCameraId}");
                    Chk("card layout: cam card shown, new card hidden", _scCamCard.Visible && !_cardNew.Visible, $"camCard={_scCamCard.Visible}/{_scCamCard.Height} newCard={_cardNew.Visible} lists={_cardLists.Height}");
                    Chk("model combo reflects camera model", _scModel.SelectedIndex == ModelLibrary.All.ToList().FindIndex(m => m.Model == cam.Model && m.VariFocal) + 1, $"idx={_scModel.SelectedIndex} '{_scModel.Text}'");
                    Chk("zoom slider reflects 6.0 mm", _scFocal.Value == 60 && _scFocal.Visible, $"value={_scFocal.Value} text='{_scFocalOut.Text}'");
                    Chk("lists include new camera + rack", _lstCams.Items.Cast<object>().Any(o => o.ToString()!.Contains(cam!.Code)) && _lstRacks.Items.Cast<object>().Any(o => o.ToString()!.Contains("R3")), $"{_lblListSum.Text}");
                }
                break;
            case "unassign":
                Chk("camera still selected", cam != null, $"sel={cam?.Code}");
                if (cam != null)
                {
                    Chk("rack removed from camera", string.IsNullOrEmpty(cam.RackId), $"rackId='{cam.RackId}'");
                    Chk("cable text = no rack", _scCable.Text.StartsWith("بدون رک"), _scCable.Text);
                    Chk("cable box warning color", _scCable.BackColor == Theme.WarnBg, "");
                }
                break;
            case "undo":
                Chk("undo restored camera + rack", cam != null && cam.RackId == lastRack?.Id && _p.Racks.Count == 3, $"sel={cam?.Code} rack={(cam != null ? Calc.RackOf(_p, cam)?.Name : "—")} racks={_p.Racks.Count}");
                Chk("cable text back", _scCable.Visible && _scCable.Text.StartsWith("≈"), _scCable.Visible ? _scCable.Text : "(card hidden)");
                Chk("selection kept after undo", cam != null && _scCamCard.Visible, $"sel={cam?.Code}");
                break;
            case "fixed":
                if (cam != null)
                {
                    Chk("model = Hikvision 1347 2.8 mm (fixed)", cam.Model == "DS-2CD1347G3-LIU" && cam.Lens.Contains("2.8 mm"), cam.Model + " | " + cam.Lens);
                    Chk("FOV = 95.7° (datasheet)", Math.Abs(cam.Fov - 95.7) < 1e-6, $"fov={cam.Fov}");
                    Chk("focal cleared", cam.FocalMm == 0, $"focal={cam.FocalMm}");
                    Chk("Perceive ≈ 9.3 m", Math.Abs(cam.RangeMeters - 9.3) < 0.05, $"range={cam.RangeMeters}");
                    Chk("focal slider hidden", !_scFocal.Visible, $"visible={_scFocal.Visible}");
                    Chk("FOV handles locked (fixed lens)", !SimpleFovEditable(cam) && _canvas.Options.LockFov, $"lockFov={_canvas.Options.LockFov}");
                    Chk("solo coverage recomputed with new lens", _singleCoverage != null && _singleCovCamId == cam.Id, _singleCoverage != null ? $"total={_singleCoverage.TotalPercent:0.0}%" : "pending");
                }
                break;
        }
        return sb.ToString();
    }

    public string SimpleDebugInfo()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[simple] mode={_simpleMode} canvasMode={_canvas.Mode} selKind={_canvas.SelectedKind} selId={_canvas.SelectedId} only={_canvas.Options.OnlyCameraId} lockFov={_canvas.Options.LockFov}");
        sb.AppendLine($"[simple] layout panel={_simplePanel.ClientSize} flow={_spFlow.Height} newCard={_cardNew.Visible}/{_cardNew.Height} camCard={_scCamCard.Visible}/{_scCamCard.Height} rackCard={_scRackCard.Visible}/{_scRackCard.Height} lists={_cardLists.Height} scrollY={_simplePanel.AutoScrollPosition.Y}");
        if (_scCov != null && _scCov.Visible) sb.AppendLine($"[simple] covText={_scCov.Text.Replace("\r", "").Replace("\n", " | ")}");
        if (_scRackInfo != null && _scRackInfo.Visible) sb.AppendLine($"[simple] rackInfo={_scRackInfo.Text.Replace("\n", " | ")}");
        var cam = _canvas.SelectedCamera;
        if (cam != null)
        {
            var rk = Calc.RackOf(_p, cam);
            sb.AppendLine($"[simple] cam {cam.Code} model={cam.Model} lens={cam.Lens} focal={cam.FocalMm:0.0} fov={cam.Fov:0.0} range={cam.RangeMeters:0.0} angle={cam.Angle:0.0} rack={rk?.Name} cable={(rk != null ? Calc.CableMeters(_p, cam, rk) : 0):0.00}");
            sb.AppendLine(_singleCoverage != null && _singleCovCamId == cam.Id
                ? $"[simple] soloCoverage total={_singleCoverage.TotalPercent:0.0}% meets={_singleCoverage.TotalMeetsPercent:0.0}%"
                : "[simple] soloCoverage pending");
            foreach (var zc in _singleCoverage?.Zones ?? new List<ZoneCoverage>())
                sb.AppendLine($"[simple] zone {zc.ZoneName}: pct={zc.Percent:0.0} meets={zc.MeetsPercent:0.0} worst={zc.WorstPx:0.0}");
        }
        sb.AppendLine($"[simple] newModel={SimpleNewModel().Model} lens={SimpleNewModel().Lens} newFocal={_simpleNewFocal:0.0} spec={_lblNewSpec?.Text?.Replace("\n", " | ")}");
        if (_scSpec != null && _scSpec.Visible) sb.AppendLine($"[simple] cardSpec={_scSpec.Text.Replace("\n", " | ")}");
        if (_scCable != null && _scCable.Visible) sb.AppendLine($"[simple] cardCable={_scCable.Text}");
        sb.AppendLine($"[simple] lists racks=[{string.Join(" | ", _lstRacks.Items.Cast<object>())}] cams={_lstCams.Items.Count} sum={_lblListSum?.Text}");
        return sb.ToString();
    }
}
