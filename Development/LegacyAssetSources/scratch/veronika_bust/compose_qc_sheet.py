import os
from PIL import Image, ImageDraw, ImageFont

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
OUT_MAIN = os.path.join(WORK_DIR, "veronika_bust_qc.png")
OUT_SIDE_CMP = os.path.join(WORK_DIR, "debug_side_before_after.png")


def load_font(size):
    for fp in [
        r"C:\Windows\Fonts\segoeuib.ttf",
        r"C:\Windows\Fonts\arialbd.ttf",
        r"C:\Windows\Fonts\segoeui.ttf",
        r"C:\Windows\Fonts\arial.ttf",
    ]:
        if os.path.exists(fp):
            return ImageFont.truetype(fp, size)
    return ImageFont.load_default()


def fit_crop(img, target_w, target_h):
    # Resize preserving aspect to cover target, then center-crop
    src_w, src_h = img.size
    scale = max(target_w / src_w, target_h / src_h)
    nw, nh = int(round(src_w * scale)), int(round(src_h * scale))
    im = img.resize((nw, nh), Image.Resampling.LANCZOS)
    x0 = (nw - target_w) // 2
    y0 = (nh - target_h) // 2
    return im.crop((x0, y0, x0 + target_w, y0 + target_h))


def draw_label_pill(draw, x, y, text, font, bg=(18, 16, 24, 215), fg=(242, 236, 228)):
    bbox = draw.textbbox((0, 0), text, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    pad_x, pad_y = 14, 7
    draw.rounded_rectangle([x, y, x + tw + 2 * pad_x, y + th + 2 * pad_y], radius=6, fill=bg)
    draw.text((x + pad_x, y + pad_y - 2), text, fill=fg, font=font)


def main():
    im_bf = Image.open(os.path.join(WORK_DIR, "qc_before_front.png")).convert("RGB")
    im_af = Image.open(os.path.join(WORK_DIR, "qc_after_front.png")).convert("RGB")
    im_3q = Image.open(os.path.join(WORK_DIR, "qc_after_3q.png")).convert("RGB")
    im_bs = Image.open(os.path.join(WORK_DIR, "qc_before_side.png")).convert("RGB")
    im_as = Image.open(os.path.join(WORK_DIR, "qc_after_side.png")).convert("RGB")

    H = 980
    HEADER_H = 58
    GAP = 16
    PAD = 18

    p1_half_w = 540
    p1_w = p1_half_w * 2 + 4  # 1084
    p2_w = 820
    p3_w = 820

    total_w = PAD * 2 + p1_w + p2_w + p3_w + GAP * 2
    total_h = PAD * 2 + HEADER_H + H

    canvas = Image.new("RGB", (total_w, total_h), (20, 18, 24))
    draw = ImageDraw.Draw(canvas, "RGBA")

    f_title = load_font(24)
    f_sub = load_font(18)
    f_tag = load_font(17)

    # Panel 1: Before vs After Front
    x1 = PAD
    y0 = PAD + HEADER_H
    p1_left = fit_crop(im_bf, p1_half_w, H)
    p1_right = fit_crop(im_af, p1_half_w, H)
    canvas.paste(p1_left, (x1, y0))
    canvas.paste(p1_right, (x1 + p1_half_w + 4, y0))
    draw.rectangle([x1 + p1_half_w, y0, x1 + p1_half_w + 3, y0 + H], fill=(220, 182, 92, 220))

    draw.text((x1 + 4, PAD + 14), "1. FRONT VIEW: BEFORE vs AFTER", fill=(242, 236, 226), font=f_title)
    draw_label_pill(draw, x1 + 14, y0 + H - 48, "BEFORE (ORIG)", f_tag, bg=(26, 22, 32, 220), fg=(205, 198, 212))
    draw_label_pill(draw, x1 + p1_half_w + 18, y0 + H - 48, "AFTER (UPDATED)", f_tag, bg=(66, 20, 44, 230), fg=(255, 226, 150))

    # Panel 2: 3/4 View
    x2 = x1 + p1_w + GAP
    p2 = fit_crop(im_3q, p2_w, H)
    canvas.paste(p2, (x2, y0))
    draw.text((x2 + 4, PAD + 14), "2. 3/4 VIEW (DRAPE & NECKLACE)", fill=(242, 236, 226), font=f_title)
    draw_label_pill(draw, x2 + 14, y0 + H - 48, "FULLER SILHOUETTE + GOLD LARIAT", f_tag, bg=(66, 20, 44, 230), fg=(255, 226, 150))

    # Panel 3: Side Profile View
    x3 = x2 + p2_w + GAP
    p3 = fit_crop(im_as, p3_w, H)
    canvas.paste(p3, (x3, y0))
    draw.text((x3 + 4, PAD + 14), "3. SIDE PROFILE (SEAMS & CURVE)", fill=(242, 236, 226), font=f_title)
    draw_label_pill(draw, x3 + 14, y0 + H - 48, "LOCKED NECK & SHOULDER SEAMS", f_tag, bg=(66, 20, 44, 230), fg=(255, 226, 150))

    canvas.save(OUT_MAIN)
    print(f"SAVED_QC_SHEET: {OUT_MAIN} ({total_w}x{total_h})")

    # Debug side-by-side profile comparison
    cmp_w = 680 * 2 + 12
    cmp_h = 920
    cmp_img = Image.new("RGB", (cmp_w, cmp_h), (20, 18, 24))
    cd = ImageDraw.Draw(cmp_img, "RGBA")
    cmp_img.paste(fit_crop(im_bs, 680, cmp_h), (0, 0))
    cmp_img.paste(fit_crop(im_as, 680, cmp_h), (692, 0))
    draw_label_pill(cd, 16, 16, "SIDE BEFORE", f_sub)
    draw_label_pill(cd, 708, 16, "SIDE AFTER", f_sub, bg=(66, 20, 44, 225), fg=(255, 226, 150))
    cmp_img.save(OUT_SIDE_CMP)
    print(f"SAVED_SIDE_CMP: {OUT_SIDE_CMP}")


if __name__ == "__main__":
    main()
