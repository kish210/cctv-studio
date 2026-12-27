using System.Diagnostics;
using CctvStudio.Models;
using CctvStudio.Services;

namespace CctvStudio.Forms;

public sealed partial class MainForm : Form
{
    private CctvProject _p = new();
    private Bitmap? _plan;
    private string? _projectPath;
    private bool _dirty;
    private bool _suppress;

    private PlanCanvas _canvas = null!;
    private MenuStrip _menu = null!;
    private ToolStrip _tool = null!;
    private StatusStrip _status = null!;
    private ToolStripStatusLabel _stHint = null!, _stCoverage = null!, _stCursor = null!, _stZoom = null!, _stCount = null!;
    private ToolStripButton _tbSelect = null!, _tbCam = null!, _tbRack = null!, _tbZone = null!, _tbWall = null!, _tbObstacle = null!;
    private ToolStripButton _tbCones = null!, _tbDori = null!, _tbCables = null!, _tbZones = null!, _tbBlind = null!, _tbLabels = null!, _tbWalls = null!;
    private TabControl _rightTabs = null!;
    private Panel _inspector = null!;
    private Label _summaryHeader = null!;
    private RichTextBox _summaryBox = null!;
    private DataGridView _zoneGrid = null!;
    private DataGridView _camGrid = null!, _rackGrid = null!;
    private System.Windows.Forms.Timer _covTimer = null!, _uiTimer = null!;
    private CancellationTokenSource? _covCts;
    private CoverageResult? _coverage;
    private ProjectSummary _summary = new();
    private readonly Stack<string> _undo = new();
    private readonly Stack<string> _redo = new();
    private string _editTag = "";
    private DateTime _editTime = DateTime.MinValue;
    private bool _designMode = true; // اجازهٔ ساخت بازرس پس از ساخته‌شدن فرم
    private bool _autoSample;

    public MainForm(string? openPath = null, bool autoSample = true)
    {
        _autoSample = autoSample;
        Text = Brand.Name + " — " + Brand.Tagline;
        Font = Theme.UiFont;
        BackColor = Theme.Bg;
        ForeColor = Theme.Ink;
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1560, 960);
        MinimumSize = new Size(1100, 680);
        WindowState = FormWindowState.Maximized;
        Icon = Theme.AppIcon;

        BuildUi();
        BuildMenu();
        BuildToolbar();
        BuildStatus();
        BuildSimpleChrome();

        _covTimer = new System.Windows.Forms.Timer { Interval = 260 };
        _covTimer.Tick += (_, _) => RunCoverage();
        _uiTimer = new System.Windows.Forms.Timer { Interval = 300 };
        _uiTimer.Tick += (_, _) => UpdateLiveStatus();
        _uiTimer.Start();
        _designMode = false;

