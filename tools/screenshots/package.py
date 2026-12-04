#!/usr/bin/env python3
"""Packages the Arabic screenshots for the presentation team: folders per kind, a captions table (opens in Excel),
a short bilingual README and one zip file. Input: OUT (capture-ar.mjs + frame.mjs output).
Output: DEST_ROOT/<brand>-screenshots-ar/ and the same as .zip (or DEST, if set)."""
import csv
import json
import os
import shutil
import zipfile

OUT = os.environ.get("OUT", "/out")
brand = json.load(open(f"{OUT}/brand.json", encoding="utf-8"))
DEST = os.environ.get("DEST") or f"{os.environ.get('DEST_ROOT', '/dest-root')}/{brand['brand']}-screenshots-ar"
captions = json.load(open(f"{OUT}/captions.json", encoding="utf-8"))

shutil.rmtree(DEST, ignore_errors=True)
for src, dst in [("raw/mobile", "mobile"), ("raw/portal", "portal"), ("framed/mobile", "mobile-framed"), ("framed/portal", "portal-framed")]:
    shutil.copytree(f"{OUT}/{src}", f"{DEST}/{dst}")
for sheet in ("overview-mobile.png", "overview-portal.png"):
    shutil.copy(f"{OUT}/{sheet}", f"{DEST}/{sheet}")

with open(f"{DEST}/captions.csv", "w", newline="", encoding="utf-8-sig") as fh:
    w = csv.writer(fh)
    w.writerow(["المجموعة / Group", "الملف / File", "العنوان بالعربية", "English title"])
    for c in captions:
        w.writerow(["تطبيق المواطن / Citizen app" if c["group"] == "mobile" else "البوابات / Portals", c["file"], c["ar"], c["en"]])

mobile = sum(1 for c in captions if c["group"] == "mobile")
portal = len(captions) - mobile
with open(f"{DEST}/README.txt", "w", encoding="utf-8-sig") as fh:
    fh.write(f"""لقطات شاشة {brand['nameAr']} – النسخة العربية
=================================
تطبيق المواطن ({mobile} لقطة) وبوابات المنصة ({portal} لقطة)، باللغة العربية.

mobile/           لقطات الهاتف بدقة 1170×2532
mobile-framed/    اللقطات نفسها داخل إطار هاتف بخلفية شفافة، جاهزة للعرض التقديمي
portal/           لقطات البوابة بدقة 2880×1800
portal-framed/    اللقطات نفسها داخل إطار متصفح بخلفية شفافة
overview-*.png    صفحة استعراض لكل مجموعة مع العناوين
captions.csv      عنوان كل لقطة بالعربية والإنجليزية (يفتح في Excel)

جميع البيانات افتراضية (بيئة تجريبية). المنصة مقترحة ولا يُقصد بها أي ربط فعلي بجهات حكومية أو شركات تأمين أو مستشفيات أو أي اعتماد رسمي.

{brand['nameEn']} screenshots – Arabic version
Citizen app ({mobile}) and platform portals ({portal}), in Arabic.
mobile/ 1170×2532 · mobile-framed/ in a phone frame, transparent background · portal/ 2880×1800 ·
portal-framed/ in a browser frame, transparent background · overview-*.png contact sheets · captions.csv titles (Arabic, English).
All data is synthetic (demonstration environment). Proposed platform: no real government, insurer or hospital
connectivity or endorsement is implied.
""")

zip_path = f"{DEST}.zip"
if os.path.exists(zip_path):
    os.remove(zip_path)
root = os.path.basename(DEST)
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
    for folder, _, files in os.walk(DEST):
        for f in sorted(files):
            full = os.path.join(folder, f)
            z.write(full, os.path.join(root, os.path.relpath(full, DEST)))
print(f"{len(captions)} screenshots ({mobile} mobile, {portal} portal) → {DEST} and {zip_path} ({os.path.getsize(zip_path) / 1e6:.0f} MB)")
