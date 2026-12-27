/* استودیو CCTV وب — رندر: لایه‌های پلان روی بوم، برگهٔ A3، جدول دوربین‌ها/رک‌ها، و نویسندهٔ PDF */
(function (global) {
  'use strict';
  const { Geo, Coverage, Calc, Standard, faNum, faDigits, DEG, RAD } = global.CctvCore;
  const FONT = 'Tahoma, "Segoe UI", Arial, sans-serif';

  // ============ هویت برند CctvStudio (سخت‌کدشده — قابل تغییر از رابط نیست) ============
  const BRAND = 'CctvStudio';
  const BRAND_VERSION = '1.2.0';
  const BRAND_TAGLINE = 'استودیو طراحی شبکه و دوربین مداربسته';

  /**
   * واترمارک ثابت و سخت‌کدشدهٔ برند: کاشی‌کاری مورب «CctvStudio» + شعار فارسی روی کل برگه.
   * در هر چهار صفحهٔ خروجی (PDF / PNG / JPG) پیش از پاصفحه حک می‌شود؛ هیچ گزینه، کلید یا تنظیمی
   * در برنامه برای حذف یا کم‌رنگ‌کردن آن وجود ندارد و روی پیکسل‌های تصویر نهایی می‌نشیند.
   */
  function drawWatermark(ctx, W, H) {
    if (!(W > 40 && H > 40)) return;
    const u = W / 1190.55;
    ctx.save();
    ctx.translate(W / 2, H / 2);
    ctx.rotate(-24 * Math.PI / 180);
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    const diag = Math.sqrt(W * W + H * H);
    const stepX = 330 * u, stepY = 170 * u;
    const bigFont = `bold ${40 * u}px ${FONT}`, smallFont = `${13.5 * u}px ${FONT}`;
    let row = 0;
    for (let y = -diag / 2; y <= diag / 2; y += stepY, row++) {
      const off = (row % 2 === 0) ? 0 : stepX / 2;
      for (let x = -diag / 2 - stepX + off; x <= diag / 2 + stepX; x += stepX) {
        ctx.direction = 'ltr'; ctx.font = bigFont; ctx.fillStyle = 'rgba(11,37,69,0.135)';
        ctx.fillText(BRAND, x, y);
        ctx.direction = 'rtl'; ctx.font = smallFont; ctx.fillStyle = 'rgba(21,101,192,0.18)';
        ctx.fillText(BRAND_TAGLINE, x, y + 29 * u);
      }
    }
    ctx.restore();
  }

  // ============ ابزارهای پایهٔ رندر ============
  function roundRect(ctx, x, y, w, h, r) {
    r = Math.min(r, w / 2, h / 2);
    ctx.beginPath();
    ctx.moveTo(x + r, y); ctx.lineTo(x + w - r, y); ctx.quadraticCurveTo(x + w, y, x + w, y + r);
    ctx.lineTo(x + w, y + h - r); ctx.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
    ctx.lineTo(x + r, y + h); ctx.quadraticCurveTo(x, y + h, x, y + h - r);
    ctx.lineTo(x, y + r); ctx.quadraticCurveTo(x, y, x + r, y); ctx.closePath();
  }

  function chip(ctx, text, x, y, opts) {
    // opts: align ('center'|'right'|'left'), size, color, bg, pad, bold
    if (!text) return { x, y, w: 0, h: 0 };
    const size = opts.size || 12, pad = opts.pad != null ? opts.pad : 4;
    ctx.font = `${opts.bold === false ? '' : 'bold '}${size}px ${FONT}`;
    ctx.direction = 'rtl'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    const w = ctx.measureText(text).width + pad * 2, h = size * 1.35 + pad * 1.2;
    let bx = x - w / 2;
    if (opts.align === 'right') bx = x - w + size * 0.4;
    if (opts.align === 'left') bx = x - size * 0.4;
    const by = y - h / 2;
    roundRect(ctx, bx, by, w, h, h * 0.28);
    ctx.fillStyle = opts.bg || 'rgba(255,255,255,0.86)';
    ctx.fill();
    ctx.fillStyle = opts.color || '#0f172a';
    ctx.fillText(text, bx + w / 2, by + h / 2 + 0.5);
    return { x: bx, y: by, w, h };
  }

  function niceJs(v) { return faDigits(String(Math.round(v * 10) / 10)); }

  // ============ رندر لایه‌های پلان ============
  /**
   * @param ctx مقصد
   * @param p پروژه
   * @param plan تصویر پلان (HTMLImageElement/Canvas) یا null
   * @param dest {x,y,w,h} مقصد پلان
   * @param o گزینه‌ها: showCones, showDori, showCables, showZones, showWalls, showObstacles, showLabels, showBlind, showHandles, forExport, selectedId, selectedKind, coverage, dpr, uiScale
   */
  function drawPlan(ctx, p, plan, dest, o) {
    if (!p.PlanWidth || !p.PlanHeight) return;
    const s = dest.w / p.PlanWidth;
    const unit = p.PlanWidth / 5953;
    const mpp = p.MetersPerPixel > 0 ? p.MetersPerPixel : 0.01;
    const ui = o.forExport ? 1 : (o.uiScale || 1);          // بزرگ‌نمایی ثابت عناصر رابط
    const D = (x, y) => ({ x: dest.x + x * s, y: dest.y + y * s });
    const Lw = (px) => o.forExport ? Math.max(1, px * 5 * s) : Math.max(1, px);

    ctx.save();
    ctx.lineJoin = 'round'; ctx.lineCap = 'round';
    if (plan) {
      ctx.imageSmoothingEnabled = true; ctx.imageSmoothingQuality = 'high';
      ctx.drawImage(plan, dest.x, dest.y, dest.w, dest.h);
    } else { ctx.fillStyle = '#fff'; ctx.fillRect(dest.x, dest.y, dest.w, dest.h); }

    const blockers = Coverage.blockerSegments(p);

    // --- ۱) نواحی هدف ---
    if (o.showZones !== false) {
      for (const z of (p.Zones || [])) {
        if (!z.Points || z.Points.length < 3) continue;
        const col = Geo.hexToRgb(z.Color, [14, 165, 233]);
        ctx.beginPath();
        z.Points.forEach((q, i) => { const d = D(q.X, q.Y); i ? ctx.lineTo(d.x, d.y) : ctx.moveTo(d.x, d.y); });
        ctx.closePath();
        ctx.fillStyle = `rgba(${col[0]},${col[1]},${col[2]},0.07)`; ctx.fill();
        const sel = o.selectedId === z.Id;
        ctx.setLineDash(o.forExport ? [5 * ui * 2, 3 * ui * 2] : [7, 5]);
        ctx.strokeStyle = sel ? '#2563eb' : Geo.rgba(z.Color, 0.7, [14, 165, 233]);
        ctx.lineWidth = sel ? Lw(2.4) : Lw(1.3);
        ctx.stroke(); ctx.setLineDash([]);
      }
    }

    // --- ۲) نقاط کور ---
    if (o.showBlind && o.coverage) {
      const stepPx = Math.min(2, Math.max(0.02, p.Settings.SampleSpacingMeters || 0.1)) / mpp;
      const size = Math.max(1.6, stepPx * s * 1.05);
      ctx.fillStyle = o.forExport ? 'rgba(239,68,68,0.75)' : 'rgba(239,68,68,0.85)';
      for (const zc of o.coverage.zones) for (const bp of zc.blindPoints) {
        const d = D(bp.X, bp.Y); ctx.fillRect(d.x - size / 2, d.y - size / 2, size, size);
      }
      // نقاطی که پوشش دارند ولی تراکم پیکسل‌شان به سطح کیفی موردنیاز ناحیه نمی‌رسد (کهربایی)
      ctx.fillStyle = o.forExport ? 'rgba(245,158,11,0.82)' : 'rgba(245,158,11,0.9)';
      for (const zc of o.coverage.zones) for (const wp of (zc.weakPoints || [])) {
        const d = D(wp.X, wp.Y); ctx.fillRect(d.x - size / 2, d.y - size / 2, size, size);
      }
    }

    // --- ۳) مسیر کابل‌ها ---
    const rackById = {}; for (const r of (p.Racks || [])) rackById[r.Id] = r;
    if (o.showCables !== false) {
      for (const c of (p.Cameras || [])) {
        if (!c.Enabled) continue; const rack = rackById[c.RackId]; if (!rack) continue;
        const a = D(c.X, c.Y), b = D(rack.X, rack.Y);
        ctx.setLineDash([Lw(5), Lw(3.6)]);
        ctx.strokeStyle = Geo.rgba(rack.Color, 0.7, [46, 125, 50]);
        ctx.lineWidth = Lw(1.25);
        ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
        ctx.setLineDash([]);
      }
    }

    // --- ۴) مخروط‌های دید ---
    if (o.showCones !== false) {
      for (const c of (p.Cameras || [])) {
        if (!c.Enabled) continue;
        if (o.onlyCameraId && c.Id !== o.onlyCameraId) continue;   // استودیوی ساده: فقط مخروط دوربین انتخاب‌شده
        const col = Geo.hexToRgb(c.Color, [232, 89, 12]);
        const cone = Coverage.buildCone(c, mpp, blockers, p.Settings);
        if (o.showDori && !cone.fisheye && c.Megapixels > 0) {
          // نوارهای سطح کیفیت تصویر طبق استاندارد فعال (IEC 62676-4:2025 یا DORI ۲۰۱۴) — از درون: پرارزش‌ترین سطح
          const levels = Standard.levelsFor(p.Settings);
          const dists = levels.slice().reverse().map(l => Coverage.doriDistance(c, l.px));
          let outerDrawn = cone.innerM;
          dists.forEach((b, i) => {
            const a = i === 0 ? cone.innerM : dists[i - 1];
            if (b <= a) return;
            const al = Math.max(0.08, 0.44 - i * 0.058);
            const poly = Coverage.polygon(cone, mpp, b, a);
            ctx.beginPath(); poly.forEach((q, k) => { const d = D(q.X, q.Y); k ? ctx.lineTo(d.x, d.y) : ctx.moveTo(d.x, d.y); }); ctx.closePath();
            ctx.fillStyle = `rgba(${col[0]},${col[1]},${col[2]},${al})`; ctx.fill();
            outerDrawn = Math.max(outerDrawn, b);
          });
          const outerPoly = Coverage.polygon(cone, mpp, outerDrawn, cone.innerM);
          ctx.beginPath(); outerPoly.forEach((q, i) => { const d = D(q.X, q.Y); i ? ctx.lineTo(d.x, d.y) : ctx.moveTo(d.x, d.y); }); ctx.closePath();
          ctx.strokeStyle = Geo.rgba(c.Color, 0.55, [232, 89, 12]); ctx.lineWidth = Lw(1.2); ctx.stroke();
        } else {
          const poly = Coverage.polygon(cone, mpp);
          ctx.beginPath(); poly.forEach((q, i) => { const d = D(q.X, q.Y); i ? ctx.lineTo(d.x, d.y) : ctx.moveTo(d.x, d.y); }); ctx.closePath();
          ctx.fillStyle = `rgba(${col[0]},${col[1]},${col[2]},${o.forExport ? 0.19 : 0.16})`; ctx.fill();
          ctx.strokeStyle = `rgba(${col[0]},${col[1]},${col[2]},${o.forExport ? 0.62 : 0.6})`; ctx.lineWidth = Lw(1.3); ctx.stroke();
        }
      }
    }

    // --- ۵) دیوارها / خطوط مانع ---
    if (o.showWalls !== false) {
      for (const w of (p.Walls || [])) {
        const sel = o.selectedId === w.Id, a = D(w.X1, w.Y1), b = D(w.X2, w.Y2);
        ctx.strokeStyle = sel ? '#2563eb' : 'rgba(30,41,59,0.86)'; ctx.lineWidth = Lw(sel ? 3.4 : 2.6); ctx.lineCap = 'round';
        ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
      }
    }

    // --- ۵.۵) موانع مستطیلی (ستون / میز / کنسول) ---
    if (o.showObstacles !== false) {
      for (const ob of (p.Obstacles || [])) {
        const corners = Coverage.obstacleCorners(ob, mpp).map(q => D(q.X, q.Y));
        const oc = Geo.hexToRgb(ob.Color, [71, 85, 105]);
        const sel = o.selectedId === ob.Id;
        ctx.beginPath(); corners.forEach((q, i) => i ? ctx.lineTo(q.x, q.y) : ctx.moveTo(q.x, q.y)); ctx.closePath();
        ctx.fillStyle = `rgba(${oc[0]},${oc[1]},${oc[2]},0.78)`; ctx.fill();
        // هاشور مورب
        ctx.save(); ctx.clip();
        const minX = Math.min(...corners.map(q => q.x)), maxX = Math.max(...corners.map(q => q.x)), minY = Math.min(...corners.map(q => q.y)), maxY = Math.max(...corners.map(q => q.y));
        const stepH = Math.max(4, 0.45 / mpp * s);
        ctx.strokeStyle = 'rgba(255,255,255,0.38)'; ctx.lineWidth = Math.max(1, stepH * 0.07);
        for (let hx = minX - (maxY - minY); hx < maxX; hx += stepH) { ctx.beginPath(); ctx.moveTo(hx, maxY); ctx.lineTo(hx + (maxY - minY), minY); ctx.stroke(); }
        ctx.restore();
        ctx.strokeStyle = sel ? '#2563eb' : `rgb(${oc[0]},${oc[1]},${oc[2]})`; ctx.lineWidth = Lw(sel ? 2.8 : 1.9);
        ctx.beginPath(); corners.forEach((q, i) => i ? ctx.lineTo(q.x, q.y) : ctx.moveTo(q.x, q.y)); ctx.closePath(); ctx.stroke();
        if (o.showLabels !== false && ob.Kind) {
          const cen = D(ob.X, ob.Y);
          chip(ctx, ob.Kind, cen.x, cen.y, { size: o.forExport ? Math.max(9, 5.6 * 5 * s * 1.25) : Math.max(10, Math.min(13, 0.45 / mpp * s * 0.45)), pad: o.forExport ? 3 : 4, bg: 'rgba(255,255,255,0.78)' });
        }
      }
    }

    // --- ۶) رک‌ها ---
    const rwWorld = 124 * unit, rhWorld = 156 * unit;
    for (const r of (p.Racks || [])) {
      const col = Geo.hexToRgb(r.Color, [46, 125, 50]);
      const cen = D(r.X, r.Y);
      let w = rwWorld * s, h = rhWorld * s;
      if (!o.forExport) { w = Math.max(w, 22 * ui); h = Math.max(h, 28 * ui); }
      roundRect(ctx, cen.x - w / 2, cen.y - h / 2, w, h, Math.min(w, h) * 0.16);
      ctx.fillStyle = 'rgba(248,255,255,0.97)'; ctx.fill();
      ctx.strokeStyle = `rgb(${col[0]},${col[1]},${col[2]})`; ctx.lineWidth = Lw(2.3); ctx.stroke();
      const bw = w * 0.46, bh = h * 0.14, gap = h * 0.09, totalH = bh * 3 + gap * 2; let by = cen.y - totalH / 2;
      ctx.fillStyle = `rgb(${col[0]},${col[1]},${col[2]})`;
      for (let i = 0; i < 3; i++) ctx.fillRect(cen.x - bw / 2, by + i * (bh + gap), bw, bh);
      if (o.selectedId === r.Id) {
        ctx.setLineDash([5, 4]); ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 1.8;
        roundRect(ctx, cen.x - w / 2 - 6 * ui, cen.y - h / 2 - 6 * ui, w + 12 * ui, h + 12 * ui, Math.min(w, h) * 0.16); ctx.stroke(); ctx.setLineDash([]);
      }
      if (o.showLabels !== false) {
        const fs = o.forExport ? Math.max(10, 7.4 * 5 * s * 1.3) : 12 * ui;
        chip(ctx, r.Name, cen.x, cen.y + h / 2 + fs * 0.85, { size: fs, color: `rgb(${col[0]},${col[1]},${col[2]})`, pad: o.forExport ? 3 : 4 });
      }
    }

    // --- ۷) دوربین‌ها ---
    const camRWorld = 46 * unit;
    const camR = (c) => o.forExport ? camRWorld * s : Math.max(camRWorld * s, 8 * ui);
    for (const c of (p.Cameras || [])) {
      const col = c.Enabled ? Geo.hexToRgb(c.Color, [232, 89, 12]) : [148, 163, 184];
      const cen = D(c.X, c.Y), R = camR(c);
      ctx.beginPath(); ctx.arc(cen.x, cen.y, R, 0, Math.PI * 2);
      ctx.fillStyle = 'rgba(255,255,255,0.98)'; ctx.fill();
      ctx.strokeStyle = `rgb(${col[0]},${col[1]},${col[2]})`; ctx.lineWidth = Lw(2.3); ctx.stroke();
      const ar = c.Angle * DEG;
      ctx.beginPath(); ctx.moveTo(cen.x, cen.y); ctx.lineTo(cen.x + Math.cos(ar) * R * 0.9, cen.y + Math.sin(ar) * R * 0.9);
      ctx.strokeStyle = `rgb(${col[0]},${col[1]},${col[2]})`; ctx.lineWidth = Lw(1.9); ctx.stroke();
      if (o.forExport) {
        ctx.font = `bold ${Math.max(8, 5.6 * 5 * s * 1.3)}px ${FONT}`; ctx.fillStyle = `rgb(${col[0]},${col[1]},${col[2]})`;
        ctx.direction = 'ltr'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(c.Code, cen.x, cen.y + 0.5);
      } else if (o.showLabels !== false) {
        const fs = 12 * ui;
        chip(ctx, c.Code, cen.x + R + 4 * ui, cen.y - R - fs * 0.35, { size: fs, align: 'right', color: `rgb(${col[0]},${col[1]},${col[2]})`, pad: 4 });
      }
      if (!c.Enabled && !o.forExport) {
        const q = R * 0.55; ctx.strokeStyle = 'rgba(100,116,139,0.8)'; ctx.lineWidth = 1.6;
        ctx.beginPath(); ctx.moveTo(cen.x - q, cen.y - q); ctx.lineTo(cen.x + q, cen.y + q); ctx.moveTo(cen.x - q, cen.y + q); ctx.lineTo(cen.x + q, cen.y - q); ctx.stroke();
      }
    }

    // --- ۸) برچسب نواحی (نام + درصد پوشش) با پرهیز از هم‌پوشانی ---
    if (o.showZones !== false) {
      const placed = [];
      const zones = (p.Zones || []).filter(z => z.Points && z.Points.length >= 3 && z.Name).sort((a, b) => Geo.area(b.Points) - Geo.area(a.Points));
      const fs = o.forExport ? Math.max(10, 6.4 * 5 * s * 1.3) : 11.5 * ui;
      for (const z of zones) {
        const cen = Geo.centroid(z.Points), pt = D(cen.X, cen.Y);
        const zc = o.coverage && o.coverage.find(z.Id);
        const text = zc ? `${z.Name}  |  ${faNum(zc.percent, '0.0')}٪` + (zc.requiredPx > 0 ? (zc.meetsPercent < 99.95 ? `  |  ${zc.levelName} ${faNum(zc.meetsPercent, '0.0')}٪ ⚠` : `  |  ${zc.levelName} ✓`) : '') : z.Name;
        ctx.font = `bold ${fs}px ${FONT}`; ctx.direction = 'rtl'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        const w = ctx.measureText(text).width + (o.forExport ? 5 : 8) , h = fs * 1.35 + (o.forExport ? 3 : 5);
        let by = pt.y - h / 2;
        for (let k = 0; k < 9; k++) {
          const off = k === 0 ? 0 : (k % 2 ? -1 : 1) * Math.ceil(k / 2) * (h + 2);
          const cy = pt.y - h / 2 + off;
          if (!placed.some(r => !(cy + h < r.y || cy > r.y + r.h || pt.x - w / 2 + w < r.x || pt.x - w / 2 > r.x + r.w))) { by = cy; break; }
        }
        placed.push({ x: pt.x - w / 2, y: by, w, h });
        chip(ctx, text, pt.x, by + h / 2, { size: fs, pad: o.forExport ? 2.4 : 4, bg: 'rgba(255,255,255,0.78)' });
      }
    }

    // --- ۹) دستگیره‌های ویرایش ---
    if (o.showHandles && !o.forExport && o.selectedKind === 'cam' && o.selectedId) {
      const c = (p.Cameras || []).find(x => x.Id === o.selectedId);
      if (c) {
        const cen = D(c.X, c.Y), R = camR(c), ar = c.Angle * DEG;
        ctx.setLineDash([4, 3]); ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 1.6;
        ctx.beginPath(); ctx.arc(cen.x, cen.y, R + 5 * ui, 0, Math.PI * 2); ctx.stroke(); ctx.setLineDash([]);
        // دستگیرهٔ چرخش
        const hp = { x: cen.x + Math.cos(ar) * (R + 30 * ui), y: cen.y + Math.sin(ar) * (R + 30 * ui) };
        ctx.setLineDash([2, 3]); ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 1.4;
        ctx.beginPath(); ctx.moveTo(cen.x + Math.cos(ar) * R, cen.y + Math.sin(ar) * R); ctx.lineTo(hp.x, hp.y); ctx.stroke(); ctx.setLineDash([]);
        ctx.beginPath(); ctx.arc(hp.x, hp.y, 8 * ui, 0, Math.PI * 2); ctx.fillStyle = '#fff'; ctx.fill(); ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2.2; ctx.stroke();
        ctx.beginPath(); ctx.moveTo(hp.x - 4 * ui, hp.y); ctx.lineTo(hp.x + 4 * ui, hp.y); ctx.moveTo(hp.x, hp.y - 4 * ui); ctx.lineTo(hp.x, hp.y + 4 * ui); ctx.stroke();
        // دستگیره‌های FOV (برای لنز ثابتِ دیتاشیت رسمی قفل است: o.lockFov)
        if (!Coverage.isFisheye(c) && !o.lockFov) {
          for (const sg of [-1, 1]) {
            const fa = (c.Angle + sg * c.Fov / 2) * DEG;
            const fp = { x: cen.x + Math.cos(fa) * (R + 16 * ui), y: cen.y + Math.sin(fa) * (R + 16 * ui) };
            ctx.fillStyle = '#fff'; ctx.fillRect(fp.x - 5 * ui, fp.y - 5 * ui, 10 * ui, 10 * ui);
            ctx.strokeStyle = '#2563eb'; ctx.lineWidth = 2; ctx.strokeRect(fp.x - 5 * ui, fp.y - 5 * ui, 10 * ui, 10 * ui);
          }
        }
      }
    }
    ctx.restore();
  }

  // ============ برگهٔ A3 صفحهٔ ۱: پلان + عنوان + راهنمای پلان + پاصفحه ============
  const PX_PER_PT = 1; // دستگاه با مقیاس 1190.55 × 841.92 واحد (pt برگهٔ A3)

  function drawLegend(ctx, p, W, H) {
    const rows = [];
    for (const r of (p.Racks || [])) {
      const cam = (p.Cameras || []).find(c => c.RackId === r.Id);
      const brand = cam && cam.Brand ? cam.Brand : 'دوربین';
      rows.push({ kind: 'cam', text: `دوربین ${brand} (رک ${r.Name})`, color: cam ? Geo.hexToRgb(cam.Color, [232, 89, 12]) : Geo.hexToRgb(r.Color, [46, 125, 50]) });
    }
    for (const r of (p.Racks || [])) rows.push({ kind: 'rack', text: r.Location ? `رک ${r.Name} – ${r.Location}` : `رک ${r.Name}`, color: Geo.hexToRgb(r.Color, [46, 125, 50]) });
    rows.push({ kind: 'fov', text: 'محدوده پوشش (FOV)', color: [59, 130, 246] });
    rows.push({ kind: 'cable', text: 'مسیر کابل Cat6 تا رک', color: [100, 116, 139] });
    if ((p.Zones || []).length) rows.push({ kind: 'zone', text: 'ناحیهٔ هدف (پوشش کامل + سطح کیفی استاندارد)', color: [14, 165, 233] });
    if ((p.Walls || []).length) rows.push({ kind: 'wall', text: 'دیوار / خط مانع (انسداد دید)', color: [30, 41, 59] });
    if ((p.Obstacles || []).length) rows.push({ kind: 'obstacle', text: 'مانع: ستون / میز / کنسول (نقطهٔ کور پشت آن)', color: [71, 85, 105] });

    const notes = (p.LegendNotes && p.LegendNotes.length) ? p.LegendNotes.slice() : [];
    if (!notes.length && (p.Cameras || []).length) notes.push(`جمع: ${faNum(p.Cameras.length, '0')} دوربین`);

    const u = W / 1190.55;
    const boxX = 20.4 * u, boxY = 483.9 * u, boxW = 139.9 * u, padX = 11 * u;
    const headerH = 24 * u, rowH = 19.5 * u;
    const noteFs = 5.9 * u, noteLh = 10.6 * u;
    ctx.font = `${noteFs}px ${FONT}`; ctx.direction = 'rtl'; ctx.textAlign = 'right';
    const wrapped = [];
    for (const n of notes) {
      const words = n.split(/\s+/); let cur = '';
      for (const w of words) { const cand = cur ? cur + ' ' + w : w; if (ctx.measureText(cand).width <= boxW - padX * 2 || !cur) cur = cand; else { wrapped.push(cur); cur = w; } }
      if (cur) wrapped.push(cur);
    }
    const notesH = wrapped.length ? 10 * u + wrapped.length * noteLh + 4 * u : 0;
    const boxH = headerH + rows.length * rowH + notesH + 8 * u;

    roundRect(ctx, boxX, boxY, boxW, boxH, 6 * u); ctx.fillStyle = 'rgba(255,255,255,0.95)'; ctx.fill();
    ctx.strokeStyle = 'rgb(203,213,225)'; ctx.lineWidth = 0.8 * u; ctx.stroke();

    ctx.textAlign = 'right'; ctx.textBaseline = 'middle'; ctx.fillStyle = 'rgb(51,65,85)';
    ctx.font = `bold ${8.6 * u}px ${FONT}`;
    ctx.fillText('راهنمای پلان', boxX + boxW - padX, boxY + 6 * u + headerH / 2);
    let cy = boxY + 6 * u + headerH - 4 * u;
    ctx.strokeStyle = 'rgb(226,232,240)'; ctx.lineWidth = 0.7 * u; ctx.beginPath(); ctx.moveTo(boxX + padX - 2 * u, cy); ctx.lineTo(boxX + boxW - padX + 2 * u, cy); ctx.stroke();
    cy += 3 * u;
    const iconX = boxX + padX + 8 * u, textRight = boxX + boxW - padX, textLeft = iconX + 12 * u;
    ctx.font = `${6.9 * u}px ${FONT}`;
    for (const row of rows) {
      const midY = cy + rowH / 2, ic = Math.min(rowH, 15 * u), col = row.color;
      const css = `rgb(${col[0]},${col[1]},${col[2]})`;
      if (row.kind === 'cam') {
        ctx.beginPath(); ctx.arc(iconX, midY, ic / 2, 0, Math.PI * 2); ctx.fillStyle = '#fff'; ctx.fill(); ctx.strokeStyle = css; ctx.lineWidth = 1.4 * u; ctx.stroke();
        ctx.fillStyle = css; ctx.font = `bold ${5 * u}px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText('H', iconX, midY + 0.3 * u); ctx.textAlign = 'right'; ctx.font = `${6.9 * u}px ${FONT}`;
      } else if (row.kind === 'rack') {
        const rw = ic * 0.78, rh = ic; roundRect(ctx, iconX - rw / 2, midY - rh / 2, rw, rh, rw * 0.18); ctx.fillStyle = '#fff'; ctx.fill(); ctx.strokeStyle = css; ctx.lineWidth = 1.2 * u; ctx.stroke();
        ctx.fillStyle = css; for (let k = 0; k < 3; k++) ctx.fillRect(iconX - rw * 0.28, midY - rh / 2 + rh * (0.2 + k * 0.22), rw * 0.56, rh * 0.16);
      } else if (row.kind === 'fov') {
        ctx.beginPath(); ctx.moveTo(iconX - ic * 0.45, midY); for (let i = 0; i <= 16; i++) { const a = (-38 + 76 * i / 16) * DEG; ctx.lineTo(iconX - ic * 0.45 + Math.cos(a) * ic * 0.72, midY + Math.sin(a) * ic * 0.72); } ctx.closePath();
        ctx.fillStyle = Geo.rgba('#2563eb', 0.2); ctx.fill(); ctx.strokeStyle = Geo.rgba('#2563eb', 0.6); ctx.lineWidth = 0.8 * u; ctx.stroke();
      } else if (row.kind === 'cable') {
        ctx.setLineDash([4.5 * u, 3 * u]); ctx.strokeStyle = css; ctx.lineWidth = 1.1 * u; ctx.beginPath(); ctx.moveTo(iconX - ic * 0.6, midY); ctx.lineTo(iconX + ic * 0.6, midY); ctx.stroke(); ctx.setLineDash([]);
      } else if (row.kind === 'zone') {
        ctx.setLineDash([3 * u, 2 * u]); ctx.fillStyle = 'rgba(14,165,233,0.12)'; ctx.fillRect(iconX - ic * 0.6, midY - ic * 0.42, ic * 1.2, ic * 0.84); ctx.strokeStyle = Geo.rgba('#0ea5e9', 0.8); ctx.lineWidth = 1 * u; ctx.strokeRect(iconX - ic * 0.6, midY - ic * 0.42, ic * 1.2, ic * 0.84); ctx.setLineDash([]);
      } else if (row.kind === 'wall') {
        ctx.strokeStyle = css; ctx.lineWidth = 2.2 * u; ctx.beginPath(); ctx.moveTo(iconX - ic * 0.55, midY + ic * 0.3); ctx.lineTo(iconX + ic * 0.55, midY - ic * 0.3); ctx.stroke();
      } else if (row.kind === 'obstacle') {
        const w = ic, h = ic * 0.84; ctx.fillStyle = Geo.rgba('#475569', 0.78); ctx.fillRect(iconX - w / 2, midY - h / 2, w, h);
        ctx.strokeStyle = css; ctx.lineWidth = 1.1 * u; ctx.strokeRect(iconX - w / 2, midY - h / 2, w, h);
        ctx.strokeStyle = 'rgba(255,255,255,0.6)'; ctx.lineWidth = 0.7 * u; ctx.beginPath(); ctx.moveTo(iconX - w * 0.3, midY + h * 0.3); ctx.lineTo(iconX + w * 0.3, midY - h * 0.3); ctx.stroke();
      }
      ctx.fillStyle = 'rgb(30,41,59)'; ctx.fillText(row.text, textRight, cy + rowH / 2 + 0.3 * u, textRight - textLeft);
      cy += rowH;
    }
    if (wrapped.length) {
      cy += 3 * u; ctx.strokeStyle = 'rgb(226,232,240)'; ctx.lineWidth = 0.7 * u; ctx.beginPath(); ctx.moveTo(boxX + padX - 2 * u, cy); ctx.lineTo(boxX + boxW - padX + 2 * u, cy); ctx.stroke();
      cy += 6 * u; ctx.font = `${noteFs}px ${FONT}`; ctx.fillStyle = 'rgb(100,116,139)';
      for (const ln of wrapped) { ctx.fillText(ln, textRight, cy + noteLh / 2); cy += noteLh; }
    }
  }

  function footerText(p, pageNo, total) {
    const name = p.Name || 'پروژه';
    const sub = p.Subtitle ? '  —  ' + p.Subtitle : '';
    const date = p.DateText ? '  —  ' + p.DateText : '';
    // امضای ثابت برند در پاصفحهٔ همهٔ برگه‌های خروجی
    return `پلان جانمایی دوربین‌های مداربسته (CCTV)  —  صفحه ${faNum(pageNo, '0')} از ${faNum(total, '0')}  —  ${name}${date}${sub}  —  ${BRAND}`;
  }

  function drawFooter(ctx, p, W, H, pageNo, total) {
    const t = footerText(p, pageNo, total), u = W / 1190.55;
    ctx.font = `${6.2 * u}px ${FONT}`; ctx.direction = 'rtl'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    const w = ctx.measureText(t).width + 12 * u, h = 11 * u;
    const x = W / 2 - w / 2, y = 0.958 * H - h / 2;
    roundRect(ctx, x, y, w, h, 3 * u); ctx.fillStyle = 'rgba(255,255,255,0.9)'; ctx.fill();
    ctx.fillStyle = 'rgb(100,116,139)'; ctx.fillText(t, W / 2, y + h / 2 + 0.4 * u);
  }

  function renderPage1(ctx, p, plan, cov, W, H, opt) {
    ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
    drawPlan(ctx, p, plan, { x: 0, y: 0, w: W, h: H }, Object.assign({ forExport: true, showCones: true, showCables: true, showZones: true, showWalls: true, showObstacles: true, showLabels: true, coverage: cov }, opt || {}));
    const u = W / 1190.55, xr = 0.298 * W;
    // عنوان
    ctx.direction = 'rtl'; ctx.textAlign = 'right'; ctx.textBaseline = 'top';
    let y = 0.024 * H;
    ctx.fillStyle = 'rgb(17,24,39)'; ctx.font = `bold ${13.2 * u}px ${FONT}`;
    ctx.fillText(p.Title || 'پلان جانمایی دوربین‌های مداربسته (CCTV)', xr, y, xr - 0.03 * W); y += 20 * u;
    if (p.Subtitle) { ctx.fillStyle = 'rgb(55,65,81)'; ctx.font = `${8 * u}px ${FONT}`; ctx.fillText(p.Subtitle, xr, y, xr - 0.03 * W); y += 12.5 * u; }
    const pageLine = `صفحه ${faNum(1, '0')} از ${faNum(4, '0')}` + (p.ProjectLabel ? `  —  ${p.ProjectLabel}` : '');
    ctx.fillStyle = 'rgb(100,116,139)'; ctx.font = `${6.8 * u}px ${FONT}`; ctx.fillText(pageLine, xr, y, xr - 0.03 * W);

    drawLegend(ctx, p, W, H);
    drawWatermark(ctx, W, H);
    drawFooter(ctx, p, W, H, 1, 4);
  }

  // ============ جدول‌ها: صفحهٔ ۲ و ۳ (همان چیدمان گزارش WinForms) ============
  function wrapLines(ctx, text, maxW) {
    const out = [];
    for (const para of String(text || '').replace(/\r/g, '').split('\n')) {
      const words = para.split(/\s+/).filter(Boolean); let cur = '';
      for (const w of words) {
        const cand = cur ? cur + ' ' + w : w;
        if (ctx.measureText(cand).width <= maxW || !cur) cur = cand; else { out.push(cur); cur = w; }
      }
      out.push(cur);
    }
    return out;
  }

  function header2(ctx, p, sum, cov, W) {
    const u = W / 1190.55, x1 = 0.03 * W, x2 = 0.97 * W;
    ctx.direction = 'rtl'; ctx.textAlign = 'right'; ctx.textBaseline = 'middle';
    let y = 0.035 * 841.92;
    ctx.fillStyle = 'rgb(17,24,39)'; ctx.font = `bold ${15 * u}px ${FONT}`;
    ctx.fillText('جدول مشخصات و جانمایی دوربین‌های مداربسته', x2, y + 11 * u, x2 - x1); y += 22 * u;
    const parts = [];
    if (p.ProjectLabel) parts.push(p.ProjectLabel);
    const sumLine = parts.join('  |  ');
    ctx.fillStyle = 'rgb(51,65,85)'; ctx.font = `${7.8 * u}px ${FONT}`;
    ctx.fillText(sumLine, x2, y + 7 * u, x2 - x1); y += 14 * u;
    ctx.strokeStyle = 'rgb(30,41,59)'; ctx.lineWidth = 1.6 * u; ctx.beginPath(); ctx.moveTo(x1, y + 4 * u); ctx.lineTo(x2, y + 4 * u); ctx.stroke();
    return y + 8 * u;
  }

  function renderPage2(ctx, p, sum, cov, W, H) {
    ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
    const u = W / 1190.55;
    let y = header2(ctx, p, sum, cov, W);
    const headers = ['کد', 'برند', 'مدل پیشنهادی', 'نوع / لنر', 'محل نصب (زون)', 'کاربرد و پوشش', 'رک', 'طول تقریبی کابل'];
    headers[3] = 'نوع / لنز';
    const weights = [46, 64, 128, 146, 168, 196, 44, 96], totalW = weights.reduce((a, b) => a + b, 0);
    const x0 = (W - totalW * u) / 2;
    const rackById = {}; for (const r of (p.Racks || [])) rackById[r.Id] = r;
    const rackOrder = {}; (p.Racks || []).forEach((r, i) => rackOrder[r.Id] = i);
    const cams = (p.Cameras || []).slice().sort((a, b) => ((rackOrder[a.RackId] ?? 999) - (rackOrder[b.RackId] ?? 999)) || String(a.Code).localeCompare(String(b.Code)));
    const cellFs = 6.9 * u, lh = cellFs * 1.28, headH = 26 * u, padY = 5 * u;
    const cellText = (cam, col) => {
      const rack = rackById[cam.RackId];
      switch (col) {
        case 0: return cam.Code + (cam.Enabled ? '' : ' (غیرفعال)');
        case 1: return cam.Brand; case 2: return cam.Model;
        case 3: return cam.Kind ? `${cam.Kind} — ${cam.Lens}` : cam.Lens;
        case 4: return cam.Name; case 5: return cam.Purpose; case 6: return rack ? rack.Name : '—';
        case 7: return rack ? `≈ ${faNum(Calc.cableMeters(p, cam, rack), '0')} متر` : '—';
      }
      return '';
    };
    ctx.font = `${cellFs}px ${FONT}`;
    const rows = cams.map(cam => {
      let maxLines = 1;
      for (let col = 1; col < headers.length; col++) { const lines = wrapLines(ctx, cellText(cam, col), weights[col] * u - 8 * u); maxLines = Math.max(maxLines, Math.min(6, lines.length)); }
      return { cam, h: Math.max(27 * u, maxLines * lh + 8 * u) };
    });
    const tableH = rows.reduce((s, r) => s + r.h, headH);
    const notes = (p.ScheduleNotes || []);
    const notesH = notes.length ? 16 * u + notes.length * 11.2 * u : 0;
    const avail = 0.925 * H - y;
    const scale = (tableH + notesH > avail) ? Math.max(0.72, (avail - headH - notesH) / Math.max(1, tableH - headH)) : 1;
    const fs = cellFs * scale, lh2 = fs * 1.28, rowH0 = 27 * u * scale;
    ctx.font = `${fs}px ${FONT}`;
    const heights = rows.map(r => { let ml = 1; for (let col = 1; col < headers.length; col++) ml = Math.max(ml, Math.min(6, wrapLines(ctx, cellText(r.cam, col), weights[col] * u - 8 * u).length)); return Math.max(rowH0, ml * lh2 + 7 * u); });

    // سربرگ
    let x = x0; ctx.fillStyle = 'rgb(30,41,59)'; ctx.fillRect(x, y, totalW * u, headH);
    ctx.fillStyle = '#fff'; ctx.font = `bold ${7.2 * u}px ${FONT}`; ctx.textAlign = 'right'; ctx.textBaseline = 'middle';
    // (چیدمان ستون‌ها: ستون ۰ = راست‌ترین)
    headers.forEach((h, i) => {
      const cellLeft = x + weights.slice(0, i).reduce((a, b) => a + b, 0) * u, cw = weights[i] * u;
      ctx.fillText(h, cellLeft + cw - 4 * u, y + headH / 2 + 0.5 * u, cw - 8 * u);
    });
    y += headH;
    const xs = x0;
    rows.forEach((r, ri) => {
      const cam = r.cam, rh = heights[ri];
      const rack = rackById[cam.RackId];
      const brandColor = rack ? Geo.rgb(rack.Color, [46, 125, 50]) : Geo.rgb(cam.Color, [232, 89, 12]);
      ctx.fillStyle = ri % 2 === 0 ? '#fff' : 'rgb(248,250,252)'; ctx.fillRect(xs, y, totalW * u, rh);
      if (cam.Enabled && rack) { ctx.fillStyle = Geo.rgba(rack.Color, 0.1); ctx.fillRect(xs, y, totalW * u, rh); }
      let cx = xs;
      headers.forEach((_, col) => {
        const cw = weights[col] * u, txt = cellText(cam, col);
        if (col === 0) { ctx.fillStyle = cam.Enabled ? brandColor : 'rgb(100,116,139)'; ctx.font = `bold ${7.8 * u}px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText(txt, cx + cw / 2, y + rh / 2 + 0.5 * u, cw - 8 * u); }
        else if (col === 6) { ctx.fillStyle = cam.Enabled ? brandColor : 'rgb(100,116,139)'; ctx.font = `bold ${8.4 * u}px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText(txt, cx + cw / 2, y + rh / 2 + 0.5 * u); }
        else if (col === 7) {
          const over = rack && Calc.cableMeters(p, cam, rack) > p.Settings.MaxCableMeters;
          ctx.fillStyle = over ? 'rgb(185,28,28)' : 'rgb(17,24,39)'; ctx.font = `${fs}px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText(txt, cx + cw / 2, y + rh / 2 + 0.5 * u, cw - 8 * u);
        } else {
          ctx.font = `${fs}px ${FONT}`; ctx.fillStyle = cam.Enabled ? 'rgb(17,24,39)' : 'rgb(100,116,139)'; ctx.textAlign = 'right';
          const lines = wrapLines(ctx, txt, cw - 8 * u).slice(0, 6), th = lines.length * lh2; let ty = y + Math.max(2 * u, (rh - th) / 2);
          lines.forEach(ln => { ctx.fillText(ln, cx + cw - 4 * u, ty + lh2 / 2); ty += lh2; });
        }
        cx += cw;
      });
      ctx.strokeStyle = 'rgb(203,213,225)'; ctx.lineWidth = 0.6 * u; ctx.strokeRect(xs, y, totalW * u, rh);
      let gx = xs; for (let i = 0; i < headers.length - 1; i++) { gx += weights[i] * u; ctx.beginPath(); ctx.moveTo(gx, y); ctx.lineTo(gx, y + rh); ctx.stroke(); }
      y += rh;
    });
    if (!rows.length) { ctx.strokeStyle = 'rgb(203,213,225)'; ctx.strokeRect(xs, y, totalW * u, 30 * u); ctx.fillStyle = 'rgb(100,116,139)'; ctx.font = `${fs}px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText('هنوز دوربینی به پروژه اضافه نشده است.', xs + totalW * u / 2, y + 15 * u); y += 30 * u; }

    // یادداشت ارتباط رک‌ها
    if (p.RackConnectionNote && (p.Racks || []).length >= 2) {
      y += 5 * u; ctx.fillStyle = 'rgb(55,65,81)'; ctx.font = `${6.6 * u}px ${FONT}`; ctx.textAlign = 'right';
      ctx.fillText(p.RackConnectionNote, xs + totalW * u, y + 6 * u, totalW * u); y += 16 * u;
    }
    // یادداشت‌های جدول (پایین برگه)
    if (notes.length) {
      ctx.font = `${6.4 * u}px ${FONT}`;
      const lh3 = 11.4 * u;
      let ny = 0.92 * H - notes.length * lh3;
      for (const n of notes) {
        ctx.fillStyle = 'rgb(100,116,139)'; ctx.beginPath(); ctx.arc(xs + totalW * u - 3 * u, ny + lh3 / 2, 1.4 * u, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = 'rgb(55,65,81)'; ctx.textAlign = 'right';
        const lines = wrapLines(ctx, n, totalW * u - 12 * u);
        ctx.fillText(lines.join(' '), xs + totalW * u - 8 * u, ny + lh3 / 2, totalW * u - 12 * u);
        ny += lh3;
      }
    }
    drawWatermark(ctx, W, H);
    drawFooter(ctx, p, W, H, 2, 4);
  }

  function rackRows(r, rs, p) {
    const rows = [];
    rows.push([`رک دیواری ${faNum(r.RackUnits, '0')} یونیت، عمق ۶۰۰ میلی‌متر، با درب شیشه‌ای و فن`, '۱', `تعداد دوربین این رک: ${faNum(rs.cameraCount, '0')}`]);
    rows.push([`دستگاه ضبط NVR مدل ${r.NvrModel}`, '۱', `${faNum(r.NvrChannels, '0')} کانال — استفاده‌شده: ${faNum(rs.enabledCount, '0')} کانال`]);
    rows.push([`هارد دیسک ${faNum(r.HddTbEach, '0.#')} ترابایتی (ذخیره‌سازی نظارتی WD Purple)`, faNum(r.HddCount, '0'), `ظرفیت ${faNum(rs.storageTbCapacity, '0.#')} ترابایت — نیاز ${faNum(p.Settings.StorageDays, '0')} روز: ≈ ${faNum(rs.storageTbNeeded, '0.#')} ترابایت`]);
    rows.push([`سوئیچ PoE مدل ${r.SwitchModel}`, '۱', `${faNum(r.SwitchPoePorts, '0')} پورت — مصرف‌شده: ${faNum(rs.poeWatts, '0.#')} از ${faNum(r.PoeBudgetW, '0')} وات`]);
    rows.push(['پچ پنل ۲۴ پورت + پچ‌کورد Cat6', '۱', 'برای مرتب‌سازی لینک‌ها']);
    rows.push([r.UpsNote ? `UPS آنلاین ${r.UpsNote}` : 'PDU، مدیریت کابل، ارت', '۱', '']);
    for (const it of (r.Equipment || [])) if (it.Name) rows.push([it.Name, faNum(it.Qty, '0'), it.Spec || '']);
    if (r.Notes) rows.push(['یادداشت رک: ' + r.Notes, '—', '']);
    return rows;
  }

  function renderPage3(ctx, p, sum, cov, W, H) {
    ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
    const u = W / 1190.55, x1 = 0.03 * W, x2 = 0.97 * W, colW = x2 - x1;
    ctx.direction = 'rtl'; ctx.textAlign = 'right'; ctx.textBaseline = 'middle';
    let y = 0.035 * 841.92;
    ctx.fillStyle = 'rgb(17,24,39)'; ctx.font = `bold ${15 * u}px ${FONT}`; ctx.fillText('مشخصات رک‌ها، تجهیزات و یادداشت‌های اجرایی', x2, y + 11 * u, x2 - x1); y += 22 * u;
    ctx.strokeStyle = 'rgb(30,41,59)'; ctx.lineWidth = 1.6 * u; ctx.beginPath(); ctx.moveTo(x1, y + 4 * u); ctx.lineTo(x2, y + 4 * u); ctx.stroke(); y += 12 * u;

    // جمع‌بندی
    if ((p.Racks || []).length) {
      const parts = sum.racks.map(rs => `رک ${rs.rack.Name}: ${faNum(rs.cameraCount, '0')} ${(rs.cameras[0] && rs.cameras[0].Brand) || 'دوربین'} — بار PoE ${faNum(rs.poeWatts, '0.#')} وات از ${faNum(rs.poeBudgetW, '0')} وات — کابل‌ها تا ${faNum(rs.cableMax, '0')} متر`);
      ctx.fillStyle = 'rgb(17,24,39)'; ctx.font = `bold ${7.4 * u}px ${FONT}`; ctx.fillText(parts.join('  ،  '), x2, y + 7 * u, colW); y += 18 * u;
    }
    const cw = [40, 520, 70, 244], tw = cw.reduce((a, b) => a + b, 0) * u, tx = (W - tw) / 2;
    const bodyFs = 7.2 * u;
    for (const rs of sum.racks) {
      const r = rs.rack;
      ctx.fillStyle = 'rgb(30,41,59)'; ctx.fillRect(tx, y, tw, 16 * u);
      ctx.fillStyle = '#fff'; ctx.font = `bold ${8.8 * u}px ${FONT}`; ctx.textAlign = 'right';
      ctx.fillText(`رک ${r.Name}` + (r.Location ? ` — ${r.Location}` : '') + `   (${faNum(rs.cameraCount, '0')} دوربین)`, tx + tw - 4 * u, y + 8.5 * u, tw - 10 * u); y += 16 * u;
      ctx.fillStyle = 'rgb(71,85,105)'; ctx.fillRect(tx, y, tw, 15 * u);
      ctx.fillStyle = '#fff'; ctx.font = `bold ${7.2 * u}px ${FONT}`;
      let acc = tx; ['ردیف', 'شرح تجهیز', 'تعداد', 'توضیح'].forEach((h, i) => { ctx.fillText(h, acc + cw[i] * u - 4 * u, y + 8 * u); acc += cw[i] * u; });
      y += 15 * u;
      const rows = rackRows(r, rs, p);
      rows.forEach((row, idx) => {
        ctx.font = `${bodyFs}px ${FONT}`;
        const descLines = wrapLines(ctx, row[0], cw[1] * u - 8 * u).slice(0, 2);
        const rh = Math.max(16 * u, descLines.length * bodyFs * 1.3 + 5 * u);
        ctx.fillStyle = idx % 2 === 0 ? '#fff' : 'rgb(248,250,252)'; ctx.fillRect(tx, y, tw, rh);
        let cx = tx;
        ctx.fillStyle = 'rgb(17,24,39)'; ctx.textAlign = 'center';
        ctx.fillText(faNum(idx + 1, '0'), cx + cw[0] * u / 2, y + rh / 2); cx += cw[0] * u;
        ctx.textAlign = 'right'; let ty = y + (rh - descLines.length * bodyFs * 1.3) / 2;
        descLines.forEach(ln => { ctx.fillText(ln, cx + cw[1] * u - 4 * u, ty + bodyFs * 0.65); ty += bodyFs * 1.3; }); cx += cw[1] * u;
        ctx.textAlign = 'center'; ctx.font = `bold ${bodyFs}px ${FONT}`; ctx.fillText(row[1], cx + cw[2] * u / 2, y + rh / 2); cx += cw[2] * u;
        ctx.font = `${bodyFs}px ${FONT}`; ctx.fillStyle = 'rgb(71,85,105)'; ctx.textAlign = 'right';
        const nLines = wrapLines(ctx, row[2], cw[3] * u - 8 * u).slice(0, 2); let ny = y + (rh - nLines.length * bodyFs * 1.3) / 2;
        nLines.forEach(ln => { ctx.fillText(ln, cx + cw[3] * u - 4 * u, ny + bodyFs * 0.65); ny += bodyFs * 1.3; });
        ctx.strokeStyle = 'rgb(203,213,225)'; ctx.lineWidth = 0.65 * u; ctx.strokeRect(tx, y, tw, rh);
        let gx = tx; for (let i = 0; i < cw.length - 1; i++) { gx += cw[i] * u; ctx.beginPath(); ctx.moveTo(gx, y); ctx.lineTo(gx, y + rh); ctx.stroke(); }
        y += rh;
      });
      y += 5 * u;
      for (const w of rs.warnings) {
        ctx.fillStyle = 'rgb(185,28,28)'; ctx.font = `${bodyFs}px ${FONT}`; ctx.textAlign = 'right';
        ctx.fillText('⚠ هشدار: ' + w, tx + tw - 4 * u, y + bodyFs * 0.7, tw - 10 * u); y += bodyFs * 1.4;
      }
      y += 4 * u;
    }

    // یادداشت‌های اجرایی
    const notes = [];
    if ((p.Racks || []).length >= 2) notes.push(p.RackConnectionNote || 'ارتباط بین دو رک: کابل ارتباطی نباید موازی کابل برق فشار قوی اجرا شود.');
    for (const n of (p.ExecNotes || [])) notes.push(n);
    let fs = 7.4 * u, nlh = fs * 1.32;
    let start = y + 4 * u; const limit = 0.948 * H;
    if (limit - start < 120 * u) start = 0.905 * H;
    ctx.strokeStyle = 'rgb(30,41,59)'; ctx.lineWidth = 1.3 * u; ctx.beginPath(); ctx.moveTo(x1, start); ctx.lineTo(x2, start); ctx.stroke();
    let ny = start + 4 * u;
    ctx.fillStyle = 'rgb(17,24,39)'; ctx.font = `bold ${8.8 * u}px ${FONT}`; ctx.textAlign = 'right'; ctx.fillText('یادداشت‌های اجرایی و پیکربندی', x2, ny + 7 * u); ny += 15 * u;
    for (let guard = 0; guard < 20; guard++) {
      ctx.font = `${fs}px ${FONT}`;
      const total = notes.reduce((s, n) => s + wrapLines(ctx, n, colW - 10 * u).length * nlh, 0);
      if (ny + total <= limit || fs <= 4.2 * u) break;
      fs *= 0.93; nlh = fs * 1.32;
    }
    ctx.font = `${fs}px ${FONT}`;
    for (const n of notes) {
      const lines = wrapLines(ctx, n, colW - 10 * u);
      ctx.fillStyle = 'rgb(51,65,81)'; ctx.beginPath(); ctx.arc(x2 - 3 * u, ny + nlh / 2, 1.4 * u, 0, Math.PI * 2); ctx.fill();
      ctx.fillStyle = 'rgb(30,41,59)'; ctx.textAlign = 'right';
      for (const ln of lines) { ctx.fillText(ln, x2 - 7 * u, ny + nlh / 2, colW - 10 * u); ny += nlh; }
      ny += 1.5 * u;
    }
    drawWatermark(ctx, W, H);
    drawFooter(ctx, p, W, H, 3, 4);
  }

  // ============ صفحهٔ ۴: گزارش انطباق با استاندارد کیفیت تصویر (هم‌چیدمان گزارش WinForms) ============
  const DEFAULT_STD_NOTES = [
    'استاندارد مرجع: IEC 62676-4:2025 (ویرایش ۲، انتشار ۲۰۲۵-۱۰) با هفت سطح کیفیت تصویر Overview (۲۰)، Outline (۴۰)، Discern (۸۰)، Perceive (۱۲۵)، Characterise (۲۵۰)، Validate (۵۰۰) و Scrutinise (۱۵۰۰) پیکسل افقی بر متر؛ جایگزین طرح چهارسطحی DORI در IEC 62676-4:2014 (Detect ۲۵، Observe ۶۲٫۵، Recognise ۱۲۵، Identify ۲۵۰).',
    'مبنای محاسبه: تراکم پیکسل افقی در فاصلهٔ d برابر است با HRes ÷ (۲ × d × tan(HFOV÷۲))؛ مقادیر HRes (پیکسل افقی واقعی) و HFOV از دیتاشیت رسمی سازندهٔ هر مدل برداشته شده است.',
    'سطح موردنیاز هر ناحیه بر اساس کاربری آن تعیین شده است؛ ناحیه‌هایی که وضعیت «✓ منطبق» دارند در تمام نقاط نمونه به سطح تعیین‌شده می‌رسند.',
    'تغذیه: دوربین‌ها PoE طبق IEEE 802.3af (حداکثر ۱۲٫۹۵ وات در هر پورت PSE)؛ بار هر سوئیچ با ضریب اطمینان ۸۰٪ بودجه بررسی شده است.',
    'کابل‌کشی: کانال Cat6 حداکثر ۱۰۰ متر (۹۰ متر کابل دائم + ۱۰ متر پچ‌کورد) طبق ANSI/TIA-568؛ طول‌های جدول با ضریب مسیر و پرت محاسبه شده‌اند.',
    'ذخیره‌سازی: ۳۰ روز ضبط پیوسته با کدک H.265+ بر مبنای بیت‌ریت هر دوربین.'
  ];

  function renderPage4(ctx, p, sum, cov, W, H) {
    ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
    const u = W / 1190.55, st = p.Settings || {}, levels = Standard.levelsFor(st);
    const x1 = 0.04 * W, x2 = 0.96 * W, colW = x2 - x1;
    const okCol = 'rgb(21,128,61)', badCol = 'rgb(185,28,28)', ink = 'rgb(17,24,39)', muted = 'rgb(100,116,139)';
    const okTint = 'rgba(21,128,61,0.11)', badTint = 'rgba(185,28,28,0.09)';
    const F = (pt) => `${pt * u}px ${FONT}`, FB = (pt) => `bold ${pt * u}px ${FONT}`;
    ctx.direction = 'rtl'; ctx.textAlign = 'right'; ctx.textBaseline = 'middle';
    let y = 0.035 * H;
    ctx.fillStyle = ink; ctx.font = FB(15);
    ctx.fillText('گزارش انطباق با استاندارد کیفیت تصویر — ' + Standard.refName(st), x2, y + 11 * u, colW); y += 22 * u;
    ctx.fillStyle = 'rgb(51,65,85)'; ctx.font = F(8);
    ctx.fillText('تراکم پیکسل افقی در سطح صحنه: px/m = HRes ÷ (۲ × d × tan(HFOV ÷ ۲)) — هر ناحیه باید دست‌کم در سطح کیفی تعیین‌شدهٔ خود پوشش داشته باشد؛ مخروط دوربین‌های فیش‌آی در محاسبهٔ تراکم لحاظ نمی‌شود.', x2, y + 7 * u, colW); y += 14 * u;
    ctx.strokeStyle = 'rgb(30,41,59)'; ctx.lineWidth = 1.6 * u; ctx.beginPath(); ctx.moveTo(x1, y + 4 * u); ctx.lineTo(x2, y + 4 * u); ctx.stroke(); y += 12 * u;

    const sectionTitle = (title, yy) => { ctx.fillStyle = ink; ctx.font = FB(8.4); ctx.textAlign = 'right'; ctx.fillText(title, x2, yy + 6.5 * u, colW); return yy + 14.5 * u; };
    const table = (headers, w, rows, rowH, yy) => {
      const totalW = w.reduce((a, b) => a + b, 0) * u, xs = (W - totalW) / 2, hh = 19 * u;
      ctx.fillStyle = 'rgb(30,41,59)'; ctx.fillRect(xs, yy, totalW, hh);
      ctx.fillStyle = '#fff'; ctx.font = FB(6.6); ctx.textAlign = 'right';
      let cx = xs; headers.forEach((h, i) => { ctx.fillText(h, cx + w[i] * u - 3 * u, yy + hh / 2 + 0.4 * u, w[i] * u - 6 * u); cx += w[i] * u; });
      yy += hh;
      rows.forEach((row, ri) => {
        ctx.fillStyle = ri % 2 === 0 ? '#fff' : 'rgb(248,250,252)'; ctx.fillRect(xs, yy, totalW, rowH);
        if (row.tint) { ctx.fillStyle = row.tint; ctx.fillRect(xs, yy, totalW, rowH); }
        cx = xs;
        for (let i = 0; i < headers.length; i++) {
          ctx.fillStyle = (row.colors && row.colors[i]) || ink; ctx.font = row.bold ? FB(6.9) : F(6.9); ctx.textAlign = 'right';
          ctx.fillText(row.cells[i] || '', cx + w[i] * u - 4 * u, yy + rowH / 2 + 0.4 * u, w[i] * u - 8 * u);
          cx += w[i] * u;
        }
        ctx.strokeStyle = 'rgb(203,213,225)'; ctx.lineWidth = 0.6 * u; ctx.strokeRect(xs, yy, totalW, rowH);
        let gx = xs; for (let i = 0; i < headers.length - 1; i++) { gx += w[i] * u; ctx.beginPath(); ctx.moveTo(gx, yy); ctx.lineTo(gx, yy + rowH); ctx.stroke(); }
        yy += rowH;
      });
      return yy;
    };

    // ---- ۱) انطباق نواحی ----
    y = sectionTitle('۱) انطباق نواحی هدف با سطح کیفیت موردنیاز', y);
    const zrows = []; let zoneOk = 0, zoneReq = 0;
    for (const z of (p.Zones || [])) {
      const zc = cov && cov.find ? cov.find(z.Id) : null; if (!zc) continue;
      const hasReq = zc.requiredPx > 0, lv = Standard.find(st, z.Level);
      const coneOk = zc.percent >= 99.95, lvlOk = !hasReq || zc.meetsPercent >= 99.95, ok = coneOk && lvlOk;
      if (hasReq) { zoneReq++; if (ok) zoneOk++; }
      const status = ok ? (hasReq ? '✓ منطبق' : '✓ پوشش کامل') : '⚠ ناقص';
      zrows.push({ cells: [z.Name, faNum(zc.areaM2, '0.0'), hasReq && lv ? `${lv.name} — ${lv.nameFa}` : 'بدون الزام سطح', hasReq ? faNum(zc.requiredPx, '0') : '—', faNum(zc.percent, '0.0') + '٪', hasReq ? faNum(zc.meetsPercent, '0.0') + '٪' : '—', zc.covered > 0 ? faNum(zc.worstPx, '0') : '—', status],
        colors: [null, null, null, null, coneOk ? okCol : badCol, lvlOk ? okCol : badCol, null, ok ? okCol : badCol], bold: false, tint: !ok ? badTint : (coneOk && lvlOk ? okTint : null) });
    }
    y = table(['ناحیه', 'مساحت (m²)', 'سطح موردنیاز', 'تراکم لازم (px/m)', 'پوشش مخروطی', 'انطباق با سطح', 'کمترین تراکم (px/m)', 'وضعیت'], [160, 66, 130, 78, 68, 68, 88, 96], zrows, 19.5 * u, y);
    y += 7 * u;

    // ---- ۲) فاصلهٔ دوربین‌ها تا هر سطح ----
    y = sectionTitle('۲) فاصلهٔ هر دوربین تا هر سطح کیفی (متر) — مقدار * بیرون از برد مفید تنظیم‌شدهٔ دوربین است', y);
    const showLevels = levels.slice().sort((a, b) => b.px - a.px).slice(0, 4);
    const headers2 = ['کد', 'مدل — لنز / حسگر', 'پیکسل افقی (HRes)', 'HFOV (°)', 'برد مفید (m)', 'بیشترین سطح در انتهای برد'].concat(showLevels.map(l => `${l.name} ${faNum(l.px, '0')}`));
    const w2 = [40, 288, 66, 50, 54, 116].concat(showLevels.map(l => l.px >= 500 ? 70 : 76));
    const totalW2 = w2.reduce((a, b) => a + b, 0) * u, xs2 = (W - totalW2) / 2, hh2 = 19 * u;
    const rackById = {}; for (const r of (p.Racks || [])) rackById[r.Id] = r;
    const rackOrder = {}; (p.Racks || []).forEach((r, i) => rackOrder[r.Id] = i);
    const cams = (p.Cameras || []).slice().sort((a, b) => ((rackOrder[a.RackId] ?? 999) - (rackOrder[b.RackId] ?? 999)) || String(a.Code).localeCompare(String(b.Code)));
    const fs2 = 6.9 * u, lh2 = fs2 * 1.24;
    const modelTxt = cam => `${cam.Model} — ${cam.Lens}`;
    ctx.font = F(6.9);
    const rHeights = cams.map(cam => Math.max(18.5 * u, Math.min(2, wrapLines(ctx, modelTxt(cam), w2[1] * u - 8 * u).length) * lh2 + 3.5 * u));
    ctx.fillStyle = 'rgb(30,41,59)'; ctx.fillRect(xs2, y, totalW2, hh2);
    ctx.fillStyle = '#fff'; ctx.font = FB(6.6); ctx.textAlign = 'right';
    { let cx = xs2; headers2.forEach((h, i) => { ctx.fillText(h, cx + w2[i] * u - 3 * u, y + hh2 / 2 + 0.4 * u, w2[i] * u - 6 * u); cx += w2[i] * u; }); }
    y += hh2;
    cams.forEach((cam, ri) => {
      const rh = rHeights[ri], fish = Coverage.isFisheye(cam), rack = rackById[cam.RackId];
      const cc = rack ? Geo.rgb(rack.Color, [46, 125, 50]) : Geo.rgb(cam.Color, [232, 89, 12]);
      ctx.fillStyle = ri % 2 === 0 ? '#fff' : 'rgb(248,250,252)'; ctx.fillRect(xs2, y, totalW2, rh);
      const hresTxt = cam.HRes > 0 ? faNum(cam.HRes, '0') : '≈ ' + faNum(Math.round(Coverage.horizontalPixels(cam) / 10) * 10, '0');
      const pxAtRange = Coverage.pxPerMeter(cam, Math.max(0.1, cam.RangeMeters));
      const achieved = showLevelsAll(levels, pxAtRange);
      const achTxt = fish ? '—' : (achieved ? achieved.name : 'کمتر از ' + levels[0].name);
      const cells = [cam.Code, modelTxt(cam), hresTxt, faNum(cam.Fov, '0.0'), faNum(cam.RangeMeters, '0.0'), achTxt];
      const cols = [cam.Enabled ? cc : muted, cam.Enabled ? null : muted, null, null, null, null];
      for (const lv of showLevels) {
        if (fish) { cells.push('—'); cols.push(muted); continue; }
        const d = Coverage.doriDistance(cam, lv.px), beyond = d > cam.RangeMeters + 1e-6;
        cells.push(faNum(d, '0.0') + (beyond ? '*' : '')); cols.push(beyond ? muted : null);
      }
      let cx = xs2;
      cells.forEach((txt, i) => {
        ctx.fillStyle = cols[i] || ink; ctx.font = i === 0 ? FB(7.4) : F(6.9); ctx.textAlign = 'right';
        if (i === 1) { const lines = wrapLines(ctx, txt, w2[i] * u - 8 * u).slice(0, 3); let ty = y + Math.max(1.5 * u, (rh - lines.length * lh2) / 2); lines.forEach(ln => { ctx.fillText(ln, cx + w2[i] * u - 4 * u, ty + lh2 / 2); ty += lh2; }); }
        else ctx.fillText(txt, cx + w2[i] * u - 4 * u, y + rh / 2 + 0.4 * u, w2[i] * u - 8 * u);
        cx += w2[i] * u;
      });
      ctx.strokeStyle = 'rgb(203,213,225)'; ctx.lineWidth = 0.6 * u; ctx.strokeRect(xs2, y, totalW2, rh);
      let gx = xs2; for (let i = 0; i < w2.length - 1; i++) { gx += w2[i] * u; ctx.beginPath(); ctx.moveTo(gx, y); ctx.lineTo(gx, y + rh); ctx.stroke(); }
      y += rh;
    });
    y += 7 * u;

    // ---- ۳) جدول سطوح استاندارد ----
    y = sectionTitle('۳) سطوح کیفیت تصویر ' + Standard.refName(st) + ' — سطوح رنگی، سطح موردنیاز یکی از نواحی هستند', y);
    const usedKeys = new Set((p.Zones || []).map(z => { const l = Standard.find(st, z.Level); return l ? l.key : ''; }));
    const lrows = levels.map(lv => ({ cells: [lv.name, faNum(lv.px, '0.0'), lv.nameFa, lv.use], colors: [null, null, null, null], bold: usedKeys.has(lv.key), tint: usedKeys.has(lv.key) ? okTint : null }));
    y = table(['سطح', 'px/m', 'نام فارسی', 'آنچه در این سطح قابل تشخیص است'], [92, 46, 100, 500], lrows, 16.5 * u, y);
    y += 7 * u;

    // ---- ۴) نتیجه و مبنا ----
    const notes = (p.StandardNotes && p.StandardNotes.length) ? p.StandardNotes : DEFAULT_STD_NOTES;
    const verdict = zoneReq > 0
      ? `نتیجهٔ کلی: ${faNum(zoneOk, '0')} از ${faNum(zoneReq, '0')} ناحیهٔ دارای سطح موردنیاز، در تمام نقاط نمونه با آن سطح منطبق است` + (zoneOk === zoneReq ? ' ✓' : ' ⚠')
      : 'برای هیچ ناحیه‌ای سطح کیفی تعیین نشده است؛ فقط پوشش مخروطی سنجیده شده است.';
    if (y + 60 * u > 0.948 * H) y = Math.max(y, 0.948 * H - 60 * u);
    ctx.strokeStyle = 'rgb(30,41,59)'; ctx.lineWidth = 1.3 * u; ctx.beginPath(); ctx.moveTo(x1, y); ctx.lineTo(x2, y); ctx.stroke(); y += 3 * u;
    ctx.fillStyle = zoneReq > 0 && zoneOk < zoneReq ? badCol : okCol; ctx.font = FB(7.6); ctx.textAlign = 'right';
    ctx.fillText(verdict, x2, y + 6 * u, colW); y += 13 * u;
    let fsN = 6.8 * u, nlh = fsN * 1.26; const limitB = 0.948 * H;
    for (let guard = 0; guard < 20; guard++) {
      ctx.font = F(fsN / u);
      const total = notes.reduce((s, n) => s + wrapLines(ctx, n, colW - 10 * u).length * nlh, 0);
      if (y + total <= limitB || fsN <= 4.2 * u) break;
      fsN *= 0.93; nlh = fsN * 1.26;
    }
    ctx.font = `${fsN}px ${FONT}`; ctx.textAlign = 'right';
    for (const n of notes) {
      const lines = wrapLines(ctx, n, colW - 10 * u);
      ctx.fillStyle = 'rgb(51,65,81)'; ctx.beginPath(); ctx.arc(x2 - 3.4 * u, y + nlh / 2, 1.3 * u, 0, Math.PI * 2); ctx.fill();
      ctx.fillStyle = 'rgb(30,41,59)';
      for (const ln of lines) { ctx.fillText(ln, x2 - 7 * u, y + nlh / 2, colW - 10 * u); y += nlh; }
      y += 1.5 * u;
    }
    drawWatermark(ctx, W, H);
    drawFooter(ctx, p, W, H, 4, 4);
  }

  /** بیشترین سطحی که در انتهای برد به آن می‌رسیم (۰٫۵٪ تلورانس گردکردن برد) */
  function showLevelsAll(levels, px) { let best = null; for (const l of levels) if (px >= l.px * 0.995 && (!best || l.px > best.px)) best = l; return best; }

  // ============ ساخت خروجی: PDF / PNG / JPG ============
  const A3W = 1190.55, A3H = 841.92;   // pt

  function makeCanvas(dpi) {
    const k = dpi / 72;
    const W = Math.round(A3W * k), H = Math.round(A3H * k);
    const cv = document.createElement('canvas'); cv.width = W; cv.height = H;
    const ctx = cv.getContext('2d'); ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
    return { cv, ctx, W, H };
  }

  function jpegBytes(canvas, quality) {
    const b64 = canvas.toDataURL('image/jpeg', quality).split(',')[1];
    const bin = atob(b64), out = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
    return out;
  }

  /** نویسندهٔ PDF: هر صفحه یک JPEG تمام‌صفحه */
  function buildPdf(jpegPages, wPt, hPt) {
    const enc = new TextEncoder();
    const chunks = []; let pos = 0;
    const put = (u8) => { chunks.push(u8); pos += u8.length; };
    const str = (s) => put(enc.encode(s));
    const offsets = {};
    str('%PDF-1.4\n%\xE2\xE3\xCF\xD3\n');
    const n = jpegPages.length, count = 3 + n * 3;
    const obj = (id, body) => { offsets[id] = pos; str(`${id} 0 obj\n` + body + '\nendobj\n'); };

    obj(1, '<< /Type /Catalog /Pages 2 0 R >>');
    let kids = ''; for (let i = 0; i < n; i++) kids += `${3 + i * 3} 0 R `;
    obj(2, `<< /Type /Pages /Kids [ ${kids}] /Count ${n} >>`);
    for (let i = 0; i < n; i++) {
      const pageId = 3 + i * 3, contId = pageId + 1, imgId = pageId + 2, jpg = jpegPages[i];
      // ابعاد JPEG از SOF
      let iw = 0, ih = 0;
      for (let p = 2; p + 9 < jpg.length;) {
        if (jpg[p] !== 0xFF) { p++; continue; }
        const m = jpg[p + 1]; if (m === 0xD8 || m === 0x01 || (m >= 0xD0 && m <= 0xD7)) { p += 2; continue; }
        const len = (jpg[p + 2] << 8) | jpg[p + 3];
        if (m >= 0xC0 && m <= 0xCF && m !== 0xC4 && m !== 0xC8 && m !== 0xCC) { ih = (jpg[p + 5] << 8) | jpg[p + 6]; iw = (jpg[p + 7] << 8) | jpg[p + 8]; break; }
        p += 2 + len;
      }
      obj(pageId, `<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${wPt.toFixed(2)} ${hPt.toFixed(2)}] /Resources << /XObject << /Im0 ${imgId} 0 R >> /ProcSet [/PDF /ImageC] >> /Contents ${contId} 0 R >>`);
      const content = `q ${wPt.toFixed(2)} 0 0 ${hPt.toFixed(2)} 0 0 cm /Im0 Do Q`;
      obj(contId, `<< /Length ${content.length} >>\nstream\n${content}\nendstream`);
      offsets[imgId] = pos; str(`${imgId} 0 obj\n<< /Type /XObject /Subtype /Image /Width ${iw} /Height ${ih} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length ${jpg.length} >>\nstream\n`);
      put(jpg); str('\nendstream\nendobj\n');
    }
    // اطلاعات سند: سازندهٔ خروجی به‌صورت ثابت CctvStudio است
    const infoId = count;
    obj(infoId, `<< /Producer (${BRAND} ${BRAND_VERSION}) /Creator (${BRAND}) /Title (${BRAND} - CCTV Layout Report) >>`);
    const totalObj = count + 1, xref = pos;
    str(`xref\n0 ${totalObj}\n0000000000 65535 f \n`);
    for (let id = 1; id < totalObj; id++) str(String(offsets[id]).padStart(10, '0') + ' 00000 n \n');
    str(`trailer\n<< /Size ${totalObj} /Root 1 0 R /Info ${infoId} 0 R >>\nstartxref\n${xref}\n%%EOF\n`);
    return new Blob(chunks, { type: 'application/pdf' });
  }

  /**
   * ساخت خروجی. opts: {format:'pdf'|'png'|'jpg', dpi, allPages, showDori, showBlind, showCables}
   * برمی‌گرداند: { files: [{name, blob}], canvases }
   */
  function buildExport(p, plan, sum, cov, opts) {
    const dpi = opts.dpi || 200;
    const base = (p.Name || 'پلان-جانمایی-دوربین').replace(/[\\/:*?"<>|]/g, '-').trim();
    const page1 = () => { const { cv, ctx, W, H } = makeCanvas(dpi); renderPage1(ctx, p, plan, cov, W, H, { showDori: !!opts.showDori, showBlind: !!opts.showBlind, showCables: opts.showCables !== false }); return cv; };
    const page2 = () => { const { cv, ctx, W, H } = makeCanvas(dpi); renderPage2(ctx, p, sum, cov, W, H); return cv; };
    const page3 = () => { const { cv, ctx, W, H } = makeCanvas(dpi); renderPage3(ctx, p, sum, cov, W, H); return cv; };
    const page4 = () => { const { cv, ctx, W, H } = makeCanvas(dpi); renderPage4(ctx, p, sum, cov, W, H); return cv; };

    if (opts.format === 'pdf') {
      const pages = opts.allPages ? [page1(), page2(), page3(), page4()] : [page1()];
      const blob = buildPdf(pages.map(c => jpegBytes(c, 0.92)), A3W, A3H);
      return { files: [{ name: `${base}-CCTV.pdf`, blob }], canvases: pages };
    }
    const builders = opts.allPages ? [[1, page1], [2, page2], [3, page3], [4, page4]] : [[1, page1]];
    const ext = opts.format === 'png' ? 'png' : 'jpg';
    const files = [], canvases = [];
    for (const [no, fn] of builders) {
      const cv = fn(); canvases.push(cv);
      const name = builders.length === 1 ? `${base}-CCTV.${ext}` : `${base}-CCTV-page${no}.${ext}`;
      const blob = ext === 'png' ? dataUrlToBlob(cv.toDataURL('image/png')) : dataUrlToBlob(cv.toDataURL('image/jpeg', 0.93));
      files.push({ name, blob });
    }
    return { files, canvases };
  }

  function dataUrlToBlob(dataUrl) {
    const [head, b64] = dataUrl.split(',');
    const mime = /:(.*?);/.exec(head)[1]; const bin = atob(b64), u8 = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) u8[i] = bin.charCodeAt(i);
    return new Blob([u8], { type: mime });
  }

  global.CctvRender = { drawPlan, renderPage1, renderPage2, renderPage3, renderPage4, buildExport, buildPdf, footerText, drawWatermark, BRAND, BRAND_VERSION, A3W, A3H };
})(window);
