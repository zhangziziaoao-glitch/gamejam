#!/usr/bin/env python3
"""离线预览窗口第一视角（不开 Unity）：照 GreyboxSceneBuilder / WindowSill / UiKit 的摆法合成一张 1920×1080 图和一段视差动图。〔2026-12-12 Claude 新建〕

用法（仓库根目录）：
  python3 tools/look/preview_window.py [输出目录，默认 docs/art/previews]
输出：
  window_trade_open.jpg    开窗后交易中（窗口前乌鸦、雪地里小熊、台面上两样货）
  window_trade_closed.jpg  开窗前（台面上的告示板和「开窗迎客」）
  window_parallax.gif      鼠标左右上下晃时各层的视差

只是看摆放和画风用的近似图：灯光染色、落雪、走路动画都没有，字体用文泉驿。
下面的数要和 GreyboxSceneBuilder.BuildSill、WindowSill 的视差、UiKit 的尺寸一致；那边改了这里也改。
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

VIEWS = "Assets/Art/Views/"
CHARS = "Assets/Art/Characters/"
ITEMS = "Assets/Art/Items/"
UI = "Assets/Art/UI/"
FONT = "/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc"

W, H = 864, 486            # 画面像素（窗框图铺满画面）
MARGIN = 48                # 分层画布四周多出来的（make_window_layers.py）
FRAME_SHIFT = 96           # 窗框往上挪（GreyboxSceneBuilder.FrameShiftPx）
K = 486 / 10.8             # 画面像素 / 世界单位
PAR = {"far": 0.55, "ground": 0.42, "wait": 0.36, "drift": 0.32, "front": 0.18, "sill": -0.10}  # WindowSill 的视差
PAR_V = 0.4
FRONT = (405, 380, 330)    # 窗口前那位：x、底边 y、立绘高（画面像素）
WAIT = [(556, 264, 124), (262, 264, 124), (508, 254, 94), (312, 254, 94)]
GOODS = (413, 412, 60, 82)  # 台面上货：中心 x、底边 y、大小、间距
BOARD_BORDER = (26, 40, 74, 62)
BOARD_PAPER = (8, 4, -40, -30)
SLOT_X = [0.0269, 0.1467, 0.2665, 0.3863, 0.5061, 0.6259, 0.7457, 0.8655]
INK, INK_SOFT = (61, 38, 23), (107, 74, 48)


def load(path):
    return Image.open(path).convert("RGBA")


def scene(m=0.0, my=0.0, front="crow", waiting=("bear",), goods=("meat", "nut")):
    layers = {n: load(VIEWS + "view_window_%s.png" % n) for n in ("far", "ground", "drift", "sill", "light")}
    frame = load(VIEWS + "view_window_frame.png")
    shadow = load(VIEWS + "view_shadow.png")
    out = Image.new("RGBA", (W, H), (30, 31, 56, 255))

    def off(k, vertical=True):
        return m * PAR[k] * K, (my * PAR[k] * PAR_V * K if vertical else 0.0)

    def put(im, k, vertical=True):
        dx, dy = off(k, vertical)
        out.alpha_composite(im, (int(round(-MARGIN + dx)), int(round(-MARGIN + dy))))

    put(layers["far"], "far")
    put(layers["ground"], "ground")
    for i, g in enumerate(waiting[:len(WAIT)]):
        x, b, h = WAIT[i]
        im = load(CHARS + "guest_%s.png" % g).resize((h, h), Image.LANCZOS)
        fog = Image.merge("RGBA", (*Image.new("RGB", im.size, (200, 210, 232)).split(), im.split()[3]))
        im = Image.blend(im, fog, 0.25)
        dx, dy = off("wait")
        out.alpha_composite(im, (int(x - h / 2 + dx), int(b - h + dy)))
    put(layers["drift"], "drift")
    if front:
        x, b, h = FRONT
        im = load(CHARS + "guest_%s.png" % front).resize((h, h), Image.LANCZOS)
        dx, dy = off("front")
        out.alpha_composite(im, (int(x - h / 2 + dx), int(b - h + dy)))
    d = ImageDraw.Draw(out)
    rnd = random.Random(5)
    for _ in range(70):
        x, y, r = rnd.uniform(236, 590), rnd.uniform(15, 325), rnd.uniform(0.6, 1.6)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(235, 240, 250, 200))
    out.alpha_composite(frame, (0, -FRAME_SHIFT))
    put(layers["sill"], "sill", False)
    light = layers["light"]
    light.putalpha(light.split()[3].point(lambda v: int(v * 0.30)))
    put(light, "sill", False)
    cx, base, size, gap = GOODS
    dx = off("sill", False)[0]
    for i, g in enumerate(goods):
        x = cx + (i - (len(goods) - 1) / 2) * gap + dx
        out.alpha_composite(shadow.resize((78, 26)), (int(x - 39), int(base - 13)))
        im = load(ITEMS + "item_%s.png" % g)
        k = size / max(im.size)
        im = im.resize((int(im.width * k), int(im.height * k)), Image.LANCZOS)
        out.alpha_composite(im, (int(x - im.width / 2), int(base - im.height + 6)))
    return out


class Gui:
    def __init__(self, img):
        self.img = img
        self.d = ImageDraw.Draw(img)
        self.board = load(UI + "ui_board.png")
        self.bar = load(UI + "ui_bar.png")
        self.badge = load(UI + "ui_badge.png")

    def nine(self, r, scale):
        x, y, w, h = r
        tw, th = self.board.size
        l, t, rr, b = [v * scale for v in BOARD_BORDER]
        kx, ky = min(1, w / max(1, l + rr)), min(1, h / max(1, t + b))
        l, rr, t, b = l * kx, rr * kx, t * ky, b * ky
        dx, dy = [x, x + l, x + w - rr, x + w], [y, y + t, y + h - b, y + h]
        sx = [0, BOARD_BORDER[0], tw - BOARD_BORDER[2], tw]
        sy = [0, BOARD_BORDER[1], th - BOARD_BORDER[3], th]
        for j in range(3):
            for i in range(3):
                pw = int(round(dx[i + 1])) - int(round(dx[i]))
                ph = int(round(dy[j + 1])) - int(round(dy[j]))
                if pw > 0 and ph > 0:
                    piece = self.board.crop((sx[i], sy[j], sx[i + 1], sy[j + 1])).resize((pw, ph), Image.LANCZOS)
                    self.img.alpha_composite(piece, (int(round(dx[i])), int(round(dy[j]))))
        return (x + (BOARD_BORDER[0] + BOARD_PAPER[0]) * scale, y + (BOARD_BORDER[1] + BOARD_PAPER[1]) * scale,
                w - (BOARD_BORDER[0] + BOARD_PAPER[0] + BOARD_BORDER[2] + BOARD_PAPER[2]) * scale,
                h - (BOARD_BORDER[1] + BOARD_PAPER[1] + BOARD_BORDER[3] + BOARD_PAPER[3]) * scale)

    def text(self, r, s, size, col, bold=False, anchor="mm", outline=None):
        f = ImageFont.truetype(FONT, int(size)) if os.path.exists(FONT) else ImageFont.load_default()
        x, y, w, h = r
        pos = {"mm": (x + w / 2, y + h / 2), "rs": (x + w, y + h), "lm": (x, y + h / 2)}[anchor]
        if outline:
            self.d.text(pos, s, font=f, fill=col, anchor=anchor, stroke_width=2, stroke_fill=outline)
        else:
            self.d.text(pos, s, font=f, fill=col, anchor=anchor, stroke_width=1 if bold else 0, stroke_fill=col)

    def badge_at(self, r, s, size, col):
        x, y, w, h = r
        self.img.alpha_composite(self.badge.resize((int(w), int(h)), Image.LANCZOS), (int(x), int(y)))
        self.text((x, y, w * 0.86, h * 0.86), s, size, col, True)

    def button(self, r, label, key, size=20):
        p = self.nine(r, 0.40)
        bs = 0
        if key:
            bs = 46 if len(key) > 1 else 40
            self.badge_at((p[0] - 6, p[1] + p[3] / 2 - bs / 2, bs, bs), key, 12 if len(key) > 1 else 18, INK)
            bs += 4
        self.text((p[0] + bs, p[1], p[2] - bs, p[3]), label, size, INK)

    def icon(self, name, r):
        path = ITEMS + "item_%s.png" % name
        if not os.path.exists(path):
            return False
        im = load(path)
        k = min(r[2], r[3]) / max(im.size)
        im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)
        self.img.alpha_composite(im, (int(r[0]), int(r[1])))
        return True


def render(path, closed=False):
    sc = 1920 / W
    base = scene(front=None if closed else "crow", waiting=() if closed else ("bear",), goods=() if closed else ("meat", "nut"))
    img = base.resize((1920, 1080), Image.LANCZOS)
    g = Gui(img)
    g.button((1920 - 230 - 18, 18, 230, 64), "回到屋里", "Esc")
    g.button((1920 - 230 - 18, 18 + 70, 230, 64), "去壁炉", "1")
    # 〔2026-12-12 Claude 改〕物品栏 5 格：整张 8 格图取到第 5 格右边框，接上第 8 格之后的收边（和 UiKit.Bar 一样）
    full = 760
    cut_a = (SLOT_X[4] + 0.1007) * 744.5 / 757
    cut_b = (SLOT_X[7] + 0.1007) * 744.5 / 757
    span = cut_a + 1 - cut_b
    bw = full * span
    bh = full * 133 / 757
    bx, by = (1920 - bw) / 2, 1080 - bh - 6
    if closed:
        w, h = 480, 200
        cx, cy = GOODS[0] * sc, (GOODS[1] - 0.9 * K) * sc
        bottom = min(cy + h / 2, by - 6)
        p = g.nine((cx - w / 2, bottom - h, w, h), 0.7)
        g.text((p[0], p[1], p[2], p[3] * 0.5), "今天会来：乌鸦·墨墨、小熊·圆冬", 20, INK)
        g.button((p[0] + p[2] / 2 - 105, p[1] + p[3] * 0.52, 210, 54), "开窗迎客", None, 22)
    else:
        # 〔2026-12-12 Claude 改〕名牌加钱包、第一次来（和 WindowSill.DrawGuestCard 一样）
        p = g.nine((1920 - 300 - 22, 150, 300, 252), 0.72)
        g.text((p[0], p[1], p[2], 34), "乌鸦·墨墨", 24, INK, True)
        g.text((p[0], p[1] + 34, p[2], 24), "身上的冰晶 20 / 20", 17, INK, True)
        g.text((p[0], p[1] + 58, p[2], 22), "第一次来：从它手里买便宜 1/4", 15, (158, 51, 31))
        g.text((p[0], p[1] + 82, p[2], 22), "想要（拖到窗台上卖给它）", 15, INK_SOFT)
        cell = min(78, p[2] / 2)
        x0, y = p[0] + p[2] / 2 - cell, p[1] + 108
        for i, (it, c) in enumerate([("fruit", 3), ("mushroom", 3)]):
            ix, sz = x0 + i * cell + cell * 0.12, cell * 0.62
            if not g.icon(it, (ix, y, sz, sz)):
                g.text((ix, y, sz, sz), "蘑菇", 15, INK)
            g.text((ix + sz - 4, y + sz * 0.45, cell * 0.5, sz * 0.55), "+%d" % c, 17, INK, True, "lm")
        for i, price in enumerate(("5", "2")):
            gx, gy, gs = (GOODS[0] + (i - 0.5) * GOODS[3]) * sc, GOODS[1] * sc, GOODS[2] * sc
            g.badge_at((gx + gs / 2 - 22, gy - gs * 0.95 - 14, 40, 40), price, 18, INK)
    tw, th = g.bar.size
    a = g.bar.crop((0, 0, round(cut_a * tw), th))
    b = g.bar.crop((round(cut_b * tw), 0, tw, th))
    bar5 = Image.new("RGBA", (a.width + b.width, th))
    bar5.paste(a, (0, 0))
    bar5.paste(b, (a.width, 0))
    img.alpha_composite(bar5.resize((int(bw), int(bh)), Image.LANCZOS), (int(bx), int(by)))
    body = (bx, by, full * 744.5 / 757, bh * 120 / 133)
    # 前 2 格木头、木炭；后 3 格先放乌鸦收的（水果、蘑菇），再按数量补（茶叶）
    inv = [("wood", 4, "木头"), ("charcoal", 0, "木炭"), ("fruit", 1, "水果"), ("mushroom", 2, "蘑菇"), ("tea", 2, "茶叶")]
    for i, (it, c, name) in enumerate(inv):
        sx, sy = body[0] + SLOT_X[i] * body[2], body[1] + 0.1833 * body[3]
        sw, sh = 0.1007 * body[2], 0.65 * body[3]
        if not closed and it in ("fruit", "mushroom"):
            glow = Image.new("RGBA", (int(sw * 1.3), int(sh * 1.3)), (255, 204, 102, 0))
            gd = ImageDraw.Draw(glow)
            gd.rounded_rectangle((0, 0, glow.width - 1, glow.height - 1), radius=int(sw * 0.25), fill=(255, 204, 102, 90))
            img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(6)), (int(sx - sw * 0.15), int(sy - sh * 0.15)))
        if c > 0 and not g.icon(it, (sx + sw * 0.12, sy + sh * 0.08, sw * 0.76, sh * 0.76)):
            g.text((sx, sy, sw, sh), name, 17, INK)
        g.text((sx, sy + sh - 24, sw - 4, 22), str(c), 18, (255, 247, 230) if c > 0 else (190, 184, 173), True, "rs", outline=(50, 30, 15))
    p = g.nine((bx + bw + 6, by + bh * 0.12, 150, bh * 0.72), 0.42)
    g.text(p, "冰晶 10", 21, INK, True)
    img.convert("RGB").save(path, quality=88)
    print("wrote", path)


def parallax_gif(path, frames=20):
    out = []
    for i in range(frames):
        t = i / frames * 2 * math.pi
        im = scene(math.sin(t), 0.45 * math.sin(2 * t)).convert("RGB")
        out.append(im.quantize(192, dither=Image.Dither.NONE))
    out[0].save(path, save_all=True, append_images=out[1:], duration=80, loop=0, optimize=True)
    print("wrote", path)


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else "docs/art/previews"
    os.makedirs(out_dir, exist_ok=True)
    render(os.path.join(out_dir, "window_trade_open.jpg"))
    render(os.path.join(out_dir, "window_trade_closed.jpg"), closed=True)
    parallax_gif(os.path.join(out_dir, "window_parallax.gif"))


if __name__ == "__main__":
    main()
