# -*- coding: utf-8 -*-
"""ساخت گزارش تحلیل بازبینی سالن‌ها: Markdown + HTML خودبسنده + PDF (چاپ کروم headless)
اجرا: python -I _work/analysis_report.py
ورودی: _work/analysis/coverage.json (خروجی _work/analysis_data.py)، sample-project.json، analysis/maps/*.png
"""
import base64, html, io, json, os, shutil, subprocess, sys

BASE = "C:/Users/admin/Desktop/sky-kazemi/"
OUT = BASE + "analysis/"
MD_NAME = "تحلیل-بازبینی-سالن‌ها.md"
HTML_SRC = BASE + "_work/analysis/report.html"
PDF_TMP = BASE + "_work/analysis/report.pdf"
PDF_NAME = "تحلیل-بازبینی-سالن‌ها.pdf"
CHROME = r"C:/Program Files/Google/Chrome/Application/chrome.exe"
VERSION = "1.1.0"
DATE_FA = "۵ دی ۱۴۰۵ (۲۶ دسامبر ۲۰۲۶)"

D = json.load(open(BASE + "_work/analysis/coverage.json", encoding="utf-8"))
P = json.load(open(BASE + "CctvStudio/sample/sample-project.json", encoding="utf-8"))
B, A, ST = D["before"], D["after"], D["selftest"]
CABLES = ST["cables"]
RACKS = ST["racks"]
PROJ_RACKS = {r["Id"]: r for r in P["Racks"]}

FA_D = str.maketrans("0123456789.", "۰۱۲۳۴۵۶۷۸۹٫")

# مساحت چندضلعی ناحیه‌ها همان‌طور که موتور C# و --selftest گزارش می‌دهد (m²)
AREA_AFTER = {"zone0": 13.0, "zone1": 41.4, "zone2": 3.8, "zone5": 0.9, "zone3": 38.6, "zone4": 66.7}


def fa(x, dec=None):
    """عدد به ارقام فارسی؛ ممیز «٫»؛ صفرهای انتهایی اضافه حذف می‌شوند"""
    if isinstance(x, float):
        if dec is None:
            s = ("%.1f" % x) if abs(x - round(x)) > 1e-9 else str(int(round(x)))
        else:
            s = ("%." + str(dec) + "f") % x
            if dec >= 2 and "." in s:
                s = s.rstrip("0")
                if s.endswith("."):
                    s += "0"
    else:
        s = str(x)
    return s.translate(FA_D)


def pc(x):
    return fa(float(x), 2) + "٪"


# ---------- تصاویر ----------
IMGDIR = BASE + "_work/analysis/img/"
if os.path.isdir(IMGDIR):
    shutil.rmtree(IMGDIR)
os.makedirs(IMGDIR, exist_ok=True)


def prep_img(src, maxw=1000, name=None):
    """تبدیل به JPEG کم‌حجم برای HTML/PDF؛ در صورت نبود PIL همان فایل اصلی استفاده می‌شود"""
    name = name or os.path.basename(src)
    try:
        from PIL import Image
        im = Image.open(src).convert("RGB")
        if im.width > maxw:
            im = im.resize((maxw, round(im.height * maxw / im.width)), Image.LANCZOS)
        dst = IMGDIR + os.path.splitext(name)[0] + ".jpg"
        im.save(dst, "JPEG", quality=88, optimize=True)
        return dst
    except Exception as e:  # noqa
        print("  (PIL unavailable for %s: %s)" % (src, e))
        return src


def data_uri(path):
    ext = os.path.splitext(path)[1].lower()
    mime = "image/jpeg" if ext in (".jpg", ".jpeg") else "image/png"
    return "data:%s;base64,%s" % (mime, base64.b64encode(open(path, "rb").read()).decode("ascii"))


ZORDER = ["zone0", "zone1", "zone2", "zone5", "zone3", "zone4"]
LEVEL_FA = {"perceive": "Perceive", "characterise": "Characterise", "validate": "Validate", "scrutinise": "Scrutinise",
            "discern": "Discern", "outline": "Outline", "overview": "Overview"}

# ---------- داده جدول‌ها (مشترک برای MD و HTML) ----------
zones_tbl_head = ["ناحیه", "سطح هدف (حد تراکم)", "مساحت", "نمونه‌ها",
                  "قبل: پوشش مخروط", "قبل: انطباق سطح", "قبل: کمینه px/m", "قبل: کور",
                  "بعد: پوشش مخروط", "بعد: انطباق سطح", "بعد: کمینه px/m", "بعد: کور"]
zones_rows = []
for zid in ZORDER:
    b = B["zones"][zid]; a = A["zones"][zid]
    zones_rows.append([a["name"], "%s (%s)" % (LEVEL_FA[a["level"]], fa(a["req"])), fa(AREA_AFTER[zid], 1) + " m²", fa(a["n"]),
                       pc(b["cone"]), pc(b["meets"]), fa(b["worst"], 1), fa(b["blind"]),
                       pc(a["cone"]), pc(a["meets"]), fa(a["worst"], 1), fa(a["blind"])])
_nb = sum(B["zones"][z]["n"] for z in ZORDER); _na = sum(A["zones"][z]["n"] for z in ZORDER)
_wb = sum(B["zones"][z]["cone"] * B["zones"][z]["n"] for z in ZORDER) / _nb
_mb = sum(B["zones"][z]["meets"] * B["zones"][z]["n"] for z in ZORDER) / _nb
_wa = sum(A["zones"][z]["cone"] * A["zones"][z]["n"] for z in ZORDER) / _na
_ma = sum(A["zones"][z]["meets"] * A["zones"][z]["n"] for z in ZORDER) / _na
zones_rows.append(["جمع کل", "—", "—", fa(_na), pc(_wb), pc(_mb), "—", fa(sum(B["zones"][z]["blind"] for z in ZORDER)),
                   pc(_wa), pc(_ma), "—", fa(sum(A["zones"][z]["blind"] for z in ZORDER))])

zone_area_rows = [
    ["سالن ۱", "۳۳٫۰ m²", "۴۱٫۴ m²", "۳۳۱۵ → ۴۰۹۶", "گسترش ناحیه تا مرز داخلی دیوارها (کف واقعی سالن)"],
    ["سالن ۲", "۱۹٫۹ m²", "۳۸٫۶ m²", "۱۹۸۶ → ۳۸۵۰", "گسترش تا کف واقعی + حذف نوار دیوار زاویه‌دار گوشهٔ جنوب‌شرقی (W092/W160/W153) از ناحیه"],
    ["سالن وسط", "۵۵٫۰ m²", "۶۶٫۷ m²", "۵۵۰۴ → ۶۶۶۳", "گسترش تا کف واقعی؛ فرورفتگی درب ورودی سمت آسانسور (ضلع غربی) داخل ناحیه"],
]

clusters_rows = []
CL_DESC = {
    ("zone1", 0): "نشیمن گوشهٔ شمال‌شرقی زیر کانتر بار — در دید هیچ دوربینی نبود ← افزودن H-08",
    ("zone3", 0): "راهرو و تقاطع غربی سالن ۲، پشت ستون ۱ تا شمال کانتر جزیره‌ای (سایهٔ ستون OB02) ← D-09 و جابه‌جایی D-08",
    ("zone3", 1): "جنوب ستون ۱، جلوی کانتر جزیره‌ای ← جابه‌جایی D-08 به راهروی غربی",
    ("zone3", 2): "نوک گوشهٔ شمال‌شرقی کنار دیوار زاویه‌دار ← اصلاح زاویهٔ D-02 به ۷۰°",
    ("zone4", 0): "گوشهٔ فرورفتگی درب ورودی سمت آسانسور ← نصب H-09 داخل همین فرورفتگی",
    ("zone4", 1): "برآمدگی جنوبی سالن وسط ← اصلاح زاویهٔ H-05 به ۵۲°",
}
for zid in ("zone1", "zone3", "zone4"):
    for i, c in enumerate(B["zones"][zid]["clusters"]):
        clusters_rows.append([B["zones"][zid]["name"], fa(c["n"]), "(%s، %s) تا (%s، %s)" % (fa(c["x0"]), fa(c["y0"]), fa(c["x1"]), fa(c["y1"])), CL_DESC.get((zid, i), "—")])

