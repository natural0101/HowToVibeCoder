import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

decals_dir = r'source_archive/Decals'
kyc_dir    = r'source_archive/kyc_tex'
fonts_dir  = r'source_archive/Fonts'

F_UNB  = os.path.join(fonts_dir, 'Unbounded-Bold.ttf')
F_ONB  = os.path.join(fonts_dir, 'Onest-ExtraBold.ttf')
F_RUS  = os.path.join(fonts_dir, 'RussoOne-Regular.ttf')
F_CJK  = os.path.join(fonts_dir, 'NotoSansCJKsc-Bold.otf')

def draw_spaced_text(mask_draw, text, font, cx, cy, spacing=0, fill=255):
    widths = [int(mask_draw.textlength(ch, font=font)) for ch in text]
    total_w = sum(widths) + spacing * max(0, len(text) - 1)
    bbox = mask_draw.textbbox((0, 0), text, font=font)
    th = bbox[3] - bbox[1]
    x = int(cx - total_w / 2)
    y = int(cy - th / 2 - bbox[1])
    for ch, w in zip(text, widths):
        mask_draw.text((x, y), ch, font=font, fill=fill)
        x += w + spacing

def paint_gold_text(base_rgba, text, font_path, font_size, cx, cy, spacing=0, shadow_off=(3, 5)):
    im = base_rgba.copy()
    font = ImageFont.truetype(font_path, font_size)
    mask = Image.new('L', im.size, 0)
    md = ImageDraw.Draw(mask)
    draw_spaced_text(md, text, font, cx, cy, spacing=spacing, fill=255)

    # Drop shadow
    sh = Image.new('RGBA', im.size, (0, 0, 0, 0))
    sh.paste((16, 8, 8, 190), shadow_off, mask.filter(ImageFilter.GaussianBlur(3.0)))
    im = Image.alpha_composite(im, sh)

    # Brushed gold vertical gradient matching original brass plaques
    garr = np.zeros((im.height, im.width, 4), dtype=np.uint8)
    y_top = max(0, int(cy - font_size * 0.75))
    y_bot = min(im.height, int(cy + font_size * 0.75))
    span = max(1.0, float(y_bot - y_top))
    for y in range(y_top, y_bot):
        t = np.clip((y - y_top) / span, 0.0, 1.0)
        garr[y, :, 0] = int(248 * (1 - t) + 194 * t)
        garr[y, :, 1] = int(218 * (1 - t) + 148 * t)
        garr[y, :, 2] = int(134 * (1 - t) + 74 * t)
        garr[y, :, 3] = 255
    gold = Image.fromarray(garr, 'RGBA')
    gold.putalpha(mask)
    return Image.alpha_composite(im, gold)

def patch_band(im_rgba, x0, y0, x1, y1, top_sample_y, bot_sample_y, noise_std=1.5, feather=6):
    arr = np.array(im_rgba, dtype=np.float32)
    top_row = arr[top_sample_y[0]:top_sample_y[1], :, :].mean(axis=0)
    bot_row = arr[bot_sample_y[0]:bot_sample_y[1], :, :].mean(axis=0)
    rng = np.random.default_rng(19)
    patch = arr.copy()
    for y in range(y0, y1):
        t = (y - y0) / max(1.0, float(y1 - y0))
        s = t * t * (3.0 - 2.0 * t)
        row = top_row[x0:x1] * (1.0 - s) + bot_row[x0:x1] * s
        if noise_std > 0:
            row[:, :3] = np.clip(row[:, :3] + rng.normal(0, noise_std, (x1 - x0, 1)), 0, 255)
        patch[y, x0:x1] = row
    if feather > 0:
        m = np.zeros((im_rgba.height, im_rgba.width), dtype=np.float32)
        m[y0+feather:y1-feather, x0+feather:x1-feather] = 1.0
        a = (np.array(Image.fromarray((m * 255).astype(np.uint8), 'L').filter(ImageFilter.GaussianBlur(feather)), dtype=np.float32) / 255.0)[:, :, None]
        blended = arr * (1.0 - a) + patch * a
    else:
        blended = patch
    return Image.fromarray(np.clip(blended, 0, 255).astype(np.uint8), 'RGBA')

