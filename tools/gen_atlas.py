"""生成图集示例：512x512，2x2 格，每格 256px（左上起：向日葵花丛、招财猫摆件）。"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "art"
CELL = 256
S = 4
GRID = 2
SIZE = CELL * GRID * S


def shadow(img, box, alpha=60):
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).ellipse(box, fill=(90, 70, 60, alpha))
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(10 * S)))


def cell_origin(index):
    col = index % GRID
    row = index // GRID
    return col * CELL * S, row * CELL * S


def sunflower(img, d, ox, oy):
    cx = ox + CELL * S // 2
    bottom = oy + CELL * S - 14 * S

    shadow(img, (cx - 95 * S, bottom - 26 * S, cx + 95 * S, bottom + 12 * S))

    d.rectangle((cx - 6 * S, bottom - 150 * S, cx + 6 * S, bottom - 10 * S), fill=(110, 160, 88, 255))
    for lx, ly, ang in [(-40, -95, -25), (38, -70, 25)]:
        leaf = Image.new("RGBA", img.size, (0, 0, 0, 0))
        ld = ImageDraw.Draw(leaf)
        ld.ellipse((cx + lx * S - 40 * S, bottom + ly * S - 18 * S,
                    cx + lx * S + 40 * S, bottom + ly * S + 18 * S), fill=(122, 174, 96, 255))
        leaf = leaf.rotate(ang, center=(cx + lx * S, bottom + ly * S), resample=Image.BICUBIC)
        img.alpha_composite(leaf)

    for fx, fy, scale in [(-58, -170, 1.0), (8, -205, 1.15), (66, -160, 0.95)]:
        ccx = cx + fx * S
        ccy = bottom + fy * S
        r = 40 * S * scale
        for k in range(12):
            a = k * 2 * math.pi / 12
            px = ccx + math.cos(a) * r * 0.72
            py = ccy + math.sin(a) * r * 0.72
            d.ellipse((px - r * 0.42, py - r * 0.34, px + r * 0.42, py + r * 0.34),
                      fill=(255, 205, 84, 255))
        d.ellipse((ccx - r * 0.46, ccy - r * 0.46, ccx + r * 0.46, ccy + r * 0.46), fill=(150, 100, 62, 255))
        d.ellipse((ccx - r * 0.34, ccy - r * 0.34, ccx + r * 0.34, ccy + r * 0.34), fill=(170, 118, 74, 255))
        for k in range(7):
            a = k * 2 * math.pi / 7
            px = ccx + math.cos(a) * r * 0.2
            py = ccy + math.sin(a) * r * 0.2
            d.ellipse((px - 3 * S, py - 3 * S, px + 3 * S, py + 3 * S), fill=(110, 74, 46, 255))


def maneki_neko(img, d, ox, oy):
    cx = ox + CELL * S // 2
    bottom = oy + CELL * S - 12 * S
    shadow(img, (cx - 80 * S, bottom - 24 * S, cx + 80 * S, bottom + 12 * S))

    body = (250, 246, 240, 255)
    shade = (226, 220, 214, 255)
    accent = (214, 84, 92, 255)
    gold = (240, 190, 84, 255)

    d.ellipse((cx - 72 * S, bottom - 120 * S, cx + 72 * S, bottom - 4 * S), fill=body)
    d.ellipse((cx - 72 * S, bottom - 60 * S, cx + 72 * S, bottom - 4 * S), fill=shade)
    d.ellipse((cx - 66 * S, bottom - 112 * S, cx + 66 * S, bottom - 26 * S), fill=body)
    d.ellipse((cx - 62 * S, bottom - 196 * S, cx + 62 * S, bottom - 92 * S), fill=body)

    d.polygon([(cx - 58 * S, bottom - 176 * S), (cx - 44 * S, bottom - 226 * S), (cx - 16 * S, bottom - 186 * S)], fill=body)
    d.polygon([(cx + 58 * S, bottom - 176 * S), (cx + 44 * S, bottom - 226 * S), (cx + 16 * S, bottom - 186 * S)], fill=body)
    d.polygon([(cx - 50 * S, bottom - 184 * S), (cx - 41 * S, bottom - 212 * S), (cx - 26 * S, bottom - 188 * S)], fill=(244, 196, 200, 255))
    d.polygon([(cx + 50 * S, bottom - 184 * S), (cx + 41 * S, bottom - 212 * S), (cx + 26 * S, bottom - 188 * S)], fill=(244, 196, 200, 255))

    d.ellipse((cx - 40 * S, bottom - 158 * S, cx - 22 * S, bottom - 140 * S), fill=(52, 46, 44, 255))
    d.ellipse((cx + 22 * S, bottom - 158 * S, cx + 40 * S, bottom - 140 * S), fill=(52, 46, 44, 255))
    d.ellipse((cx - 6 * S, bottom - 138 * S, cx + 6 * S, bottom - 126 * S), fill=(236, 150, 150, 255))
    d.ellipse((cx - 56 * S, bottom - 138 * S, cx - 34 * S, bottom - 122 * S), fill=(250, 200, 200, 255))
    d.ellipse((cx + 34 * S, bottom - 138 * S, cx + 56 * S, bottom - 122 * S), fill=(250, 200, 200, 255))

    d.rectangle((cx - 44 * S, bottom - 100 * S, cx + 44 * S, bottom - 84 * S), fill=accent)
    d.ellipse((cx - 9 * S, bottom - 90 * S, cx + 9 * S, bottom - 72 * S), fill=gold)

    d.ellipse((cx + 34 * S, bottom - 128 * S, cx + 82 * S, bottom - 74 * S), fill=body)
    d.ellipse((cx + 44 * S, bottom - 116 * S, cx + 56 * S, bottom - 104 * S), fill=shade)
    d.ellipse((cx + 58 * S, bottom - 116 * S, cx + 70 * S, bottom - 104 * S), fill=shade)

    d.ellipse((cx - 74 * S, bottom - 76 * S, cx - 14 * S, bottom - 16 * S), fill=gold)
    d.ellipse((cx - 66 * S, bottom - 68 * S, cx - 22 * S, bottom - 24 * S), fill=(250, 214, 128, 255))
    d.rectangle((cx - 52 * S, bottom - 56 * S, cx - 36 * S, bottom - 36 * S), fill=(212, 158, 62, 255))


def main():
    os.makedirs(OUT, exist_ok=True)
    img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))

    for index, painter in [(0, sunflower), (1, maneki_neko)]:
        layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
        d = ImageDraw.Draw(layer)
        ox, oy = cell_origin(index)
        painter(layer, d, ox, oy)
        img.alpha_composite(layer)

    sheet = img.resize((SIZE // S, SIZE // S), Image.LANCZOS)
    sheet.save(os.path.join(OUT, "spring_sheet.png"))
    print("wrote spring_sheet.png", sheet.size)


if __name__ == "__main__":
    main()
