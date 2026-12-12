"""把一张整画的房间图切成 Unity 用的几层（T05a）。〔2026-12-12 Claude 新建〕

用法（在仓库根目录）:
    python3 tools/art/cut_room.py Assets/Art/Room/room_main.json

读 JSON 里的多边形（图片像素，原点左上），输出到 JSON 所在目录：
  - <图名>_inside.png   房子范围（墙 + 地板 + 家具）抠出来，屋外透明。屋里的灯只照这一层。
  - <图名>_shade.png    暗处遮罩：房子里原图越暗的地方越不透明（屋外全透明），Unity 里的排线只画在这里。〔2026-12-12 Claude 改〕
  - occ_<名字>.png      立着的东西（桌子、床、箱子、柜子……）从同一张图里抠出来，
                        外轮廓外面再描一圈 outlinePx 像素的墨线，让它们从背景里“站出来”。
  - hl_<名字>.png       交互点（hotspots：窗口、壁炉）点一下时的提亮：那块原图提亮一点，Unity 里吃灯光、一呼一吸。
  - hlo_<名字>.png      同一个交互点的描边：沿多边形外面一整圈实线（用户要「完全描边」），Unity 里不吃灯光，夜里也看得清。
                        两张图外接矩形一样，都往外扩 HL_MARGIN。〔2026-12-12 Claude 新建〕
所有层都来自同一张图，叠回去位置严丝合缝；只有立着的东西多一圈粗轮廓。
多边形要沿着物体最外面那条墨线描（描在线的正中），否则加出来的轮廓会离开物体、或者把地板圈进去。
外接矩形的算法（min/max 取整数点，再往外扩 outlinePx + 1）要和 Assets/Editor/GreyboxSceneBuilder.cs 里的 Box() 一致。
"""
import json
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

SUPER = 4  # 遮罩先画 4 倍大再缩小，边缘柔一点
SHADE_DARK, SHADE_LIGHT = 45, 85  # 〔2026-12-12 Claude 改〕亮度（0–255，先模糊 4 像素）≤45 全排线，≥85 不排线
INK_COLOR = (30, 23, 18)  # 描出来的那圈轮廓的颜色（深褐黑，和原图墨线一致，不用纯黑）
HL_MARGIN = 10                 # 〔2026-12-12 Claude 新建〕高亮图外接矩形往外扩几像素（要和 GreyboxSceneBuilder 的 HighlightMargin 一致）
HL_GAIN, HL_WARM = 1.35, (14, 9, 0)  # 高亮：原图亮度 × 1.35，再加一点暖色
HL_EDGE = (255, 214, 120)      # 描边颜色（暖金）
HL_EDGE_IN, HL_EDGE_OUT = 1, 5 # 描边从多边形外 1 像素画到外 5 像素（实线，4 像素宽）
HL_INK = (40, 26, 14)          # 描边外面再压一道 1 像素深褐线，雪地、亮墙上也分得清


def pairs(flat):
    return [(flat[i], flat[i + 1]) for i in range(0, len(flat), 2)]


def mask_for(points, size, offset=(0, 0), grow_px=0):
    """多边形遮罩。grow_px > 0 时多边形四周往外长 grow_px 像素（拐角是圆的）。"""
    w, h = size
    big = Image.new("L", (w * SUPER, h * SUPER), 0)
    d = ImageDraw.Draw(big)
    pts = [((x - offset[0]) * SUPER, (y - offset[1]) * SUPER) for x, y in points]
    d.polygon(pts, fill=255)
    if grow_px > 0:
        d.line(pts + pts[:1], fill=255, width=int(grow_px * 2 * SUPER), joint="curve")
        r = grow_px * SUPER
        for x, y in pts:
            d.ellipse((x - r, y - r, x + r, y + r), fill=255)
    return big.resize((w, h), Image.LANCZOS)


def bbox(points, width, height, margin=0):
    xs = [p[0] for p in points]
    ys = [p[1] for p in points]
    x0 = max(0, int(min(xs)) - margin)
    y0 = max(0, int(min(ys)) - margin)
    x1 = min(width, int(max(xs)) + margin)
    y1 = min(height, int(max(ys)) + margin)
    return x0, y0, x1, y1


