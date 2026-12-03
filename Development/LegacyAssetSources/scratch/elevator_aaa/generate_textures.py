import os
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\elevator_aaa\textures"
FONT_PATH = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Fonts\Unbounded-Bold.ttf"
os.makedirs(OUT_DIR, exist_ok=True)


def value_noise_2d(h, w, grid_h, grid_w, seed=0):
    rng = np.random.default_rng(seed)
    g = rng.random((grid_h, grid_w), dtype=np.float32)
    # Periodic bilinear/bicubic upsampling via PIL for fast smooth tileable noise
    img = Image.fromarray((g * 255).astype(np.uint8), mode="L")
    # Pad 1 pixel periodically so resize tiles cleanly
    padded = np.pad(g, ((0, 1), (0, 1)), mode="wrap")
    ys = np.linspace(0, grid_h, h, endpoint=False, dtype=np.float32)
    xs = np.linspace(0, grid_w, w, endpoint=False, dtype=np.float32)
    yi = np.floor(ys).astype(np.int32)
    xi = np.floor(xs).astype(np.int32)
    yf = (ys - yi)[:, None]
    xf = (xs - xi)[None, :]
    # Quintic smoothstep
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
    # Tileable central differences
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nz = np.ones_like(height)
    norm = np.sqrt(dx * dx + dy * dy + nz * nz) + 1e-8
    nx = (-dx / norm) * 0.5 + 0.5
    ny = (dy / norm) * 0.5 + 0.5  # OpenGL +Y up normal map for glTF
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
    print("Generating obsidian_marble 2K...")
    n1 = fbm_2d(size, size, base_grid=4, octaves=6, seed=101)
    n2 = fbm_2d(size, size, base_grid=6, octaves=6, seed=202)
    n3 = fbm_2d(size, size, base_grid=12, octaves=5, seed=303)

    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    # Refined Nero Marquina luxury marble: crisp fine mineral filaments + subtle smoky clouds
    warp = (x * 3.0 + y * 2.0) * math.pi * 2.0 + (n1 - 0.5) * 11.0 + (n2 - 0.5) * 4.0
    vein_primary = np.power(1.0 - np.abs(np.sin(warp)), 34.0) * np.clip((n3 - 0.25) * 1.8, 0.2, 1.0)
    warp2 = (x * 2.0 - y * 3.0) * math.pi * 2.0 + (n2 - 0.5) * 9.5 + (n3 - 0.5) * 2.5
    vein_gold = np.power(1.0 - np.abs(np.sin(warp2)), 44.0) * np.clip((n1 - 0.40) * 2.8, 0.0, 1.0)
    vein_soft = np.power(1.0 - np.abs(np.sin(warp * 0.5 + 1.2)), 6.0) * 0.16

    # Base obsidian #14171D -> (0.078, 0.090, 0.114)
    r = 0.068 + n1 * 0.026 + vein_soft * 0.032 + vein_primary * 0.19 + vein_gold * 0.34
    g = 0.078 + n1 * 0.028 + vein_soft * 0.034 + vein_primary * 0.20 + vein_gold * 0.25
    b = 0.098 + n1 * 0.032 + vein_soft * 0.040 + vein_primary * 0.22 + vein_gold * 0.11
    save_rgb(np.stack([r, g, b], axis=-1), "obsidian_albedo.png")

    # Roughness 0.16..0.34 (polished dark matrix, slightly matte along mineral veins)
    rough = 0.16 + n3 * 0.10 + vein_primary * 0.10 + vein_soft * 0.04
    rough = np.clip(rough, 0.15, 0.36)
    save_gray(rough, "obsidian_roughness.png")

    height = n3 * 0.20 - vein_primary * 0.35 - vein_gold * 0.25
    height_to_normal(height, strength=1.4).save(os.path.join(OUT_DIR, "obsidian_normal.png"), optimize=True)


def gen_burgundy_marble(size=1024):
    print("Generating burgundy_marble 1K...")
    n1 = fbm_2d(size, size, base_grid=5, octaves=5, seed=401)
    n2 = fbm_2d(size, size, base_grid=9, octaves=5, seed=402)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    warp = (x * 2.0 + y * 1.0) * math.pi * 2.0 + (n1 - 0.5) * 8.5
    vein = np.power(1.0 - np.abs(np.sin(warp)), 14.0)
    vein_cr = np.power(1.0 - np.abs(np.sin(warp * 1.5 + 0.7)), 22.0)

    r = 0.23 + n1 * 0.09 + vein * 0.28 + vein_cr * 0.35
    g = 0.065 + n1 * 0.03 + vein * 0.20 + vein_cr * 0.26
    b = 0.080 + n1 * 0.03 + vein * 0.17 + vein_cr * 0.19
    save_rgb(np.stack([r, g, b], axis=-1), "burgundy_albedo.png")
    rough = np.clip(0.16 + n2 * 0.10 + vein * 0.10, 0.15, 0.36)
    save_gray(rough, "burgundy_roughness.png")
    height_to_normal(n2 * 0.2 - vein * 0.4, strength=1.5).save(os.path.join(OUT_DIR, "burgundy_normal.png"), optimize=True)