cams_after = {c["code"]: c for c in A["camlist"]}


def newcam_row(code, xy, ang, rack, cable, goal):
    c = cams_after[code]
    model = "%s %s — %s MP، FOV %s°، برد %s m" % (c["brand"], c["model"], fa(c["mp"]), fa(c["fov"], 1), fa(c["range"], 1))
    return [code, "دوربین جدید", model, xy, ang, rack, fa(cable, 1), goal]


change_rows = [
    ["H-05", "اصلاح زاویه", "هایک‌ویژن DS-2CD1347G3-LIU — ۴MP، ۲٫۸ mm، FOV ۹۵٫۷°", "(%s، %s)" % (fa(2482), fa(1372)), "۴۵° ← ۵۲°", "R1", fa(CABLES["H-05"], 1), "پوشش ۴ نمونهٔ کور برآمدگی جنوبی سالن وسط و بازتوزیع بهتر پوشش"],
    newcam_row("H-08", "(%s، %s)" % (fa(3200), fa(1310)), "۳۲۵°", "R1", CABLES["H-08"], "دهانهٔ نشیمن گوشهٔ شمال‌شرقی سالن ۱ (زیر کانتر بار)؛ ۴۷۸ نمونه پوشش، ۳۳۴ نمونه بهترین"),
    newcam_row("H-09", "(%s، %s)" % (fa(2228), fa(1586)), "۳۱۶°", "R1", CABLES["H-09"], "داخل فرورفتگی درب ورودی سمت آسانسور (غرب سالن وسط)؛ کنترل ورودی/خروجی؛ ۱۵۵۹ نمونه پوشش، ۴۸۰ نمونه بهترین"),
    ["D-02", "اصلاح زاویه", "داهوا IPC-HDBW3849R-ZAS-IL — ۸MP موتورایز، FOV ۱۰۰°", "(%s، %s)" % (fa(4188), fa(1048)), "۶۲° ← ۷۰°", "R2", fa(CABLES["D-02"], 1), "گوشهٔ شمال‌شرقی سالن ۲ و طاقچهٔ V"],
    ["D-03", "اصلاح زاویه", "داهوا IPC-HDBW3849R-ZAS-IL — ۸MP موتورایز، FOV ۱۰۰°", "(%s، %s)" % (fa(4430), fa(1540)), "۲۲۲° ← ۲۲۴°", "R2", fa(CABLES["D-03"], 1), "ضلع شرقی سالن ۲"],
    ["D-08", "جابه‌جایی و چرخش", "داهوا IPC-HDBW3849R-ZAS-IL — ۸MP موتورایز، FOV ۱۰۰°", "(%s، %s) ← (%s، %s)" % (fa(3500), fa(1620), fa(3594), fa(1716)), "۷۰° ← ۸۵°", "R2", fa(CABLES["D-08"], 1), "راهروی غربی بین ستون ۱ و کانتر جزیره‌ای؛ ۵۰۰ نمونه پوشش و هر ۵۰۰ نمونه «بهترین» دوربین"],
    newcam_row("D-09", "(%s، %s)" % (fa(3390), fa(1430)), "۶۶°", "R2", CABLES["D-09"], "گوشهٔ شمال‌غربی سالن ۲، بالای درگاه ورودی از سالن ۱؛ پوشش راهروی غربی و پشت ستون ۱؛ ۱۱۱۹ نمونه پوشش، ۵۷۹ نمونه بهترین"),
]

cam_rows = []
for c in A["camlist"]:
    k = c["code"]
    st = A["cams"][k]
    cam_rows.append([k, c["name"], "%s %s" % (c["brand"], c["model"]), "(%s، %s)" % (fa(int(round(c["x"]))), fa(int(round(c["y"])))), fa(c["angle"]) + "°",
                     fa(c["fov"], 1) + "°", fa(c["range"], 1) + " m", fa(c["hres"]), fa(c["poe"], 1), c["rack"].replace("rack", "R"), fa(CABLES[k], 1), fa(st["cover"]), fa(st["best"])])

rack_rows = []
for rid in ("rack1", "rack2"):
    r = PROJ_RACKS[rid]
    s = RACKS[r["Name"]]
    util = 100.0 * s["poe"] / s["budget"]
    rack_rows.append([r["Name"], r["Location"], r["NvrModel"], fa(s["cams"]) + " از " + fa(r["NvrChannels"]),
                      "%s از %s (%s٪)" % (fa(s["poe"], 1), fa(s["budget"]), fa(util, 1)),
                      "%s (%s پورت؛ %s پورت مصرفی)" % (r["SwitchModel"], fa(r["SwitchPoePorts"]), fa(s["ports"])),
                      fa(s["cableSum"]), fa(s["cableMax"]), "%s از %s" % (fa(s["storage"], 1), fa(s["storageTb"])), fa(s["warnings"])])

# ---------- HTML ----------
def esc(s):
    return html.escape(str(s), quote=False)


def table(head, rows, cls="", ltr_cols=(), right_cols=(), foot=False):
    """جدول RTL؛ ltr_cols: وسط‌چین چپ‌به‌راست؛ right_cols: راست‌چین"""
    h = ['<table class="%s">' % cls, "<thead><tr>"]
    for i, c in enumerate(head):
        cl = "ltr" if i in ltr_cols else ("r" if i in right_cols else "")
        h.append('<th class="%s">%s</th>' % (cl, esc(c)))
    h.append("</tr></thead><tbody>")
    for ri, r in enumerate(rows):
        isfoot = foot and ri == len(rows) - 1
        h.append('<tr class="%s">' % ("total" if isfoot else ""))
        for i, c in enumerate(r):
            cl = "ltr" if i in ltr_cols else ("r" if i in right_cols else "")
            h.append('<td class="%s">%s</td>' % (cl, esc(c)))
        h.append("</tr>")
    h.append("</tbody></table>")
    return "".join(h)


def md_table(head, rows):
    def cell(c):
        return str(c).replace("|", "\\|")
    out = ["| " + " | ".join(cell(c) for c in head) + " |", "|" + "|".join(["---"] * len(head)) + "|"]
    for r in rows:
        out.append("| " + " | ".join(cell(c) for c in r) + " |")
    return "\n".join(out)


# تصاویر: (نام قبل، نام بعد، زیرنویس قبل، زیرنویس بعد، متن شکل)
PAIRS = [
    ("before-overview.png", "after-overview.png",
     "قبل — چیدمان ۱۵ دوربینه روی نواحی واقعی: نقاط قرمز = کور (سالن ۱، سالن ۲، سالن وسط)",
     "بعد — چیدمان ۱۸ دوربینه: همهٔ نقاط سبز (۱۰۰٪ پوشش و انطباق)",
     "شکل ۱ و ۲ — نمای کلی پوشش سالن‌های اصلی: قبل (جمع کل ۹۸٫۲۷٪) و بعد (جمع کل ۱۰۰٪)."),
    ("before-entrance.png", "after-entrance.png",
     "قبل — فرورفتگی ورودی سمت آسانسور: ۱۰ نمونهٔ قرمز کور در گوشهٔ فرورفتگی",
     "بعد — نصب H-09 در گوشهٔ فرورفتگی: همهٔ نمونه‌ها سبز",
     "شکل ۳ و ۴ — ورودی علامت‌گذاری‌شده با رنگ قرمز: فرورفتگی درب آسانسور در ضلع غربی سالن وسط. این فرورفتگی بخشی از ناحیهٔ «سالن وسط» است و H-09 داخل آن نصب شده است."),
    ("before-hall2.png", "after-hall2.png",
     "قبل — سالن ۲: نوار قرمز راهروی غربی/تقاطع پشت ستون ۱، سایهٔ ستون و نوک گوشهٔ شمال‌شرقی",
     "بعد — سالن ۲: D-09 در گوشهٔ شمال‌غربی و D-08 در راهروی غربی؛ همه‌جا سبز",
     "شکل ۵ و ۶ — سالن ۲: ۲۰۸ نمونهٔ کور (۹۴٫۶۰٪) در چیدمان قبلی، ۰ نمونه در چیدمان جدید (۱۰۰٪، کمینه ۱۹۹٫۵ px/m)."),
    ("before-hall1-ne.png", "after-hall1-ne.png",
     "قبل — سالن ۱: ۶۲ نمونهٔ قرمز کور در نشیمن گوشهٔ شمال‌شرقی زیر کانتر بار (دوربین H-08 وجود نداشت)",
     "بعد — همان محدوده با H-08 (هایک‌ویژن ۲۳۸۷ ۲٫۸ mm): همهٔ نمونه‌ها سبز",
     "شکل ۷ و ۸ — سالن ۱: گوشهٔ شمال‌شرقی؛ افزودن H-08 پوشش را از ۹۸٫۴۹٪ به ۱۰۰٪ رساند."),
    ("before-hall-mid-south.png", "after-hall-mid-south.png",
     "قبل — برآمدگی جنوبی سالن وسط: ۴ نمونهٔ قرمز کور در نوک برآمدگی",
     "بعد — با زاویهٔ جدید H-05 (۵۲°): برآمدگی کامل پوشش داده می‌شود",
     "شکل ۹ و ۱۰ — برآمدگی جنوبی سالن وسط؛ اصلاح زاویهٔ H-05 از ۴۵° به ۵۲° این ۴ نمونه را پوشش داد."),
]
figs = []
for rb, ra, cb, ca, note in PAIRS:
    figs.append((prep_img(OUT + "maps/" + rb, 900), prep_img(OUT + "maps/" + ra, 900), cb, ca, note))

