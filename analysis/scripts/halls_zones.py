# Build the three restaurant-hall zone polygons from the traced wall faces.
# Polygon vertices follow the traced wall centre-lines; the raster is eroded by
# ERO px so every edge sits inside the hall face, obstacles are subtracted
# (dilated) so no sample falls inside a counter/column footprint.
import json, sys, math
import numpy as np, cv2

ROOT = "C:/Users/admin/Desktop/sky-kazemi"
P = json.load(open(ROOT + "/CctvStudio/sample/sample-project.json", encoding="utf-8"))
W, H = int(P["PlanWidth"]), int(P["PlanHeight"])
MPP = P["MetersPerPixel"]
ERO = 4
OBS_DIL = 5

HALL1 = [
    (2367, 403), (3175, 403), (3175, 1079), (3426.7, 1079), (3543.4, 1294.8),
    (3383.2, 1381.9), (3343.8, 1309.1), (3299.9, 1329.8), (3216, 1330),
    (3214, 1330), (3214, 1336.5), (2462, 1336.5), (2372, 1339), (2372, 1299),
    (2331, 1298), (2328, 1298), (2328, 989), (2367, 989),
]
HALL2 = [
    (3545.7, 1295.3), (4167.6, 961.4), (4175.2, 963.9), (4275.8, 1150.1),
    (4276.5, 1150.9), (4466.5, 1048.1), (4466.5, 1580.5), (4207.3, 1720.6),
    # SE chamfer: follow the inner wall faces W092/W160/W153 (the thick chamfer wall band
    # W096..W178 is not floor; the old outer vertices pulled 3 wall samples into the zone)
    (4190, 1720), (4214, 1765), (4217, 1775), (4228, 1774), (4284.8, 1840.6),
    (3690, 2167), (3683, 2159), (3676, 2151),
    (3276, 1434), (3383.2, 1381.9),
]
HALLM = [
    (2323, 1341), (3213, 1341), (3216.6, 1344.7), (3270.4, 1444.3), (3276, 1434),
    (3676, 2151), (3764.1, 2308.9), (2847.0, 2795.6), (2846.6, 2662),
    (2551.4, 2116), (2525.8, 2106.7), (2421.2, 2163.3), (2401, 2170.4),
    (2293, 1970.6), (2320, 1953.1), (2300, 1915), (2300, 1875), (2300, 1792),
    (2300, 1593), (2243, 1593), (2222, 1596), (2224, 1403), (2226, 1403),
    (2302, 1403), (2302, 1384), (2321, 1384), (2323, 1382),
]

def fill(pts):
    m = np.zeros((H, W), np.uint8)
    cv2.fillPoly(m, [np.round(np.array(pts, np.float64) * 16).astype(np.int32)], 255, shift=4)
    return m

def obst_mask():
    m = np.zeros((H, W), np.uint8)
    for o in P["Obstacles"]:
        w, d = o["Width"] / MPP, o["Depth"] / MPP
        a = math.radians(o["Angle"])
        ux, uy = math.cos(a), math.sin(a)
        vx, vy = -uy, ux
        cx, cy = o["X"], o["Y"]
        q = [(cx + sx * ux * w / 2 + sy * vx * d / 2, cy + sx * uy * w / 2 + sy * vy * d / 2)
             for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        cv2.fillPoly(m, [np.round(np.array(q, np.float64) * 16).astype(np.int32)], 255, shift=4)
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * OBS_DIL + 1, 2 * OBS_DIL + 1))
    return cv2.dilate(m, k)

def shoelace(pts):
    s = 0.0
    for i in range(len(pts)):
        x1, y1 = pts[i]; x2, y2 = pts[(i + 1) % len(pts)]
        s += x1 * y2 - x2 * y1
    return abs(s) / 2.0 * MPP * MPP

OM = obst_mask()
ke = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * ERO + 1, 2 * ERO + 1))
out = {}
for key, name, col, pts in (("zone1", "سالن ۱", "#14b8a6", HALL1),
                            ("zone3", "سالن ۲", "#f59e0b", HALL2),
                            ("zone4", "سالن وسط", "#22c55e", HALLM)):
    m = fill(pts)
    raw_area = int((m > 0).sum()) * MPP * MPP
    if ERO: m = cv2.erode(m, ke)
    m[OM > 0] = 0
    cs, hier = cv2.findContours(m, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
    ext = [c for i, c in enumerate(cs) if hier[0][i][3] < 0]
    holes = [c for i, c in enumerate(cs) if hier[0][i][3] >= 0 and cv2.contourArea(c) > 20]
    ext.sort(key=cv2.contourArea, reverse=True)
    c = ext[0]
    ap = cv2.approxPolyDP(c, 1.2, True).reshape(-1, 2).astype(float)
    # pixel centres -> plan coords (use pixel centre +0.5)
    pts_out = [(round(float(x) + 0.5, 1), round(float(y) + 0.5, 1)) for x, y in ap]
    area_px = cv2.contourArea(c) * MPP * MPP
    area_poly = shoelace(pts_out)
    print(f"{key} {name}: raw={raw_area:.2f} m2  after={area_px:.2f} m2  poly={area_poly:.2f} m2  "
          f"verts={len(pts_out)}  ext_contours={len(ext)}  holes>20px={len(holes)}  bbox={cv2.boundingRect(c)}")
    if len(holes):
        for hc in holes: print("   HOLE", cv2.boundingRect(hc), cv2.contourArea(hc))
    out[key] = {"name": name, "color": col, "points": pts_out, "area": round(area_poly, 2)}
    print("   ", pts_out)

json.dump(out, open(ROOT + "/_work/halls/zones.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)

# overlay render
import base64, io
from PIL import Image, ImageDraw, ImageFont
img = Image.open(io.BytesIO(base64.b64decode(P["PlanImageBase64"]))).convert("RGB")
x0, y0, x1, y1, sc = 2150, 360, 4560, 2900, 0.42
base = img.crop((x0, y0, x1, y1)).resize((int((x1 - x0) * sc), int((y1 - y0) * sc)), Image.LANCZOS)
ov = Image.new("RGBA", base.size, (0, 0, 0, 0))
d = ImageDraw.Draw(ov)
for k, z in out.items():
    col = tuple(int(z["color"][i:i + 2], 16) for i in (1, 3, 5))
    poly = [((x - x0) * sc, (y - y0) * sc) for x, y in z["points"]]
    d.polygon(poly, fill=col + (70,), outline=col + (255,))
    d.line(poly + [poly[0]], fill=col + (255,), width=2)
for o in P["Obstacles"]:
    d.ellipse([(o["X"] - x0) * sc - 4, (o["Y"] - y0) * sc - 4, (o["X"] - x0) * sc + 4, (o["Y"] - y0) * sc + 4], outline=(255, 0, 0, 255))
res = Image.alpha_composite(base.convert("RGBA"), ov).convert("RGB")
res.save(ROOT + "/_work/halls/newzones.png")
print("saved", res.size)
