import math
import os
import random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

def load_font(name, size):
    path = os.path.join(FONT_DIR, name)
    if os.path.exists(path):
        return ImageFont.truetype(path, size)
    return ImageFont.load_default()

def add_brushed_noise(img, vertical=True, strength=10, seed=42):
    """Adds subtle brushed metal grain streaks + fine micro-noise."""
    rng = random.Random(seed)
    w, h = img.size
    overlay = Image.new('RGB', (w, h), (128, 128, 128))
    px = overlay.load()
    if vertical:
        col_bias = [rng.randint(-strength, strength) for _ in range(w)]
        for x in range(w):
            cb = col_bias[x]
            for y in range(0, h, 2):
                v = 128 + cb + rng.randint(-strength // 2, strength // 2)
                v = max(0, min(255, v))
                px[x, y] = (v, v, v)
                if y + 1 < h:
                    px[x, y + 1] = (v, v, v)
    else:
        row_bias = [rng.randint(-strength, strength) for _ in range(h)]
        for y in range(h):
            rb = row_bias[y]
            for x in range(0, w, 2):
                v = 128 + rb + rng.randint(-strength // 2, strength // 2)
                v = max(0, min(255, v))
                px[x, y] = (v, v, v)
                if x + 1 < w:
                    px[x + 1, y] = (v, v, v)
    src = img.load()
    ov = overlay.load()
    for y in range(h):
        for x in range(w):
            r, g, b = src[x, y]
            d = ov[x, y][0] - 128
            src[x, y] = (max(0, min(255, r + d)), max(0, min(255, g + d)), max(0, min(255, b + d)))
    return img

def draw_centered_text(draw, box, text, font, fill, shadow=None, stroke_width=0, stroke_fill=None):
    x0, y0, x1, y1 = box
    bbox = draw.textbbox((0, 0), text, font=font, stroke_width=stroke_width)
    tw = bbox[2] - bbox[0]
    th = bbox[3] - bbox[1]
    tx = x0 + (x1 - x0 - tw) // 2 - bbox[0]
    ty = y0 + (y1 - y0 - th) // 2 - bbox[1]
    if shadow is not None:
        sx, sy, sc = shadow
        draw.text((tx + sx, ty + sy), text, font=font, fill=sc)
    draw.text((tx, ty), text, font=font, fill=fill, stroke_width=stroke_width, stroke_fill=stroke_fill)

def make_cabinet_textures():
    w, h = (1024, 1024)
    img = Image.new('RGB', (w, h), (34, 32, 36))
    draw = ImageDraw.Draw(img)
    for y in range(h):
        t = y / h
        r = int(38 - 10 * t)
        g = int(35 - 9 * t)
        b = int(39 - 9 * t)
        draw.line([(0, y), (w, y)], fill=(r, g, b))
    add_brushed_noise(img, vertical=True, strength=7, seed=101)
    draw = ImageDraw.Draw(img)
    for pad, col in [(2, (20, 18, 22)), (6, (50, 46, 52)), (10, (28, 26, 30))]:
        draw.rectangle([pad, pad, w - pad, h - pad], outline=col, width=2)
    for rx in (36, w - 36):
        for ry in (36, h - 36):
            draw.ellipse([rx - 7, ry - 7, rx + 7, ry + 7], fill=(22, 20, 24), outline=(66, 62, 68), width=2)
            draw.ellipse([rx - 3, ry - 4, rx + 1, ry], fill=(82, 78, 84))
    img.save(os.path.join(OUT_DIR, 'vend_cabinet_bc.png'))
    rough = Image.new('RGB', (w, h), (102, 102, 102))
    add_brushed_noise(rough, vertical=True, strength=14, seed=102)
    rough.save(os.path.join(OUT_DIR, 'vend_cabinet_rough.png'))

def make_brass_texture():
    w, h = (512, 512)
    img = Image.new('RGB', (w, h), (186, 146, 78))
    draw = ImageDraw.Draw(img)
    for y in range(h):
        s = math.sin(y / h * math.pi)
        r = int(162 + 38 * s)
        g = int(124 + 34 * s)
        b = int(60 + 24 * s)
        draw.line([(0, y), (w, y)], fill=(r, g, b))
    add_brushed_noise(img, vertical=False, strength=9, seed=201)
    img.save(os.path.join(OUT_DIR, 'vend_brass_bc.png'))

def make_marquee_texture():
    w, h = (1024, 256)
    img = Image.new('RGB', (w, h), (44, 26, 14))
    px = img.load()
    for y in range(h):
        ny = (y - h * 0.5) / (h * 0.5)
        for x in range(w):
            nx = (x - w * 0.5) / (w * 0.52)
            d = math.sqrt(nx * nx * 0.72 + ny * ny * 1.15)
            glow = max(0.0, 1.0 - d * 0.68)
            glow = glow * glow * 0.75 + glow * 0.25
            r = int(42 + 195 * glow)
            g = int(24 + 132 * glow)
            b = int(12 + 52 * glow)
            px[x, y] = (min(255, r), min(255, g), min(255, b))
    draw = ImageDraw.Draw(img)
    for y in range(18, h - 18, 12):
        draw.line([(26, y), (w - 26, y)], fill=(86, 52, 24), width=1)
    gold = (242, 206, 128)
    gold_dim = (176, 134, 64)
    dark = (34, 18, 10)
    draw.rectangle([14, 14, w - 15, h - 15], outline=gold, width=4)
    draw.rectangle([24, 24, w - 25, h - 25], outline=dark, width=3)
    draw.rectangle([29, 29, w - 30, h - 30], outline=gold_dim, width=2)
    for cx, sx in [(28, 1), (w - 29, -1)]:
        for cy, sy in [(28, 1), (h - 29, -1)]:
            draw.polygon([(cx, cy), (cx + sx * 42, cy), (cx + sx * 24, cy + sy * 18), (cx, cy + sy * 18)], fill=gold_dim, outline=dark)
            draw.polygon([(cx, cy), (cx + sx * 18, cy), (cx + sx * 18, cy + sy * 42), (cx, cy + sy * 24)], fill=gold_dim, outline=dark)
            draw.line([(cx + sx * 6, cy + sy * 6), (cx + sx * 52, cy + sy * 52)], fill=gold, width=2)
    for mx in (110, w - 110):
        my = h // 2
        for ang_deg in range(0, 360, 30):
            rad = math.radians(ang_deg)
            r_out = 34 if ang_deg % 60 == 0 else 22
            draw.line([(mx + math.cos(rad) * 10, my + math.sin(rad) * 10), (mx + math.cos(rad) * r_out, my + math.sin(rad) * r_out)], fill=gold, width=2)
        draw.polygon([(mx, my - 12), (mx + 12, my), (mx, my + 12), (mx - 12, my)], fill=gold, outline=dark)
    f_title = load_font('georgiab.ttf', 54)
    f_sub = load_font('bahnschrift.ttf', 26)
    draw_centered_text(draw, (145, 42, w - 145, 148), 'ЭНТРОПИК · БУФЕТ 24/7', f_title, fill=(255, 238, 188), shadow=(3, 4, (28, 14, 6)), stroke_width=1, stroke_fill=(44, 22, 10))
    div_y = 156
    draw.line([(210, div_y), (w // 2 - 18, div_y)], fill=gold, width=2)
    draw.line([(w // 2 + 18, div_y), (w - 210, div_y)], fill=gold, width=2)
    draw.polygon([(w // 2, div_y - 7), (w // 2 + 10, div_y), (w // 2, div_y + 7), (w // 2 - 10, div_y)], fill=gold, outline=dark)
    draw_centered_text(draw, (170, 168, w - 170, 222), 'КОФЕ   ·   СНЕКИ   ·   НАПИТКИ', f_sub, fill=(238, 198, 122), shadow=(2, 2, (28, 14, 6)))
    img.save(os.path.join(OUT_DIR, 'vend_marquee_bc.png'))

def make_interior_back_texture():
    w, h = (512, 1024)
    img = Image.new('RGB', (w, h), (52, 54, 58))
    px = img.load()
    for y in range(h):
        ny = y / h
        top_light = math.exp(-ny * 2.2) * 0.55 + 0.45
        for x in range(w):
            nx = abs(x - w * 0.5) / (w * 0.5)
            side_ao = 1.0 - 0.28 * (nx * nx)
            band = 1.0
            for sy in (0.24, 0.47, 0.7, 0.92):
                dy = ny - sy
                if 0.0 < dy < 0.075:
                    band *= 0.68 + 0.32 * (dy / 0.075)
            v = top_light * side_ao * band
            r = int(min(255, 118 * v))
            g = int(min(255, 116 * v))
            b = int(min(255, 112 * v))
            px[x, y] = (r, g, b)
    add_brushed_noise(img, vertical=True, strength=6, seed=303)
    draw = ImageDraw.Draw(img)
    for x in range(42, w - 30, 56):
        draw.line([(x, 24), (x, h - 24)], fill=(44, 45, 48), width=3)
        draw.line([(x + 3, 24), (x + 3, h - 24)], fill=(116, 118, 122), width=1)
    for y in range(h - 140, h - 40, 14):
        draw.rectangle([72, y, w - 72, y + 6], fill=(26, 28, 32), outline=(88, 90, 94))
    img.save(os.path.join(OUT_DIR, 'vend_interior_bc.png'))

def make_price_rails_texture():
    w, h = (1024, 256)
    img = Image.new('RGB', (w, h), (22, 22, 26))
    draw = ImageDraw.Draw(img)
    rows = [[('A1', '65₽'), ('A2', '75₽'), ('A3', '60₽'), ('A4', '85₽')], [('B1', '80₽'), ('B2', '90₽'), ('B3', '70₽'), ('B4', '95₽')], [('C1', '95₽'), ('C2', '110₽'), ('C3', '85₽'), ('C4', '120₽'), ('C5', '90₽')], [('D1', '75₽'), ('D2', '95₽'), ('D3', '120₽'), ('D4', '105₽'), ('D5', '80₽')]]
    f_code = load_font('consolab.ttf', 22)
    f_price = load_font('segoeuib.ttf', 24)
    row_h = h // 4
    for r_idx, items in enumerate(rows):
        y0 = r_idx * row_h
        y1 = y0 + row_h
        draw.rectangle([0, y0, w, y1], fill=(24, 23, 26))
        draw.line([(0, y0 + 2), (w, y0 + 2)], fill=(156, 124, 68), width=2)
        draw.line([(0, y1 - 3), (w, y1 - 3)], fill=(102, 82, 46), width=2)
        n = len(items)
        slot_w = w / n
        for i, (code, price) in enumerate(items):
            cx = int((i + 0.5) * slot_w)
            tag_w = int(slot_w * 0.72)
            tx0 = cx - tag_w // 2
            tx1 = cx + tag_w // 2
            ty0 = y0 + 10
            ty1 = y1 - 10
            draw.rectangle([tx0, ty0, tx1, ty1], fill=(238, 229, 208), outline=(146, 118, 68), width=2)
            badge_x1 = tx0 + int(tag_w * 0.38)
            draw.rectangle([tx0 + 2, ty0 + 2, badge_x1, ty1 - 2], fill=(32, 26, 22))
            draw_centered_text(draw, (tx0 + 2, ty0 + 2, badge_x1, ty1 - 2), code, f_code, fill=(244, 208, 124))
            draw_centered_text(draw, (badge_x1 + 2, ty0 + 2, tx1 - 2, ty1 - 2), price, f_price, fill=(28, 22, 18))
    img.save(os.path.join(OUT_DIR, 'vend_price_rails_bc.png'))

def make_snack_atlas():
    W, H = (2048, 1024)
    img = Image.new('RGB', (W, H), (30, 30, 30))
    draw = ImageDraw.Draw(img)
    snacks = [dict(name='КРЕНДЕЛЬКИ', sub='С МОРСКОЙ СОЛЬЮ', weight='85 г', brand='АРБАТ', bg=(32, 48, 76), panel=(236, 224, 198), accent=(186, 138, 64), text=(28, 36, 54), motif='pretzel'), dict(name='ОРЕХИ ЛЮКС', sub='ЖАРЕНЫЙ МИНДАЛЬ', weight='70 г', brand='БУФЕТ №1', bg=(34, 62, 46), panel=(234, 218, 182), accent=(196, 148, 68), text=(26, 44, 30), motif='nuts'), dict(name='ВАФЛИ КРЕМ', sub='ЛЕСНОЙ ОРЕХ', weight='65 г', brand='МОСКВА', bg=(112, 34, 42), panel=(242, 232, 212), accent=(206, 162, 82), text=(74, 22, 26), motif='wafer'), dict(name='ТЁМНЫЙ 72%', sub='ГОРЬКИЙ ШОКОЛАД', weight='90 г', brand='КАКАО 98', bg=(36, 26, 24), panel=(56, 38, 32), accent=(214, 172, 92), text=(242, 224, 178), motif='choco'), dict(name='ЧИПСЫ ПЕЧЬ', sub='СОЛЬ И ПЕРЕЦ', weight='100 г', brand='ХРУСТ', bg=(40, 38, 42), panel=(192, 128, 58), accent=(238, 214, 162), text=(28, 22, 18), motif='chips'), dict(name='СУХАРИКИ', sub='РЖАНЫЕ С ЧЕСНОКОМ', weight='80 г', brand='ПЕКАРНЯ', bg=(134, 62, 38), panel=(240, 226, 196), accent=(184, 136, 62), text=(64, 28, 16), motif='rye'), dict(name='БАТОНЧИК', sub='НУГА И КАРАМЕЛЬ', weight='55 г', brand='СЛАДКИЙ', bg=(68, 38, 26), panel=(148, 42, 36), accent=(224, 182, 96), text=(248, 236, 206), motif='bar'), dict(name='КРЕКЕР СЫР', sub='ВЫДЕРЖАННЫЙ ЧЕДДЕР', weight='75 г', brand='КЛАССИК', bg=(74, 44, 66), panel=(232, 198, 122), accent=(246, 236, 212), text=(52, 28, 44), motif='cracker')]
    f_brand = load_font('bahnschrift.ttf', 24)
    f_name = load_font('georgiab.ttf', 44)
    f_sub = load_font('segoeuib.ttf', 22)
    f_wt = load_font('consolab.ttf', 20)
    for idx, s in enumerate(snacks):
        gx = idx % 4
        gy = idx // 4
        x0, y0 = (gx * 512, gy * 512)
        tile = Image.new('RGB', (512, 512), s['bg'])
        td = ImageDraw.Draw(tile)
        tpx = tile.load()
        br, bg_c, bb = s['bg']
        for py in range(512):
            vy = math.sin(py / 512.0 * math.pi)
            for px_i in range(512):
                vx = math.sin(px_i / 512.0 * math.pi)
                sheen = math.exp(-((px_i - 165) / 62.0) ** 2) * 0.24 * vy
                shade = 0.72 + 0.34 * (vx * 0.65 + vy * 0.35) + sheen
                tpx[px_i, py] = (min(255, int(br * shade + sheen * 95)), min(255, int(bg_c * shade + sheen * 90)), min(255, int(bb * shade + sheen * 85)))
        td = ImageDraw.Draw(tile)
        for sy0, sy1 in [(0, 48), (464, 512)]:
            td.rectangle([0, sy0, 512, sy1], fill=s['accent'])
            for cx in range(0, 512, 12):
                td.line([(cx, sy0), (cx, sy1)], fill=(max(0, s['accent'][0] - 45), max(0, s['accent'][1] - 45), max(0, s['accent'][2] - 45)), width=3)
            td.line([(0, sy1 if sy0 == 0 else sy0), (512, sy1 if sy0 == 0 else sy0)], fill=(250, 240, 210), width=3)
        td.rectangle([28, 66, 484, 446], outline=s['accent'], width=4)
        td.rectangle([38, 76, 474, 436], outline=s['panel'], width=2)
        td.rectangle([136, 72, 376, 114], fill=s['accent'], outline=(30, 22, 16), width=2)
        draw_centered_text(td, (136, 74, 376, 112), s['brand'], f_brand, fill=(28, 22, 18))
        td.rounded_rectangle([54, 128, 458, 278], radius=16, fill=s['panel'], outline=s['accent'], width=3)
        draw_centered_text(td, (60, 138, 452, 212), s['name'], f_name, fill=s['text'])
        td.line([(106, 218), (406, 218)], fill=s['accent'], width=3)
        draw_centered_text(td, (60, 224, 452, 268), s['sub'], f_sub, fill=s['text'])
        cx, cy = (256, 354)
        td.ellipse([cx - 88, cy - 60, cx + 88, cy + 60], fill=(24, 20, 18), outline=s['accent'], width=4)
        td.ellipse([cx - 80, cy - 52, cx + 80, cy + 52], fill=(48, 36, 28))
        m = s['motif']
        if m == 'pretzel':
            td.ellipse([cx - 52, cy - 30, cx + 10, cy + 28], outline=(196, 132, 58), width=11)
            td.ellipse([cx - 10, cy - 30, cx + 52, cy + 28], outline=(196, 132, 58), width=11)
            td.arc([cx - 46, cy - 36, cx + 46, cy + 36], 180, 360, fill=(214, 152, 74), width=10)
            for sx, sy in [(-34, -12), (24, -14), (0, 8), (-18, 16), (34, 10), (4, -22)]:
                td.rectangle([cx + sx - 3, cy + sy - 3, cx + sx + 3, cy + sy + 3], fill=(250, 246, 236))
        elif m == 'nuts':
            for nx, ny, ang, col in [(-32, -8, 0, (176, 118, 58)), (18, -14, 0, (206, 154, 86)), (-6, 14, 0, (158, 102, 48)), (36, 12, 0, (192, 138, 72))]:
                td.ellipse([cx + nx - 22, cy + ny - 13, cx + nx + 22, cy + ny + 13], fill=col, outline=(88, 52, 22), width=2)
                td.line([(cx + nx - 12, cy + ny), (cx + nx + 12, cy + ny)], fill=(116, 72, 32), width=2)
        elif m == 'wafer':
            td.rectangle([cx - 56, cy - 28, cx + 56, cy + 28], fill=(212, 168, 98), outline=(120, 74, 34), width=3)
            for k in range(-48, 56, 14):
                td.line([(cx + k, cy - 26), (cx + k + 18, cy + 26)], fill=(156, 108, 54), width=2)
                td.line([(cx + k + 18, cy - 26), (cx + k, cy + 26)], fill=(156, 108, 54), width=2)
        elif m == 'choco':
            for r in range(2):
                for c in range(4):
                    bx = cx - 56 + c * 28
                    by = cy - 24 + r * 24
                    td.rectangle([bx, by, bx + 25, by + 21], fill=(74, 42, 30), outline=(42, 22, 14), width=2)
                    td.rectangle([bx + 4, by + 4, bx + 21, by + 17], fill=(96, 58, 42))
        elif m == 'chips':
            for ox, oy, col in [(-28, 4, (226, 180, 78)), (22, 8, (214, 164, 66)), (0, -10, (238, 198, 94))]:
                td.ellipse([cx + ox - 34, cy + oy - 22, cx + ox + 34, cy + oy + 22], fill=col, outline=(168, 114, 38), width=3)
        elif m == 'rye':
            for ox, oy in [(-36, -6), (-8, 12), (26, -8), (4, -18), (34, 14)]:
                td.rounded_rectangle([cx + ox - 18, cy + oy - 10, cx + ox + 18, cy + oy + 10], radius=4, fill=(146, 98, 54), outline=(82, 48, 22), width=2)
        elif m == 'bar':
            td.rounded_rectangle([cx - 60, cy - 20, cx + 60, cy + 20], radius=6, fill=(104, 58, 34), outline=(218, 174, 88), width=2)
            td.rectangle([cx - 48, cy - 6, cx + 48, cy + 8], fill=(214, 152, 68))
        elif m == 'cracker':
            for ox, oy in [(-24, -4), (24, 4)]:
                td.rectangle([cx + ox - 26, cy + oy - 24, cx + ox + 26, cy + oy + 24], fill=(224, 176, 76), outline=(158, 108, 36), width=3)
                for dx in (-12, 0, 12):
                    for dy in (-10, 10):
                        td.ellipse([cx + ox + dx - 2, cy + oy + dy - 2, cx + ox + dx + 2, cy + oy + dy + 2], fill=(138, 88, 28))
        td.rounded_rectangle([368, 392, 462, 428], radius=6, fill=(26, 22, 20), outline=s['accent'], width=2)
        draw_centered_text(td, (368, 392, 462, 428), s['weight'], f_wt, fill=(242, 228, 194))
        img.paste(tile, (x0, y0))
    img.save(os.path.join(OUT_DIR, 'vend_snacks_atlas_bc.png'))

def make_beverage_atlas():
    W, H = (2048, 1024)
    img = Image.new('RGB', (W, H), (30, 30, 34))
    drinks = [dict(name='ЭСПРЕССО', sub='ХОЛОДНЫЙ КОФЕ', vol='0.33 Л', bg=(26, 24, 28), stripe=(192, 144, 72), band=(58, 40, 28), text=(246, 226, 182), accent=(224, 178, 96)), dict(name='ТОНИК', sub='КЛАССИЧЕСКИЙ', vol='0.33 Л', bg=(24, 42, 72), stripe=(210, 218, 228), band=(238, 242, 246), text=(22, 38, 66), accent=(182, 198, 216)), dict(name='КОЛА 98', sub='ОРИГИНАЛЬНАЯ', vol='0.33 Л', bg=(122, 24, 30), stripe=(242, 232, 210), band=(44, 16, 18), text=(246, 234, 210), accent=(214, 174, 98)), dict(name='ИМБИРЬ', sub='ПРЯНЫЙ ЭЛЬ', vol='0.33 Л', bg=(28, 76, 52), stripe=(228, 196, 114), band=(242, 234, 206), text=(24, 62, 42), accent=(206, 168, 84)), dict(name='ЦИТРУС', sub='КРАСНЫЙ АПЕЛЬСИН', vol='0.33 Л', bg=(154, 66, 28), stripe=(244, 222, 174), band=(42, 24, 20), text=(248, 230, 188), accent=(232, 174, 86)), dict(name='НАРЗАН', sub='МИНЕРАЛЬНАЯ ВОДА', vol='0.5 Л', bg=(236, 234, 224), stripe=(36, 74, 116), band=(32, 62, 98), text=(242, 240, 232), accent=(186, 146, 74)), dict(name='ЧАЙ', sub='ЧЁРНЫЙ С ЛИМОНОМ', vol='0.5 Л', bg=(238, 224, 186), stripe=(96, 62, 28), band=(122, 78, 32), text=(248, 236, 204), accent=(196, 152, 64)), dict(name='КОЛД БРЮ', sub='ЭФИОПИЯ · 18 ЧАСОВ', vol='0.35 Л', bg=(28, 24, 22), stripe=(204, 158, 82), band=(44, 36, 30), text=(240, 214, 158), accent=(216, 172, 94)), dict(name='ТАРХУН', sub='ЭСТРАГОН · ГОСТ', vol='0.5 Л', bg=(238, 232, 212), stripe=(28, 92, 54), band=(24, 78, 46), text=(244, 232, 192), accent=(198, 156, 72)), dict(name='БАЙКАЛ', sub='ТРАВЯНОЙ НАПИТОК', vol='0.5 Л', bg=(34, 52, 44), stripe=(226, 208, 168), band=(236, 226, 202), text=(26, 44, 36), accent=(188, 148, 72))]
    f_name = load_font('georgiab.ttf', 30)
    f_sub = load_font('bahnschrift.ttf', 17)
    f_vol = load_font('consolab.ttf', 17)
    cell_w = W // 5
    cell_h = H // 2
    for idx, d in enumerate(drinks):
        gx = idx % 5
        gy = idx // 5
        tile = Image.new('RGB', (cell_w, cell_h), d['bg'])
        tpx = tile.load()
        br, bg_c, bb = d['bg']
        for py in range(cell_h):
            for px_i in range(cell_w):
                u = px_i / float(cell_w)
                spec = math.exp(-((u - 0.3) / 0.11) ** 2) * 0.28 + math.exp(-((u - 0.78) / 0.08) ** 2) * 0.12
                shade = 0.84 + spec
                tpx[px_i, py] = (min(255, int(br * shade + spec * 90)), min(255, int(bg_c * shade + spec * 90)), min(255, int(bb * shade + spec * 90)))
        td = ImageDraw.Draw(tile)
        td.rectangle([0, 0, cell_w, 34], fill=d['stripe'])
        td.rectangle([0, cell_h - 34, cell_w, cell_h], fill=d['stripe'])
        td.line([(0, 44), (cell_w, 44)], fill=d['accent'], width=4)
        td.line([(0, cell_h - 44), (cell_w, cell_h - 44)], fill=d['accent'], width=4)
        td.rectangle([0, 148, cell_w, 340], fill=d['band'])
        td.line([(0, 148), (cell_w, 148)], fill=d['accent'], width=5)
        td.line([(0, 340), (cell_w, 340)], fill=d['accent'], width=5)
        cx = cell_w // 2
        td.polygon([(cx, 76), (cx + 38, 108), (cx, 138), (cx - 38, 108)], fill=d['accent'], outline=(28, 22, 18))
        td.polygon([(cx, 88), (cx + 22, 108), (cx, 126), (cx - 22, 108)], fill=d['bg'])
        draw_centered_text(td, (18, 162, cell_w - 18, 250), d['name'], f_name, fill=d['text'])
        td.line([(56, 258), (cell_w - 56, 258)], fill=d['accent'], width=2)
        draw_centered_text(td, (18, 266, cell_w - 18, 326), d['sub'], f_sub, fill=d['text'])
        draw_centered_text(td, (18, 366, cell_w - 18, 412), d['vol'], f_vol, fill=d['stripe'])
        rng = random.Random(800 + idx)
        vb = td.textbbox((0, 0), d['vol'], font=f_vol)
        vw, vh = (vb[2] - vb[0], vb[3] - vb[1])
        volume_clearance = ((cell_w - vw) / 2 - 8, (366 + 412 - vh) / 2 - 8, (cell_w + vw) / 2 + 8, (366 + 412 + vh) / 2 + 8)
        for _ in range(28):
            dx = rng.randint(14, cell_w - 14)
            dy = rng.choice([rng.randint(48, 140), rng.randint(352, cell_h - 48)])
            dr = rng.randint(2, 4)
            if dx + dr >= volume_clearance[0] and dx - dr <= volume_clearance[2] and (dy + dr >= volume_clearance[1]) and (dy - dr <= volume_clearance[3]):
                continue
            td.ellipse([dx - dr, dy - dr, dx + dr, dy + dr], fill=(220, 232, 238))
            td.ellipse([dx - dr + 1, dy + 1, dx + dr, dy + dr], fill=(92, 104, 114))
        img.paste(tile, (gx * cell_w, gy * cell_h))
    img.save(os.path.join(OUT_DIR, 'vend_beverages_atlas_bc.png'))

def make_control_textures():
    led = Image.new('RGB', (512, 192), (10, 16, 14))
    ld = ImageDraw.Draw(led)
    ld.rectangle([8, 8, 504, 184], fill=(12, 24, 18), outline=(56, 72, 62), width=4)
    for y in range(14, 178, 6):
        ld.line([(14, y), (498, y)], fill=(18, 34, 24), width=1)
    f_led_big = load_font('consolab.ttf', 40)
    f_led_sm = load_font('consolab.ttf', 28)
    draw_centered_text(ld, (16, 22, 496, 102), 'ВЫБЕРИТЕ КОД · 00', f_led_big, fill=(138, 255, 176))
    draw_centered_text(ld, (16, 106, 496, 168), 'КРЕДИТ: 000₽  ГОТОВ', f_led_sm, fill=(248, 206, 108))
    led.save(os.path.join(OUT_DIR, 'vend_led_display_bc.png'))
    kp = Image.new('RGB', (512, 512), (26, 28, 32))
    kd = ImageDraw.Draw(kp)
    labels = ['1', '2', '3', 'C', '4', '5', '6', 'OK', '7', '8', '9', '', '*', '0', '#', '']
    f_key = load_font('segoeuib.ttf', 58)
    f_key_sm = load_font('segoeuib.ttf', 40)
    for idx, ch in enumerate(labels):
        gx, gy = (idx % 4, idx // 4)
        x0, y0 = (gx * 128, gy * 128)
        if ch == 'C':
            bg = (126, 32, 34)
            fg = (250, 232, 226)
        elif ch == 'OK':
            bg = (164, 122, 46)
            fg = (24, 18, 12)
        else:
            bg = (42, 44, 50)
            fg = (238, 232, 214)
        kd.rectangle([x0, y0, x0 + 128, y0 + 128], fill=(22, 24, 28))
        kd.rounded_rectangle([x0 + 10, y0 + 10, x0 + 118, y0 + 118], radius=14, fill=bg, outline=(168, 152, 120), width=4)
        kd.rounded_rectangle([x0 + 16, y0 + 16, x0 + 112, y0 + 112], radius=10, outline=(86, 88, 96), width=2)
        if ch:
            draw_centered_text(kd, (x0 + 14, y0 + 14, x0 + 114, y0 + 114), ch, f_key_sm if len(ch) > 1 else f_key, fill=fg)
    kp.save(os.path.join(OUT_DIR, 'vend_keypad_atlas_bc.png'))
    pay = Image.new('RGB', (512, 512), (32, 34, 38))
    add_brushed_noise(pay, vertical=True, strength=6, seed=404)
    pd = ImageDraw.Draw(pay)
    pd.rectangle([10, 10, 502, 502], outline=(166, 134, 74), width=4)
    pd.rounded_rectangle([32, 28, 480, 240], radius=12, fill=(22, 24, 28), outline=(92, 96, 104), width=3)
    f_pay = load_font('bahnschrift.ttf', 28)
    f_pay_sm = load_font('segoeuib.ttf', 22)
    draw_centered_text(pd, (40, 38, 472, 82), 'КУПЮРОПРИЁМНИК', f_pay, fill=(230, 212, 168))
    draw_centered_text(pd, (40, 82, 472, 118), 'ПРИНИМАЕТ  10 · 50 · 100₽', f_pay_sm, fill=(142, 224, 158))
    for ax in (130, 256, 382):
        pd.polygon([(ax, 134), (ax + 18, 162), (ax + 7, 162), (ax + 7, 184), (ax - 7, 184), (ax - 7, 162), (ax - 18, 162)], fill=(72, 224, 112))
    pd.rectangle([76, 198, 436, 224], fill=(8, 10, 12), outline=(62, 172, 92), width=3)
    pd.rounded_rectangle([32, 268, 480, 480], radius=12, fill=(24, 26, 32), outline=(142, 116, 68), width=3)
    draw_centered_text(pd, (44, 282, 468, 322), 'ПРОПУСК / КАРТА', f_pay, fill=(236, 216, 168))
    cx, cy = (256, 392)
    pd.ellipse([cx - 10, cy - 10, cx + 10, cy + 10], fill=(198, 162, 92))
    for rad in (26, 44, 62):
        pd.arc([cx - rad, cy - rad, cx + rad, cy + rad], -45, 45, fill=(222, 188, 118), width=5)
        pd.arc([cx - rad, cy - rad, cx + rad, cy + rad], 135, 225, fill=(222, 188, 118), width=5)
    for i, lx in enumerate((196, 236, 276, 316)):
        col = (84, 234, 126) if i == 0 else (46, 56, 52)
        pd.ellipse([lx - 7, 332 - 7, lx + 7, 332 + 7], fill=col, outline=(120, 128, 124), width=2)
    pay.save(os.path.join(OUT_DIR, 'vend_payment_bc.png'))
    flap = Image.new('RGB', (1024, 384), (72, 74, 80))
    for y in range(384):
        s = 0.82 + 0.26 * math.sin(y / 384.0 * math.pi)
        c = int(84 * s)
        ImageDraw.Draw(flap).line([(0, y), (1024, y)], fill=(c, c + 2, c + 6))
    add_brushed_noise(flap, vertical=False, strength=9, seed=505)
    fd = ImageDraw.Draw(flap)
    fd.rectangle([18, 18, 1006, 366], outline=(186, 148, 78), width=6)
    fd.rectangle([30, 30, 994, 354], outline=(40, 42, 46), width=3)
    f_push = load_font('georgiab.ttf', 64)
    f_push_sub = load_font('bahnschrift.ttf', 30)
    draw_centered_text(fd, (60, 88, 964, 212), 'ТОЛКНИТЕ  ·  PUSH', f_push, fill=(232, 212, 164), shadow=(3, 4, (28, 28, 32)))
    draw_centered_text(fd, (60, 222, 964, 294), 'ЗАБЕРИТЕ ПОКУПКУ', f_push_sub, fill=(192, 178, 146), shadow=(2, 2, (28, 28, 32)))
    flap.save(os.path.join(OUT_DIR, 'vend_push_flap_bc.png'))
    plaque = Image.new('RGB', (512, 256), (44, 34, 22))
    add_brushed_noise(plaque, vertical=False, strength=6, seed=606)
    pld = ImageDraw.Draw(plaque)
    gold = (212, 172, 96)
    pld.rectangle([10, 10, 502, 246], outline=gold, width=5)
    pld.rectangle([20, 20, 492, 236], outline=(146, 114, 58), width=2)
    f_p1 = load_font('georgiab.ttf', 34)
    f_p2 = load_font('bahnschrift.ttf', 22)
    draw_centered_text(pld, (28, 38, 484, 112), 'ЭНТРОПИК', f_p1, fill=gold)
    pld.line([(96, 122), (416, 122)], fill=gold, width=2)
    draw_centered_text(pld, (28, 134, 484, 184), 'ТОРГОВЫЙ АВТОМАТ · МОД. 98', f_p2, fill=(228, 206, 158))
    draw_centered_text(pld, (28, 184, 484, 224), 'МОСКВА-СИТИ · БАШНЯ А', f_p2, fill=(176, 152, 108))
    plaque.save(os.path.join(OUT_DIR, 'vend_plaque_bc.png'))
    glass = Image.new('RGB', (512, 1024), (170, 184, 196))
    gpx = glass.load()
    for y in range(1024):
        ny = y / 1024.0
        for x in range(512):
            nx = x / 512.0
            d1 = abs(nx * 0.82 + ny * 0.52 - 0.56)
            d2 = abs(nx * 0.82 + ny * 0.52 - 0.72)
            s1 = math.exp(-(d1 / 0.055) ** 2) * 0.75
            s2 = math.exp(-(d2 / 0.025) ** 2) * 0.45
            edge = max(0.0, (abs(nx - 0.5) * 2.0) ** 4) * 0.25
            v = min(1.0, 0.3 + s1 + s2 + edge)
            gpx[x, y] = (int(196 * v + 45 * s1), int(212 * v + 42 * s1), int(226 * v + 32 * s1))
    glass.save(os.path.join(OUT_DIR, 'vend_glass_bc.png'))

def make_missile_texture():
    w, h = (1024, 1024)
    img = Image.new('RGB', (w, h), (44, 48, 56))
    px = img.load()
    for y in range(h):
        v = y / float(h)
        base_r, base_g, base_b = (46, 51, 60)
        if v < 0.26:
            base_r, base_g, base_b = (112, 116, 124)
        elif v < 0.34:
            base_r, base_g, base_b = (148, 26, 30)
        elif v < 0.365:
            base_r, base_g, base_b = (188, 148, 76)
        elif v > 0.84:
            base_r, base_g, base_b = (34, 34, 40)
        for x in range(w):
            px[x, y] = (base_r, base_g, base_b)
    add_brushed_noise(img, vertical=False, strength=7, seed=909)
    draw = ImageDraw.Draw(img)
    for sy in (266, 348, 374, 520, 688, 860):
        draw.line([(0, sy), (w, sy)], fill=(18, 20, 24), width=3)
        draw.line([(0, sy + 3), (w, sy + 3)], fill=(86, 92, 104), width=1)
        for rx in range(16, w, 32):
            draw.ellipse([rx - 3, sy - 9, rx + 3, sy - 3], fill=(24, 26, 32), outline=(92, 98, 108))
            draw.ellipse([rx - 3, sy + 7, rx + 3, sy + 13], fill=(24, 26, 32), outline=(92, 98, 108))
    for sx in (256, 768):
        draw.line([(sx, 374), (sx, 860)], fill=(20, 22, 26), width=3)
        draw.line([(sx + 3, 374), (sx + 3, 860)], fill=(78, 84, 94), width=1)
    for cx in range(0, w, 48):
        draw.polygon([(cx, 350), (cx + 22, 350), (cx + 12, 372), (cx - 10, 372)], fill=(30, 24, 20))
    f_st_big = load_font('consolab.ttf', 44)
    f_st_sm = load_font('consolab.ttf', 22)
    for offset_x in (40, 552):
        draw.text((offset_x, 404), 'ТКН-98 · МК-IV', font=f_st_big, fill=(214, 206, 186))
        draw.text((offset_x, 464), 'СЕРИЯ 04-Б   НЕ КАНТОВАТЬ', font=f_st_sm, fill=(178, 184, 194))
        hx, hy = (offset_x + 44, 584)
        draw.polygon([(hx, hy - 28), (hx + 28, hy), (hx, hy + 28), (hx - 28, hy)], fill=(154, 28, 30), outline=(218, 188, 114))
        draw.text((offset_x + 92, 560), 'ТОКЕН-ЗАРЯД', font=f_st_sm, fill=(216, 184, 112))
        draw.text((offset_x + 92, 590), 'ОПАСНАЯ ЗОНА', font=f_st_sm, fill=(196, 84, 72))
        draw.rectangle([offset_x + 16, 718, offset_x + 210, 816], outline=(112, 118, 128), width=2)
        draw.text((offset_x + 28, 734), 'СЕРВИС-ЛЮК', font=f_st_sm, fill=(154, 160, 172))
        draw.text((offset_x + 28, 768), 'ДАВЛ. 42 АТМ', font=f_st_sm, fill=(154, 160, 172))
    img.save(os.path.join(OUT_DIR, 'missile_body_bc.png'))