plan_src = BASE + "_work/selftest_after/sheet-1-plan.png"
plan_prep = prep_img(plan_src, 1500, "final-plan.png") if os.path.exists(plan_src) else None

CSS = """
@page { size: A4; margin: 13mm 11mm 14mm 11mm; }
* { box-sizing: border-box; }
body { font-family: Tahoma, "Segoe UI", "Iranian Sans", sans-serif; direction: rtl; color: #1f2937; font-size: 9.6pt; line-height: 1.72; margin: 0; }
h1 { font-size: 19pt; color: #0b3a5b; margin: 0 0 2mm 0; line-height: 1.5; }
h2 { font-size: 13pt; color: #0b3a5b; border-bottom: 1.6pt solid #0b3a5b; padding-bottom: 1mm; margin: 5.5mm 0 2.5mm 0; line-height: 1.6; break-after: avoid; }
h3 { font-size: 10.8pt; color: #0e4f73; margin: 4.5mm 0 1.5mm 0; }
p { margin: 0 0 2.2mm 0; text-align: justify; }
ul, ol { margin: 0 0 2.4mm 0; padding-right: 5mm; }
li { margin-bottom: 0.8mm; }
.sub { color: #475569; font-size: 9.2pt; text-align: right; }
.hero { border: 1.2pt solid #0b3a5b; border-radius: 3mm; padding: 5mm 6mm 4mm 6mm; margin-bottom: 4mm; background: #f5f9fc; }
.meta { display: flex; flex-wrap: wrap; gap: 2mm 8mm; margin-top: 2.5mm; font-size: 9pt; color: #334155; }
.meta b { color: #0b3a5b; }
.kpis { display: flex; gap: 2.5mm; margin: 3mm 0 1mm 0; }
.kpi { flex: 1; border: 0.8pt solid #cbd5e1; border-radius: 2.5mm; padding: 2.6mm 2mm; text-align: center; background: #fff; }
.kpi .v { font-size: 15pt; font-weight: bold; color: #0b3a5b; line-height: 1.4; }
.kpi .l { font-size: 8pt; color: #475569; }
.kpi.ok .v { color: #15803d; }
.kpi.warn .v { color: #b45309; }
.kpi.bad .v { color: #b91c1c; }
table { border-collapse: collapse; width: 100%; margin: 1.5mm 0 3mm 0; font-size: 8.3pt; line-height: 1.55; }
tr { break-inside: avoid; }
th { background: #0b3a5b; color: #fff; padding: 1.4mm 1.2mm; font-weight: bold; border: 0.5pt solid #94a3b8; vertical-align: middle; text-align: center; }
td { padding: 1.1mm 1.2mm; border: 0.5pt solid #cbd5e1; vertical-align: middle; text-align: center; }
tbody tr:nth-child(even) td { background: #f8fafc; }
td.r, th.r { text-align: right; }
tr.total td { font-weight: bold; background: #e8f1f7 !important; color: #0b3a5b; }
.ltr { direction: ltr; text-align: center; unicode-bidi: isolate; }
table.zarea { font-size: 8.2pt; }
table.cams { font-size: 7.7pt; }
table.cams td.ltr { font-size: 7.4pt; }
table.cams td:first-child, table.cams th:first-child, table.chg td:first-child, table.chg th:first-child { white-space: nowrap; }
table.chg { font-size: 8pt; }
table.racks { font-size: 7.8pt; }
.figplan img { max-height: 100mm; }
pre { break-inside: avoid; }
.note { background: #fff7ed; border: 0.7pt solid #fdba74; border-radius: 2mm; padding: 2.4mm 3mm; margin: 2mm 0 3mm 0; font-size: 9pt; }
.note.blue { background: #eff6ff; border-color: #93c5fd; }
.note.green { background: #f0fdf4; border-color: #86efac; }
.figpair { display: flex; gap: 4mm; margin: 1.5mm 0 1mm 0; break-inside: avoid; page-break-inside: avoid; }
.figpair figure { flex: 1; margin: 0; text-align: center; }
.figpair img { width: 100%; max-height: 118mm; object-fit: contain; border: 0.6pt solid #cbd5e1; border-radius: 1.5mm; background: #fff; }
figcaption { font-size: 7.9pt; color: #334155; margin-top: 1mm; text-align: center; line-height: 1.55; }
.figcap { font-size: 8.6pt; color: #0b3a5b; font-weight: bold; margin: 0.5mm 0 3.5mm 0; text-align: center; }
.legend { display: flex; gap: 4mm; justify-content: center; font-size: 8.2pt; color: #334155; margin: 1mm 0 2mm 0; }
.sw { display: inline-block; width: 3.2mm; height: 3.2mm; border-radius: 50%; vertical-align: -0.5mm; margin-left: 1.2mm; }
.sw.g { background: #5fbf7f; } .sw.r { background: #e03131; } .sw.a { background: #f59e0b; }
.pagebreak { break-before: page; page-break-before: always; }
code, .mono { font-family: Consolas, "Courier New", monospace; direction: ltr; unicode-bidi: isolate; font-size: 8.2pt; background: #f1f5f9; padding: 0 1mm; border-radius: 1mm; }
pre { font-family: Consolas, "Courier New", monospace; direction: ltr; text-align: left; background: #f1f5f9; border: 0.6pt solid #cbd5e1; border-radius: 2mm; padding: 2.2mm 3mm; font-size: 7.9pt; line-height: 1.55; white-space: pre-wrap; margin: 1.5mm 0 3mm 0; }
pre .c { color: #64748b; }
.foot { margin-top: 3mm; padding-top: 2mm; break-before: avoid; border-top: 0.7pt solid #cbd5e1; font-size: 8pt; color: #64748b; text-align: center; }
"""

h = []
h.append('<!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><title>تحلیل بازبینی سالن‌ها و جانمایی جدید دوربین‌ها — نسخهٔ %s</title><style>%s</style></head><body>' % (VERSION, CSS))

# --- سربرگ ---
h.append('<div class="hero">')
h.append('<h1>تحلیل بازبینی سالن‌های رستوران و جانمایی جدید دوربین‌ها</h1>')
h.append('<div class="sub">پروژهٔ «کافی‌شاپ / رستوران – سالن اصلی» — نسخهٔ %s — گزارش پشتیبان تصمیم جانمایی (قبل / بعد)</div>' % VERSION)
h.append('<div class="meta"><span><b>تاریخ:</b> %s</span><span><b>مبنا:</b> پلان معماری A3 با مقیاس ۱:۱۰۰ (۵۹۵۳×۴۲۱۰ پیکسل، ۰٫۰۰۷۰۵۵ m/px)</span><span><b>مدل انسداد:</b> ۱۸۲ دیوار + ۴ مانع مستطیلی</span><span><b>استاندارد:</b> IEC 62676-4:2025</span></div>' % DATE_FA)
h.append('</div>')

