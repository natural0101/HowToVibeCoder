import os, math, time
import numpy as np
import bpy

OUT_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt\textures"
os.makedirs(OUT_DIR, exist_ok=True)

def save_rgba_png(arr_hwc, path, is_srgb=True):
    h, w, c = arr_hwc.shape
    if c == 3:
        rgba = np.ones((h, w, 4), dtype=np.float32)
        rgba[:, :, :3] = np.clip(arr_hwc, 0.0, 1.0)
    else:
        rgba = np.clip(arr_hwc, 0.0, 1.0).astype(np.float32)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=(c == 4), float_buffer=False)
    img.colorspace_settings.name = 'sRGB' if is_srgb else 'Non-Color'
    img.pixels.foreach_set(rgba[::-1, :, :].ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    print(f"Saved {os.path.basename(path)} ({w}x{h})")

def height_to_normal(height, strength=3.0, tile_x=True, tile_y=True):
    if tile_x:
        dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    else:
        dx = np.gradient(height, axis=1)
    if tile_y:
        dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    else:
        dy = np.gradient(height, axis=0)
    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx*nx + ny*ny + nz*nz + 1e-12)
    out = np.stack([nx*inv_len*0.5 + 0.5, ny*inv_len*0.5 + 0.5, nz*inv_len*0.5 + 0.5], axis=-1)
    return np.clip(out, 0.0, 1.0)

def tileable_value_noise(h, w, gh, gw, seed=0):
    rng = np.random.default_rng(seed)
    grid = rng.random((gh, gw), dtype=np.float32)
    ys = np.linspace(0, gh, h, endpoint=False, dtype=np.float32)
    xs = np.linspace(0, gw, w, endpoint=False, dtype=np.float32)
    y0 = np.floor(ys).astype(np.int32)
    x0 = np.floor(xs).astype(np.int32)
    y1 = (y0 + 1) % gh
    x1 = (x0 + 1) % gw
    fy = ys - y0
    fx = xs - x0
    fy = fy * fy * (3.0 - 2.0 * fy)
    fx = fx * fx * (3.0 - 2.0 * fx)
    c00 = grid[y0[:, None], x0[None, :]]
    c10 = grid[y0[:, None], x1[None, :]]
    c01 = grid[y1[:, None], x0[None, :]]
    c11 = grid[y1[:, None], x1[None, :]]
    top = c00 * (1.0 - fx[None, :]) + c10 * fx[None, :]
    bot = c01 * (1.0 - fx[None, :]) + c11 * fx[None, :]
    return top * (1.0 - fy[:, None]) + bot * fy[:, None]

def fbm(h, w, base_g, octaves=4, seed=10):
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    for i in range(octaves):
        g = base_g * (2 ** i)
        acc += amp * tileable_value_noise(h, w, g, g, seed=seed + i * 37)
        norm += amp
        amp *= 0.5
    return acc / norm

def voronoi_pebble(h, w, cells_y, cells_x, jitter=0.82, seed=42):
    rng = np.random.default_rng(seed)
    px = rng.random((cells_y, cells_x), dtype=np.float32) * jitter + (1.0 - jitter) * 0.5
    py = rng.random((cells_y, cells_x), dtype=np.float32) * jitter + (1.0 - jitter) * 0.5
    cval = rng.random((cells_y, cells_x), dtype=np.float32)

    gy = np.linspace(0, cells_y, h, endpoint=False, dtype=np.float32)
    gx = np.linspace(0, cells_x, w, endpoint=False, dtype=np.float32)
    iy = np.floor(gy).astype(np.int32)
    ix = np.floor(gx).astype(np.int32)
    fy = (gy - iy)[:, None]
    fx = (gx - ix)[None, :]

    d1 = np.full((h, w), 1e9, dtype=np.float32)
    d2 = np.full((h, w), 1e9, dtype=np.float32)
    best_val = np.zeros((h, w), dtype=np.float32)

    for dy in (-1, 0, 1):
        ny = (iy + dy) % cells_y
        for dx in (-1, 0, 1):
            nx = (ix + dx) % cells_x
            rx = (dx + px[ny[:, None], nx[None, :]]) - fx
            ry = (dy + py[ny[:, None], nx[None, :]]) - fy
            dist2 = rx * rx + ry * ry
            mask1 = dist2 < d1
            mask2 = (~mask1) & (dist2 < d2)
            d2 = np.where(mask1, d1, np.where(mask2, dist2, d2))
            d1 = np.where(mask1, dist2, d1)
            best_val = np.where(mask1, cval[ny[:, None], nx[None, :]], best_val)

    f1 = np.sqrt(d1)
    f2 = np.sqrt(d2)
    edge = np.clip(f2 - f1, 0.0, 1.0)
    return f1, edge, best_val

