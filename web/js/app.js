/* استودیو CCTV وب — منطق برنامه: بوم تعاملی، بازرس، فهرست‌ها، خلاصه، خروجی و فایل‌ها */
(function () {
  'use strict';
  const { Geo, Coverage, Calc, Standard, faNum, faDigits, DEG, RAD } = window.CctvCore;
  const R = window.CctvRender;
  const $ = (id) => document.getElementById(id);
  const FA_DIG = '۰۱۲۳۴۵۶۷۸۹';

  // ============ کمکی‌های DOM ============
  function h(tag, attrs, ...kids) {
    const el = document.createElement(tag);
    if (attrs) for (const k in attrs) {
      const v = attrs[k]; if (v == null || v === false) continue;
      if (k === 'text') el.textContent = v;
      else if (k === 'class') el.className = v;
      else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
      else if (k === 'value' || k === 'checked' || k === 'disabled' || k === 'dir' || k === 'selected') el[k] = v;
      else el.setAttribute(k, v);
    }
    for (const kd of kids.flat(9)) if (kd != null && kd !== false && kd !== '') el.append(kd.nodeType ? kd : document.createTextNode(String(kd)));
    return el;
  }
  function toast(msg, ms) {
    const t = $('toast'); t.textContent = msg; t.classList.remove('hidden');
    clearTimeout(toast._t); toast._t = setTimeout(() => t.classList.add('hidden'), ms || 2600);
  }
  function fmtNum(v) { if (!isFinite(v)) return '0'; return String(Math.round(v * 1000) / 1000); }
  function hexColor(c, fb) { const a = Geo.hexToRgb(c, fb); return '#' + a.map(x => x.toString(16).padStart(2, '0')).join(''); }
  function download(name, blob) {
    const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name; document.body.appendChild(a); a.click();
    setTimeout(() => { URL.revokeObjectURL(a.href); a.remove(); }, 2000);
  }
  function deepClone(o) { return JSON.parse(JSON.stringify(o)); }

  // ============ مدل‌های کتابخانه ============
  const MODELS = [
    { edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD1347G3-LIU', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 4MP — 2.8 mm (FOV ۹۵٫۷°)', mp: 4, hres: 2560, fov: 95.7, range: 9.3, poe: 7.3, bitrate: 4 },
    { edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD1347G3-LIU', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 4MP — 4 mm (FOV ۷۹٫۶°)', mp: 4, hres: 2560, fov: 79.6, range: 12.3, poe: 7.3, bitrate: 4 },
    { edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD2387G3-LI(2U)Y', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 8MP — 2.8 mm (FOV ۱۰۸٫۸°)', mp: 8, hres: 3840, fov: 108.8, range: 11, poe: 11, bitrate: 6 },
    { edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD2387G3-LI(2U)Y', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 8MP — 4 mm (FOV ۹۳٫۳°)', mp: 8, hres: 3840, fov: 93.3, range: 14.5, poe: 11, bitrate: 6 },
    { edition: '۲۰۲۵', brand: 'داهوا', model: 'IPC-HDBW3449R-ZAS-IL', kind: 'دام سقفی', lens: 'WizSense 3 4MP — 2.7–13.5 mm موتورایز (FOV ۱۰۴–۲۹°)', mp: 4, hres: 2688, fov: 100, range: 9, poe: 11.0, bitrate: 4, zoom: [2.7, 13.5], fovr: [29, 104] },
    { edition: '۲۰۲۵', brand: 'داهوا', model: 'IPC-HDBW3849R-ZAS-IL', kind: 'دام سقفی', lens: 'WizSense 3 8MP — 2.7–13.5 mm موتورایز (FOV ۱۱۴–۳۲°)', mp: 8, hres: 3840, fov: 100, range: 12.9, poe: 11.3, bitrate: 6, zoom: [2.7, 13.5], fovr: [32, 114] },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2347G2-LU', kind: 'تورنت سقفی', lens: 'ColorVu 4MP — 2.8 mm', mp: 4, fov: 108, range: 10, poe: 5.5 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2347G2-LU', kind: 'تورنت سقفی', lens: 'ColorVu 4MP — 4 mm', mp: 4, fov: 84, range: 16, poe: 5.5 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2387G2-LU', kind: 'تورنت سقفی', lens: 'ColorVu 8MP — 2.8 mm', mp: 8, fov: 106, range: 10, poe: 7 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2143G2-I', kind: 'دام سقفی', lens: 'AcuSense 4MP — 2.8 mm', mp: 4, fov: 104, range: 10, poe: 6 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2T47G2-L', kind: 'بولت', lens: 'ColorVu 4MP — 4 mm', mp: 4, fov: 84, range: 18, poe: 6.5 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2T87G2-L', kind: 'بولت', lens: 'ColorVu 8MP — 4 mm', mp: 8, fov: 82, range: 18, poe: 8 },
    { brand: 'هایک‌ویژن', model: 'DS-2DE4A425IW-DE', kind: 'دام PTZ', lens: 'PTZ 4MP — 4.8–120 mm (۲۵×)', mp: 4, fov: 58, range: 30, poe: 12 },
    { brand: 'داهوا', model: 'IPC-HDBW5442E-ZE', kind: 'دام سقفی', lens: 'WizMind 4MP — 2.7–12 mm موتورایز', mp: 4, fov: 95, range: 10, poe: 9 },
    { brand: 'داهوا', model: 'IPC-HDBW5442E-ZE', kind: 'دام سقفی', lens: 'WizMind 4MP — 2.8 mm', mp: 4, fov: 106, range: 10, poe: 7 },
    { brand: 'داهوا', model: 'IPC-HDBW5842E-ZE', kind: 'دام سقفی', lens: 'WizMind 8MP — 2.7–12 mm موتورایز', mp: 8, fov: 95, range: 10, poe: 10 },
    { brand: 'داهوا', model: 'IPC-HDW2431T-AS-S2', kind: 'تورنت سقفی', lens: '4MP — 2.8 mm', mp: 4, fov: 104, range: 10, poe: 5.5 },
    { brand: 'داهوا', model: 'IPC-HDBW2431E-S-S2', kind: 'دام سقفی', lens: '4MP — 2.8 mm', mp: 4, fov: 102, range: 10, poe: 5.5 },
    { brand: 'داهوا', model: 'IPC-HFW5442E-ZE', kind: 'بولت', lens: 'WizMind 4MP — 2.7–12 mm موتورایز', mp: 4, fov: 95, range: 16, poe: 9.5 },
    { brand: 'داهوا', model: 'IPC-EBW81242', kind: 'فیش‌آی ۳۶۰°', lens: 'فیش‌آی 12MP — 1.98 mm', mp: 12, fov: 360, range: 6, poe: 10, fisheye: true },
    { brand: 'داهوا', model: 'SD49425XB-HNR', kind: 'دام PTZ', lens: 'PTZ 4MP — 4.8–120 mm (۲۵×)', mp: 4, fov: 58, range: 30, poe: 13 },
  ];
  const RACK_COLORS = ['#2e7d32', '#6a1b9a', '#b45309', '#0f766e', '#be123c', '#1d4ed8'];
  const ZONE_COLORS = ['#0ea5e9', '#14b8a6', '#a855f7', '#f59e0b', '#22c55e', '#ef4444'];
  const CAM_COLORS = ['#e8590c', '#1565c0', '#2e7d32', '#6a1b9a', '#c62828', '#00838f', '#ad1457', '#4e342e'];
  const OB_KINDS = ['ستون', 'میز', 'کنسول / بار', 'گیشه / صندوق', 'دیوار کوتاه / تیغه', 'گیاه / المان دکور', 'سایر'];

  // ============ وضعیت ============
  let project = null;
  let planImg = null;
  let coverage = null;
  let summary = null;
  let mode = 'select';
  let selectedId = null, selectedKind = null;
  let layers = { cones: true, dori: false, cables: true, zones: true, blind: false, labels: true, walls: true, obstacles: true };
  let view = { zoom: 0.2, offX: 0, offY: 0, fit: true };
  let dirty = false;
  let undoStack = [], redoStack = [], editTag = '', editTime = 0;
  let draft = { zone: [], wall: null, obstacle: null };
  let drag = null;
  let mousePlan = null, spaceDown = false, mouseScreen = { x: 0, y: 0 };
  let covTimer = null;
  let liveUpdaters = [];
  let fileForPlanReplace = null;

  const canvas = $('planCanvas');
  const ctx = canvas.getContext('2d');
  const dpr = () => Math.min(2, window.devicePixelRatio || 1);

  // ============ مدل: نرمال‌سازی ============
  function normalize(p) {
    p.Cameras = p.Cameras || []; p.Racks = p.Racks || []; p.Zones = p.Zones || []; p.Walls = p.Walls || []; p.Obstacles = p.Obstacles || [];
    p.ScheduleNotes = p.ScheduleNotes || []; p.ExecNotes = p.ExecNotes || []; p.LegendNotes = p.LegendNotes || []; p.StandardNotes = p.StandardNotes || [];
    p.RackConnectionNote = p.RackConnectionNote || ''; p.Settings = p.Settings || {}; p.Equipment = p.Equipment;
    const s = p.Settings;
    Object.assign(s, Object.assign({ RoutingFactor: 1.3, SlackMeters: 5, MaxCableMeters: 90, StorageDays: 30, SampleSpacingMeters: 0.1, MaxPoeUtilization: 0.8, DetectPxPerM: 25, ObservePxPerM: 62.5, RecognizePxPerM: 125, IdentifyPxPerM: 250, Standard: Standard.ID_2025 }, s));
    if (!s.Standard) s.Standard = Standard.ID_2025;
    for (const c of p.Cameras) {
      if (!c.Id) c.Id = Calc.newId();
      if (!c.Color) c.Color = '#e8590c';
      if (c.RackId == null) c.RackId = '';
      if (!(c.Fov > 0)) c.Fov = 110; if (!(c.RangeMeters > 0)) c.RangeMeters = 8; if (!(c.Megapixels > 0)) c.Megapixels = 4;
      if (!(c.BitrateMbps > 0)) c.BitrateMbps = 3; if (!(c.PoeWatts > 0)) c.PoeWatts = 6; if (!(c.MountHeight > 0)) c.MountHeight = 3;
      if (c.TiltDown == null) c.TiltDown = 0; if (c.Enabled == null) c.Enabled = true; if (c.CableOverride == null) c.CableOverride = null;
      if (!(c.HRes > 0)) c.HRes = 0;
    }
    for (const r of p.Racks) {
      if (!r.Id) r.Id = Calc.newId(); if (!r.Color) r.Color = '#2e7d32'; r.Equipment = r.Equipment || [];
      if (!(r.RackUnits > 0)) r.RackUnits = 24; if (!(r.SwitchPoePorts > 0)) r.SwitchPoePorts = 8; if (!(r.NvrChannels > 0)) r.NvrChannels = 8;
    }
    for (const z of p.Zones) {
      if (!z.Id) z.Id = Calc.newId(); if (!z.Color) z.Color = '#0ea5e9'; z.Points = z.Points || []; if (z.Target100 == null) z.Target100 = true; if (!z.Level) z.Level = 'perceive';
    }
    for (const w of p.Walls) if (!w.Id) w.Id = Calc.newId();
    for (const o of p.Obstacles) {
      if (!o.Id) o.Id = Calc.newId(); if (!o.Color) o.Color = '#475569'; if (!o.Kind) o.Kind = 'ستون';
      if (!(o.Width > 0)) o.Width = 0.6; if (!(o.Depth > 0)) o.Depth = 0.6; if (o.Angle == null) o.Angle = 0;
    }
    return p;
  }

  // ============ تاریخچه (واگرد/ازنو) ============
  function snapshot() { const c = Object.assign({}, project); c.PlanImageBase64 = ''; return JSON.stringify(c); }
  function restoreSnap(s, base) { const o = JSON.parse(s); o.PlanImageBase64 = base ? base.PlanImageBase64 : ''; return normalize(o); }
  function pushUndo() { undoStack.push(snapshot()); if (undoStack.length > 80) undoStack.shift(); redoStack.length = 0; }
  function beginEdit(tag) { const now = performance.now(); if (editTag !== tag || now - editTime > 1300) pushUndo(); editTag = tag; editTime = now; }
  function undo() {
    if (!undoStack.length) { toast('چیزی برای واگرد نیست.'); return; }
    redoStack.push(snapshot()); project = restoreSnap(undoStack.pop(), project); afterHistory('واگرد انجام شد.');
  }
  function redo() {
    if (!redoStack.length) { toast('چیزی برای ازنو نیست.'); return; }
    undoStack.push(snapshot()); project = restoreSnap(redoStack.pop(), project); afterHistory('ازنو انجام شد.');
  }
  function afterHistory(msg) {
    if (selectedId && !findItem(selectedId)) { selectedId = null; selectedKind = null; }
    coverage = null; draft = { zone: [], wall: null, obstacle: null };
    dirty = true; refreshAll(); scheduleCoverage(); setHint(msg);
  }
  function findItem(id) {
    if (project.Cameras.some(c => c.Id === id)) return 'cam';
    if (project.Racks.some(r => r.Id === id)) return 'rack';
    if (project.Zones.some(z => z.Id === id)) return 'zone';
    if (project.Walls.some(w => w.Id === id)) return 'wall';
    if (project.Obstacles.some(o => o.Id === id)) return 'obstacle';
    return null;
  }

  // ============ نمایش / انتخاب ============
  function selectedCamera() { return selectedKind === 'cam' ? project.Cameras.find(c => c.Id === selectedId) : null; }
  function selectedRack() { return selectedKind === 'rack' ? project.Racks.find(r => r.Id === selectedId) : null; }
  function selectedZone() { return selectedKind === 'zone' ? project.Zones.find(z => z.Id === selectedId) : null; }
  function selectedObstacle() { return selectedKind === 'obstacle' ? project.Obstacles.find(o => o.Id === selectedId) : null; }
  function select(id, kind, quiet) {
    selectedId = kind ? id : null; selectedKind = kind ? kind : null;
    renderInspector(); renderLists(); render();
    if (!quiet) setHint(hintForMode());
  }
  function setMode(m) {
    mode = m; draft = { zone: [], wall: null, obstacle: null };
    canvas.style.cursor = m === 'select' ? 'default' : 'crosshair';
    refreshToolbar(); setHint(hintForMode()); render(); canvas.focus();
  }
  function hintForMode() {
    switch (mode) {
      case 'camera': return 'افزودن دوربین: روی محل نصب در پلان کلیک کنید. هر کلیک یک دوربین جدید می‌سازد. (Esc = پایان)';
      case 'rack': return 'افزودن رک: روی محل رک در پلان کلیک کنید. (Esc = پایان)';
      case 'zone': return `ترسیم ناحیه: نقاط گوشهٔ ناحیه را کلیک کنید — کلیک روی نقطهٔ اول، دوبار کلیک، Enter یا کلیک راست = پایان (${faNum(draft.zone.length, '0')} نقطه)`;
      case 'wall': return 'دیوار/خط مانع: کلیک کنید، بکشید و رها کنید تا پاره‌خط مانع ساخته شود (دید دوربین‌ها پشت آن قطع می‌شود).';
      case 'obstacle': return 'افزودن مانع (ستون / میز / کنسول): کلیک و کشیدن = مستطیل مانع، کلیک ساده = ستون ۰٫۸×۰٫۸ متر. دید دوربین پشت مانع قطع و نقطهٔ کور پشت آن در پوشش لحاظ می‌شود.';
      default: return 'حالت انتخاب: کلیک روی دوربین/رک/ناحیه/مانع برای انتخاب، کشیدن برای جابه‌جایی، دستگیرهٔ دایره‌ای برای چرخش (Shift = گام ۱۵°) و دستگیره‌های مربعی برای باز/بستهٔ زاویه دید. چرخ ماوس = زوم، کشیدن با دکمهٔ راست/میانی = جابه‌جایی نما. Delete حذف، Ctrl+Z واگرد.';
    }
  }
  function setHint(t) { $('stHint').textContent = t; }

  // ============ تبدیل مختصات و نما ============
  function fitView() {
    if (!project || !(project.PlanWidth > 0)) return;
    const w = canvas.clientWidth, h = canvas.clientHeight; if (w < 50 || h < 50) return;
    view.zoom = Math.max(0.01, Math.min((w - 24) / project.PlanWidth, (h - 24) / project.PlanHeight));
    view.offX = (w - project.PlanWidth * view.zoom) / 2; view.offY = (h - project.PlanHeight * view.zoom) / 2; view.fit = true;
  }
  function toScreen(x, y) { return { x: view.offX + x * view.zoom, y: view.offY + y * view.zoom }; }
  function toPlan(sx, sy) { return { X: (sx - view.offX) / view.zoom, Y: (sy - view.offY) / view.zoom }; }
  function zoomAt(sx, sy, factor) {
    const nz = Math.max(0.02, Math.min(8, view.zoom * factor)), k = nz / view.zoom;
    view.offX = sx - (sx - view.offX) * k; view.offY = sy - (sy - view.offY) * k; view.zoom = nz; view.fit = false; render();
  }
  const ui = () => Math.min(2, window.devicePixelRatio || 1);
  function camRadiusPx() { return Math.max(46 * (project.PlanWidth / 5953) * view.zoom, 8 * ui()); }
  function rotateHandle(c) { const cen = toScreen(c.X, c.Y), Rr = camRadiusPx(), a = c.Angle * DEG; return { x: cen.x + Math.cos(a) * (Rr + 30 * ui()), y: cen.y + Math.sin(a) * (Rr + 30 * ui()) }; }
  function fovHandle(c, sg) { const cen = toScreen(c.X, c.Y), Rr = camRadiusPx(), a = (c.Angle + sg * c.Fov / 2) * DEG; return { x: cen.x + Math.cos(a) * (Rr + 16 * ui()), y: cen.y + Math.sin(a) * (Rr + 16 * ui()) }; }
  function rackHalf() { const unit = project.PlanWidth / 5953; return { w: Math.max(124 * unit * view.zoom, 22 * ui()) / 2, h: Math.max(156 * unit * view.zoom, 28 * ui()) / 2 }; }
  function hitRack(sx, sy) {
    const hf = rackHalf();
    for (let i = project.Racks.length - 1; i >= 0; i--) {
      const r = project.Racks[i], c = toScreen(r.X, r.Y);
      if (Math.abs(sx - c.x) <= hf.w + 2 && Math.abs(sy - c.y) <= hf.h + 2) return r;
    }
    return null;
  }

  // ============ رندر بوم ============
  function render() {
    const cw = canvas.clientWidth, ch = canvas.clientHeight; if (!cw || !ch) return;
    const k = dpr();
    if (canvas.width !== Math.round(cw * k) || canvas.height !== Math.round(ch * k)) { canvas.width = Math.round(cw * k); canvas.height = Math.round(ch * k); }
    ctx.setTransform(k, 0, 0, k, 0, 0);
    ctx.clearRect(0, 0, cw, ch);
    ctx.fillStyle = '#cbd5e1'; ctx.fillRect(0, 0, cw, ch);
    const hasPlan = project && project.PlanWidth > 0 && project.PlanHeight > 0;
    $('emptyState').classList.toggle('hidden', !!hasPlan);
    if (!hasPlan) return;
    if (view.fit) fitView();
    const dest = { x: view.offX, y: view.offY, w: project.PlanWidth * view.zoom, h: project.PlanHeight * view.zoom };
    R.drawPlan(ctx, project, planImg, dest, {
      showCones: layers.cones, showDori: layers.dori, showCables: layers.cables, showZones: layers.zones, showWalls: layers.walls, showObstacles: layers.obstacles,
      showLabels: layers.labels, showBlind: layers.blind, showHandles: selectedKind === 'cam' && !!selectedId, forExport: false,
      selectedId, selectedKind, coverage, uiScale: ui()
    });
    drawDrafts();
  }
  function drawDrafts() {
    const u = ui();
    if (draft.zone.length) {
      ctx.save();
      const pts = draft.zone.map(q => toScreen(q.X, q.Y));
      if (mousePlan) pts.push(toScreen(mousePlan.X, mousePlan.Y));
      if (pts.length >= 3) { ctx.beginPath(); pts.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)); ctx.closePath(); ctx.fillStyle = 'rgba(37,99,235,0.12)'; ctx.fill(); }
      ctx.beginPath(); pts.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)); ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2; ctx.setLineDash([6, 4]); ctx.stroke(); ctx.setLineDash([]);
      ctx.fillStyle = '#2563eb'; draft.zone.forEach(q => { const p = toScreen(q.X, q.Y); ctx.beginPath(); ctx.arc(p.x, p.y, 4 * u, 0, Math.PI * 2); ctx.fill(); });
      ctx.restore();
    }
    if (draft.wall) {
      const a = toScreen(draft.wall.X1, draft.wall.Y1), b = toScreen(draft.wall.X2, draft.wall.Y2);
      ctx.save(); ctx.strokeStyle = '#1e293b'; ctx.lineWidth = 3; ctx.lineCap = 'round'; ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke(); ctx.restore();
    }
    if (draft.obstacle) {
      const a = toScreen(draft.obstacle.X1, draft.obstacle.Y1), b = toScreen(draft.obstacle.X2, draft.obstacle.Y2);
      const x = Math.min(a.x, b.x), y = Math.min(a.y, b.y), w = Math.abs(b.x - a.x), hh = Math.abs(b.y - a.y);
      ctx.save(); ctx.fillStyle = 'rgba(71,85,105,0.35)'; ctx.fillRect(x, y, w, hh);
      ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2; ctx.setLineDash([6, 4]); ctx.strokeRect(x, y, w, hh); ctx.setLineDash([]);
      const wm = Math.abs(draft.obstacle.X2 - draft.obstacle.X1) * project.MetersPerPixel, hm = Math.abs(draft.obstacle.Y2 - draft.obstacle.Y1) * project.MetersPerPixel;
      ctx.font = 'bold 12px Tahoma'; ctx.direction = 'rtl'; ctx.textAlign = 'right'; ctx.fillStyle = '#0f172a'; ctx.textBaseline = 'bottom';
      ctx.fillText(`${faNum(wm, '0.##')} × ${faNum(hm, '0.##')} متر`, x + w, y - 4);
      ctx.restore();
    }
  }

  // ============ ویرایش: پس از تغییر ============
  function afterEdit(opts) {
    opts = opts || {};
    dirty = true; updateTitle();
    summary = Calc.buildSummary(project, coverage);
    renderSummary(); renderLists(); renderStatus(); render(); scheduleCoverage();
    if (opts.rebuild) renderInspector(); else refreshLive();
  }
  function afterEditLight() {
    dirty = true; updateTitle();
    summary = Calc.buildSummary(project, coverage);
    renderSummary(); renderStatus(); render(); scheduleCoverage();
  }
  function refreshLive() { for (const f of liveUpdaters) { try { f(); } catch (e) { /* ignore */ } } }

  // ============ محاسبهٔ پوشش ============
  function scheduleCoverage() { clearTimeout(covTimer); $('busyBadge').classList.remove('hidden'); covTimer = setTimeout(runCoverage, 220); }
  function runCoverage() {
    if (!project) return;
    if (!project.Zones.length) { coverage = { zones: [], find() { return undefined; }, totalPercent: 0, totalAreaM2: 0, coveredAreaM2: 0 }; onCoverage(); return; }
    setTimeout(() => {
      try { coverage = Coverage.computeZones(project); } catch (e) { console.error(e); }
      onCoverage();
    }, 10);
  }
  function onCoverage() {
    $('busyBadge').classList.add('hidden');
    summary = Calc.buildSummary(project, coverage);
    renderSummary(); renderStatus(); render();
    if (selectedKind === 'zone' || selectedKind === 'obstacle') renderInspector();
  }

  // ============ نوار ابزار ============
  function buildToolbar() {
    const tb = $('toolbar'); tb.innerHTML = '';
    const b = (text, title, onClick, cls) => h('button', { class: 'btn ' + (cls || ''), title: title || text, text, onclick: onClick });
    // ابزارها
    const tools = [['select', '● انتخاب'], ['camera', '＋ افزودن دوربین'], ['rack', '▣ افزودن رک'], ['zone', '⬠ ترسیم ناحیه'], ['wall', '〰 دیوار/خط مانع'], ['obstacle', '▦ افزودن مانع (ستون/میز)']];
    tb.innerHTML = '';
    tb.append(b('＋ پروژهٔ جدید', 'پروژهٔ خالی جدید', () => newProject()), b('📂 باز کردن', 'باز کردن پروژه (‎*.cctv.json‎)', () => $('fileProject').click()),
      b('💾 ذخیره', 'ذخیرهٔ پروژه (Ctrl+S)', () => saveProject()), b('🖼 بارگذاری پلان', 'بارگذاری تصویر یا PDF پلان', () => $('filePlan').click()),
      b('★ پروژهٔ نمونه', 'باز کردن نمونهٔ کار شما', () => loadSample(true)), b('⤓ خروجی PDF', 'خروجی: پلان + جدول دوربین‌ها + رک‌ها + گزارش انطباق (Ctrl+E)', () => openExport(), 'primary'), h('span', { class: 'sep' }));
    for (const [m, t] of tools) { const el = b(t, '', () => setMode(m)); el.dataset.tool = m; tb.append(el); }
    tb.append(h('span', { class: 'sep' }));
    const layerDefs = [['cones', 'پوشش (FOV)', 'نمایش مخروط دید دوربین‌ها'], ['dori', 'سطوح', 'نوارهای سطح کیفیت تصویر (IEC 62676-4:2025: Overview تا Scrutinise)'], ['cables', 'کابل', 'مسیر کابل Cat6 تا رک'], ['zones', 'نواحی', 'نواحی هدف و درصد پوشش'],
      ['blind', 'نقاط کور', 'نقاط بدون پوشش (قرمز) و نقاط زیر سطح کیفی لازم (کهربایی) در نواحی'], ['labels', 'برچسب‌ها', 'کد دوربین‌ها و نام رک‌ها'], ['walls', 'دیوارها', 'دیوارها/خطوط مانع']];
    for (const [k, t, tip] of layerDefs) { const el = b(t, tip, () => { layers[k] = !layers[k]; refreshToolbar(); render(); }); el.dataset.layer = k; tb.append(el); }
    tb.append(h('span', { class: 'sep' }));
    tb.append(b('↶ واگرد', 'Ctrl+Z', undo), b('↷ ازنو', 'Ctrl+Y', redo), b('؟ راهنما', 'راهنمای سریع', showHelp));
  }
  function refreshToolbar() {
    document.querySelectorAll('#toolbar [data-tool]').forEach(el => el.classList.toggle('active', el.dataset.tool === mode));
    document.querySelectorAll('#toolbar [data-layer]').forEach(el => el.classList.toggle('active', !!layers[el.dataset.layer]));
  }

  // ============ بازرس (Inspector) ============
  function row(label, ctrl, tall) { return h('div', { class: 'row' + (tall ? ' tall' : '') }, h('label', { text: label }), ctrl); }
  function section(t) { return h('div', { class: 'insp-sec', text: t }); }
  function hint(t) { return h('div', { class: 'hint', text: t }); }
  function info(t, cls) { return h('div', { class: 'info ' + (cls || ''), text: t }); }
  function btnRow(...bs) { return h('div', { class: 'btn-row' }, ...bs); }
  function btn(text, onClick, cls) { return h('button', { class: 'btn small ' + (cls || ''), text, onclick: onClick }); }
  function textRow(label, value, tag, apply, opts) {
    opts = opts || {};
    let el;
    if (opts.multiline) { el = h('textarea', { class: 'ctrl', dir: 'auto', rows: opts.rows || 3 }); el.value = value || ''; }
    else { el = h('input', { class: 'ctrl', type: 'text', dir: 'auto', value: value || '' }); }
    el.addEventListener('input', () => { beginEdit(tag); apply(el.value); afterEdit(); });
    return row(label, el, !!opts.multiline);
  }
  function numRow(label, value, min, max, step, tag, apply, opts) {
    opts = opts || {};
    const inp = h('input', { class: 'ctrl', dir: 'ltr', type: 'number', min: fmtNum(min), max: fmtNum(max), step: fmtNum(step), value: fmtNum(value) });
    inp.addEventListener('input', () => { const v = parseFloat(inp.value); if (!isFinite(v)) return; beginEdit(tag); apply(Math.min(max, Math.max(min, v))); afterEdit(); });
    inp.addEventListener('change', () => { const v = parseFloat(inp.value); if (!isFinite(v)) { inp.value = fmtNum(value); return; } inp.value = fmtNum(Math.min(max, Math.max(min, v))); });
    if (opts.live) liveUpdaters.push(() => { if (document.activeElement !== inp) inp.value = fmtNum(opts.live()); });
    return row(label, inp);
  }
  function selectRow(label, options, value, tag, apply, rebuild) {
    const sel = h('select', { class: 'ctrl' });
    const opts = options.slice(); if (!opts.includes(value)) opts.unshift(value || '—');
    opts.forEach(o => sel.append(h('option', { value: o, text: o })));
    sel.value = value || '';
    sel.addEventListener('change', () => { beginEdit(tag); apply(sel.value); editTag = ''; afterEdit({ rebuild: rebuild !== false }); });
    return row(label, sel);
  }
  function checkRow(label, checked, tag, apply, rebuild) {
    const inp = h('input', { type: 'checkbox' }); inp.checked = !!checked;
    inp.addEventListener('change', () => { beginEdit(tag); apply(inp.checked); editTag = ''; afterEdit({ rebuild: !!rebuild }); });
    return row(label, h('label', { class: 'chk' }, inp));
  }
  function colorRow(label, value, tag, apply, rebuild) {
    const inp = h('input', { type: 'color', class: 'color-swatch', value: hexColor(value, [232, 89, 12]) });
    inp.addEventListener('input', () => { beginEdit(tag); apply(inp.value); afterEdit({ rebuild: rebuild !== false }); });
    return row(label, inp);
  }
  function headDot(color, text) { return h('div', { class: 'insp-head' }, h('span', { class: 'insp-dot', style: `background:${Geo.rgb(color, [37, 99, 235])}` }), h('span', { class: 'insp-title', text })); }
  function backBtn() { return btn('← تنظیمات پروژه', () => select(null, null)); }

  function renderInspector() {
    const box = $('inspectorTab'); box.innerHTML = ''; liveUpdaters = [];
    if (!project) return;
    let el;
    if (selectedKind === 'cam' && selectedCamera()) el = inspectorCamera(selectedCamera());
    else if (selectedKind === 'rack' && selectedRack()) el = inspectorRack(selectedRack());
    else if (selectedKind === 'zone' && selectedZone()) el = inspectorZone(selectedZone());
    else if (selectedKind === 'wall' && project.Walls.some(w => w.Id === selectedId)) el = inspectorWall();
    else if (selectedKind === 'obstacle' && selectedObstacle()) el = inspectorObstacle(selectedObstacle());
    else el = inspectorProject();
    box.append(el);
    box.scrollTop = 0;
  }

  // ---------- بازرس دوربین ----------
  function inspectorCamera(c) {
    const id = c.Id, wrap = h('div');
    wrap.append(headDot(c.Color, `دوربین ${c.Code}` + (c.Enabled ? '' : ' (غیرفعال)')));
    wrap.append(section('مشخصات'));
    wrap.append(textRow('کد:', c.Code, id + ':code', v => { c.Code = v.trim(); }));
    wrap.append(textRow('نام / محل نصب:', c.Name, id + ':name', v => { c.Name = v; }, { multiline: true, rows: 2 }));
    wrap.append(textRow('کاربرد و پوشش:', c.Purpose, id + ':purpose', v => { c.Purpose = v; }, { multiline: true, rows: 2 }));
    wrap.append(textRow('برند:', c.Brand, id + ':brand', v => { c.Brand = v; }));
    wrap.append(textRow('مدل:', c.Model, id + ':model', v => { c.Model = v; }));
    wrap.append(btnRow(btn('کتابخانهٔ مدل‌ها...', async () => {
      const m = await openModelLibrary();
      if (!m) return;
      beginEdit(id + ':model'); editTag = '';
      c.Brand = m.brand; c.Model = m.model; c.Kind = m.kind; c.Lens = m.lens; c.Megapixels = m.mp; c.PoeWatts = m.poe;
      if (m.hres > 0) c.HRes = m.hres;
      if (m.bitrate > 0) c.BitrateMbps = m.bitrate;
      if (m.range > 0) c.RangeMeters = m.range;
      if (m.fisheye) { c.Fov = 360; c.Kind = 'فیش‌آی ۳۶۰°'; } else if (m.fov > 0) c.Fov = m.fov;
      afterEdit({ rebuild: true }); toast(`مدل ${m.model} اعمال شد.`);
    })));
    wrap.append(selectRow('نوع نصب:', ['تورنت سقفی', 'دام سقفی', 'بولت', 'دام PTZ', 'فیش‌آی ۳۶۰°'], c.Kind, id + ':kind', v => {
      c.Kind = v; if (v.includes('فیش')) c.Fov = 360; else if (Coverage.isFisheye(c) && v !== 'فیش‌آی ۳۶۰°') c.Fov = 110;
    }));
    wrap.append(textRow('لنز / حسگر:', c.Lens, id + ':lens', v => { c.Lens = v; }));
    wrap.append(colorRow('رنگ:', c.Color, id + ':color', v => { c.Color = v; }, false));
    const rackName = (Calc.rackOf(project, c) || {}).Name;
    wrap.append(selectRow('رک مربوطه:', ['— بدون رک —', ...project.Racks.map(r => 'رک ' + r.Name)], rackName ? 'رک ' + rackName : '— بدون رک —', id + ':rack', v => {
      const rack = project.Racks.find(r => 'رک ' + r.Name === v); c.RackId = rack ? rack.Id : ''; if (rack) c.Color = rack.Color; editTag = '';
    }));
    wrap.append(checkRow('دوربین فعال است (در پوشش و محاسبات لحاظ شود)', c.Enabled, id + ':enabled', v => { c.Enabled = v; editTag = ''; }, false));

    wrap.append(section('جانمایی و زاویه دید'));
    wrap.append(numRow('زاویه دید (°):', c.Angle, 0, 359.9, 5, id + ':angle', v => { c.Angle = Geo.norm360(v); }, { live: () => Math.round(Geo.norm360(c.Angle) * 10) / 10 }));
    const mk = (txt, d) => btn(txt, () => { beginEdit(id + ':rot'); c.Angle = Geo.norm360(c.Angle + d); afterEdit(); refreshLive(); });
    wrap.append(btnRow(mk('−45°', -45), mk('−15°', -15), mk('+15°', 15), mk('+45°', 45)));
    wrap.append(hint('همچنین می‌توانید دستگیرهٔ دایره‌ای جلوی دوربین را روی پلان بچرخانید (Shift = گام ۱۵°) یا کلید R را بزنید.'));
    wrap.append(numRow('زاویه دید افقی FOV (°):', c.Fov, 15, 360, 5, id + ':fov', v => { c.Fov = v; }, { live: () => Math.round(c.Fov * 10) / 10 }));
    wrap.append(numRow('برد مفید پوشش (متر):', c.RangeMeters, 0.5, 150, 0.5, id + ':range', v => { c.RangeMeters = v; }));
    wrap.append(numRow('ارتفاع نصب (متر):', c.MountHeight, 0.5, 20, 0.1, id + ':mount', v => { c.MountHeight = v; }));
    wrap.append(numRow('شیب رو به پایین (°):', c.TiltDown, 0, 80, 1, id + ':tilt', v => { c.TiltDown = v; }));
    wrap.append(hint('شیب ۰ = پوشش از پایهٔ نصب تا انتهای برد. با شیب بیشتر از صفر، ناحیهٔ کور پایه (زیر دوربین) محاسبه و از پوشش کم می‌شود.'));
    wrap.append(info(cameraInfo(c)));

    wrap.append(section('شبکه و ضبط'));
    wrap.append(numRow('مگاپیکسل:', c.Megapixels, 1, 60, 1, id + ':mp', v => { c.Megapixels = Math.round(v); }));
    wrap.append(numRow('پیکسل افقی حسگر (HRes):', c.HRes || 0, 0, 16000, 32, id + ':hres', v => { c.HRes = Math.round(v); }));
    wrap.append(hint('۰ = محاسبهٔ خودکار از مگاپیکسل (نسبت ۱۶:۹). تراکم پیکسل بر متر (px/m) و انطباق با سطح کیفیت از روی «HRes ÷ عرض صحنه» محاسبه می‌شود.'));
    wrap.append(numRow('بیت‌ریت (Mbps):', c.BitrateMbps, 0.5, 100, 0.5, id + ':bitrate', v => { c.BitrateMbps = v; }));
    wrap.append(numRow('توان PoE (وات):', c.PoeWatts, 0, 90, 0.5, id + ':poe', v => { c.PoeWatts = v; }));
    wrap.append(numRow('طول کابل دستی (متر):', c.CableOverride || 0, 0, 500, 1, id + ':cable', v => { c.CableOverride = v > 0 ? v : null; }));
    const rackNow = Calc.rackOf(project, c), autoCab = Calc.cableMeters(project, c, rackNow);
    wrap.append(hint(c.CableOverride > 0 ? `طول دستی فعال است. (محاسبهٔ خودکار: ≈ ${faNum(autoCab, '0')} متر)` : `۰ = محاسبهٔ خودکار بر اساس فاصله تا رک: ≈ ${faNum(autoCab, '0')} متر (مسیر ${faNum(project.Settings.RoutingFactor * 100, '0')}٪ + ${faNum(project.Settings.SlackMeters, '0')} متر پرت)`));

    wrap.append(section('عملیات'));
    wrap.append(btnRow(btn('کپی از دوربین', () => duplicateSelected()), btn('حذف دوربین', () => deleteSelected(), 'danger')));
    wrap.append(btnRow(backBtn()));
    return wrap;
  }
  function cameraInfo(c) {
    const s = project.Settings, lines = [];
    if (Coverage.isFisheye(c)) lines.push(`فیش‌آی ۳۶۰° — برد ${faNum(c.RangeMeters, '0.#')} متر`);
    else {
      lines.push(`زاویهٔ دید ${faNum(c.Fov, '0.#')}° — برد ${faNum(c.RangeMeters, '0.#')} متر`);
      lines.push(`پیکسل افقی ${faNum(Coverage.horizontalPixels(c), '0')} — تراکم در انتهای برد: ${faNum(Coverage.pxPerMeter(c, c.RangeMeters), '0')} px/m`);
      if (Standard.isLegacy(s)) lines.push(`DORI: شناسایی (Identify) تا ${faNum(Coverage.doriDistance(c, s.IdentifyPxPerM), '0.0')} م — تشخیص هویت (Recognise) تا ${faNum(Coverage.doriDistance(c, s.RecognizePxPerM), '0.0')} م — مشاهده (Observe) تا ${faNum(Coverage.doriDistance(c, s.ObservePxPerM), '0.0')} م — کشف (Detect) تا ${faNum(Coverage.doriDistance(c, s.DetectPxPerM), '0.0')} م`);
      else lines.push('سطوح IEC 62676-4:2025: ' + Standard.levels2025.filter(l => l.px >= 125).map(l => `${l.name} (${faNum(l.px, '0')}) تا ${faNum(Coverage.doriDistance(c, l.px), '0.0')} م`).join(' — '));
    }
    const rack = Calc.rackOf(project, c), cable = Calc.cableMeters(project, c, rack);
    lines.push(rack ? `کابل تا رک ${rack.Name}: ≈ ${faNum(cable, '0')} متر` + (cable > s.MaxCableMeters ? `  ⚠ بیش از حد مجاز (${faNum(s.MaxCableMeters, '0')} متر)` : '') : 'رک: بدون رک — کابل محاسبه نمی‌شود');
    if (c.TiltDown > 0.05) { const r = Coverage.radiiMeters(c); lines.push(`ناحیهٔ کور پایه (زیر دوربین): تا شعاع ${faNum(r.inner, '0.#')} متر — پوشش مؤثر از ${faNum(r.inner, '0.#')} تا ${faNum(r.outer, '0.#')} متر`); }
    lines.push(`ذخیره‌سازی این دوربین (${faNum(s.StorageDays, '0')} روز، ${faNum(c.BitrateMbps, '0.#')} Mbps): ≈ ${faNum(Calc.storageTb(c.BitrateMbps, s.StorageDays), '0.#')} ترابایت`);
    return lines.join('\n');
  }

  // ---------- بازرس رک ----------
  function inspectorRack(r) {
    const id = r.Id, wrap = h('div');
    wrap.append(headDot(r.Color, `رک ${r.Name}`));
    wrap.append(section('مشخصات رک'));
    wrap.append(textRow('نام رک:', r.Name, id + ':name', v => { r.Name = v.trim(); }));
    wrap.append(textRow('محل نصب:', r.Location, id + ':loc', v => { r.Location = v; }, { multiline: true, rows: 2 }));
    wrap.append(colorRow('رنگ:', r.Color, id + ':color', v => { r.Color = v; }));
    wrap.append(numRow('اندازهٔ رک (یونیت):', r.RackUnits, 6, 48, 1, id + ':ru', v => { r.RackUnits = Math.round(v); }));
    wrap.append(section('دستگاه ضبط NVR'));
    wrap.append(textRow('مدل NVR:', r.NvrModel, id + ':nvr', v => { r.NvrModel = v; }));
    wrap.append(numRow('تعداد کانال:', r.NvrChannels, 4, 128, 4, id + ':ch', v => { r.NvrChannels = Math.round(v); }));
    wrap.append(numRow('تعداد هارد:', r.HddCount, 0, 16, 1, id + ':hddn', v => { r.HddCount = Math.round(v); }));
    wrap.append(numRow('ظرفیت هر هارد (TB):', r.HddTbEach, 0, 30, 1, id + ':hddtb', v => { r.HddTbEach = v; }));
    wrap.append(section('سوئیچ PoE و تغذیه'));
    wrap.append(textRow('مدل سوئیچ:', r.SwitchModel, id + ':sw', v => { r.SwitchModel = v; }));
    wrap.append(numRow('پورت PoE:', r.SwitchPoePorts, 1, 96, 1, id + ':ports', v => { r.SwitchPoePorts = Math.round(v); }));
    wrap.append(numRow('بودجهٔ PoE (وات):', r.PoeBudgetW, 0, 2000, 5, id + ':budget', v => { r.PoeBudgetW = v; }));
    wrap.append(textRow('UPS:', r.UpsNote, id + ':ups', v => { r.UpsNote = v; }));
    wrap.append(textRow('یادداشت رک:', r.Notes, id + ':notes', v => { r.Notes = v; }, { multiline: true, rows: 2 }));
    wrap.append(section('تجهیزات اضافه (هر خط: نام | مشخصات | تعداد)'));
    const eq = h('textarea', { class: 'ctrl', dir: 'auto', rows: 3 }); eq.value = (r.Equipment || []).map(e => `${e.Name} | ${e.Spec || ''} | ${e.Qty || 1}`).join('\n');
    eq.addEventListener('input', () => {
      beginEdit(id + ':equip'); r.Equipment = [];
      for (const line of eq.value.split(/\r?\n/)) { if (!line.trim()) continue; const p = line.split('|'); const name = (p[0] || '').trim(); if (!name) continue; const q = parseInt((p[2] || '').trim()); r.Equipment.push({ Name: name, Spec: (p[1] || '').trim(), Qty: isFinite(q) && q > 0 ? q : 1 }); }
      afterEdit();
    });
    wrap.append(eq);
    wrap.append(section('وضعیت رک'));
    const rs = summary && summary.racks.find(x => x.rack.Id === r.Id);
    if (rs) {
      wrap.append(info(`دوربین‌های این رک: ${faNum(rs.cameraCount, '0')} (فعال ${faNum(rs.enabledCount, '0')})\nبار PoE: ${faNum(rs.poeWatts, '0.#')} از ${faNum(r.PoeBudgetW, '0')} وات (${faNum(rs.poeUtilizationPercent, '0')}٪)\nپورت PoE: ${faNum(rs.portsUsed, '0')} از ${faNum(r.SwitchPoePorts, '0')} — کانال NVR: ${faNum(rs.enabledCount, '0')} از ${faNum(r.NvrChannels, '0')}\nکابل: جمع ${faNum(rs.cableSum, '0')} متر — بیشترین ${faNum(rs.cableMax, '0')} متر\nذخیره‌سازی (${faNum(project.Settings.StorageDays, '0')} روز): نیاز ${faNum(rs.storageTbNeeded, '0.#')} از ${faNum(rs.storageTbCapacity, '0.#')} ترابایت`));
      if (rs.warnings.length) rs.warnings.forEach(w => wrap.append(info('⚠ ' + w, 'bad'))); else wrap.append(info('✓ وضعیت: مناسب', 'ok'));
    }
    wrap.append(section('عملیات'));
    wrap.append(btnRow(btn('حذف رک', () => deleteSelected(), 'danger'), backBtn()));
    return wrap;
  }

  // ---------- بازرس ناحیه ----------
  function inspectorZone(z) {
    const id = z.Id, wrap = h('div');
    wrap.append(headDot(z.Color, `ناحیهٔ «${z.Name}»`));
    wrap.append(section('مشخصات ناحیه'));
    wrap.append(textRow('نام ناحیه:', z.Name, id + ':name', v => { z.Name = v; }));
    wrap.append(colorRow('رنگ:', z.Color, id + ':color', v => { z.Color = v; }));
    wrap.append(checkRow('پوشش ۱۰۰٪ الزامی است (هشدار در صورت نقص پوشش)', z.Target100, id + ':target', v => { z.Target100 = v; editTag = ''; }));
    const st = project.Settings, lvls = Standard.levelsFor(st);
    const noneLabel = 'بدون الزام سطح کیفی (فقط پوشش مخروطی)';
    const curLv = String(z.Level || '').toLowerCase() === 'none' ? null : Standard.find(st, z.Level);
    const lvLabels = lvls.map(l => Standard.label(l));
    wrap.append(selectRow('سطح کیفیت لازم:', [noneLabel, ...lvLabels], curLv ? Standard.label(curLv) : noneLabel, id + ':level', v => {
      if (v === noneLabel) z.Level = 'none'; else { const i = lvLabels.indexOf(v); z.Level = i >= 0 ? lvls[i].key : 'perceive'; }
      editTag = '';
    }, true));
    wrap.append(section('پوشش و انطباق ناحیه'));
    const zc = coverage && coverage.find ? coverage.find(z.Id) : null;
    if (!zc) wrap.append(info('در حال محاسبهٔ پوشش...'));
    else {
      const ok = zc.percent >= 99.95, hasReq = zc.requiredPx > 0, okL = !hasReq || zc.meetsPercent >= 99.95, good = ok && okL;
      let t = `پوشش مخروطی: ${faNum(zc.percent, '0.#')}٪` + (ok ? '  ✓ کامل' : z.Target100 ? '  ⚠ نقص پوشش' : '');
      if (hasReq) t += `\nسطح لازم: ${zc.levelName} (${faNum(zc.requiredPx, '0.0')} px/m) — انطباق: ${faNum(zc.meetsPercent, '0.#')}٪` + (okL ? '  ✓ منطبق' : '  ⚠ زیر سطح');
      else t += '\nسطح کیفی: بدون الزام (فقط پوشش مخروطی)';
      t += `\nمساحت: ${faNum(zc.areaM2, '0.#')} مترمربع — پوشش‌داده: ${faNum(zc.coveredAreaM2, '0.#')} مترمربع`;
      t += `\n${faNum(zc.samples, '0')} نقطه نمونه — بدون پوشش: ${faNum(zc.samples - zc.covered, '0')}` + (hasReq ? ` — زیر سطح: ${faNum(Math.max(0, zc.covered - zc.meets), '0')}` : '');
      if (hasReq) t += `\nکمترین تراکم در ناحیه: ${faNum(zc.worstPx, '0')} px/m (لازم: ${faNum(zc.requiredPx, '0.0')} px/m)`;
      t += `\nفاصله نمونه‌برداری: ${faNum(project.Settings.SampleSpacingMeters, '0.##')} متر`;
      wrap.append(info(t, good ? 'ok' : 'bad'));
      if (!good) wrap.append(hint('راه‌حل: یک دوربین نزدیک ناحیه اضافه کنید، دوربین با پیکسل افقی بیشتر یا لنز باریک‌تر (FOV کمتر) به کار ببرید، برد/زاویهٔ دید دوربین‌های مجاور را افزایش دهید، یا دوربین را بچرخانید. لایهٔ «نقاط کور» را روشن کنید: قرمز = بدون پوشش، کهربایی = زیر سطح کیفی لازم.'));
    }
    wrap.append(section('عملیات'));
    wrap.append(btnRow(btn('حذف ناحیه', () => deleteSelected(), 'danger'), backBtn()));
    return wrap;
  }

  // ---------- بازرس دیوار ----------
  function inspectorWall() {
    const wrap = h('div');
    wrap.append(headDot('#1e293b', 'دیوار / خط مانع'));
    wrap.append(hint('این پاره‌خط مانع دید دوربین‌هاست: هر پرتویی که به آن برخورد کند، پیش از آن قطع می‌شود. برای حذف از دکمهٔ زیر یا کلید Delete استفاده کنید.'));
    wrap.append(btnRow(btn('حذف دیوار/مانع', () => deleteSelected(), 'danger'), backBtn()));
    return wrap;
  }

  // ---------- بازرس مانع (ستون / میز / کنسول) ----------
  function inspectorObstacle(o) {
    const id = o.Id, wrap = h('div');
    wrap.append(headDot(o.Color, o.Name ? `مانع: ${o.Name}` : `مانع: ${o.Kind}`));
    wrap.append(hint('این مانع دید دوربین‌ها را می‌بندد: هر پرتوی مخروط که به آن برخورد کند پیش از مانع قطع می‌شود و سطح پشت مانع به‌عنوان «نقطهٔ کور» در محاسبهٔ پوشش ناحیه‌ها لحاظ می‌شود.'));
    wrap.append(section('مشخصات مانع'));
    wrap.append(selectRow('نوع مانع:', OB_KINDS, o.Kind, id + ':kind', v => { o.Kind = v; editTag = ''; }));
    wrap.append(textRow('نام / توضیح:', o.Name, id + ':name', v => { o.Name = v; }));
    wrap.append(numRow('عرض (متر):', o.Width, 0.05, 100, 0.1, id + ':w', v => { o.Width = v; }, { live: () => Math.round(o.Width * 100) / 100 }));
    wrap.append(numRow('عمق (متر):', o.Depth, 0.05, 100, 0.1, id + ':d', v => { o.Depth = v; }, { live: () => Math.round(o.Depth * 100) / 100 }));
    wrap.append(numRow('زاویهٔ چرخش (°):', o.Angle, 0, 359, 5, id + ':a', v => { o.Angle = v; }, { live: () => Math.round(o.Angle) }));
    wrap.append(colorRow('رنگ:', o.Color, id + ':color', v => { o.Color = v; }));
    wrap.append(section('اثر روی پوشش'));
    const mpp = project.MetersPerPixel > 0 ? project.MetersPerPixel : 0.01;
    const corners = Coverage.obstacleCorners(o, mpp);
    const cx = corners.reduce((s, q) => s + q.X, 0) / 4 * mpp, cy = corners.reduce((s, q) => s + q.Y, 0) / 4 * mpp;
    wrap.append(info(`محل مرکز: X ≈ ${faNum(cx, '0.0')} متر ، Y ≈ ${faNum(cy, '0.0')} متر\nمساحت مانع: ${faNum(o.Width * o.Depth, '0.##')} مترمربع — سایهٔ (نقطهٔ کور) پشت آن تا انتهای برد دوربین‌های مقابل ادامه دارد.`));
    if (coverage && coverage.zones && coverage.zones.length) {
      const anyShort = project.Zones.some(z => { const c = coverage.find(z.Id) || { percent: 100, requiredPx: 0, meetsPercent: 100 }; return (z.Target100 && c.percent < 99.95) || (c.requiredPx > 0 && c.meetsPercent < 99.95); });
      if (anyShort) wrap.append(info('⚠ با این مانع، برخی نواحی هدف دیگر پوشش کامل ندارند یا به سطح کیفی لازم نمی‌رسند. لایهٔ «نقاط کور» را روشن کنید تا محدودهٔ سایه و نقاط زیر سطح را ببینید؛ سپس دوربین را بچرخانید/جابه‌جا کنید، دوربین دیگری اضافه کنید یا اندازه/محل مانع را اصلاح کنید.', 'bad'));
      else wrap.append(info('✓ نواحی هدف همچنان پوشش کامل و سطح کیفی لازم را دارند (یا نقطهٔ کور با دوربین دیگری پوشش داده شده است).', 'ok'));
    }
    wrap.append(section('عملیات'));
    wrap.append(btnRow(btn('حذف مانع', () => deleteSelected(), 'danger'), backBtn()));
    return wrap;
  }

  // ---------- بازرس پروژه ----------
  function inspectorProject() {
    const wrap = h('div'); const p = project, s = p.Settings;
    wrap.append(headDot('#2563eb', 'تنظیمات پروژه'));
    wrap.append(hint('برای ویرایش دوربین، رک، ناحیه یا مانع، آن را روی پلان یا از فهرست کنار انتخاب کنید. اگر چیزی انتخاب نشده باشد، این تنظیمات نمایش داده می‌شود.'));
    wrap.append(section('پلان و مقیاس'));
    const hasPlan = p.PlanWidth > 0;
    wrap.append(info(hasPlan ? `تصویر پلان: ${faNum(p.PlanWidth, '0')}×${faNum(p.PlanHeight, '0')} پیکسل\nمنبع: ${p.PlanSourceName || '—'}\nهر پیکسل ≈ ${faNum(p.MetersPerPixel * 1000, '0.###')} میلی‌متر روی زمین` : 'پلانی بارگذاری نشده است.'));
    if (hasPlan) {
      wrap.append(numRow('عرض واقعی پلان (متر):', p.PlanWidth * p.MetersPerPixel, 0.5, 5000, 1, 'proj:width', v => { p.MetersPerPixel = v / p.PlanWidth; editTag = ''; }));
      wrap.append(hint('با تغییر عرض واقعی، مقیاس همهٔ بردها، کابل‌ها و مساحت‌ها به‌روز می‌شود (مثلاً A3 در ۱:۱۰۰ = ۴۲ متر، A2 در ۱:۱۰۰ = ۵۹٫۴ متر).'));
    }
    wrap.append(btnRow(btn('بارگذاری پلان جدید (تصویر یا PDF)...', () => $('filePlan').click())));
    wrap.append(section('مشخصات برگهٔ خروجی'));
    wrap.append(textRow('نام پروژه:', p.Name, 'proj:name', v => { p.Name = v; }));
    wrap.append(textRow('عنوان برگه:', p.Title, 'proj:title', v => { p.Title = v; }));
    wrap.append(textRow('زیرعنوان:', p.Subtitle, 'proj:subtitle', v => { p.Subtitle = v; }));
    wrap.append(textRow('برچسب پروژه:', p.ProjectLabel, 'proj:label', v => { p.ProjectLabel = v; }));
    wrap.append(textRow('تاریخ:', p.DateText, 'proj:date', v => { p.DateText = v; }));
    wrap.append(textRow('مقیاس:', p.ScaleLabel, 'proj:scale', v => { p.ScaleLabel = v; }));
    const listEditor = (label, key, rows) => {
      const ta = h('textarea', { class: 'ctrl', dir: 'auto', rows }); ta.value = (p[key] || []).join('\n');
      ta.addEventListener('input', () => { beginEdit('proj:' + key); p[key] = ta.value.split(/\r?\n/).map(x => x.trim()).filter(Boolean); afterEdit(); });
      return row(label, ta, true);
    };
    wrap.append(section('یادداشت‌های راهنمای پلان (هر خط یک مورد)'));
    wrap.append(listEditor('', 'LegendNotes', 3));
    wrap.append(section('یادداشت‌های زیر جدول دوربین‌ها (هر خط یک مورد)'));
    wrap.append(listEditor('', 'ScheduleNotes', 4));
    wrap.append(section('یادداشت‌های اجرایی و پیکربندی (هر خط یک مورد)'));
    wrap.append(listEditor('', 'ExecNotes', 5));
    wrap.append(section('یادداشت ارتباط بین رک‌ها'));
    { const ta = h('textarea', { class: 'ctrl', dir: 'auto', rows: 3 }); ta.value = p.RackConnectionNote || ''; ta.addEventListener('input', () => { beginEdit('proj:rackconn'); p.RackConnectionNote = ta.value; afterEdit(); }); wrap.append(ta); }
    wrap.append(section('تنظیمات محاسبات شبکه'));
    wrap.append(numRow('ضریب مسیر کابل:', s.RoutingFactor, 1, 3, 0.05, 'proj:rf', v => { s.RoutingFactor = v; }, { live: () => s.RoutingFactor }));
    wrap.append(numRow('پرت هر لینک (متر):', s.SlackMeters, 0, 50, 1, 'proj:slack', v => { s.SlackMeters = v; }));
    wrap.append(numRow('حداکثر طول کابل (متر):', s.MaxCableMeters, 10, 200, 5, 'proj:maxcable', v => { s.MaxCableMeters = v; }));
    wrap.append(numRow('مدت ضبط (روز):', s.StorageDays, 1, 365, 1, 'proj:days', v => { s.StorageDays = Math.round(v); }));
    wrap.append(numRow('سقف بهره‌برداری PoE (٪):', s.MaxPoeUtilization * 100, 30, 100, 5, 'proj:poeutil', v => { s.MaxPoeUtilization = v / 100; }, { live: () => s.MaxPoeUtilization * 100 }));
    wrap.append(numRow('فاصله نمونه‌برداری پوشش (متر):', s.SampleSpacingMeters, 0.02, 1, 0.02, 'proj:step', v => { s.SampleSpacingMeters = v; }));
    wrap.append(hint('هرچه فاصلهٔ نمونه‌برداری کمتر باشد، درصد پوشش دقیق‌تر و محاسبه کندتر است (پیش‌فرض ۰٫۱ متر).'));
    wrap.append(section('استاندارد کیفیت تصویر'));
    const stdNew = 'IEC 62676-4:2025 — هفت سطح (جدید)', stdOld = 'IEC 62676-4:2014 — DORI چهارسطحی (قدیمی)';
    wrap.append(selectRow('استاندارد:', [stdNew, stdOld], Standard.isLegacy(s) ? stdOld : stdNew, 'proj:std', v => { s.Standard = v === stdOld ? Standard.ID_2014 : Standard.ID_2025; editTag = ''; }, true));
    if (Standard.isLegacy(s)) {
      wrap.append(numRow('شناسایی (Identify):', s.IdentifyPxPerM, 20, 2000, 10, 'proj:d1', v => { s.IdentifyPxPerM = v; }));
      wrap.append(numRow('تشخیص هویت (Recognize):', s.RecognizePxPerM, 10, 1000, 5, 'proj:d2', v => { s.RecognizePxPerM = v; }));
      wrap.append(numRow('مشاهده (Observe):', s.ObservePxPerM, 5, 500, 2.5, 'proj:d3', v => { s.ObservePxPerM = v; }));
      wrap.append(numRow('کشف (Detect):', s.DetectPxPerM, 1, 250, 1, 'proj:d4', v => { s.DetectPxPerM = v; }));
      wrap.append(hint('حالت قدیمی DORI (۲۰۱۴): آستانه‌های پیکسل بر متر دلخواه. سطوح ناحیه‌ها در بازرس ناحیه از میان همین چهار سطح انتخاب می‌شوند.'));
    } else {
      wrap.append(info('سطوح IEC 62676-4:2025 (پیکسل افقی بر متر در صحنه):\n' + Standard.levels2025.map(l => `• ${l.name} — ${faNum(l.px, '0')} px/m: ${l.use}`).join('\n')));
      wrap.append(hint('تراکم = پیکسل افقی حسگر (HRes) ÷ عرض صحنه (۲·فاصله·tan(HFOV/2)). سطح لازم هر ناحیه را در بازرس همان ناحیه تنظیم کنید؛ گزارش انطباق در صفحهٔ ۴ خروجی PDF می‌آید.'));
    }
    wrap.append(section('یادداشت‌های مبنای طراحی و استاندارد (صفحهٔ ۴ گزارش — هر خط یک مورد)'));
    wrap.append(listEditor('', 'StandardNotes', 6));
    return wrap;
  }

  // ============ خلاصه و جدول نواحی ============
  function renderSummary() {
    if (!summary) summary = Calc.buildSummary(project, coverage);
    // جدول نواحی
    const zt = $('zoneTable'); zt.innerHTML = '';
    if (!project.Zones.length) { zt.append(h('div', { class: 'hint', text: 'ناحیهٔ هدفی تعریف نشده است. با «⬠ ترسیم ناحیه» نواحی سالن‌ها را مشخص کنید.' })); }
    else {
      const tbl = h('table', { class: 'zt' }, h('thead', null, h('tr', null, h('th', { text: 'ناحیه' }), h('th', { text: 'سطح' }), h('th', { text: 'پوشش' }), h('th', { text: 'انطباق' }), h('th', { text: 'وضعیت' }))));
      const tb = h('tbody');
      for (const z of project.Zones) {
        const zc = coverage && coverage.find ? coverage.find(z.Id) : null;
        const ok = zc && zc.percent >= 99.95;
        const hasReq = !!(zc && zc.requiredPx > 0);
        const okL = !hasReq || (zc && zc.meetsPercent >= 99.95);
        const live = !!(zc && zc.samples > 0);
        const pct = live ? `${faNum(zc.percent, '0.#')}٪` : '—';
        const meetsPct = live && hasReq ? `${faNum(zc.meetsPercent, '0.#')}٪` : '—';
        const lvl = hasReq ? zc.levelName : (zc ? 'بدون الزام' : '—');
        const state = !zc ? 'در حال محاسبه' : zc.samples === 0 ? '—' : ok && okL ? (hasReq ? '✓ منطبق' : '✓ کامل') : !ok ? (z.Target100 ? '⚠ نقص پوشش' : 'ناقص') : '⚠ زیر سطح';
        const cls = live ? (ok && okL ? 'pct-ok' : 'pct-bad') : '';
        const tr = h('tr', { onclick: () => select(z.Id, 'zone') }, h('td', { class: 'name', style: `color:${Geo.rgb(z.Color, [37, 99, 235])}` , text: z.Name }), h('td', { text: lvl }),
          h('td', { class: ok ? 'pct-ok' : (live ? 'pct-bad' : ''), text: pct }), h('td', { class: !hasReq ? '' : (live ? (okL ? 'pct-ok' : 'pct-bad') : ''), text: meetsPct }), h('td', { class: cls, text: state }));
        tb.append(tr);
      }
      tbl.append(tb); zt.append(tbl);
    }
    // هدر
    const ch = $('covHeader');
    if (coverage && coverage.zones && coverage.zones.length) {
      const targets = project.Zones.filter(z => z.Target100 || (coverage.find(z.Id) || {}).requiredPx > 0);
      const pctT = targets.length ? coverage.zones.filter(z => targets.some(t => t.Id === z.zoneId)).reduce((s, z) => s + z.percent, 0) / targets.length : coverage.totalPercent;
      const withReq = project.Zones.filter(z => (coverage.find(z.Id) || {}).requiredPx > 0);
      const meetsT = withReq.length ? withReq.reduce((s, z) => s + (coverage.find(z.Id) || { meetsPercent: 0 }).meetsPercent, 0) / withReq.length : null;
      const allOk = pctT >= 99.95 && (meetsT == null || meetsT >= 99.95);
      ch.textContent = `پوشش: ${faNum(pctT, '0.#')}٪` + (meetsT != null ? ` | انطباق سطح: ${faNum(meetsT, '0.#')}٪` : '') + ` — مساحت: ${faNum(coverage.totalAreaM2, '0')} m²`;
      ch.className = 'cov-header ' + (allOk ? 'ok' : 'bad');
    } else { ch.textContent = 'پوشش نواحی هدف — ناحیه‌ای تعریف نشده'; ch.className = 'cov-header'; }

    // خلاصهٔ متنی
    const box = $('summaryBox'); box.innerHTML = '';
    const ln = (t, cls) => box.append(h('div', { class: cls || '', text: t }));
    const s = summary;
    ln(`دوربین‌ها: ${faNum(s.cameraCount, '0')} (فعال: ${faNum(s.enabledCount, '0')})` + (s.unassignedCameras ? ` — بدون رک: ${faNum(s.unassignedCameras, '0')}` : ''));
    const bc = Object.entries(s.brandCounts); if (bc.length) ln('ترکیب برند: ' + bc.map(([k, v]) => `${faNum(v, '0')} ${k}`).join(' + '));
    const kc = Object.entries(s.kindCounts); if (kc.length) ln('ترکیب نوع نصب: ' + kc.map(([k, v]) => `${faNum(v, '0')} ${k}`).join(' + '));
    ln(`مجموع بار PoE: ${faNum(s.totalPoeWatts, '0.#')} وات  —  مجموع کابل: ${faNum(s.totalCableMeters, '0')} متر`);
    ln(`ذخیره‌سازی موردنیاز (${faNum(s.storageDays, '0')} روز): ${faNum(s.totalStorageTb, '0.#')} ترابایت`);
    if (project.Zones.length && coverage && coverage.zones && coverage.zones.length) {
      ln(`استاندارد کیفیت تصویر: ${Standard.refName(project.Settings)}`);
      ln(`پوشش کل نواحی هدف: ${faNum(coverage.totalPercent, '0.#')}٪ (${faNum(coverage.coveredAreaM2, '0')} از ${faNum(coverage.totalAreaM2, '0')} m²)`);
      for (const z of project.Zones) {
        const zc = coverage.find(z.Id); if (!zc || zc.samples === 0) continue;
        const hasReq = zc.requiredPx > 0, okZ = zc.percent >= 99.95, okL = !hasReq || zc.meetsPercent >= 99.95;
        ln(hasReq ? `• ${z.Name}: ${zc.levelName} (${faNum(zc.requiredPx, '0')} px/m) — انطباق ${faNum(zc.meetsPercent, '0.#')}٪ — کمترین تراکم ${faNum(zc.worstPx, '0')} px/m ` + (okZ && okL ? '✓' : '⚠') : `• ${z.Name}: بدون الزام سطحی — پوشش ${faNum(zc.percent, '0.#')}٪`, okZ && okL ? 'ok' : 'warn');
      }
      for (const w of (s.coverageWarnings || [])) ln('⚠ ' + w, 'warn');
    }
    ln('');
    for (const rs of s.racks) {
      const r = rs.rack;
      ln(`رک ${r.Name}` + (r.Location ? ` — ${r.Location}` : ''), 'rk');
      const rk = h('div', { style: `color:${Geo.rgb(r.Color, [15, 23, 42])};font-weight:bold`, text: `رک ${r.Name}` });
      box.lastChild.replaceWith(rk);
      ln(`دوربین: ${faNum(rs.cameraCount, '0')}  —  PoE: ${faNum(rs.poeWatts, '0.#')} از ${faNum(r.PoeBudgetW, '0')} وات (${faNum(rs.poeUtilizationPercent, '0')}٪)`);
      ln(`پورت PoE: ${faNum(rs.portsUsed, '0')} از ${faNum(r.SwitchPoePorts, '0')}  —  کانال NVR: ${faNum(rs.enabledCount, '0')} از ${faNum(r.NvrChannels, '0')}`);
      ln(`کابل: جمع ${faNum(rs.cableSum, '0')} متر — بیشترین ${faNum(rs.cableMax, '0')} متر`);
      ln(`ذخیره‌سازی: نیاز ${faNum(rs.storageTbNeeded, '0.#')} از ${faNum(rs.storageTbCapacity, '0.#')} ترابایت`);
      if (!rs.warnings.length) ln('✓ وضعیت: مناسب', 'ok'); else rs.warnings.forEach(w => ln('⚠ ' + w, 'warn'));
      ln('');
    }
    if (!s.racks.length) ln('هنوز رکی تعریف نشده است. با «▣ افزودن رک» روی پلان یک رک بگذارید تا دوربین‌ها به آن متصل شوند.');
    if (s.racks.length >= 2) { const a = s.racks[0].rack, b = s.racks[1].rack; ln(`فاصلهٔ رک ${a.Name} تا ${b.Name}: ≈ ${faNum(Calc.rackLinkMeters(project, a, b), '0')} متر (مسیر ${faNum(project.Settings.RoutingFactor * 100, '0')}٪ + ${faNum(project.Settings.SlackMeters, '0')} متر پرت)`); }
    if (project.Obstacles && project.Obstacles.length) ln(`موانع (ستون/میز/کنسول): ${faNum(project.Obstacles.length, '0')} — دید دوربین‌ها پشت آن‌ها در محاسبهٔ پوشش بسته شده است.`);
  }

  // ============ فهرست‌ها ============
  function renderLists() {
    if (!project) return;
    const rackOrder = {}; project.Racks.forEach((r, i) => rackOrder[r.Id] = i);
    const cams = project.Cameras.slice().sort((a, b) => ((rackOrder[a.RackId] ?? 999) - (rackOrder[b.RackId] ?? 999)) || String(a.Code).localeCompare(String(b.Code)));
    const cl = $('camList'); cl.innerHTML = '';
    for (const c of cams) {
      const rack = Calc.rackOf(project, c), cab = Calc.cableMeters(project, c, rack);
      const el = h('div', { class: 'list-item' + (selectedKind === 'cam' && selectedId === c.Id ? ' selected' : '') + (c.Enabled ? '' : ' dim'), onclick: () => { select(c.Id, 'cam'); } },
        h('span', { class: 'code', style: `color:${Geo.rgb(c.Color, [232, 89, 12])}`, text: c.Code + (c.Enabled ? '' : ' ✕') }),
        h('span', { class: 'name', text: c.Name || '—', title: c.Name || '' }),
        h('span', { class: 'meta', text: rack ? rack.Name : '—' }),
        h('span', { class: 'meta', text: rack ? `${faNum(cab, '0')} م` : '—' }));
      el.ondblclick = () => { focusOn(c.X, c.Y); };
      cl.append(el);
    }
    if (!cams.length) cl.append(h('div', { class: 'hint', text: 'هنوز دوربینی اضافه نشده است.' }));
    const rl = $('rackList'); rl.innerHTML = '';
    for (const r of project.Racks) {
      const rs = summary && summary.racks.find(x => x.rack.Id === r.Id);
      const poe = project.Cameras.filter(c => c.RackId === r.Id && c.Enabled).reduce((s, c) => s + c.PoeWatts, 0);
      const bad = rs && rs.warnings.length > 0;
      const el = h('div', { class: 'list-item rack' + (selectedKind === 'rack' && selectedId === r.Id ? ' selected' : ''), onclick: () => select(r.Id, 'rack') },
        h('span', { class: 'code', style: `color:${Geo.rgb(r.Color, [46, 125, 50])}`, text: r.Name }),
        h('span', { class: 'name', text: r.Location || '—', title: r.Location || '' }),
        h('span', { class: 'meta', text: `${faNum(poe, '0.#')} / ${faNum(r.PoeBudgetW, '0')}` }),
        h('span', { class: 'meta ' + (bad ? 'state-bad' : 'state-ok'), text: bad ? '⚠ هشدار' : '✓ مناسب' }));
      rl.append(el);
    }
    if (!project.Racks.length) rl.append(h('div', { class: 'hint', text: 'هنوز رکی تعریف نشده است.' }));
  }
  function focusOn(px, py) { view.offX = canvas.clientWidth / 2 - px * view.zoom; view.offY = canvas.clientHeight / 2 - py * view.zoom; view.fit = false; render(); }

  // ============ نوار وضعیت ============
  function renderStatus() {
    const n = project.Cameras.length, en = project.Cameras.filter(c => c.Enabled).length;
    $('stCount').textContent = `دوربین: ${faNum(n, '0')}` + (n !== en ? ` (فعال ${faNum(en, '0')})` : '') + `  |  رک: ${faNum(project.Racks.length, '0')}  |  نواحی: ${faNum(project.Zones.length, '0')}` + (project.Obstacles.length ? `  |  موانع: ${faNum(project.Obstacles.length, '0')}` : '');
    const sc = $('stCoverage');
    if (coverage && coverage.zones && coverage.zones.length) {
      const targets = project.Zones.filter(z => z.Target100 || (coverage.find(z.Id) || {}).requiredPx > 0);
      const allOk = targets.every(z => { const c = coverage.find(z.Id) || {}; return (!z.Target100 || c.percent >= 99.95) && (!(c.requiredPx > 0) || c.meetsPercent >= 99.95); });
      const withReq = project.Zones.filter(z => (coverage.find(z.Id) || {}).requiredPx > 0);
      const meetsT = withReq.length ? withReq.reduce((s, z) => s + (coverage.find(z.Id) || { meetsPercent: 0 }).meetsPercent, 0) / withReq.length : null;
      sc.textContent = `پوشش: ${faNum(coverage.totalPercent, '0.#')}٪` + (meetsT != null ? `  |  انطباق سطح: ${faNum(meetsT, '0.#')}٪` : '') + (targets.length ? (allOk ? '  ✓ کامل' : '  ⚠ نقص پوشش / سطح') : '');
      sc.className = targets.length && !allOk ? 'bad' : 'ok';
    } else { sc.textContent = project.Zones.length ? 'پوشش: —' : 'ناحیهٔ هدفی تعریف نشده'; sc.className = ''; }
    $('stZoom').textContent = `بزرگ‌نمایی: ${faNum(view.zoom * 100, '0')}٪`;
    $('stCursor').textContent = mousePlan && project.PlanWidth ? `X: ${faNum(mousePlan.X * project.MetersPerPixel, '0.0')} م  Y: ${faNum(mousePlan.Y * project.MetersPerPixel, '0.0')} م` : '';
  }

  function refreshAll() { summary = Calc.buildSummary(project, coverage); renderInspector(); renderLists(); renderSummary(); renderStatus(); updateTitle(); refreshToolbar(); render(); }

  // ============ تعامل با بوم ============
  function canvasPoint(e) { const r = canvas.getBoundingClientRect(); return { x: e.clientX - r.left, y: e.clientY - r.top }; }

  function onPointerDown(e) {
    canvas.focus();
    if (!project || !project.PlanWidth) return;
    const sp = canvasPoint(e); mouseScreen = sp; mousePlan = toPlan(sp.x, sp.y);
    if (e.button === 2) { if (mode === 'zone') { finishZone(); return; } startPan(e, sp); return; }
    if (e.button === 1 || (e.button === 0 && spaceDown)) { startPan(e, sp); return; }
    if (e.button !== 0) return;

    if (mode === 'camera') {
      if (mousePlan.X < 0 || mousePlan.Y < 0 || mousePlan.X > project.PlanWidth || mousePlan.Y > project.PlanHeight) return;
      pushUndo(); const c = Calc.newCamera(project, mousePlan.X, mousePlan.Y);
      const rack = project.Racks.find(r => r.Id === c.RackId);
      if (rack && Geo.dist(c.X, c.Y, rack.X, rack.Y) > 1) c.Angle = Geo.norm360(Math.atan2(rack.Y - c.Y, rack.X - c.X) * RAD);
      project.Cameras.push(c); select(c.Id, 'cam'); afterEdit();
      setHint(`دوربین ${c.Code} اضافه شد. برای چرخش دستگیرهٔ دایره‌ای نزدیک دوربین را بکشید یا «زاویه دید» را در بازرس تغییر دهید.`);
      return;
    }
    if (mode === 'rack') {
      if (mousePlan.X < 0 || mousePlan.Y < 0 || mousePlan.X > project.PlanWidth || mousePlan.Y > project.PlanHeight) return;
      pushUndo(); const r = Calc.newRack(project, mousePlan.X, mousePlan.Y); project.Racks.push(r); select(r.Id, 'rack'); afterEdit();
      setHint(`رک ${r.Name} اضافه شد. مشخصات NVR/سوئیچ/هارد را در بازرس تنظیم کنید.`); return;
    }
    if (mode === 'zone') {
      if (draft.zone.length >= 3) { const f = toScreen(draft.zone[0].X, draft.zone[0].Y); if (Math.hypot(f.x - sp.x, f.y - sp.y) < 14) { finishZone(); return; } }
      draft.zone.push({ X: mousePlan.X, Y: mousePlan.Y }); setHint(hintForMode()); render(); return;
    }
    if (mode === 'wall') { draft.wall = { X1: mousePlan.X, Y1: mousePlan.Y, X2: mousePlan.X, Y2: mousePlan.Y }; drag = { kind: 'wall' }; return; }
    if (mode === 'obstacle') { draft.obstacle = { X1: mousePlan.X, Y1: mousePlan.Y, X2: mousePlan.X, Y2: mousePlan.Y }; drag = { kind: 'obstacleNew' }; render(); return; }

    // ---- حالت انتخاب ----
    const Rr = camRadiusPx(), selCam = selectedCamera();
    if (selCam) {
      const hp = rotateHandle(selCam); if (Math.hypot(hp.x - sp.x, hp.y - sp.y) <= 11 * ui()) { pushUndo(); drag = { kind: 'rotate', id: selCam.Id }; return; }
      if (!Coverage.isFisheye(selCam)) for (const sg of [-1, 1]) { const fp = fovHandle(selCam, sg); if (Math.hypot(fp.x - sp.x, fp.y - sp.y) <= 9 * ui()) { pushUndo(); drag = { kind: 'fov', id: selCam.Id }; return; } }
    }
    for (let i = project.Cameras.length - 1; i >= 0; i--) {
      const c = project.Cameras[i], s0 = toScreen(c.X, c.Y);
      if (Math.hypot(s0.x - sp.x, s0.y - sp.y) <= Rr + 3) { select(c.Id, 'cam'); pushUndo(); drag = { kind: 'camMove', id: c.Id }; return; }
    }
    const rk = hitRack(sp.x, sp.y);
    if (rk) { select(rk.Id, 'rack'); pushUndo(); drag = { kind: 'rackMove', id: rk.Id, dx: rk.X - mousePlan.X, dy: rk.Y - mousePlan.Y }; return; }
    for (let i = project.Obstacles.length - 1; i >= 0; i--) {
      const ob = project.Obstacles[i];
      if (Coverage.pointInObstacle(mousePlan.X, mousePlan.Y, ob, project.MetersPerPixel)) { select(ob.Id, 'obstacle'); pushUndo(); drag = { kind: 'obMove', id: ob.Id, dx: ob.X - mousePlan.X, dy: ob.Y - mousePlan.Y }; return; }
    }
    for (let i = project.Zones.length - 1; i >= 0; i--) {
      const z = project.Zones[i]; if (z.Points.length >= 3 && Geo.pointInPolygon(mousePlan.X, mousePlan.Y, z.Points)) { select(z.Id, 'zone'); return; }
    }
    for (let i = project.Walls.length - 1; i >= 0; i--) {
      if (Geo.distToSegment(mousePlan, project.Walls[i]) * view.zoom <= 8 * ui()) { select(project.Walls[i].Id, 'wall'); return; }
    }
    select(null, null);
  }

  function startPan(e, sp) { drag = { kind: 'pan', sx: sp.x, sy: sp.y, ox: view.offX, oy: view.offY }; canvas.style.cursor = 'grabbing'; }

  function onPointerMove(e) {
    const sp = canvasPoint(e); mouseScreen = sp;
    if (!project || !project.PlanWidth) return;
    mousePlan = toPlan(sp.x, sp.y);
    if (!drag) { updateHoverCursor(sp); renderStatus(); if (mode === 'zone' || mode === 'wall' || mode === 'obstacle') render(); return; }
    if (drag.kind === 'pan') { view.offX = drag.ox + (sp.x - drag.sx); view.offY = drag.oy + (sp.y - drag.sy); view.fit = false; render(); return; }
    const clamp = (v, mx) => Math.min(mx, Math.max(0, v));
    if (drag.kind === 'camMove') { const c = project.Cameras.find(x => x.Id === drag.id); if (!c) return; c.X = clamp(mousePlan.X, project.PlanWidth); c.Y = clamp(mousePlan.Y, project.PlanHeight); afterEditLight(); return; }
    if (drag.kind === 'rackMove') { const r = project.Racks.find(x => x.Id === drag.id); if (!r) return; r.X = clamp(mousePlan.X + drag.dx, project.PlanWidth); r.Y = clamp(mousePlan.Y + drag.dy, project.PlanHeight); afterEditLight(); return; }
    if (drag.kind === 'obMove') { const o = project.Obstacles.find(x => x.Id === drag.id); if (!o) return; o.X = clamp(mousePlan.X + drag.dx, project.PlanWidth); o.Y = clamp(mousePlan.Y + drag.dy, project.PlanHeight); afterEditLight(); return; }
    if (drag.kind === 'rotate') {
      const c = project.Cameras.find(x => x.Id === drag.id); if (!c) return;
      const sc = toScreen(c.X, c.Y); let ang = Math.atan2(sp.y - sc.y, sp.x - sc.x) * RAD;
      if (e.shiftKey) ang = Math.round(ang / 15) * 15;
      c.Angle = Geo.norm360(ang); afterEditLight(); refreshLive(); return;
    }
    if (drag.kind === 'fov') {
      const c = project.Cameras.find(x => x.Id === drag.id); if (!c) return;
      const sc = toScreen(c.X, c.Y); const ang = Math.atan2(sp.y - sc.y, sp.x - sc.x) * RAD;
      let fov = Math.min(360, Math.max(15, Math.abs(Geo.norm180(ang - c.Angle)) * 2));
      if (e.shiftKey) fov = Math.round(fov / 5) * 5;
      c.Fov = fov; afterEditLight(); refreshLive(); return;
    }
    if (drag.kind === 'wall' && draft.wall) { draft.wall.X2 = mousePlan.X; draft.wall.Y2 = mousePlan.Y; render(); return; }
    if (drag.kind === 'obstacleNew' && draft.obstacle) { draft.obstacle.X2 = clamp(mousePlan.X, project.PlanWidth); draft.obstacle.Y2 = clamp(mousePlan.Y, project.PlanHeight); render(); return; }
  }

  function onPointerUp(e) {
    if (!drag) return;
    const d = drag; drag = null;
    // آخرین مختصات را از خود رویداد پایان کشیدن هم اعمال کن (رویدادهای حرکت ممکن است ادغام شوند)
    if (project && project.PlanWidth && (d.kind === 'wall' || d.kind === 'obstacleNew')) {
      const spu = canvasPoint(e), mpu = toPlan(spu.x, spu.y);
      const cl = (v, mx) => Math.min(mx, Math.max(0, v));
      if (d.kind === 'wall' && draft.wall) { draft.wall.X2 = mpu.X; draft.wall.Y2 = mpu.Y; }
      if (d.kind === 'obstacleNew' && draft.obstacle) { draft.obstacle.X2 = cl(mpu.X, project.PlanWidth); draft.obstacle.Y2 = cl(mpu.Y, project.PlanHeight); }
    }
    if (d.kind === 'pan') { canvas.style.cursor = mode === 'select' ? 'default' : 'crosshair'; return; }
    if (d.kind === 'wall' && draft.wall) {
      const w = draft.wall; draft.wall = null;
      const lenM = Geo.dist(w.X1, w.Y1, w.X2, w.Y2) * project.MetersPerPixel;
      if (lenM > 0.15) { pushUndo(); project.Walls.push({ Id: Calc.newId(), X1: w.X1, Y1: w.Y1, X2: w.X2, Y2: w.Y2 }); setHint('دیوار/خط مانع اضافه شد؛ دید دوربین‌ها پشت آن قطع شد.'); afterEdit(); } else render();
      return;
    }
    if (d.kind === 'obstacleNew' && draft.obstacle) {
      const o = draft.obstacle; draft.obstacle = null;
      const mpp = project.MetersPerPixel; let wm = Math.abs(o.X2 - o.X1) * mpp, hm = Math.abs(o.Y2 - o.Y1) * mpp;
      let cx = (o.X1 + o.X2) / 2, cy = (o.Y1 + o.Y2) / 2;
      if (wm < 0.2 || hm < 0.2) { wm = hm = 0.8; cx = o.X1; cy = o.Y1; }
      const ob = { Id: Calc.newId(), Name: '', Kind: (Math.abs(wm - hm) < 0.25 && wm < 1.2) ? 'ستون' : 'میز', X: cx, Y: cy, Width: Math.round(wm * 100) / 100, Depth: Math.round(hm * 100) / 100, Angle: 0, Color: '#475569' };
      pushUndo(); project.Obstacles.push(ob); select(ob.Id, 'obstacle');
      setHint('مانع اضافه شد؛ دید دوربین‌های مقابل آن تا پشت مانع قطع شد و نقطهٔ کور در محاسبهٔ پوشش لحاظ شد.');
      afterEdit(); return;
    }
    // پایان کشیدن‌ها
    afterEdit();
  }

  function updateHoverCursor(sp) {
    let cur = mode === 'select' ? 'default' : 'crosshair';
    if (mode === 'select') {
      const Rr = camRadiusPx(), selCam = selectedCamera();
      if (selCam) { const hp = rotateHandle(selCam); if (Math.hypot(hp.x - sp.x, hp.y - sp.y) <= 11 * ui()) cur = 'pointer'; else if (!Coverage.isFisheye(selCam)) { for (const sg of [-1, 1]) { const fp = fovHandle(selCam, sg); if (Math.hypot(fp.x - sp.x, fp.y - sp.y) <= 9 * ui()) cur = 'pointer'; } } }
      if (cur === 'default') {
        if (project.Cameras.some(c => { const s0 = toScreen(c.X, c.Y); return Math.hypot(s0.x - sp.x, s0.y - sp.y) <= Rr + 3; }) || hitRack(sp.x, sp.y)) cur = 'move';
        else if (project.Obstacles.some(o => Coverage.pointInObstacle(mousePlan.X, mousePlan.Y, o, project.MetersPerPixel))) cur = 'move';
        else if (project.Zones.some(z => z.Points.length >= 3 && Geo.pointInPolygon(mousePlan.X, mousePlan.Y, z.Points))) cur = 'pointer';
        else if (project.Walls.some(w => Geo.distToSegment(mousePlan, w) * view.zoom <= 8 * ui())) cur = 'pointer';
      }
    } else if (mode === 'zone' && draft.zone.length >= 3) {
      const f = toScreen(draft.zone[0].X, draft.zone[0].Y); if (Math.hypot(f.x - sp.x, f.y - sp.y) < 14) cur = 'pointer';
    }
    canvas.style.cursor = cur;
  }

  function onWheel(e) {
    e.preventDefault(); if (!project || !project.PlanWidth) return;
    const sp = canvasPoint(e); zoomAt(sp.x, sp.y, e.deltaY < 0 ? 1.15 : 1 / 1.15);
    renderStatus();
  }
  function onDblClick(e) { if (mode === 'zone') finishZone(); }

  function finishZone() {
    if (draft.zone.length >= 3) {
      pushUndo();
      const idx = project.Zones.length;
      const z = { Id: Calc.newId(), Name: `ناحیهٔ ${faNum(idx + 1, '0')}`, Target100: true, Level: 'perceive', Color: ZONE_COLORS[idx % ZONE_COLORS.length], Points: draft.zone.map(q => ({ X: q.X, Y: q.Y })) };
      project.Zones.push(z); draft.zone = []; setMode('select'); select(z.Id, 'zone');
      afterEdit(); setHint('ناحیه اضافه شد؛ درصد پوشش آن با راستری‌سازی مخروط‌های دید محاسبه شد.');
    } else draft.zone = [];
    render();
  }

  function deleteSelected() {
    if (!selectedId) { setHint('ابتدا یک دوربین، رک، ناحیه، مانع یا دیوار را انتخاب کنید.'); return; }
    pushUndo(); let msg = null;
    const rm = (arr) => { const i = arr.findIndex(x => x.Id === selectedId); if (i >= 0) { const it = arr[i]; arr.splice(i, 1); return it; } return null; };
    if (selectedKind === 'cam') { const c = rm(project.Cameras); if (c) msg = `دوربین ${c.Code} حذف شد.`; }
    else if (selectedKind === 'rack') { const r = rm(project.Racks); if (r) { const n = project.Cameras.filter(c => c.RackId === r.Id).length; project.Cameras.forEach(c => { if (c.RackId === r.Id) c.RackId = ''; }); msg = n ? `رک ${r.Name} حذف شد؛ ${faNum(n, '0')} دوربین بدون رک شدند.` : `رک ${r.Name} حذف شد.`; } }
    else if (selectedKind === 'zone') { const z = rm(project.Zones); if (z) msg = `ناحیهٔ «${z.Name}» حذف شد.`; }
    else if (selectedKind === 'wall') { rm(project.Walls); msg = 'دیوار/مانع حذف شد.'; }
    else if (selectedKind === 'obstacle') { const o = rm(project.Obstacles); if (o) msg = 'مانع حذف شد و پوشش دوباره محاسبه می‌شود.'; }
    selectedId = null; selectedKind = null; afterEdit(); if (msg) setHint(msg);
  }
  function duplicateSelected() {
    const c = selectedCamera(); if (!c) { setHint('ابتدا یک دوربین را انتخاب کنید.'); return; }
    pushUndo(); const copy = deepClone(c); copy.Id = Calc.newId(); copy.X += 30; copy.Y += 30;
    copy.Code = Calc.nextCode(project, (c.Code || 'C').split('-')[0]); project.Cameras.push(copy); select(copy.Id, 'cam'); afterEdit(); setHint(`دوربین ${copy.Code} ساخته شد.`);
  }
  function rotateSelected(delta) { const c = selectedCamera(); if (!c) return; beginEdit(c.Id + ':rot'); c.Angle = Geo.norm360(c.Angle + delta); afterEdit(); refreshLive(); }
  function nudgeSelected(dx, dy) {
    const c = selectedCamera(), r = selectedRack(), o = selectedObstacle(); const it = c || r || o; if (!it) return;
    beginEdit(it.Id + ':nudge'); it.X = Math.min(project.PlanWidth, Math.max(0, it.X + dx)); it.Y = Math.min(project.PlanHeight, Math.max(0, it.Y + dy)); afterEdit();
  }

  function onKeyDown(e) {
    const t = e.target;
    if (t && (t.tagName === 'INPUT' || t.tagName === 'TEXTAREA' || t.tagName === 'SELECT')) return;
    if (!$('modalBackdrop').classList.contains('hidden')) { if (e.key === 'Escape') closeModal(null); return; }
    if (e.ctrlKey && (e.key === 'z' || e.key === 'Z')) { e.preventDefault(); if (e.shiftKey) redo(); else undo(); return; }
    if (e.ctrlKey && (e.key === 'y' || e.key === 'Y')) { e.preventDefault(); redo(); return; }
    if (e.ctrlKey && (e.key === 's' || e.key === 'S')) { e.preventDefault(); saveProject(); return; }
    if (e.ctrlKey && (e.key === 'e' || e.key === 'E')) { e.preventDefault(); openExport(); return; }
    if (e.key === ' ') { spaceDown = true; return; }
    if (e.key === 'Escape') { if (draft.zone.length || draft.wall || draft.obstacle) { draft = { zone: [], wall: null, obstacle: null }; if (mode !== 'select') setMode('select'); render(); } else if (mode !== 'select') setMode('select'); else select(null, null); return; }
    if (e.key === 'Enter' && mode === 'zone') { finishZone(); return; }
    if (!project || !project.PlanWidth) return;
    if (e.key === 'Delete' || e.key === 'Backspace') { if (mode === 'select') deleteSelected(); e.preventDefault(); return; }
    const sel = selectedCamera();
    if (sel && !e.ctrlKey && !e.altKey) {
      if (e.key === 'r' || e.key === 'R') { rotateSelected(e.shiftKey ? -5 : 5); return; }
      if (e.key === '[') { rotateSelected(-5); return; }
      if (e.key === ']') { rotateSelected(5); return; }
    }
    if (selectedKind === 'cam' || selectedKind === 'rack' || selectedKind === 'obstacle') {
      const step = e.shiftKey ? 10 : 2;
      if (e.key === 'ArrowLeft') { nudgeSelected(-step, 0); e.preventDefault(); }
      else if (e.key === 'ArrowRight') { nudgeSelected(step, 0); e.preventDefault(); }
      else if (e.key === 'ArrowUp') { nudgeSelected(0, -step); e.preventDefault(); }
      else if (e.key === 'ArrowDown') { nudgeSelected(0, step); e.preventDefault(); }
    }
  }
  function onKeyUp(e) { if (e.key === ' ') spaceDown = false; }

  // ============ دیالوگ‌ها ============
  const backdrop = $('modalBackdrop');
  let modalResolve = null;
  function openModal(title, bodyEl, buttons) {
    return new Promise(resolve => {
      modalResolve = resolve;
      $('modalTitle').textContent = title; const mb = $('modalBody'); mb.innerHTML = ''; mb.append(bodyEl);
      const mf = $('modalFoot'); mf.innerHTML = '';
      for (const b of buttons) {
        const el = h('button', { class: 'btn ' + (b.cls || ''), text: b.text });
        el.addEventListener('click', () => {
          const val = b.get ? b.get() : (b.value !== undefined ? b.value : true);
          if (b.validate && b.validate(val) === false) return;
          closeModal(val === undefined ? null : val);
        });
        mf.append(el);
      }
      backdrop.classList.remove('hidden');
      const focusEl = mb.querySelector('input,select,textarea'); if (focusEl) setTimeout(() => focusEl.focus(), 30);
    });
  }
  function closeModal(v) { backdrop.classList.add('hidden'); const r = modalResolve; modalResolve = null; if (r) r(v === undefined ? null : v); }
  $('modalClose').addEventListener('click', () => closeModal(null));
  backdrop.addEventListener('mousedown', (e) => { if (e.target === backdrop) closeModal(null); });

  function promptNumber(title, message, value, min, max, step, label) {
    const inp = h('input', { class: 'ctrl', dir: 'ltr', type: 'number', min: fmtNum(min), max: fmtNum(max), step: fmtNum(step || 1), value: fmtNum(value) });
    const body = h('div', null, h('div', { class: 'hint', text: message, style: 'font-size:13px;line-height:2;margin-bottom:8px' }), h('div', { class: 'row' }, h('label', { text: label || '' }), inp));
    return openModal(title, body, [
      { text: 'تأیید', cls: 'primary', get: () => { const v = parseFloat(inp.value); return isFinite(v) ? Math.min(max, Math.max(min, v)) : null; }, validate: (v) => v !== null },
      { text: 'انصراف', get: () => null }
    ]);
  }
  function confirmModal(title, message, okText) {
    return openModal(title, h('div', { class: 'hint', style: 'font-size:13px;line-height:2;white-space:pre-line', text: message }), [{ text: okText || 'تأیید', cls: 'primary', value: true }, { text: 'انصراف', value: false }]);
  }
  function alertModal(title, message) { return openModal(title, h('div', { class: 'hint', style: 'font-size:13px;line-height:2;white-space:pre-line', text: message }), [{ text: 'باشه', cls: 'primary', value: true }]); }

  function openModelLibrary() {
    let sel = -1;
    const tbody = h('tbody');
    const table = h('table', { class: 'ml-table' }, h('thead', null, h('tr', null, ['دوره', 'برند', 'مدل', 'نوع نصب', 'لنز / حسگر', 'MP', 'HRes', 'FOV', 'برد (م)', 'PoE'].map(t => h('th', { text: t })))), tbody);
    const search = h('input', { class: 'ctrl', type: 'text', dir: 'auto', placeholder: 'جست‌وجو: برند، مدل، نوع یا لنز...', style: 'margin-bottom:8px' });
    let shown = MODELS.slice();
    function fill() {
      const q = search.value.trim().toLowerCase(); tbody.innerHTML = ''; sel = -1;
      shown = MODELS.filter(m => !q || [m.edition || '', m.brand, m.model, m.kind, m.lens, String(m.mp), String(m.hres || '')].some(x => x.toLowerCase().includes(q)));
      shown.forEach((m, i) => { const tr = h('tr', { onclick: () => { sel = i; [...tbody.children].forEach(c => c.classList.remove('sel')); tr.classList.add('sel'); }, ondblclick: () => closeModal(shown[i]) },
        h('td', { text: m.edition || '—' }), h('td', { text: m.brand }), h('td', { text: m.model }), h('td', { text: m.kind }), h('td', { text: m.lens }), h('td', { text: faNum(m.mp, '0') }), h('td', { text: m.hres ? faNum(m.hres, '0') : '—' }), h('td', { text: faNum(m.fov, '0.0') + '°' }), h('td', { text: faNum(m.range, '0.0') }), h('td', { text: faNum(m.poe, '0.0') }));
        tbody.append(tr); });
    }
    search.addEventListener('input', fill); fill();
    const body = h('div', null, search, h('div', { style: 'max-height:52vh;overflow:auto;border:1px solid #e2e8f0;border-radius:6px' }, table));
    return openModal('کتابخانهٔ مدل‌های دوربین', body, [
      { text: 'انتخاب مدل', cls: 'primary', get: () => sel >= 0 ? shown[sel] : null, validate: (v) => v !== null },
      { text: 'انصراف', get: () => null }
    ]);
  }

  function showHelp() {
    const text = [
      'راهنمای سریع — استودیو طراحی شبکه و دوربین مداربسته (نسخهٔ وب)',
      '',
      '۱) شروع: «بارگذاری پلان» (تصویر یا PDF چندصفحه‌ای) یا «پروژهٔ نمونه». برای PDF شمارهٔ صفحه و سپس عرض واقعی پلان (متر) پرسیده می‌شود (A3 در ۱:۱۰۰ = ۴۲ متر).',
      '۲) افزودن دوربین: «＋ افزودن دوربین» را بزنید و روی محل نصب کلیک کنید؛ هر کلیک یک دوربین می‌سازد. Esc = پایان.',
      '۳) چرخاندن دوربین: دوربین را انتخاب کنید و دستگیرهٔ دایره‌ای (＋) جلوی آن را بکشید. با Shift گام ۱۵°، یا کلیدهای R / [ / ]، یا دکمه‌های ±۱۵° / ±۴۵° در بازرس، یا عدد «زاویه دید». دستگیره‌های مربعی دو طرف مخروط، FOV را باز/بسته می‌کنند.',
      '۴) جابه‌جایی: دوربین/رک/مانع را بکشید یا با کلیدهای جهت‌دار جابه‌جا کنید. چرخ ماوس = زوم، کشیدن با دکمهٔ راست/میانی = جابه‌جایی نما.',
      '۵) مانع (ستون / میز / کنسول): با «▦ افزودن مانع (ستون/میز)» کلیک و بکشید تا مستطیل مانع ساخته شود؛ کلیک ساده = ستون ۰٫۸×۰٫۸ متر. دید دوربین‌های مقابل پشت مانع قطع می‌شود و نقطهٔ کور پشت آن در محاسبهٔ پوشش و «نقاط کور» لحاظ می‌شود. عرض/عمق/زاویه را از بازرس تغییر دهید.',
      '۶) دیوار/خط مانع: با «〰 دیوار/خط مانع» پاره‌خط بکشید؛ دید دوربین‌ها پشت آن قطع می‌شود.',
      '۷) ناحیهٔ هدف: با «⬠ ترسیم ناحیه» گوشه‌ها را کلیک کنید (کلیک روی نقطهٔ اول / دوبار کلیک / Enter / کلیک راست = پایان). درصد پوشش هر ناحیه با راستری‌سازی مخروط‌ها محاسبه می‌شود. در بازرس ناحیه «سطح کیفیت لازم» را انتخاب کنید (IEC 62676-4:2025: Overview ۲۰، Outline ۴۰، Discern ۸۰، Perceive ۱۲۵، Characterise ۲۵۰، Validate ۵۰۰، Scrutinise ۱۵۰۰ پیکسل بر متر)؛ انطباق یعنی تراکم پیکسل افقی بر متر در همهٔ نقاط ناحیه به آن سطح برسد. «نقاط کور» را روشن کنید: قرمز = بدون پوشش، کهربایی = زیر سطح کیفی.',
      '۸) رک: با «▣ افزودن رک» روی پلان کلیک کنید؛ در بازرس NVR، هارد، سوئیچ PoE و بودجهٔ وات را تنظیم کنید. کابل همهٔ دوربین‌ها خودکار به رکشان محاسبه می‌شود (حد ۹۰ متر Cat6).',
      '۹) خروجی: «⤓ خروجی PDF» چهار صفحهٔ A3 می‌سازد: پلان با لایه‌ها و راهنمای پلان، جدول مشخصات دوربین‌ها، مشخصات رک‌ها + یادداشت‌های اجرایی، و گزارش انطباق با استاندارد کیفیت تصویر (انطباق نواحی، سطوح قابل دستیابی هر دوربین در انتهای برد، جدول سطوح). PNG/JPG هم پشتیبانی می‌شود.',
      '۱۰) ذخیره/بازکردن: پروژه در فایل ‎*.cctv.json‎ ذخیره می‌شود — همان فایلی که نسخهٔ WinForms هم می‌خواند و می‌نویسد. Ctrl+Z واگرد، Ctrl+Y ازنو، Ctrl+S ذخیره، Ctrl+E خروجی.'
    ].join('\n');
    return openModal('راهنمای سریع', h('div', { style: 'white-space:pre-line;line-height:2.1;font-size:13px' }, text), [{ text: 'بستن', cls: 'primary', value: true }]);
  }

  // ============ خروجی ============
  async function openExport() {
    if (!project || !(project.PlanWidth > 0)) { toast('ابتدا پلان را بارگذاری کنید یا پروژهٔ نمونه را باز کنید.'); return; }
    const info = `دوربین‌ها: ${faNum(project.Cameras.length, '0')} — رک‌ها: ${faNum(project.Racks.length, '0')} — نواحی هدف: ${faNum(project.Zones.length, '0')} — پلان: ${Math.round(project.PlanWidth)}×${Math.round(project.PlanHeight)} پیکسل`;
    const fSel = h('select', { class: 'ctrl' }, h('option', { value: 'pdf', text: 'PDF — چهار صفحه: پلان + جدول دوربین‌ها + رک‌ها + گزارش انطباق با استاندارد' }), h('option', { value: 'png', text: 'PNG — تصویر با کیفیت بالا' }), h('option', { value: 'jpg', text: 'JPG — تصویر کم‌حجم' }));
    const dSel = h('select', { class: 'ctrl' }, h('option', { value: '150', text: '۱۵۰ — پیش‌نمایش سریع' }), h('option', { value: '200', text: '۲۰۰ — پیشنهادی برای A3', selected: true }), h('option', { value: '300', text: '۳۰۰ — چاپ با کیفیت' }));
    dSel.value = '200';
    const pSel = h('select', { class: 'ctrl' }, h('option', { value: 'all', text: 'هر چهار صفحه (کامل)' }), h('option', { value: '1', text: 'فقط صفحهٔ ۱ (پلان)' }));
    const cCables = h('input', { type: 'checkbox' }); cCables.checked = true;
    const cDori = h('input', { type: 'checkbox' });
    const cBlind = h('input', { type: 'checkbox' });
    fSel.addEventListener('change', () => { pSel.disabled = fSel.value !== 'pdf'; });
    const body = h('div', null,
      h('div', { class: 'hint', text: info, style: 'margin-bottom:8px' }),
      h('div', { class: 'row' }, h('label', { text: 'قالب خروجی:' }), fSel),
      h('div', { class: 'row' }, h('label', { text: 'کیفیت / DPI:' }), dSel),
      h('div', { class: 'row' }, h('label', { text: 'صفحه‌ها:' }), pSel),
      h('label', { class: 'chk' }, cCables, ' نمایش مسیر کابل‌ها روی پلان'),
      h('label', { class: 'chk' }, cDori, ' نمایش نوارهای سطح کیفیت (IEC 62676-4:2025: Overview تا Scrutinise)'),
      h('label', { class: 'chk' }, cBlind, ' نمایش نقاط کور و نقاط زیر سطح روی پلان (قرمز = بدون پوشش، کهربایی = زیر سطح)'),
      h('div', { class: 'hint', text: 'خروجی PDF شامل: صفحهٔ ۱ — پلان با مخروط‌های دید، مسیر کابل و راهنمای پلان؛ صفحهٔ ۲ — جدول مشخصات دوربین‌ها؛ صفحهٔ ۳ — مشخصات رک‌ها، تجهیزات و یادداشت‌های اجرایی؛ صفحهٔ ۴ — گزارش انطباق با استاندارد کیفیت تصویر: جدول انطباق نواحی، سطوح قابل دستیابی هر دوربین در انتهای برد و جدول سطوح استاندارد.' }),
      h('div', { class: 'hint brand-note', text: 'توجه: همهٔ خروجی‌ها (PDF / PNG / JPG) به‌صورت ثابت دارای واترمارک و امضای CctvStudio هستند؛ این واترمارک بخشی از موتور گزارش است و قابل حذف یا غیرفعال‌سازی نیست.' }));
    const opt = await openModal('خروجی گرفتن از پروژه', body, [{ text: 'خروجی بگیر...', cls: 'primary', get: () => ({ format: fSel.value, dpi: +dSel.value, allPages: pSel.value === 'all', showCables: cCables.checked, showDori: cDori.checked, showBlind: cBlind.checked }) }, { text: 'انصراف', get: () => null }]);
    if (!opt) return;
    toast('در حال ساخت خروجی...', 8000);
    setTimeout(() => {
      try {
        const sum = Calc.buildSummary(project, coverage);
        const out = R.buildExport(project, planImg, sum, coverage, opt);
        for (const f of out.files) download(f.name, f.blob);
        toast(out.files.length > 1 ? `${faNum(out.files.length, '0')} فایل خروجی ساخته شد و دانلود شد.` : `خروجی ساخته شد: ${out.files[0].name}`, 4000);
      } catch (err) { console.error(err); alertModal('خطا در ساخت خروجی', String(err && err.message || err)); }
    }, 60);
  }

  // ============ فایل‌ها: پروژه و پلان ============
  function updateTitle() { const nm = (project && project.Name ? project.Name : 'پروژه') + (dirty ? ' *' : ''); $('projTitle').textContent = nm + ' — CctvStudio'; document.title = $('projTitle').textContent + ' | استودیو طراحی شبکه و دوربین مداربسته'; }

  async function confirmDiscard() {
    if (!dirty) return true;
    const r = await openModal('تغییرات ذخیره نشده', h('div', { class: 'hint', style: 'font-size:13px;line-height:2', text: 'تغییرات فعلی ذخیره نشده است. ذخیره شود؟' }), [{ text: 'ذخیره', cls: 'primary', value: 'save' }, { text: 'بدون ذخیره ادامه', value: 'discard' }, { text: 'انصراف', value: 'cancel' }]);
    if (r === 'cancel' || r === null) return false;
    if (r === 'save') return await saveProject();
    return true;
  }

  function saveProject() {
    try {
      dirty = false; updateTitle();
      const blob = new Blob([JSON.stringify(project, null, 1)], { type: 'application/json' });
      download(((project.Name || 'پروژه').replace(/[\\/:*?"<>|]/g, '-').trim()) + '.cctv.json', blob);
      setHint('پروژه ذخیره شد (فایل ‎*.cctv.json‎ در پوشهٔ دانلود).');
      return true;
    } catch (e) { alertModal('خطا در ذخیرهٔ پروژه', String(e && e.message || e)); return false; }
  }

  $('fileProject').addEventListener('change', async (e) => {
    const f = e.target.files[0]; e.target.value = ''; if (!f) return;
    if (!(await confirmDiscard())) return;
    try {
      const text = await f.text(); const p = normalize(JSON.parse(text));
      await setProject(p, f.name);
      setHint('پروژه بارگذاری شد: ' + f.name);
    } catch (err) { console.error(err); alertModal('خطا در باز کردن پروژه', String(err && err.message || err)); }
  });

  function decodePlanImg(p) {
    return new Promise((resolve) => {
      if (!p.PlanImageBase64 || !(p.PlanWidth > 0)) { resolve(null); return; }
      const img = new Image();
      img.onload = () => resolve(img);
      img.onerror = () => resolve(null);
      img.src = (p.PlanImageBase64.startsWith('iVBOR') ? 'data:image/png;base64,' : 'data:image/jpeg;base64,') + p.PlanImageBase64;
    });
  }

  async function setProject(p, sourceName, keepDirty) {
    project = normalize(p); coverage = null; selectedId = null; selectedKind = null; undoStack = []; redoStack = []; editTag = '';
    draft = { zone: [], wall: null, obstacle: null }; mode = 'select'; canvas.style.cursor = 'default';
    planImg = await decodePlanImg(project);
    view.fit = true;
    dirty = !!keepDirty;
    refreshAll(); scheduleCoverage();
    setHint(sourceName ? 'پروژه بارگذاری شد: ' + sourceName : (project.Zones.length ? 'پروژهٔ نمونه باز شد — دوربین اضافه/جابه‌جا کنید، بچرخانید و خروجی بگیرید.' : 'برای شروع، پلان را بارگذاری کنید یا پروژهٔ نمونه را باز کنید.'));
  }

  async function newProject() {
    if (!(await confirmDiscard())) return;
    await setProject({ Name: 'پروژه جدید', Title: 'پلان جانمایی دوربین‌های مداربسته (CCTV)', Subtitle: '', Client: '', ProjectLabel: '', SheetNo: '۱', ScaleLabel: '۱:۱۰۰', DateText: '', PlanWidth: 0, PlanHeight: 0, MetersPerPixel: 0.01, PlanSourceName: '', PlanImageBase64: '', Cameras: [], Racks: [], Zones: [], Walls: [], Obstacles: [], LegendNotes: [], ScheduleNotes: [], ExecNotes: [], StandardNotes: [], RackConnectionNote: '', Settings: { Standard: Standard.ID_2025 } }, null);
    setHint('پروژهٔ جدید ساخته شد. «بارگذاری پلان» را بزنید.');
  }

  async function loadSample(ask) {
    if (ask && !(await confirmDiscard())) return;
    if (!window.SAMPLE_PROJECT) { alertModal('نمونه موجود نیست', 'فایل sample/sample.js پیدا نشد.'); return; }
    const p = deepClone(window.SAMPLE_PROJECT);
    await setProject(p, null);
    dirty = false; updateTitle();
  }

  // ---------- بارگذاری پلان (تصویر یا PDF) ----------
  $('filePlan').addEventListener('change', (e) => { const f = e.target.files[0]; e.target.value = ''; if (f) handlePlanFile(f); });

  async function handlePlanFile(file) {
    const hasContent = project && (project.Cameras.length || project.Racks.length || project.Zones.length || project.Walls.length || project.Obstacles.length);
    if (hasContent) {
      const ok = await confirmModal('بارگذاری پلان جدید', 'با بارگذاری پلان جدید، دوربین‌ها، رک‌ها، نواحی، موانع و دیوارهای فعلی حذف می‌شوند.\nادامه می‌دهید؟', 'بله، ادامه');
      if (!ok) return;
    }
    const name = file.name, ext = (name.split('.').pop() || '').toLowerCase();
    let srcCanvas = null, defaultWidthM = 42, pageInfo = '';
    try {
      if (ext === 'pdf') {
        if (!window.pdfjsLib) { alertModal('خطا', 'کتابخانهٔ PDF بارگذاری نشده است (vendor/pdf.min.js).'); return; }
        pdfjsLib.GlobalWorkerOptions.workerSrc = 'vendor/pdf.worker.min.js';
        const buf = await file.arrayBuffer();
        const pdf = await pdfjsLib.getDocument({ data: buf }).promise;
        let pageNo = 1;
        if (pdf.numPages > 1) {
          pageNo = await promptNumber('انتخاب صفحهٔ PDF', `این PDF ${faNum(pdf.numPages, '0')} صفحه دارد. شمارهٔ صفحهٔ پلان را وارد کنید:`, 1, 1, pdf.numPages, 1, 'شمارهٔ صفحه:');
          if (!pageNo) return; pageNo = Math.round(pageNo);
        }
        const page = await pdf.getPage(pageNo);
        const vp1 = page.getViewport({ scale: 1 });       // pt (72dpi)
        defaultWidthM = Math.round(vp1.width * 25.4 / 72 / 10) / 100 * 100; // A3 → 42, A2 → 59
        const scale = Math.min(4, 3600 / vp1.width);
        const vp = page.getViewport({ scale });
        srcCanvas = document.createElement('canvas'); srcCanvas.width = Math.round(vp.width); srcCanvas.height = Math.round(vp.height);
        await page.render({ canvasContext: srcCanvas.getContext('2d'), viewport: vp }).promise;
        pageInfo = ` — صفحهٔ ${faNum(pageNo, '0')}`;
      } else {
        srcCanvas = await loadImageToCanvas(file);
      }
    } catch (err) { console.error(err); alertModal('خطا در خواندن فایل پلان', String(err && err.message || err)); return; }
    if (!srcCanvas) return;
    // حداکثر عرض ۶۰۰۰ پیکسل
    if (srcCanvas.width > 6000) { const c2 = document.createElement('canvas'); c2.width = 6000; c2.height = Math.round(srcCanvas.height * 6000 / srcCanvas.width); c2.getContext('2d').drawImage(srcCanvas, 0, 0, c2.width, c2.height); srcCanvas = c2; }
    const widthM = await promptNumber('مقیاس پلان', 'عرض واقعی پلان (متر) را وارد کنید.\nمثلاً برگهٔ A3 در مقیاس ۱:۱۰۰ یعنی ۴۲ متر؛ A2 در ۱:۱۰۰ یعنی ۵۹٫۴ متر.', defaultWidthM || 42, 1, 5000, 1, 'عرض واقعی پلان (متر):');
    if (!widthM) return;
    pushUndo();
    project.Cameras = []; project.Racks = []; project.Zones = []; project.Walls = []; project.Obstacles = [];
    project.PlanWidth = srcCanvas.width; project.PlanHeight = srcCanvas.height; project.MetersPerPixel = widthM / srcCanvas.width;
    project.PlanSourceName = name + pageInfo;
    project.PlanImageBase64 = srcCanvas.toDataURL('image/jpeg', 0.86).split(',')[1];
    planImg = new Image(); planImg.src = srcCanvas.toDataURL('image/jpeg', 0.86);
    await new Promise(r => { if (planImg.complete) r(); else planImg.onload = r; });
    coverage = null; selectedId = null; selectedKind = null; view.fit = true;
    dirty = true; refreshAll(); scheduleCoverage();
    setHint(`پلان بارگذاری شد (${srcCanvas.width}×${srcCanvas.height} پیکسل — عرض ${faNum(widthM)} متر). حالا با «＋ افزودن دوربین» روی پلان کلیک کنید.`);
  }
  function loadImageToCanvas(file) {
    return new Promise((resolve, reject) => {
      const url = URL.createObjectURL(file); const img = new Image();
      img.onload = () => { const c = document.createElement('canvas'); c.width = img.naturalWidth; c.height = img.naturalHeight; const g = c.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, c.width, c.height); g.drawImage(img, 0, 0); URL.revokeObjectURL(url); resolve(c); };
      img.onerror = () => { URL.revokeObjectURL(url); reject(new Error('تصویر قابل خواندن نیست')); };
      img.src = url;
    });
  }

  // ============ تب‌ها و رویدادها ============
  function initTabs() {
    const wire = (tabsId, fn) => { const tabs = $(tabsId); tabs.querySelectorAll('.tab').forEach(t => t.addEventListener('click', () => { tabs.querySelectorAll('.tab').forEach(x => x.classList.remove('active')); t.classList.add('active'); fn(t.dataset.tab); })); };
    wire('rightTabs', (tab) => { $('inspectorTab').classList.toggle('hidden', tab !== 'inspector'); $('summaryTab').classList.toggle('hidden', tab !== 'summary'); if (tab === 'summary') renderSummary(); });
    wire('leftTabs', (tab) => { $('camsTab').classList.toggle('hidden', tab !== 'cams'); $('racksTab').classList.toggle('hidden', tab !== 'racks'); });
  }

  function initEvents() {
    canvas.addEventListener('pointerdown', (e) => { try { canvas.setPointerCapture(e.pointerId); } catch (err) { /* ignore */ } onPointerDown(e); });
    canvas.addEventListener('pointermove', (e) => {
      // در صورت ادغام رویدادها، آخرین نقطهٔ واقعی ماوس پردازش شود
      let ev = e;
      if (typeof e.getCoalescedEvents === 'function') { const ce = e.getCoalescedEvents(); if (ce && ce.length) ev = ce[ce.length - 1]; }
      onPointerMove(ev);
    });
    window.addEventListener('pointerup', onPointerUp);
    canvas.addEventListener('wheel', onWheel, { passive: false });
    canvas.addEventListener('dblclick', onDblClick);
    canvas.addEventListener('contextmenu', (e) => e.preventDefault());
    window.addEventListener('keydown', onKeyDown); window.addEventListener('keyup', onKeyUp);
    window.addEventListener('resize', () => render());
    document.querySelectorAll('#zoomBox button').forEach(b => b.addEventListener('click', () => {
      if (!project || !project.PlanWidth) return;
      const cx = canvas.clientWidth / 2, cy = canvas.clientHeight / 2, d = b.dataset.zoom;
      if (d === 'in') zoomAt(cx, cy, 1.25); else if (d === 'out') zoomAt(cx, cy, 1 / 1.25); else { view.fit = true; render(); }
      renderStatus();
    }));
    // جلوگیری از منوی مرورگر روی نوار ابزار
    $('toolbar').addEventListener('contextmenu', (e) => e.preventDefault());
  }

  // ============ شروع ============
  function init() {
    buildToolbar(); initTabs(); initEvents(); refreshToolbar();
    window.CctvApp = {
      get project() { return project; }, get coverage() { return coverage; }, get view() { return view; }, get selection() { return { id: selectedId, kind: selectedKind }; },
      select, setMode, undo, redo, openExport, loadSample, setProject, render,
      computeNow: () => { coverage = Coverage.computeZones(project); onCoverage(); return coverage; },
      // قلاب‌های تست
      clientPoint: (x, y) => { const r = canvas.getBoundingClientRect(), s = toScreen(x, y); return { x: r.left + s.x, y: r.top + s.y }; },
      camScreen: (code) => {
        const c = project.Cameras.find(k => k.Code === code), cen = toScreen(c.X, c.Y), Rr = camRadiusPx(), a = c.Angle * DEG, r = canvas.getBoundingClientRect();
        return { cx: r.left + cen.x, cy: r.top + cen.y, rot: { x: r.left + cen.x + Math.cos(a) * (Rr + 30 * ui()), y: r.top + cen.y + Math.sin(a) * (Rr + 30 * ui()) },
          fovPlus: { x: r.left + cen.x + Math.cos((c.Angle + c.Fov / 2) * DEG) * (Rr + 16 * ui()), y: r.top + cen.y + Math.sin((c.Angle + c.Fov / 2) * DEG) * (Rr + 16 * ui()) }, angle: c.Angle, fov: c.Fov };
      },
      canvasRect: () => { const r = canvas.getBoundingClientRect(); return { left: r.left, top: r.top, width: r.width, height: r.height }; },
      exportSizes: (opts) => { const out = R.buildExport(project, planImg, Calc.buildSummary(project, coverage), coverage, opts); return out.files.map(f => ({ name: f.name, size: f.blob.size })); },
      exportBase64: async (opts) => {
        const out = R.buildExport(project, planImg, Calc.buildSummary(project, coverage), coverage, opts); const u8 = new Uint8Array(await out.files[0].blob.arrayBuffer());
        let s = ''; const CH = 0x8000; for (let i = 0; i < u8.length; i += CH) s += String.fromCharCode.apply(null, u8.subarray(i, i + CH)); return btoa(s);
      },
    };
    loadSample(false);
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();
