"""Generate museum-grade 2K PBR texture maps (Albedo, Normal, glTF ORM MetallicRoughness, Emissive)
for the 1998 Moscow-City Art-Deco Technical Door (Prey 2017 Talos I / BioShock / Control).
"""

import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\door\textures"
os.makedirs(OUT_DIR, exist_ok=True)


def tileable_fbm(size, base_freqs=(4, 8, 16, 32, 64), weights=None, stretch_x=1.0, stretch_y=1.0, seed=1):
    """Fast tileable periodic multi-octave noise using padded wrap bicubic interpolation."""
    rng = np.random.default_rng(seed)
    if weights is None:
        weights = [0.5 ** i for i in range(len(base_freqs))]
    acc = np.zeros((size, size), dtype=np.float32)
    total_w = 0.0
    for freq, w in zip(base_freqs, weights):
        fx = max(2, int(round(freq * stretch_x)))
        fy = max(2, int(round(freq * stretch_y)))
        grid = rng.uniform(0.0, 1.0, (fy, fx)).astype(np.float32)
        pad = 2
        tiled = np.pad(grid, ((pad, pad), (pad, pad)), mode="wrap")
        im = Image.fromarray((tiled * 255.0).astype(np.uint8), mode="L")
        up_w = int(round(size * (fx + 2 * pad) / fx))
        up_h = int(round(size * (fy + 2 * pad) / fy))
        im_up = im.resize((up_w, up_h), Image.Resampling.BICUBIC)
        arr = np.asarray(im_up, dtype=np.float32) / 255.0
        ox = int(round(size * pad / fx))
        oy = int(round(size * pad / fy))
        crop = arr[oy : oy + size, ox : ox + size]
        acc += crop * w
        total_w += w
    acc /= max(total_w, 1e-6)
    return np.clip(acc, 0.0, 1.0)


def height_to_normal(height_01, strength=2.0):
    """Convert tileable heightmap [0, 1] to OpenGL tangent-space normal map (uint8 RGB)."""
    h = height_01.astype(np.float32)
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = dy
    nz = np.ones_like(h)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len
    rgb = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def save_rgb(arr, name):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(OUT_DIR, name), optimize=True
    )


def save_orm(ao01, rough01, metal01, name):
    """Save glTF 2.0 standard packed ORM map: R=AO, G=Roughness, B=Metallic."""
    rgb = np.stack([ao01 * 255.0, rough01 * 255.0, metal01 * 255.0], axis=-1)
    save_rgb(rgb, name)