# =====================================================================
# 1. BELT LEATHER 2K PBR SET (Rich Espresso-Cognac #5C341E..#3E2112!)
# =====================================================================
def generate_belt_leather_2k():
    t0 = time.time()
    H, W = 2048, 2048
    u = np.linspace(0.0, 1.0, W, endpoint=False, dtype=np.float32)[None, :]
    v = np.linspace(0.0, 1.0, H, endpoint=False, dtype=np.float32)[:, None]

    f1_a, edge_a, cid_a = voronoi_pebble(H, W, cells_y=128, cells_x=88, jitter=0.84, seed=101)
    f1_b, edge_b, cid_b = voronoi_pebble(H, W, cells_y=256, cells_x=176, jitter=0.80, seed=202)
    macro = fbm(H, W, base_g=8, octaves=4, seed=303)
    fine = fbm(H, W, base_g=64, octaves=3, seed=404)

    pebble_a = np.clip(edge_a * 3.4, 0.0, 1.0)
    pebble_a = np.power(pebble_a, 0.48) * (1.0 - 0.16 * f1_a)
    pebble_b = np.power(np.clip(edge_b * 3.2, 0.0, 1.0), 0.55)
    pebble_h = 0.72 * pebble_a + 0.18 * pebble_b + 0.10 * fine

    m_top  = (u < 0.56).astype(np.float32)
    m_edge = ((u >= 0.56) & (u < 0.72)).astype(np.float32)
    m_back = (u >= 0.72).astype(np.float32)

    # Rich Deep Espresso-Cognac Saddle Leather (#3E2112 valleys -> #5C341E mid -> #744225 warm cognac pull-up!)
    pullup = np.clip(0.55 * pebble_h + 0.30 * macro + 0.15 * cid_a, 0.0, 1.0)
    col_valley = np.array([0.165, 0.082, 0.044], dtype=np.float32)  # #2A150B deep espresso crease
    col_mid    = np.array([0.330, 0.180, 0.098], dtype=np.float32)  # #542E19 rich espresso-cognac
    col_crown  = np.array([0.455, 0.258, 0.142], dtype=np.float32)  # #744224 warm cognac saddle highlight

    t1 = np.clip(pullup * 2.0, 0.0, 1.0)[:, :, None]
    t2 = np.clip((pullup - 0.5) * 2.0, 0.0, 1.0)[:, :, None]
    top_rgb = np.where(pullup[:, :, None] < 0.5,
                       col_valley * (1.0 - t1) + col_mid * t1,
                       col_mid * (1.0 - t2) + col_crown * t2)

    u_top_norm = np.clip(u / 0.56, 0.0, 1.0)
    border_dist = np.minimum(u_top_norm, 1.0 - u_top_norm)
    edge_burnish = np.clip(border_dist / 0.08, 0.0, 1.0)
    top_rgb *= (0.65 + 0.35 * edge_burnish[:, :, None])

    # Recessed edge creasing grooves
    g1 = np.exp(-((u_top_norm - 0.050) / 0.009) ** 2)
    g2 = np.exp(-((u_top_norm - 0.950) / 0.009) ** 2)
    crease_groove = np.maximum(g1, g2)
    top_rgb *= (1.0 - 0.38 * crease_groove[:, :, None])

    # Twin saddle-stitching channels
    s_ch1 = np.exp(-((u_top_norm - 0.128) / 0.016) ** 2)
    s_ch2 = np.exp(-((u_top_norm - 0.872) / 0.016) ** 2)
    stitch_groove = np.maximum(s_ch1, s_ch2)
    top_rgb *= (1.0 - 0.28 * stitch_groove[:, :, None])

    # Crisp angled waxed tan linen saddle stitches (#E2B878 popping cleanly against espresso-cognac!)
    n_stitches = 18
    v_rep = (v * n_stitches) % 1.0
    v_centered = v_rep - 0.5

    stitch_mask = np.zeros((H, W), dtype=np.float32)
    stitch_h = np.zeros((H, W), dtype=np.float32)
    hole_mask = np.zeros((H, W), dtype=np.float32)

    for u_center, slant in [(0.128, 0.012), (0.872, -0.012)]:
        du = (u_top_norm - u_center) - slant * v_centered
        rx = du / 0.0140
        ry = np.maximum(0.0, np.abs(v_centered) - 0.25) / 0.13
        rad2 = rx * rx + ry * ry
        prof = np.clip(1.0 - rad2, 0.0, 1.0)
        twist = 0.88 + 0.12 * np.sin((v_centered * 24.0 + du * 160.0) * math.pi)
        sh = np.sqrt(prof) * twist
        stitch_mask = np.maximum(stitch_mask, np.clip(prof * 3.8, 0.0, 1.0))
        stitch_h = np.maximum(stitch_h, sh)
        for end_v in (-0.38, 0.38):
            hd2 = ((u_top_norm - u_center - slant * end_v) / 0.012) ** 2 + ((v_centered - end_v) / 0.075) ** 2
            hole_mask = np.maximum(hole_mask, np.exp(-hd2 * 2.2))

    top_rgb *= (1.0 - 0.60 * hole_mask[:, :, None] * (1.0 - stitch_mask[:, :, None]))
    thread_col = np.array([0.89, 0.72, 0.46], dtype=np.float32) * (0.84 + 0.22 * stitch_h[:, :, None])
    top_rgb = top_rgb * (1.0 - stitch_mask[:, :, None]) + thread_col * stitch_mask[:, :, None]

    h_top = pebble_h * 0.58 - 0.24 * crease_groove - 0.18 * stitch_groove - 0.38 * hole_mask + 0.78 * stitch_h
    r_top = np.clip(0.56 - 0.14 * pebble_h + 0.09 * crease_groove + 0.16 * stitch_mask, 0.40, 0.74)
    ao_top = np.clip(0.75 + 0.25 * pebble_h - 0.24 * crease_groove - 0.35 * hole_mask + 0.18 * stitch_mask, 0.35, 1.0)

    # Burnished dark waxed side edges
    edge_grain = fbm(H, W, base_g=32, octaves=3, seed=505)
    edge_rgb = np.array([0.16, 0.080, 0.042], dtype=np.float32) * (0.84 + 0.28 * edge_grain[:, :, None])
    h_edge = 0.45 + 0.08 * edge_grain
    r_edge = np.full((H, W), 0.35, dtype=np.float32) + 0.07 * edge_grain
    ao_edge = np.full((H, W), 0.90, dtype=np.float32)

    # Rich warm espresso-tan rough-out suede underside
    suede_n = fbm(H, W, base_g=48, octaves=4, seed=606)
    suede_rgb = np.array([0.34, 0.20, 0.115], dtype=np.float32) * (0.80 + 0.34 * suede_n[:, :, None])
    h_back = 0.40 + 0.28 * suede_n
    r_back = np.clip(0.78 + 0.12 * suede_n, 0.72, 0.92)
    ao_back = np.clip(0.80 + 0.20 * suede_n, 0.65, 1.0)

    albedo = top_rgb * m_top[:, :, None] + edge_rgb * m_edge[:, :, None] + suede_rgb * m_back[:, :, None]
    height = h_top * m_top + h_edge * m_edge + h_back * m_back
    rough  = r_top * m_top + r_edge * m_edge + r_back * m_back
    ao     = ao_top * m_top + ao_edge * m_edge + ao_back * m_back
    metal  = np.zeros((H, W), dtype=np.float32)

    normal = height_to_normal(height, strength=6.2, tile_x=False, tile_y=True)
    orm = np.stack([ao, rough, metal], axis=-1)

    save_rgba_png(albedo, os.path.join(OUT_DIR, "belt_leather_albedo.png"), is_srgb=True)
    save_rgba_png(normal, os.path.join(OUT_DIR, "belt_leather_normal.png"), is_srgb=False)
    save_rgba_png(orm,    os.path.join(OUT_DIR, "belt_leather_orm.png"),    is_srgb=False)
    print(f"Leather 2K done in {time.time()-t0:.1f}s (mean top RGB={albedo[:,:1140,:].mean(axis=(0,1))})")

