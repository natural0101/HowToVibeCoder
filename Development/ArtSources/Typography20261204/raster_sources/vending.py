from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import io, json, struct, hashlib, copy

def texture(kind, lang, size):
    lcd = kind == 'vending_lcd'
    bg = (9, 24, 17) if lcd else (65, 71, 77) if kind == 'vending_push' else (23, 28, 30) if kind == 'vending_payment' else (38, 38, 34)
    im = Image.new('RGB', (size[0] * scale, size[1] * scale), bg)
    d = ImageDraw.Draw(im)

    def line(text, y, fs, bold=False, x=None, align='center', color=(242, 235, 216)):
        font = ImageFont.truetype(str(FONT / ('Onest-SemiBold.ttf' if bold else 'Onest-Regular.ttf')), fs * scale)
        box = d.textbbox((0, 0), text, font=font)
        width = box[2] - box[0]
        height = box[3] - box[1]
        cx = (size[0] / 2 if x is None else x) * scale
        left = cx - width / 2 if align == 'center' else cx - width if align == 'right' else cx
        top = y * scale - height / 2 - box[1]
        if left < 18 * scale or left + width > (size[0] - 18) * scale:
            raise RuntimeError(f'Text overflow {kind}/{lang}: {text}')
        d.text((left, top), text, font=font, fill=color)
    en = lang == 'en'
    if kind == 'vending_marquee':
        line('ENTROPIC BUFFET 24/7' if en else 'ЭНТРОПИК БУФЕТ 24/7', 95, 54, True)
        line('COFFEE   SNACKS   DRINKS' if en else 'КОФЕ   СНЕКИ   НАПИТКИ', 174, 29, color=(199, 198, 182))
    elif kind == 'vending_plaque':
        line('ENTROPIC' if en else 'ЭНТРОПИК', 65, 40, True)
        line('VENDING MACHINE' if en else 'ТОРГОВЫЙ АВТОМАТ', 137, 27)
        line('MOSCOW CITY' if en else 'МОСКВА-СИТИ', 193, 25, color=(189, 188, 171))
    elif kind == 'vending_lcd':
        line('ENTER CODE' if en else 'ВВЕДИТЕ КОД', 57, 31, True, 28, 'left', (133, 247, 166))
        line('00', 57, 55, True, 484, 'right', (154, 255, 183))
        line('CREDIT 000 ₽' if en else 'КРЕДИТ 000 ₽', 139, 25, False, 28, 'left', (144, 217, 161))
        line('READY' if en else 'ГОТОВ', 139, 25, True, 484, 'right', (167, 246, 177))
    elif kind == 'vending_push':
        line('PUSH' if en else 'ТОЛКНИТЕ', 139, 81, True)
        line('COLLECT YOUR PURCHASE' if en else 'ЗАБЕРИТЕ ПОКУПКУ', 250, 36, color=(212, 214, 210))
    elif kind == 'vending_payment':
        line('CASH PAYMENT' if en else 'ОПЛАТА НАЛИЧНЫМИ', 65, 29, True)
        line('10   50   100 ₽', 122, 34, color=(146, 228, 167))
        line('CARD OR PASS' if en else 'КАРТА ИЛИ ПРОПУСК', 323, 29, True)
        line('TAP YOUR CARD' if en else 'ПРИЛОЖИТЕ КАРТУ', 382, 24, color=(188, 197, 195))
        line('READY' if en else 'ГОТОВ', 451, 23, True, color=(146, 228, 167))
    im = im.resize(size, Image.Resampling.LANCZOS)
    buf = io.BytesIO()
    im.save(buf, format='PNG')
    return buf.getvalue()
