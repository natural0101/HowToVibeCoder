from pathlib import Path
import json, struct, math, hashlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont

def dial(floor):
    im = Image.new('RGB', (2048, 1024), (240, 233, 216))
    d = ImageDraw.Draw(im)
    cx, cy = (1024, 963)
    ink = (53, 43, 31)
    gold = (179, 146, 86)
    line = (112, 91, 54)
    for r, w in [(900, 8), (856, 3), (584, 3), (300, 3)]:
        d.arc((cx - r, cy - r, cx + r, cy + r), 180, 360, fill=gold if r != 856 else line, width=w)
    for t in range(61):
        a = math.radians(180 - t * 3)
        r0 = 800 if t % 5 == 0 else 825
        d.line([(cx + r0 * math.cos(a), cy - r0 * math.sin(a)), (cx + 855 * math.cos(a), cy - 855 * math.sin(a))], fill=line if t % 5 == 0 else gold, width=5 if t % 5 == 0 else 2)
    font = ImageFont.truetype('C:\\Windows\\Fonts\\arialbd.ttf', 66)
    for f in range(1, 13):
        a = math.radians(171 - (f - 1) * 162 / 11)
        x, y = (cx + 710 * math.cos(a), cy - 710 * math.sin(a))
        if f == floor:
            d.ellipse((x - 62, y - 62, x + 62, y + 62), fill=(234, 201, 133), outline=line, width=4)
        d.text((x, y), f'{f:02}', font=font, fill=ink, anchor='mm')
    out = S / f'lift_dial_{floor:02}.png'
    im.save(out)
    return out