# =====================================================================
# 2. ANTIQUE BRUSHED BRASS 1K PBR SET (Cleaner micro-brushed, smoother!)
# =====================================================================
def generate_brass_1k():
    H, W = 1024, 1024
    # Fine silky brushed metal streaks along V (length of bars!) + warm aged cast patina
    streak = tileable_value_noise(H, W, 32, 256, seed=701) * 0.55 + tileable_value_noise(H, W, 64, 512, seed=702) * 0.45
    patina = fbm(H, W, base_g=8, octaves=4, seed=703)
    micro  = tileable_value_noise(H, W, 128, 128, seed=704)

    c_bright = np.array([0.86, 0.68, 0.31], dtype=np.float32)
    c_patina = np.array([0.55, 0.41, 0.17], dtype=np.float32)
    t = np.clip(0.68 * patina + 0.32 * streak, 0.0, 1.0)[:, :, None]
    albedo = c_patina * (1.0 - t) + c_bright * t

    height = 0.50 * streak + 0.25 * patina + 0.25 * micro
    # Keep normal gentle (0.95) so solid cast brass looks silky machined/burnished, not rough bark!
    normal = height_to_normal(height, strength=0.95, tile_x=True, tile_y=True)
    rough  = np.clip(0.20 + 0.11 * (1.0 - patina) + 0.04 * (1.0 - streak), 0.18, 0.34)
    metal  = np.full((H, W), 0.94, dtype=np.float32)
    ao     = np.clip(0.86 + 0.14 * patina, 0.74, 1.0)
    orm    = np.stack([ao, rough, metal], axis=-1)

    save_rgba_png(albedo, os.path.join(OUT_DIR, "belt_brass_albedo.png"), is_srgb=True)
    save_rgba_png(normal, os.path.join(OUT_DIR, "belt_brass_normal.png"), is_srgb=False)
    save_rgba_png(orm,    os.path.join(OUT_DIR, "belt_brass_orm.png"),    is_srgb=False)

