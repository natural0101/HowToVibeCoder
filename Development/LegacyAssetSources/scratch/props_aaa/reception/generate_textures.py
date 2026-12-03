import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

BASE_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\reception"
OUT_DIR = os.path.join(BASE_DIR, "textures")
FONT_PATH = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Fonts\Unbounded-Bold.ttf"
os.makedirs(OUT_DIR, exist_ok=True)


def value_noise_2d(h, w, grid_h, grid_w, seed=0):
    rng = np.random.default_rng(seed)
    g = rng.random((grid_h, grid_w), dtype=np.float32)
    padded = np.pad(g, ((0, 1), (0, 1)), mode="wrap")
    ys = np.linspace(0, grid_h, h, endpoint=False, dtype=np.float32)
    xs = np.linspace(0, grid_w, w, endpoint=False, dtype=np.float32)
    yi = np.floor(ys).astype(np.int32)
    xi = np.floor(xs).astype(np.int32)
    yf = (ys - yi)[:, None]
    xf = (xs - xi)[None, :]
    yf = yf * yf * yf * (yf * (yf * 6 - 15) + 10)
    xf = xf * xf * xf * (xf * (xf * 6 - 15) + 10)
    v00 = padded[yi[:, None], xi[None, :]]
    v10 = padded[yi[:, None], xi[None, :] + 1]
    v01 = padded[yi[:, None] + 1, xi[None, :]]
    v11 = padded[yi[:, None] + 1, xi[None, :] + 1]
    top = v00 * (1 - xf) + v10 * xf
    bot = v01 * (1 - xf) + v11 * xf
    return top * (1 - yf) + bot * yf


def fbm_2d(h, w, base_grid=6, octaves=5, seed=0):
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 0.5
    tot = 0.0
    for o in range(octaves):
        gh = min(h // 2, base_grid * (2 ** o))
        gw = min(w // 2, base_grid * (2 ** o))
        acc += amp * value_noise_2d(h, w, gh, gw, seed=seed + o * 37)
        tot += amp
        amp *= 0.5
    return acc / tot


def height_to_normal(height, strength=2.0):
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nz = np.ones_like(height)
    norm = np.sqrt(dx * dx + dy * dy + nz * nz) + 1e-8
    nx = (-dx / norm) * 0.5 + 0.5
    ny = (dy / norm) * 0.5 + 0.5  # OpenGL +Y up for glTF 2.0
    nz = (nz / norm) * 0.5 + 0.5
    rgb = np.stack([nx, ny, nz], axis=-1)
    return Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8), mode="RGB")


def save_rgb(arr, name):
    Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(OUT_DIR, name), optimize=True
    )


def save_gray(arr, name):
    Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8), mode="L").save(
        os.path.join(OUT_DIR, name), optimize=True
    )


def gen_obsidian_marble(size=2048):
    """Veined black-and-gold Nero Marquina obsidian marble, Roughness 0.16..0.28."""
    print("Generating obsidian_marble 2K (black-and-gold veined, R=0.16..0.28)...")
    n1 = fbm_2d(size, size, base_grid=4, octaves=6, seed=111)
    n2 = fbm_2d(size, size, base_grid=7, octaves=6, seed=222)
    n3 = fbm_2d(size, size, base_grid=14, octaves=5, seed=333)

    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    warp1 = (x * 3.0 + y * 2.0) * math.pi * 2.0 + (n1 - 0.5) * 11.5 + (n2 - 0.5) * 4.2
    vein_silver = np.power(1.0 - np.abs(np.sin(warp1)), 36.0) * np.clip((n3 - 0.28) * 1.9, 0.18, 1.0)

    warp2 = (x * 2.0 - y * 3.0) * math.pi * 2.0 + (n2 - 0.5) * 10.0 + (n3 - 0.5) * 3.0
    vein_gold = np.power(1.0 - np.abs(np.sin(warp2)), 30.0) * np.clip((n1 - 0.32) * 2.6, 0.12, 1.0)
    vein_gold_fine = np.power(1.0 - np.abs(np.sin(warp2 * 2.0 + 0.6)), 52.0) * np.clip((n2 - 0.35) * 2.4, 0.0, 1.0)

    smoky = np.power(1.0 - np.abs(np.sin(warp1 * 0.5 + 1.1)), 5.0) * 0.18

    # Deep polished obsidian base #111318 with golden-amber and cool mineral filaments
    r = 0.055 + n1 * 0.022 + smoky * 0.028 + vein_silver * 0.16 + vein_gold * 0.42 + vein_gold_fine * 0.34
    g = 0.060 + n1 * 0.024 + smoky * 0.030 + vein_silver * 0.17 + vein_gold * 0.30 + vein_gold_fine * 0.24
    b = 0.074 + n1 * 0.028 + smoky * 0.036 + vein_silver * 0.19 + vein_gold * 0.11 + vein_gold_fine * 0.08
    save_rgb(np.stack([r, g, b], axis=-1), "obsidian_albedo.png")

    # Specular reflection-ready roughness strictly in 0.16..0.28
    rough = 0.165 + n3 * 0.065 + vein_silver * 0.045 + vein_gold * 0.035 + smoky * 0.025
    rough = np.clip(rough, 0.16, 0.28)
    save_gray(rough, "obsidian_roughness.png")

    height = n3 * 0.18 - vein_silver * 0.30 - vein_gold * 0.28 - vein_gold_fine * 0.22
    height_to_normal(height, strength=1.25).save(os.path.join(OUT_DIR, "obsidian_normal.png"), optimize=True)