        Load += (_, _) =>
        {
            if (openPath != null && File.Exists(openPath))
            {
                try { LoadProjectFile(openPath); } catch (Exception ex) { ShowError("خطا در باز کردن پروژه", ex); LoadStartup(); }
            }
            else LoadStartup();
        };
        FormClosing += OnFormClosing;
    }

    // ======================= ساخت رابط =======================
    private void BuildUi()
    {
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(6),
            RightToLeft = RightToLeft.Yes
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 384));   // راست: بازرس
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));    // وسط: بوم
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 306));   // چپ: فهرست‌ها
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        content.Controls.Add(BuildRightPanel(), 0, 0);
        content.Controls.Add(BuildCanvasHost(), 1, 0);
        content.Controls.Add(BuildLeftPanel(), 2, 0);

        _content = content;
        Controls.Add(content);
    }

    private Control BuildCanvasHost()
    {
        var host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.CanvasBg, Margin = new Padding(4, 0, 4, 0) };
        _canvasHost = host;
        _canvas = new PlanCanvas { Dock = DockStyle.Fill };
        _canvas.Options = new RenderOptions { ShowCones = true, ShowCables = true, ShowZones = true, ShowWalls = true, ShowLabels = true, ShowBlind = false, ShowDori = false };
        _canvas.SelectionChanged += OnCanvasSelectionChanged;
        _canvas.Changed += OnProjectChanged;
        _canvas.BeforeEdit += PushUndo;
        _canvas.Hint += h => { _stHint.Text = _simpleMode ? SimpleHintFor(_canvas.Mode) : h; SyncModeButtons(); };
        _canvas.MousePlanMoved += pt => { _lastPlanPt = pt; _hasLastPlanPt = true; };
        _canvas.CameraAdded += OnSimpleCameraAdded;
        _canvas.RackAdded += OnSimpleRackAdded;
        host.Controls.Add(_canvas);
        host.Controls.Add(CreateSimpleToast());   // پیام شناور حالت ساده (روی بوم، پایین‌وسط)
        _canvas.Resize += (_, _) => { if (_toast != null && _toast.Visible) PositionSimpleToast(); };
        return host;
    }

    private Pt _lastPlanPt;
    private bool _hasLastPlanPt;

    private Control BuildRightPanel()
    {
        _rightTabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.UiBold, Padding = new Point(14, 5) };

        // --- تب بازرس ---
        _inspector = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Panel, Padding = new Padding(0) };
        var pageInsp = new TabPage("بازرس") { BackColor = Theme.Panel, Padding = new Padding(0) };
        pageInsp.Controls.Add(_inspector);
        _rightTabs.TabPages.Add(pageInsp);

        // --- تب خلاصه و پوشش ---
        var pageSum = new TabPage("خلاصه و پوشش") { BackColor = Theme.Panel, Padding = new Padding(6) };
        var lay = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        lay.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        lay.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        lay.RowStyles.Add(new RowStyle(SizeType.Absolute, 205));
        lay.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        lay.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _summaryHeader = Theme.Label("پوشش نواحی هدف", bold: true);
        lay.Controls.Add(_summaryHeader, 0, 0);

        _zoneGrid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        Theme.StyleGrid(_zoneGrid);
        _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ناحیه", Name = "Name", FillWeight = 96 });
        _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "سطح", Name = "Level", FillWeight = 62 });
        _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "پوشش", Name = "Pct", FillWeight = 46 });
        _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "انطباق", Name = "Meets", FillWeight = 46 });
        _zoneGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "وضعیت", Name = "State", FillWeight = 62 });
        _zoneGrid.SelectionChanged += (_, _) => { if (!_suppress && _zoneGrid.CurrentRow?.Tag is string zid) _canvas.SelectById(zid); };
        lay.Controls.Add(_zoneGrid, 0, 1);

        var lbl2 = Theme.Label("خلاصهٔ شبکه، رک‌ها و هشدارها", bold: true);
        lbl2.Margin = new Padding(3, 10, 3, 2);
        lay.Controls.Add(lbl2, 0, 2);

        _summaryBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Ink,
            Font = Theme.UiFont,
            RightToLeft = RightToLeft.Yes,
            DetectUrls = false,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            Margin = new Padding(0, 4, 0, 0)
        };
        lay.Controls.Add(_summaryBox, 0, 3);
        pageSum.Controls.Add(lay);
        _rightTabs.TabPages.Add(pageSum);
        Theme.StyleTabs(_rightTabs);

        _rightTabs.SelectedIndexChanged += (_, _) => { if (_rightTabs.SelectedIndex == 1) UpdateSummaryPanel(); };

        _rightHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        _simplePanel = BuildSimplePanel();
        _simplePanel.Visible = false;
        _rightHost.Controls.Add(_rightTabs);
        _rightHost.Controls.Add(_simplePanel);
        return _rightHost;
    }

    private Control BuildLeftPanel()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.UiBold, Padding = new Point(12, 5) };

        var p1 = new TabPage("دوربین‌ها") { BackColor = Theme.Panel, Padding = new Padding(2) };
        _camGrid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        Theme.StyleGrid(_camGrid);
        _camGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "کد", Name = "Code", DataPropertyName = "Code", FillWeight = 52 });
        _camGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "محل نصب", Name = "Name", DataPropertyName = "Name", FillWeight = 150 });
        _camGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "رک", Name = "Rack", DataPropertyName = "Rack", FillWeight = 38 });
        _camGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "کابل", Name = "Cable", DataPropertyName = "Cable", FillWeight = 58 });
        _camGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _camGrid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _camGrid.SelectionChanged += (_, _) =>
        {
            if (_suppress) return;
            if (_camGrid.CurrentRow?.Tag is string id && _canvas.SelectedId != id) _canvas.SelectById(id);
        };
        p1.Controls.Add(_camGrid);
        tabs.TabPages.Add(p1);

        var p2 = new TabPage("رک‌ها") { BackColor = Theme.Panel, Padding = new Padding(2) };
        _rackGrid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        Theme.StyleGrid(_rackGrid);
        _rackGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "رک", Name = "RName", DataPropertyName = "RName", FillWeight = 42 });
        _rackGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "دوربین", Name = "Cams", DataPropertyName = "Cams", FillWeight = 52 });
        _rackGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PoE (وات)", Name = "Poe", DataPropertyName = "Poe", FillWeight = 96 });
        _rackGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "وضعیت", Name = "State", DataPropertyName = "State", FillWeight = 66 });
        _rackGrid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _rackGrid.SelectionChanged += (_, _) =>
        {
            if (_suppress) return;
            if (_rackGrid.CurrentRow?.Tag is string id && _canvas.SelectedId != id) _canvas.SelectById(id);
        };
        p2.Controls.Add(_rackGrid);
        tabs.TabPages.Add(p2);

        Theme.StyleTabs(tabs);
        _leftHost = new Panel { Dock = DockStyle.Fill };
        _leftHost.Controls.Add(tabs);
        return _leftHost;
    }

    private ToolStripMenuItem Item(string text, EventHandler onClick, Keys shortcut = Keys.None)
    {
        var it = new ToolStripMenuItem(text) { Font = Theme.UiFont, ShortcutKeys = shortcut, ShowShortcutKeys = shortcut != Keys.None };
        it.Click += onClick;
        return it;
    }

    private void BuildMenu()
    {
        _menu = new MenuStrip
        {
            RightToLeft = RightToLeft.Yes,
            Font = Theme.UiFont,
            BackColor = Theme.Navy,
            ForeColor = Color.White,
            Padding = new Padding(8, 4, 8, 4),
            UseWaitCursor = false,
            Renderer = new BrandMenuRenderer()
        };

        var file = new ToolStripMenuItem("پرونده") { Font = Theme.UiFont };
        file.DropDownItems.Add(Item("پروژهٔ جدید", (_, _) => NewProject(), Keys.Control | Keys.N));
        file.DropDownItems.Add(Item("باز کردن پروژه...", (_, _) => OpenProject(), Keys.Control | Keys.O));
        file.DropDownItems.Add(Item("ذخیره", (_, _) => SaveProject(false), Keys.Control | Keys.S));
        file.DropDownItems.Add(Item("ذخیره با نام...", (_, _) => SaveProject(true)));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("بارگذاری پلان (تصویر یا PDF)...", (_, _) => ImportPlan()));
        file.DropDownItems.Add(Item("بارگذاری پروژهٔ نمونه (کار شما)", (_, _) => LoadSample(true)));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("خروجی (PDF / PNG / JPG)...", (_, _) => Export(), Keys.Control | Keys.E));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("خروج", (_, _) => Close()));

        var edit = new ToolStripMenuItem("ویرایش") { Font = Theme.UiFont };
        edit.DropDownItems.Add(Item("واگرد", (_, _) => Undo(), Keys.Control | Keys.Z));
        edit.DropDownItems.Add(Item("ازنو", (_, _) => Redo(), Keys.Control | Keys.Y));
        edit.DropDownItems.Add(new ToolStripSeparator());
        edit.DropDownItems.Add(Item("کپی از دوربین انتخاب‌شده", (_, _) => DuplicateSelected()));
        edit.DropDownItems.Add(Item("حذف مورد انتخاب‌شده", (_, _) => DeleteSelected(), Keys.None));
        edit.DropDownItems.Add(new ToolStripSeparator());
        edit.DropDownItems.Add(Item("چرخش ‎+۱۵°", (_, _) => { _canvas.RotateSelected(15); BuildInspector(); }));
        edit.DropDownItems.Add(Item("چرخش ‎−۱۵°", (_, _) => { _canvas.RotateSelected(-15); BuildInspector(); }));

        var view = new ToolStripMenuItem("نمایش") { Font = Theme.UiFont };
        view.DropDownItems.Add(Item("بزرگ‌نمایی +", (_, _) => _canvas.ZoomStep(1.25f)));
        view.DropDownItems.Add(Item("بزرگ‌نمایی −", (_, _) => _canvas.ZoomStep(0.8f)));
        view.DropDownItems.Add(Item("تناسب با پنجره", (_, _) => { _canvas.Fit(); _canvas.Invalidate(); }));
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(Item("حذف/برگرداندن همهٔ لایه‌ها", (_, _) => ToggleAllLayers()));
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(Item("✨ حالت ساده (استودیوی ساده)", (_, _) => ToggleSimpleMode(true)));

        var help = new ToolStripMenuItem("راهنما") { Font = Theme.UiFont };
        help.DropDownItems.Add(Item("راهنمای سریع کار با برنامه", (_, _) => ShowHelp()));

        _menu.Items.Add(file); _menu.Items.Add(edit); _menu.Items.Add(view); _menu.Items.Add(help);

        // برند در انتهای خالی منو (سمت چپ در چیدمان راست‌به‌چپ)
        var brandName = new ToolStripLabel(Brand.Name)
        {
            Image = Brand.MarkBitmap(24),
            ImageAlign = ContentAlignment.MiddleCenter,
            Font = Theme.BrandFont,
            ForeColor = Color.White,
            Alignment = ToolStripItemAlignment.Right,
            Margin = new Padding(0, 0, 4, 0),
            Padding = new Padding(0, 1, 0, 1),
            ToolTipText = Brand.Tagline
        };
        var brandTag = new ToolStripLabel(Brand.TaglineEn)
        {
            Font = Theme.BrandSmall,
            ForeColor = Theme.StatusMuted,
            Alignment = ToolStripItemAlignment.Right,
            Margin = new Padding(0, 0, 6, 0),
            Padding = new Padding(0, 5, 0, 0)
        };
        _menu.Items.Add(brandTag);
        _menu.Items.Add(brandName);
    }

    private ToolStripButton Tb(string text, string tip, EventHandler onClick, bool check = false, bool initial = false)
    {
        var b = new ToolStripButton(text)
        {
            ToolTipText = tip,
            Font = Theme.UiFont,
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            CheckOnClick = false,
            AutoSize = true,
            Padding = new Padding(4, 2, 4, 3),
            Checked = initial,
            ForeColor = Theme.Ink
        };
        b.Click += onClick;
        return b;
    }

    private void BuildToolbar()
    {
        _tool = new ToolStrip
        {
            RightToLeft = RightToLeft.Yes,
            Font = Theme.UiFont,
            GripStyle = ToolStripGripStyle.Hidden,
            BackColor = Color.White,
            Padding = new Padding(6, 5, 6, 5),
            Renderer = new BrandToolStripRenderer(Color.White, Theme.Border, Theme.Border),
            ImageScalingSize = new Size(16, 16)
        };

        _tbSelect = Tb("◉ انتخاب", "حالت انتخاب و جابه‌جایی (Esc)", (_, _) => SetMode(CanvasMode.Select), true, true);
        _tbCam = Tb("＋ دوربین", "روی پلان کلیک کنید تا دوربین اضافه شود", (_, _) => SetMode(CanvasMode.AddCamera), true);
        _tbRack = Tb("▣ رک", "روی پلان کلیک کنید تا رک اضافه شود", (_, _) => SetMode(CanvasMode.AddRack), true);
        _tbZone = Tb("⬠ ناحیه", "گوشه‌های ناحیهٔ هدف پوشش را کلیک کنید", (_, _) => SetMode(CanvasMode.DrawZone), true);
        _tbWall = Tb("〰 دیوار / مانع", "کشیدن پاره‌خط برای انسداد دید دوربین‌ها (پارتیشن، تیغه، دیوار)", (_, _) => SetMode(CanvasMode.DrawWall), true);
        _tbObstacle = Tb("▦ افزودن مانع", "کلیک و کشیدن برای رسم مستطیل مانع (ستون، میز، کنسول) — دید دوربین پشت آن قطع و نقطهٔ کور محاسبه می‌شود. کلیک ساده = ستون ۰٫۸×۰٫۸ متر", (_, _) => SetMode(CanvasMode.AddObstacle), true);
        _tool.Items.AddRange(new ToolStripItem[] { _tbSelect, _tbCam, _tbRack, _tbZone, _tbWall, _tbObstacle });
        _tool.Items.Add(new ToolStripSeparator());

        var tbOpen = Tb("📂 پلان", "بارگذاری فایل پلان (تصویر JPG/PNG یا PDF)", (_, _) => ImportPlan());
        var tbSample = Tb("★ نمونه", "باز کردن نمونهٔ کار شما (کافی‌شاپ با ۱۸ دوربین و ۲ رک)", (_, _) => LoadSample(true));
        _tool.Items.Add(tbOpen); _tool.Items.Add(tbSample);
        _tool.Items.Add(new ToolStripSeparator());

        _tbCones = Tb("پوشش", "پوشش (FOV) — نمایش مخروط دید دوربین‌ها", (_, _) => { _canvas.Options.ShowCones = _tbCones.Checked; _canvas.Invalidate(); }, true, true);
        _tbDori = Tb("DORI", "نمایش نوارهای DORI: شناسایی / تشخیص هویت / مشاهده / کشف", (_, _) => { _canvas.Options.ShowDori = _tbDori.Checked; _canvas.Invalidate(); }, true, false);
        _tbCables = Tb("کابل", "نمایش مسیر کابل Cat6 از دوربین تا رک", (_, _) => { _canvas.Options.ShowCables = _tbCables.Checked; _canvas.Invalidate(); }, true, true);
        _tbZones = Tb("نواحی", "نمایش نواحی هدف پوشش و درصد پوشش هر ناحیه", (_, _) => { _canvas.Options.ShowZones = _tbZones.Checked; _canvas.Invalidate(); }, true, true);
        _tbBlind = Tb("نقاط کور", "نمایش نقاط بدون پوشش در نواحی هدف (قرمز)", (_, _) => { _canvas.Options.ShowBlind = _tbBlind.Checked; _canvas.Invalidate(); }, true, false);
        _tbLabels = Tb("برچسب‌ها", "نمایش کد دوربین‌ها و نام رک‌ها", (_, _) => { _canvas.Options.ShowLabels = _tbLabels.Checked; _canvas.Invalidate(); }, true, true);
        _tbWalls = Tb("دیوارها", "نمایش دیوارها/موانع", (_, _) => { _canvas.Options.ShowWalls = _tbWalls.Checked; _canvas.Invalidate(); }, true, true);
        _tool.Items.AddRange(new ToolStripItem[] { _tbCones, _tbDori, _tbCables, _tbZones, _tbBlind, _tbLabels, _tbWalls });
        _tool.Items.Add(new ToolStripSeparator());

        _tool.Items.Add(Tb("−", "کوچک‌نمایی", (_, _) => _canvas.ZoomStep(0.8f)));
        _tool.Items.Add(Tb("＋", "بزرگ‌نمایی", (_, _) => _canvas.ZoomStep(1.25f)));
        _tool.Items.Add(Tb("تناسب", "تناسب پلان با پنجره", (_, _) => { _canvas.Fit(); _canvas.Invalidate(); }));
        _tool.Items.Add(new ToolStripSeparator());
        _tool.Items.Add(Tb("↶ واگرد", "واگرد آخرین تغییر (Ctrl+Z)", (_, _) => Undo()));
        _tool.Items.Add(Tb("↷ ازنو", "ازنوی تغییر واگردشده (Ctrl+Y)", (_, _) => Redo()));
        _tool.Items.Add(new ToolStripSeparator());

        var tbSave = Tb("💾 ذخیره", "ذخیرهٔ پروژه (Ctrl+S)", (_, _) => SaveProject(false));
        var tbExport = Tb("⤓ خروجی PDF", "ساخت خروجی: پلان + جدول دوربین‌ها + مشخصات رک‌ها (Ctrl+E)", (_, _) => Export());
        tbExport.Font = Theme.UiBold;
        tbExport.Tag = "primary";
        tbExport.ForeColor = Color.White;
        tbExport.Padding = new Padding(12, 2, 12, 3);
        _tool.Items.Add(tbSave); _tool.Items.Add(tbExport);
        _tool.Items.Add(new ToolStripSeparator());
        _tbSimple = Tb("✨ حالت ساده", "استودیوی ساده: افزودن رک و دوربین روی پلان، محاسبهٔ خودکار طول کابل و نمایش پوشش دوربین انتخاب‌شده طبق مشخصات واقعی لنز", (_, _) => ToggleSimpleMode(!_simpleMode), true);
        _tbSimple.Font = Theme.UiBold;
        _tool.Items.Add(_tbSimple);
    }

    private void BuildStatus()
    {
        _status = new StatusStrip
        {
            RightToLeft = RightToLeft.Yes,
            Font = Theme.UiFont,
            BackColor = Theme.Navy,
            ForeColor = Theme.StatusText,
            SizingGrip = false,
            Padding = new Padding(8, 2, 8, 3),
            Renderer = new BrandStatusRenderer()
        };
        _stHint = new ToolStripStatusLabel("") { Spring = true, TextAlign = ContentAlignment.MiddleRight, ForeColor = Theme.StatusMuted, BorderSides = ToolStripStatusLabelBorderSides.None };
        _stCount = new ToolStripStatusLabel("") { ForeColor = Color.White, Font = Theme.UiBold };
        _stCoverage = new ToolStripStatusLabel("") { ForeColor = Theme.StatusOk };
        _stCursor = new ToolStripStatusLabel("") { ForeColor = Theme.StatusMuted };
        _stZoom = new ToolStripStatusLabel("") { ForeColor = Theme.StatusMuted };
        _status.Items.AddRange(new ToolStripItem[] { _stHint, _stCount, _stCoverage, _stCursor, _stZoom });
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // ترتیب داک‌کردن: محتوا در Fill، سپس نوار وضعیت پایین، نوار ابزار و منو در بالا
        var content = Controls[0];
        Controls.Clear();
        Controls.Add(content);
        Controls.Add(_status);
        Controls.Add(_tool);
        Controls.Add(_simpleBar);
        Controls.Add(_menu);
        MainMenuStrip = _menu;
    }
}