# =====================================================================
# 3. HAND SKIN 1K PBR SET (Richer Warm Studio Skin, ZERO pale grey clay!)
# =====================================================================
def generate_skin_1k():
    H, W = 1024, 1024
    f1, edge, _ = voronoi_pebble(H, W, cells_y=180, cells_x=180, jitter=0.88, seed=801)
    macro = fbm(H, W, base_g=6, octaves=4, seed=802)
    pores = fbm(H, W, base_g=64, octaves=3, seed=803)

    # Rich warm natural studio skin (#DEAA88 base + #C8886B warm rose-terracotta subsurface blush!)
    base_skin  = np.array([0.87, 0.66, 0.53], dtype=np.float32)
    warm_blush = np.array([0.78, 0.53, 0.42], dtype=np.float32)
    warm_hi    = np.array([0.92, 0.73, 0.60], dtype=np.float32)

    m1 = np.clip((macro - 0.30) * 2.0, 0.0, 1.0)[:, :, None]
    albedo = warm_blush * (1.0 - m1) + base_skin * m1
    albedo = albedo * (0.93 + 0.09 * pores[:, :, None])
    albedo = np.clip(albedo * 0.94 + warm_hi * 0.06, 0.0, 1.0)

    skin_h = 0.45 * np.clip(edge * 2.0, 0.0, 1.0) + 0.55 * pores
    normal = height_to_normal(skin_h, strength=0.75, tile_x=True, tile_y=True)
    rough  = np.clip(0.49 + 0.09 * (1.0 - macro) + 0.04 * pores, 0.46, 0.60)
    metal  = np.zeros((H, W), dtype=np.float32)
    ao     = np.clip(0.92 + 0.08 * pores, 0.85, 1.0)
    orm    = np.stack([ao, rough, metal], axis=-1)

    save_rgba_png(albedo, os.path.join(OUT_DIR, "fps_skin_albedo.png"), is_srgb=True)
    save_rgba_png(normal, os.path.join(OUT_DIR, "fps_skin_normal.png"), is_srgb=False)
    save_rgba_png(orm,    os.path.join(OUT_DIR, "fps_skin_orm.png"),    is_srgb=False)