def gen_travertine(size=1024):
    print("Generating travertine 1K...")
    n1 = fbm_2d(size, size, base_grid=6, octaves=5, seed=501)
    n2 = fbm_2d(size, size, base_grid=14, octaves=4, seed=502)
    y = np.linspace(0, 1, size, endpoint=False, dtype=np.float32)[:, None]
    bands = 0.5 + 0.5 * np.sin((y * 6.0 + n1 * 0.8) * math.pi * 2.0)
    r = 0.76 + (bands - 0.5) * 0.09 + (n2 - 0.5) * 0.06
    g = 0.69 + (bands - 0.5) * 0.08 + (n2 - 0.5) * 0.05
    b = 0.56 + (bands - 0.5) * 0.07 + (n2 - 0.5) * 0.05
    save_rgb(np.stack([r, g, b], axis=-1), "travertine_albedo.png")
    save_gray(np.clip(0.24 + n2 * 0.18 + (1 - bands) * 0.05, 0.22, 0.48), "travertine_roughness.png")
    height_to_normal(n2 * 0.3 + bands * 0.15, strength=1.4).save(os.path.join(OUT_DIR, "travertine_normal.png"), optimize=True)


def gen_brushed_metal(prefix, base_rgb, rough_range, size=2048, seed=600, vertical=True):
    print(f"Generating {prefix} {size}px...")
    rng = np.random.default_rng(seed)
    # Fine anisotropic brush streaks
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
    var = (patina - 0.5) * 0.14 + (streak - 0.5) * 0.09
    r = np.clip(br * (1.0 + var), 0.0, 1.0)
    g = np.clip(bg * (1.0 + var * 0.95), 0.0, 1.0)
    b = np.clip(bb * (1.0 + var * 0.85), 0.0, 1.0)
    save_rgb(np.stack([r, g, b], axis=-1), f"{prefix}_albedo.png")

    rmin, rmax = rough_range
    rough = rmin + (rmax - rmin) * np.clip(0.55 * patina + 0.45 * streak, 0.0, 1.0)
    save_gray(rough, f"{prefix}_roughness.png")
    height_to_normal(streak * 0.45 + patina * 0.25, strength=1.2).save(
        os.path.join(OUT_DIR, f"{prefix}_normal.png"), optimize=True
    )


def gen_walnut(size=2048):
    print("Generating walnut_wood 2K...")
    n1 = fbm_2d(size, size, base_grid=6, octaves=5, seed=801)
    n2 = fbm_2d(size, size, base_grid=16, octaves=4, seed=802)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    grain = np.sin((x * 26.0 + n1 * 4.5 + np.sin(y * math.pi * 2.0) * 0.35) * math.pi * 2.0)
    grain = 0.5 + 0.5 * grain
    pores = value_noise_2d(size, size, 32, 512, seed=803)
    # Rich dark lacquered Art-Deco walnut
    r = 0.175 + grain * 0.115 + (n2 - 0.5) * 0.04 - (1 - pores) * 0.03
    g = 0.095 + grain * 0.068 + (n2 - 0.5) * 0.025 - (1 - pores) * 0.02
    b = 0.055 + grain * 0.035 + (n2 - 0.5) * 0.015 - (1 - pores) * 0.01
    save_rgb(np.stack([r, g, b], axis=-1), "walnut_albedo.png")
    rough = np.clip(0.24 + (1 - grain) * 0.11 + (1 - pores) * 0.08 + n2 * 0.05, 0.20, 0.45)
    save_gray(rough, "walnut_roughness.png")
    height_to_normal(grain * 0.25 + pores * 0.35, strength=1.5).save(os.path.join(OUT_DIR, "walnut_normal.png"), optimize=True)


