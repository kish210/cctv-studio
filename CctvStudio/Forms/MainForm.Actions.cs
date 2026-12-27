using System.Diagnostics;
using CctvStudio.Models;
using CctvStudio.Services;

namespace CctvStudio.Forms;

public sealed partial class MainForm
{
    // ======================= حالت‌ها و لایه‌ها =======================
    private void SetMode(CanvasMode mode)
    {
        _canvas.Mode = mode;
        SyncModeButtons();
        if (_simpleMode) { _stHint.Text = SimpleHintFor(mode); SimpleOnModeChanged(); }
        _canvas.Focus();
    }

    private void SyncModeButtons()
    {
        var m = _canvas.Mode;
        _tbSelect.Checked = m == CanvasMode.Select;
        _tbCam.Checked = m == CanvasMode.AddCamera;
        _tbRack.Checked = m == CanvasMode.AddRack;
        _tbZone.Checked = m == CanvasMode.DrawZone;
        _tbWall.Checked = m == CanvasMode.DrawWall;
        _tbObstacle.Checked = m == CanvasMode.AddObstacle;
        if (_sbSelect != null)
        {
            _sbSelect.Checked = m == CanvasMode.Select;
            _sbCam.Checked = m == CanvasMode.AddCamera;
            _sbRack.Checked = m == CanvasMode.AddRack;
        }
    }

    private void ToggleAllLayers()
    {
        bool on = !(_canvas.Options.ShowCones && _canvas.Options.ShowCables && _canvas.Options.ShowZones && _canvas.Options.ShowLabels && _canvas.Options.ShowWalls);
        _canvas.Options.ShowCones = on; _canvas.Options.ShowCables = on; _canvas.Options.ShowZones = on;
        _canvas.Options.ShowLabels = on; _canvas.Options.ShowWalls = on;
        _tbCones.Checked = on; _tbCables.Checked = on; _tbZones.Checked = on; _tbLabels.Checked = on; _tbWalls.Checked = on;
        _canvas.Invalidate();
    }