def gen_quarter_sawn_walnut(size=2048):
    """Rich quarter-sawn dark walnut wood with tight ribbon figure and lacquered satin finish."""
    print("Generating quarter_sawn_walnut 2K...")
    n1 = fbm_2d(size, size, base_grid=6, octaves=5, seed=811)
    n2 = fbm_2d(size, size, base_grid=16, octaves=5, seed=812)
    # Quarter-sawn wood has straight, vertical rhythmic ribbon bands with gentle organic wave
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    ribbon = 0.5 + 0.5 * np.sin((x * 14.0 + (n1 - 0.5) * 1.4) * math.pi * 2.0)
    fine_grain = 0.5 + 0.5 * np.sin((x * 58.0 + (n1 - 0.5) * 4.2 + np.sin(y * math.pi * 2.0) * 0.22) * math.pi * 2.0)
    pores = value_noise_2d(size, size, 24, 512, seed=813)
    medullary = value_noise_2d(size, size, 128, 32, seed=814)  # subtle quarter-sawn ray fleck

    tone = 0.45 * ribbon + 0.55 * fine_grain
    r = 0.145 + tone * 0.125 + (medullary - 0.5) * 0.026 + (n2 - 0.5) * 0.032 - (1.0 - pores) * 0.034
    g = 0.078 + tone * 0.072 + (medullary - 0.5) * 0.015 + (n2 - 0.5) * 0.020 - (1.0 - pores) * 0.020
    b = 0.044 + tone * 0.038 + (medullary - 0.5) * 0.008 + (n2 - 0.5) * 0.012 - (1.0 - pores) * 0.012
    save_rgb(np.stack([r, g, b], axis=-1), "walnut_albedo.png")

    rough = np.clip(0.22 + (1.0 - fine_grain) * 0.09 + (1.0 - pores) * 0.09 + n2 * 0.04, 0.20, 0.42)
    save_gray(rough, "walnut_roughness.png")

    height = fine_grain * 0.22 + pores * 0.38 + ribbon * 0.12
    height_to_normal(height, strength=1.55).save(os.path.join(OUT_DIR, "walnut_normal.png"), optimize=True)


