from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import json, struct, hashlib, copy, io, os, math
import numpy as np

def text(im, caption, xy, size, color, lang='ru', anchor='mm', bold=True, maxwidth=None):
    d = ImageDraw.Draw(im)
    fontfile = 'NotoSansCJKsc-Bold.otf' if lang == 'zh' else 'Onest-SemiBold.ttf' if bold else 'Onest-Regular.ttf'
    while True:
        f = ImageFont.truetype(str(FONT / fontfile), size)
        if maxwidth is None or d.textlength(caption, font=f) <= maxwidth:
            break
        size -= 1
        if size < 10:
            raise RuntimeError('Text overflow ' + caption)
    d.text(xy, caption, font=f, fill=color, anchor=anchor)

def png(im):
    out = io.BytesIO()
    im.save(out, format='PNG')
    return out.getvalue()

def placard(kind, lang):
    w, h = (1024, 512)
    rng = np.random.default_rng(42)
    grain = rng.normal(0, 0.8, (h, w, 1))
    arr = np.clip(np.array([236, 231, 211]) + grain, 0, 255).astype('uint8')
    im = Image.fromarray(arr)
    d = ImageDraw.Draw(im)
    for poly in [[(0, 51), (109, 0), (142, 39), (31, 101)], [(879, 35), (914, 0), (1024, 52), (989, 99)]]:
        d.polygon(poly, fill=(207, 198, 168))
    labels = {'kyc_placard_unban': {'ru': ['РАЗБАНЬТЕ!'], 'en': ['UNBAN ME!'], 'zh': ['给我解封！']}, 'kyc_placard_tokens': {'ru': ['ДАЙТЕ', 'ТОКЕНОВ!'], 'en': ['GIVE US', 'TOKENS!'], 'zh': ['我们要', '算力！']}, 'kyc_placard_access': {'ru': ['ДАЙТЕ', 'ДОСТУП!'], 'en': ['WE WANT', 'ACCESS'], 'zh': ['我们要', '访问权限']}}[kind][lang]
    for i, label in enumerate(labels):
        text(im, label, (512, 265 if len(labels) == 1 else 185 + i * 162), 120, (183, 40, 30) if kind.endswith('tokens') and i == 1 else (25, 27, 27), lang, maxwidth=890)
    return im

def barricade(lang):
    base = Image.open(UNITY / 'Assets/Models/_CompressedTextures/tex_0d0e1c1a3fcd.png').convert('RGB')
    im = Image.new('RGB', (1024, 1024), (35, 43, 53))
    d = ImageDraw.Draw(im)
    shield = base.crop((432, 45, 592, 170))
    rgb = np.asarray(shield).astype('int16')
    mask = Image.fromarray(np.clip((rgb[:, :, 0] - rgb[:, :, 1] - 20) * 5, 0, 255).astype('uint8'))
    im.paste(shield, (432, 45), mask)
    captions = {'ru': ('ЭНТРОПИК СБ', 'СЛУЖБА БЕЗОПАСНОСТИ'), 'en': ('ENTROPIC SEC', 'SECURITY DEPARTMENT'), 'zh': ('熵能安保', '安全保卫处')}[lang]
    text(im, captions[0], (512, 350), 94, (238, 242, 248), lang, maxwidth=950)
    text(im, captions[1], (512, 492), 42, (244, 111, 42), lang, maxwidth=900)
    d.rectangle((0, 610, 1024, 1024), fill=(239, 237, 226))
    for start in range(-500, 1500, 170):
        d.polygon([(start, 1024), (start + 86, 1024), (start + 500, 610), (start + 414, 610)], fill=(216, 39, 35))
    return im

