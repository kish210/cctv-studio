using System.Drawing.Drawing2D;
using CctvStudio.Models;
using CctvStudio.Services;

namespace CctvStudio.Forms;

public enum CanvasMode { Select, AddCamera, AddRack, DrawZone, DrawWall, AddObstacle }

/// <summary>بوم تعاملی پلان: نمایش لایه‌ها، زوم/جابه‌جایی و ویرایش مستقیم دوربین‌ها، رک‌ها، نواحی و دیوارها.</summary>
public sealed class PlanCanvas : Control
{
    private CctvProject? _p;
    private Bitmap? _plan;
    private float _zoom = 1f, _offX, _offY;
    private bool _autoFit = true;
    private PointF _mouseScreen;
    private Pt _mousePlan;
    private bool _hasMouse;

    // وضعیت کشیدن
    private enum DragKind { None, Pan, CameraMove, CameraRotate, CameraFov, RackMove, WallDraw, ObstacleDraw, ObstacleMove }
    private DragKind _drag = DragKind.None;
    private PointF _dragStartScreen;
    private float _panStartOffX, _panStartOffY;
    private double _startAngle, _startFov;
    private Wall? _draftWall;
    private Pt? _obstacleStart, _obstacleEnd;
    private string _stHint0 = "";
    private double _obstacleGrabDx, _obstacleGrabDy;

    private CanvasMode _mode = CanvasMode.Select;
    private string? _selectedId;
    private string? _selectedKind; // cam | rack | zone | wall
    private readonly List<Pt> _zoneDraft = new();

    public RenderOptions Options = new();
    public CoverageResult? Coverage;

    public event Action? SelectionChanged;
    /// <summary>پیش از تغییر: برای ثبت وضعیت واگرد</summary>
    public event Action? BeforeEdit;
    /// <summary>پس از تغییر مدل: بازترسیم، تازه‌سازی فهرست‌ها و محاسبه پوشش</summary>
    public event Action? Changed;
    public event Action? CoverageNeeded;
    public event Action<string>? Hint;
    public event Action<Pt>? MousePlanMoved;
    /// <summary>پس از افزودن دوربین جدید (با همان شیء افزوده‌شده)</summary>
    public event Action<Camera>? CameraAdded;
    /// <summary>پس از افزودن رک جدید</summary>
    public event Action<Rack>? RackAdded;

    // ---- قلاب‌های حالت ساده (null = رفتار کامل پیش‌فرض) ----
    /// <summary>آیا کشیدن دستگیره‌های FOV برای این دوربین مجاز است؟ (لنز ثابت دیتاشیت = نه)</summary>
    public Func<Camera, bool>? FovEditable;
    /// <summary>اعمال FOV جدید روی دوربین (با مدل لنز واقعی) به‌جای مقدار مستقیم</summary>
    public Action<Camera, double>? ApplyFov;
    /// <summary>تنظیم دوربین تازه‌ساخته‌شده (مدل/لنز/زاویه) پیش از افزودن به پروژه</summary>
    public Action<Camera>? ConfigureNewCamera;
    /// <summary>حالت ساده: کلیک فقط دوربین/رک را انتخاب می‌کند (نواحی، دیوارها و موانع انتخاب/جابه‌جا نمی‌شوند)</summary>
    public bool SimplePick = false;