# KPI ها
cov_b, cov_a = _wb, _wa
kpis = [("bad", pc(cov_b), "پوشش کل قبل (۱۵ دوربین)"), ("ok", pc(cov_a), "پوشش کل بعد (۱۸ دوربین)"),
        ("ok", "۰ نمونه", "نقطهٔ کور یا زیر سطح بعد از بازبینی"), ("warn", "۱۵ ← ۱۸", "تعداد دوربین‌ها"), ("", "۹ + ۹", "هایک‌ویژن R1 + داهوا R2")]
h.append('<div class="kpis">' + "".join('<div class="kpi %s"><div class="v">%s</div><div class="l">%s</div></div>' % (c, v, l) for c, v, l in kpis) + "</div>")

# ۱ خلاصه
h.append("<h2>۱) خلاصهٔ اجرایی</h2><ul>")
h.append("<li><b>نواحی سه سالن از کف واقعی بازتعریف شد.</b> ناحیه‌های نسخهٔ ۱٫۰٫۰ تمام کف سالن‌ها را پوشش نمی‌دادند (سالن ۱: ۳۳٫۰ در برابر ۴۱٫۴؛ سالن ۲: ۱۹٫۹ در برابر ۳۸٫۶؛ سالن وسط: ۵۵٫۰ در برابر ۶۶٫۷ مترمربع)؛ به همین دلیل پوشش ۱۰۰٪ قبلی واقعی نبود. با ناحیه‌های جدید، همان ۱۵ دوربین قبلی فقط %s پوشش می‌دادند.</li>" % pc(cov_b))
h.append("<li><b>ورودی سمت آسانسور (علامت‌گذاری‌شده با رنگ قرمز) داخل ناحیهٔ «سالن وسط» است و دوربین اختصاصی H-09 داخل همان فرورفتگی نصب شد.</b> پیش از آن، گوشهٔ فرورفتگی (۱۰ نمونه) در دید هیچ دوربینی نبود؛ بدون H-09 کمینهٔ تراکم سالن وسط ۱۲۷٫۷ px/m می‌شد که فقط ۲٫۷ px/m بالاتر از حد Perceive (۱۲۵) است — رد شد. با H-09 کمینه ۱۵۶٫۱ px/m است و تمام فرورفتگی با تراکم ۱۱۰۰ تا ۴۰۰۰ px/m پوشش داده می‌شود.</li>")
h.append("<li><b>سه دوربین جدید و چهار اصلاح:</b> H-08 (نشیمن گوشهٔ شمال‌شرقی سالن ۱)، H-09 (ورودی سمت آسانسور)، D-09 (گوشهٔ شمال‌غربی سالن ۲)؛ اصلاح زاویهٔ H-05، D-02 و D-03 و جابه‌جایی/چرخش D-08 به راهروی غربی بین ستون ۱ و کانتر جزیره‌ای.</li>")
h.append("<li><b>نتیجه:</b> هر شش ناحیه پوشش مخروطی ۱۰۰٪ و انطباق سطح ۱۰۰٪ دارند (۱۶۴۱۷ نمونه، گام ۰٫۱ متر)؛ سالن ۱ کمینه ۱۳۷٫۰، سالن ۲ کمینه ۱۹۹٫۵ و سالن وسط کمینه ۱۵۶٫۱ پیکسل بر متر. هیچ نقطهٔ کور یا زیر سطحی وجود ندارد.</li>")
h.append("<li><b>منابع:</b> ۱۸ دوربین (۹ هایک‌ویژن روی R1 + ۹ داهوا روی R2)؛ R1: ۸۷٫۹ از 370 وات و ۱۵٫۶ از ۲۰ ترابایت؛ R2: ۱۰۱٫۴ از ۱۳۵ وات (۷۵٫۱٪، زیر سقف ۸۰٪ = ۱۰۸ وات) و ۱۶٫۸ از ۲۰ ترابایت؛ بدون هشدار.</li></ul>".replace("370", "۳۷۰"))

# ۲ روش
h.append("<h2>۲) روش محاسبه و مبنای اعداد</h2><ul>")
h.append("<li><b>مدل پوشش:</b> برای هر دوربین، هر نمونهٔ ناحیه (شبکهٔ ۰٫۱ متری ≈ ۱۴٫۲ پیکسل پلان) بررسی می‌شود که داخل مخروط (زاویهٔ دید افقی FOV حول زاویهٔ دوربین)، داخل برد و بدون برخورد پرتو با دیوارها یا اضلاع موانع باشد؛ سایهٔ مانع «کور» شمرده می‌شود. ۱۸۲ دیوار + ۴ ضلع برای هر مانع (در مجموع ۱۹۸ پاره‌خط) از روی پلان استخراج شده‌اند.</li>")
h.append("<li><b>تراکم پیکسل:</b> <span class=\"mono\">px/m = HRes ÷ (2 · d · tan(FOV/2))</span> و سطوح IEC 62676-4:2025: Overview ۲۰، Outline ۴۰، Discern ۸۰، Perceive ۱۲۵، Characterise ۲۵۰، Validate ۵۰۰، Scrutinise ۱۵۰۰. سطح هدف هر ناحیه: VIP و بار = Characterise (۲۵۰)، صندوق بار = Validate (۵۰۰)، سه سالن = Perceive (۱۲۵).</li>")
h.append("<li><b>ناحیه‌ها:</b> چندضلعی هر سالن از کف واقعی بین وجهِ داخلی دیوارهای استخراج‌شده ساخته شد (پرکردن فضای بسته → فرسایش → حذف ردپای موانع → ساده‌سازی) و در <span class=\"mono\">_work/halls/zones.json</span> ذخیره شده است.</li>")
h.append("<li><b>«قبل» و «بعد»:</b> «قبل» همان چیدمان ۱۵ دوربینهٔ نسخهٔ ۱٫۰٫۰ است که روی ناحیه‌های واقعی (جدید) سنجیده شده تا مقایسه هم‌مبنا باشد؛ «بعد» پروژهٔ نمونهٔ نسخهٔ %s است. اعداد «بعد» با خود موتور C# برنامه (خروجی <span class=\"mono\">--selftest</span> و <span class=\"mono\">--covmap</span>) یکسان است. اعداد «قبل» با همان الگوریتم (پیاده‌سازی <span class=\"mono\">_work/halls_engine.py</span> که با موتور C# اعتبارسنجی شده) محاسبه شده‌اند.</li>" % VERSION)
h.append("<li><b>محدودهٔ مدل:</b> محاسبه روی کف پلان (دوبعدی) است؛ شیب دوربین‌های نمونه صفر (TiltDown = 0) و ارتفاع نصب ۳ متر فرض شده، بنابراین «ناحیهٔ کور پایه» ناشی از شیب در اعداد نیست. خوشه‌بندی نقاط کور روی شبکهٔ ۰٫۳۵ متری تقریبی است.</li></ul>")

# ۳ یافته‌های نواحی
h.append("<h2>۳) یافته‌های بازبینی: ناحیه‌ها و کف واقعی سالن‌ها</h2>")
h.append("<p>در نسخهٔ ۱٫۰٫۰ ناحیه‌های سالن‌ها کوچک‌تر از فضای واقعی تعریف شده بودند. چون پوشش فقط داخل ناحیه سنجیده می‌شود، بخش‌هایی از کف سالن — از جمله کنار دیوارها، گوشهٔ نشیمن زیر کانتر بار و فرورفتگی ورودی — اصلاً آزمایش نمی‌شدند و پوشش ۱۰۰٪ گزارش می‌شد. ناحیه‌های سه سالن اکنون دقیقاً کف واقعی بین دیوارها هستند:</p>")
h.append(table(["ناحیه", "مساحت ناحیهٔ ۱٫۰٫۰", "مساحت ناحیهٔ بازتعریف‌شده", "نمونه‌ها: قبل ← بعد", "توضیح اصلاح"], zone_area_rows, cls="zarea", ltr_cols=(1, 2, 3), right_cols=(4,)))
h.append("<p>ناحیه‌های لانژ VIP (۱۳٫۰ m²)، بار کافی‌شاپ (۳٫۸ m²) و صندوق بار (۰٫۹ m²) بدون تغییر ماندند. نکتهٔ مهم سالن ۲: نوار ضخیم دیوار زاویه‌دار گوشهٔ جنوب‌شرقی (W092 / W160 / W153) در چندضلعی قبلی داخل ناحیه افتاده بود و نمونه‌هایی روی خود دیوار شمرده می‌شد؛ در چندضلعی جدید مرز ناحیه از وجهِ داخلی همین دیوارها عبور می‌کند.</p>")
h.append('<div class="note blue"><b>جمع‌بندی:</b> با ناحیه‌های قدیمی، پروژهٔ ۱٫۰٫۰ حتی با ۱۵ دوربین «۱۰۰٪» نشان می‌داد (VIP ۱۰۰٪، سالن ۱ ۱۰۰٪ با ۳۳۱۵ نمونه، سالن ۲ ۱۰۰٪ با ۱۹۸۶ نمونه، سالن وسط ۱۰۰٪ با ۵۵۰۴ نمونه). با همان ۱۵ دوربین روی کف واقعی: سالن ۱ ۹۸٫۴۹٪ (۶۲ کور)، سالن ۲ ۹۴٫۶۰٪ (۲۰۸ کور)، سالن وسط ۹۹٫۷۹٪ (۱۴ کور) و جمع کل ۹۸٫۲۷٪.</div>')

