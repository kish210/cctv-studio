# Apply the reviewed hall zones + re-tuned camera layout to a project dict (used by make_sample.py).
# Standalone: python -I _work/halls_finalize.py <src.json> <dst.json>
import json, sys
ROOT = "C:/Users/admin/Desktop/sky-kazemi"
FA = "۰۱۲۳۴۵۶۷۸۹"

def fa(n): return str(n).translate(str.maketrans("0123456789.", FA + "٫"))

def apply_project(p):
    Z = json.load(open(ROOT + "/_work/halls/zones.json", encoding="utf-8"))
    # ---------- zones: real hall floors bounded by the traced wall faces, obstacle footprints cut out ----------
    for z in p["Zones"]:
        if z["Id"] in ("zone1", "zone3", "zone4"):
            z["Points"] = [{"X": float(x), "Y": float(y)} for x, y in Z[z["Id"]]["points"]]

    cams = {c["Code"]: c for c in p["Cameras"]}
    FA = "۰۱۲۳۴۵۶۷۸۹"

    # ---------- re-tuned existing cameras ----------
    cams["H-03"]["Purpose"] = "پوشش ردیف میزهای جنوبی و گوشهٔ شمال‌غربی سالن ۱ در سطح Perceive (۱۲۵ px/m)"
    cams["H-05"]["Angle"] = 52.0
    cams["H-05"]["Purpose"] = "پوشش میزهای ردیف شمالی، بخش غربی و گوشهٔ جنوبی سالن وسط در سطح Perceive (۱۲۵ px/m)"
    cams["D-02"]["Angle"] = 70.0
    cams["D-02"]["Purpose"] = "پوشش نشیمن ردیف شمال‌شرقی و گوشهٔ دیوار زاویه‌دار (طاقچهٔ V) سالن ۲ در سطح Perceive (۱۲۵ px/m)"
    cams["D-03"]["Angle"] = 224.0
    cams["D-08"]["X"] = 3594.0
    cams["D-08"]["Y"] = 1716.0
    cams["D-08"]["Angle"] = 85.0
    cams["D-08"]["Name"] = "سالن ۲ – راهروی غربی، بین ستون ۱ و کانتر جزیره‌ای"
    cams["D-08"]["Purpose"] = "کنترل راهروی غربی جزیره (از کنار ستون ۱ تا انتهای جنوبی سالن ۲) و پوشش میزهای جنوب‌غربی جزیره در سطح Perceive (۱۲۵ px/m)"

    # ---------- new cameras ----------
    NEW = [
        dict(Id="cam-h-08", Code="H-08", Name="سالن ۱ – دهانهٔ نشیمن گوشهٔ شمال‌شرقی (زیر کانتر بار)",
             Purpose="پوشش کامل نشیمن گوشهٔ شمال‌شرقی سالن ۱ (زیر کانتر بار کافی‌شاپ) در سطح Perceive (۱۲۵ px/m)",
             Brand="هایک‌ویژن", Model="DS-2CD2387G3-LI(2U)Y", Kind="تورنت سقفی",
             Lens="ColorVu 3.0 8MP — 2.8 mm (FOV ۱۰۸٫۸°)", X=3200.0, Y=1310.0, Angle=325.0, Fov=108.8, RangeMeters=11.0,
             MountHeight=3.0, TiltDown=0, Megapixels=8, HRes=3840, BitrateMbps=6.0, PoeWatts=11.0, RackId="rack1", Color="#e8590c", Enabled=True),
        dict(Id="cam-h-09", Code="H-09", Name="سالن وسط – ورودی اصلی از سمت آسانسور (فرورفتگی درب ورودی)",
             Purpose="کنترل ورودی/خروجی سالن از سمت آسانسور و پوشش فرورفتگی ورودی و نشیمن غربی سالن وسط در سطح Perceive (۱۲۵ px/m)",
             Brand="هایک‌ویژن", Model="DS-2CD2387G3-LI(2U)Y", Kind="تورنت سقفی",
             Lens="ColorVu 3.0 8MP — 2.8 mm (FOV ۱۰۸٫۸°)", X=2228.0, Y=1586.0, Angle=316.0, Fov=108.8, RangeMeters=11.0,
             MountHeight=3.0, TiltDown=0, Megapixels=8, HRes=3840, BitrateMbps=6.0, PoeWatts=11.0, RackId="rack1", Color="#e8590c", Enabled=True),
        dict(Id="cam-d-09", Code="D-09", Name="سالن ۲ – گوشهٔ شمال‌غربی، بالای درگاه ورودی از سالن ۱",
             Purpose="پوشش نشیمن و راهروی غربی سالن ۲ (از درگاه ورودی تا ستون ۱) و پوشش پشت ستون ۱ در سطح Perceive (۱۲۵ px/m)",
             Brand="داهوا", Model="IPC-HDBW3849R-ZAS-IL", Kind="دام سقفی",
             Lens="WizSense 3 8MP — 2.7–13.5 mm موتورایز (FOV ۱۱۴–۳۲°)", X=3390.0, Y=1430.0, Angle=66.0, Fov=100.0, RangeMeters=12.9,
             MountHeight=3.0, TiltDown=0, Megapixels=8, HRes=3840, BitrateMbps=6.0, PoeWatts=11.3, RackId="rack2", Color="#1565c0", Enabled=True),
    ]
    order = ["H-01", "H-02", "H-03", "H-04", "H-05", "H-06", "H-07", "H-08", "H-09",
             "D-01", "D-02", "D-03", "D-04", "D-05", "D-06", "D-07", "D-08", "D-09"]
    allc = dict(cams); allc.update({n["Code"]: n for n in NEW})
    assert set(order) == set(allc), set(order) ^ set(allc)
    p["Cameras"] = [allc[k] for k in order]

    # ---------- notes ----------
    def fa(n): return str(n).translate(str.maketrans("0123456789.", FA + "٫"))
    s = p["Settings"]; days = s["StorageDays"]
    def tb(mbps): return mbps * 10.8 / 1000.0 * days
    racks = {r["Id"]: r for r in p["Racks"]}
    def stats(rid):
        cs = [c for c in p["Cameras"] if c["RackId"] == rid and c["Enabled"]]
        poe = sum(c["PoeWatts"] for c in cs); st = sum(tb(c["BitrateMbps"]) for c in cs)
        return len(cs), poe, st, racks[rid]["PoeBudgetW"]
    n1, w1, t1, _ = stats("rack1"); n2, w2, t2, _ = stats("rack2")
    nh = sum(1 for c in p["Cameras"] if c["Brand"] == "هایک‌ویژن"); nd = sum(1 for c in p["Cameras"] if c["Brand"] == "داهوا")
    tot = len(p["Cameras"])
    print("R1", n1, round(w1, 1), round(t1, 1), "R2", n2, round(w2, 1), round(t2, 1), "total", tot, nh, nd)

    p["ProjectLabel"] = f"پروژه: کافی‌شاپ / رستوران — {fa(tot)} دوربین نسل ۲۰۲۵ — انطباق ۱۰۰٪ با سطوح IEC 62676-4:2025 با احتساب دیوارها و موانع"
    ln = p["LegendNotes"]
    ln[3] = ("دیوارها (۱۸۲ پاره‌خط: دیوارهای ضخیم + پارتیشن‌های نازک آبی + مرز بیرونی)، ۲ ستون و ۲ کانتر بار از روی پلان استخراج و وارد مدل شده‌اند: هر دوربین فقط تا دیوار/ستون/کانتر مقابل خود می‌بیند و پوشش پشت هر دیوار توسط دوربین همان فضا تأمین می‌شود.")
    ln[4] = (f"جمع: {fa(tot)} دوربین ({fa(nh)} هایک‌ویژن + {fa(nd)} داهوا) — همهٔ نواحی با احتساب دیوارها و موانع در سطح لازم ۱۰۰٪ منطبق‌اند (جزئیات: صفحهٔ ۴) — "
             "نواحی سه سالن (سالن ۱، سالن ۲، سالن وسط) بر اساس فضای واقعی کف سالن بین دیوارهای پلان بازتعریف شده‌اند (بدون دیوار، ستون و کانتر) و گوشهٔ جنوب‌شرقی سالن ۲ تا لبهٔ داخلی دیوار مورب اصلاح شده است.")
    sn = p["ScheduleNotes"]
    sn[2] = sn[2] + (" نواحی سه سالن بازبینی و مطابق کف واقعی هر سالن (لبهٔ داخلی دیوارها، بدون ستون/کانتر و با احتساب فرورفتگی ورودی آسانسور در سالن وسط) تعریف شده‌اند.")
    ex = p["ExecNotes"]
    ex[4] = (f"تغذیه: همه دوربین‌ها PoE طبق IEEE 802.3af (حداکثر ۱۲٫۹۵ وات در هر پورت PSE)؛ بار رک R1 برابر {fa(f'{w1:.1f}')} وات از ۳۷۰ وات ({fa(f'{100*w1/370:.1f}')}٪) و رک R2 برابر {fa(f'{w2:.1f}')} وات از ۱۳۵ وات ({fa(f'{100*w2/135:.1f}')}٪، زیر سقف ۸۰٪ بودجه = ۱۰۸ وات) است.")
    ex.append("ورودی اصلی سالن از سمت آسانسور (فرورفتگی غربی سالن وسط) از داخل خود فرورفتگی با H-09 پوشش داده شده است؛ H-08 دهانهٔ نشیمن گوشهٔ شمال‌شرقی سالن ۱ (زیر کانتر بار) و D-09 گوشهٔ شمال‌غربی سالن ۲ (بالای درگاه ورودی از سالن ۱) را پوشش می‌دهند تا سایهٔ ستون ۱ و گوشه‌های پشت کانتر جزیره‌ای بسته شود.")
    sn2 = p["StandardNotes"]
    sn2[7] = (f"ذخیره‌سازی: {fa(f'{days:.0f}')} روز ضبط پیوسته با H.265+؛ نیاز رک R1 حدود {fa(f'{t1:.1f}')} ترابایت و رک R2 حدود {fa(f'{t2:.1f}')} ترابایت که هر دو کمتر از ظرفیت ۲۰ ترابایت (۲ × ۱۰ TB) هر رک است. دوربین‌های فیش‌آی در محاسبهٔ تراکم پیکسل لحاظ نمی‌شوند.")
    return p

if __name__ == "__main__":
    src, dst = sys.argv[1], sys.argv[2]
    p = json.load(open(src, encoding="utf-8"))
    apply_project(p)
    json.dump(p, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("wrote", dst)
