"""离线预览改色效果：对 dump 里的兔子身体帧应用与插件一致的 HSL 变换。"""
import colorsys
import os
import sys

from PIL import Image, ImageDraw, ImageFont

src = sys.argv[1]
out = sys.argv[2]
base = sys.argv[3] if len(sys.argv) > 3 else "Mochi"

variants = [
    ("h205 s1.25 f0.00 v1.00", 205, 1.25, 0.0, 1.0),
    ("h205 s1.25 f0.45 v1.00", 205, 1.25, 0.45, 1.0),
    ("h205 s1.60 f0.55 v0.98", 205, 1.6, 0.55, 0.98),
    ("h215 s1.40 f0.60 v0.95", 215, 1.4, 0.6, 0.95),
    ("h195 s1.40 f0.50 v1.02", 195, 1.4, 0.5, 1.02),
    ("h230 s1.50 f0.55 v1.00", 230, 1.5, 0.55, 1.0),
]


def recolor(img, hue_shift, sat_mul, sat_floor, val_mul):
    img = img.convert("RGBA")
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a <= 2:
                continue
            hh, ll, ss = colorsys.rgb_to_hls(r / 255, g / 255, b / 255)
            if ss < 0.06:
                continue
            hh = (hh + hue_shift / 360.0) % 1.0
            ss = min(1.0, max(ss * sat_mul, sat_floor))
            ll = min(1.0, max(ll * val_mul, 0.0))
            r2, g2, b2 = colorsys.hls_to_rgb(hh, ll, ss)
            px[x, y] = (int(r2 * 255), int(g2 * 255), int(b2 * 255), a)
    return img


def main():
    body = Image.open(os.path.join(src, base + "_body.png")).convert("RGBA")
    head = Image.open(os.path.join(src, base + "_head.png")).convert("RGBA")

    cell = 190
    cols = len(variants)
    sheet = Image.new("RGBA", (cols * cell, cell * 2 + 24), (247, 240, 232, 255))
    d = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 12)
    except Exception:
        font = ImageFont.load_default()

    for i, (label, hue, sat, floor, val) in enumerate(variants):
        for row, img in enumerate((body, head)):
            rec = recolor(img.copy(), hue, sat, floor, val)
            rec.thumbnail((cell - 10, cell - 10), Image.LANCZOS)
            x = i * cell + (cell - rec.width) // 2
            y = row * cell + (cell - rec.height) // 2
            sheet.alpha_composite(rec, (x, y))
        d.text((i * cell + 4, cell * 2 + 4), label, fill=(60, 50, 45, 255), font=font)

    sheet.save(out)
    print("wrote", out, sheet.size)


if __name__ == "__main__":
    main()