    // ======================= چرخهٔ پروژه =======================
    private static void Normalize(CctvProject p)
    {
        p.Cameras ??= new();
        p.Racks ??= new();
        p.Zones ??= new();
        p.Walls ??= new();
        p.Obstacles ??= new();
        p.Settings ??= new();
        p.ScheduleNotes ??= new();
        p.ExecNotes ??= new();
        p.LegendNotes ??= new();
        p.StandardNotes ??= new();
        p.RackConnectionNote ??= "";
        if (string.IsNullOrWhiteSpace(p.Settings.Standard)) p.Settings.Standard = Standard.Id2025;
        foreach (var c in p.Cameras)
        {
            if (string.IsNullOrEmpty(c.Id)) c.Id = Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrEmpty(c.Color)) c.Color = "#e8590c";
            if (string.IsNullOrEmpty(c.RackId)) c.RackId = "";
            if (c.Fov <= 0) c.Fov = 110;
            if (c.RangeMeters <= 0) c.RangeMeters = 8;
            if (c.Megapixels <= 0) c.Megapixels = 4;
            if (c.BitrateMbps <= 0) c.BitrateMbps = 3;
            if (c.PoeWatts <= 0) c.PoeWatts = 6;
            if (c.MountHeight <= 0) c.MountHeight = 3;
        }
        foreach (var r in p.Racks)
        {
            if (string.IsNullOrEmpty(r.Id)) r.Id = Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrEmpty(r.Color)) r.Color = "#2e7d32";
            r.Equipment ??= new();
            if (r.RackUnits <= 0) r.RackUnits = 24;
            if (r.SwitchPoePorts <= 0) r.SwitchPoePorts = 8;
            if (r.NvrChannels <= 0) r.NvrChannels = 8;
        }
        foreach (var z in p.Zones)
        {
            if (string.IsNullOrEmpty(z.Id)) z.Id = Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrWhiteSpace(z.Level)) z.Level = "perceive";
        }
        foreach (var w in p.Walls) if (string.IsNullOrEmpty(w.Id)) w.Id = Guid.NewGuid().ToString("N")[..8];
        foreach (var o in p.Obstacles)
        {
            if (string.IsNullOrEmpty(o.Id)) o.Id = Guid.NewGuid().ToString("N")[..8];
            if (string.IsNullOrEmpty(o.Color)) o.Color = "#475569";
            if (string.IsNullOrEmpty(o.Kind)) o.Kind = "ستون";
            if (o.Width <= 0) o.Width = 0.6;
            if (o.Depth <= 0) o.Depth = 0.6;
        }
    }

    private void LoadStartup()
    {
        string? sample = ProjectStore.FindSampleProject();
        if (_autoSample && sample != null)
        {
            try { LoadProjectFile(sample); return; } catch { /* ادامه با پروژهٔ خالی */ }
        }
        SetProject(new CctvProject
        {
            Name = "پروژه جدید",
            Title = "پلان جانمایی دوربین‌های مداربسته (CCTV)"
        }, null);
    }

    private void LoadProjectFile(string path)
    {
        var p = ProjectStore.Load(path);
        Normalize(p);
        SetProject(p, path);
    }

    private void SetProject(CctvProject p, string? path)
    {
        _suppress = true;
        try
        {
            _p = p;
            _projectPath = path;
            _dirty = false;
            _plan?.Dispose();
            _plan = ProjectStore.DecodePlan(p);
            _coverage = null;
            _undo.Clear(); _redo.Clear();
            _editTag = "";

            _canvas.Coverage = null;
            _canvas.Project = _p;
            _canvas.PlanBitmap = _plan;
            _canvas.Mode = CanvasMode.Select;
            _canvas.Fit();
        }
        finally { _suppress = false; }

        SyncModeButtons();
        BuildInspector();
        RefreshLists();
        _summary = Calc.Build(_p, null);
        UpdateSummaryPanel();
        UpdateStatus();
        UpdateTitle();
        ScheduleCoverage();
        _canvas.Invalidate();
        if (path != null) _stHint.Text = "پروژه بارگذاری شد: " + Path.GetFileName(path);
        else _stHint.Text = _p.HasPlan ? "پلان بارگذاری شد. با «＋ افزودن دوربین» روی پلان کلیک کنید." : "برای شروع، پلان را بارگذاری کنید یا پروژهٔ نمونه را باز کنید.";
        if (_simpleMode) OnSimpleProjectLoaded();
    }

    private void NewProject()
    {
        if (!ConfirmDiscard()) return;
        SetProject(new CctvProject { Name = "پروژه جدید", Title = "پلان جانمایی دوربین‌های مداربسته (CCTV)" }, null);
    }

    private void LoadSample(bool askDiscard)
    {
        if (askDiscard && !ConfirmDiscard()) return;
        string? sample = ProjectStore.FindSampleProject();
        if (sample == null)
        {
            MessageBox.Show(this, "فایل نمونه (sample-project.json) پیدا نشد.", "پروژهٔ نمونه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            LoadProjectFile(sample);
            _projectPath = null; // نمونه به‌عنوان پروژهٔ کاربر ذخیره نشود مگر با «ذخیره با نام»
            _dirty = false;
            UpdateTitle();
            _stHint.Text = "پروژهٔ نمونه باز شد — می‌توانید دوربین اضافه/جابه‌جا کنید، بچرخانید و خروجی بگیرید.";
        }
        catch (Exception ex) { ShowError("خطا در بارگذاری نمونه", ex); }
    }

    private bool ConfirmDiscard()
    {
        if (!_dirty) return true;
        var r = MessageBox.Show(this, "تغییرات ذخیره نشده است. ذخیره شود؟", "استودیو CCTV", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        if (r == DialogResult.Yes) return SaveProject(false);
        return true;
    }

    private void OpenProject()
    {
        if (!ConfirmDiscard()) return;
        using var dlg = new OpenFileDialog
        {
            Title = "باز کردن پروژه",
            Filter = "پروژهٔ استودیو CCTV (*.cctv.json;*.json)|*.cctv.json;*.json|همهٔ فایل‌ها (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try { LoadProjectFile(dlg.FileName); }
        catch (Exception ex) { ShowError("خطا در باز کردن پروژه", ex); }
    }

    private bool SaveProject(bool saveAs)
    {
        string path = _projectPath ?? "";
        if (saveAs || string.IsNullOrEmpty(path))
        {
            using var dlg = new SaveFileDialog
            {
                Title = "ذخیرهٔ پروژه",
                Filter = "پروژهٔ استودیو CCTV (*.cctv.json)|*.cctv.json",
                FileName = SafeFileName(string.IsNullOrWhiteSpace(_p.Name) ? "پروژه-cctv" : _p.Name) + ".cctv.json",
                OverwritePrompt = true,
                AddExtension = true,
                DefaultExt = "cctv.json"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            path = dlg.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? dlg.FileName : dlg.FileName + ".json";
        }
        try
        {
            ProjectStore.Save(_p, path);
            _projectPath = path;
            _dirty = false;
            UpdateTitle();
            _stHint.Text = "پروژه ذخیره شد: " + path;
            return true;
        }
        catch (Exception ex) { ShowError("خطا در ذخیرهٔ پروژه", ex); return false; }
    }

    private static string SafeFileName(string s)
    {
        foreach (char ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '-');
        return s.Trim();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!ConfirmDiscard()) e.Cancel = true;
    }

    // ======================= بارگذاری پلان =======================
    private async void ImportPlan()
    {
        if (!ConfirmDiscard()) return;
        using var dlg = new OpenFileDialog
        {
            Title = "انتخاب فایل پلان (تصویر یا PDF)",
            Filter = "پلان — تصویر یا PDF|*.pdf;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp|PDF (*.pdf)|*.pdf|تصویر (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp|همهٔ فایل‌ها (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string path = dlg.FileName;
        string ext = Path.GetExtension(path).ToLowerInvariant();

        bool hasContent = _p.Cameras.Count > 0 || _p.Racks.Count > 0 || _p.Zones.Count > 0 || _p.Walls.Count > 0;
        if (hasContent)
        {
            var r = MessageBox.Show(this,
                "با بارگذاری پلان جدید، دوربین‌ها، رک‌ها، نواحی و دیوارهای فعلی حذف می‌شوند.\r\nادامه می‌دهید؟",
                "بارگذاری پلان جدید", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) return;
        }

        int pageIndex = 0;
        Bitmap bmp;
        UseWaitCursor = true;
        try
        {
            if (ext == ".pdf")
            {
                int pages = await Task.Run(() => PlanLoader.GetPdfPageCount(path));
                if (pages > 1)
                {
                    var pp = NumberPromptForm.Show(this, "انتخاب صفحهٔ PDF", $"این PDF {Fa.Num(pages, "0")} صفحه دارد. شمارهٔ صفحهٔ پلان را وارد کنید:", 1, 1, pages, 0, "شمارهٔ صفحه:");
                    if (pp == null) return;
                    pageIndex = (int)pp.Value - 1;
                }
                bmp = await Task.Run(() => PlanLoader.LoadPdfPage(path, pageIndex, 200));
            }
            else
            {
                bmp = await Task.Run(() => PlanLoader.LoadImageFile(path));
            }
        }
        catch (Exception ex)
        {
            UseWaitCursor = false;
            ShowError("خطا در خواندن فایل پلان", ex);
            return;
        }
        finally { UseWaitCursor = false; }

        // اگر تصویر خیلی بزرگ بود، حداکثر ۶۰۰۰ پیکسل عرض
        if (bmp.Width > 6000)
        {
            int nw = 6000, nh = (int)((long)bmp.Height * 6000 / bmp.Width);
            var resized = new Bitmap(nw, nh);
            using (var g = Graphics.FromImage(resized)) g.DrawImage(bmp, 0, 0, nw, nh);
            bmp.Dispose();
            bmp = resized;
        }

        string defWidth = "42";
        var wp = NumberPromptForm.Show(this, "مقیاس پلان", "عرض واقعی پلان (متر) را وارد کنید.\r\nمثلاً برگهٔ A3 در مقیاس ۱:۱۰۰ یعنی ۴۲ متر؛ A2 در ۱:۱۰۰ یعنی ۵۹٫۴ متر.", 42, 1, 5000, 2, "عرض واقعی پلان (متر):");
        if (wp == null) { bmp.Dispose(); return; }
        double widthMeters = (double)wp.Value;

        PushUndo();
        _p.Cameras.Clear(); _p.Racks.Clear(); _p.Zones.Clear(); _p.Walls.Clear();
        _p.PlanWidth = bmp.Width; _p.PlanHeight = bmp.Height;
        _p.MetersPerPixel = widthMeters / bmp.Width;
        _p.PlanSourceName = Path.GetFileName(path) + (ext == ".pdf" ? $" — صفحهٔ {Fa.Num(pageIndex + 1, "0")}" : "");
        ProjectStore.SetPlan(_p, bmp, _p.PlanSourceName);
        _plan?.Dispose();
        _plan = bmp;
        _coverage = null; _canvas.Coverage = null;
        _canvas.Project = _p;
        _canvas.PlanBitmap = _plan;
        _canvas.Fit();
        MarkDirty();
        BuildInspector();
        RefreshLists();
        UpdateSummaryPanel();
        ScheduleCoverage();
        _canvas.Invalidate();
        _stHint.Text = $"پلان بارگذاری شد ({bmp.Width}×{bmp.Height} پیکسل — عرض {Fa.Num(widthMeters)} متر). حالا با «＋ افزودن دوربین» روی پلان کلیک کنید.";
        if (_simpleMode)
        {
            OnSimpleProjectLoaded();
            SetMode(CanvasMode.AddRack);
            ShowSimpleToast("پلان بارگذاری شد — گام ۱: روی محل رک روی پلان کلیک کنید", 6000);
        }
    }

    // ======================= خروجی =======================
    private async void Export()
    {
        if (_p.PlanWidth <= 0 || string.IsNullOrEmpty(_p.PlanImageBase64))
        {
            MessageBox.Show(this, "ابتدا پلان را بارگذاری کنید (منوی پرونده ← بارگذاری پلان) یا پروژهٔ نمونه را باز کنید.", "خروجی", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        ExportSettings s;
        string info = $"دوربین‌ها: {Fa.Num(_p.Cameras.Count, "0")} — رک‌ها: {Fa.Num(_p.Racks.Count, "0")} — نواحی هدف: {Fa.Num(_p.Zones.Count, "0")} — پلان: {_p.PlanWidth:0}×{_p.PlanHeight:0} پیکسل";
        using (var f = new ExportForm(new CctvProjectRef { Summary = info }))
        {
            if (f.ShowDialog(this) != DialogResult.OK) return;
            s = f.Settings;
        }
        string ext = s.Format == ExportFormat.Pdf ? "pdf" : s.Format == ExportFormat.Png ? "png" : "jpg";
        string filter = s.Format == ExportFormat.Pdf ? "PDF (*.pdf)|*.pdf" : s.Format == ExportFormat.Png ? "تصویر PNG (*.png)|*.png" : "تصویر JPG (*.jpg)|*.jpg";
        string baseName = SafeFileName(string.IsNullOrWhiteSpace(_p.Name) ? "پلان-جانمایی-دوربین" : _p.Name);
        using var sfd = new SaveFileDialog
        {
            Title = "ذخیرهٔ خروجی",
            Filter = filter,
            FileName = $"{baseName}-CCTV.{ext}",
            OverwritePrompt = true,
            AddExtension = true
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        string path = sfd.FileName;

        UseWaitCursor = true;
        Cursor = Cursors.WaitCursor;
        _stHint.Text = "در حال ساخت خروجی...";
        try
        {
            var proj = ProjectStore.Clone(_p);
            proj.PlanImageBase64 = "";
            using var planCopy = _plan != null ? new Bitmap(_plan) : null;
            var cov = _coverage ?? await Task.Run(() => CoverageEngine.ComputeZones(proj));
            var sum = Calc.Build(proj, cov);
            var ro = new ReportOptions { Color = s.Color, ShowDori = s.ShowDori, ShowBlind = s.ShowBlind, ShowCables = s.ShowCables };
            string fmt = ext;
            bool all = s.AllPages;
            int dpi = s.Dpi;
            await Task.Run(() =>
            {
                var pages = new List<Bitmap>();
                try
                {
                    if (fmt == "pdf" || all) pages = ReportBuilder.RenderAll(proj, planCopy, sum, cov, dpi, ro);
                    else pages.Add(ReportBuilder.RenderPage1(proj, planCopy, cov, dpi, ro));
                    if (fmt == "pdf") ReportBuilder.SavePdf(proj, pages, path);
                    else if (fmt == "png") ReportBuilder.SavePng(proj, pages, path);
                    else ReportBuilder.SaveJpg(proj, pages, path);
                }
                finally { foreach (var b in pages) b.Dispose(); }
            });
            _stHint.Text = "خروجی ساخته شد: " + path;
            var ans = MessageBox.Show(this, "خروجی با موفقیت ساخته شد:\r\n" + path + "\r\n\r\nپوشهٔ خروجی باز شود؟", "خروجی", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (ans == DialogResult.Yes) RevealInExplorer(path);
        }
        catch (Exception ex) { ShowError("خطا در ساخت خروجی", ex); }
        finally { UseWaitCursor = false; Cursor = Cursors.Default; }
    }

    private static void RevealInExplorer(string path)
    {
        try
        {
            if (File.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            else Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Path.GetDirectoryName(path)}\"") { UseShellExecute = true });
        }
        catch { /* بی‌اهمیت */ }
    }

    public static ProjectSummary BuildSummary(CctvProject p, CoverageResult? cov) => Calc.Build(p, cov);

    public string DebugDump()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"canvas client={_canvas.ClientSize} loc={_canvas.Location} zoom={_canvas.Zoom:0.0000} autoFit={_canvas.AutoFitOn}");
        sb.AppendLine($"camgrid rows={_camGrid.Rows.Count} size={_camGrid.Size} cols=" + string.Join(",", _camGrid.Columns.Cast<DataGridViewColumn>().Select(c => c.Name + ":" + c.Width)));
        if (_camGrid.Rows.Count > 0) sb.AppendLine("row0: " + string.Join(" | ", _camGrid.Rows[0].Cells.Cast<DataGridViewCell>().Select(c => c.FormattedValue + "/" + c.Value)));
        sb.AppendLine($"rackgrid rows={_rackGrid.Rows.Count} size={_rackGrid.Size}");
        if (_rackGrid.Rows.Count > 0) sb.AppendLine("rack0: " + string.Join(" | ", _rackGrid.Rows[0].Cells.Cast<DataGridViewCell>().Select(c => c.FormattedValue + "/" + c.Value)));
        if (_simpleMode) sb.Append(SimpleDebugInfo());
        return sb.ToString();
    }

    /// <summary>فقط برای خودآزمایی: انتخاب اولین دوربین</summary>
    public void DebugSelectFirstCamera()
    {
        if (_p.Cameras.Count > 0) _canvas.SelectById(_p.Cameras[0].Id);
    }

    // ======================= پوشش =======================
    private void ScheduleCoverage()
    {
        if (_designMode) return;
        if (_simpleMode) return; // در حالت ساده فقط پوشش دوربین انتخاب‌شده محاسبه می‌شود
        _covTimer.Stop();
        _covTimer.Start();
    }

    private async void RunCoverage()
    {
        _covTimer.Stop();
        if (_simpleMode) return;
        if (_p == null || _p.Zones.Count == 0)
        {
            _coverage = _p != null && _p.Zones.Count == 0 ? new CoverageResult() : null;
            _canvas.Coverage = _coverage;
            _canvas.Invalidate();
            OnCoverageUpdated();
            return;
        }
        _covCts?.Cancel();
        var cts = new CancellationTokenSource();
        _covCts = cts;
        // عکس فوری بدون تصویر پلان برای پردازش در پس‌زمینه
        var snap = ProjectStore.RestoreSnapshot(ProjectStore.Snapshot(_p), _p);
        try
        {
            _stCoverage.Text = "در حال محاسبهٔ پوشش...";
            _stCoverage.ForeColor = Theme.StatusMuted;
            var res = await Task.Run(() => CoverageEngine.ComputeZones(snap, cts.Token), cts.Token);
            if (cts.IsCancellationRequested || !ReferenceEquals(_covCts, cts)) return;
            _coverage = res;
            _canvas.Coverage = res;
            _canvas.Invalidate();
            OnCoverageUpdated();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _stCoverage.Text = "خطا در محاسبهٔ پوشش";
            _stCoverage.ForeColor = Theme.StatusDanger;
            Debug.WriteLine(ex);
        }
    }

    private void OnCoverageUpdated()
    {
        _summary = Calc.Build(_p, _coverage);
        UpdateSummaryPanel();
        UpdateStatus();
        if (_rightTabs.SelectedIndex == 1) { /* به‌روزرسانی شد */ }
        // اگر بازرس روی ناحیه است، درصد پوشش را تازه کن
        if (_canvas.SelectedKind == "zone") BuildInspector();
    }

    // ======================= تغییرات مدل =======================
    private void MarkDirty()
    {
        _dirty = true;
        UpdateTitle();
    }

    private void UpdateTitle()
    {
        string name = string.IsNullOrWhiteSpace(_p?.Name) ? "پروژه" : _p.Name;
        Text = $"{name}{(_dirty ? " *" : "")} — {Brand.Name} | {Brand.Tagline}";
    }

    private void OnProjectChanged()
    {
        if (_suppress) return;
        if (_simpleMode) { MarkDirty(); OnSimpleChanged(); return; }
        RefreshLists();
        _summary = Calc.Build(_p, _coverage);
        UpdateSummaryPanel();
        UpdateStatus();
        MarkDirty();
        ScheduleCoverage();
        _canvas.Invalidate();
    }

    private void OnCanvasSelectionChanged()
    {
        if (_suppress) return;
        if (_simpleMode) { OnSimpleSelectionChanged(); UpdateStatus(); return; }
        BuildInspector();
        SyncGridSelection();
        UpdateStatus();
    }

    private void PushUndo()
    {
        if (_p == null || _suppress) return;
        _undo.Push(ProjectStore.Snapshot(_p));
        if (_undo.Count > 100)
        {
            var arr = _undo.ToList();
            arr.RemoveAt(arr.Count - 1);
            arr.Reverse();
            _undo.Clear();
            foreach (var s in arr) _undo.Push(s);
        }
        _redo.Clear();
        _editTag = "";
    }

    private void Undo()
    {
        if (_undo.Count == 0) { _stHint.Text = "چیزی برای واگرد نیست."; return; }
        _redo.Push(ProjectStore.Snapshot(_p));
        _p = ProjectStore.RestoreSnapshot(_undo.Pop(), _p);
        AfterHistoryJump("واگرد انجام شد.");
    }

    private void Redo()
    {
        if (_redo.Count == 0) { _stHint.Text = "چیزی برای ازنو نیست."; return; }
        _undo.Push(ProjectStore.Snapshot(_p));
        _p = ProjectStore.RestoreSnapshot(_redo.Pop(), _p);
        AfterHistoryJump("ازنو انجام شد.");
    }

    private void AfterHistoryJump(string msg)
    {
        string? prevSel = _canvas.SelectedId;
        _coverage = null;
        _canvas.Coverage = null;
        _canvas.Project = _p;
        _canvas.Fit();
        MarkDirty();
        BuildInspector();
        RefreshLists();
        _summary = Calc.Build(_p, null);
        UpdateSummaryPanel();
        UpdateStatus();
        ScheduleCoverage();
        _canvas.Invalidate();
        _stHint.Text = msg;
        if (_simpleMode)
        {
            OnSimpleProjectLoaded();
            // در حالت ساده انتخاب قبلی (اگر هنوز وجود دارد) حفظ می‌شود تا پوشش همان دوربین دوباره نمایش داده شود
            if (!string.IsNullOrEmpty(prevSel)) _canvas.SelectById(prevSel);
        }
    }

    private void DuplicateSelected()
    {
        var c = _canvas.SelectedCamera;
        if (c == null) { _stHint.Text = "ابتدا یک دوربین را انتخاب کنید."; return; }
        PushUndo();
        var copy = Factory.Duplicate(_p, c);
        _p.Cameras.Add(copy);
        _canvas.Select(copy.Id, "cam");
        OnProjectChanged();
        _stHint.Text = $"دوربین {copy.Code} ساخته شد.";
    }

    private void DeleteSelected()
    {
        if (_canvas.SelectedId == null) { _stHint.Text = "ابتدا یک دوربین، رک، ناحیه یا دیوار را انتخاب کنید."; return; }
        if (_simpleMode && _canvas.SelectedKind is not ("cam" or "rack")) return;
        var msg = _canvas.DeleteSelected();
        if (msg != null) _stHint.Text = msg;
    }

    // ======================= به‌روزرسانی نمایش‌ها =======================
    private void RefreshLists()
    {
        if (_designMode || _p == null) return;
        bool prev = _suppress;
        _suppress = true;
        try
        {
            var rackOrder = _p.Racks.Select((r, i) => (r.Id, i)).ToDictionary(x => x.Id, x => x.i);
            var camRows = _p.Cameras
                .OrderBy(c => rackOrder.TryGetValue(c.RackId, out int i) ? i : 999)
                .ThenBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
                .Select(c =>
                {
                    var rack = Calc.RackOf(_p, c);
                    double cab = Calc.CableMeters(_p, c, rack);
                    return new
                    {
                        Id = c.Id,
                        Code = c.Code + (c.Enabled ? "" : " (خاموش)"),
                        Name = c.Name,
                        Rack = rack?.Name ?? "—",
                        Cable = rack == null ? "—" : $"{Fa.Num(cab, "0")} م",
                        Color = c.Enabled ? Palette.Parse(c.Color, Color.FromArgb(232, 89, 12)) : Theme.Muted
                    };
                }).ToList();
            _camGrid.DataSource = null;
            _camGrid.Rows.Clear();
            _camGrid.DataSource = camRows;
            foreach (DataGridViewRow row in _camGrid.Rows)
            {
                if (row.DataBoundItem == null) continue;
                var id = camRows[row.Index].Id;
                row.Tag = id;
                row.Cells["Code"].Style.ForeColor = camRows[row.Index].Color;
                row.Cells["Code"].Style.Font = Theme.UiBold;
                row.Cells["Code"].Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }

            var rackRows = _p.Racks.Select(r =>
            {
                var rs = _summary.Racks.FirstOrDefault(x => x.Rack.Id == r.Id);
                return new
                {
                    Id = r.Id,
                    RName = r.Name,
                    Cams = Fa.Num(_p.Cameras.Count(c => c.RackId == r.Id), "0"),
                    Poe = $"{Fa.Num(_p.Cameras.Where(c => c.RackId == r.Id && c.Enabled).Sum(c => c.PoeWatts), "0.#")} / {Fa.Num(r.PoeBudgetW, "0")}",
                    State = rs != null && rs.Warnings.Count > 0 ? "⚠ هشدار" : "✓ مناسب"
                };
            }).ToList();
            _rackGrid.DataSource = null;
            _rackGrid.Rows.Clear();
            _rackGrid.DataSource = rackRows;
            foreach (DataGridViewRow row in _rackGrid.Rows)
            {
                if (row.DataBoundItem == null) continue;
                row.Tag = rackRows[row.Index].Id;
                row.Cells["RName"].Style.Font = Theme.UiBold;
                row.Cells["RName"].Style.ForeColor = Palette.Parse(_p.Racks[row.Index].Color, Theme.Ink);
                row.Cells["State"].Style.ForeColor = rackRows[row.Index].State.StartsWith("⚠") ? Theme.Danger : Theme.Ok;
                row.Cells["State"].Style.Font = Theme.UiBold;
            }
        }
        finally
        {
            _suppress = prev;
            SyncGridSelection();
        }
    }

    private void SyncGridSelection()
    {
        bool prev = _suppress;
        _suppress = true;
        try
        {
            string? id = _canvas.SelectedId;
            string? kind = _canvas.SelectedKind;
            if (kind == "cam")
            {
                foreach (DataGridViewRow row in _camGrid.Rows)
                    row.Selected = (row.Tag as string) == id;
                if (_camGrid.SelectedRows.Count > 0) _camGrid.FirstDisplayedScrollingRowIndex = Math.Max(0, _camGrid.SelectedRows[0].Index);
            }
            if (kind == "rack")
            {
                foreach (DataGridViewRow row in _rackGrid.Rows)
                    row.Selected = (row.Tag as string) == id;
            }
        }
        catch { /* اگر جدول هنوز آماده نیست */ }
        finally { _suppress = prev; }
    }

    private void UpdateStatus()
    {
        if (_designMode) return;
        int n = _p.Cameras.Count, en = _p.Cameras.Count(c => c.Enabled);
        _stCount.Text = $"دوربین: {Fa.Num(n, "0")}" + (n != en ? $" (فعال {Fa.Num(en, "0")})" : "") + $"  |  رک: {Fa.Num(_p.Racks.Count, "0")}  |  نواحی: {Fa.Num(_p.Zones.Count, "0")}";
        if (_coverage != null && _coverage.Zones.Count > 0)
        {
            bool anyTarget = _p.Zones.Any(z => z.Target100 || Standard.RequiredPx(_p.Settings, z) > 0);
            bool all100 = _coverage.Zones.All(z =>
            {
                var zz = _p.Zones.FirstOrDefault(x => x.Id == z.ZoneId);
                if (zz == null) return true;
                return (!zz.Target100 || z.Percent >= 99.95) && (z.RequiredPx <= 0 || z.MeetsPercent >= 99.95);
            });
            _stCoverage.Text = $"پوشش: {Fa.Num(_coverage.TotalPercent, "0.#")}٪  |  انطباق سطح: {Fa.Num(_coverage.TotalMeetsPercent, "0.#")}٪" + (anyTarget ? (all100 ? "  ✓ کامل" : "  ⚠ نقص") : "");
            _stCoverage.ForeColor = anyTarget && !all100 ? Theme.StatusDanger : Theme.StatusOk;
        }
        else
        {
            _stCoverage.Text = _p.Zones.Count > 0 ? "پوشش: —" : "ناحیهٔ هدفی تعریف نشده";
            _stCoverage.ForeColor = Theme.StatusMuted;
        }
        if (_simpleMode) UpdateSimpleStatus();
    }

    private void UpdateLiveStatus()
    {
        if (_designMode) return;
        _stZoom.Text = $"بزرگ‌نمایی: {Fa.Num(_canvas.Zoom * 100, "0")}٪";
        if (_hasLastPlanPt && _p.PlanWidth > 0)
        {
            double mpp = _p.MetersPerPixel;
            _stCursor.Text = $"X: {Fa.Num(_lastPlanPt.X * mpp, "0.0")} م  Y: {Fa.Num(_lastPlanPt.Y * mpp, "0.0")} م";
        }
    }

    private void UpdateSummaryPanel()
    {
        if (_designMode || _summaryBox == null) return;
        // ---- جدول نواحی ----
        bool prev = _suppress;
        _suppress = true;
        try
        {
            _zoneGrid.Rows.Clear();
            foreach (var z in _p.Zones)
            {
                var zc = _coverage?.Find(z.Id);
                bool hasReq = zc != null && zc.RequiredPx > 0;
                string pct = zc != null && zc.Samples > 0 ? $"{Fa.Num(zc.Percent, "0.#")}٪" : "—";
                string meetPct = zc != null && zc.Samples > 0 && hasReq ? $"{Fa.Num(zc.MeetsPercent, "0.#")}٪" : "—";
                string levelTxt = hasReq ? zc!.LevelName : "—";
                string state = zc == null ? "در حال محاسبه" : z.PercentDisplay(zc);
                int idx = _zoneGrid.Rows.Add(z.Name, levelTxt, pct, meetPct, state);
                var row = _zoneGrid.Rows[idx];
                row.Tag = z.Id;
                var col = Palette.Parse(z.Color, Theme.Accent);
                row.Cells[0].Style.ForeColor = col;
                row.Cells[0].Style.Font = Theme.UiBold;
                if (zc != null && zc.Samples > 0)
                {
                    bool coneOk = zc.Percent >= 99.95;
                    bool lvlOk = !hasReq || zc.MeetsPercent >= 99.95;
                    bool ok = coneOk && lvlOk;
                    bool required = z.Target100 || hasReq;
                    row.Cells[1].Style.ForeColor = hasReq ? Theme.Ink : Theme.Muted;
                    row.Cells[2].Style.ForeColor = coneOk ? Theme.Ok : (required ? Theme.Danger : Theme.Muted);
                    row.Cells[3].Style.ForeColor = lvlOk ? (hasReq ? Theme.Ok : Theme.Muted) : Theme.Danger;
                    row.Cells[4].Style.ForeColor = ok ? Theme.Ok : (required ? Theme.Danger : Theme.Muted);
                    row.Cells[4].Style.Font = Theme.UiBold;
                }
            }
        }
        finally { _suppress = prev; }

        if (_coverage != null && _coverage.Zones.Count > 0)
        {
            var targets = _p.Zones.Where(z => z.Target100 || Standard.RequiredPx(_p.Settings, z) > 0).ToList();
            bool allOk = targets.Count == 0 || _coverage.Zones.Where(z => targets.Any(t => t.Id == z.ZoneId)).All(z => { var zz = targets.First(t => t.Id == z.ZoneId); return (!zz.Target100 || z.Percent >= 99.95) && (z.RequiredPx <= 0 || z.MeetsPercent >= 99.95); });
            _summaryHeader.Text = $"پوشش: {Fa.Num(_coverage.TotalPercent, "0.#")}٪  |  انطباق سطح: {Fa.Num(_coverage.TotalMeetsPercent, "0.#")}٪  —  مساحت: {Fa.Num(_coverage.TotalAreaM2, "0")} m²";
            _summaryHeader.ForeColor = allOk ? Theme.Ok : Theme.Danger;
        }
        else
        {
            _summaryHeader.Text = "پوشش نواحی هدف — ناحیه‌ای تعریف نشده";
            _summaryHeader.ForeColor = Theme.Muted;
        }

        // ---- خلاصهٔ متنی ----
        _summaryBox.Clear();
        void Line(string text, Color? color = null, bool bold = false, int indent = 0)
        {
            _summaryBox.SelectionIndent = indent;
            _summaryBox.SelectionColor = color ?? Theme.Ink;
            _summaryBox.SelectionFont = bold ? Theme.UiBold : Theme.UiFont;
            _summaryBox.AppendText(text + "\n");
        }

        var s = _summary;
        Line($"دوربین‌ها: {Fa.Num(s.CameraCount, "0")} (فعال: {Fa.Num(s.EnabledCount, "0")}){(s.UnassignedCameras > 0 ? $" — بدون رک: {Fa.Num(s.UnassignedCameras, "0")}" : "")}", bold: true);
        if (s.BrandCounts.Count > 0)
            Line("ترکیب برند: " + string.Join(" + ", s.BrandCounts.Select(kv => $"{Fa.Num(kv.Value, "0")} {kv.Key}")));
        if (s.KindCounts.Count > 0)
            Line("ترکیب نوع نصب: " + string.Join(" + ", s.KindCounts.Select(kv => $"{Fa.Num(kv.Value, "0")} {kv.Key}")));
        Line($"مجموع بار PoE: {Fa.Num(s.TotalPoeWatts, "0.#")} وات  —  مجموع کابل: {Fa.Num(s.TotalCableMeters, "0")} متر");
        Line($"ذخیره‌سازی موردنیاز ({Fa.Num(s.StorageDays, "0")} روز): {Fa.Num(s.TotalStorageTb, "0.#")} ترابایت");
        if (_p.Zones.Count > 0 && _coverage != null)
        {
            Line($"پوشش کل نواحی هدف: {Fa.Num(_coverage.TotalPercent, "0.#")}٪ ({Fa.Num(_coverage.CoveredAreaM2, "0")} از {Fa.Num(_coverage.TotalAreaM2, "0")} m²)");
            Line($"استاندارد کیفیت تصویر: {Standard.RefName(_p.Settings)} — انطباق نواحی با سطح موردنیاز: {Fa.Num(_coverage.TotalMeetsPercent, "0.#")}٪", bold: true);
            foreach (var z in _p.Zones)
            {
                var zc = _coverage.Find(z.Id);
                if (zc == null || zc.Samples == 0) continue;
                bool coneOk = zc.Percent >= 99.95;
                bool hasReq = zc.RequiredPx > 0;
                bool lvlOk = !hasReq || zc.MeetsPercent >= 99.95;
                string t = hasReq
                    ? $"• {z.Name}: {zc.LevelName} ({Fa.Num(zc.RequiredPx, "0")} px/m) — انطباق {Fa.Num(zc.MeetsPercent, "0.#")}٪" + (lvlOk ? " ✓" : " ⚠") + (coneOk ? "" : $" — پوشش مخروطی {Fa.Num(zc.Percent, "0.#")}٪ ⚠")
                    : $"• {z.Name}: پوشش {Fa.Num(zc.Percent, "0.#")}٪" + (coneOk ? " ✓" : " ⚠");
                Line(t, coneOk && lvlOk ? Theme.Ok : Theme.Danger, false, 10);
            }
            foreach (var w in s.CoverageWarnings) Line("⚠ " + w, Theme.Danger);
        }
        _summaryBox.AppendText("\n");

        foreach (var rs in s.Racks)
        {
            var r = rs.Rack;
            Line($"رک {r.Name}" + (string.IsNullOrWhiteSpace(r.Location) ? "" : $" — {r.Location}"), color: Palette.Parse(r.Color, Theme.Ink), bold: true);
            Line($"دوربین: {Fa.Num(rs.CameraCount, "0")}  —  PoE: {Fa.Num(rs.PoeWatts, "0.#")} از {Fa.Num(r.PoeBudgetW, "0")} وات ({Fa.Num(rs.PoeUtilizationPercent, "0")}٪)", indent: 10);
            Line($"پورت PoE: {Fa.Num(rs.PortsUsed, "0")} از {Fa.Num(r.SwitchPoePorts, "0")}  —  کانال NVR: {Fa.Num(rs.EnabledCount, "0")} از {Fa.Num(r.NvrChannels, "0")}", indent: 10);
            Line($"کابل: جمع {Fa.Num(rs.CableSum, "0")} متر — بیشترین {Fa.Num(rs.CableMax, "0")} متر", indent: 10);
            Line($"ذخیره‌سازی: نیاز {Fa.Num(rs.StorageTbNeeded, "0.#")} از {Fa.Num(rs.StorageTbCapacity, "0.#")} ترابایت", indent: 10);
            if (rs.Warnings.Count == 0) Line("✓ وضعیت: مناسب", Theme.Ok, true, 10);
            else foreach (var w in rs.Warnings) Line("⚠ " + w, Theme.Danger, false, 10);
            _summaryBox.AppendText("\n");
        }
        if (s.Racks.Count == 0)
            Line("هنوز رکی تعریف نشده است. با «▣ افزودن رک» روی پلان یک رک بگذارید تا دوربین‌ها به آن متصل شوند.", Theme.Muted);
        if (s.Racks.Count >= 2)
        {
            var a = s.Racks[0].Rack; var b = s.Racks[1].Rack;
            Line($"فاصلهٔ رک {a.Name} تا {b.Name}: ≈ {Fa.Num(Calc.RackLinkMeters(_p, a, b), "0")} متر (مسیر {Fa.Num(_p.Settings.RoutingFactor * 100, "0")}٪ + {Fa.Num(_p.Settings.SlackMeters, "0")} متر پرت)", Theme.Muted);
        }
        _summaryBox.SelectionStart = 0;
        _summaryBox.ScrollToCaret();
    }

    // ======================= کمکی =======================
    private void ShowError(string title, Exception ex)
    {
        MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void ShowHelp()
    {
        string text =
            "راهنمای سریع — استودیو طراحی شبکه و دوربین مداربسته\r\n\r\n" +
            "۱) شروع: «پرونده ← بارگذاری پلان (تصویر یا PDF)» یا «بارگذاری پروژهٔ نمونه (کار شما)».\r\n" +
            "   برای PDF چندصفحه‌ای، شمارهٔ صفحه و سپس عرض واقعی پلان (متر) پرسیده می‌شود (A3 در ۱:۱۰۰ = ۴۲ متر).\r\n\r\n" +
            "۲) افزودن دوربین: ابزار «＋ افزودن دوربین» را بزنید و روی محل نصب در پلان کلیک کنید؛ هر کلیک یک دوربین می‌سازد. Esc = پایان.\r\n\r\n" +
            "۳) چرخاندن دوربین: دوربین را انتخاب کنید، دستگیرهٔ دایره‌ای (＋) جلوی دوربین را بکشید. با Shift گام ۱۵°، یا کلیدهای R / [ / ]، یا دکمه‌های چرخش در بازرس، یا عدد «زاویه دید».\r\n" +
            "   دستگیره‌های مربعی دو طرف مخروط، زاویهٔ دید افقی (FOV) را باز/بسته می‌کنند.\r\n\r\n" +
            "۴) جابه‌جایی: دوربین/رک را بکشید یا با کلیدهای جهت‌دار (Shift = گام بیشتر) جابه‌جا کنید. چرخ ماوس = زوم، کشیدن با دکمهٔ راست/میانی = جابه‌جایی نما.\r\n\r\n" +
            "۵) رک: با «▣ افزودن رک» روی پلان کلیک کنید؛ در بازرس مدل NVR، هارد، سوئیچ PoE و بودجهٔ وات را تنظیم کنید. کابل همهٔ دوربین‌ها خودکار به رک منتسب محاسبه می‌شود.\r\n\r\n" +
            "۶) ناحیهٔ هدف: با «⬠ ترسیم ناحیه» گوشه‌ها را کلیک کنید (کلیک روی نقطهٔ اول / دوبار کلیک / Enter = پایان). درصد پوشش هر ناحیه با راستری‌سازی مخروط‌های دید محاسبه می‌شود؛ «نقاط کور» را روشن کنید تا نقاط بدون پوشش (قرمز) و نقاط زیر سطح کیفی لازم (کهربایی) را ببینید.\r\n" +
            "   سطح کیفیت تصویر: هر ناحیه یک سطح لازم دارد (پیش‌فرض Perceive = ۱۲۵ پیکسل افقی بر متر). استاندارد پیش‌فرض IEC 62676-4:2025 با هفت سطح است: Overview ۲۰، Outline ۴۰، Discern ۸۰، Perceive ۱۲۵، Characterise ۲۵۰، Validate ۵۰۰، Scrutinise ۱۵۰۰. تراکم = HRes ÷ (۲ × d × tan(HFOV÷2))؛ HRes را از دیتاشیت (پیکسل افقی واقعی) وارد کنید یا مدل را از کتابخانه انتخاب کنید. استاندارد قدیمی DORI ۲۰۱۴ هم در تنظیمات پروژه قابل انتخاب است.\r\n\r\n" +
            "۷) دیوار/مانع: با «〰 دیوار/خط مانع» پاره‌خط بکشید؛ دید دوربین‌ها پشت آن قطع می‌شود.\r\n" +
            "   برای ستون، میز یا کنسول از «▦ افزودن مانع (ستون/میز)» استفاده کنید: کلیک و کشیدن = مستطیل مانع، کلیک ساده = ستون ۰٫۸×۰٫۸ متر.\r\n" +
            "   هر مانع دید دوربین‌های مقابلش را می‌بندد؛ مخروط دید پشت مانع بریده می‌شود و نقاط پشت آن به‌عنوان «نقطهٔ کور» در درصد پوشش ناحیه لحاظ می‌شود (لایهٔ «نقاط کور» را روشن کنید تا قرمز ببینید). اندازه/عمق/زاویهٔ مانع را از بازرس تغییر دهید.\r\n\r\n" +
            "۸) خروجی: «⤓ خروجی PDF» چهار صفحه می‌سازد: پلان با لایه‌ها و راهنمای پلان، جدول مشخصات دوربین‌ها، مشخصات رک‌ها + یادداشت‌های اجرایی، و گزارش انطباق با استاندارد کیفیت تصویر (جدول انطباق نواحی، فاصلهٔ هر دوربین تا هر سطح، جدول سطح‌ها و مبنای طراحی).\r\n\r\n" +
            "۹) ذخیره: پروژه در فایل ‎*.cctv.json‎ ذخیره می‌شود (شامل تصویر پلان). Ctrl+Z واگرد، Ctrl+Y ازنو، Delete حذف، Ctrl+E خروجی.";
        using var f = new Form
        {
            Text = "راهنمای سریع",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            ClientSize = new Size(720, 560),
            RightToLeft = RightToLeft.Yes, RightToLeftLayout = true,
            BackColor = Theme.Panel, Font = Theme.UiFont
        };
        var rtb = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Text = text,
            Font = new Font(Theme.FontName, 9.5f),
            BackColor = Theme.Panel,
            RightToLeft = RightToLeft.Yes,
            DetectUrls = false,
            Margin = new Padding(14)
        };
        var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        pnl.Controls.Add(rtb);
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(14, 6, 14, 8), BackColor = Theme.PanelAlt };
        var ok = Theme.Button("بستن", (_, _) => f.Close(), primary: true); ok.Width = 90;
        bottom.Controls.Add(ok);
        f.Controls.Add(pnl); f.Controls.Add(bottom);
        f.ShowDialog(this);
    }
}

public static class ZoneDisplayExtensions
{
    /// <summary>وضعیت ناحیه: پوشش مخروطی ۱۰۰٪ و انطباق با سطح کیفیت موردنیاز</summary>
    public static string PercentDisplay(this Zone z, ZoneCoverage zc)
    {
        if (zc.Samples == 0) return "—";
        bool coneOk = zc.Percent >= 99.95;
        bool hasReq = zc.RequiredPx > 0;
        bool lvlOk = !hasReq || zc.MeetsPercent >= 99.95;
        if (coneOk && lvlOk) return hasReq ? "✓ منطبق" : "✓ کامل";
        if (!coneOk) return (z.Target100 || hasReq) ? "⚠ نقص پوشش" : "ناقص";
        return "⚠ زیر سطح";
    }
}