def gen_brushed_metal(prefix, base_rgb, dark_rgb, bright_rgb, rough_lo, rough_hi, metal_lo, metal_hi,
                      vertical=True, size=2048, seed=10, normal_strength=2.2, scuff_bottom=False):
    print(f"Generating {size}px {prefix}...")
    rng = np.random.default_rng(seed)

    # Anisotropic brushed grain
    if vertical:
        streak_fine = tileable_fbm(size, (18, 54, 144, 288), [0.32, 0.30, 0.23, 0.15], stretch_x=2.4, stretch_y=0.12, seed=seed + 1)
        s_raw = rng.normal(0.0, 1.0, (max(16, size // 12), size)).astype(np.float32)
        streak_ultra = np.asarray(
            Image.fromarray(np.clip((s_raw * 0.28 + 0.5) * 255, 0, 255).astype(np.uint8)).resize((size, size), Image.Resampling.BILINEAR),
            dtype=np.float32,
        ) / 255.0
    else:
        streak_fine = tileable_fbm(size, (18, 54, 144, 288), [0.32, 0.30, 0.23, 0.15], stretch_x=0.12, stretch_y=2.4, seed=seed + 1)
        s_raw = rng.normal(0.0, 1.0, (size, max(16, size // 12))).astype(np.float32)
        streak_ultra = np.asarray(
            Image.fromarray(np.clip((s_raw * 0.28 + 0.5) * 255, 0, 255).astype(np.uint8)).resize((size, size), Image.Resampling.BILINEAR),
            dtype=np.float32,
        ) / 255.0

    # Broad patina / oil smudge / oxidation blotches
    macro = tileable_fbm(size, (3, 6, 12, 24), [0.42, 0.30, 0.18, 0.10], seed=seed + 2)
    micro = tileable_fbm(size, (24, 64, 128), [0.45, 0.35, 0.20], seed=seed + 3)

    # Authentic micro-scratches & wear marks
    im_sc = Image.new("L", (size, size), 0)
    dr = ImageDraw.Draw(im_sc)
    n_sc = 280 if scuff_bottom else 140
    for _ in range(n_sc):
        x0 = int(rng.integers(0, size))
        y0 = int(rng.integers(int(size * 0.35) if scuff_bottom else 0, size))
        ang = rng.uniform(-0.40, 0.40) if (scuff_bottom or not vertical) else rng.uniform(math.pi * 0.38, math.pi * 0.62)
        ln = rng.uniform(size * 0.015, size * 0.11)
        x1 = int(x0 + math.cos(ang) * ln)
        y1 = int(y0 + math.sin(ang) * ln)
        val = int(rng.integers(50, 175))
        w = int(rng.integers(1, 3))
        dr.line((x0, y0, x1, y1), fill=val, width=w)
    scratches = np.asarray(im_sc.filter(ImageFilter.GaussianBlur(radius=0.55)), dtype=np.float32) / 255.0

    brush = 0.58 * streak_fine + 0.42 * streak_ultra
    height = 0.54 * brush + 0.24 * macro + 0.12 * micro - 0.22 * scratches

    t = np.clip(0.56 * brush + 0.44 * macro, 0.0, 1.0)
    base = np.array(base_rgb, dtype=np.float32)
    dark = np.array(dark_rgb, dtype=np.float32)
    bright = np.array(bright_rgb, dtype=np.float32)

    albedo = np.where(
        t[..., None] < 0.5,
        dark + (base - dark) * (t[..., None] * 2.0),
        base + (bright - base) * ((t[..., None] - 0.5) * 2.0),
    )
    albedo = np.clip(albedo + scratches[..., None] * 18.0, 0, 255)

    rough_t = np.clip(0.48 * (1.0 - brush) + 0.38 * (1.0 - macro) + 0.22 * micro, 0.0, 1.0)
    if scuff_bottom:
        yy = np.linspace(0.0, 1.0, size, dtype=np.float32)[:, None]
        scuff_band = np.clip((yy - 0.40) / 0.60, 0.0, 1.0) ** 1.3
        rough_t = np.clip(rough_t + scuff_band * 0.34 * macro + scratches * 0.26, 0.0, 1.0)
        albedo = np.clip(albedo * (1.0 - scuff_band[..., None] * 0.18 * (1.0 - macro[..., None])), 0, 255)
    else:
        rough_t = np.clip(rough_t - scratches * 0.16, 0.0, 1.0)

    rough = rough_lo + (rough_hi - rough_lo) * rough_t
    metal = metal_lo + (metal_hi - metal_lo) * np.clip(0.80 + 0.20 * macro - 0.18 * (1.0 - brush), 0.0, 1.0)
    ao = np.clip(0.86 + 0.14 * brush - 0.10 * scratches, 0.72, 1.0)
    normal = height_to_normal(height, strength=normal_strength)

    save_rgb(albedo, f"{prefix}_albedo.png")
    save_orm(ao, rough, metal, f"{prefix}_orm.png")
    save_rgb(normal, f"{prefix}_normal.png")


def gen_dark_walnut(size=2048, seed=66):
    """Deep, rich 1998 Moscow-City executive lacquered dark espresso-walnut with natural straight-grain fibers."""
    print(f"Generating {size}px dark_walnut...")
    x = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)[None, :]
    y = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)[:, None]

    # Subtle vertical plank/veneer grain without synthetic diagonal zebra stripes!
    drift = tileable_fbm(size, (2, 4, 8), [0.55, 0.30, 0.15], stretch_x=1.4, stretch_y=0.25, seed=seed + 1)
    fine_grain = tileable_fbm(size, (28, 72, 180), [0.38, 0.35, 0.27], stretch_x=3.4, stretch_y=0.14, seed=seed + 2)
    med_bands = tileable_fbm(size, (6, 14, 32), [0.45, 0.35, 0.20], stretch_x=2.6, stretch_y=0.18, seed=seed + 3)
    pores = tileable_fbm(size, (40, 96, 220), [0.30, 0.38, 0.32], stretch_x=3.2, stretch_y=0.12, seed=seed + 4)

    # Gentle organic heartwood streaks (strictly vertical architectural quarter-sawn walnut veneer!)
    phase = x * 18.0 + (drift - 0.5) * 1.15 + np.sin(y * 2.0 * math.pi) * 0.12
    grain_rings = (0.5 + 0.5 * np.sin(phase * 2.0 * math.pi)) ** 1.6
    # Modulate ring strength by med_bands so it looks authentically organic, never repetitive
    tone = np.clip(0.28 * grain_rings + 0.42 * med_bands + 0.30 * fine_grain, 0.0, 1.0)

    pore_mask = np.clip((0.34 - pores) / 0.34, 0.0, 1.0) ** 2.4

    # Authentic deep Talos I / Moscow-City executive lacquered dark walnut palette
    c_deep = np.array([15.0, 8.0, 5.0], dtype=np.float32)
    c_mid = np.array([42.0, 22.0, 12.0], dtype=np.float32)
    c_warm = np.array([74.0, 40.0, 21.0], dtype=np.float32)

    albedo = np.where(
        tone[..., None] < 0.55,
        c_deep + (c_mid - c_deep) * (tone[..., None] / 0.55),
        c_mid + (c_warm - c_mid) * ((tone[..., None] - 0.55) / 0.45),
    )
    albedo *= (1.0 - 0.52 * pore_mask[..., None])

    # Rich satin-lacquer walnut roughness (glossy varnish 0.24, rougher open wood pores 0.54)
    rough = np.clip(0.24 + 0.15 * (1.0 - fine_grain) + 0.20 * pore_mask + 0.06 * drift, 0.21, 0.56)
    metal = np.zeros((size, size), dtype=np.float32)
    ao = np.clip(0.92 - 0.22 * pore_mask + 0.08 * fine_grain, 0.65, 1.0)

    height = 0.50 * fine_grain + 0.24 * med_bands - 0.42 * pore_mask
    normal = height_to_normal(height, strength=3.2)

    save_rgb(albedo, "dark_walnut_albedo.png")
    save_orm(ao, rough, metal, "dark_walnut_orm.png")
    save_rgb(normal, "dark_walnut_normal.png")


def gen_wired_glass(size=2048, seed=77):
    print(f"Generating {size}px wired_glass...")
    frost = tileable_fbm(size, (16, 48, 128, 256), [0.25, 0.30, 0.25, 0.20], seed=seed + 1)
    cloud = tileable_fbm(size, (3, 6, 12), [0.5, 0.3, 0.2], seed=seed + 2)

    im_wire = Image.new("L", (size, size), 0)
    dr = ImageDraw.Draw(im_wire)
    step = 128
    for k in range(-size, size * 2, step):
        dr.line((k, 0, k + size, size), fill=255, width=5)
        dr.line((k, size, k + size, 0), fill=255, width=5)
    wire_sharp = np.asarray(im_wire, dtype=np.float32) / 255.0
    wire_soft = np.asarray(im_wire.filter(ImageFilter.GaussianBlur(radius=2.0)), dtype=np.float32) / 255.0
    wire = np.clip(0.58 * wire_sharp + 0.42 * wire_soft, 0.0, 1.0)

    yy = np.linspace(0.0, 1.0, size, dtype=np.float32)[:, None]
    xx = np.linspace(0.0, 1.0, size, dtype=np.float32)[None, :]
    vignette = np.clip(1.0 - 0.34 * ((xx - 0.5) * 2.0) ** 2 - 0.24 * ((yy - 0.40) * 2.0) ** 2, 0.32, 1.0)

    # Rich moody warm-amber frosted glass (NOT washed-out white!)
    glass_col = np.zeros((size, size, 3), dtype=np.float32)
    glass_col[..., 0] = 148.0 + 34.0 * cloud + 12.0 * frost
    glass_col[..., 1] = 114.0 + 24.0 * cloud + 10.0 * frost
    glass_col[..., 2] = 72.0 + 16.0 * cloud + 8.0 * frost
    glass_col *= vignette[..., None]

    wire_rgb = np.array([22.0, 26.0, 30.0], dtype=np.float32)
    albedo = glass_col * (1.0 - 0.84 * wire[..., None]) + wire_rgb * (0.84 * wire[..., None])

    # Warm amber interior service-corridor translucency glow blocked by embedded wire
    emissive = np.zeros((size, size, 3), dtype=np.float32)
    em_mask = vignette * (0.62 + 0.38 * cloud) * (1.0 - 0.92 * wire)
    emissive[..., 0] = 240.0 * em_mask
    emissive[..., 1] = 152.0 * em_mask
    emissive[..., 2] = 64.0 * em_mask

    rough = np.clip(0.16 + 0.22 * frost + 0.08 * cloud - 0.05 * wire_sharp, 0.14, 0.44)
    metal = np.full((size, size), 0.05, dtype=np.float32)
    ao = np.clip(1.0 - 0.35 * wire, 0.5, 1.0)
    normal = height_to_normal(0.65 * frost + 0.20 * cloud + 0.28 * wire_soft, strength=2.8)

    save_rgb(albedo, "wired_glass_albedo.png")
    save_orm(ao, rough, metal, "wired_glass_orm.png")
    save_rgb(normal, "wired_glass_normal.png")
    save_rgb(emissive, "wired_glass_emissive.png")


def gen_reader_face(size=1024):
    print("Generating 1K keycard reader acrylic face...")
    im = Image.new("RGB", (size, size), (10, 14, 18))
    dr = ImageDraw.Draw(im)

    for y in range(0, size, 4):
        shade = 13 if (y // 4) % 2 == 0 else 9
        dr.line((0, y, size, y), fill=(shade, shade + 4, shade + 7))

    m = 34
    dr.rectangle((m, m, size - m, size - m), outline=(188, 148, 76), width=8)
    dr.rectangle((m + 20, m + 20, size - m - 20, size - m - 20), outline=(76, 64, 42), width=3)

    cx, cy = size // 2, int(size * 0.55)
    dr.rounded_rectangle((cx - 210, cy - 115, cx + 120, cy + 95), radius=18, outline=(212, 180, 114), width=10)
    dr.rectangle((cx - 210, cy - 64, cx + 120, cy - 16), fill=(198, 160, 88))
    for r in (52, 92, 132):
        dr.arc((cx + 126 - r, cy - r, cx + 126 + r, cy + r), start=-44, end=44, fill=(72, 240, 138), width=9)

    dr.rectangle((m + 34, m + 36, size - m - 34, m + 122), fill=(18, 24, 30), outline=(168, 134, 72), width=4)

    try:
        font_lg = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 56)
        font_sm = ImageFont.truetype("C:/Windows/Fonts/consolab.ttf", 38)
    except Exception:
        font_lg = font_sm = ImageFont.load_default()

    dr.text((size // 2, m + 79), "СКУД-98 СИТИ", fill=(230, 198, 132), font=font_lg, anchor="mm")
    dr.text((size // 2, size - 108), "ПРИЛОЖИТЕ КАРТУ", fill=(108, 242, 158), font=font_sm, anchor="mm")

    im.save(os.path.join(OUT_DIR, "reader_face_albedo.png"), optimize=True)

    em = Image.new("RGB", (size, size), (0, 0, 0))
    edr = ImageDraw.Draw(em)
    for r in (52, 92, 132):
        edr.arc((cx + 126 - r, cy - r, cx + 126 + r, cy + r), start=-44, end=44, fill=(45, 225, 118), width=9)
    edr.text((size // 2, size - 108), "ПРИЛОЖИТЕ КАРТУ", fill=(55, 190, 108), font=font_sm, anchor="mm")
    edr.text((size // 2, m + 79), "СКУД-98 СИТИ", fill=(110, 82, 34), font=font_lg, anchor="mm")
    em.save(os.path.join(OUT_DIR, "reader_face_emissive.png"), optimize=True)

    smudge = tileable_fbm(size, (4, 10, 24), [0.5, 0.3, 0.2], seed=91)
    save_orm(np.ones((size, size), dtype=np.float32), 0.08 + 0.14 * smudge, np.full((size, size), 0.05, dtype=np.float32), "reader_face_orm.png")


def gen_rubber_seal(size=512, seed=99):
    print("Generating 512 rubber_seal...")
    grain = tileable_fbm(size, (16, 48, 128), [0.4, 0.35, 0.25], seed=seed)
    albedo = np.stack([18 + 12 * grain, 18 + 12 * grain, 20 + 13 * grain], axis=-1)
    save_rgb(albedo, "rubber_albedo.png")
    save_orm(np.ones((size, size), dtype=np.float32), 0.72 + 0.18 * grain, np.zeros((size, size), dtype=np.float32), "rubber_orm.png")
    save_rgb(height_to_normal(grain, strength=1.5), "rubber_normal.png")


def main():
    # 1. Brushed Satin Architectural Stainless Steel (rich brushed metallic silver-gunmetal, NOT white!)
    gen_brushed_metal(
        prefix="brushed_steel",
        base_rgb=(132, 137, 143),
        dark_rgb=(78, 84, 91),
        bright_rgb=(176, 182, 188),
        rough_lo=0.22,
        rough_hi=0.46,
        metal_lo=0.92,
        metal_hi=1.00,
        vertical=True,
        size=2048,
        seed=11,
        normal_strength=2.4,
    )

    # 2. Heavy Satin Stainless Kickplate (horizontal brushed + lower scuff patina)
    gen_brushed_metal(
        prefix="kickplate_steel",
        base_rgb=(116, 120, 125),
        dark_rgb=(68, 72, 77),
        bright_rgb=(162, 166, 172),
        rough_lo=0.24,
        rough_hi=0.54,
        metal_lo=0.88,
        metal_hi=1.00,
        vertical=False,
        size=2048,
        seed=22,
        normal_strength=2.8,
        scuff_bottom=True,
    )

    # 3. Brushed Antique Architectural Brass (warm Talos I antique champagne-gold)
    gen_brushed_metal(
        prefix="brushed_brass",
        base_rgb=(188, 146, 74),
        dark_rgb=(114, 82, 36),
        bright_rgb=(232, 196, 118),
        rough_lo=0.18,
        rough_hi=0.40,
        metal_lo=0.94,
        metal_hi=1.00,
        vertical=True,
        size=2048,
        seed=33,
        normal_strength=2.2,
    )

    # 4. Oil-Rubbed Architectural Dark Bronze (Frame, Threshold, Plinths, Closer Body)
    gen_brushed_metal(
        prefix="dark_bronze",
        base_rgb=(58, 44, 31),
        dark_rgb=(26, 20, 15),
        bright_rgb=(96, 74, 50),
        rough_lo=0.26,
        rough_hi=0.52,
        metal_lo=0.84,
        metal_hi=0.96,
        vertical=True,
        size=2048,
        seed=44,
        normal_strength=2.5,
    )

    # 5. Anodized Charcoal Gunmetal (1K — Keycard Reader Chassis & Keypad)
    gen_brushed_metal(
        prefix="gunmetal",
        base_rgb=(46, 50, 56),
        dark_rgb=(22, 25, 29),
        bright_rgb=(78, 84, 92),
        rough_lo=0.30,
        rough_hi=0.52,
        metal_lo=0.80,
        metal_hi=0.94,
        vertical=False,
        size=1024,
        seed=55,
        normal_strength=2.0,
    )

    # 6. Deep Executive Dark Lacquered Walnut (2K)
    gen_dark_walnut(size=2048, seed=66)

    # 7. Frosted Wired Safety Vision Glass (2K)
    gen_wired_glass(size=2048, seed=77)

    # 8. 1998 Security Keycard Reader Acrylic Face (1K)
    gen_reader_face(size=1024)

    # 9. Acoustic Perimeter Rubber Seal (512)
    gen_rubber_seal(size=512, seed=99)

    print("ALL UPGRADED 2K PBR + PACKED ORM TEXTURES GENERATED!")


if __name__ == "__main__":
    main()
