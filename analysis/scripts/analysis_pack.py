# -*- coding: utf-8 -*-
"""تولید و مونتاژ پوشهٔ analysis/ (گزارش MD/HTML/PDF + داده + نقشه‌ها + نمونه + اسکریپت‌ها)
اجرا: python -I _work/analysis_pack.py
"""
import io, json, os, shutil, subprocess, sys

BASE = "C:/Users/admin/Desktop/sky-kazemi/"
OUT = BASE + "analysis/"
VERSION = "1.1.0"

# ۱) ساخت گزارش (MD + HTML + PDF)
r = subprocess.run([sys.executable, "-I", BASE + "_work/analysis_report.py"], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=400)
out = r.stdout.decode("utf-8", "replace")
for ln in out.splitlines():
    if ln.startswith(("html:", "md:", "pdf:", "PDF NOT", "chrome exit")):
        print(ln)
if r.returncode != 0 or "pdf:" not in out:
    print(out[-1500:])
    sys.exit(1)

for d in ("data", "sample", "scripts", "inputs"):
    os.makedirs(OUT + d, exist_ok=True)

# ۲) HTML خودبسنده
shutil.copyfile(BASE + "_work/analysis/report.html", OUT + "تحلیل-بازبینی-سالن‌ها.html")

# ۳) دادهٔ کامل
src = json.load(open(BASE + "_work/analysis/coverage.json", encoding="utf-8"))
data = {"meta": {"title": "تحلیل بازبینی سالن‌های رستوران و جانمایی جدید دوربین‌ها", "version": VERSION, "date": "2026-12-26",
                 "date_fa": "۵ دی ۱۴۰۵", "standard": "IEC 62676-4:2025", "sample_step_m": 0.1,
                 "note": src["meta"]},
        "before": src["before"], "after": src["after"], "changes": src["changes"], "selftest": src["selftest"]}
io.open(OUT + "data/coverage-before-after.json", "w", encoding="utf-8", newline="\n").write(json.dumps(data, ensure_ascii=False, indent=1))

# ۴) نمونه و گزارش نمونه
shutil.copyfile(BASE + "CctvStudio/sample/sample-project.json", OUT + "sample/sample-project.json")
shutil.copyfile(BASE + "_work/selftest_after/گزارش-نمونه.pdf", OUT + "گزارش-نمونه.pdf")

# ۵) اسکریپت‌های بازتولید و ورودی‌ها
for f in ("halls_engine.py", "halls_zones.py", "halls_finalize.py", "analysis_data.py", "analysis_report.py", "make_sample.py", "analysis_pack.py"):
    shutil.copyfile(BASE + "_work/" + f, OUT + "scripts/" + f)
shutil.copyfile(BASE + "_work/halls/candidate.json", OUT + "inputs/before-15cam.json")
shutil.copyfile(BASE + "_work/halls/zones.json", OUT + "inputs/zones.json")