# ۴ نتیجه قبل/بعد
h.append("<h2>۴) نتیجهٔ پوشش: قبل در برابر بعد</h2>")
h.append(table(zones_tbl_head, zones_rows, cls="cov", ltr_cols=(2, 3, 4, 5, 6, 7, 8, 9, 10, 11), foot=True))
h.append("<p class=\"sub\">همهٔ اعداد درصدی از ۱۶۴۱۷ نمونه (گام ۰٫۱ متر) هستند. «کمینه px/m» کمترین تراکم میان نمونه‌های پوشش‌داده‌شده است؛ «کور» نمونه‌هایی که در دید هیچ دوربینی نیستند. پس از بازبینی هیچ نمونه‌ای زیر سطح هدف هم نیست (weak = ۰).</p>")

# ۵ نقاط کور قبلی
h.append("<h2>۵) نقاط کور چیدمان قبلی (روی کف واقعی) و راه‌حل هر کدام</h2>")
h.append(table(["ناحیه", "تعداد نمونهٔ کور", "محدودهٔ پیکسلی (x، y)", "علت / راه‌حل"], clusters_rows, cls="cl", ltr_cols=(1, 2), right_cols=(3,)))
h.append("<p>محدوده‌ها بر حسب پیکسل پلان (۰ تا ۵۹۵۳ در x و ۰ تا ۴۲۱۰ در y) و بر پایهٔ مختصات نمونه‌های ناحیه در پروژه است.</p>")

# ۶ ورودی
h.append("<h2>۶) ورودی سمت آسانسور (علامت قرمز کاربر) و دوربین H-09</h2>")
h.append("<p>در پلان، روی ضلع غربی سالن وسط یک فرورفتگی مستطیلی باز به سمت شرق (سالن) وجود دارد: محدودهٔ پیکسلی x از ۲۲۲۶ تا ۲۳۰۲ و y از ۱۴۰۳ تا ۱۵۹۳؛ سقف آن W078، کف آن W127/W086 و ضلع غربی آن W091/W076 است. این همان جایی است که کاربر با رنگ قرمز به‌عنوان «ورودی» علامت زده و یادآور شده که در پلان درب آسانسور به همین سمت باز می‌شود. این فرورفتگی بخشی از فضای سالن وسط است، پس در ناحیهٔ «سالن وسط» باقی ماند و پوشش آن باید مثل بقیهٔ سالن تأمین شود.</p>")
h.append('<div class="note green"><b>H-09 (جدید):</b> هایک‌ویژن DS-2CD2387G3-LI(2U)Y، لنز ۲٫۸ mm، FOV ۱۰۸٫۸°، حسگر ۳۸۴۰×۲۱۶۰ (۸ مگاپیکسل)، PoE ۱۱ وات؛ محل نصب (%s، %s) در گوشهٔ غربی همین فرورفتگی، زاویهٔ دید ۳۱۶° (به سمت داخل فرورفتگی و دهانهٔ آن)، رک R1، طول کابل ≈ %s متر. کاربرد: کنترل ورودی/خروجی سالن از سمت آسانسور و پوشش فرورفتگی ورودی و نشیمن غربی سالن وسط.</div>' % (fa(2228), fa(1586), fa(CABLES["H-09"], 1)))
h.append("<ul><li>پوشش H-09: ۱۵۵۹ نمونه در مخروط (۴۸۰ نمونه بهترین دوربین)؛ تراکم در فرورفتگی ورودی حدود ۱۱۰۰ تا ۴۰۰۰ px/m است (بیش از Validate ۵۰۰).</li>")
h.append("<li>پیش از H-09، گوشهٔ این فرورفتگی (x ۲۲۳۴–۲۲۷۶ و y ۱۵۳۷–۱۵۷۹؛ ۱۰ نمونه) کور بود (شکل ۳). با H-09 هر ۱۰ نمونه پوشش داده می‌شود (شکل ۴).</li>")
h.append("<li>اگر جای H-09 را دوربین دیگری پر می‌کرد، کمینهٔ تراکم سالن وسط ۱۲۷٫۷ px/m می‌شد که حاشیهٔ بسیار کمی تا حد Perceive (۱۲۵) دارد؛ با H-09 کمینه ۱۵۶٫۱ px/m است.</li></ul>")

# ۷ تغییرات دوربین‌ها
h.append("<h2>۷) تغییرات جانمایی دوربین‌ها (۷ مورد)</h2>")
h.append(table(["کد", "نوع تغییر", "مدل و لنز", "موقعیت (x، y) قبل ← بعد", "زاویه", "رک", "کابل (m)", "هدف / نقش"], change_rows, cls="chg", ltr_cols=(0, 3, 4, 5, 6), right_cols=(7,)))
h.append("<p class=\"sub\">D-08 در جست‌وجوی سراسری روی نقاط داخل راهرو انتخاب شد: در موقعیت جدید (%s، %s) هر ۵۰۰ نمونه‌ای که می‌بیند «بهترین» تراکم را دارد، ۰٫۶۸ متر از ستون OB02 (ستون ۱) و ۱٫۲ متر از کانتر جزیره‌ای فاصله دارد و سایهٔ ستون را برای نقاط پشت آن جبران می‌کند. گزینه‌های دیگر (چسبیده به گوشهٔ ستون) هم ۱۰۰٪ می‌دادند ولی توزیع «بهترین دوربین» نامتوازن‌تر بود. بدون D-09، جابه‌جایی D-08 به‌تنهایی حداقل ۶ نمونه را کور می‌گذاشت؛ بنابراین D-09 لازم بود.</p>" % (fa(3594), fa(1716)))

# ۸ دوربین‌ها
h.append('<div class="pagebreak"></div>')
h.append("<h2>۸) مشخصات کامل ۱۸ دوربین جانمایی نهایی</h2>")
h.append(table(["کد", "نام / محل نصب", "مدل", "موقعیت (x، y)", "زاویه", "FOV", "برد", "HRes", "PoE (W)", "رک", "کابل (m)", "نمونه‌های پوشش", "بهترین"], cam_rows, cls="cams", ltr_cols=(0, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12), right_cols=(1,)))
h.append("<p class=\"sub\">«نمونه‌های پوشش» تعداد نمونه‌هایی است که دوربین در مخروط و بدون انسداد می‌بیند؛ «بهترین» تعداد نمونه‌هایی است که این دوربین بیشترین تراکم px/m را در میان همهٔ دوربین‌ها دارد. «برد» برد مفید دیتاشیت تا سطح Perceive است. طول کابل طبق رابطهٔ فاصلهٔ مستقیم × ۱٫۳۰ + ۵٫۰ متر پرت.</p>")

