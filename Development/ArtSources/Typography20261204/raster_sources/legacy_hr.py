import os
from PIL import Image, ImageDraw, ImageFont

decals_dir = r'source_archive/Decals'
scratch_dir = r'source_archive/scratch'
fonts_dir = r'source_archive/Fonts'

# 1. Fix quarantine glass decals (RU, EN, ZH): make inner banner fully opaque (alpha=255)
#    so back-facing 180-deg RawImage cannot bleed mirrored text through the glass!
for fn in ['decal_quarantine_glass.png', 'decal_quarantine_glass_en.png', 'decal_quarantine_glass_zh.png']:
    path = os.path.join(decals_dir, fn)
    im = Image.open(path).convert('RGBA')
    w, h = im.size
    px = im.load()
    # Inside the banner rectangle (between outer transparent edges), boost any semi-opaque interior pixel to 255
    for y in range(36, h - 36):
        for x in range(28, w - 28):
            r, g, b, a = px[x, y]
            if a > 80:
                px[x, y] = (r, g, b, 255)
    im.save(path)
    print(f'Quarantine alpha sealed: {fn} center_a={im.getpixel((w//2, h//2))[3]}')

# 2. Generate localized HR / TAROT brass nameplate albedo + emissive (EN & ZH)
albedo_src = Image.open(os.path.join(scratch_dir, 'extracted_nameplate_albedo.png')).convert('RGB')
w, h = albedo_src.size  # 2048 x 512

# Sample clean brushed-dark-metal background strip (from y=90..420, x=320..410, avoiding diamonds at x~240 & x~1800)
# Even cleaner: copy horizontal rows from x=310..415 (pure brushed dark metal with zero text/diamonds) across x=320..1720
clean_bg = albedo_src.copy()
strip = albedo_src.crop((320, 88, 420, 424))  # 100px wide pure horizontal grain
for x in range(320, 1730, 100):
    bw = min(100, 1730 - x)
    clean_bg.paste(strip.crop((0, 0, bw, 424 - 88)), (x, 88))

# Sample exact brass letter color from original albedo & emissive
em_src = Image.open(os.path.join(scratch_dir, 'extracted_nameplate_emissive.png')).convert('RGB')
# Find brightest brass pixel in original text area
brass_color = (232, 189, 102)
em_color = (102, 74, 30)

font_en = ImageFont.truetype(os.path.join(fonts_dir, 'Onest-ExtraBold.ttf'), 205)
font_zh = ImageFont.truetype(os.path.join(fonts_dir, 'NotoSansCJKsc-Bold.otf'), 190)

specs = [
    ('en', 'HR / TAROT', font_en),
    ('zh', '人事 / 塔罗', font_zh),
]

for code, text, font in specs:
    albedo = clean_bg.copy()
    emissive = Image.new('RGB', (w, h), (0, 0, 0))
    da = ImageDraw.Draw(albedo)
    de = ImageDraw.Draw(emissive)

    bbox = da.textbbox((0, 0), text, font=font)
    tw = bbox[2] - bbox[0]
    th = bbox[3] - bbox[1]
    tx = (w - tw) // 2 - bbox[0]
    ty = (h - th) // 2 - bbox[1] - 4

    da.text((tx, ty), text, font=font, fill=brass_color)
    de.text((tx, ty), text, font=font, fill=em_color)

    out_a = os.path.join(decals_dir, f'hr_nameplate_{code}.png')
    out_e = os.path.join(decals_dir, f'hr_nameplate_em_{code}.png')
    albedo.save(out_a)
    emissive.save(out_e)
    print(f'Generated {out_a} & {out_e}')