def gen_brushed_metal(prefix, base_rgb, rough_range, size=2048, seed=600, vertical=True):
    print(f"Generating {prefix} {size}px...")
    rng = np.random.default_rng(seed)
    if vertical:
        streak_1d = rng.normal(0.0, 1.0, (1, size)).astype(np.float32)
        streak_long = value_noise_2d(size, size, 12, size // 2, seed=seed + 1)
        streak = 0.55 * streak_long + 0.45 * (0.5 + 0.18 * np.repeat(streak_1d, size, axis=0))
    else:
        streak_1d = rng.normal(0.0, 1.0, (size, 1)).astype(np.float32)
        streak_long = value_noise_2d(size, size, size // 2, 12, seed=seed + 1)
        streak = 0.55 * streak_long + 0.45 * (0.5 + 0.18 * np.repeat(streak_1d, size, axis=1))
    patina = fbm_2d(size, size, base_grid=6, octaves=5, seed=seed + 2)

    br, bg, bb = base_rgb
    var = (patina - 0.5) * 0.13 + (streak - 0.5) * 0.08
    r = np.clip(br * (1.0 + var), 0.0, 1.0)
    g = np.clip(bg * (1.0 + var * 0.95), 0.0, 1.0)
    b = np.clip(bb * (1.0 + var * 0.85), 0.0, 1.0)
    save_rgb(np.stack([r, g, b], axis=-1), f"{prefix}_albedo.png")

    rmin, rmax = rough_range
    rough = rmin + (rmax - rmin) * np.clip(0.55 * patina + 0.45 * streak, 0.0, 1.0)
    save_gray(rough, f"{prefix}_roughness.png")
    height_to_normal(streak * 0.45 + patina * 0.25, strength=1.15).save(
        os.path.join(OUT_DIR, f"{prefix}_normal.png"), optimize=True
    )


def gen_emerald_banker_glass(size=1024):
    """Translucent cased emerald-green glass shade with warm emerald-gold interior glow."""
    print("Generating emerald_glass 1K...")
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    n1 = fbm_2d(size, size, base_grid=8, octaves=4, seed=921)
    # UV layout on shade: u = along shade width [0..1], v = from bottom rim (0) over top dome (0.5) to back rim (1)
    # Center-bulb transmission peaks near u=0.5, v=0.35..0.65 (crown/center closest to bulb)
    du = (x - 0.5) / 0.5
    dv = (y - 0.48) / 0.52
    bulb_core = np.exp(-(du * du * 1.35 + dv * dv * 1.15))
    rim_dark = np.clip(1.0 - 0.55 * (du * du * 0.7 + dv * dv * 0.8), 0.35, 1.0)

    # Rich jewel emerald albedo (deep forest emerald at edges -> luminous emerald-jade over bulb)
    r = np.clip(0.03 + bulb_core * 0.16 + (n1 - 0.5) * 0.02, 0.01, 0.32)
    g = np.clip(0.24 * rim_dark + bulb_core * 0.48 + (n1 - 0.5) * 0.04, 0.10, 0.82)
    b = np.clip(0.11 * rim_dark + bulb_core * 0.14 + (n1 - 0.5) * 0.02, 0.04, 0.34)
    save_rgb(np.stack([r, g, b], axis=-1), "emerald_glass_albedo.png")

    # Warm emerald-gold interior transmitted glow
    er = np.clip(0.06 + bulb_core * 0.52, 0.03, 0.65)
    eg = np.clip(0.32 * rim_dark + bulb_core * 0.72, 0.14, 1.00)
    eb = np.clip(0.10 * rim_dark + bulb_core * 0.16, 0.05, 0.30)
    save_rgb(np.stack([er, eg, eb], axis=-1), "emerald_glass_emissive.png")

    # Glossy hand-blown cased glass roughness 0.07..0.14
    rough = np.clip(0.08 + n1 * 0.055, 0.07, 0.15)
    save_gray(rough, "emerald_glass_roughness.png")
    height_to_normal(n1 * 0.35, strength=0.35).save(os.path.join(OUT_DIR, "emerald_glass_normal.png"), optimize=True)


def gen_leather_blotter(size=1024):
    """Executive deep espresso-oxblood pebbled leather desk blotter with gold-tooled border."""
    print("Generating leather_blotter 1K...")
    n_peb = value_noise_2d(size, size, 128, 128, seed=701)
    n_med = fbm_2d(size, size, base_grid=10, octaves=5, seed=702)

    # Rich dark oxblood-espresso leather
    r = 0.145 + n_med * 0.055 + (n_peb - 0.5) * 0.024
    g = 0.042 + n_med * 0.022 + (n_peb - 0.5) * 0.012
    b = 0.038 + n_med * 0.018 + (n_peb - 0.5) * 0.010

    rgb = np.clip(np.stack([r, g, b], axis=-1) * 255, 0, 255).astype(np.uint8)
    img = Image.fromarray(rgb, mode="RGB")
    draw = ImageDraw.Draw(img)
    # Subtle embossed gold-leaf Art-Deco perimeter line & corner rule
    m1 = 44
    m2 = 58
    draw.rectangle([m1, m1, size - m1, size - m1], outline=(186, 146, 76), width=4)
    draw.rectangle([m2, m2, size - m2, size - m2], outline=(128, 96, 48), width=2)
    img.save(os.path.join(OUT_DIR, "leather_albedo.png"), optimize=True)

    rough = np.clip(0.40 + n_med * 0.14 + (1.0 - n_peb) * 0.08, 0.34, 0.64)
    save_gray(rough, "leather_roughness.png")
    height_to_normal(n_peb * 0.55 + n_med * 0.25, strength=1.8).save(
        os.path.join(OUT_DIR, "leather_normal.png"), optimize=True
    )


def gen_manila_folder(size=1024):
    """Authentic 1998 buff manila HR dossier folder with subtle fiber grain & Cyrillic stamp."""
    print("Generating manila_folder 1K...")
    n1 = fbm_2d(size, size, base_grid=12, octaves=5, seed=741)
    n2 = value_noise_2d(size, size, 192, 192, seed=742)
    r = 0.78 + (n1 - 0.5) * 0.07 + (n2 - 0.5) * 0.03
    g = 0.67 + (n1 - 0.5) * 0.06 + (n2 - 0.5) * 0.03
    b = 0.46 + (n1 - 0.5) * 0.05 + (n2 - 0.5) * 0.025
    img = Image.fromarray(np.clip(np.stack([r, g, b], axis=-1) * 255, 0, 255).astype(np.uint8), mode="RGB")
    draw = ImageDraw.Draw(img)

    # Classic office dossier rulings + crisp Cyrillic HR header
    ink = (54, 46, 38)
    red_stamp = (146, 32, 34)
    draw.rectangle([90, 120, size - 90, size - 120], outline=(112, 96, 72), width=3)
    draw.line([(140, 290), (size - 140, 290)], fill=ink, width=3)
    draw.line([(140, 440), (size - 140, 440)], fill=(104, 92, 74), width=2)
    draw.line([(140, 520), (size - 140, 520)], fill=(104, 92, 74), width=2)
    draw.line([(140, 600), (size - 140, 600)], fill=(104, 92, 74), width=2)

    try:
        f_title = ImageFont.truetype(FONT_PATH, 46)
        f_sub = ImageFont.truetype(FONT_PATH, 26)
        f_stamp = ImageFont.truetype(FONT_PATH, 28)
    except Exception:
        f_title = f_sub = f_stamp = ImageFont.load_default()

    draw.text((150, 195), "ЛИЧНОЕ ДЕЛО", font=f_title, fill=ink)
    draw.text((150, 320), "ОТДЕЛ КАДРОВ • 1998", font=f_sub, fill=(84, 72, 56))
    # Subtle tilted red HR archive stamp box
    stamp_img = Image.new("RGBA", (420, 110), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stamp_img)
    sd.rectangle([6, 6, 414, 104], outline=(*red_stamp, 190), width=5)
    sd.text((34, 34), "HR • ТАРО №01", font=f_stamp, fill=(*red_stamp, 195))
    stamp_rot = stamp_img.rotate(11, expand=True, resample=Image.BICUBIC)
    img.paste(stamp_rot, (460, 650), stamp_rot)

    img.save(os.path.join(OUT_DIR, "manila_albedo.png"), optimize=True)
    save_gray(np.clip(0.68 + n1 * 0.14 + (n2 - 0.5) * 0.06, 0.58, 0.86), "manila_roughness.png")
    height_to_normal(n2 * 0.4 + n1 * 0.2, strength=0.85).save(
        os.path.join(OUT_DIR, "manila_normal.png"), optimize=True
    )


def gen_nameplate_hr_taro():
    """2K engraved antique-brass & obsidian nameplate plaque: 'HR / ТАРО'."""
    print("Generating nameplate HR / ТАРО 2048x512...")
    W, H = 2048, 512
    # Deep patinated dark-bronze/obsidian brushed face with raised brushed-brass lettering & Art-Deco border
    n_pat = fbm_2d(H, W, base_grid=6, octaves=4, seed=961)
    rng = np.random.default_rng(962)
    streak = np.repeat(rng.normal(0.0, 0.03, (H, 1)).astype(np.float32), W, axis=1)

    bg = np.zeros((H, W, 3), dtype=np.float32)
    bg[:, :, 0] = np.clip(0.085 + n_pat * 0.035 + streak, 0.04, 0.16)
    bg[:, :, 1] = np.clip(0.072 + n_pat * 0.028 + streak, 0.03, 0.14)
    bg[:, :, 2] = np.clip(0.058 + n_pat * 0.022 + streak, 0.03, 0.12)

    albedo = Image.fromarray((bg * 255).astype(np.uint8), mode="RGB")
    rough = Image.new("L", (W, H), 88)     # satin dark bronze field (~0.34)
    height = Image.new("L", (W, H), 90)    # recessed field
    emissive = Image.new("RGB", (W, H), (0, 0, 0))

    da = ImageDraw.Draw(albedo)
    dr = ImageDraw.Draw(rough)
    dh = ImageDraw.Draw(height)
    de = ImageDraw.Draw(emissive)

    gold_hi = (232, 188, 102)
    gold_mid = (182, 138, 66)
    gold_em = (92, 66, 26)  # subtle warm readability shimmer under low lobby light

    # Double stepped Art-Deco hairline frame
    da.rectangle([26, 26, W - 27, H - 27], outline=gold_hi, width=10)
    dr.rectangle([26, 26, W - 27, H - 27], outline=52, width=10)
    dh.rectangle([26, 26, W - 27, H - 27], outline=220, width=10)

    da.rectangle([52, 52, W - 53, H - 53], outline=gold_mid, width=4)
    dh.rectangle([52, 52, W - 53, H - 53], outline=185, width=4)

    # Stepped Art-Deco corner blocks
    for cx, cy, sx, sy in [
        (52, 52, 1, 1), (W - 53, 52, -1, 1),
        (52, H - 53, 1, -1), (W - 53, H - 53, -1, -1)
    ]:
        pts = [
            (cx, cy), (cx + sx * 48, cy), (cx + sx * 48, cy + sy * 16),
            (cx + sx * 16, cy + sy * 16), (cx + sx * 16, cy + sy * 48), (cx, cy + sy * 48)
        ]
        da.polygon(pts, fill=gold_hi)
        dr.polygon(pts, fill=50)
        dh.polygon(pts, fill=235)

    # Crisp centered typography: "HR / ТАРО"
    text = "HR / ТАРО"
    font_size = 188
    font = ImageFont.truetype(FONT_PATH, font_size)
    tb = da.textbbox((0, 0), text, font=font)
    tw, th = tb[2] - tb[0], tb[3] - tb[1]
    tx = (W - tw) // 2 - tb[0]
    ty = (H - th) // 2 - tb[1] - 6

    da.text((tx, ty), text, font=font, fill=gold_hi)
    dr.text((tx, ty), text, font=font, fill=46)      # polished brass letters
    dh.text((tx, ty), text, font=font, fill=245)     # embossed relief
    de.text((tx, ty), text, font=font, fill=gold_em) # gentle specular-friendly warm glint

    # Subtle side diamond flourishes flanking the text
    for dx_s in (-1, 1):
        cx = W // 2 + dx_s * 780
        cy = H // 2
        dpts = [(cx, cy - 28), (cx + 28, cy), (cx, cy + 28), (cx - 28, cy)]
        da.polygon(dpts, fill=gold_mid)
        dh.polygon(dpts, fill=220)

    albedo.save(os.path.join(OUT_DIR, "nameplate_albedo.png"), optimize=True)
    rough.save(os.path.join(OUT_DIR, "nameplate_roughness.png"), optimize=True)
    emissive.save(os.path.join(OUT_DIR, "nameplate_emissive.png"), optimize=True)

    h_arr = np.asarray(height.filter(ImageFilter.GaussianBlur(radius=1.5)), dtype=np.float32) / 255.0
    height_to_normal(h_arr, strength=2.4).save(os.path.join(OUT_DIR, "nameplate_normal.png"), optimize=True)


def gen_phone_ebony(size=1024):
    """1998 black bakelite/ebony intercom desk phone surface with subtle micro-grain."""
    print("Generating phone_ebony 1K...")
    n1 = fbm_2d(size, size, base_grid=16, octaves=4, seed=981)
    n2 = value_noise_2d(size, size, 256, 256, seed=982)
    r = 0.042 + n1 * 0.016 + (n2 - 0.5) * 0.008
    g = 0.044 + n1 * 0.016 + (n2 - 0.5) * 0.008
    b = 0.048 + n1 * 0.018 + (n2 - 0.5) * 0.008
    save_rgb(np.stack([r, g, b], axis=-1), "ebony_albedo.png")
    save_gray(np.clip(0.24 + n1 * 0.12 + n2 * 0.06, 0.18, 0.42), "ebony_roughness.png")
    height_to_normal(n2 * 0.35 + n1 * 0.15, strength=0.6).save(
        os.path.join(OUT_DIR, "ebony_normal.png"), optimize=True
    )


def main():
    gen_obsidian_marble(2048)
    gen_quarter_sawn_walnut(2048)
    gen_brushed_metal("brass", (0.82, 0.65, 0.34), (0.18, 0.34), size=2048, seed=610, vertical=False)
    gen_brushed_metal("brass_bright", (0.90, 0.74, 0.42), (0.14, 0.26), size=1024, seed=620, vertical=True)
    gen_brushed_metal("bronze_dk", (0.22, 0.17, 0.12), (0.28, 0.46), size=1024, seed=630, vertical=True)
    gen_emerald_banker_glass(1024)
    gen_leather_blotter(1024)
    gen_manila_folder(1024)
    gen_nameplate_hr_taro()
    gen_phone_ebony(1024)
    print("ALL 2K/1K PBR TEXTURES GENERATED SUCCESSFULLY IN:", OUT_DIR)


if __name__ == "__main__":
    main()