# ۹ رک‌ها
h.append("<h2>۹) تحلیل شبکه، PoE و ذخیره‌سازی رک‌ها</h2>")
h.append(table(["رک", "محل", "NVR", "دوربین / کانال", "توان PoE", "سوئیچ PoE", "جمع کابل (m)", "بلندترین کابل (m)", "ذخیره‌سازی لازم / ظرفیت (TB)", "هشدار"], rack_rows, cls="racks", ltr_cols=(3, 6, 7, 8, 9), right_cols=(1, 2)))
h.append("<ul><li><b>ذخیره‌سازی:</b> برای ۳۰ روز ضبط پیوسته با H.265، هر دوربین ۶ Mbps حدود ۱٫۹۴۴ ترابایت و هر دوربین ۴ Mbps حدود ۱٫۲۹۶ ترابایت نیاز دارد. R1: شش دوربین ۶ Mbps + سه دوربین ۴ Mbps ≈ ۱۵٫۶ TB؛ R2: هشت دوربین ۶ Mbps + یک دوربین ۴ Mbps ≈ ۱۶٫۸ TB. هر رک ۲ هارد ۱۰ ترابایتی (۲۰ TB) دارد.</li>")
h.append("<li><b>PoE:</b> R1 با ۸۷٫۹ وات از ۳۷۰ وات (۲۳٫۸٪) بار بسیار سبک است؛ R2 با ۱۰۱٫۴ وات از ۱۳۵ وات به ۷۵٫۱٪ بودجه رسیده که زیر سقف بهره‌برداری ۸۰٪ (۱۰۸ وات) است و هشدار نمی‌دهد، ولی حاشیهٔ آن ۶٫۶ وات است و افزودن دوربین PoE-دار دیگر به R2 باید با احتیاط یا انتقال به R1 انجام شود.</li>")
h.append("<li><b>پورت و کانال:</b> R1: ۹ از ۲۴ پورت سوئیچ و ۹ از ۱۶ کانال NVR؛ R2: ۹ از ۱۶ پورت و ۹ از ۱۶ کانال NVR.</li></ul>")

# ۱۰ تصاویر
h.append('<div class="pagebreak"></div>')
h.append("<h2>۱۰) نقشه‌های پوشش: قبل و بعد</h2>")
h.append('<div class="legend"><span><span class="sw g"></span>پوشش‌داده‌شده و منطبق با سطح</span><span><span class="sw r"></span>نقطهٔ کور (در دید هیچ دوربینی نیست)</span><span><span class="sw a"></span>زیر سطح هدف (ضعیف)</span></div>')
for fi, (pb, pa, cb, ca, note) in enumerate(figs):
    h.append('<div class="figpair"><figure><img src="%s"><figcaption>%s</figcaption></figure><figure><img src="%s"><figcaption>%s</figcaption></figure></div><div class="figcap">%s</div>' % (data_uri(pb), esc(cb), data_uri(pa), esc(ca), esc(note)))
    if fi == 0 and plan_prep:
        h.append('<div class="figpair figplan"><figure><img src="%s"><figcaption>برگهٔ ۱ گزارش نمونهٔ نسخهٔ %s: پلان نهایی با ۱۸ دوربین، مسیر کابل‌ها و برچسب ۱۰۰٪ برای هر ناحیه (شکل ۱۱)</figcaption></figure></div>' % (data_uri(plan_prep), VERSION))

# ۱۱ آزمون‌ها
h.append("<h2>۱۱) آزمون‌ها و اعتبارسنجی نسخهٔ %s</h2><ul>" % VERSION)
h.append("<li><b>خودآزمایی WinForms (<span class=\"mono\">--selftest</span>):</b> OK — بارگذاری نمونه (۱۸ دوربین، ۲ رک، ۶ ناحیه، ۱۸۲ دیوار، ۴ مانع)؛ پوشش همهٔ نواحی ۱۰۰٪ و انطباق ۱۰۰٪ (جمع کل ۱۰۰٫۰٪)؛ ساخت PDF چهارصفحه‌ای A3؛ خواندن PDF ۲۲ صفحه‌ای؛ ذخیره/بازکردن (۱۸ دوربین) با پوشش برابر ۱۰۰٪؛ تغییر آزمایشی (افزودن H-10 و رک R3)؛ بررسی لنز هر ۶ مدل رسمی.</li>")
h.append("<li><b>آزمون مانع:</b> میز ۲٫۶×۰٫۸ متر دو متر جلوی H-06 → پوشش «سالن وسط» از ۱۰۰٪ به ۹۶٫۳٪ (پوشش مخروط ۹۰٫۹٪) با ۶۰۴ نقطهٔ کور و ۱۰ نقطهٔ زیر سطح می‌رسد و مخروط H-06 از ۵۱٫۳ به ۲۰٫۴ m² بریده می‌شود؛ سایر نواحی ۱۰۰٪ می‌مانند (در نسخهٔ ۱٫۰٫۰ این عدد ۹۷٫۳٪ با ۳۴۱ نقطهٔ کور بود؛ با دوربین‌های بیشتر، سایهٔ میز بیشتر نمایان می‌شود).</li>")
h.append("<li><b>استودیوی سادهٔ WinForms (<span class=\"mono\">--simplesim</span>):</b> ۲۹/۲۹ مورد پاس (افزودن رک و دوربین، کد خودکار، کابل، پوشش تک‌دوربینی، تغییر مدل، واگرد).</li>")
h.append("<li><b>نسخهٔ وب (Chrome headless):</b> صفحهٔ کامل ۳۲/۳۲ و استودیوی ساده ۳۸/۳۸ مورد پاس؛ پروژهٔ نمونهٔ وب همان ۱۸ دوربین و پوشش ۱۰۰٪ را نشان می‌دهد.</li>")
h.append("<li><b>بستهٔ سورس:</b> استخراج و build مستقل با <span class=\"mono\">dotnet build -c Release</span> → ۰ خطا.</li></ul>")

# ۱۲ بازتولید
h.append("<h2>۱۲) فایل‌های همراه و بازتولید</h2><ul>")
h.append("<li><span class=\"mono\">data/coverage-before-after.json</span> — دادهٔ کامل این گزارش (آمار ناحیه‌ها، خوشه‌های کور، آمار هر دوربین، خروجی رک‌ها).</li>")
h.append("<li><span class=\"mono\">maps/*.png</span> — نقشه‌های پوشش قبل/بعد و فایل‌های <span class=\"mono\">*.png.txt</span> (آمار خروجی <span class=\"mono\">--covmap</span>).</li>")
h.append("<li><span class=\"mono\">sample/sample-project.json</span> — پروژهٔ نمونهٔ نهایی (۱۸ دوربین)؛ همین فایل داخل بسته‌های برنامه و نسخهٔ وب است.</li>")
h.append("<li><span class=\"mono\">گزارش-نمونه.pdf</span> — گزارش چهارصفحه‌ای A3 برنامه برای جانمایی جدید.</li>")
h.append("<li><span class=\"mono\">scripts/</span> — اسکریپت‌های بازتولید (موتور پایتونی پوشش، ساخت نواحی سالن‌ها، اعمال تغییرات، داده و گزارش) و <span class=\"mono\">inputs/</span> — پروژهٔ «قبل» (۱۵ دوربین روی نواحی جدید) و هندسهٔ نواحی استخراج‌شده. مسیرهای داخل اسکریپت‌ها بر اساس پوشهٔ کاری توسعه (<span class=\"mono\">C:/Users/admin/Desktop/sky-kazemi</span>) است.</li></ul>")
h.append("<pre>python -I _work/halls_zones.py                      <span class=\"c\"># ساخت نواحی سالن‌ها از کف واقعی → _work/halls/zones.json</span>\npython -I _work/halls_finalize.py &lt;in.json&gt; &lt;out.json&gt;  <span class=\"c\"># اعمال نواحی جدید + دوربین‌های جدید/تغییریافته</span>\npython -I _work/make_sample.py                      <span class=\"c\"># ساخت پروژهٔ نمونه (JSON و sample.js وب)</span>\nCctvStudio.exe --selftest &lt;outDir&gt;                  <span class=\"c\"># خودآزمایی + برگه‌های گزارش</span>\nCctvStudio.exe --covmap &lt;project.json&gt; &lt;out.png&gt; [x0,y0,x1,y1] [scale]\npython -I _work/analysis_data.py                    <span class=\"c\"># دادهٔ قبل/بعد → _work/analysis/coverage.json</span>\npython -I _work/analysis_report.py                  <span class=\"c\"># همین گزارش (MD + HTML + PDF)</span>\npython -I _work/make_dist.py                        <span class=\"c\"># بسته‌بندی dist/</span></pre>")
h.append('<div class="foot">تحلیل بازبینی سالن‌ها — CctvStudio نسخهٔ %s — %s — این سند همراه بستهٔ سورس و بستهٔ تحلیل منتشر شده است.</div>' % (VERSION, DATE_FA))
h.append("</body></html>")