# =====================================================================
# 4. CRIMSON WOOL BLAZER TWILL 1K PBR SET
# =====================================================================
def generate_wool_1k():
    H, W = 1024, 1024
    y = np.arange(H, dtype=np.float32)[:, None]
    x = np.arange(W, dtype=np.float32)[None, :]
    twill = 0.5 + 0.5 * np.sin((x + y) * (2.0 * math.pi / 6.0))
    cross = 0.5 + 0.5 * np.sin((x - y) * (2.0 * math.pi / 3.0))
    fuzz  = fbm(H, W, base_g=32, octaves=3, seed=901)
    weave = 0.58 * twill + 0.24 * cross + 0.18 * fuzz

    gray = np.clip(0.80 + 0.20 * weave, 0.76, 1.0)
    albedo = np.stack([gray, gray, gray], axis=-1)
    normal = height_to_normal(weave, strength=2.4, tile_x=True, tile_y=True)
    rough  = np.clip(0.78 + 0.12 * (1.0 - weave), 0.74, 0.92)
    metal  = np.zeros((H, W), dtype=np.float32)
    ao     = np.clip(0.84 + 0.16 * weave, 0.72, 1.0)
    orm    = np.stack([ao, rough, metal], axis=-1)

    save_rgba_png(albedo, os.path.join(OUT_DIR, "blazer_wool_albedo.png"), is_srgb=True)
    save_rgba_png(normal, os.path.join(OUT_DIR, "blazer_wool_normal.png"), is_srgb=False)
    save_rgba_png(orm,    os.path.join(OUT_DIR, "blazer_wool_orm.png"),    is_srgb=False)

# =====================================================================
# 5. CRISP COTTON SHIRT CUFF 512x512 PBR SET
# =====================================================================
def generate_cotton_512():
    H, W = 512, 512
    y = np.arange(H, dtype=np.float32)[:, None]
    x = np.arange(W, dtype=np.float32)[None, :]
    poplin = 0.5 + 0.25 * np.sin(x * (2.0 * math.pi / 4.0)) + 0.25 * np.sin(y * (2.0 * math.pi / 4.0))
    fine = fbm(H, W, base_g=16, octaves=3, seed=950)
    h = 0.65 * poplin + 0.35 * fine
    base = np.array([0.94, 0.92, 0.885], dtype=np.float32)
    albedo = base[None, None, :] * (0.94 + 0.06 * h[:, :, None])
    normal = height_to_normal(h, strength=1.2, tile_x=True, tile_y=True)
    rough  = np.clip(0.70 + 0.10 * (1.0 - h), 0.64, 0.82)
    orm    = np.stack([np.full((H, W), 0.95, dtype=np.float32), rough, np.zeros((H, W), dtype=np.float32)], axis=-1)

    save_rgba_png(albedo, os.path.join(OUT_DIR, "shirt_cotton_albedo.png"), is_srgb=True)
    save_rgba_png(normal, os.path.join(OUT_DIR, "shirt_cotton_normal.png"), is_srgb=False)
    save_rgba_png(orm,    os.path.join(OUT_DIR, "shirt_cotton_orm.png"),    is_srgb=False)

generate_belt_leather_2k()
generate_brass_1k()
generate_skin_1k()
generate_wool_1k()
generate_cotton_512()
print("ALL PBR TEXTURES REGENERATED!")
