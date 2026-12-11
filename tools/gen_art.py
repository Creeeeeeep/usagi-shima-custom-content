"""生成 Usagi Shima 自定义物品示例贴图（柔和扁平风，无描边——游戏自身有描边 shader）。"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "art"
S = 4          # 超采样倍数
W = 512        # 最终尺寸


def canvas(size=W * S):
    return Image.new("RGBA", (size, size), (0, 0, 0, 0))


def down(img):
    return img.resize((W, W), Image.LANCZOS)


def ellipse(d, box, fill, outline=None, width=0):
    d.ellipse(box, fill=fill, outline=outline, width=width)


def soft_shadow(base, box, alpha=70):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse(box, fill=(90, 70, 60, alpha))
    layer = layer.filter(ImageFilter.GaussianBlur(12 * S))
    base.alpha_composite(layer)


def hydrangea_bush():
    img = canvas()
    d = ImageDraw.Draw(img)
    cx = W * S // 2
    bottom = W * S - 8 * S

    soft_shadow(img, (cx - 150 * S, bottom - 40 * S, cx + 150 * S, bottom + 18 * S), 60)

    # 叶丛
    ellipse(d, (cx - 170 * S, bottom - 190 * S, cx + 170 * S, bottom - 10 * S), (134, 179, 106, 255))
    ellipse(d, (cx - 200 * S, bottom - 150 * S, cx - 40 * S, bottom - 20 * S), (143, 189, 113, 255))
    ellipse(d, (cx + 20 * S, bottom - 155 * S, cx + 205 * S, bottom - 25 * S), (124, 168, 97, 255))
    ellipse(d, (cx - 90 * S, bottom - 210 * S, cx + 95 * S, bottom - 55 * S), (152, 196, 121, 255))

    # 叶片
    for lx, ly, ang in [(-150, -70, 25), (150, -80, -25), (-60, -25, 10), (70, -20, -12)]:
        leaf = Image.new("RGBA", img.size, (0, 0, 0, 0))
        ld = ImageDraw.Draw(leaf)
        ld.ellipse((cx + lx * S - 42 * S, bottom + ly * S - 22 * S,
                    cx + lx * S + 42 * S, bottom + ly * S + 22 * S), fill=(110, 160, 88, 255))
        leaf = leaf.rotate(ang, center=(cx + lx * S, bottom + ly * S), resample=Image.BICUBIC)
        img.alpha_composite(leaf)

    # 绣球花簇：每朵由 4 片小花瓣组成
    clusters = [
        (cx - 120 * S, bottom - 230 * S, 1.0, (168, 198, 240)),
        (cx + 10 * S, bottom - 265 * S, 1.05, (196, 178, 236)),
        (cx + 135 * S, bottom - 215 * S, 0.95, (246, 190, 214)),
        (cx - 30 * S, bottom - 200 * S, 0.9, (150, 186, 236)),
        (cx + 95 * S, bottom - 160 * S, 0.8, (206, 190, 240)),
    ]
    for ccx, ccy, scale, color in clusters:
        for k in range(10):
            a = k * 2 * math.pi / 10
            px = ccx + math.cos(a) * 44 * S * scale
            py = ccy + math.sin(a) * 38 * S * scale
            rr = 21 * S * scale
            for p in range(4):
                pa = p * math.pi / 2 + a
                ox = math.cos(pa) * rr * 0.55
                oy = math.sin(pa) * rr * 0.55
                ellipse(d, (px + ox - rr * 0.62, py + oy - rr * 0.62,
                            px + ox + rr * 0.62, py + oy + rr * 0.62),
                        color + (255,))
            ellipse(d, (px - 6 * S, py - 6 * S, px + 6 * S, py + 6 * S), (255, 250, 235, 255))
        # 花簇中心再补几朵，避免看起来像齿轮
        for k in range(5):
            a = k * 2 * math.pi / 5 + 0.5
            px = ccx + math.cos(a) * 20 * S * scale
            py = ccy + math.sin(a) * 17 * S * scale
            rr = 20 * S * scale * 0.9
            for p in range(4):
                pa = p * math.pi / 2 + a
                ox = math.cos(pa) * rr * 0.55
                oy = math.sin(pa) * rr * 0.55
                ellipse(d, (px + ox - rr * 0.62, py + oy - rr * 0.62,
                            px + ox + rr * 0.62, py + oy + rr * 0.62),
                        color + (255,))
            ellipse(d, (px - 5 * S, py - 5 * S, px + 5 * S, py + 5 * S), (255, 250, 235, 255))
    return down(img)


def strawberry_daifuku():
    img = canvas()
    d = ImageDraw.Draw(img)
    cx = W * S // 2
    cy = W * S // 2 + 20 * S

    soft_shadow(img, (cx - 175 * S, cy + 95 * S, cx + 175 * S, cy + 150 * S), 70)

    # 坐垫底部（浅粉）
    ellipse(d, (cx - 170 * S, cy - 30 * S, cx + 170 * S, cy + 130 * S), (255, 226, 230, 255))
    # 主体（奶油白）
    ellipse(d, (cx - 160 * S, cy - 110 * S, cx + 160 * S, cy + 105 * S), (255, 247, 243, 255))
    # 顶部高光
    ellipse(d, (cx - 95 * S, cy - 88 * S, cx + 30 * S, cy - 20 * S), (255, 252, 250, 255))
    # 底部阴影
    shade = Image.new("RGBA", img.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shade)
    sd.ellipse((cx - 150 * S, cy + 40 * S, cx + 150 * S, cy + 120 * S), fill=(240, 196, 205, 110))
    shade = shade.filter(ImageFilter.GaussianBlur(14 * S))
    img.alpha_composite(shade)

    # 草莓
    scx, scy = cx, cy - 120 * S
    ellipse(d, (scx - 62 * S, scy - 58 * S, scx + 62 * S, scy + 62 * S), (232, 82, 106, 255))
    ellipse(d, (scx - 40 * S, scy - 40 * S, scx + 6 * S, scy + 4 * S), (244, 118, 138, 255))
    for sx, sy in [(-30, -10), (10, -20), (35, 5), (-12, 26), (22, 34), (-38, 20), (0, 46)]:
        ellipse(d, (scx + sx * S - 4 * S, scy + sy * S - 6 * S,
                    scx + sx * S + 4 * S, scy + sy * S + 6 * S), (255, 232, 170, 255))
    # 草莓叶
    for ang in (-150, -120, -90, -60, -30):
        rad = math.radians(ang)
        lx = scx + math.cos(rad) * 34 * S
        ly = scy - 48 * S + math.sin(rad) * 14 * S
        ellipse(d, (lx - 22 * S, ly - 12 * S, lx + 22 * S, ly + 12 * S), (122, 178, 96, 255))
    ellipse(d, (scx - 10 * S, scy - 62 * S, scx + 10 * S, scy - 42 * S), (98, 152, 78, 255))
    return down(img)


def moon_lantern():
    img = canvas()
    d = ImageDraw.Draw(img)
    cx = W * S // 2
    bottom = W * S - 16 * S

    soft_shadow(img, (cx - 140 * S, bottom - 30 * S, cx + 140 * S, bottom + 20 * S), 65)

    stone = (198, 192, 182)
    stone_dark = (170, 164, 154)
    stone_light = (216, 210, 200)

    # 底座
    ellipse(d, (cx - 120 * S, bottom - 60 * S, cx + 120 * S, bottom), stone_dark)
    ellipse(d, (cx - 100 * S, bottom - 52 * S, cx + 100 * S, bottom - 6 * S), stone)
    # 柱身
    d.rounded_rectangle((cx - 34 * S, bottom - 190 * S, cx + 34 * S, bottom - 55 * S),
                        radius=10 * S, fill=stone)
    d.rectangle((cx - 34 * S, bottom - 190 * S, cx - 14 * S, bottom - 55 * S), fill=stone_light)
    # 灯室
    d.rounded_rectangle((cx - 92 * S, bottom - 300 * S, cx + 92 * S, bottom - 180 * S),
                        radius=16 * S, fill=stone)
    d.rectangle((cx - 92 * S, bottom - 300 * S, cx - 62 * S, bottom - 180 * S), fill=stone_light)
    # 灯室内的月光（柔光晕 + 月牙窗）
    glow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((cx - 60 * S, bottom - 296 * S, cx + 60 * S, bottom - 184 * S), fill=(255, 208, 120, 255))
    glow = glow.filter(ImageFilter.GaussianBlur(16 * S))
    img.alpha_composite(glow)
    d = ImageDraw.Draw(img)
    d.ellipse((cx - 44 * S, bottom - 282 * S, cx + 44 * S, bottom - 198 * S), fill=(255, 240, 196, 255))
    d.ellipse((cx - 30 * S, bottom - 272 * S, cx + 28 * S, bottom - 210 * S), fill=(255, 203, 108, 255))
    d.ellipse((cx - 6 * S, bottom - 284 * S, cx + 50 * S, bottom - 206 * S), fill=(255, 240, 196, 255))
    # 两颗小星星
    for sx, sy, sr in [(-30, -252, 5), (24, -226, 3)]:
        d.polygon([
            (cx + sx * S, bottom + sy * S - sr * 2 * S),
            (cx + (sx + sr) * S, bottom + sy * S),
            (cx + sx * S, bottom + sy * S + sr * 2 * S),
            (cx + (sx - sr) * S, bottom + sy * S),
        ], fill=(255, 246, 214, 255))
    # 顶盖
    d.polygon([(cx - 124 * S, bottom - 300 * S), (cx + 124 * S, bottom - 300 * S), (cx + 86 * S, bottom - 252 * S),
               (cx - 86 * S, bottom - 252 * S)], fill=stone)
    ellipse(d, (cx - 128 * S, bottom - 320 * S, cx + 128 * S, bottom - 292 * S), stone_dark)
    ellipse(d, (cx - 120 * S, bottom - 316 * S, cx + 120 * S, bottom - 298 * S), stone_light)
    ellipse(d, (cx - 30 * S, bottom - 352 * S, cx + 30 * S, bottom - 310 * S), stone)
    return down(img)


def make_icon(sprite, size=256, pad=0.86):
    bbox = sprite.getbbox()
    crop = sprite.crop(bbox)
    side = max(crop.size)
    square = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    square.alpha_composite(crop, ((side - crop.width) // 2, (side - crop.height) // 2))
    inner = int(size * pad)
    square = square.resize((inner, inner), Image.LANCZOS)
    icon = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    icon.alpha_composite(square, ((size - inner) // 2, (size - inner) // 2))
    return icon


def center_and_fit(img, margin=0.04):
    """把内容裁到 bbox，等比缩放后居中放回画布。

    游戏里这些贴图的 pivot 基本都在 (0.5, 0.5)（实测 Bush / WatermelonCushion /
    StoneGardenLantern 都是居中锚点），所以美术内容必须居中，否则物体会浮空或陷进地里。
    """
    bbox = img.getbbox()
    if bbox is None:
        return img
    crop = img.crop(bbox)
    side = int(W * (1 - margin * 2))
    ratio = min(side / crop.width, side / crop.height)
    new_size = (max(1, int(crop.width * ratio)), max(1, int(crop.height * ratio)))
    crop = crop.resize(new_size, Image.LANCZOS)
    out = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    out.alpha_composite(crop, ((W - new_size[0]) // 2, (W - new_size[1]) // 2))
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    makers = {
        "hydrangea_bush": hydrangea_bush,
        "strawberry_daifuku": strawberry_daifuku,
        "moon_lantern": moon_lantern,
    }
    for name, fn in makers.items():
        sprite = center_and_fit(fn())
        sprite.save(os.path.join(OUT, name + ".png"))
        make_icon(sprite).save(os.path.join(OUT, name + "_icon.png"))
        print("wrote", name + ".png", sprite.size)


if __name__ == "__main__":
    main()