def gen_amber_fluted_glass(size=1024):
    print("Generating fluted_amber_glass 1K...")
    y, x = np.mgrid[0:size, 0:size].astype(np.float32) / size
    n1 = fbm_2d(size, size, base_grid=8, octaves=4, seed=901)
    # Subtle warm ribbed modulation + soft vertical warm filament pools
    reeds = 0.5 + 0.5 * np.sin(x * math.pi * 2.0 * 16.0)
    vert_glow = 0.78 + 0.22 * (0.5 + 0.5 * np.sin(y * math.pi * 2.0 * 3.0 - 0.5))
    glow = np.clip((0.72 + 0.22 * reeds + 0.08 * (n1 - 0.5)) * vert_glow, 0.35, 1.0)
    # Albedo warm frosted amber opal
    r = np.clip(0.98 * glow, 0, 1)
    g = np.clip(0.72 * glow, 0, 1)
    b = np.clip(0.35 * glow, 0, 1)
    save_rgb(np.stack([r, g, b], axis=-1), "amber_glass_albedo.png")
    # Emissive warm #FFB454 rich gold glow
    er = np.clip(1.00 * glow, 0, 1)
    eg = np.clip(0.70 * glow, 0, 1)
    eb = np.clip(0.31 * glow, 0, 1)
    save_rgb(np.stack([er, eg, eb], axis=-1), "amber_glass_emissive.png")
    save_gray(np.clip(0.18 + (1 - reeds) * 0.12 + n1 * 0.06, 0.14, 0.36), "amber_glass_roughness.png")
    height_to_normal(reeds * 0.7 + n1 * 0.15, strength=2.6).save(os.path.join(OUT_DIR, "amber_glass_normal.png"), optimize=True)


