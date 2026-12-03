import os
import shutil
from PIL import Image, ImageDraw, ImageFont

BASE_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\reception"
RENDER_DIR = os.path.join(BASE_DIR, "renders")
FONT_PATH = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Fonts\Unbounded-Bold.ttf"
OUT_QC = os.path.join(BASE_DIR, "reception_aaa_qc.png")
BRAIN_QC = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\reception_aaa_qc.png"

GAP = 14
BW, BH = 1280, 840
TW = BW * 2 + GAP
TH = int(round(TW * (840 / 1920)))

sheet = Image.new("RGB", (TW + GAP * 2, TH + BH + GAP * 3), (12, 13, 16))
draw = ImageDraw.Draw(sheet)
font = ImageFont.truetype(FONT_PATH, 20)


def paste_panel(fn, x0, y0, w, h, label):
    im = Image.open(os.path.join(RENDER_DIR, fn)).convert("RGB").resize((w, h), Image.LANCZOS)
    sheet.paste(im, (x0, y0))
    draw.rectangle([x0, y0, x0 + w - 1, y0 + h - 1], outline=(58, 48, 34), width=1)
    tb = draw.textbbox((0, 0), label, font=font)
    tw, th = tb[2] - tb[0], tb[3] - tb[1]
    px, py = x0 + 20, y0 + h - th - 26
    draw.rectangle([px - 12, py - 8, px + tw + 14, py + th + 10], fill=(12, 14, 18), outline=(192, 148, 72), width=2)
    draw.text((px - tb[0], py - tb[1]), label, font=font, fill=(244, 210, 138))


paste_panel(
    "panel1_hero.png", GAP, GAP, TW, TH,
    "1. FRONT HERO — ASSEMBLED WITH TAROT TABLE & VERONIKA (ZERO CLIPPING)"
)
paste_panel(
    "panel2_oblique.png", GAP, GAP * 2 + TH, BW, BH,
    "2. 3/4 OBLIQUE — MARBLE BEVELS, WALNUT REEDING, BRASS ART-DECO & 1998 PHONE"
)
paste_panel(
    "panel3_closeup.png", GAP * 2 + BW, GAP * 2 + TH, BW, BH,
    "3. CLOSE-UP — EMERALD GLASS BANKER'S LAMP, HR / ТАРО & EXECUTIVE PROPS"
)

sheet.save(OUT_QC, optimize=True)
os.makedirs(os.path.dirname(BRAIN_QC), exist_ok=True)
shutil.copy2(OUT_QC, BRAIN_QC)
print(f"Saved 3-panel QC sheet: {OUT_QC} ({sheet.size}) -> copied to {BRAIN_QC}")
