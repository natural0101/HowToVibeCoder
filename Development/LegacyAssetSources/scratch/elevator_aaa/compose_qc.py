import os
import shutil
from PIL import Image, ImageDraw, ImageFont

BASE_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\elevator_aaa"
RENDER_DIR = os.path.join(BASE_DIR, "renders")
FONT_PATH = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Fonts\Unbounded-Bold.ttf"
OUT_QC = os.path.join(BASE_DIR, "elevator_aaa_qc.png")
BRAIN_QC = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\elevator_aaa_qc.png"

panels = [
    ("panel1_hero.png",    "1. FRONT HERO VIEW — TALOS I / TOWER 2000 PORTAL"),
    ("panel2_oblique.png", "2. 3/4 OBLIQUE — 1.1m STEPPED DEPTH, PILASTERS & CONDUITS"),
    ("panel3_crown.png",   "3. CLOSE-UP — SUNBURST DIAL, MARQUEE, SCONCE & AMBER GLASS"),
    ("panel4_doors.png",   "4. CLOSE-UP — RELIEF BRONZE DOORS, THRESHOLD & COMPASS MEDALLION"),
]

W, H = 1280, 800
GAP = 14
sheet = Image.new("RGB", (W * 2 + GAP * 3, H * 2 + GAP * 3), (12, 13, 16))
draw = ImageDraw.Draw(sheet)
font = ImageFont.truetype(FONT_PATH, 19)

for idx, (fn, label) in enumerate(panels):
    im = Image.open(os.path.join(RENDER_DIR, fn)).convert("RGB").resize((W, H), Image.LANCZOS)
    col = idx % 2
    row = idx // 2
    x0 = GAP + col * (W + GAP)
    y0 = GAP + row * (H + GAP)
    sheet.paste(im, (x0, y0))
    # Subtle dark translucent bottom-left label pill
    tb = draw.textbbox((0, 0), label, font=font)
    tw, th = tb[2] - tb[0], tb[3] - tb[1]
    px, py = x0 + 18, y0 + H - th - 26
    draw.rectangle([px - 12, py - 8, px + tw + 14, py + th + 10], fill=(12, 14, 18), outline=(188, 144, 68), width=2)
    draw.text((px - tb[0], py - tb[1]), label, font=font, fill=(242, 206, 132))

sheet.save(OUT_QC, optimize=True)
os.makedirs(os.path.dirname(BRAIN_QC), exist_ok=True)
shutil.copy2(OUT_QC, BRAIN_QC)
print(f"Saved 4-panel QC sheet: {OUT_QC} ({sheet.size}) -> copied to {BRAIN_QC}")