html_text = "".join(h)
io.open(HTML_SRC, "w", encoding="utf-8", newline="\n").write(html_text)
print("html:", HTML_SRC, len(html_text.encode("utf-8")), "bytes")

# ---------- Markdown ----------
m = []
m.append("# تحلیل بازبینی سالن‌های رستوران و جانمایی جدید دوربین‌ها\n")
m.append("پروژهٔ «کافی‌شاپ / رستوران – سالن اصلی» — نسخهٔ %s — تاریخ: %s\n" % (VERSION, DATE_FA))
m.append("- مبنا: پلان معماری A3 با مقیاس ۱:۱۰۰ (۵۹۵۳×۴۲۱۰ پیکسل، ۰٫۰۰۷۰۵۵ m/px)؛ ۱۸۲ دیوار + ۴ مانع؛ استاندارد IEC 62676-4:2025")
m.append("- پوشش کل: قبل (۱۵ دوربین روی نواحی واقعی) **%s** ← بعد (۱۸ دوربین) **%s**؛ %s نمونه (گام ۰٫۱ متر)\n" % (pc(cov_b), pc(cov_a), fa(_na)))
m.append("## ۱) خلاصهٔ اجرایی\n")
m.append("- نواحی سه سالن از کف واقعی بین دیوارها بازتعریف شد (سالن ۱: ۳۳٫۰ ← ۴۱٫۴؛ سالن ۲: ۱۹٫۹ ← ۳۸٫۶؛ سالن وسط: ۵۵٫۰ ← ۶۶٫۷ مترمربع). ناحیه‌های قبلی بخشی از کف سالن را نمی‌پوشاندند، پس پوشش ۱۰۰٪ نسخهٔ ۱٫۰٫۰ واقعی نبود؛ با ناحیه‌های واقعی همان ۱۵ دوربین قبلی فقط %s پوشش می‌داد." % pc(cov_b))
m.append("- ورودی سمت آسانسور (علامت قرمز) = فرورفتگی درب آسانسور در ضلع غربی سالن وسط (x ۲۲۲۶–۲۳۰۲، y ۱۴۰۳–۱۵۹۳)؛ داخل ناحیهٔ «سالن وسط» است و دوربین اختصاصی **H-09** داخل آن نصب شد.")
m.append("- سه دوربین جدید: H-08 (گوشهٔ شمال‌شرقی سالن ۱)، H-09 (ورودی سمت آسانسور)، D-09 (گوشهٔ شمال‌غربی سالن ۲)؛ اصلاح زاویهٔ H-05 (۴۵° ← ۵۲°)، D-02 (۶۲° ← ۷۰°) و D-03 (۲۲۲° ← ۲۲۴°)؛ جابه‌جایی و چرخش D-08 از (۳۵۰۰، ۱۶۲۰) زاویهٔ ۷۰° به (۳۵۹۴، ۱۷۱۶) زاویهٔ ۸۵°.")
m.append("- نتیجه: هر شش ناحیه پوشش مخروطی ۱۰۰٪ و انطباق سطح ۱۰۰٪؛ سالن ۱ کمینه ۱۳۷٫۰، سالن ۲ کمینه ۱۹۹٫۵، سالن وسط کمینه ۱۵۶٫۱ px/m؛ بدون نقطهٔ کور یا زیر سطح.")
m.append("- منابع: ۱۸ دوربین (۹ هایک‌ویژن R1 + ۹ داهوا R2)؛ R1: ۸۷٫۹/۳۷۰ وات و ۱۵٫۶/۲۰ TB؛ R2: ۱۰۱٫۴/۱۳۵ وات (۷۵٫۱٪، زیر سقف ۸۰٪ = ۱۰۸ وات) و ۱۶٫۸/۲۰ TB؛ بدون هشدار.\n")
m.append("## ۲) روش محاسبه\n")
m.append("- نمونه‌برداری ناحیه‌ها با گام ۰٫۱ متر (≈ ۱۴٫۲ پیکسل پلان)؛ هر نمونه داخل مخروط (FOV افقی حول زاویهٔ دوربین)، داخل برد و بدون برخورد پرتو با دیوار/ضلع مانع لازم است.")
m.append("- `px/m = HRes ÷ (2 · d · tan(FOV/2))`؛ سطوح IEC 62676-4:2025: Overview ۲۰، Outline ۴۰، Discern ۸۰، Perceive ۱۲۵، Characterise ۲۵۰، Validate ۵۰۰، Scrutinise ۱۵۰۰. سطح هدف: VIP و بار = Characterise، صندوق بار = Validate، سه سالن = Perceive.")
m.append("- ناحیه‌ها: چندضلعی کف واقعی بین وجه داخلی دیوارها (`_work/halls/zones.json`، ساخته‌شده با `_work/halls_zones.py`).")
m.append("- «قبل» = چیدمان ۱۵ دوربینهٔ ۱٫۰٫۰ روی ناحیه‌های واقعی؛ «بعد» = پروژهٔ نمونهٔ %s. اعداد «بعد» با موتور C# (`--selftest`) یکسان است؛ «قبل» با همان الگوریتم (`_work/halls_engine.py`) محاسبه شده." % VERSION)
m.append("- مدل دوبعدی روی کف؛ شیب دوربین‌ها صفر و ارتفاع نصب ۳ متر؛ خوشه‌بندی نقاط کور روی شبکهٔ ۰٫۳۵ متری تقریبی است.\n")
m.append("## ۳) یافته‌های بازبینی ناحیه‌ها\n")
m.append(md_table(["ناحیه", "مساحت ۱٫۰٫۰", "مساحت بازتعریف‌شده", "نمونه‌ها: قبل ← بعد", "توضیح اصلاح"], zone_area_rows))
m.append("\nروی ناحیه‌های قدیمی، پروژهٔ ۱٫۰٫۰ با همان ۱۵ دوربین همه‌جا ۱۰۰٪ نشان می‌داد؛ روی کف واقعی همان ۱۵ دوربین: سالن ۱ ۹۸٫۴۹٪ (۶۲ کور)، سالن ۲ ۹۴٫۶۰٪ (۲۰۸ کور)، سالن وسط ۹۹٫۷۹٪ (۱۴ کور)، جمع کل ۹۸٫۲۷٪. نوار دیوار زاویه‌دار گوشهٔ جنوب‌شرقی سالن ۲ (W092/W160/W153) از ناحیه حذف شد. ناحیه‌های VIP (۱۳٫۰ m²)، بار (۳٫۸ m²) و صندوق بار (۰٫۹ m²) بدون تغییر ماندند.\n")
m.append("## ۴) نتیجهٔ پوشش: قبل در برابر بعد\n")
m.append(md_table(zones_tbl_head, zones_rows))
m.append("\nهمهٔ درصدها از ۱۶۴۱۷ نمونه (گام ۰٫۱ متر) هستند؛ «کور» = نمونه‌ای که در دید هیچ دوربینی نیست؛ پس از بازبینی weak = ۰ است.\n")
m.append("## ۵) نقاط کور چیدمان قبلی روی کف واقعی\n")
m.append(md_table(["ناحیه", "نمونهٔ کور", "محدودهٔ پیکسلی (x، y)", "علت / راه‌حل"], clusters_rows))
m.append("\n## ۶) ورودی سمت آسانسور و H-09\n")
m.append("فرورفتگی درب آسانسور در ضلع غربی سالن وسط (x ۲۲۲۶–۲۳۰۲، y ۱۴۰۳–۱۵۹۳؛ باز به سمت شرق/سالن؛ سقف W078، کف W127/W086، غرب W091/W076) جزئی از ناحیهٔ «سالن وسط» است. **H-09**: هایک‌ویژن DS-2CD2387G3-LI(2U)Y، ۲٫۸ mm، FOV ۱۰۸٫۸°، ۳۸۴۰×۲۱۶۰، PoE ۱۱ وات؛ محل (%s، %s)، زاویهٔ ۳۱۶°، رک R1، کابل ≈ %s متر. پوشش: ۱۵۵۹ نمونه در مخروط (۴۸۰ نمونه بهترین دوربین)؛ تراکم در فرورفتگی ۱۱۰۰ تا ۴۰۰۰ px/m. بدون H-09، گوشهٔ فرورفتگی (۱۰ نمونه) کور می‌ماند و کمینهٔ سالن وسط ۱۲۷٫۷ px/m می‌شد؛ با H-09 کمینه ۱۵۶٫۱ px/m است.\n" % (fa(2228), fa(1586), fa(CABLES["H-09"], 1)))
m.append("## ۷) تغییرات جانمایی دوربین‌ها (۷ مورد)\n")
m.append(md_table(["کد", "نوع تغییر", "مدل و لنز", "موقعیت (x، y)", "زاویه", "رک", "کابل (m)", "هدف / نقش"], change_rows))
m.append("\nD-08 در جست‌وجوی سراسری انتخاب شد: در (%s، %s) هر ۵۰۰ نمونه‌ای که می‌بیند «بهترین» تراکم را دارد؛ ۰٫۶۸ متر از ستون OB02 و ۱٫۲ متر از کانتر جزیره‌ای فاصله دارد. بدون D-09، جابه‌جایی D-08 به‌تنهایی حداقل ۶ نمونه را کور می‌گذاشت.\n" % (fa(3594), fa(1716)))
m.append("## ۸) مشخصات کامل ۱۸ دوربین\n")
m.append(md_table(["کد", "نام / محل نصب", "مدل", "موقعیت (x، y)", "زاویه", "FOV", "برد", "HRes", "PoE (W)", "رک", "کابل (m)", "نمونه‌های پوشش", "بهترین"], cam_rows))
m.append("\n«نمونه‌های پوشش» = تعداد نمونه‌هایی که دوربین در مخروط و بدون انسداد می‌بیند؛ «بهترین» = تعداد نمونه‌هایی که این دوربین بیشترین تراکم px/m را دارد. «برد» = برد مفید دیتاشیت تا سطح Perceive. کابل = فاصلهٔ مستقیم × ۱٫۳۰ + ۵٫۰ متر پرت.\n")
m.append("## ۹) رک‌ها، PoE و ذخیره‌سازی\n")
m.append(md_table(["رک", "محل", "NVR", "دوربین / کانال", "توان PoE", "سوئیچ PoE", "جمع کابل (m)", "بلندترین کابل (m)", "ذخیره‌سازی لازم / ظرفیت (TB)", "هشدار"], rack_rows))
m.append("\n- ذخیره‌سازی ۳۰ روز با H.265: هر دوربین ۶ Mbps ≈ ۱٫۹۴۴ TB و هر دوربین ۴ Mbps ≈ ۱٫۲۹۶ TB. R1 = ۶×۶ + ۳×۴ Mbps ≈ ۱۵٫۶ TB؛ R2 = ۸×۶ + ۱×۴ Mbps ≈ ۱۶٫۸ TB؛ هر رک ۲ هارد ۱۰ TB (ظرفیت ۲۰ TB).")
m.append("- PoE: R1 ۸۷٫۹/۳۷۰ وات (۲۳٫۸٪)؛ R2 ۱۰۱٫۴/۱۳۵ وات (۷۵٫۱٪، سقف ۸۰٪ = ۱۰۸ وات؛ حاشیه ۶٫۶ وات). پورت/کانال: R1 ۹/۲۴ پورت و ۹/۱۶ کانال؛ R2 ۹/۱۶ پورت و ۹/۱۶ کانال.\n")
m.append("## ۱۰) نقشه‌های پوشش قبل و بعد\n")
m.append("راهنما: سبز = پوشش‌داده‌شده و منطبق با سطح؛ قرمز = نقطهٔ کور (در دید هیچ دوربینی نیست)؛ کهربایی = زیر سطح هدف.\n")
fig_no = 1
for (rb, ra, cb, ca, note) in PAIRS:
    m.append("**شکل %s و %s — %s**\n" % (fa(fig_no), fa(fig_no + 1), note.split("—", 1)[1].strip()))
    m.append("| قبل | بعد |\n|---|---|\n| ![%s](maps/%s) | ![%s](maps/%s) |\n" % (cb, rb, ca, ra))
    fig_no += 2
