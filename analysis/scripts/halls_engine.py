# Fast numpy port of CoverageEngine.ComputeZones + Covers (CctvStudio/Services/CoverageEngine.cs)
# Used only for design search; final numbers are verified with the real exe (--covmap).
import json, math
import numpy as np

D2R = math.pi / 180.0


def obstacle_corners(o, mpp):
    hw = max(0.01, o["Width"]) / mpp / 2.0
    hd = max(0.01, o["Depth"]) / mpp / 2.0
    a = o["Angle"] * D2R
    c, s = math.cos(a), math.sin(a)
    loc = [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]
    return [(o["X"] + lx * c - ly * s, o["Y"] + lx * s + ly * c) for lx, ly in loc]


def blocker_segments(p):
    segs = [(w["X1"], w["Y1"], w["X2"], w["Y2"]) for w in p["Walls"]]
    mpp = p["MetersPerPixel"]
    for o in p["Obstacles"]:
        cs = obstacle_corners(o, mpp)
        for i in range(4):
            a, b = cs[i], cs[(i + 1) % 4]
            segs.append((a[0], a[1], b[0], b[1]))
    return np.array(segs, np.float64)


def pip(x, y, poly):
    inside = np.zeros(x.shape, bool)
    n = len(poly)
    for i in range(n):
        xi, yi = poly[i]
        xj, yj = poly[i - 1]
        if yi == yj:
            continue
        cond = ((yi > y) != (yj > y)) & (x < (xj - xi) * (y - yi) / (yj - yi) + xi)
        inside ^= cond
    return inside


def zone_samples(z, mpp, stepM):
    pts = [(q["X"], q["Y"]) for q in z["Points"]]
    xs = [q[0] for q in pts]; ys = [q[1] for q in pts]
    minX, maxX, minY, maxY = min(xs), max(xs), min(ys), max(ys)
    step = stepM / mpp
    est = ((maxX - minX) / step + 1) * ((maxY - minY) / step + 1)
    if est > 400000:
        step *= math.sqrt(est / 400000)
    sx = []; sy = []
    y = minY + step * 0.5
    while y <= maxY:
        x = minX + step * 0.5
        while x <= maxX:
            sx.append(x); sy.append(y)
            x += step
        y += step
    x = np.array(sx); y = np.array(sy)
    m = pip(x, y, pts)
    return x[m], y[m]


def build_samples(p):
    mpp = p["MetersPerPixel"]
    stepM = min(max(p["Settings"]["SampleSpacingMeters"], 0.02), 2.0)
    out = {}
    for z in p["Zones"]:
        out[z["Id"]] = zone_samples(z, mpp, stepM)
    return out


def cam_covers(c, x, y, mpp, segs):
    # vectorised Covers() for one camera over sample arrays
    if not c.get("Enabled", True):
        return np.zeros(x.shape, bool), np.zeros(x.shape)
    rOut = max(0.1, c["RangeMeters"])
    dx = x - c["X"]; dy = y - c["Y"]
    dpx = np.hypot(dx, dy)
    dM = dpx * mpp
    ok = (dpx > 1e-9) & (dM <= rOut)
    ang = np.degrees(np.arctan2(dy, dx))
    diff = (ang - c["Angle"]) % 360.0
    diff = np.where(diff > 180, diff - 360, diff)
    ok &= np.abs(diff) <= c["Fov"] / 2.0 + 1e-6
    idx = np.nonzero(ok)[0]
    if len(idx):
        ddx = dx[idx]; ddy = dy[idx]
        blocked = np.zeros(len(idx), bool)
        for (ax, ay, bx, by) in segs:
            sx = bx - ax; sy = by - ay
            den = ddx * sy - ddy * sx
            good = np.abs(den) >= 1e-12
            qx = ax - c["X"]; qy = ay - c["Y"]
            with np.errstate(divide="ignore", invalid="ignore"):
                t = (qx * sy - qy * sx) / den
                u = (qx * ddy - qy * ddx) / den
            hit = good & (t > 1e-9) & (u >= 0) & (u <= 1) & (t < 1.0)
            blocked |= hit
            if blocked.all():
                break
        ok[idx[blocked]] = False
    px = np.zeros(x.shape)
    half = math.radians(min(max(c["Fov"], 1), 179)) / 2.0
    with np.errstate(divide="ignore"):
        px = c["HRes"] / (2.0 * dM * math.tan(half))
    px[~ok] = 0.0
    return ok, px


REQ = {"overview": 20, "outline": 40, "discern": 80, "perceive": 125, "characterise": 250, "validate": 500, "scrutinise": 1500}


def evaluate(p, samples=None, detail=False):
    mpp = p["MetersPerPixel"]
    segs = blocker_segments(p)
    if samples is None:
        samples = build_samples(p)
    cams = [c for c in p["Cameras"] if c.get("Enabled", True)]
    allx = np.concatenate([samples[z["Id"]][0] for z in p["Zones"]])
    ally = np.concatenate([samples[z["Id"]][1] for z in p["Zones"]])
    pxm = {}
    for c in cams:
        ok, px = cam_covers(c, allx, ally, mpp, segs)
        pxm[c["Code"]] = px
    # per-zone using index slices
    off = 0
    out = {}
    for z in p["Zones"]:
        x, y = samples[z["Id"]]
        n = len(x)
        sl = slice(off, off + n); off += n
        req = REQ[z["Level"]]
        best = np.zeros(n)
        who = {}
        for c in cams:
            px = pxm[c["Code"]][sl]
            best = np.maximum(best, px)
            who[c["Code"]] = px
        cov = best > 0
        meets = best >= req
        blind = ~cov
        out[z["Id"]] = dict(n=n, cov=int(cov.sum()), meets=int(meets.sum()), worst=float(best[cov].min()) if cov.any() else 0.0,
                            blind_x=x[blind], blind_y=y[blind], x=x, y=y, best=best, who=who, req=req, name=z["Name"])
    return out


def report(out, detail=False):
    for zid, r in out.items():
        print(f"{zid} {r['name']}: n={r['n']} cone={100*r['cov']/r['n']:.1f}% meets={100*r['meets']/r['n']:.1f}% worst={r['worst']:.1f}px blind={r['n']-r['cov']}")
    if detail:
        for zid, r in out.items():
            b = r["n"] - r["cov"]
            if b:
                bx, by = r["blind_x"], r["blind_y"]
                print(f"  {zid}: blind bbox=({bx.min():.0f},{by.min():.0f})-({bx.max():.0f},{by.max():.0f}) center=({bx.mean():.0f},{by.mean():.0f})")