# ۶) README پوشهٔ تحلیل
readme = """# تحلیل بازبینی سالن‌های رستوران و جانمایی جدید دوربین‌ها — نسخهٔ ۱٫۱٫۰

این پوشه همراه **بستهٔ سورس** (`CctvStudio-1.1.0-source.zip`) و به‌صورت **بستهٔ تحلیل** جداگانه (`CctvStudio-1.1.0-analysis.zip`) منتشر می‌شود.

## فهرست فایل‌ها

| فایل | توضیح |
|---|---|
| `تحلیل-بازبینی-سالن‌ها.pdf` | گزارش کامل ۱۰ صفحه‌ای (قبل/بعد، جدول‌ها، نقشه‌ها) — برای چاپ و ارائه |
| `تحلیل-بازبینی-سالن‌ها.html` | همان گزارش به‌صورت HTML خودبسنده (تصاویر داخل فایل) — در مرورگر باز شود |
| `تحلیل-بازبینی-سالن‌ها.md` | متن گزارش به Markdown (تصاویر با مسیر `maps/`) |
| `data/coverage-before-after.json` | دادهٔ کامل: آمار ناحیه‌ها قبل/بعد، خوشه‌های نقاط کور، آمار هر دوربین، تغییرات، خروجی رک‌ها |
| `maps/before-*.png` و `maps/after-*.png` | ۱۲ نقشهٔ پوشش قبل و بعد (نمای کلی، ورودی سمت آسانسور، سالن ۲، گوشهٔ شمال‌شرقی سالن ۱، برآمدگی جنوبی سالن وسط) + فایل `*.png.txt` آمار هر نقشه |
| `sample/sample-project.json` | پروژهٔ نمونهٔ نهایی (۱۸ دوربین، ۲ رک، ۶ ناحیه، ۱۸۲ دیوار، ۴ مانع) |
| `گزارش-نمونه.pdf` | گزارش چهارصفحه‌ای A3 خود برنامه برای جانمایی جدید |
| `scripts/` | اسکریپت‌های بازتولید: `halls_engine.py` (موتور پایتونی پوشش)، `halls_zones.py` (ساخت نواحی از کف واقعی)، `halls_finalize.py` (اعمال نواحی و دوربین‌های جدید)، `analysis_data.py` (دادهٔ قبل/بعد)، `analysis_report.py` (گزارش)، `analysis_pack.py` (مونتاژ همین پوشه)، `make_sample.py` (پروژهٔ نمونه) |
| `inputs/before-15cam.json` | پروژهٔ «قبل»: چیدمان ۱۵ دوربینهٔ نسخهٔ ۱٫۰٫۰ روی نواحی بازتعریف‌شده (مبنای ستون‌های «قبل») |
| `inputs/zones.json` | هندسهٔ نواحی استخراج‌شده از کف واقعی سالن‌ها و دیوارهای مرزی |

## خلاصهٔ نتیجه

- ناحیه‌های سه سالن از کف واقعی بازتعریف شد: سالن ۱ ۳۳٫۰ ← ۴۱٫۴ m²، سالن ۲ ۱۹٫۹ ← ۳۸٫۶ m²، سالن وسط ۵۵٫۰ ← ۶۶٫۷ m².
- همان ۱۵ دوربین قبلی روی کف واقعی فقط ۹۸٫۲۷٪ پوشش داشتند (۲۸۴ نمونهٔ کور: سالن ۱ ۶۲، سالن ۲ ۲۰۸، سالن وسط ۱۴).
- سه دوربین جدید H-08، H-09 (داخل فرورفتگی ورودی سمت آسانسور) و D-09 + اصلاح زاویهٔ H-05، D-02، D-03 و جابه‌جایی D-08 → هر شش ناحیه ۱۰۰٪ پوشش و ۱۰۰٪ انطباق سطح (۱۶۴۱۷ نمونه، گام ۰٫۱ متر).
- رک R1: ۹ دوربین، ۸۷٫۹/۳۷۰ وات، ۱۵٫۶/۲۰ ترابایت؛ رک R2: ۹ دوربین، ۱۰۱٫۴/۱۳۵ وات (۷۵٫۱٪، زیر سقف ۸۰٪)، ۱۶٫۸/۲۰ ترابایت؛ بدون هشدار.

## بازتولید

اسکریپت‌ها مسیرهای مطلق پوشهٔ کاری توسعه (`C:/Users/admin/Desktop/sky-kazemi`) را دارند؛ برای اجرای مجدد در همان پوشه قرار بگیرند (مسیر `ROOT`/`BASE` در ابتدای هر فایل قابل تغییر است):

```powershell
python -I _work\\analysis_data.py      # دادهٔ قبل/بعد → _work/analysis/coverage.json
python -I _work\\analysis_report.py    # گزارش MD + HTML + PDF → analysis/
python -I _work\\analysis_pack.py      # مونتاژ کامل پوشهٔ analysis/
python -I _work\\make_dist.py          # بسته‌بندی dist/
```
"""
io.open(OUT + "README.md", "w", encoding="utf-8", newline="\n").write(readme)

tot = 0
for root, dirs, files in os.walk(OUT):
    for f in files:
        tot += os.path.getsize(os.path.join(root, f))
print("analysis files:", sum(len(fs) for _, _, fs in os.walk(OUT)), "bytes:", tot)
for root, dirs, files in os.walk(OUT):
    dirs.sort()
    for f in sorted(files):
        print("  ", os.path.relpath(os.path.join(root, f), OUT).replace("\\", "/"), os.path.getsize(os.path.join(root, f)))