m.append("\n## ۱۱) آزمون‌ها و اعتبارسنجی\n")
m.append("- `--selftest` روی بستهٔ منتشرشدهٔ %s: OK — هر ۶ ناحیه ۱۰۰٪ (جمع کل ۱۰۰٫۰٪)، ۱۸ دوربین، ۱۸۲ دیوار، ۴ مانع؛ PDF چهارصفحه‌ای؛ رفت‌وبرگشت ذخیره/بازکردن با پوشش برابر ۱۰۰٪؛ تغییر آزمایشی (H-10، R3)؛ بررسی لنز ۶ مدل رسمی." % VERSION)
m.append("- آزمون مانع: میز ۲٫۶×۰٫۸ متر دو متر جلوی H-06 → «سالن وسط» ۹۶٫۳٪ (مخروط ۹۰٫۹٪)، ۶۰۴ نقطهٔ کور، ۱۰ نقطهٔ زیر سطح، مخروط H-06 از ۵۱٫۳ به ۲۰٫۴ m²؛ سایر نواحی ۱۰۰٪. (در ۱٫۰٫۰: ۹۷٫۳٪ و ۳۴۱ کور.)")
m.append("- استودیوی سادهٔ WinForms (`--simplesim`): ۲۹/۲۹ پاس؛ نسخهٔ وب: ۳۲/۳۲ و ۳۸/۳۸ پاس؛ بستهٔ سورس: build مستقل با ۰ خطا.\n")
m.append("## ۱۲) فایل‌های همراه و بازتولید\n")
m.append("- `data/coverage-before-after.json`، `maps/*.png` و `maps/*.png.txt`، `sample/sample-project.json`، `گزارش-نمونه.pdf`، `تحلیل-بازبینی-سالن‌ها.html` / `.pdf` / `.md`")
m.append("- `scripts/` — اسکریپت‌های بازتولید (`halls_engine.py`، `halls_zones.py`، `halls_finalize.py`، `analysis_data.py`، `analysis_report.py`، `make_sample.py`) و `inputs/` — پروژهٔ «قبل» (۱۵ دوربین، `before-15cam.json`) و نواحی استخراج‌شده (`zones.json`). مسیرهای داخل اسکریپت‌ها بر اساس پوشهٔ کاری توسعه (`C:/Users/admin/Desktop/sky-kazemi`) است.\n")
m.append("```\npython -I _work/halls_zones.py                      # نواحی سالن‌ها از کف واقعی → _work/halls/zones.json\npython -I _work/halls_finalize.py <in.json> <out.json>\npython -I _work/make_sample.py\nCctvStudio.exe --selftest <outDir>\nCctvStudio.exe --covmap <project.json> <out.png> [x0,y0,x1,y1] [scale]\npython -I _work/analysis_data.py\npython -I _work/analysis_report.py\npython -I _work/make_dist.py\n```\n")
io.open(OUT + MD_NAME, "w", encoding="utf-8", newline="\n").write("\n".join(m))
print("md:", OUT + MD_NAME)

# ---------- PDF با کروم headless ----------
for stale in (PDF_TMP,):
    if os.path.exists(stale):
        os.remove(stale)
url = "file:///" + HTML_SRC.replace("\\", "/")
cmd = [CHROME, "--headless=new", "--disable-gpu", "--no-first-run", "--no-pdf-header-footer", "--run-all-compositor-stages-before-draw",
       "--virtual-time-budget=15000", "--print-to-pdf=" + PDF_TMP, url]
r = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=240)
print("chrome exit:", r.returncode, r.stderr.decode("utf-8", "replace")[-300:])
if os.path.exists(PDF_TMP) and os.path.getsize(PDF_TMP) > 50000:
    shutil.copyfile(PDF_TMP, OUT + PDF_NAME)
    print("pdf:", OUT + PDF_NAME, os.path.getsize(PDF_TMP), "bytes")
else:
    print("PDF NOT CREATED")
    sys.exit(1)