def outlined(piece, mask, ring_mask):
    """物体（mask）下面垫一块往外大一圈的墨色（ring_mask），露出来的那圈就是轮廓线。"""
    ink = Image.new("RGBA", piece.size, INK_COLOR + (255,))
    ink.putalpha(ring_mask)
    piece.putalpha(mask)
    return Image.alpha_composite(ink, piece)


def main(json_path):
    folder = os.path.dirname(os.path.abspath(json_path))
    with open(json_path, encoding="utf-8") as f:
        data = json.load(f)

    src = Image.open(os.path.join(folder, data["image"])).convert("RGBA")
    if src.size != (data["width"], data["height"]):
        sys.exit("图片大小 %s 和 JSON 里的 %dx%d 不一致" % (src.size, data["width"], data["height"]))
    w, h = src.size
    stem = os.path.splitext(data["image"])[0]

    inside = src.copy()
    inside.putalpha(mask_for(pairs(data["house"]), (w, h)))
    inside.save(os.path.join(folder, stem + "_inside.png"), optimize=True)
    print("wrote", stem + "_inside.png")

    # 〔2026-12-12 Claude 新建〕暗处遮罩：白色，透明度 = 暗的程度（平滑过渡），乘上房子范围
    lum = src.convert("L").filter(ImageFilter.GaussianBlur(4))
    span = float(SHADE_LIGHT - SHADE_DARK)
    ramp = [0] * 256
    for v in range(256):
        t = min(1.0, max(0.0, (SHADE_LIGHT - v) / span))
        ramp[v] = int(round(255 * t * t * (3 - 2 * t)))
    dark = lum.point(ramp)
    house = mask_for(pairs(data["house"]), (w, h))
    shade = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    shade.putalpha(ImageChops.multiply(dark, house))
    shade.save(os.path.join(folder, stem + "_shade.png"), optimize=True)
    print("wrote", stem + "_shade.png")

    line = int(data.get("outlinePx", 0))
    margin = line + 1 if line > 0 else 0
    for occ in data["occluders"]:
        pts = pairs(occ["points"])
        x0, y0, x1, y1 = bbox(pts, w, h, margin)
        size, offset = (x1 - x0, y1 - y0), (x0, y0)
        piece = src.crop((x0, y0, x1, y1))
        mask = mask_for(pts, size, offset)
        if line > 0:
            piece = outlined(piece, mask, mask_for(pts, size, offset, line))
        else:
            piece.putalpha(mask)
        name = "occ_" + occ["name"].lower() + ".png"
        piece.save(os.path.join(folder, name), optimize=True)
        print("wrote", name, (x0, y0, x1, y1))

    # 〔2026-12-12 Claude 新建〕交互点高亮：从屋里那层抠（屋外透明的地方保持透明），提亮 + 暖色光边
    for spot in data.get("hotspots", []):
        if len(spot.get("area", [])) < 6:
            continue
        pts = pairs(spot["area"])
        x0, y0, x1, y1 = bbox(pts, w, h, HL_MARGIN)
        size, offset = (x1 - x0, y1 - y0), (x0, y0)
        piece = inside.crop((x0, y0, x1, y1))
        r, g, b, a = piece.split()
        r, g, b = [ch.point(lambda v, k=k: min(255, int(v * HL_GAIN + k))) for ch, k in zip((r, g, b), HL_WARM)]
        mask = mask_for(pts, size, offset).filter(ImageFilter.GaussianBlur(2))
        bright = Image.merge("RGBA", (r, g, b, ImageChops.multiply(a, mask)))
        name = "hl_" + spot["name"].lower() + ".png"
        bright.save(os.path.join(folder, name), optimize=True)

        inner = mask_for(pts, size, offset, HL_EDGE_IN)
        outer = mask_for(pts, size, offset, HL_EDGE_OUT)
        ink_outer = mask_for(pts, size, offset, HL_EDGE_OUT + 1)
        ink = Image.new("RGBA", size, HL_INK + (255,))
        ink.putalpha(ImageChops.subtract(ink_outer, inner))
        gold = Image.new("RGBA", size, HL_EDGE + (255,))
        gold.putalpha(ImageChops.subtract(outer, inner))
        oname = "hlo_" + spot["name"].lower() + ".png"
        Image.alpha_composite(ink, gold).save(os.path.join(folder, oname), optimize=True)
        print("wrote", name, oname, (x0, y0, x1, y1))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