# ==============================================================================
# 1. decal_arcana_banner (_en / _zh) — HR DEPARTMENT / 人事部门
# ==============================================================================
arc_orig = Image.open(os.path.join(decals_dir, 'decal_arcana_banner.png')).convert('RGBA')
arc_clean = patch_band(arc_orig, 100, 794, 924, 912, (782, 794), (912, 924), noise_std=1.8, feather=8)
paint_gold_text(arc_clean, 'HR DEPARTMENT', F_UNB, 48, 512, 852, spacing=7).convert('RGB').save(os.path.join(decals_dir, 'decal_arcana_banner_en.png'))
paint_gold_text(arc_clean, '人事部门', F_CJK, 68, 512, 848, spacing=22).convert('RGB').save(os.path.join(decals_dir, 'decal_arcana_banner_zh.png'))

# ==============================================================================
# 2. decal_door_tech (_en / _zh) — TECH ROOM / 技术机房
# ==============================================================================
dt = Image.open(os.path.join(decals_dir, 'decal_door_tech.png')).convert('RGBA')
W, H = dt.size
dt_clean = patch_band(dt, int(W*0.08), int(H*0.24), int(W*0.92), int(H*0.76), (int(H*0.16), int(H*0.22)), (int(H*0.78), int(H*0.84)), noise_std=1.0, feather=4)
paint_gold_text(dt_clean, 'TECH ROOM', F_UNB, int(H*0.28), W//2, H//2, spacing=8, shadow_off=(2, 3)).convert('RGB').save(os.path.join(decals_dir, 'decal_door_tech_en.png'))
paint_gold_text(dt_clean, '技术机房', F_CJK, int(H*0.38), W//2, H//2 - 4, spacing=22, shadow_off=(2, 3)).convert('RGB').save(os.path.join(decals_dir, 'decal_door_tech_zh.png'))

# ==============================================================================
# 3. decal_door_service (_en / _zh) — STAFF ONLY / 员工通道
# ==============================================================================
ds = Image.open(os.path.join(decals_dir, 'decal_door_service.png')).convert('RGBA')
W, H = ds.size
ds_clean = patch_band(ds, int(W*0.08), int(H*0.24), int(W*0.92), int(H*0.76), (int(H*0.16), int(H*0.22)), (int(H*0.78), int(H*0.84)), noise_std=1.0, feather=4)
paint_gold_text(ds_clean, 'STAFF ONLY', F_UNB, int(H*0.28), W//2, H//2, spacing=8, shadow_off=(2, 3)).convert('RGB').save(os.path.join(decals_dir, 'decal_door_service_en.png'))
paint_gold_text(ds_clean, '员工通道', F_CJK, int(H*0.38), W//2, H//2 - 4, spacing=22, shadow_off=(2, 3)).convert('RGB').save(os.path.join(decals_dir, 'decal_door_service_zh.png'))

# ==============================================================================
# 4. decal_quarantine_glass (_en / _zh) — CLOSED: QUARANTINE / 封闭：隔离区
# ==============================================================================
qg = Image.open(os.path.join(decals_dir, 'decal_quarantine_glass.png')).convert('RGBA')
W, H = qg.size
# Clean the central text area between the two red warning triangles + subtitle row below
qg_clean = patch_band(qg, int(W*0.155), int(H*0.35), int(W*0.845), int(H*0.54), (int(H*0.26), int(H*0.32)), (int(H*0.68), int(H*0.73)), noise_std=1.6, feather=5)
qg_clean = patch_band(qg_clean, int(W*0.10), int(H*0.54), int(W*0.90), int(H*0.66), (int(H*0.26), int(H*0.32)), (int(H*0.68), int(H*0.73)), noise_std=1.6, feather=5)

def make_quarantine(main_txt, sub_txt, f_main, sz_main, sp_main, f_sub, sz_sub, sp_sub, out_name):
    im = qg_clean.copy()
    # Main yellow-gold title with crisp dark outline/shadow
    fm = ImageFont.truetype(f_main, sz_main)
    mask = Image.new('L', im.size, 0)
    draw_spaced_text(ImageDraw.Draw(mask), main_txt, fm, W//2, int(H*0.445), spacing=sp_main)
    sh = Image.new('RGBA', im.size, (0, 0, 0, 0))
    sh.paste((24, 18, 16, 235), (3, 4), mask.filter(ImageFilter.GaussianBlur(1.2)))
    im = Image.alpha_composite(im, sh)
    fg = Image.new('RGBA', im.size, (246, 206, 108, 255))
    fg.putalpha(mask)
    im = Image.alpha_composite(im, fg)

    # Subtitle cream text
    fs = ImageFont.truetype(f_sub, sz_sub)
    smask = Image.new('L', im.size, 0)
    draw_spaced_text(ImageDraw.Draw(smask), sub_txt, fs, W//2, int(H*0.60), spacing=sp_sub)
    sfg = Image.new('RGBA', im.size, (242, 232, 208, 240))
    sfg.putalpha(smask)
    im = Image.alpha_composite(im, sfg)
    im.save(os.path.join(decals_dir, out_name))

make_quarantine('CLOSED: QUARANTINE', 'RESTRICTED AREA   SECURITY PROTOCOL', F_UNB, int(H*0.092), 2, F_ONB, int(H*0.046), 3, 'decal_quarantine_glass_en.png')
make_quarantine('封闭：隔离区', '限制通行区域   安保协议', F_CJK, int(H*0.135), 14, F_CJK, int(H*0.056), 6, 'decal_quarantine_glass_zh.png')

# ==============================================================================
# 5. kyc_holo_text (_en / _zh) — glowing cyan neon hologram text (transparent RGBA!)
# ==============================================================================
ht = Image.open(os.path.join(kyc_dir, 'tex_holo_kyc_text.png')).convert('RGBA')
W, H = ht.size

def make_holo_text(line1, line2, f1, sz1, f2, sz2, out_name):
    mask = Image.new('L', (W, H), 0)
    md = ImageDraw.Draw(mask)
    draw_spaced_text(md, line1, ImageFont.truetype(f1, sz1), W//2, int(H*0.31), spacing=6)
    draw_spaced_text(md, line2, ImageFont.truetype(f2, sz2), W//2, int(H*0.69), spacing=6)
    # Cyan glow halo matching original tex_holo_kyc_text.png
    glow1 = Image.new('RGBA', (W, H), (70, 224, 255, 255))
    glow1.putalpha(mask.filter(ImageFilter.GaussianBlur(18)))
    glow2 = Image.new('RGBA', (W, H), (140, 242, 255, 255))
    glow2.putalpha(mask.filter(ImageFilter.GaussianBlur(6)))
    core = Image.new('RGBA', (W, H), (255, 255, 255, 255))
    core.putalpha(mask)
    out = Image.alpha_composite(glow1, glow2)
    out = Image.alpha_composite(out, core)
    out.save(os.path.join(decals_dir, out_name))

make_holo_text('KYC', 'FAILED', F_RUS, int(H*0.32), F_RUS, int(H*0.28), 'kyc_holo_text_en.png')
make_holo_text('KYC', '验证失败', F_RUS, int(H*0.32), F_CJK, int(H*0.27), 'kyc_holo_text_zh.png')

# ==============================================================================
# 6. kyc_barricade_front (_en / _zh) — ENTROPIC SEC / 熵能安保
# ==============================================================================
bf = Image.open(os.path.join(kyc_dir, 'tex_barricade_front.png')).convert('RGBA')
W, H = bf.size
bf_clean = patch_band(bf, int(W*0.06), int(H*0.20), int(W*0.94), int(H*0.44), (int(H*0.16), int(H*0.19)), (int(H*0.45), int(H*0.48)), noise_std=2.2, feather=4)

def make_barricade(l1, l2, f1, sz1, f2, sz2, out_name):
    im = bf_clean.copy()
    m1 = Image.new('L', (W, H), 0)
    draw_spaced_text(ImageDraw.Draw(m1), l1, ImageFont.truetype(f1, sz1), W//2, int(H*0.275), spacing=4)
    c1 = Image.new('RGBA', (W, H), (246, 248, 252, 255))
    c1.putalpha(m1)
    im = Image.alpha_composite(im, c1)

    m2 = Image.new('L', (W, H), 0)
    draw_spaced_text(ImageDraw.Draw(m2), l2, ImageFont.truetype(f2, sz2), W//2, int(H*0.395), spacing=4)
    c2 = Image.new('RGBA', (W, H), (240, 118, 42, 255))
    c2.putalpha(m2)
    im = Image.alpha_composite(im, c2)
    im.convert('RGB').save(os.path.join(decals_dir, out_name))

make_barricade('ENTROPIC SEC', 'SECURITY DEPARTMENT', F_RUS, int(H*0.095), F_ONB, int(H*0.044), 'kyc_barricade_front_en.png')
make_barricade('熵能安保', '安全保卫处', F_CJK, int(H*0.115), F_CJK, int(H*0.052), 'kyc_barricade_front_zh.png')

# ==============================================================================
# 7-9. KYC Protest Placards (Tokens / Access / Unban)
# ==============================================================================
def make_placard(src_name, l1, col1, l2, col2, f1, sz1, f2, sz2, out_name):
    im = Image.open(os.path.join(kyc_dir, src_name)).convert('RGBA')
    W, H = im.size
    clean = patch_band(im, int(W*0.08), int(H*0.18), int(W*0.92), int(H*0.84), (int(H*0.12), int(H*0.16)), (int(H*0.85), int(H*0.89)), noise_std=2.5, feather=6)
    if l2:
        m1 = Image.new('L', (W, H), 0)
        draw_spaced_text(ImageDraw.Draw(m1), l1, ImageFont.truetype(f1, sz1), W//2, int(H*0.35), spacing=4)
        c1 = Image.new('RGBA', (W, H), col1); c1.putalpha(m1)
        clean = Image.alpha_composite(clean, c1)
        m2 = Image.new('L', (W, H), 0)
        draw_spaced_text(ImageDraw.Draw(m2), l2, ImageFont.truetype(f2, sz2), W//2, int(H*0.66), spacing=4)
        c2 = Image.new('RGBA', (W, H), col2); c2.putalpha(m2)
        clean = Image.alpha_composite(clean, c2)
    else:
        m1 = Image.new('L', (W, H), 0)
        draw_spaced_text(ImageDraw.Draw(m1), l1, ImageFont.truetype(f1, sz1), W//2, int(H*0.50), spacing=4)
        c1 = Image.new('RGBA', (W, H), col1); c1.putalpha(m1)
        clean = Image.alpha_composite(clean, c1)
    clean.convert('RGB').save(os.path.join(decals_dir, out_name))

INK_D = (24, 22, 24, 255)
RED_D = (196, 36, 32, 255)
make_placard('tex_placard_tokens.png', 'GIVE US', INK_D, 'TOKENS!', RED_D, F_RUS, 122, F_RUS, 134, 'kyc_placard_tokens_en.png')
make_placard('tex_placard_tokens.png', '我们要', INK_D, '算力！', RED_D, F_CJK, 128, F_CJK, 142, 'kyc_placard_tokens_zh.png')
make_placard('tex_placard_access.png', 'ДАЙТЕ', INK_D, 'ДОСТУП!', INK_D, F_RUS, 124, F_RUS, 128, 'kyc_placard_access_ru.png')
make_placard('tex_placard_access.png', '我们要', INK_D, '访问权限', INK_D, F_CJK, 124, F_CJK, 130, 'kyc_placard_access_zh.png')
make_placard('tex_placard_unban.png', 'РАЗБАНЬТЕ!', INK_D, '', INK_D, F_RUS, 118, F_RUS, 118, 'kyc_placard_unban_ru.png')
make_placard('tex_placard_unban.png', '给我解封！', INK_D, '', INK_D, F_CJK, 146, F_CJK, 146, 'kyc_placard_unban_zh.png')

# ==============================================================================
# 10. decal_poster_moscow_city (_en / _zh)
# ==============================================================================
mc = Image.open(os.path.join(decals_dir, 'decal_poster_moscow_city.png')).convert('RGBA')
W, H = mc.size
mc_clean = patch_band(mc, int(W*0.08), int(H*0.885), int(W*0.92), int(H*0.968), (int(H*0.875), int(H*0.884)), (int(H*0.968), int(H*0.976)), noise_std=2.0, feather=3)

def make_mc(l1, l2, f1, sz1, f2, sz2, out_name):
    im = mc_clean.copy()
    m1 = Image.new('L', (W, H), 0)
    draw_spaced_text(ImageDraw.Draw(m1), l1, ImageFont.truetype(f1, sz1), W//2, int(H*0.912), spacing=8)
    c1 = Image.new('RGBA', (W, H), (22, 22, 28, 255)); c1.putalpha(m1)
    im = Image.alpha_composite(im, c1)
    m2 = Image.new('L', (W, H), 0)
    draw_spaced_text(ImageDraw.Draw(m2), l2, ImageFont.truetype(f2, sz2), W//2, int(H*0.948), spacing=6)
    c2 = Image.new('RGBA', (W, H), (178, 36, 44, 255)); c2.putalpha(m2)
    im = Image.alpha_composite(im, c2)
    im.convert('RGB').save(os.path.join(decals_dir, out_name))

make_mc('MOSCOW CITY', 'ENTROPIC TOWER   2026', F_UNB, 42, F_ONB, 22, 'decal_poster_moscow_city_en.png')
make_mc('莫斯科城', '「熵能」大厦   2026', F_CJK, 50, F_CJK, 24, 'decal_poster_moscow_city_zh.png')

# ==============================================================================
# 11. decal_poster_option (_en / _zh)
# ==============================================================================
po = Image.open(os.path.join(decals_dir, 'decal_poster_option.png')).convert('RGBA')
W, H = po.size
po_clean = patch_band(po, int(W*0.10), int(H*0.055), int(W*0.90), int(H*0.088), (int(H*0.045), int(H*0.054)), (int(H*0.098), int(H*0.108)), noise_std=2.0, feather=2)
po_clean = patch_band(po_clean, int(W*0.10), int(H*0.58), int(W*0.90), int(H*0.76), (int(H*0.55), int(H*0.575)), (int(H*0.76), int(H*0.78)), noise_std=2.0, feather=4)
# Black vesting banner text
po_clean = patch_band(po_clean, int(W*0.13), int(H*0.802), int(W*0.87), int(H*0.838), (int(H*0.793), int(H*0.800)), (int(H*0.840), int(H*0.847)), noise_std=0.5, feather=2)
# Footer
po_clean = patch_band(po_clean, int(W*0.12), int(H*0.885), int(W*0.88), int(H*0.916), (int(H*0.872), int(H*0.884)), (int(H*0.918), int(H*0.928)), noise_std=2.0, feather=2)

def make_po(hdr, l1, l2, bar, foot, f_hdr, f_big, f_bar, out_name):
    im = po_clean.copy()
    for txt, fpath, sz, cy, col, sp in [
        (hdr,  f_hdr, 22, int(H*0.072), (30, 26, 24, 255), 4),
        (l1,   f_big, 76, int(H*0.635), (22, 20, 20, 255), 5),
        (l2,   f_big, 74, int(H*0.718), (192, 34, 38, 255), 5),
        (bar,  f_bar, 22, int(H*0.820), (248, 242, 226, 255), 3),
        (foot, f_hdr, 20, int(H*0.901), (34, 30, 28, 255), 4),
    ]:
        m = Image.new('L', (W, H), 0)
        draw_spaced_text(ImageDraw.Draw(m), txt, ImageFont.truetype(fpath, sz), W//2, cy, spacing=sp)
        c = Image.new('RGBA', (W, H), col); c.putalpha(m)
        im = Image.alpha_composite(im, c)
    im.convert('RGB').save(os.path.join(decals_dir, out_name))

make_po('ENTROPIC CORPORATION', 'WORK FOR', 'OPTIONS', '4-YEAR VESTING — BRIGHT FUTURE!', 'MOSCOW CITY   ENTROPIC TOWER   2026', F_ONB, F_UNB, F_ONB, 'decal_poster_option_en.png')
make_po('熵能股份有限公司', '为了期权', '拼命工作', '四年归属期 — 光明未来！', '莫斯科城   「熵能」大厦   2026', F_CJK, F_CJK, F_CJK, 'decal_poster_option_zh.png')

print('Generated ALL 20 localized 3D signage textures (EN & ZH & RU) cleanly!')