    public PlanCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.CanvasBg;
        TabStop = true;
        Font = Theme.UiFont;
    }

    public CctvProject? Project
    {
        get => _p;
        set { _p = value; _selectedId = null; _selectedKind = null; _zoneDraft.Clear(); _drag = DragKind.None; _autoFit = true; Invalidate(); }
    }

    public Bitmap? PlanBitmap
    {
        get => _plan;
        set { _plan = value; _autoFit = true; Invalidate(); }
    }

    public CanvasMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            _zoneDraft.Clear();
            _draftWall = null;
            _obstacleStart = _obstacleEnd = null;
            Cursor = value == CanvasMode.Select ? Cursors.Default : Cursors.Cross;
            OnHint();
            Invalidate();
        }
    }

    public string? SelectedId => _selectedId;
    public string? SelectedKind => _selectedKind;

    public float Zoom => _zoom;
    public bool AutoFitOn => _autoFit;

    public void Select(string? id, string? kind, bool raise = true)
    {
        _selectedId = id; _selectedKind = kind;
        if (raise) SelectionChanged?.Invoke();
        Invalidate();
    }

    public void SelectById(string? id)
    {
        string? kind = null;
        if (id != null && _p != null)
        {
            if (_p.Cameras.Any(c => c.Id == id)) kind = "cam";
            else if (_p.Racks.Any(r => r.Id == id)) kind = "rack";
            else if (_p.Zones.Any(z => z.Id == id)) kind = "zone";
            else if (_p.Walls.Any(w => w.Id == id)) kind = "wall";
            else if (_p.Obstacles.Any(o => o.Id == id)) kind = "obstacle";
        }
        Select(kind == null ? null : id, kind);
    }

    /// <summary>فقط برای خودآزمایی: شبیه‌سازی کلیک چپ روی پلان در مختصات پلان (پیکسل)</summary>
    public void DebugClickPlan(double px, double py)
    {
        if (_p == null) return;
        if (_autoFit) Fit();
        var s = ToScreen(px, py);
        var e = new MouseEventArgs(MouseButtons.Left, 1, (int)Math.Round(s.X), (int)Math.Round(s.Y), 0);
        OnMouseDown(e);
        OnMouseUp(e);
    }

    public Camera? SelectedCamera => _p?.Cameras.FirstOrDefault(c => c.Id == _selectedId && _selectedKind == "cam");
    public Rack? SelectedRack => _p?.Racks.FirstOrDefault(r => r.Id == _selectedId && _selectedKind == "rack");
    public Zone? SelectedZone => _p?.Zones.FirstOrDefault(z => z.Id == _selectedId && _selectedKind == "zone");
    public Obstacle? SelectedObstacle => _p?.Obstacles.FirstOrDefault(o => o.Id == _selectedId && _selectedKind == "obstacle");

    /// <summary>آیا نقطهٔ p داخل مانع o است؟ (چرخش حول مرکز)</summary>
    public static bool PointInObstacle(Pt p, Obstacle o, double mpp)
    {
        double dx = p.X - o.X, dy = p.Y - o.Y;
        double a = -o.Angle * Geo.Deg2Rad, c = Math.Cos(a), s = Math.Sin(a);
        double lx = dx * c - dy * s, ly = dx * s + dy * c;
        return Math.Abs(lx) <= Math.Max(0.01, o.Width) / mpp / 2.0 && Math.Abs(ly) <= Math.Max(0.01, o.Depth) / mpp / 2.0;
    }

    // ---------- تبدیل مختصات ----------
    public PointF ToScreen(double x, double y) => new(_offX + (float)x * _zoom, _offY + (float)y * _zoom);
    public PointF ToScreen(Pt p) => ToScreen(p.X, p.Y);
    public Pt ToPlan(PointF s) => new((s.X - _offX) / _zoom, (s.Y - _offY) / _zoom);

    public void Fit()
    {
        if (_p == null || _p.PlanWidth <= 0 || _p.PlanHeight <= 0 || ClientSize.Width < 50 || ClientSize.Height < 50)
        {
            _zoom = 1; _offX = 0; _offY = 0;
            return;
        }
        float zx = (ClientSize.Width - 24f) / (float)_p.PlanWidth;
        float zy = (ClientSize.Height - 24f) / (float)_p.PlanHeight;
        _zoom = Math.Max(0.01f, Math.Min(zx, zy));
        _offX = (ClientSize.Width - (float)_p.PlanWidth * _zoom) / 2f;
        _offY = (ClientSize.Height - (float)_p.PlanHeight * _zoom) / 2f;
        _autoFit = true;
    }

    public void ZoomAt(PointF screen, float factor, bool disableAutoFit = true)
    {
        float newZoom = Math.Clamp(_zoom * factor, 0.02f, 8f);
        float k = newZoom / _zoom;
        _offX = screen.X - (screen.X - _offX) * k;
        _offY = screen.Y - (screen.Y - _offY) * k;
        _zoom = newZoom;
        if (disableAutoFit) _autoFit = false;
        Invalidate();
    }

    public void ZoomStep(float factor) => ZoomAt(new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f), factor);

    public void FocusOn(double px, double py)
    {
        if (_p == null) return;
        _offX = ClientSize.Width / 2f - (float)px * _zoom;
        _offY = ClientSize.Height / 2f - (float)py * _zoom;
        _autoFit = false;
        Invalidate();
    }

    /// <summary>جابه‌جایی دوربین انتخاب‌شده با صفحه‌کلید (پیکسل پلان)</summary>
    public void NudgeSelected(double dx, double dy)
    {
        var c = SelectedCamera;
        var r = SelectedRack;
        if (c == null && r == null) return;
        BeforeEdit?.Invoke();
        if (c != null) { c.X = Math.Clamp(c.X + dx, 0, _p!.PlanWidth); c.Y = Math.Clamp(c.Y + dy, 0, _p.PlanHeight); }
        else if (r != null) { r.X = Math.Clamp(r.X + dx, 0, _p!.PlanWidth); r.Y = Math.Clamp(r.Y + dy, 0, _p.PlanHeight); }
        Changed?.Invoke();
        Invalidate();
    }

    public void RotateSelected(double delta)
    {
        var c = SelectedCamera;
        if (c == null) return;
        BeforeEdit?.Invoke();
        c.Angle = Geo.Norm360(c.Angle + delta);
        Changed?.Invoke();
        Invalidate();
    }

    public void SetSelectedAngle(double angle)
    {
        var c = SelectedCamera;
        if (c == null) return;
        BeforeEdit?.Invoke();
        c.Angle = Geo.Norm360(angle);
        Changed?.Invoke();
        Invalidate();
    }

    public void SetSelectedFov(double fov)
    {
        var c = SelectedCamera;
        if (c == null) return;
        if (FovEditable != null && !FovEditable(c)) return;
        BeforeEdit?.Invoke();
        if (ApplyFov != null) ApplyFov(c, Math.Clamp(fov, 15, 360));
        else c.Fov = Math.Clamp(fov, 15, 360);
        Changed?.Invoke();
        Invalidate();
    }

    // ---------- رندر ----------
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_p == null || _p.PlanWidth <= 0 || _p.PlanHeight <= 0)
        {
            DrawEmpty(g);
            return;
        }
        if (_autoFit) Fit();
        var dest = PlanRenderer.PlanDest(_p, _zoom, _offX, _offY);

        Options.SelectedId = _selectedId;
        Options.ShowHandles = _selectedKind == "cam" && _selectedId != null;
        Options.Coverage = Coverage;
        Options.LockFov = _selectedKind == "cam" && SelectedCamera is { } sc0 && FovEditable != null && !FovEditable(sc0);
        PlanRenderer.Draw(g, _p, _plan, dest, Options);

        // پیش‌نمایش‌های ترسیم
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_zoneDraft.Count > 0)
        {
            using var pen = new Pen(Theme.Accent, 2f) { DashStyle = DashStyle.Dash };
            using var fill = new SolidBrush(Color.FromArgb(30, Theme.Accent));
            var pts = _zoneDraft.Select(q => ToScreen(q)).ToList();
            if (_hasMouse) pts.Add(ToScreen(_mousePlan));
            if (pts.Count >= 3) g.FillPolygon(fill, pts.ToArray());
            if (pts.Count >= 2) g.DrawLines(pen, pts.ToArray());
            using var dot = new SolidBrush(Theme.Accent);
            foreach (var q in _zoneDraft) g.FillEllipse(dot, ToScreen(q).X - 4, ToScreen(q).Y - 4, 8, 8);
        }
        if (_draftWall != null)
        {
            using var pen = new Pen(Color.FromArgb(30, 41, 59), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, ToScreen(_draftWall.X1, _draftWall.Y1), ToScreen(_draftWall.X2, _draftWall.Y2));
        }
        if (_obstacleStart != null && _obstacleEnd != null && _drag == DragKind.ObstacleDraw)
        {
            var r = RectangleF.FromLTRB(
                Math.Min(ToScreen(_obstacleStart.X, _obstacleStart.Y).X, ToScreen(_obstacleEnd.X, _obstacleEnd.Y).X),
                Math.Min(ToScreen(_obstacleStart.X, _obstacleStart.Y).Y, ToScreen(_obstacleEnd.X, _obstacleEnd.Y).Y),
                Math.Max(ToScreen(_obstacleStart.X, _obstacleStart.Y).X, ToScreen(_obstacleEnd.X, _obstacleEnd.Y).X),
                Math.Max(ToScreen(_obstacleStart.X, _obstacleStart.Y).Y, ToScreen(_obstacleEnd.X, _obstacleEnd.Y).Y));
            using var fill = new SolidBrush(Color.FromArgb(90, 71, 85, 105));
            g.FillRectangle(fill, r);
            using var pen = new Pen(Theme.Accent, 2f) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            double wm = Math.Abs(_obstacleEnd.X - _obstacleStart.X) * _p.MetersPerPixel, hm = Math.Abs(_obstacleEnd.Y - _obstacleStart.Y) * _p.MetersPerPixel;
            using var f = new Font(Theme.FontName, 8.5f, FontStyle.Bold);
            using var tb = new SolidBrush(Color.FromArgb(15, 23, 42));
            g.DrawString($"{Fa.Num(wm, "0.##")} × {Fa.Num(hm, "0.##")} متر", f, tb, r.Left, r.Top - 18);
        }
    }

    private void DrawEmpty(Graphics g)
    {
        using var f1 = new Font(Theme.FontName, 16f, FontStyle.Bold);
        using var f2 = new Font(Theme.FontName, 10f);
        using var b1 = new SolidBrush(Color.FromArgb(51, 65, 85));
        using var b2 = new SolidBrush(Color.FromArgb(100, 116, 139));
        var r1 = new RectangleF(0, ClientSize.Height / 2f - 60, ClientSize.Width, 40);
        var r2 = new RectangleF(0, ClientSize.Height / 2f - 14, ClientSize.Width, 80);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("پلانی بارگذاری نشده است", f1, b1, r1, sf);
        g.DrawString("از منوی «پرونده» یک تصویر یا PDF پلان بارگذاری کنید، یا «بارگذاری پروژهٔ نمونه» را بزنید.\r\nسپس با ابزار «افزودن دوربین» روی پلان کلیک کنید تا دوربین اضافه شود.", f2, b2, r2, sf);
    }

    // ---------- تعامل ----------
    private float CamRadiusPx() => Math.Max(7f, (float)(46.0 * (_p!.PlanWidth / 5953.0) * _zoom));

    private PointF RotateHandlePos(Camera c)
    {
        var center = ToScreen(c.X, c.Y);
        float R = CamRadiusPx();
        double ar = c.Angle * Geo.Deg2Rad;
        return new PointF(center.X + (float)Math.Cos(ar) * (R + 30), center.Y + (float)Math.Sin(ar) * (R + 30));
    }

    private PointF FovHandlePos(Camera c, double sign)
    {
        var center = ToScreen(c.X, c.Y);
        float R = CamRadiusPx();
        double fa = (c.Angle + sign * c.Fov / 2.0) * Geo.Deg2Rad;
        return new PointF(center.X + (float)Math.Cos(fa) * (R + 15), center.Y + (float)Math.Sin(fa) * (R + 15));
    }

    private Rack? HitRack(PointF s, CctvProject p)
    {
        float unit = (float)(p.PlanWidth / 5953.0);
        float w = Math.Max(124f * unit * _zoom, 20f), h = Math.Max(156f * unit * _zoom, 24f);
        for (int i = p.Racks.Count - 1; i >= 0; i--)
        {
            var r = p.Racks[i];
            var c = ToScreen(r.X, r.Y);
            if (Math.Abs(s.X - c.X) <= w / 2 + 2 && Math.Abs(s.Y - c.Y) <= h / 2 + 2) return r;
        }
        return null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (_p == null) return;
        _mouseScreen = e.Location;
        _mousePlan = ToPlan(e.Location);

        // جابه‌جایی با دکمهٔ میانی / راست یا کلید فاصله
        if (e.Button == MouseButtons.Middle || e.Button == MouseButtons.Right || (ModifierKeys & Keys.Space) != 0 || _mode == CanvasMode.Select && (ModifierKeys & Keys.Control) != 0 && e.Button == MouseButtons.Left && false)
        {
            if (_mode == CanvasMode.DrawZone && e.Button == MouseButtons.Right)
            {
                FinishZone();
                return;
            }
            if (_mode == CanvasMode.Select || e.Button != MouseButtons.Right)
            {
                _drag = DragKind.Pan;
                _dragStartScreen = e.Location;
                _panStartOffX = _offX; _panStartOffY = _offY;
                Cursor = Cursors.SizeAll;
                return;
            }
        }
        if (e.Button != MouseButtons.Left) return;

        switch (_mode)
        {
            case CanvasMode.AddCamera:
                {
                    if (_mousePlan.X < 0 || _mousePlan.Y < 0 || _mousePlan.X > _p.PlanWidth || _mousePlan.Y > _p.PlanHeight) return;
                    BeforeEdit?.Invoke();
                    var cam = Factory.NewCamera(_p, _mousePlan.X, _mousePlan.Y);
                    // زاویهٔ پیش‌فرض: رو به مرکز پلان/رک
                    var rack = _p.Racks.FirstOrDefault(r => r.Id == cam.RackId);
                    if (rack != null && Geo.Dist(cam.X, cam.Y, rack.X, rack.Y) > 1) cam.Angle = Geo.Norm360(Math.Atan2(rack.Y - cam.Y, rack.X - cam.X) * Geo.Rad2Deg);
                    ConfigureNewCamera?.Invoke(cam);
                    _p.Cameras.Add(cam);
                    _selectedId = cam.Id; _selectedKind = "cam";
                    SelectionChanged?.Invoke();
                    Changed?.Invoke();
                    CameraAdded?.Invoke(cam);
                    _autoFit = false;
                    Invalidate();
                    return;
                }
            case CanvasMode.AddRack:
                {
                    if (_mousePlan.X < 0 || _mousePlan.Y < 0 || _mousePlan.X > _p.PlanWidth || _mousePlan.Y > _p.PlanHeight) return;
                    BeforeEdit?.Invoke();
                    var rack = Factory.NewRack(_p, _mousePlan.X, _mousePlan.Y);
                    rack.PoeBudgetW = 240; rack.SwitchPoePorts = 8; rack.PoeBudgetW = 120; rack.RackUnits = 12; rack.NvrChannels = 8;
                    rack.HddTbEach = 10; rack.HddCount = 1;
                    _p.Racks.Add(rack);
                    _selectedId = rack.Id; _selectedKind = "rack";
                    SelectionChanged?.Invoke();
                    Changed?.Invoke();
                    RackAdded?.Invoke(rack);
                    Invalidate();
                    return;
                }
            case CanvasMode.DrawZone:
                {
                    // اگر نزدیک نقطهٔ اول بود و حداقل ۳ نقطه داریم، تمام
                    if (_zoneDraft.Count >= 3 && Geo.Dist(_mousePlan.X, _mousePlan.Y, _zoneDraft[0].X, _zoneDraft[0].Y) * _zoom < 14)
                    {
                        FinishZone();
                        return;
                    }
                    _zoneDraft.Add(new Pt(_mousePlan.X, _mousePlan.Y));
                    OnHint();
                    Invalidate();
                    return;
                }
            case CanvasMode.DrawWall:
                {
                    _draftWall = new Wall { X1 = _mousePlan.X, Y1 = _mousePlan.Y, X2 = _mousePlan.X, Y2 = _mousePlan.Y };
                    _drag = DragKind.WallDraw;
                    return;
                }
            case CanvasMode.AddObstacle:
                {
                    if (_mousePlan.X < 0 || _mousePlan.Y < 0 || _mousePlan.X > _p.PlanWidth || _mousePlan.Y > _p.PlanHeight) return;
                    _obstacleStart = new Pt(_mousePlan.X, _mousePlan.Y);
                    _obstacleEnd = new Pt(_mousePlan.X, _mousePlan.Y);
                    _drag = DragKind.ObstacleDraw;
                    return;
                }
        }

        // ---- حالت انتخاب ----
        float camR = CamRadiusPx();
        // دستگیرهٔ چرخش دوربین انتخاب‌شده
        var selCam = SelectedCamera;
        if (selCam != null)
        {
            var hp = RotateHandlePos(selCam);
            if (Geo.Dist(hp.X, hp.Y, e.X, e.Y) <= 11)
            {
                _drag = DragKind.CameraRotate;
                _startAngle = selCam.Angle;
                BeforeEdit?.Invoke();
                return;
            }
            if (!CoverageEngine.IsFisheye(selCam) && (FovEditable == null || FovEditable(selCam)))
            {
                foreach (double sign in new[] { -1.0, 1.0 })
                {
                    var fp = FovHandlePos(selCam, sign);
                    if (Geo.Dist(fp.X, fp.Y, e.X, e.Y) <= 9)
                    {
                        _drag = DragKind.CameraFov;
                        _startFov = selCam.Fov;
                        BeforeEdit?.Invoke();
                        return;
                    }
                }
            }
        }
        // دوربین‌ها
        for (int i = _p.Cameras.Count - 1; i >= 0; i--)
        {
            var c = _p.Cameras[i];
            var sp = ToScreen(c.X, c.Y);
            if (Geo.Dist(sp.X, sp.Y, e.X, e.Y) <= camR + 3)
            {
                Select(c.Id, "cam");
                _drag = DragKind.CameraMove;
                _dragStartScreen = e.Location;
                BeforeEdit?.Invoke();
                return;
            }
        }
        // رک‌ها
        var rackHit = HitRack(e.Location, _p);
        if (rackHit != null)
        {
            Select(rackHit.Id, "rack");
            _drag = DragKind.RackMove;
            _dragStartScreen = e.Location;
            BeforeEdit?.Invoke();
            return;
        }
        // موانع مستطیلی (ستون/میز/کنسول)
        for (int i = _p.Obstacles.Count - 1; i >= 0 && !SimplePick; i--)
        {
            var ob = _p.Obstacles[i];
            if (PointInObstacle(_mousePlan, ob, _p.MetersPerPixel))
            {
                Select(ob.Id, "obstacle");
                _drag = DragKind.ObstacleMove;
                _obstacleGrabDx = ob.X - _mousePlan.X; _obstacleGrabDy = ob.Y - _mousePlan.Y;
                BeforeEdit?.Invoke();
                return;
            }
        }
        // نواحی (از کوچک به بزرگ) و دیوارها
        for (int i = _p.Zones.Count - 1; i >= 0 && !SimplePick; i--)
        {
            if (_p.Zones[i].Points.Count >= 3 && Geo.PointInPolygon(_mousePlan.X, _mousePlan.Y, _p.Zones[i].Points))
            {
                Select(_p.Zones[i].Id, "zone");
                return;
            }
        }
        for (int i = _p.Walls.Count - 1; i >= 0 && !SimplePick; i--)
        {
            if (DistToSegment(_mousePlan, _p.Walls[i]) * _zoom <= 8)
            {
                Select(_p.Walls[i].Id, "wall");
                return;
            }
        }
        Select(null, null);
    }

    private static double DistToSegment(Pt p, Wall w)
    {
        double dx = w.X2 - w.X1, dy = w.Y2 - w.Y1;
        double len2 = dx * dx + dy * dy;
        if (len2 < 1e-9) return Geo.Dist(p.X, p.Y, w.X1, w.Y1);
        double t = Math.Clamp(((p.X - w.X1) * dx + (p.Y - w.Y1) * dy) / len2, 0, 1);
        return Geo.Dist(p.X, p.Y, w.X1 + t * dx, w.Y1 + t * dy);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouseScreen = e.Location;
        _mousePlan = ToPlan(e.Location);
        _hasMouse = true;
        MousePlanMoved?.Invoke(_mousePlan);
        if (_p == null) return;

        switch (_drag)
        {
            case DragKind.Pan:
                _offX = _panStartOffX + (e.X - _dragStartScreen.X);
                _offY = _panStartOffY + (e.Y - _dragStartScreen.Y);
                _autoFit = false;
                Invalidate();
                return;
            case DragKind.CameraMove:
                {
                    var c = SelectedCamera;
                    if (c == null) return;
                    c.X = Math.Clamp(_mousePlan.X, 0, _p.PlanWidth);
                    c.Y = Math.Clamp(_mousePlan.Y, 0, _p.PlanHeight);
                    Changed?.Invoke();
                    return;
                }
            case DragKind.RackMove:
                {
                    var r = SelectedRack;
                    if (r == null) return;
                    r.X = Math.Clamp(_mousePlan.X, 0, _p.PlanWidth);
                    r.Y = Math.Clamp(_mousePlan.Y, 0, _p.PlanHeight);
                    Changed?.Invoke();
                    return;
                }
            case DragKind.CameraRotate:
                {
                    var c = SelectedCamera;
                    if (c == null) return;
                    var sp = ToScreen(c.X, c.Y);
                    double ang = Math.Atan2(e.Y - sp.Y, e.X - sp.X) * Geo.Rad2Deg;
                    if ((ModifierKeys & Keys.Shift) != 0) ang = Math.Round(ang / 15.0) * 15.0;
                    c.Angle = Geo.Norm360(ang);
                    Changed?.Invoke();
                    return;
                }
            case DragKind.CameraFov:
                {
                    var c = SelectedCamera;
                    if (c == null) return;
                    var sp = ToScreen(c.X, c.Y);
                    double ang = Math.Atan2(e.Y - sp.Y, e.X - sp.X) * Geo.Rad2Deg;
                    double diff = Math.Abs(Geo.Norm180(ang - c.Angle));
                    double fov = Math.Clamp(diff * 2.0, 15, 360);
                    if ((ModifierKeys & Keys.Shift) != 0) fov = Math.Round(fov / 5.0) * 5.0;
                    if (ApplyFov != null) ApplyFov(c, fov); else c.Fov = fov;
                    Changed?.Invoke();
                    return;
                }
            case DragKind.WallDraw:
                if (_draftWall != null)
                {
                    _draftWall.X2 = _mousePlan.X; _draftWall.Y2 = _mousePlan.Y;
                    Invalidate();
                }
                return;
            case DragKind.ObstacleDraw:
                if (_obstacleEnd != null) { _obstacleEnd = new Pt(Math.Clamp(_mousePlan.X, 0, _p.PlanWidth), Math.Clamp(_mousePlan.Y, 0, _p.PlanHeight)); Invalidate(); }
                return;
            case DragKind.ObstacleMove:
                {
                    var ob = SelectedObstacle;
                    if (ob == null) return;
                    ob.X = Math.Clamp(_mousePlan.X + _obstacleGrabDx, 0, _p.PlanWidth);
                    ob.Y = Math.Clamp(_mousePlan.Y + _obstacleGrabDy, 0, _p.PlanHeight);
                    Changed?.Invoke();
                    return;
                }
        }

        // تغییر نشانگر روی دستگیره‌ها / اجسام
        if (_mode == CanvasMode.Select)
        {
            Cursor = Cursors.Default;
            var selCam = SelectedCamera;
            if (selCam != null)
            {
                var hp = RotateHandlePos(selCam);
                if (Geo.Dist(hp.X, hp.Y, e.X, e.Y) <= 11) { Cursor = Cursors.Hand; return; }
                if (!CoverageEngine.IsFisheye(selCam) && (FovEditable == null || FovEditable(selCam)))
                {
                    foreach (double sign in new[] { -1.0, 1.0 })
                    {
                        var fp = FovHandlePos(selCam, sign);
                        if (Geo.Dist(fp.X, fp.Y, e.X, e.Y) <= 9) { Cursor = Cursors.Hand; return; }
                    }
                }
            }
            float camR = CamRadiusPx();
            if (_p.Cameras.Any(c => Geo.Dist(ToScreen(c.X, c.Y).X, ToScreen(c.X, c.Y).Y, e.X, e.Y) <= camR + 3) || HitRack(e.Location, _p) != null)
                Cursor = Cursors.SizeAll;
            else if (_p.Obstacles.Any(o => PointInObstacle(_mousePlan, o, _p.MetersPerPixel)))
                Cursor = Cursors.SizeAll;
            else if (_p.Zones.Any(z => z.Points.Count >= 3 && Geo.PointInPolygon(_mousePlan.X, _mousePlan.Y, z.Points)))
                Cursor = Cursors.Hand;
        }
        else if (_mode == CanvasMode.DrawZone || _mode == CanvasMode.DrawWall) Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_drag == DragKind.Pan) Cursor = _mode == CanvasMode.Select ? Cursors.Default : Cursors.Cross;
        if (_drag == DragKind.ObstacleDraw && _obstacleStart != null && _obstacleEnd != null && _p != null)
        {
            double mpp = _p.MetersPerPixel;
            double wm = Math.Abs(_obstacleEnd.X - _obstacleStart.X) * mpp, hm = Math.Abs(_obstacleEnd.Y - _obstacleStart.Y) * mpp;
            double cx = (_obstacleStart.X + _obstacleEnd.X) / 2, cy = (_obstacleStart.Y + _obstacleEnd.Y) / 2;
            // کشیدن کوچک = ستون پیش‌فرض ۰٫۸×۰٫۸ متر در محل کلیک
            if (wm < 0.2 || hm < 0.2) { wm = hm = 0.8; cx = _obstacleStart.X; cy = _obstacleStart.Y; }
            BeforeEdit?.Invoke();
            var ob = new Obstacle
            {
                Kind = Math.Abs(wm - hm) < 0.25 && wm < 1.2 ? "ستون" : "میز / مانع",
                X = cx, Y = cy, Width = Math.Round(wm, 2), Depth = Math.Round(hm, 2), Angle = 0
            };
            _p.Obstacles.Add(ob);
            _selectedId = ob.Id; _selectedKind = "obstacle";
            _obstacleStart = _obstacleEnd = null;
            SelectionChanged?.Invoke();
            Changed?.Invoke();
            _stHint0 = "مانع اضافه شد؛ دید دوربین‌های مقابل آن تا پشت مانع قطع شد و نقطهٔ کور در محاسبهٔ پوشش لحاظ شد.";
            Hint?.Invoke(_stHint0);
        }
        _obstacleStart = _obstacleEnd = null;
        if (_drag == DragKind.WallDraw && _draftWall != null && _p != null)
        {
            double lenM = Geo.Dist(_draftWall.X1, _draftWall.Y1, _draftWall.X2, _draftWall.Y2) * _p.MetersPerPixel;
            if (lenM > 0.15)
            {
                BeforeEdit?.Invoke();
                _p.Walls.Add(_draftWall);
                Changed?.Invoke();
            }
            _draftWall = null;
            Invalidate();
        }
        _drag = DragKind.None;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_mode == CanvasMode.DrawZone) { FinishZone(); return; }
        if (_mode == CanvasMode.AddObstacle && _drag == DragKind.None) return;
        if (_mode == CanvasMode.Select)
        {
            var cam = SelectedCamera;
            if (cam != null) { SelectionChanged?.Invoke(); } // باز کردن بازرس
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_p == null || _p.PlanWidth <= 0) return;
        float factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        ZoomAt(e.Location, factor);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_autoFit) Fit();
        Invalidate();
    }

    private void FinishZone()
    {
        if (_p == null) return;
        if (_zoneDraft.Count >= 3)
        {
            BeforeEdit?.Invoke();
            int idx = _p.Zones.Count;
            var z = new Zone
            {
                Name = $"ناحیهٔ {Fa.Num(idx + 1, "0")}",
                Color = Palette.ZoneColors[idx % Palette.ZoneColors.Length],
                Points = _zoneDraft.Select(q => new Pt(q.X, q.Y)).ToList()
            };
            _p.Zones.Add(z);
            _zoneDraft.Clear();
            _selectedId = z.Id; _selectedKind = "zone";
            _mode = CanvasMode.Select;
            Cursor = Cursors.Default;
            SelectionChanged?.Invoke();
            Changed?.Invoke();
        }
        else _zoneDraft.Clear();
        OnHint();
        Invalidate();
    }

    public void CancelDraft()
    {
        bool any = _zoneDraft.Count > 0 || _draftWall != null || _drag != DragKind.None;
        _zoneDraft.Clear();
        _draftWall = null;
        _obstacleStart = _obstacleEnd = null;
        _drag = DragKind.None;
        if (_mode != CanvasMode.Select) { Mode = CanvasMode.Select; }
        if (any) Invalidate();
    }

    /// <summary>حذف آیتم انتخاب‌شده؛ خروجی: پیام برای نمایش</summary>
    public string? DeleteSelected()
    {
        if (_p == null || _selectedId == null) return null;
        BeforeEdit?.Invoke();
        string? msg = null;
        switch (_selectedKind)
        {
            case "cam":
                {
                    var c = SelectedCamera;
                    if (c != null) { _p.Cameras.Remove(c); msg = $"دوربین {c.Code} حذف شد."; }
                    break;
                }
            case "rack":
                {
                    var r = SelectedRack;
                    if (r != null)
                    {
                        int n = _p.Cameras.Count(c => c.RackId == r.Id);
                        foreach (var c in _p.Cameras.Where(c => c.RackId == r.Id)) c.RackId = "";
                        _p.Racks.Remove(r);
                        msg = n > 0 ? $"رک {r.Name} حذف شد؛ {Fa.Num(n, "0")} دوربین بدون رک شدند (رک جدید آن‌ها را از بازرس انتخاب کنید)." : $"رک {r.Name} حذف شد.";
                    }
                    break;
                }
            case "zone":
                {
                    var z = SelectedZone;
                    if (z != null) { _p.Zones.Remove(z); msg = $"ناحیهٔ «{z.Name}» حذف شد."; }
                    break;
                }
            case "wall":
                {
                    var w = _p.Walls.FirstOrDefault(w => w.Id == _selectedId);
                    if (w != null) { _p.Walls.Remove(w); msg = "دیوار/مانع حذف شد."; }
                    break;
                }
            case "obstacle":
                {
                    var ob = SelectedObstacle;
                    if (ob != null) { _p.Obstacles.Remove(ob); msg = "مانع حذف شد و پوشش دوباره محاسبه می‌شود."; }
                    break;
                }
        }
        _selectedId = null; _selectedKind = null;
        SelectionChanged?.Invoke();
        Changed?.Invoke();
        Invalidate();
        return msg;
    }

    protected override bool IsInputKey(Keys keyData)
    {
        var k = keyData & Keys.KeyCode;
        if (k is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Delete or Keys.Enter or Keys.Escape) return true;
        return base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_p == null) return;
        double step = (e.Shift ? 10 / Math.Max(_p.MetersPerPixel, 1e-6) * 0.05 : 2 / Math.Max(_p.MetersPerPixel, 1e-6) * 0.05); // ≈ ۱۰ سانتی‌متر یا ۵۰ سانتی‌متر
        switch (e.KeyCode)
        {
            case Keys.Delete:
            case Keys.Back:
                if (_mode == CanvasMode.Select) { var msg = DeleteSelected(); if (msg != null) Hint?.Invoke(msg); }
                e.Handled = true; break;
            case Keys.Escape:
                CancelDraft(); e.Handled = true; break;
            case Keys.Enter:
                if (_mode == CanvasMode.DrawZone) { FinishZone(); e.Handled = true; }
                break;
            case Keys.R:
                RotateSelected(e.Shift ? -5 : 5); e.Handled = true; break;
            case Keys.OemOpenBrackets:
                RotateSelected(-5); e.Handled = true; break;
            case Keys.OemCloseBrackets:
                RotateSelected(5); e.Handled = true; break;
            case Keys.Left:
            case Keys.Right:
            case Keys.Up:
            case Keys.Down:
                if (_selectedKind is "cam" or "rack")
                {
                    // در حالت راست‌به‌چپ چیدمان ویندوز تغییری در جهت روی بوم ندارد
                    double dx = e.KeyCode == Keys.Left ? -step : e.KeyCode == Keys.Right ? step : 0;
                    double dy = e.KeyCode == Keys.Up ? -step : e.KeyCode == Keys.Down ? step : 0;
                    if (e.Control) { dx *= 2; dy *= 2; }
                    NudgeSelected(dx, dy);
                }
                e.Handled = true; break;
        }
    }

    private void OnHint()
    {
        string h = _mode switch
        {
            CanvasMode.Select => "حالت انتخاب: کلیک روی دوربین/رک برای انتخاب، کشیدن برای جابه‌جایی، کشیدن دستگیرهٔ دایره‌ای برای چرخش (Shift = گام ۱۵°) و دستگیره‌های مربعی برای باز/بستهٔ زاویه دید. کلیدهای R / [ / ] چرخش، Delete حذف، Ctrl+Z واگرد.",
            CanvasMode.AddCamera => "افزودن دوربین: روی محل نصب در پلان کلیک کنید. هر کلیک یک دوربین جدید می‌سازد. (Esc = پایان)",
            CanvasMode.AddRack => "افزودن رک: روی محل رک در پلان کلیک کنید. (Esc = پایان)",
            CanvasMode.DrawZone => $"ترسیم ناحیه: نقاط گوشهٔ ناحیه را کلیک کنید — کلیک روی نقطهٔ اول، دوبار کلیک، Enter یا کلیک راست = پایان ({Fa.Num(_zoneDraft.Count, "0")} نقطه)",
            CanvasMode.DrawWall => "دیوار/خط مانع: کلیک کنید، بکشید و رها کنید تا پاره‌خط مانع ساخته شود (دید دوربین‌ها پشت آن قطع می‌شود).",
            CanvasMode.AddObstacle => "افزودن مانع (ستون / میز / کنسول): روی پلان کلیک کنید و بکشید تا مستطیل مانع ترسیم شود؛ کلیک ساده = ستون ۰٫۸×۰٫۸ متر. دید دوربین‌ها پشت مانع قطع می‌شود و نقطهٔ کور پشت آن در محاسبهٔ پوشش لحاظ می‌شود.",
            _ => ""
        };
        Hint?.Invoke(h);
    }
}
