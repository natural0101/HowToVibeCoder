"""Compose 3-panel Cycles OptiX QC sheet (door_aaa_qc.png) and copy to coordinator brain dir."""

import os
import json
import shutil
from PIL import Image, ImageDraw, ImageFont

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\door"
RENDER_DIR = os.path.join(WORK_DIR, "renders")
BRAIN_COPY = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\door_aaa_qc.png"


def main():
    meta_path = os.path.join(WORK_DIR, "door_aaa_meta.json")
    meta = {}
    if os.path.exists(meta_path):
        with open(meta_path, "r", encoding="utf-8") as f:
            meta = json.load(f)

    p1 = Image.open(os.path.join(RENDER_DIR, "panel1_front_hero.png")).convert("RGB")
    p2 = Image.open(os.path.join(RENDER_DIR, "panel2_oblique.png")).convert("RGB")
    p3a = Image.open(os.path.join(RENDER_DIR, "panel3a_lever_macro.png")).convert("RGB")
    p3b = Image.open(os.path.join(RENDER_DIR, "panel3b_reader_macro.png")).convert("RGB")

    pw, ph = p1.size  # 1024 x 1280
    # Compose Panel 3 dual macro stack (632 + 16 + 632 = 1280)
    p3 = Image.new("RGB", (pw, ph), (14, 16, 20))
    p3.paste(p3a, (0, 0))
    p3.paste(p3b, (0, 648))
    p3_dr = ImageDraw.Draw(p3)
    p3_dr.line((0, 639, pw, 639), fill=(176, 140, 74), width=2)

    panels = [
        ("1. FRONT HERO VIEW  |  Full 1.85x2.70m Opening + Stepped Walnut/Brass Architrave", p1),
        ("2. 3/4 OBLIQUE VIEW  |  0.296m Architectural Depth, Hinges, Closer Arm & Vision Glass", p2),
        ("3. HARDWARE CLOSE-UP  |  Top: Brass Lever & Lock  /  Bottom: 1998 Keycard Reader LEDs", p3),
    ]

    pad = 24
    header_h = 78
    label_h = 40
    total_w = pw * 3 + pad * 4
    total_h = header_h + label_h + ph + pad * 2

    sheet = Image.new("RGB", (total_w, total_h), (14, 16, 20))
    dr = ImageDraw.Draw(sheet)

    try:
        font_title = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 30)
        font_sub = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 19)
        font_lbl = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 18)
    except Exception:
        font_title = font_sub = font_lbl = ImageFont.load_default()

    dr.rectangle((0, 0, total_w, header_h), fill=(20, 22, 28))
    dr.line((0, header_h - 1, total_w, header_h - 1), fill=(176, 140, 74), width=2)

    title = "TECH_DOOR_AAA.GLB  —  1998 MOSCOW-CITY ART-DECO SERVICE / TECHNICAL DOOR ASSEMBLY"
    tris = meta.get("triangles", "?")
    sz = meta.get("file_size_mb", "?")
    b = meta.get("bounds_gltf_m", {})
    sub = (
        f"Tris: {tris:,}  |  Size: {sz} MB  |  Embedded PBR: {meta.get('embedded_images', '?')} maps  |  "
        f"Bounds: {b.get('width', '?')}m W x {b.get('height', '?')}m H x {b.get('depth', '?')}m D  |  Origin: Bottom-Center (0,0,0) +Z Forward"
    )
    dr.text((pad, 14), title, fill=(235, 212, 162), font=font_title)
    dr.text((pad, 50), sub, fill=(168, 178, 192), font=font_sub)

    for idx, (label, im) in enumerate(panels):
        x = pad + idx * (pw + pad)
        y_lbl = header_h + 12
        y_img = header_h + label_h + 8
        dr.rectangle((x, y_lbl, x + pw, y_lbl + label_h - 4), fill=(24, 27, 34))
        dr.text((x + 14, y_lbl + 9), label, fill=(224, 206, 168), font=font_lbl)
        sheet.paste(im, (x, y_img))
        dr.rectangle((x - 1, y_img - 1, x + pw, y_img + ph), outline=(74, 66, 50), width=2)

    out_path = os.path.join(WORK_DIR, "door_aaa_qc.png")
    sheet.save(out_path, optimize=True)
    os.makedirs(os.path.dirname(BRAIN_COPY), exist_ok=True)
    shutil.copy2(out_path, BRAIN_COPY)
    print(f"SAVED QC SHEET: {out_path} ({os.path.getsize(out_path)/1024:.1f} KB) + copied to {BRAIN_COPY}")


if __name__ == "__main__":
    main()
