/* استودیو CCTV وب — هستهٔ محاسبات: هندسه، DORI، مخروط دید، پوشش، کابل/PoE/ذخیره‌سازی
   همان منطق نسخهٔ WinForms (CctvStudio/Services) با همان قالب پروژه. */
(function (global) {
  'use strict';
  const DEG = Math.PI / 180, RAD = 180 / Math.PI;

  const Geo = {
    norm180(a) { a = a % 360; if (a > 180) a -= 360; if (a <= -180) a += 360; return a; },
    norm360(a) { a = a % 360; if (a < 0) a += 360; return a; },
    dist(x1, y1, x2, y2) { return Math.hypot(x2 - x1, y2 - y1); },
    pointInPolygon(x, y, poly) {
      let inside = false;
      for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) {
        const xi = poly[i].X, yi = poly[i].Y, xj = poly[j].X, yj = poly[j].Y;
        if ((yi > y) !== (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
      }
      return inside;
    },
    centroid(poly) {
      if (!poly.length) return { X: 0, Y: 0 };
      let sx = 0, sy = 0; for (const p of poly) { sx += p.X; sy += p.Y; }
      return { X: sx / poly.length, Y: sy / poly.length };
    },
    signedArea(poly) {
      const n = poly.length; if (n < 3) return 0; let a = 0;
      for (let i = 0; i < n; i++) { const p = poly[i], q = poly[(i + 1) % n]; a += p.X * q.Y - q.X * p.Y; }
      return a / 2;
    },
    area(poly) { return Math.abs(Geo.signedArea(poly)); },
    raySegment(ox, oy, dx, dy, ax, ay, bx, by) {
      const sx = bx - ax, sy = by - ay, denom = dx * sy - dy * sx;
      if (Math.abs(denom) < 1e-12) return null;
      const qx = ax - ox, qy = ay - oy;
      const t = (qx * sy - qy * sx) / denom, u = (qx * dy - qy * dx) / denom;
      return (t > 1e-9 && u >= 0 && u <= 1) ? { t, u } : null;
    },
    distToSegment(p, w) {
      const dx = w.X2 - w.X1, dy = w.Y2 - w.Y1, len2 = dx * dx + dy * dy;
      if (len2 < 1e-9) return Geo.dist(p.X, p.Y, w.X1, w.Y1);
      const t = Math.max(0, Math.min(1, ((p.X - w.X1) * dx + (p.Y - w.Y1) * dy) / len2));
      return Geo.dist(p.X, p.Y, w.X1 + t * dx, w.Y1 + t * dy);
    },
    hexToRgb(hex, fallback) {
      if (!hex) return fallback || [232, 89, 12];
      let h = String(hex).trim().replace('#', '');
      if (h.length === 3) h = h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
      const n = parseInt(h, 16); if (isNaN(n)) return fallback || [232, 89, 12];
      return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
    },
    rgba(hex, a, fallback) { const c = Geo.hexToRgb(hex, fallback); return `rgba(${c[0]},${c[1]},${c[2]},${a})`; },
    rgb(hex, fallback) { const c = Geo.hexToRgb(hex, fallback); return `rgb(${c[0]},${c[1]},${c[2]})`; }
  };

  const Coverage = {
    isFisheye(c) { return c.Fov >= 355 || (c.Kind || '').includes('فیش'); },
    /** پیکسل افقی حسگر: اگر HRes (از دیتاشیت) وارد شده باشد همان، وگرنه بر مبنای مگاپیکسل (نسبت ۱۶:۹) */
    horizontalPixels(c) { return c.HRes > 0 ? c.HRes : Math.sqrt(Math.max(c.Megapixels, 1) * 1e6 * 16 / 9); },
    /** تراکم پیکسل افقی بر متر در فاصلهٔ داده‌شده: HRes ÷ (2·d·tan(HFOV÷2)) */
    pxPerMeter(c, distM) {
      if (Coverage.isFisheye(c) || distM <= 1e-6) return 0;
      const half = Math.min(179, Math.max(1, c.Fov)) * DEG / 2;
      return Coverage.horizontalPixels(c) / (2 * distM * Math.tan(half));
    },
    /** فاصله‌ای که در آن تراکم به آستانهٔ px/m می‌رسد (متر) */
    doriDistance(c, pxPerMeter) {
      if (Coverage.isFisheye(c) || pxPerMeter <= 0) return 0;
      const half = Math.min(179, Math.max(1, c.Fov)) * DEG / 2;
      return Coverage.horizontalPixels(c) / (2 * Math.tan(half) * pxPerMeter);
    },
    radiiMeters(c) {
      const range = Math.max(0.1, c.RangeMeters || 0.1);
      if ((c.TiltDown || 0) <= 0.05) return { inner: 0, outer: range };
      const hfov = Math.min(179, Math.max(1, c.Fov));
      const vfov = 2 * Math.atan(Math.tan(hfov * DEG / 2) * 9 / 16);
      const tilt = c.TiltDown * DEG, h = Math.max(0.1, c.MountHeight || 0.1);
      const bottom = Math.min(tilt + vfov / 2, 89.5 * DEG);
      const inner = h / Math.tan(bottom);
      const top = tilt - vfov / 2;
      const outerGround = top > 0.2 * DEG ? h / Math.tan(top) : Infinity;
      let outer = Math.min(range, outerGround);
      if (outer < inner + 0.05) outer = inner + 0.05;
      return { inner, outer };
    },
    /** هندسهٔ مخروط دید با برش پرتوها روی دیوارها/موانع */
    buildCone(c, mpp, walls, settings) {
      const r = Coverage.radiiMeters(c), fish = Coverage.isFisheye(c);
      const fov = fish ? 360 : Math.min(359, Math.max(5, c.Fov));
      const start = fish ? 0 : c.Angle - fov / 2;
      const n = fish ? 96 : Math.min(170, Math.max(24, Math.ceil(fov / 2.5)));
      const angles = new Array(n + 1), lens = new Array(n + 1);
      for (let i = 0; i <= n; i++) {
        const a = start + fov * i / n; angles[i] = a;
        const dx = Math.cos(a * DEG), dy = Math.sin(a * DEG);
        let len = r.outer;
        for (let w = 0; w < walls.length; w++) {
          const wl = walls[w];
          const hit = Geo.raySegment(c.X, c.Y, dx, dy, wl.X1, wl.Y1, wl.X2, wl.Y2);
          if (hit) { const hm = hit.t * mpp; if (hm < len) len = hm; }
        }
        lens[i] = len;
      }
      return { cam: c, innerM: r.inner, outerM: r.outer, fisheye: fish, angles, lenM: lens };
    },
    polygon(cone, mpp, outerMeters, innerMeters) {
      const rIn = innerMeters >= 0 ? innerMeters : cone.innerM;
      const rOut = outerMeters >= 0 ? outerMeters : cone.outerM;
      const c = cone.cam, n = cone.angles.length;
      const outer = [], inner = [];
      for (let i = 0; i < n; i++) {
        const len = Math.min(cone.lenM[i], rOut), a = cone.angles[i] * DEG;
        const dx = Math.cos(a), dy = Math.sin(a);
        outer.push({ X: c.X + dx * len / mpp, Y: c.Y + dy * len / mpp });
        const li = Math.min(rIn, len);
        inner.push({ X: c.X + dx * li / mpp, Y: c.Y + dy * li / mpp });
      }
      const poly = [];
      if (rIn <= 1e-6) { poly.push({ X: c.X, Y: c.Y }); for (const p of outer) poly.push(p); }
      else { for (const p of outer) poly.push(p); for (let i = n - 1; i >= 0; i--) poly.push(inner[i]); }
      return poly;
    },
    covers(c, x, y, mpp, walls) {
      if (!c.Enabled) return false;
      const r = Coverage.radiiMeters(c);
      const dx = x - c.X, dy = y - c.Y, distPx = Math.hypot(dx, dy);
      if (distPx < 1e-9) return false;
      const distM = distPx * mpp;
      if (distM < r.inner || distM > r.outer) return false;
      if (!Coverage.isFisheye(c)) {
        const a = Math.atan2(dy, dx) * RAD;
        if (Math.abs(Geo.norm180(a - c.Angle)) > c.Fov / 2 + 1e-6) return false;
      }
      for (let i = 0; i < walls.length; i++) {
        const w = walls[i];
        const hit = Geo.raySegment(c.X, c.Y, dx, dy, w.X1, w.Y1, w.X2, w.Y2);
        if (hit && hit.t < 1) return false;
      }
      return true;
    },
    /** گوشه‌های چهارگوشهٔ مانع (ستون/میز/کنسول) در مختصات پیکسل پلان */
    obstacleCorners(o, mpp) {
      const hw = Math.max(0.01, o.Width || 0.6) / mpp / 2, hd = Math.max(0.01, o.Depth || 0.6) / mpp / 2;
      const a = (o.Angle || 0) * DEG, c = Math.cos(a), s = Math.sin(a);
      return [[-hw, -hd], [hw, -hd], [hw, hd], [-hw, hd]].map(([lx, ly]) => ({ X: o.X + lx * c - ly * s, Y: o.Y + lx * s + ly * c }));
    },
    /** پاره‌خط‌های مسدودکنندهٔ دید: دیوارهای ترسیمی + چهار ضلع هر مانع مستطیلی */
    blockerSegments(p) {
      const list = (p.Walls || []).slice();
      const mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;
      for (const o of (p.Obstacles || [])) {
        const c = Coverage.obstacleCorners(o, mpp);
        for (let i = 0; i < 4; i++) list.push({ Id: o.Id + ':' + i, X1: c[i].X, Y1: c[i].Y, X2: c[(i + 1) % 4].X, Y2: c[(i + 1) % 4].Y });
      }
      return list;
    },
    /** آیا نقطهٔ (x,y) داخل مانع o است؟ */
    pointInObstacle(x, y, o, mpp) {
      const dx = x - o.X, dy = y - o.Y, a = -(o.Angle || 0) * DEG, c = Math.cos(a), s = Math.sin(a);
      const lx = dx * c - dy * s, ly = dx * s + dy * c;
      return Math.abs(lx) <= Math.max(0.01, o.Width) / mpp / 2 && Math.abs(ly) <= Math.max(0.01, o.Depth) / mpp / 2;
    },
    /** راستری‌سازی مخروط‌ها روی نواحی هدف → درصد پوشش مخروطی و درصد انطباق با سطح کیفیت هر ناحیه */
    computeZones(p) {
      const res = { zones: [], find(id) { return this.zones.find(z => z.zoneId === id); },
        get totalSamples() { return this.zones.reduce((s, z) => s + z.samples, 0); },
        get totalCovered() { return this.zones.reduce((s, z) => s + z.covered, 0); },
        get totalPercent() { return this.totalSamples > 0 ? 100 * this.totalCovered / this.totalSamples : 0; },
        get totalMeets() { return this.zones.reduce((s, z) => s + z.meets, 0); },
        get totalMeetsPercent() { return this.totalSamples > 0 ? 100 * this.totalMeets / this.totalSamples : 0; },
        get totalAreaM2() { return this.zones.reduce((s, z) => s + z.areaM2, 0); },
        get coveredAreaM2() { return this.zones.reduce((s, z) => s + z.coveredAreaM2, 0); },
        get meetsAreaM2() { return this.zones.reduce((s, z) => s + z.meetsAreaM2, 0); }
      };
      const mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;
      const walls = Coverage.blockerSegments(p), cams = (p.Cameras || []).filter(c => c.Enabled);   // دیوارها + موانع (ستون/میز/کنسول) دید را می‌بندند
      const s = p.Settings || {}, levels = Standard.levelsFor(s);
      const stepM = Math.min(2, Math.max(0.02, s.SampleSpacingMeters || 0.1));
      for (const z of (p.Zones || [])) {
        const req = Standard.find(s, z.Level), reqPx = Standard.requiredPx(s, z);
        const zc = { zoneId: z.Id, zoneName: z.Name, levelKey: req ? req.key : '', levelName: req ? req.name : '', requiredPx: reqPx, samples: 0, covered: 0, meets: 0, worstPx: 0, areaM2: 0, blindPoints: [], weakPoints: [], levelNames: levels.map(l => l.name), levelPercents: levels.map(() => 0),
          get percent() { return this.samples > 0 ? 100 * this.covered / this.samples : 0; },
          get meetsPercent() { return this.samples > 0 ? 100 * this.meets / this.samples : 0; },
          get coveredAreaM2() { return this.areaM2 * this.percent / 100; },
          get meetsAreaM2() { return this.areaM2 * this.meetsPercent / 100; } };
        if (!z.Points || z.Points.length < 3) { res.zones.push(zc); continue; }
        zc.areaM2 = Geo.area(z.Points) * mpp * mpp;
        let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
        for (const q of z.Points) { minX = Math.min(minX, q.X); maxX = Math.max(maxX, q.X); minY = Math.min(minY, q.Y); maxY = Math.max(maxY, q.Y); }
        let stepPx = stepM / mpp;
        const est = ((maxX - minX) / stepPx + 1) * ((maxY - minY) / stepPx + 1);
        if (est > 400000) stepPx *= Math.sqrt(est / 400000);
        const blind = [], weak = [], lvlCount = new Array(levels.length).fill(0); let total = 0, covered = 0, meets = 0, worst = Infinity;
        for (let y = minY + stepPx * 0.5; y <= maxY; y += stepPx) {
          for (let x = minX + stepPx * 0.5; x <= maxX; x += stepPx) {
            if (!Geo.pointInPolygon(x, y, z.Points)) continue;
            total++;
            let ok = false, best = 0;
            for (let i = 0; i < cams.length; i++) {
              const c = cams[i];
              if (!Coverage.covers(c, x, y, mpp, walls)) continue;
              ok = true;
              if (!Coverage.isFisheye(c)) { const px = Coverage.pxPerMeter(c, Math.hypot(x - c.X, y - c.Y) * mpp); if (px > best) best = px; }
            }
            if (ok) {
              covered++; if (best < worst) worst = best;
              if (best >= reqPx) meets++; else weak.push({ X: x, Y: y });
              for (let li = 0; li < levels.length; li++) if (best >= levels[li].px) lvlCount[li]++;
            } else blind.push({ X: x, Y: y });
          }
        }
        zc.samples = total; zc.covered = covered; zc.meets = meets;
        zc.worstPx = covered > 0 && isFinite(worst) ? worst : 0;
        zc.levelPercents = lvlCount.map(c => total > 0 ? 100 * c / total : 0);
        const stride = Math.max(1, Math.floor(blind.length / 6000));
        if (stride === 1) zc.blindPoints = blind; else for (let i = 0; i < blind.length; i += stride) zc.blindPoints.push(blind[i]);
        const wstride = Math.max(1, Math.floor(weak.length / 6000));
        if (wstride === 1) zc.weakPoints = weak; else for (let i = 0; i < weak.length; i += wstride) zc.weakPoints.push(weak[i]);
        res.zones.push(zc);
      }
      return res;
    }
  };

  // ---------- سطوح کیفیت تصویر (پیکسل افقی بر متر): IEC 62676-4:2025 (هفت سطح) و DORI ۲۰۱۴ ----------
  const LEVELS_2025 = [
    { key: 'overview', name: 'Overview', nameFa: 'نمای کلی', px: 20, use: 'تشخیص حرکت جسم در صحنه (آیا چیزی جابه‌جا می‌شود)' },
    { key: 'outline', name: 'Outline', nameFa: 'خطوط کلی', px: 40, use: 'خطوط کلی جسم و جهت حرکت آن' },
    { key: 'discern', name: 'Discern', nameFa: 'تفکیک', px: 80, use: 'تفکیک انسان، خودرو و حیوان از یکدیگر' },
    { key: 'perceive', name: 'Perceive', nameFa: 'ادراک', px: 125, use: 'تشخیص جسم و حرکت، بدون جزئیات شناسه' },
    { key: 'characterise', name: 'Characterise', nameFa: 'شناسایی مشخصه', px: 250, use: 'نوع فرد، نحوهٔ راه‌رفتن و رفتار' },
    { key: 'validate', name: 'Validate', nameFa: 'اعتبارسنجی', px: 500, use: 'تأیید هویت افراد شناخته‌شده، خواندن پلاک خودرو' },
    { key: 'scrutinise', name: 'Scrutinise', nameFa: 'بررسی دقیق', px: 1500, use: 'احراز هویت با قطعیت بالا (شرایط نوری و زاویهٔ ویژه)' }
  ];
  const Standard = {
    ID_2025: 'IEC62676-4:2025', ID_2014: 'IEC62676-4:2014',
    REF_2025: 'IEC 62676-4:2025 (Ed. 2.0)', REF_2014: 'IEC 62676-4:2014 (DORI)',
    levels2025: LEVELS_2025,
    isLegacy(s) { return String((s || {}).Standard || '').toLowerCase() === 'iec62676-4:2014'; },
    refName(s) { return Standard.isLegacy(s) ? Standard.REF_2014 : Standard.REF_2025; },
    levelsFor(s) {
      if (!Standard.isLegacy(s)) return LEVELS_2025;
      return [
        { key: 'detect', name: 'Detect', nameFa: 'کشف', px: s.DetectPxPerM, use: 'کشف حضور جسم' },
        { key: 'observe', name: 'Observe', nameFa: 'مشاهده', px: s.ObservePxPerM, use: 'مشاهدهٔ جزئیات کلی' },
        { key: 'recognise', name: 'Recognise', nameFa: 'تشخیص هویت', px: s.RecognizePxPerM, use: 'تشخیص اینکه فرد آشناست' },
        { key: 'identify', name: 'Identify', nameFa: 'شناسایی', px: s.IdentifyPxPerM, use: 'شناسایی فرد ناشناس با اطمینان' }
      ];
    },
    /** یافتن سطح با کلید؛ در نبودن، نزدیک‌ترین سطح فعال به تراکم لازم */
    find(s, key) {
      const levels = Standard.levelsFor(s);
      if (!key) return levels.find(l => l.key === 'perceive') || levels[0];
      key = String(key).trim().toLowerCase();
      const hit = levels.find(l => l.key === key); if (hit) return hit;
      const all = LEVELS_2025.concat([{ key: 'detect', px: 25, name: 'Detect' }, { key: 'observe', px: 62.5, name: 'Observe' }, { key: 'recognise', px: 125, name: 'Recognise' }, { key: 'identify', px: 250, name: 'Identify' }]);
      const any = all.find(l => l.key === key);
      if (!any) return levels.find(l => l.key === 'perceive') || levels[0];
      return levels.slice().sort((a, b) => Math.abs(a.px - any.px) - Math.abs(b.px - any.px))[0];
    },
    /** تراکم لازم ناحیه (px/m)؛ صفر = بدون الزام سطحی */
    requiredPx(s, z) { if (String((z || {}).Level || '').toLowerCase() === 'none') return 0; const l = Standard.find(s, (z || {}).Level); return l ? l.px : 125; },
    label(l) { return `${l.name} (${faNum(l.px, '0.0')} px/m) — ${l.nameFa}`; },
    short(l) { return `${l.name} ${faNum(l.px, '0')}`; }
  };

  const FA_DIGITS = '۰۱۲۳۴۵۶۷۸۹';
  function faDigits(s) { return String(s).replace(/[0-9]/g, d => FA_DIGITS[+d]); }
  function faNum(v, fmt) {
    if (!isFinite(v)) return '—';
    let dec = 0;
    if (fmt && fmt.includes('.')) { const m = fmt.match(/\.(0+)/); dec = m ? m[1].length : 0; }
    let s = Number(v).toFixed(dec);
    if (s.includes('.')) s = s.replace(/\.?0+$/, '');
    return faDigits(s).replace('.', '٫');
  }

  const Calc = {
    rackOf(p, c) { return (p.Racks || []).find(r => r.Id === c.RackId) || null; },
    cableMeters(p, c, rack) {
      if (c.CableOverride > 0) return c.CableOverride;
      rack = rack || Calc.rackOf(p, c); if (!rack) return 0;
      const s = p.Settings;
      return Geo.dist(c.X, c.Y, rack.X, rack.Y) * p.MetersPerPixel * s.RoutingFactor + s.SlackMeters;
    },
    rackLinkMeters(p, a, b) {
      const s = p.Settings;
      return Geo.dist(a.X, a.Y, b.X, b.Y) * p.MetersPerPixel * s.RoutingFactor + s.SlackMeters;
    },
    storageTb(bitrateMbps, days) { return bitrateMbps * 10.8 / 1000 * days; },
    nextCode(p, prefix) {
      let max = 0;
      for (const c of p.Cameras) { const m = /-(\d+)$/.exec(c.Code || ''); if (m) max = Math.max(max, +m[1]); }
      let code; do { max++; code = prefix + '-' + String(max).padStart(2, '0'); } while (p.Cameras.some(c => (c.Code || '').toUpperCase() === code.toUpperCase()));
      return code;
    },
    nextRackName(p) {
      let max = 0; for (const r of p.Racks) { const m = /^R(\d+)$/.exec(r.Name || ''); if (m) max = Math.max(max, +m[1]); }
      return 'R' + (max + 1);
    },
    newId() { return Math.random().toString(16).slice(2, 10); },
    newCamera(p, x, y) {
      const c = { Id: Calc.newId(), Code: '', Name: '', Purpose: '', Brand: 'هایک‌ویژن', Model: 'DS-2CD2347G2-LU', Kind: 'تورنت سقفی', Lens: 'ColorVu 4MP — 2.8 mm',
        X: x, Y: y, Angle: 45, Fov: 110, RangeMeters: 8, MountHeight: 3.0, TiltDown: 0, Megapixels: 4, HRes: 0, BitrateMbps: 3, PoeWatts: 6.5,
        RackId: '', CableOverride: null, Color: '#e8590c', Enabled: true };
      if (p.Racks.length) {
        const r = p.Racks.slice().sort((a, b) => Geo.dist(a.X, a.Y, x, y) - Geo.dist(b.X, b.Y, x, y))[0];
        c.RackId = r.Id; c.Color = r.Color;
      }
      c.Code = Calc.nextCode(p, 'H');
      return c;
    },
    newRack(p, x, y) {
      const colors = ['#2e7d32', '#6a1b9a', '#b45309', '#0f766e', '#be123c', '#1d4ed8'];
      return { Id: Calc.newId(), Name: Calc.nextRackName(p), Location: '', X: x, Y: y, Color: colors[p.Racks.length % colors.length], RackUnits: 12,
        NvrModel: 'DS-7108NI-K1', NvrChannels: 8, HddCount: 1, HddTbEach: 10, SwitchModel: 'PoE Switch 8-port', SwitchPoePorts: 8, PoeBudgetW: 120,
        UpsNote: '', Notes: '', Equipment: [] };
    },
    buildSummary(p, cov) {
      const s = p.Settings, sum = { racks: [], coverage: cov || null, cameraCount: p.Cameras.length, enabledCount: p.Cameras.filter(c => c.Enabled).length,
        totalPoeWatts: 0, totalCableMeters: 0, totalStorageTb: 0, storageDays: s.StorageDays, unassignedCameras: 0, brandCounts: {}, kindCounts: {}, coverageWarnings: [] };
      for (const c of p.Cameras) {
        const b = (c.Brand || '').trim() || '—', k = (c.Kind || '').trim() || '—';
        sum.brandCounts[b] = (sum.brandCounts[b] || 0) + 1; sum.kindCounts[k] = (sum.kindCounts[k] || 0) + 1;
        if (c.Enabled) { sum.totalPoeWatts += c.PoeWatts; sum.totalStorageTb += Calc.storageTb(c.BitrateMbps, s.StorageDays); }
        const rack = Calc.rackOf(p, c); if (rack) sum.totalCableMeters += Calc.cableMeters(p, c, rack); else sum.unassignedCameras++;
      }
      for (const r of p.Racks) {
        const rs = { rack: r, cameras: p.Cameras.filter(c => c.RackId === r.Id), cameraCount: 0, enabledCount: 0, poeWatts: 0, poeBudgetW: r.PoeBudgetW,
          poeUtilizationPercent: 0, portsUsed: 0, portsAvailable: r.SwitchPoePorts, channelsAvailable: r.NvrChannels, cableSum: 0, cableMax: 0,
          overlongCables: 0, storageTbNeeded: 0, storageTbCapacity: r.HddCount * r.HddTbEach, warnings: [] };
        rs.cameraCount = rs.cameras.length;
        for (const c of rs.cameras) {
          if (!c.Enabled) continue;
          rs.enabledCount++; rs.poeWatts += c.PoeWatts;
          const cab = Calc.cableMeters(p, c, r); rs.cableSum += cab; rs.cableMax = Math.max(rs.cableMax, cab);
          if (cab > s.MaxCableMeters) rs.overlongCables++;
          rs.storageTbNeeded += Calc.storageTb(c.BitrateMbps, s.StorageDays);
        }
        rs.portsUsed = rs.enabledCount;
        rs.poeUtilizationPercent = r.PoeBudgetW > 0 ? 100 * rs.poeWatts / r.PoeBudgetW : 0;
        if (rs.enabledCount > r.SwitchPoePorts) rs.warnings.push(`تعداد دوربین‌ها (${faNum(rs.enabledCount, '0')}) از پورت‌های سوئیچ (${faNum(r.SwitchPoePorts, '0')}) بیشتر است.`);
        if (r.PoeBudgetW > 0 && rs.poeWatts > r.PoeBudgetW * s.MaxPoeUtilization) rs.warnings.push(`بار PoE (${faNum(rs.poeWatts, '0.#')} وات) از سقف مجاز سوئیچ (${faNum(r.PoeBudgetW * s.MaxPoeUtilization, '0')} وات) بیشتر است.`);
        if (rs.enabledCount > r.NvrChannels) rs.warnings.push(`تعداد کانال‌های NVR (${faNum(r.NvrChannels, '0')}) برای ${faNum(rs.enabledCount, '0')} دوربین کافی نیست.`);
        if (rs.storageTbNeeded > rs.storageTbCapacity) rs.warnings.push(`ظرفیت هارد دیسک‌ها (${faNum(rs.storageTbCapacity, '0.#')} ترابایت) برای ${faNum(s.StorageDays, '0')} روز ضبط کافی نیست (نیاز: ${faNum(rs.storageTbNeeded, '0.#')} ترابایت).`);
        if (rs.overlongCables > 0) rs.warnings.push(`${faNum(rs.overlongCables, '0')} لینک بیش از حد مجاز Cat6 (${faNum(s.MaxCableMeters, '0')} متر) است.`);
        sum.racks.push(rs);
      }
      // هشدارهای پوشش و سطح کیفیت تصویر
      const covRes = sum.coverage;
      if (covRes && covRes.zones) for (const z of p.Zones) {
        const zc = covRes.find(z.Id); if (!zc || !zc.samples) continue;
        if (z.Target100 && zc.percent < 99.95) sum.coverageWarnings.push(`ناحیهٔ «${z.Name}»: پوشش مخروطی ${faNum(zc.percent, '0.#')}٪ — ${faNum(100 - zc.percent, '0.#')}٪ بدون پوشش.`);
        if (zc.requiredPx > 0 && zc.meetsPercent < 99.95) sum.coverageWarnings.push(`ناحیهٔ «${z.Name}»: انطباق با سطح ${zc.levelName} (${faNum(zc.requiredPx, '0')} px/m) برابر ${faNum(zc.meetsPercent, '0.#')}٪ است (کمترین تراکم: ${faNum(zc.worstPx, '0')} px/m).`);
      }
      return sum;
    }
  };

  global.CctvCore = { Geo, Coverage, Calc, Standard, faDigits, faNum, DEG, RAD };
})(window);
