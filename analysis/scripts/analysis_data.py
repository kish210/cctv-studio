# -*- coding: utf-8 -*-
"""دادهٔ تحلیل بازبینی سالن‌ها: پوشش «قبل» (چیدمان قدیمی روی نواحی واقعی) در برابر «بعد» (چیدمان نهایی ۱۸ دوربینه)
اجرا: python -I _work/analysis_data.py   →  _work/analysis/coverage.json
"""
import json, re, sys
sys.path.insert(0, "C:/Users/admin/Desktop/sky-kazemi/_work")
import halls_engine as E
import numpy as np

BASE = "C:/Users/admin/Desktop/sky-kazemi/"
BEFORE = BASE + "_work/halls/candidate.json"          # ۱۵ دوربین قدیمی + نواحی بازتعریف‌شدهٔ سالن‌ها
AFTER = BASE + "CctvStudio/sample/sample-project.json"
SELFTEST = BASE + "_work/selftest_pub/selftest.log"


def clusters(x, y, cell=0.35):
    """خوشه‌های نقاط کور: مؤلفه‌های پیوسته روی شبکهٔ ۰٫۳۵ متری"""
    mpp = 0.007055
    gx = np.floor(x / (cell / mpp)).astype(int); gy = np.floor(y / (cell / mpp)).astype(int)
    pts = list(zip(gx.tolist(), gy.tolist(), x.tolist(), y.tolist()))
    parent = {}

    def find(a):
        while parent.setdefault(a, a) != a:
            parent[a] = parent[parent[a]]; a = parent[a]
        return a

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[ra] = rb
    s = set((a, b) for a, b, _, _ in pts)
    for (a, b) in s:
        for da in (-1, 0, 1):
            for db in (-1, 0, 1):
                if (da or db) and (a + da, b + db) in s:
                    union((a, b), (a + da, b + db))
    groups = {}
    for a, b, px, py in pts:
        groups.setdefault(find((a, b)), []).append((px, py))
    out = []
    for g in groups.values():
        xs = [p[0] for p in g]; ys = [p[1] for p in g]
        out.append(dict(n=len(g), x0=round(min(xs)), y0=round(min(ys)), x1=round(max(xs)), y1=round(max(ys)),
                        cx=round(sum(xs) / len(xs)), cy=round(sum(ys) / len(ys))))
    out.sort(key=lambda c: -c["n"])
    return out


def evaluate(tag, path):
    p = json.load(open(path, encoding="utf-8"))
    o = E.evaluate(p)
    zs = {}
    for z in p["Zones"]:
        r = o[z["Id"]]
        n = r["n"]; cov = r["cov"]; meets = r["meets"]
        zs[z["Id"]] = dict(name=z["Name"], level=z["Level"], req=r["req"], n=n, cone=round(100 * cov / n, 2),
                           meets=round(100 * meets / n, 2), worst=round(r["worst"], 1), blind=n - cov, weak=cov - meets,
                           area=round(n * 0.01, 1), clusters=clusters(r["blind_x"], r["blind_y"]))
        print(tag, z["Id"], zs[z["Id"]]["name"], "n=%d cone=%.2f meets=%.2f worst=%.1f blind=%d weak=%d" % (n, 100 * cov / n, 100 * meets / n, r["worst"], n - cov, cov - meets))
        for c in zs[z["Id"]]["clusters"][:6]:
            print("      blind cluster n=%d bbox=(%d,%d)-(%d,%d) c=(%d,%d)" % (c["n"], c["x0"], c["y0"], c["x1"], c["y1"], c["cx"], c["cy"]))
    # آمار هر دوربین: تعداد نمونه‌های پوشش‌داده‌شده و تعداد نمونه‌هایی که همین دوربین «بهترین» تراکم را دارد
    cams = {c["Code"]: dict(cover=0, best=0) for c in p["Cameras"]}
    for z in p["Zones"]:
        r = o[z["Id"]]; codes = list(r["who"].keys())
        M = np.stack([r["who"][k] for k in codes])
        am = M.argmax(axis=0)
        for i, k in enumerate(codes):
            cams[k]["cover"] += int((M[i] > 0).sum())
            cams[k]["best"] += int(((am == i) & (M[i] > 0)).sum())
    camlist = [dict(code=c["Code"], name=c["Name"], purpose=c.get("Purpose", ""), brand=c.get("Brand", ""), model=c["Model"], kind=c.get("Kind", ""),
                    lens=c.get("Lens", ""), x=round(c["X"], 1), y=round(c["Y"], 1), angle=c["Angle"], fov=c["Fov"], range=c["RangeMeters"],
                    hres=c["HRes"], poe=c.get("PoeWatts", 0), bitrate=c.get("BitrateMbps", 0), rack=c["RackId"], mp=c.get("Megapixels", 0)) for c in p["Cameras"]]
    return dict(zones=zs, cams=cams, camlist=camlist, walls=len(p["Walls"]), obstacles=len(p.get("Obstacles", [])))


def selftest_parse():
    out = dict(racks={}, cables={}, obstacle="", total="")
    txt = open(SELFTEST, encoding="utf-8").read()
    for m in re.finditer(r"rack (R\d): cams=(\d+) poe=([\d.]+)/(\d+) ports=(\d+)/(\d+) cableSum=(\d+) cableMax=(\d+) storage=([\d.]+)/(\d+) warnings=(\d+)", txt):
        out["racks"][m.group(1)] = dict(cams=int(m.group(2)), poe=float(m.group(3)), budget=float(m.group(4)), ports=int(m.group(5)), poePorts=int(m.group(6)),
                                        cableSum=float(m.group(7)), cableMax=float(m.group(8)), storage=float(m.group(9)), storageTb=float(m.group(10)), warnings=int(m.group(11)))
    for m in re.finditer(r"cam ([HD]-\d+): cable=([\d.]+) m", txt):
        out["cables"][m.group(1)] = float(m.group(2))
    m = re.search(r"obstacle test: (.*)", txt)
    if m:
        out["obstacle"] = m.group(1).strip()
    m = re.search(r"TOTAL cone ([\d.]+)% meets ([\d.]+)%", txt)
    if m:
        out["total"] = (float(m.group(1)), float(m.group(2)))
    return out


def main():
    res = dict(meta=dict(before="چیدمان قدیمی (۱۵ دوربین، زاویه‌های قبلی) روی نواحی بازتعریف‌شدهٔ سالن‌ها", after="چیدمان نهایی ۱۸ دوربینه (پروژهٔ نمونه)", step_m=0.1),
               before=evaluate("before", BEFORE), after=evaluate("after", AFTER), selftest=selftest_parse())
    # دوربین‌های تغییرکرده/جدید
    b = {c["code"]: c for c in res["before"]["camlist"]}
    changes = []
    for c in res["after"]["camlist"]:
        o = b.get(c["code"])
        if o is None:
            changes.append(dict(code=c["code"], kind="new")); continue
        d = {}
        for k in ("x", "y", "angle", "fov", "range"):
            if o.get(k) is None or abs(o[k] - c[k]) > 1e-6:
                d[k] = [o.get(k), c.get(k)]
        for k in ("model", "rack"):
            if o.get(k) != c.get(k):
                d[k] = [o.get(k), c.get(k)]
        if d:
            changes.append(dict(code=c["code"], kind="changed", diff=d))
    res["changes"] = changes
    json.dump(res, open(BASE + "_work/analysis/coverage.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("changes:", changes)
    print("selftest:", json.dumps(res["selftest"], ensure_ascii=False))
    print("saved")


if __name__ == "__main__":
    main()
