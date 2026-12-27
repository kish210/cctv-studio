/* استودیوی سادهٔ وب — افزودن رک و دوربین روی پلان، محاسبهٔ فوری کابل، و نمایش پوشش دوربین انتخاب‌شده
   بر اساس مشخصات واقعی لنز (HRes و HFOV دیتاشیت رسمی سازنده). از همان هستهٔ محاسبات (core.js) و رندر (render.js) استفاده می‌کند. */
(function () {
  'use strict';
  const { Geo, Coverage, Calc, Standard, faNum, faDigits, DEG, RAD } = window.CctvCore;
  const R = window.CctvRender;
  const $ = (id) => document.getElementById(id);
  const PERCEIVE_PX = 125;

  // ============ کمکی‌های DOM ============
  function h(tag, attrs, ...kids) {
    const el = document.createElement(tag);
    if (attrs) for (const k in attrs) {
      const v = attrs[k]; if (v == null || v === false) continue;
      if (k === 'text') el.textContent = v;
      else if (k === 'html') el.innerHTML = v;
      else if (k === 'class') el.className = v;
      else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
      else if (k === 'value' || k === 'checked' || k === 'disabled' || k === 'selected') el[k] = v;
      else el.setAttribute(k, v);
    }
    for (const kd of kids.flat(9)) if (kd != null && kd !== false && kd !== '') el.append(kd.nodeType ? kd : document.createTextNode(String(kd)));
    return el;
  }
  let toastTimer = null;
  function toast(msg, ms) { const t = $('sToast'); t.innerHTML = msg; t.classList.remove('hidden'); clearTimeout(toastTimer); toastTimer = setTimeout(() => t.classList.add('hidden'), ms || 4200); }

  // ============ کتابخانهٔ مدل‌ها و مشخصات واقعی لنز ============
  // official: مشخصات از دیتاشیت رسمی سازنده (۲۰۲۵) — HRes، VRes و FOV افقی دقیق همان لنز
  // zoom/fovr: دام موتورایز متغیر — بازهٔ فاصلهٔ کانونی (mm) و بازهٔ FOV افقی دیتاشیت [تله، پهن]
  const MODELS = [
    { official: true, edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD2387G3-LI(2U)Y', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 8MP — 2.8 mm (FOV ۱۰۸٫۸°)', mp: 8, hres: 3840, vres: 2160, fov: 108.8, poe: 11, bitrate: 6 },
    { official: true, edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD2387G3-LI(2U)Y', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 8MP — 4 mm (FOV ۹۳٫۳°)', mp: 8, hres: 3840, vres: 2160, fov: 93.3, poe: 11, bitrate: 6 },
    { official: true, edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD1347G3-LIU', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 4MP — 2.8 mm (FOV ۹۵٫۷°)', mp: 4, hres: 2560, vres: 1440, fov: 95.7, poe: 7.3, bitrate: 4 },
    { official: true, edition: '۲۰۲۵', brand: 'هایک‌ویژن', model: 'DS-2CD1347G3-LIU', kind: 'تورنت سقفی', lens: 'ColorVu 3.0 4MP — 4 mm (FOV ۷۹٫۶°)', mp: 4, hres: 2560, vres: 1440, fov: 79.6, poe: 7.3, bitrate: 4 },
    { official: true, edition: '۲۰۲۵', brand: 'داهوا', model: 'IPC-HDBW3849R-ZAS-IL', kind: 'دام سقفی', lens: 'WizSense 3 8MP — 2.7–13.5 mm موتورایز (FOV ۱۱۴–۳۲°)', mp: 8, hres: 3840, vres: 2160, fov: 114, poe: 11.3, bitrate: 6, zoom: [2.7, 13.5], fovr: [32, 114] },
    { official: true, edition: '۲۰۲۵', brand: 'داهوا', model: 'IPC-HDBW3449R-ZAS-IL', kind: 'دام سقفی', lens: 'WizSense 3 4MP — 2.7–13.5 mm موتورایز (FOV ۱۰۴–۲۹°)', mp: 4, hres: 2688, vres: 1520, fov: 104, poe: 11.0, bitrate: 4, zoom: [2.7, 13.5], fovr: [29, 104] },
    // ---------- مدل‌های عمومی کتابخانه (FOV تقریبی؛ از دیتاشیت ۲۰۲۵ تأیید نشده) ----------
    { brand: 'هایک‌ویژن', model: 'DS-2CD2347G2-LU', kind: 'تورنت سقفی', lens: 'ColorVu 4MP — 2.8 mm', mp: 4, fov: 108, poe: 5.5, bitrate: 3 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2347G2-LU', kind: 'تورنت سقفی', lens: 'ColorVu 4MP — 4 mm', mp: 4, fov: 84, poe: 5.5, bitrate: 3 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2387G2-LU', kind: 'تورنت سقفی', lens: 'ColorVu 8MP — 2.8 mm', mp: 8, fov: 106, poe: 7, bitrate: 6 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2143G2-I', kind: 'دام سقفی', lens: 'AcuSense 4MP — 2.8 mm', mp: 4, fov: 104, poe: 6, bitrate: 3 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2T47G2-L', kind: 'بولت', lens: 'ColorVu 4MP — 4 mm', mp: 4, fov: 84, poe: 6.5, bitrate: 3 },
    { brand: 'هایک‌ویژن', model: 'DS-2CD2T87G2-L', kind: 'بولت', lens: 'ColorVu 8MP — 4 mm', mp: 8, fov: 82, poe: 8, bitrate: 6 },
    { brand: 'هایک‌ویژن', model: 'DS-2DE4A425IW-DE', kind: 'دام PTZ', lens: 'PTZ 4MP — 4.8–120 mm (۲۵×)', mp: 4, fov: 58, poe: 12, bitrate: 6 },
    { brand: 'داهوا', model: 'IPC-HDBW5442E-ZE', kind: 'دام سقفی', lens: 'WizMind 4MP — 2.7–12 mm موتورایز', mp: 4, fov: 95, poe: 9, bitrate: 4 },
    { brand: 'داهوا', model: 'IPC-HDBW5442E-ZE', kind: 'دام سقفی', lens: 'WizMind 4MP — 2.8 mm', mp: 4, fov: 106, poe: 7, bitrate: 4 },
    { brand: 'داهوا', model: 'IPC-HDBW5842E-ZE', kind: 'دام سقفی', lens: 'WizMind 8MP — 2.7–12 mm موتورایز', mp: 8, fov: 95, poe: 10, bitrate: 6 },
    { brand: 'داهوا', model: 'IPC-HDW2431T-AS-S2', kind: 'تورنت سقفی', lens: '4MP — 2.8 mm', mp: 4, fov: 104, poe: 5.5, bitrate: 4 },
    { brand: 'داهوا', model: 'IPC-HDBW2431E-S-S2', kind: 'دام سقفی', lens: '4MP — 2.8 mm', mp: 4, fov: 102, poe: 5.5, bitrate: 4 },
    { brand: 'داهوا', model: 'IPC-HFW5442E-ZE', kind: 'بولت', lens: 'WizMind 4MP — 2.7–12 mm موتورایز', mp: 4, fov: 95, poe: 9.5, bitrate: 4 },
    { brand: 'داهوا', model: 'IPC-EBW81242', kind: 'فیش‌آی ۳۶۰°', lens: 'فیش‌آی 12MP — 1.98 mm', mp: 12, fov: 360, poe: 10, bitrate: 8, fisheye: true },
    { brand: 'داهوا', model: 'SD49425XB-HNR', kind: 'دام PTZ', lens: 'PTZ 4MP — 4.8–120 mm (۲۵×)', mp: 4, fov: 58, poe: 13, bitrate: 6 },
  ];

  /** FOV افقی معادل فاصلهٔ کانونی f برای دام موتورایز — قانون لنز عدسی‌سان: tan(FOV/2) = k(f)/f.
      k به‌صورت خطی بین دو سر بازهٔ دیتاشیت درون‌یابی می‌شود تا در ۲٫۷ mm و ۱۳٫۵ mm دقیقاً همان FOV دیتاشیت به دست آید. */
  function kRange(m) { return { kW: m.zoom[0] * Math.tan(m.fovr[1] * DEG / 2), kT: m.zoom[1] * Math.tan(m.fovr[0] * DEG / 2) }; }
  function fovAtZoom(m, focal) {
    const f = Math.max(m.zoom[0], Math.min(m.zoom[1], focal));
    const { kW, kT } = kRange(m), t = (f - m.zoom[0]) / (m.zoom[1] - m.zoom[0]);
    return 2 * Math.atan((kW + (kT - kW) * t) / f) * RAD;
  }
  function focalAtFov(m, fov) {
    const ff = Math.max(m.fovr[0], Math.min(m.fovr[1], fov)), T = Math.tan(ff * DEG / 2);
    const { kW, kT } = kRange(m), dk = kT - kW, df = m.zoom[1] - m.zoom[0];
    const t = (T * m.zoom[0] - kW) / (dk - T * df);
    return m.zoom[0] + Math.max(0, Math.min(1, t)) * df;
  }
  /** فاصله‌ای که این لنز در آن به تراکم Perceive (۱۲۵ px/m) می‌رسد — برد مفید پوشش */
  function perceiveRange(c) { return Coverage.doriDistance(c, PERCEIVE_PX); }
  function findModel(c) {
    let hit = MODELS.find(m => m.model === c.Model && m.lens === c.Lens);
    if (!hit && c.Lens) hit = MODELS.find(m => m.model === c.Model && (String(c.Lens).includes(m.lens) || m.lens.includes(String(c.Lens))));
    if (!hit) { const same = MODELS.filter(m => m.model === c.Model); if (same.length === 1) hit = same[0]; }
    return hit || null;
  }
  function applyModel(c, m, focal) {
    c.Brand = m.brand; c.Model = m.model; c.Kind = m.kind; c.Lens = m.lens; c.Megapixels = m.mp; c.PoeWatts = m.poe;
    if (m.bitrate > 0) c.BitrateMbps = m.bitrate;
    c.HRes = m.hres || 0;
    if (m.zoom) setZoom(c, m, focal == null ? m.zoom[0] : focal);
    else { c.FocalMm = null; c.Fov = m.fov; c.RangeMeters = perceiveRange(c); }
  }
  function setZoom(c, m, focal) {
    const f = Math.max(m.zoom[0], Math.min(m.zoom[1], focal));
    c.FocalMm = Math.round(f * 10) / 10;
    c.Fov = Math.round(fovAtZoom(m, f) * 10) / 10;
    c.RangeMeters = Math.round(perceiveRange(c) * 100) / 100;
  }
  /** توضیح مشخصات لنز برای نمایش (متن HTML) */
  function specHtml(c, m) {
    const hres = Math.round(Coverage.horizontalPixels(c));
    const sensor = m && m.vres ? `${faNum(hres, '0')}×${faNum(m.vres, '0')}` : `${faNum(hres, '0')}`;
    let s = `حسگر: <b>${sensor}</b> پیکسل (${faNum(c.Megapixels, '0')} مگاپیکسل) · PoE ${faNum(c.PoeWatts, '0.0')} وات`;
    if (m && m.zoom) s += `<br>FOV افقی: <b>${faNum(c.Fov, '0.0')}°</b> — لنز موتورایز ${faNum(m.zoom[0], '0.0')}–${faNum(m.zoom[1], '0.0')} mm، بازهٔ واقعی FOV دیتاشیت ${faNum(m.fovr[1], '0')}° تا ${faNum(m.fovr[0], '0')}°`;
    else if (m && m.official) s += `<br>FOV افقی: <b>${faNum(c.Fov, '0.0')}°</b> — لنز ثابت (مقدار دیتاشیت همان لنز)`;
    else if (Coverage.isFisheye(c)) s += `<br>فیش‌آی ۳۶۰°`;
    else s += `<br>FOV افقی: <b>${faNum(c.Fov, '0.0')}°</b> — مقدار تقریبی (مدل عمومی، از دیتاشیت ۲۰۲۵ تأیید نشده)`;
    s += '<br>' + (m && m.official ? '<span class="s-ok">✓ دیتاشیت رسمی سازنده (۲۰۲۵)</span>' : '<span class="s-warn">FOV تقریبی — برای این مدل دیتاشیت رسمی بررسی نشده</span>');
    return s;
  }
  function levelsHtml(c) {
    if (Coverage.isFisheye(c)) return 'فیش‌آی — بدون محاسبهٔ تراکم پیکسل';
    const ls = [[500, 'Validate'], [250, 'Characterise'], [125, 'Perceive']];
    return ls.map(([px, nm]) => `${nm} ${faNum(px, '0')}: تا <b>${faNum(Coverage.doriDistance(c, px), '0.0')} م</b>`).join(' · ');
  }
  function cableInfo(c) {
    const s = project.Settings, rack = Calc.rackOf(project, c);
    if (!rack) return { rack: null, m: 0, direct: 0 };
    const direct = Geo.dist(c.X, c.Y, rack.X, rack.Y) * project.MetersPerPixel;
    return { rack, m: Calc.cableMeters(project, c, rack), direct };
  }
  function cableHtml(c) {
    const s = project.Settings, ci = cableInfo(c);
    if (!ci.rack) return 'بدون رک — ابتدا رک اضافه کنید تا کابل محاسبه شود';
    // مقدار دستی
    if (c.CableOverride > 0) return `≈ <b>${faNum(ci.m, '0.0')} متر</b> (طول دستی) تا رک ${ci.rack.Name}`;
    let t = `≈ <b>${faNum(ci.m, '0.0')} متر</b> تا رک ${ci.rack.Name} — فاصلهٔ مستقیم ${faNum(ci.direct, '0.0')} م × ${faNum(s.RoutingFactor, '0.00')} + ${faNum(s.SlackMeters, '0.0')} م پرت`;
    if (ci.m > s.MaxCableMeters) t += ` <span class="s-bad">⚠ بیش از حد مجاز Cat6 (${faNum(s.MaxCableMeters, '0')} متر)</span>`;
    return t;
  }

  // ============ مدل: نرمال‌سازی (همان قالب پروژهٔ app.js و WinForms) ============
  function normalize(p) {
    p.Cameras = p.Cameras || []; p.Racks = p.Racks || []; p.Zones = p.Zones || []; p.Walls = p.Walls || []; p.Obstacles = p.Obstacles || [];
    p.Settings = p.Settings || {};
    const s = p.Settings;
    Object.assign(s, Object.assign({ RoutingFactor: 1.3, SlackMeters: 5, MaxCableMeters: 90, StorageDays: 30, SampleSpacingMeters: 0.1, MaxPoeUtilization: 0.8, Standard: Standard.ID_2025 }, s));
    for (const c of p.Cameras) {
      if (!c.Id) c.Id = Calc.newId(); if (!c.Color) c.Color = '#e8590c'; if (c.RackId == null) c.RackId = '';
      if (!(c.Fov > 0)) c.Fov = 110; if (!(c.RangeMeters > 0)) c.RangeMeters = 8; if (!(c.Megapixels > 0)) c.Megapixels = 4;
      if (!(c.BitrateMbps > 0)) c.BitrateMbps = 3; if (!(c.PoeWatts > 0)) c.PoeWatts = 6; if (!(c.MountHeight > 0)) c.MountHeight = 3;
      if (c.TiltDown == null) c.TiltDown = 0; if (c.Enabled == null) c.Enabled = true; if (c.CableOverride == null) c.CableOverride = null;
      if (!(c.HRes > 0)) c.HRes = 0;
    }
    for (const r of p.Racks) {
      if (!r.Id) r.Id = Calc.newId(); if (!r.Color) r.Color = '#2e7d32'; r.Equipment = r.Equipment || [];
      if (!(r.RackUnits > 0)) r.RackUnits = 24; if (!(r.SwitchPoePorts > 0)) r.SwitchPoePorts = 8; if (!(r.NvrChannels > 0)) r.NvrChannels = 8;
      if (r.PoeBudgetW == null) r.PoeBudgetW = 120;
    }
    for (const z of p.Zones) { if (!z.Id) z.Id = Calc.newId(); if (!z.Color) z.Color = '#0ea5e9'; z.Points = z.Points || []; if (z.Target100 == null) z.Target100 = true; if (!z.Level) z.Level = 'perceive'; }
    for (const w of p.Walls) if (!w.Id) w.Id = Calc.newId();
    for (const o of p.Obstacles) {
      if (!o.Id) o.Id = Calc.newId(); if (!o.Color) o.Color = '#475569'; if (!o.Kind) o.Kind = 'ستون';
      if (!(o.Width > 0)) o.Width = 0.6; if (!(o.Depth > 0)) o.Depth = 0.6; if (o.Angle == null) o.Angle = 0;
    }
    return p;
  }
  function decodePlanImg(p) {
    return new Promise((resolve) => {
      if (!p || !p.PlanImageBase64 || !(p.PlanWidth > 0)) { resolve(null); return; }
      const img = new Image();
      img.onload = () => resolve(img); img.onerror = () => resolve(null);
      img.src = (p.PlanImageBase64.startsWith('iVBOR') ? 'data:image/png;base64,' : 'data:image/jpeg;base64,') + p.PlanImageBase64;
    });
  }

  // ============ وضعیت ============
  let project = null, planImg = null, singleCov = null;
  let selId = null, selKind = null;          // 'cam' | 'rack' | null
  let mode = 'select';                       // 'select' | 'camera' | 'rack'
  let drag = null;
  let view = { zoom: 0.2, offX: 0, offY: 0, fit: true };
  let dirty = false;
  let newModelIdx = 2, newFocal = null;      // مدل و فاصلهٔ کانونی دوربین جدید
  let recomputeTimer = null;
  let undoStack = [];
  const canvas = $('sCanvas'), ctx = canvas.getContext('2d');
  const ui = () => Math.min(2, window.devicePixelRatio || 1);

  const selectedCam = () => (selKind === 'cam' ? project.Cameras.find(c => c.Id === selId) : null);
  const selectedRack = () => (selKind === 'rack' ? project.Racks.find(r => r.Id === selId) : null);

  function snapshot() { const c = Object.assign({}, project); c.PlanImageBase64 = ''; return JSON.stringify(c); }
  function pushUndo() { try { undoStack.push(snapshot()); if (undoStack.length > 40) undoStack.shift(); } catch (e) { /* ignore */ } }
  function undo() {
    if (!undoStack.length) { toast('چیزی برای واگرد نیست.'); return; }
    const base = project.PlanImageBase64; const o = JSON.parse(undoStack.pop()); o.PlanImageBase64 = base; project = normalize(o);
    if (selId && !project.Cameras.some(c => c.Id === selId) && !project.Racks.some(r => r.Id === selId)) { selId = null; selKind = null; }
    refreshAll(true); toast('واگرد انجام شد.');
  }

  // ============ نما ============
  function fitView() {
    if (!project || !(project.PlanWidth > 0)) return;
    const w = canvas.clientWidth, h = canvas.clientHeight; if (w < 50 || h < 50) return;
    const padB = (($('sHint') && $('sHint').offsetHeight) || 0) + 18;      // جا برای نوار راهنمای پایین بوم
    view.zoom = Math.max(0.01, Math.min((w - 24) / project.PlanWidth, (h - 24 - padB) / project.PlanHeight));
    view.offX = (w - project.PlanWidth * view.zoom) / 2; view.offY = (h - padB - project.PlanHeight * view.zoom) / 2; view.fit = true;
  }
  function toScreen(x, y) { return { x: view.offX + x * view.zoom, y: view.offY + y * view.zoom }; }
  function toPlan(sx, sy) { return { X: (sx - view.offX) / view.zoom, Y: (sy - view.offY) / view.zoom }; }
  function zoomAt(sx, sy, factor) {
    const nz = Math.max(0.02, Math.min(8, view.zoom * factor)), k = nz / view.zoom;
    view.offX = sx - (sx - view.offX) * k; view.offY = sy - (sy - view.offY) * k; view.zoom = nz; view.fit = false; render();
  }
  function camRadiusPx() { return Math.max(46 * (project.PlanWidth / 5953) * view.zoom, 8 * ui()); }
  function rotateHandle(c) { const cen = toScreen(c.X, c.Y), Rr = camRadiusPx(), a = c.Angle * DEG; return { x: cen.x + Math.cos(a) * (Rr + 30 * ui()), y: cen.y + Math.sin(a) * (Rr + 30 * ui()) }; }
  function fovHandle(c, sg) { const cen = toScreen(c.X, c.Y), Rr = camRadiusPx(), a = (c.Angle + sg * c.Fov / 2) * DEG; return { x: cen.x + Math.cos(a) * (Rr + 16 * ui()), y: cen.y + Math.sin(a) * (Rr + 16 * ui()) }; }
  function rackHalf() { const unit = project.PlanWidth / 5953; return { w: Math.max(124 * unit * view.zoom, 22 * ui()) / 2, h: Math.max(156 * unit * view.zoom, 28 * ui()) / 2 }; }
  function hitRack(sx, sy) {
    const hf = rackHalf();
    for (let i = project.Racks.length - 1; i >= 0; i--) { const r = project.Racks[i], c = toScreen(r.X, r.Y); if (Math.abs(sx - c.x) <= hf.w + 2 && Math.abs(sy - c.y) <= hf.h + 2) return r; }
    return null;
  }
  function hitCam(sx, sy) {
    const Rr = camRadiusPx();
    for (let i = project.Cameras.length - 1; i >= 0; i--) { const c = project.Cameras[i], s0 = toScreen(c.X, c.Y); if (Math.hypot(s0.x - sx, s0.y - sy) <= Rr + 3) return c; }
    return null;
  }

  // ============ محاسبه: پوشش «فقط دوربین انتخاب‌شده» ============
  function singleCoverage() {
    const c = selectedCam();
    if (!c || !project.Zones.length || !(project.PlanWidth > 0)) return null;
    const tmp = Object.assign({}, project, { Cameras: project.Cameras.map(k => Object.assign({}, k, { Enabled: k.Id === c.Id })) });
    try { return Coverage.computeZones(tmp); } catch (e) { console.error(e); return null; }
  }
  function recompute() { $('sBusy').classList.add('hidden'); singleCov = singleCoverage(); updateCovUI(); render(); }
  function scheduleRecompute() { $('sBusy').classList.remove('hidden'); clearTimeout(recomputeTimer); recomputeTimer = setTimeout(recompute, 70); }

  // ============ رندر بوم ============
  function roundRectPath(c, x, y, w, hh, r) {
    r = Math.min(r, w / 2, hh / 2); c.beginPath(); c.moveTo(x + r, y); c.arcTo(x + w, y, x + w, y + hh, r); c.arcTo(x + w, y + hh, x, y + hh, r); c.arcTo(x, y + hh, x, y, r); c.arcTo(x, y, x + w, y, r); c.closePath();
  }
  function render() {
    const cw = canvas.clientWidth, ch = canvas.clientHeight; if (!cw || !ch) return;
    const k = ui();
    if (canvas.width !== Math.round(cw * k) || canvas.height !== Math.round(ch * k)) { canvas.width = Math.round(cw * k); canvas.height = Math.round(ch * k); }
    ctx.setTransform(k, 0, 0, k, 0, 0);
    ctx.clearRect(0, 0, cw, ch); ctx.fillStyle = '#cbd5e1'; ctx.fillRect(0, 0, cw, ch);
    const hasPlan = project && project.PlanWidth > 0 && project.PlanHeight > 0;
    $('sEmpty').classList.toggle('hidden', !!hasPlan);
    if (!hasPlan) return;
    if (view.fit) fitView();
    const dest = { x: view.offX, y: view.offY, w: project.PlanWidth * view.zoom, h: project.PlanHeight * view.zoom };
    const camSel = selKind === 'cam' && !!selectedCam();
    const sm = camSel ? findModel(selectedCam()) : null;
    const lockFov = !!(sm && sm.official && !sm.zoom);      // لنز ثابت دیتاشیت: FOV قفل است
    R.drawPlan(ctx, project, planImg, dest, {
      showCones: camSel, showDori: true, showZones: true, showWalls: true, showObstacles: true, showLabels: true, showCables: true, showBlind: false,
      showHandles: camSel, forExport: false, selectedId: selId, selectedKind: selKind, lockFov,
      coverage: camSel ? singleCov : null, onlyCameraId: camSel ? selId : null, uiScale: ui()
    });
    drawCableOverlay(dest);
  }
  function drawCableOverlay(dest) {
    const c = selectedCam(); if (!c) return; const ci = cableInfo(c); if (!ci.rack) return;
    const s = dest.w / project.PlanWidth;
    const A = { x: dest.x + c.X * s, y: dest.y + c.Y * s }, B = { x: dest.x + ci.rack.X * s, y: dest.y + ci.rack.Y * s };
    ctx.save(); ctx.setLineDash([]); ctx.lineCap = 'round';
    ctx.strokeStyle = 'rgba(22,163,74,0.92)'; ctx.lineWidth = 2.8; ctx.beginPath(); ctx.moveTo(A.x, A.y); ctx.lineTo(B.x, B.y); ctx.stroke();
    const txt = `کابل ≈ ${faNum(ci.m, '0.0')} متر` + (ci.m > project.Settings.MaxCableMeters ? ' ⚠' : '');
    const fs = 12.5 * ui(); ctx.font = `bold ${fs}px Tahoma, "Segoe UI", Arial, sans-serif`; ctx.direction = 'rtl'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    const w = ctx.measureText(txt).width + 14 * ui(), hh = fs * 1.7, mx = (A.x + B.x) / 2, my = (A.y + B.y) / 2;
    roundRectPath(ctx, mx - w / 2, my - hh / 2, w, hh, 6 * ui());
    ctx.fillStyle = 'rgba(255,255,255,0.96)'; ctx.fill(); ctx.strokeStyle = 'rgba(22,163,74,0.95)'; ctx.lineWidth = 1.4; ctx.stroke();
    ctx.fillStyle = '#166534'; ctx.fillText(txt, mx, my + 0.5);
    // نقطهٔ اتصال روی رک
    ctx.beginPath(); ctx.arc(B.x, B.y, 5 * ui(), 0, Math.PI * 2); ctx.fillStyle = 'rgba(22,163,74,0.95)'; ctx.fill();
    ctx.restore();
  }

  // ============ نوار بالا: حالت‌ها ============
  const HINTS = {
    camera: 'روی محل نصب دوربین روی پلان کلیک کنید — دوربین با مدل انتخاب‌شده اضافه می‌شود، به نزدیک‌ترین رک وصل می‌شود و طول کابل فوراً حساب می‌شود.',
    rack: 'روی محل رک روی پلان کلیک کنید تا رک ساخته شود.',
    select: 'روی دوربین یا رک کلیک کنید تا انتخاب شود (دوربین = نمایش پوشش) · کشیدن = جابه‌جایی · دستگیرهٔ ＋ جلوی دوربین = چرخش · کلیدها: R/+5° (Shift+R/−5°) · [ و ] · Delete حذف · Ctrl+Z واگرد · چرخ ماوس = زوم.'
  };
  function setMode(m) {
    mode = m; canvas.style.cursor = m === 'select' ? 'default' : 'crosshair';
    document.querySelectorAll('#sModes [data-mode]').forEach(b => b.classList.toggle('active', b.dataset.mode === mode));
    $('sHint').textContent = HINTS[mode]; canvas.focus();
  }
  function select(id, kind) {
    selId = kind ? id : null; selKind = kind ? kind : null;
    renderSelCard(); renderLists(); singleCov = singleCoverage(); updateCovUI(); render();
  }

  // ============ کارت «دوربین جدید» ============
  function fillModelSelect(sel, currentIdx) {
    sel.innerHTML = '';
    const g1 = h('optgroup', { label: 'دیتاشیت رسمی ۲۰۲۵ (تأییدشده)' }), g2 = h('optgroup', { label: 'مدل‌های عمومی (FOV تقریبی)' });
    MODELS.forEach((m, i) => { (m.official ? g1 : g2).append(h('option', { value: i, text: `${m.brand} ${m.model} — ${m.lens}` })); });
    sel.append(g1, g2);
    if (currentIdx >= 0) sel.value = String(currentIdx);
  }
  function currentNew() { const m = MODELS[newModelIdx]; const nf = m.zoom ? (newFocal == null ? m.zoom[0] : newFocal) : null;
    return { m, focal: nf, fov: m.zoom ? fovAtZoom(m, nf) : m.fov }; }
  function updateNewSpec() {
    const { m, focal, fov } = currentNew();
    const c = { Fov: fov, Megapixels: m.mp, PoeWatts: m.poe, HRes: m.hres || 0, Brand: m.brand, Model: m.model, Kind: m.kind, Lens: m.lens };
    // فاصلهٔ کانونی دقیق‌تر برای نمایش
    let s = specHtml(c, m);
    s += `<br>برد مفید تا Perceive (${faNum(PERCEIVE_PX, '0')} px/m): <b>${faNum(perceiveRange(c), '0.0')} متر</b>`;
    $('newSpec').innerHTML = s;
    $('newZoomRow').classList.toggle('hidden', !m.zoom);
    if (m.zoom) {
      const sl = $('newFocal'); sl.min = String(m.zoom[0]); sl.max = String(m.zoom[1]); sl.value = String(focal);
      $('newFocalLbl').textContent = `${faNum(focal, '0.0')} mm ← FOV ${faNum(fov, '0.0')}°`;
    }
  }

  // ============ کارت انتخاب‌شده ============
  function kv(label, val) { return [h('div', { text: label }), (val && val.nodeType) ? val : h('div', { html: String(val) })]; }
  function renderSelCard() {
    const box = $('cardSel'); box.innerHTML = '';
    const c = selectedCam(), r = selectedRack();
    if (!c && !r) { box.classList.add('hidden'); return; }
    box.classList.remove('hidden');
    if (r) { renderRackCard(box, r); return; }

    const m = findModel(c);
    const isFish = Coverage.isFisheye(c);
    const isZoom = !!(m && m.zoom);
    const freeFov = !m || !m.official;       // مدل عمومی/ناشناخته: FOV قابل تغییر
    box.append(h('div', { class: 's-big' }, h('span', { class: 's-dot', style: `background:${Geo.rgb(c.Color, [232, 89, 12])}` }), `دوربین ${c.Code}`, h('span', { class: 's-count', text: c.Enabled ? '' : '(غیرفعال)' })));

    // مدل + زوم
    const selM = h('select', { class: 's-ctl', id: 'selCamModel' });
    fillModelSelect(selM, m ? MODELS.indexOf(m) : -1);
    if (!m) selM.prepend(h('option', { value: -1, text: `مدل فعلی: ${c.Brand || ''} ${c.Model || ''}` }));
    selM.addEventListener('change', () => {
      const mm = MODELS[+selM.value]; if (!mm) return; pushUndo();
      applyModel(c, mm, mm.zoom ? (c.FocalMm || mm.zoom[0]) : null);
      refreshAll(true); toast(`مدل ${mm.model} اعمال شد — FOV ${faNum(c.Fov, '0.0')}°، برد ${faNum(c.RangeMeters, '0.0')} متر.`);
    });
    const kvBox = h('div', { class: 's-kv' });
    kvBox.append(...kv('مدل', selM));
    box.append(kvBox);

    if (isZoom) {
      const sl = h('input', { type: 'range', id: 'camFocal', min: String(m.zoom[0]), max: String(m.zoom[1]), step: '0.1', value: String(c.FocalMm || m.zoom[0]), dir: 'ltr' });
      const out = h('output', { id: 'focalOut', text: `${faNum(c.FocalMm || m.zoom[0], '0.0')} mm` });
      let t0 = 0;
      sl.addEventListener('input', () => {
        if (performance.now() - t0 > 900) { pushUndo(); }
        t0 = performance.now();
        setZoom(c, m, parseFloat(sl.value)); out.textContent = `${faNum(c.FocalMm, '0.0')} mm`; updateCamSpecUI(); dirty = true; render(); scheduleRecompute();
      });
      box.append(h('div', { class: 's-sl' }, h('label', { text: 'زوم:' }), sl, out));
    }
    box.append(h('div', { class: 's-spec', id: 'kvSpec', html: specHtml(c, m) }));
    box.append(h('div', { class: 's-spec', id: 'kvRange', html: `برد مفید تا Perceive (${faNum(PERCEIVE_PX, '0')} px/m): <b>${faNum(c.RangeMeters, '0.0')} متر</b> — تا این فاصله مخروط رسم می‌شود.` }));
    box.append(h('div', { class: 's-spec', id: 'kvLevels', html: `فاصلهٔ رسیدن به سطوح: ${levelsHtml(c)}` }));
    box.append(h('div', { class: 's-spec', html: `<span style="color:#64748b">لنز:</span> ${c.Lens || '—'}` }));

    // زاویه
    const angOut = h('output', { id: 'angOut', text: `${faNum(c.Angle, '0')}°` });
    const angSl = h('input', { type: 'range', id: 'camAngle', min: '0', max: '359', step: '1', value: String(Math.round(c.Angle)), dir: 'ltr' });
    let ta = 0;
    angSl.addEventListener('input', () => { if (performance.now() - ta > 900) pushUndo(); ta = performance.now(); c.Angle = Geo.norm360(parseFloat(angSl.value)); angOut.textContent = `${faNum(c.Angle, '0')}°`; dirty = true; render(); scheduleRecompute(); });
    box.append(h('div', { class: 's-sl' }, h('label', { text: 'زاویه:' }), angSl, angOut));
    const rot = (d) => () => { pushUndo(); c.Angle = Geo.norm360(c.Angle + d); refreshSelectedLight(); scheduleRecompute(); };
    box.append(h('div', { class: 's-btns' }, h('button', { class: 's-btn', text: '−۴۵°', onclick: rot(-45) }), h('button', { class: 's-btn', text: '−۱۵°', onclick: rot(-15) }), h('button', { class: 's-btn', text: '+۱۵°', onclick: rot(15) }), h('button', { class: 's-btn', text: '+۴۵°', onclick: rot(45) })));

    // FOV برای مدل‌های عمومی
    if (freeFov && !isFish) {
      const fOut = h('output', { id: 'fovOut', text: `${faNum(c.Fov, '0.0')}°` });
      const fSl = h('input', { type: 'range', id: 'camFov', min: '15', max: '170', step: '1', value: String(Math.round(c.Fov)), dir: 'ltr' });
      let tf = 0;
      fSl.addEventListener('input', () => { if (performance.now() - tf > 900) pushUndo(); tf = performance.now(); c.Fov = parseFloat(fSl.value); c.RangeMeters = Math.round(perceiveRange(c) * 100) / 100; fOut.textContent = `${faNum(c.Fov, '0.0')}°`; updateCamSpecUI(); dirty = true; render(); scheduleRecompute(); });
      box.append(h('div', { class: 's-sl' }, h('label', { text: 'FOV:' }), fSl, fOut));
      box.append(h('div', { class: 's-spec', html: 'مدل عمومی است؛ FOV و برد (تا Perceive) با تغییر FOV دوباره حساب می‌شوند.' }));
    }

    // رک و کابل
    const rackSel = h('select', { class: 's-ctl', id: 'selCamRack' }, h('option', { value: '', text: '— بدون رک —' }), ...project.Racks.map(r => h('option', { value: r.Id, text: `رک ${r.Name}` + (r.Location ? ` — ${r.Location}` : '') })));
    rackSel.value = c.RackId || '';
    rackSel.addEventListener('change', () => { pushUndo(); c.RackId = rackSel.value; dirty = true; refreshAll(false); scheduleRecompute(); });
    const kv2 = h('div', { class: 's-kv' }); kv2.append(...kv('رک', rackSel)); box.append(h('div', { style: 'margin-top:8px' }), kv2);
    box.append(h('div', { class: 's-spec', id: 'kvCable', html: `<span style="color:#64748b">کابل:</span> ${cableHtml(c)}` }));

    // پوشش همین دوربین
    box.append(h('div', { class: 's-sub', text: 'پوشش این دوربین به‌تنهایی (بر اساس مشخصات لنز همین دوربین)' }));
    box.append(h('div', { id: 'covZones' }));
    box.append(h('div', { class: 's-spec', style: 'font-size:12px;color:#64748b', text: 'مخروط و درصدها فقط برای همین دوربین و با HRes و FOV واقعی آن محاسبه می‌شود؛ دید پشت دیوار، ستون و کانتر قطع است. نوارهای داخل مخروط: از داخل به بیرون Validate ۵۰۰ ← Characterise ۲۵۰ ← Perceive ۱۲۵ px/m.' }));
    box.append(h('div', { class: 's-btns' }, h('button', { class: 's-btn danger', text: 'حذف دوربین', onclick: () => deleteSelected() })));
  }
  function renderRackCard(box, r) {
    const cams = project.Cameras.filter(c => c.RackId === r.Id && c.Enabled);
    const sumCab = cams.reduce((s, c) => s + Calc.cableMeters(project, c, r), 0), poe = cams.reduce((s, c) => s + c.PoeWatts, 0);
    box.append(h('div', { class: 's-big' }, h('span', { class: 's-dot', style: `background:${Geo.rgb(r.Color, [46, 125, 50])}` }), `رک ${r.Name}`));
    const kvBox = h('div', { class: 's-kv' });
    kvBox.append(...kv('موقعیت', `(${faNum(Math.round(r.X), '0')}، ${faNum(Math.round(r.Y), '0')}) پیکسل پلان`));
    kvBox.append(...kv('دوربین‌ها', `<b>${faNum(cams.length, '0')}</b> دوربین (${faNum(r.SwitchPoePorts, '0')} پورت PoE، ${faNum(r.NvrChannels, '0')} کانال NVR)`));
    kvBox.append(...kv('جمع کابل', `<b>≈ ${faNum(sumCab, '0.0')} متر</b>`));
    kvBox.append(...kv('توان PoE', `${faNum(poe, '0.0')} از ${faNum(r.PoeBudgetW, '0')} وات` + (r.PoeBudgetW > 0 && poe > r.PoeBudgetW * (project.Settings.MaxPoeUtilization || 0.8) ? ' <span class="s-bad">⚠ بیش از سقف ۸۰٪</span>' : '')));
    box.append(kvBox);
    box.append(h('div', { class: 's-spec', style: 'font-size:12px;color:#64748b', text: 'دوربین تازه‌اضافه‌شده خودکار به نزدیک‌ترین رک وصل می‌شود. برای عوض کردن رکِ یک دوربین، آن را انتخاب کنید و از کارت «رک» تغییر دهید.' }));
    box.append(h('div', { class: 's-btns' }, h('button', { class: 's-btn danger', text: 'حذف رک', onclick: () => deleteSelected() })));
  }
  /** به‌روزرسانی متن‌های وابسته به لنز در کارت دوربین انتخاب‌شده (بدون ساخت دوبارهٔ اسلایدرها) */
  function updateCamSpecUI() {
    const c = selectedCam(); if (!c) return; const m = findModel(c);
    const e1 = $('kvSpec'), e2 = $('kvRange'), e3 = $('kvLevels'), e4 = $('kvCable');
    if (e1) e1.innerHTML = specHtml(c, m);
    if (e2) e2.innerHTML = `برد مفید تا Perceive (${faNum(PERCEIVE_PX, '0')} px/m): <b>${faNum(c.RangeMeters, '0.0')} متر</b> — تا این فاصله مخروط رسم می‌شود.`;
    if (e3) e3.innerHTML = `فاصلهٔ رسیدن به سطوح: ${levelsHtml(c)}`;
    if (e4) e4.innerHTML = `<span style="color:#64748b">کابل:</span> ${cableHtml(c)}`;
  }
  /** پس از تغییر زاویه با دکمه‌ها: فقط خوانش‌های کارت را تازه کن */
  function refreshSelectedLight() { const c = selectedCam(); if (!c) return; const a = $('camAngle'), o = $('angOut'); if (a) a.value = String(Math.round(c.Angle)); if (o) o.textContent = `${faNum(c.Angle, '0')}°`; updateCamSpecUI(); renderLists(); render(); }
  function updateCovUI() {
    const box = $('covZones'); if (!box) return; const c = selectedCam(); if (!c) return;
    box.innerHTML = '';
    if (!project.Zones.length) { box.append(h('div', { class: 's-spec', text: 'ناحیهٔ هدفی در پروژه تعریف نشده است (نواحی در حالت کامل ترسیم می‌شوند)؛ مخروط دید رنگی همین دوربین روی پلان نمایش داده می‌شود.' })); return; }
    let any = false;
    for (const z of project.Zones) {
      const zc = singleCov && singleCov.find ? singleCov.find(z.Id) : null; if (!zc || !zc.samples) continue;
      any = true;
      const meets = zc.meetsPercent, cov = zc.percent, ok = meets >= 99.95;
      const cls = ok ? 'ok' : (cov >= 99.95 ? 'warn' : 'part');
      const z3 = h('div', { class: 's-zone' },
        h('div', { class: 'l1' }, h('span', { class: 'nm', text: z.Name }), h('span', { class: cls === 'ok' ? 's-ok' : (cls === 'warn' ? 's-warn' : 's-bad'), text: ok ? `✓ ۱۰۰٪ ${zc.levelName}` : `${faNum(meets, '0.0')}٪ ${zc.levelName} (${faNum(zc.requiredPx, '0')} px/m)` })),
        h('div', { class: 's-bar' + (ok ? ' ok' : '') }, h('i', { style: `width:${Math.max(0, Math.min(100, meets)).toFixed(1)}%` })),
        h('div', { class: 'lvl', text: `پوشش مخروطی این دوربین: ${faNum(cov, '0.0')}٪ · انطباق با سطح: ${faNum(meets, '0.0')}٪ · کمترین تراکم در پوشش: ${faNum(zc.worstPx, '0')} px/m` }));
      if (ok) { const b = z3.querySelector('.s-bar > i'); if (b) b.style.background = '#16a34a'; }
      box.append(z3);
    }
    if (!any) box.append(h('div', { class: 's-spec', text: 'ناحیهٔ هدفی با چندضلعی معتبر یافت نشد.' }));
  }

  // ============ فهرست‌ها و جمع کابل ============
  function renderLists() {
    if (!project) return;
    const rl = $('listRacks'); rl.innerHTML = '';
    for (const r of project.Racks) {
      const cams = project.Cameras.filter(c => c.RackId === r.Id && c.Enabled);
      const sum = cams.reduce((s, c) => s + Calc.cableMeters(project, c, r), 0);
      rl.append(h('div', { class: 's-item' + (selKind === 'rack' && selId === r.Id ? ' sel' : ''), onclick: () => { setMode('select'); select(r.Id, 'rack'); } },
        h('span', { class: 'cd', style: `color:${Geo.rgb(r.Color, [46, 125, 50])}`, text: '▣ ' + r.Name }),
        h('span', { class: 'nm', text: r.Location || '—' }),
        h('span', { class: 'mt', text: `${faNum(cams.length, '0')} دوربین` }),
        h('span', { class: 'mt', text: `${faNum(sum, '0.0')} م` })));
    }
    $('cntRacks').textContent = project.Racks.length ? `${faNum(project.Racks.length, '0')} رک` : '';
    const cl = $('listCams'); cl.innerHTML = '';
    const order = {}; project.Racks.forEach((r, i) => order[r.Id] = i);
    const cams = project.Cameras.slice().sort((a, b) => ((order[a.RackId] ?? 999) - (order[b.RackId] ?? 999)) || String(a.Code).localeCompare(String(b.Code)));
    for (const c of cams) {
      const ci = cableInfo(c);
      cl.append(h('div', { class: 's-item' + (selKind === 'cam' && selId === c.Id ? ' sel' : ''), onclick: () => { setMode('select'); select(c.Id, 'cam'); } },
        h('span', { class: 'cd', style: `color:${Geo.rgb(c.Color, [232, 89, 12])}`, text: '● ' + c.Code }),
        h('span', { class: 'nm', text: `${c.Model || ''} — ${c.Lens || ''}` }),
        h('span', { class: 'mt', text: ci.rack ? ci.rack.Name : '—' }),
        h('span', { class: 'mt' + (ci.rack && ci.m > project.Settings.MaxCableMeters ? ' s-bad' : ''), text: ci.rack ? `${faNum(ci.m, '0.0')} م` : '—' })));
    }
    $('cntCams').textContent = project.Cameras.length ? `${faNum(project.Cameras.length, '0')} دوربین` : '';
    let tot = 0, un = 0; for (const c of project.Cameras) { const r = Calc.rackOf(project, c); if (r) tot += Calc.cableMeters(project, c, r); else un++; }
    const poe = project.Cameras.filter(c => c.Enabled).reduce((s, c) => s + c.PoeWatts, 0);
    $('listSum').innerHTML = `جمع کابل همهٔ دوربین‌ها: <b>≈ ${faNum(tot, '0.0')} متر</b> · توان PoE: ${faNum(poe, '0.0')} وات` + (un ? ` · <span class="s-warn">${faNum(un, '0')} دوربین بدون رک</span>` : '');
  }
  function refreshAll(rebuildSel) { renderSelCard(); renderLists(); if (rebuildSel) { singleCov = singleCoverage(); updateCovUI(); } render(); }

  // ============ عملیات: افزودن / حذف ============
  function defaultAngle(c) {
    let best = null, bd = Infinity;
    for (const z of project.Zones) { if (!z.Points || z.Points.length < 3) continue; const q = Geo.centroid(z.Points), d = Geo.dist(c.X, c.Y, q.X, q.Y); if (d > 1e-6 && d < bd) { bd = d; best = q; } }
    if (best) return Geo.norm360(Math.atan2(best.Y - c.Y, best.X - c.X) * RAD);
    const rack = Calc.rackOf(project, c); if (rack && Geo.dist(c.X, c.Y, rack.X, rack.Y) > 1) return Geo.norm360(Math.atan2(rack.Y - c.Y, rack.X - c.X) * RAD);
    return 45;
  }
  function addCameraAt(x, y) {
    pushUndo();
    const c = Calc.newCamera(project, x, y);
    const m = MODELS[newModelIdx]; applyModel(c, m, m.zoom ? (newFocal == null ? m.zoom[0] : newFocal) : null);
    // کد دوربین تازه بر اساس برند مدل: داهوا → D-xx، هایک‌ویژن → H-xx
    c.Code = Calc.nextCode(project, /داهوا|dahua/i.test(c.Brand || '') ? 'D' : 'H');
    c.Angle = defaultAngle(c);
    project.Cameras.push(c); dirty = true;
    setMode('select'); select(c.Id, 'cam'); scheduleRecompute();
    const ci = cableInfo(c);
    toast(`دوربین <b>${c.Code}</b> اضافه شد — ${c.Model} (FOV ${faNum(c.Fov, '0.0')}°) · ` +
      (ci.rack ? `رک <b>${ci.rack.Name}</b> · طول کابل: <b>≈ ${faNum(ci.m, '0.0')} متر</b>` : 'بدون رک — ابتدا رک اضافه کنید'), 5200);
  }
  function addRackAt(x, y) {
    pushUndo();
    const r = Calc.newRack(project, x, y);
    project.Racks.push(r); dirty = true;
    setMode('select'); select(r.Id, 'rack');
    // دوربین‌های بدون رک را به این رک وصل نکن؛ فقط رک ساخته می‌شود
    toast(`رک <b>${r.Name}</b> اضافه شد. حالا «＋ افزودن دوربین» را بزنید؛ دوربین‌های جدید به نزدیک‌ترین رک وصل می‌شوند.`, 4800);
  }
  function deleteSelected() {
    const c = selectedCam(), r = selectedRack();
    if (c) { pushUndo(); project.Cameras = project.Cameras.filter(k => k.Id !== c.Id); dirty = true; select(null, null); scheduleRecompute(); toast(`دوربین ${c.Code} حذف شد.`); return; }
    if (r) {
      const n = project.Cameras.filter(k => k.RackId === r.Id).length;
      if (n > 0 && !window.confirm(`رک ${r.Name} به ${faNum(n, '0')} دوربین وصل است. با حذف رک، آن دوربین‌ها بدون رک می‌شوند و کابلشان حساب نمی‌شود. ادامه می‌دهید؟`)) return;
      pushUndo(); project.Cameras.forEach(k => { if (k.RackId === r.Id) k.RackId = ''; }); project.Racks = project.Racks.filter(k => k.Id !== r.Id); dirty = true; select(null, null); scheduleRecompute(); toast(`رک ${r.Name} حذف شد.`);
    }
  }

  // ============ تعامل با بوم ============
  function canvasPoint(e) { const r = canvas.getBoundingClientRect(); return { x: e.clientX - r.left, y: e.clientY - r.top }; }
  function onPointerDown(e) {
    canvas.focus();
    if (!project || !project.PlanWidth) return;
    const sp = canvasPoint(e); const mp = toPlan(sp.x, sp.y);
    if (e.button === 2) { if (mode !== 'select') { setMode('select'); return; } drag = { kind: 'pan', sx: sp.x, sy: sp.y, ox: view.offX, oy: view.offY }; return; }
    if (e.button === 1 || (e.button === 0 && e.shiftKey && mode === 'select' && !hitCam(sp.x, sp.y) && !hitRack(sp.x, sp.y))) { drag = { kind: 'pan', sx: sp.x, sy: sp.y, ox: view.offX, oy: view.offY }; return; }
    if (e.button !== 0) return;
    const inside = mp.X >= 0 && mp.Y >= 0 && mp.X <= project.PlanWidth && mp.Y <= project.PlanHeight;
    if (mode === 'camera') { if (inside) addCameraAt(mp.X, mp.Y); return; }
    if (mode === 'rack') { if (inside) addRackAt(mp.X, mp.Y); return; }
    // حالت انتخاب
    const sel = selectedCam();
    if (sel) {
      const hp = rotateHandle(sel); if (Math.hypot(hp.x - sp.x, hp.y - sp.y) <= 12 * ui()) { pushUndo(); drag = { kind: 'rotate', id: sel.Id }; return; }
      const m = findModel(sel);
      if ((!m || !m.official) && !Coverage.isFisheye(sel)) for (const sg of [-1, 1]) { const fp = fovHandle(sel, sg); if (Math.hypot(fp.x - sp.x, fp.y - sp.y) <= 10 * ui()) { pushUndo(); drag = { kind: 'fov', id: sel.Id }; return; } }
    }
    const hc = hitCam(sp.x, sp.y);
    if (hc) { select(hc.Id, 'cam'); pushUndo(); drag = { kind: 'camMove', id: hc.Id, dx: hc.X - mp.X, dy: hc.Y - mp.Y, moved: false }; return; }
    const hr = hitRack(sp.x, sp.y);
    if (hr) { select(hr.Id, 'rack'); pushUndo(); drag = { kind: 'rackMove', id: hr.Id, dx: hr.X - mp.X, dy: hr.Y - mp.Y, moved: false }; return; }
    if (!inside) return;
    select(null, null);
  }
  function onPointerMove(e) {
    if (!project || !project.PlanWidth) return;
    const sp = canvasPoint(e), mp = toPlan(sp.x, sp.y);
    if (!drag) {
      if (mode === 'select') {
        const hc = hitCam(sp.x, sp.y), hr = hc ? null : hitRack(sp.x, sp.y);
        canvas.style.cursor = hc || hr ? 'pointer' : 'default';
      }
      return;
    }
    const clampX = (v) => Math.max(0, Math.min(project.PlanWidth, v)), clampY = (v) => Math.max(0, Math.min(project.PlanHeight, v));
    if (drag.kind === 'pan') { view.offX = drag.ox + (sp.x - drag.sx); view.offY = drag.oy + (sp.y - drag.sy); view.fit = false; render(); return; }
    if (drag.kind === 'camMove') { const c = project.Cameras.find(k => k.Id === drag.id); if (!c) return; c.X = clampX(mp.X + drag.dx); c.Y = clampY(mp.Y + drag.dy); drag.moved = true; dirty = true; updateCamSpecUI(); render(); return; }
    if (drag.kind === 'rackMove') { const r = project.Racks.find(k => k.Id === drag.id); if (!r) return; r.X = clampX(mp.X + drag.dx); r.Y = clampY(mp.Y + drag.dy); drag.moved = true; dirty = true; render(); return; }
    if (drag.kind === 'rotate') { const c = project.Cameras.find(k => k.Id === drag.id); if (!c) return; let a = Math.atan2(mp.Y - c.Y, mp.X - c.X) * RAD; if (e.shiftKey) a = Math.round(a / 15) * 15; c.Angle = Geo.norm360(a); dirty = true; refreshSelectedLight(); return; }
    if (drag.kind === 'fov') {
      const c = project.Cameras.find(k => k.Id === drag.id); if (!c) return; const m = findModel(c);
      let half = Math.abs(Geo.norm180(Math.atan2(mp.Y - c.Y, mp.X - c.X) * RAD - c.Angle)); let fov = Math.max(10, Math.min(170, half * 2));
      if (m && m.zoom) { fov = Math.max(m.fovr[0], Math.min(m.fovr[1], fov)); setZoom(c, m, focalAtFov(m, fov)); const fo = $('focalOut'), fs = $('camFocal'); if (fo) fo.textContent = `${faNum(c.FocalMm, '0.0')} mm`; if (fs) fs.value = String(c.FocalMm); }
      else { c.Fov = Math.round(fov * 10) / 10; c.RangeMeters = Math.round(perceiveRange(c) * 100) / 100; const fo = $('fovOut'), fs = $('camFov'); if (fo) fo.textContent = `${faNum(c.Fov, '0.0')}°`; if (fs) fs.value = String(Math.round(c.Fov)); }
      dirty = true; updateCamSpecUI(); render(); return;
    }
  }
  function onPointerUp() {
    if (!drag) return; const d = drag; drag = null;
    if (d.kind === 'camMove' && d.moved) { const c = project.Cameras.find(k => k.Id === d.id); if (c) { const ci = cableInfo(c); updateCamSpecUI(); renderLists(); render(); scheduleRecompute(); if (ci.rack) toast(`دوربین ${c.Code} جابه‌جا شد — طول کابل تا رک ${ci.rack.Name}: <b>≈ ${faNum(ci.m, '0.0')} متر</b>`, 3200); } }
    else if (d.kind === 'rackMove' && d.moved) { renderLists(); render(); scheduleRecompute(); const r = project.Racks.find(k => k.Id === d.id); if (r) { const cams = project.Cameras.filter(c => c.RackId === r.Id); const sum = cams.reduce((s, c) => s + Calc.cableMeters(project, c, r), 0); toast(`رک ${r.Name} جابه‌جا شد — جمع کابل دوربین‌های این رک: <b>≈ ${faNum(sum, '0.0')} متر</b>`, 3200); } }
    else if (d.kind === 'rotate' || d.kind === 'fov') { updateCamSpecUI(); scheduleRecompute(); }
  }
  function onWheel(e) { if (!project || !project.PlanWidth) return; e.preventDefault(); const sp = canvasPoint(e); zoomAt(sp.x, sp.y, e.deltaY < 0 ? 1.15 : 1 / 1.15); }
  function onKeyDown(e) {
    if (!project) return;
    const tag = (e.target && e.target.tagName) || '';
    if (tag === 'INPUT' || tag === 'SELECT' || tag === 'TEXTAREA') return;
    if (e.key === 'Escape') { if (mode !== 'select') setMode('select'); else select(null, null); return; }
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') { e.preventDefault(); undo(); return; }
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') { e.preventDefault(); saveProject(); return; }
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const c = selectedCam(), r = selectedRack();
    const key = e.key.toLowerCase();
    if (c) {
      if (key === 'delete' || key === 'backspace') { e.preventDefault(); deleteSelected(); return; }
      if (key === 'r' || key === '[' || key === ']') { pushUndo(); const dA = key === '[' ? -5 : (key === ']' ? 5 : (e.shiftKey ? -5 : 5)); c.Angle = Geo.norm360(c.Angle + dA); refreshSelectedLight(); scheduleRecompute(); e.preventDefault(); return; }
      const step = (e.shiftKey ? 5 : 0.25) / Math.max(project.MetersPerPixel, 1e-6);
      let dx = 0, dy = 0;
      if (key === 'arrowleft') dx = -step; else if (key === 'arrowright') dx = step; else if (key === 'arrowup') dy = -step; else if (key === 'arrowdown') dy = step;
      if (dx || dy) { e.preventDefault(); pushUndo(); c.X = Math.max(0, Math.min(project.PlanWidth, c.X + dx)); c.Y = Math.max(0, Math.min(project.PlanHeight, c.Y + dy)); dirty = true; updateCamSpecUI(); renderLists(); render(); scheduleRecompute(); return; }
    } else if (r) {
      if (key === 'delete' || key === 'backspace') { e.preventDefault(); deleteSelected(); return; }
      const step = (e.shiftKey ? 5 : 0.25) / Math.max(project.MetersPerPixel, 1e-6);
      let dx = 0, dy = 0;
      if (key === 'arrowleft') dx = -step; else if (key === 'arrowright') dx = step; else if (key === 'arrowup') dy = -step; else if (key === 'arrowdown') dy = step;
      if (dx || dy) { e.preventDefault(); pushUndo(); r.X = Math.max(0, Math.min(project.PlanWidth, r.X + dx)); r.Y = Math.max(0, Math.min(project.PlanHeight, r.Y + dy)); dirty = true; renderLists(); render(); scheduleRecompute(); }
    }
  }

  // ============ فایل‌ها ============
  function download(name, blob) {
    const a = document.createElement('a'); a.href = URL.createObjectURL(blob); a.download = name; document.body.append(a); a.click(); setTimeout(() => { URL.revokeObjectURL(a.href); a.remove(); }, 1500);
  }
  function saveProject() {
    try { dirty = false; const blob = new Blob([JSON.stringify(project, null, 1)], { type: 'application/json' }); download(((project.Name || 'پروژه').replace(/[\\/:*?"<>|]/g, '-').trim() || 'پروژه') + '.cctv.json', blob); toast('پروژه ذخیره شد (فایل ‎cctv.json‎). همین فایل در حالت کامل و نسخهٔ WinForms هم باز می‌شود.', 3800); }
    catch (e) { window.alert('خطا در ذخیره: ' + (e && e.message || e)); }
  }
  async function loadProject(p, name) {
    project = normalize(p); selId = null; selKind = null; singleCov = null; undoStack = [];
    await new Promise(r => setTimeout(r, 0));
    planImg = await decodePlanImg(project);
    view.fit = true; dirty = false; setMode('select');
    recompute(); renderLists(); renderSelCard(); render();
    if (name) toast('پروژه باز شد: ' + name, 2500);
  }
  async function loadSample() {
    if (!window.SAMPLE_PROJECT) { toast('فایل نمونه پیدا نشد.'); return; }
    await loadProject(JSON.parse(JSON.stringify(window.SAMPLE_PROJECT)), null);
    toast('پروژهٔ نمونه باز شد — روی هر دوربین کلیک کنید تا پوشش همان دوربین با مشخصات واقعی لنزش نمایش داده شود.', 4500);
    setMode('select'); $('sHint').textContent = HINTS.select;
  }
  $('fileProj').addEventListener('change', async (e) => {
    const f = e.target.files[0]; e.target.value = ''; if (!f) return;
    try { await loadProject(JSON.parse(await f.text()), f.name); } catch (err) { console.error(err); window.alert('خطا در باز کردن پروژه: ' + (err && err.message || err)); }
  });
  $('filePlanImg').addEventListener('change', async (e) => {
    const f = e.target.files[0]; e.target.value = ''; if (!f) return;
    try {
      const img = await new Promise((resolve, reject) => { const u = URL.createObjectURL(f); const im = new Image(); im.onload = () => { URL.revokeObjectURL(u); resolve(im); }; im.onerror = () => reject(new Error('تصویر قابل خواندن نیست')); im.src = u; });
      let w = img.naturalWidth, hh = img.naturalHeight; if (w > 6000) { hh = Math.round(hh * 6000 / w); w = 6000; }
      const cvs = document.createElement('canvas'); cvs.width = w; cvs.height = hh; const g = cvs.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, w, hh); g.drawImage(img, 0, 0, w, hh);
      const ans = window.prompt('عرض واقعی پلان (متر) را وارد کنید — مثلاً A3 در ۱:۱۰۰ = ۴۲ متر:', '42');
      if (ans == null) return; const wm = parseFloat(String(ans).replace('٫', '.').replace(/[۰-۹]/g, d => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(d))));
      if (!(wm > 0)) { window.alert('عدد معتبر وارد نشد.'); return; }
      const dataUrl = cvs.toDataURL('image/jpeg', 0.86);
      const base = project ? JSON.parse(JSON.stringify(Object.assign({}, project, { PlanImageBase64: '' }))) : { Name: f.name.replace(/\.[^.]+$/, ''), Title: 'پلان جانمایی دوربین‌های مداربسته (CCTV)' };
      base.Cameras = []; base.Racks = []; base.Zones = []; base.Walls = []; base.Obstacles = [];
      base.PlanWidth = w; base.PlanHeight = hh; base.MetersPerPixel = wm / w; base.PlanSourceName = f.name; base.PlanImageBase64 = dataUrl.split(',')[1];
      project = normalize(base); selId = null; selKind = null; singleCov = null; undoStack = []; view.fit = true; dirty = true;
      planImg = await new Promise((resolve) => { const im = new Image(); im.onload = () => resolve(im); im.src = dataUrl; });
      setMode('rack'); recompute(); renderLists(); renderSelCard(); render();
      toast(`پلان بارگذاری شد (${faNum(w, '0')}×${faNum(hh, '0')} پیکسل — عرض ${faNum(wm, '0.0')} متر). ابتدا «۱) افزودن رک» و سپس «۲) افزودن دوربین».`, 5200);
    } catch (err) { console.error(err); window.alert('خطا در خواندن تصویر پلان: ' + (err && err.message || err)); }
  });

  // ============ رویدادها و شروع ============
  function init() {
    document.querySelectorAll('#sModes [data-mode]').forEach(b => b.addEventListener('click', () => setMode(b.dataset.mode)));
    $('bSample').addEventListener('click', loadSample);
    $('bOpenProj').addEventListener('click', () => $('fileProj').click());
    $('bOpenPlan').addEventListener('click', () => $('filePlanImg').click());
    $('bSave').addEventListener('click', saveProject);
    const sel = $('selNewModel'); fillModelSelect(sel, newModelIdx); sel.addEventListener('change', () => { newModelIdx = +sel.value; const m = MODELS[newModelIdx]; newFocal = m.zoom ? m.zoom[0] : null; updateNewSpec(); });
    $('newFocal').addEventListener('input', () => { newFocal = parseFloat($('newFocal').value); updateNewSpec(); });
    canvas.addEventListener('pointerdown', (e) => { try { canvas.setPointerCapture(e.pointerId); } catch (err) { /* ignore */ } onPointerDown(e); });
    canvas.addEventListener('pointermove', onPointerMove);
    window.addEventListener('pointerup', onPointerUp);
    canvas.addEventListener('wheel', onWheel, { passive: false });
    canvas.addEventListener('contextmenu', (e) => e.preventDefault());
    window.addEventListener('keydown', onKeyDown);
    window.addEventListener('resize', () => render());
    document.querySelectorAll('#sZoom button').forEach(b => b.addEventListener('click', () => { if (!project || !project.PlanWidth) return; const cx = canvas.clientWidth / 2, cy = canvas.clientHeight / 2; if (b.dataset.z === 'in') zoomAt(cx, cy, 1.25); else if (b.dataset.z === 'out') zoomAt(cx, cy, 1 / 1.25); else { view.fit = true; render(); } }));
    // پیش‌نمایش مدل پیش‌فرض
    const m0 = MODELS[newModelIdx]; newFocal = m0.zoom ? m0.zoom[0] : null; updateNewSpec();
    setMode('select');
    window.CctvStudio = {
      get project() { return project; }, get selection() { return { id: selId, kind: selKind }; }, get mode() { return mode; }, get singleCoverage() { return singleCov; },
      select, setMode, computeNow: () => { singleCov = singleCoverage(); updateCovUI(); render(); return singleCov; }, undo, loadSample,
      camera: (code) => project.Cameras.find(c => c.Code === code),
      cableOf: (code) => { const c = project.Cameras.find(k => k.Code === code); if (!c) return null; const ci = cableInfo(c); return { rack: ci.rack ? ci.rack.Name : null, meters: ci.m, direct: ci.direct }; },
      clientPoint: (x, y) => { const r = canvas.getBoundingClientRect(), s = toScreen(x, y); return { x: r.left + s.x, y: r.top + s.y }; },
      camScreen: (code) => { const c = project.Cameras.find(k => k.Code === code), cen = toScreen(c.X, c.Y), Rr = camRadiusPx(), a = c.Angle * DEG, r = canvas.getBoundingClientRect(); return { cx: r.left + cen.x, cy: r.top + cen.y, rot: { x: r.left + cen.x + Math.cos(a) * (Rr + 30 * ui()), y: r.top + cen.y + Math.sin(a) * (Rr + 30 * ui()) }, angle: c.Angle, fov: c.Fov }; },
      rackScreen: (name) => { const rk = project.Racks.find(k => k.Name === name), cen = toScreen(rk.X, rk.Y), r = canvas.getBoundingClientRect(); return { cx: r.left + cen.x, cy: r.top + cen.y }; },
      models: MODELS, fovAtZoom, focalAtFov,
      reloadSampleNoToast: async () => { await loadProject(JSON.parse(JSON.stringify(window.SAMPLE_PROJECT)), null); }
    };
    loadSample();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();