def gen_marquee_transom():
    print("Generating marquee_transom 2048x512 with Unbounded-Bold.ttf...")
    W, H = 2048, 512
    # Deep obsidian smoked backlit glass plate
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = (x - W * 0.5) / (W * 0.5)
    dy = (y - H * 0.5) / (H * 0.5)
    vig = np.clip(1.0 - 0.35 * (dx * dx * 0.6 + dy * dy), 0.55, 1.0)
    bg = np.zeros((H, W, 3), dtype=np.float32)
    bg[:, :, 0] = 0.045 * vig
    bg[:, :, 1] = 0.042 * vig
    bg[:, :, 2] = 0.052 * vig
    albedo = Image.fromarray((bg * 255).astype(np.uint8), mode="RGB")
    emissive = Image.new("RGB", (W, H), (4, 3, 2))
    rough = Image.new("L", (W, H), 38)  # glossy smoked glass 0.15

    draw_a = ImageDraw.Draw(albedo)
    draw_e = ImageDraw.Draw(emissive)
    draw_r = ImageDraw.Draw(rough)

    # Art-Deco double gold hairline border + stepped corners
    gold_albedo = (224, 178, 92)
    gold_emit = (235, 168, 72)
    gold_dim = (145, 106, 48)

    # Outer border
    draw_a.rectangle([28, 28, W - 29, H - 29], outline=gold_albedo, width=6)
    draw_e.rectangle([28, 28, W - 29, H - 29], outline=(165, 114, 42), width=5)
    # Inner stepped Art-Deco hairline
    draw_a.rectangle([48, 48, W - 49, H - 49], outline=gold_dim, width=3)
    draw_e.rectangle([48, 48, W - 49, H - 49], outline=(95, 65, 24), width=2)

    # Corner Art-Deco chevrons / stepped squares
    for cx, cy, sx, sy in [
        (48, 48, 1, 1), (W - 49, 48, -1, 1),
        (48, H - 49, 1, -1), (W - 49, H - 49, -1, -1)
    ]:
        pts = [(cx, cy), (cx + sx * 36, cy), (cx + sx * 36, cy + sy * 14),
               (cx + sx * 14, cy + sy * 14), (cx + sx * 14, cy + sy * 36), (cx, cy + sy * 36)]
        draw_a.polygon(pts, fill=gold_albedo)
        draw_e.polygon(pts, fill=(195, 138, 52))

    # Crisp Cyrillic text: "01 | ЭНТРОПИК — БАШНЯ ЛОББИ"
    text = "01 | ЭНТРОПИК — БАШНЯ ЛОББИ"
    # Auto-fit font size so text spans ~86% of plaque width cleanly with generous breathing room
    font_size = 96
    font = ImageFont.truetype(FONT_PATH, font_size)
    while font_size > 40:
        bbox = draw_a.textbbox((0, 0), text, font=font)
        tw = bbox[2] - bbox[0]
        if tw <= W - 220:
            break
        font_size -= 2
        font = ImageFont.truetype(FONT_PATH, font_size)
    bbox = draw_a.textbbox((0, 0), text, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    tx = (W - tw) // 2 - bbox[0]
    ty = (H - th) // 2 - bbox[1]
    print(f"  Marquee font_size={font_size}, text_w={tw}/{W}, text_h={th}/{H}")

    # Subtle backlit bloom behind text on emissive
    glow_layer = Image.new("RGB", (W, H), (0, 0, 0))
    dg = ImageDraw.Draw(glow_layer)
    dg.text((tx, ty), text, font=font, fill=(255, 172, 64))
    glow_blur = glow_layer.filter(ImageFilter.GaussianBlur(radius=14))
    glow_arr = np.asarray(glow_blur, dtype=np.float32) * 0.45
    em_arr = np.asarray(emissive, dtype=np.float32)
    emissive = Image.fromarray(np.clip(em_arr + glow_arr, 0, 255).astype(np.uint8), mode="RGB")
    draw_e = ImageDraw.Draw(emissive)

    # Crisp sharp warm gold foreground letters
    draw_a.text((tx, ty), text, font=font, fill=(248, 212, 132))
    draw_e.text((tx, ty), text, font=font, fill=(255, 206, 114))
    draw_r.text((tx, ty), text, font=font, fill=72)

    albedo.save(os.path.join(OUT_DIR, "marquee_albedo.png"), optimize=True)
    emissive.save(os.path.join(OUT_DIR, "marquee_emissive.png"), optimize=True)
    rough.save(os.path.join(OUT_DIR, "marquee_roughness.png"), optimize=True)


def gen_sunburst_dial():
    print("Generating sunburst_dial 2048x1024 with Unbounded-Bold.ttf...")
    W, H = 2048, 1024
    # Semi-circle centered at bottom center (W/2, H - 40), radius R = 940
    cx, cy = W * 0.5, H - 36.0
    R = 940.0

    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / R
    # Warm backlit ivory-cream enamel glass gradient (brighter warm center, antique honey rim)
    n1 = fbm_2d(H, W, base_grid=8, octaves=4, seed=777)
    rad = np.clip(1.0 - 0.34 * (dist ** 1.6), 0.45, 1.0)
    r = np.clip((0.96 * rad + (n1 - 0.5) * 0.03), 0, 1)
    g = np.clip((0.88 * rad + (n1 - 0.5) * 0.03), 0, 1)
    b = np.clip((0.70 * rad + (n1 - 0.5) * 0.025), 0, 1)
    albedo = Image.fromarray((np.stack([r, g, b], axis=-1) * 255).astype(np.uint8), mode="RGB")

    # Warm backlit ivory glow
    er = np.clip(0.95 * rad * 0.85, 0, 1)
    eg = np.clip(0.74 * rad * 0.85, 0, 1)
    eb = np.clip(0.42 * rad * 0.85, 0, 1)
    emissive = Image.fromarray((np.stack([er, eg, eb], axis=-1) * 255).astype(np.uint8), mode="RGB")
    rough = Image.new("L", (W, H), 55)

    draw_a = ImageDraw.Draw(albedo)
    draw_e = ImageDraw.Draw(emissive)
    draw_r = ImageDraw.Draw(rough)

    bronze_ink = (42, 28, 16)
    brass_ink = (138, 96, 36)
    dark_emit = (22, 14, 6)

    # Concentric Art-Deco rings
    for rad_frac, w_px, col_a, col_e in [
        (0.96, 14, bronze_ink, dark_emit),
        (0.92, 6, brass_ink, (75, 50, 18)),
        (0.64, 8, bronze_ink, dark_emit),
        (0.60, 4, brass_ink, (85, 56, 20)),
        (0.28, 8, bronze_ink, dark_emit),
    ]:
        rr = R * rad_frac
        box = [cx - rr, cy - rr, cx + rr, cy + rr]
        draw_a.arc(box, start=180, end=360, fill=col_a, width=w_px)
        draw_e.arc(box, start=180, end=360, fill=col_e, width=w_px)

    # Fine Art-Deco radial sunburst hairlines in inner ring
    for i in range(25):
        ang_deg = 180.0 + i * (180.0 / 24.0)
        ang = math.radians(ang_deg)
        r0 = R * 0.28
        r1 = R * 0.60
        p0 = (cx + math.cos(ang) * r0, cy + math.sin(ang) * r0)
        p1 = (cx + math.cos(ang) * r1, cy + math.sin(ang) * r1)
        draw_a.line([p0, p1], fill=(176, 138, 76), width=3)
        draw_e.line([p0, p1], fill=(150, 108, 52), width=2)

    # Numerals 01 .. 12 along semi-circular arc from 194 deg (left) to 346 deg (right)
    num_font = ImageFont.truetype(FONT_PATH, 74)
    small_font = ImageFont.truetype(FONT_PATH, 40)
    # Center label "ЭТАЖ" inside clean framed ivory cartouche so hairlines never cross text
    lbl = "ЭТАЖ"
    lb = draw_a.textbbox((0, 0), lbl, font=small_font)
    lw, lh = lb[2] - lb[0], lb[3] - lb[1]
    lx, ly = cx - lw * 0.5, cy - R * 0.45
    pad_x, pad_y = 26, 14
    draw_a.rectangle([lx - pad_x, ly - pad_y, lx + lw + pad_x, ly + lh + pad_y],
                     fill=(238, 218, 174), outline=bronze_ink, width=4)
    draw_e.rectangle([lx - pad_x, ly - pad_y, lx + lw + pad_x, ly + lh + pad_y],
                     fill=(206, 160, 92), outline=dark_emit, width=4)
    draw_a.text((lx - lb[0], ly - lb[1]), lbl, font=small_font, fill=bronze_ink)
    draw_e.text((lx - lb[0], ly - lb[1]), lbl, font=small_font, fill=dark_emit)

    for idx in range(12):
        # 12 stops from 192 deg (left, 01) to 348 deg (right, 12)
        ang_deg = 192.0 + idx * (156.0 / 11.0)
        ang = math.radians(ang_deg)
        # Major tick mark
        p0 = (cx + math.cos(ang) * R * 0.88, cy + math.sin(ang) * R * 0.88)
        p1 = (cx + math.cos(ang) * R * 0.955, cy + math.sin(ang) * R * 0.955)
        draw_a.line([p0, p1], fill=bronze_ink, width=10)
        draw_e.line([p0, p1], fill=dark_emit, width=10)

        # Minor tick halfway to next
        if idx < 11:
            ang_m = math.radians(ang_deg + (156.0 / 22.0))
            m0 = (cx + math.cos(ang_m) * R * 0.905, cy + math.sin(ang_m) * R * 0.905)
            m1 = (cx + math.cos(ang_m) * R * 0.955, cy + math.sin(ang_m) * R * 0.955)
            draw_a.line([m0, m1], fill=brass_ink, width=5)
            draw_e.line([m0, m1], fill=(70, 45, 16), width=5)

        # Numeral badge
        txt = f"{idx + 1:02d}"
        nr = R * 0.77
        nx = cx + math.cos(ang) * nr
        ny = cy + math.sin(ang) * nr
        # Highlight 01 with generous double-ring amber halo (zero crowding around digits)
        if idx == 0:
            rr_hi = 78
            draw_a.ellipse([nx - rr_hi, ny - rr_hi, nx + rr_hi, ny + rr_hi], fill=(246, 188, 86), outline=bronze_ink, width=6)
            draw_e.ellipse([nx - rr_hi, ny - rr_hi, nx + rr_hi, ny + rr_hi], fill=(255, 188, 74), outline=dark_emit, width=5)

        tb = draw_a.textbbox((0, 0), txt, font=num_font)
        tw, th = tb[2] - tb[0], tb[3] - tb[1]
        draw_a.text((nx - tw * 0.5 - tb[0], ny - th * 0.5 - tb[1]), txt, font=num_font, fill=bronze_ink)
        draw_e.text((nx - tw * 0.5 - tb[0], ny - th * 0.5 - tb[1]), txt, font=num_font, fill=dark_emit)
        draw_r.text((nx - tw * 0.5 - tb[0], ny - th * 0.5 - tb[1]), txt, font=num_font, fill=120)

    albedo.save(os.path.join(OUT_DIR, "dial_albedo.png"), optimize=True)
    emissive.save(os.path.join(OUT_DIR, "dial_emissive.png"), optimize=True)
    rough.save(os.path.join(OUT_DIR, "dial_roughness.png"), optimize=True)


if __name__ == "__main__":
    gen_obsidian_marble(2048)
    gen_burgundy_marble(1024)
    gen_travertine(1024)
    gen_brushed_metal("brass", (0.816, 0.635, 0.322), (0.22, 0.36), size=2048, seed=601, vertical=True)
    gen_brushed_metal("bronze", (0.285, 0.215, 0.145), (0.26, 0.44), size=2048, seed=611, vertical=True)
    gen_brushed_metal("bronze_dk", (0.145, 0.115, 0.088), (0.30, 0.48), size=1024, seed=621, vertical=True)
    gen_brushed_metal("gunmetal", (0.155, 0.168, 0.192), (0.26, 0.42), size=1024, seed=631, vertical=True)
    gen_walnut(2048)
    gen_amber_fluted_glass(1024)
    gen_marquee_transom()
    gen_sunburst_dial()
    print("ALL 2K PBR TEXTURES GENERATED CLEANLY!")