def copier(lang):
    im = Image.open(UNITY / 'Assets/Models/_CompressedTextures/tex_a42d5b131958.png').convert('RGB')
    if lang == 'ru':
        return im
    d = ImageDraw.Draw(im)
    d.rectangle((117, 105, 313, 189), fill=(92, 32, 22))
    text(im, 'PAPER JAM', (121, 121), 23, (255, 206, 98), anchor='lm', maxwidth=190)
    text(im, 'TRAY 2 / PASS', (121, 151), 15, (252, 230, 205), anchor='lm', bold=False, maxwidth=190)
    text(im, 'CODE: ERR-042', (121, 176), 15, (240, 140, 120), anchor='lm', bold=False, maxwidth=190)
    for box, label, bg in [((42, 245, 166, 294), 'COPY', (32, 96, 152)), ((188, 245, 314, 294), 'SCAN', (28, 112, 98)), ((42, 355, 166, 404), 'PASS', (124, 78, 32)), ((188, 355, 314, 404), 'NETWORK', (86, 46, 114))]:
        d.rectangle(box, fill=bg)
        text(im, label, ((box[0] + box[2]) / 2, (box[1] + box[3]) / 2), 18, (238, 248, 255), maxwidth=box[2] - box[0] - 8)
    for box, label, bg, fg in [((358, 282, 478, 320), 'RESET', (214, 146, 32), (32, 22, 10)), ((360, 350, 476, 400), 'START', (32, 186, 92), (242, 255, 246)), ((360, 428, 476, 470), 'STOP', (196, 42, 48), (255, 240, 240))]:
        d.rectangle(box, fill=bg)
        text(im, label, ((box[0] + box[2]) / 2, (box[1] + box[3]) / 2), 21, fg, maxwidth=105)
    d.rectangle((38, 438, 192, 472), fill=(14, 26, 40))
    text(im, 'TONER C M Y K', (40, 455), 14, (168, 202, 228), anchor='lm', bold=False, maxwidth=150)
    return im

def printedpass(lang):
    im = Image.open(UNITY / 'Assets/Models/_CompressedTextures/tex_be03451d24aa.png').convert('RGB')
    if lang == 'ru':
        return im
    d = ImageDraw.Draw(im)
    d.rectangle((36, 34, 477, 89), fill=(36, 54, 82))
    text(im, 'PASS No. 404', (62, 62), 30, (240, 246, 255), anchor='lm')
    d.rectangle((210, 125, 474, 239), fill=(242, 240, 234))
    for y, label in [(146, 'DEPT: VIBE IT'), (184, 'ACCESS: FLOOR 1'), (222, 'ROLE: INTERN')]:
        text(im, label, (216, y), 18, (32, 36, 44), anchor='lm', maxwidth=252)
    d.rectangle((267, 399, 451, 449), fill=(242, 240, 234))
    text(im, 'APPROVED', (359, 425), 27, (196, 38, 44), maxwidth=180)
    return im

def terminal(lang):
    # Printed at a steep angle on a small in-world display; one rate for every colour.
    title, unit, action = {
        'ru': ('БАГ-ТРЕКЕР', 'ЗА ЖАБЫЧА', '[E] СДАТЬ УЛОВ'),
        'en': ('BUG TRACKER', 'PER BUG-FROG', '[E] DEPOSIT ALL'),
        'zh': ('漏洞追踪器', '每只漏洞蛙', '[E] 全部提交'),
    }[lang]
    im = Image.new('RGB', (512, 256), (7, 17, 24))
    d = ImageDraw.Draw(im)
    mint, ivory, gold = (99, 245, 204), (222, 237, 242), (255, 210, 86)
    text(im, title, (24, 36), 36, ivory, lang, anchor='lm', maxwidth=370)
    # Grid from the diagnostic oscilloscope, behind the pulse and away from the copy.
    for y in range(84, 184, 24):
        d.line((280, y, 484, y), fill=(20, 52, 65), width=2)
    for x in range(286, 486, 24):
        d.line((x, 84, x, 180), fill=(20, 52, 65), width=2)
    d.line([(278, 143), (313, 143), (328, 127), (339, 158), (356, 90), (371, 175),
            (390, 125), (405, 143), (425, 143), (438, 131), (450, 143), (485, 143)], fill=mint, width=5)
    text(im, '$1', (21, 107), 91, gold, lang, anchor='lm', maxwidth=230)
    text(im, unit, (24, 171), 28, gold, lang, anchor='lm', maxwidth=235)
    d.rectangle((0, 204, 511, 255), fill=(11, 48, 43))
    text(im, action, (256, 228), 29, mint, lang, maxwidth=470)
    return im
