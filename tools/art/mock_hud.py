# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕左上角状态栏的设计稿（用户：「UI 太单调，设计一版和主场景符合的看看」）。
只出一张效果图给用户挑，不进游戏；定了以后再照这个出正式贴图、改 DayHud。

主题：小屋里本来就有的东西，钉在一块带雪的原木板上——
  撕页挂历（第几天 / 再撑几天开春）、一盒拉开的火柴（今天还能做几件事，用掉的烧黑）、
  板子底下麻绳吊着三块原木切片（体温 / 炉火 / 冰晶）。颜色取房间图的灰褐原木 + 墨线。

用法：python3 tools/art/mock_hud.py <思源宋体粗体.otf> [输出.jpg]
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Art")
INK = (38, 26, 18, 255)
R = random.Random(7)


def font(path, size):
    return ImageFont.truetype(path, size)


def wobble(points, amt=1.2):
    return [(x + R.uniform(-amt, amt), y + R.uniform(-amt, amt)) for x, y in points]


def watercolor(im, strength=14, blur=6):
    """颜色里加一层大块的深浅不匀（水彩晕开的感觉），只动不透明的地方。"""
    a = np.asarray(im).astype(np.float32)
    h, w = a.shape[:2]
    n = np.random.default_rng(R.randint(0, 9999)).normal(0, 1, (h // 8 + 2, w // 8 + 2)).astype(np.float32)
    n = np.asarray(Image.fromarray(((n + 3) * 40).clip(0, 255).astype(np.uint8)).resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(blur))).astype(np.float32)
    n = (n - n.mean()) / (n.std() + 1e-3)
    a[..., :3] += n[..., None] * strength * (a[..., 3:4] > 0)
    return Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA")


def plank(w, h):
    """一段劈开的原木板：灰褐色、木纹、两头的锯口、墨线描边。"""
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    body = wobble([(6, 10), (w - 10, 4), (w - 4, h - 12), (10, h - 6)], 1.5)
    d.polygon(body, fill=(118, 100, 84, 255))
    # 上沿亮、下沿暗（圆木的弧面）
    for i in range(h):
        t = i / h
        c = (int(150 - 60 * t), int(128 - 52 * t), int(106 - 42 * t), 70)
        d.line([(0, i), (w, i)], fill=c)
    mask = Image.new("L", (w, h))
    ImageDraw.Draw(mask).polygon(body, fill=255)
    # 木纹：几条长长的波浪线
    for k in range(9):
        y0 = R.uniform(14, h - 14)
        pts = []
        for x in range(0, w, 12):
            pts.append((x, y0 + 3 * math.sin(x / R.uniform(30, 60) + k) + R.uniform(-0.8, 0.8)))
        d.line(pts, fill=(62, 48, 38, R.randint(120, 200)), width=R.choice([1, 2]))
    # 两个节疤
    for _ in range(2):
        cx, cy = R.uniform(60, w - 60), R.uniform(h * 0.3, h * 0.7)
        d.ellipse((cx - 11, cy - 6, cx + 11, cy + 6), outline=(52, 38, 28, 230), width=2)
        d.ellipse((cx - 4, cy - 2, cx + 4, cy + 2), fill=(52, 38, 28, 230))
    im.putalpha(mask)
    im = watercolor(im, 10)
    d = ImageDraw.Draw(im)
    d.line(body + [body[0]], fill=INK, width=4, joint="curve")
    # 钉子
    for x in (26, w - 26):
        d.ellipse((x - 6, h / 2 - 6, x + 6, h / 2 + 6), fill=(70, 70, 74, 255), outline=INK, width=2)
        d.ellipse((x - 3, h / 2 - 4, x + 1, h / 2 - 1), fill=(170, 170, 175, 255))
    return im


def snow_cap(w, kind="ui_snow_heavy.png"):
    s = Image.open(os.path.join(ART, "UI", kind)).convert("RGBA")
    k = w / s.width * 1.05
    return s.resize((int(s.width * k), max(8, int(s.height * k))), Image.LANCZOS)


def calendar(fp, day, left):
    """撕页挂历：红色抬头 + 两个钉环，大字天数，底下一行「再撑 N 天开春」；底边一排撕过留下的纸茬。"""
    w, h = 150, 168
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    # 后面露一角被撕掉的上一页
    d.polygon(wobble([(10, 30), (w - 6, 26), (w - 4, h - 4), (14, h - 8)]), fill=(222, 206, 178, 255), outline=INK)
    page = wobble([(4, 22), (w - 12, 20), (w - 10, h - 14), (6, h - 10)])
    d.polygon(page, fill=(246, 236, 214, 255))
    d.rectangle((4, 20, w - 12, 52), fill=(168, 54, 42, 255))
    im = watercolor(im, 9, 4)
    d = ImageDraw.Draw(im)
    d.line(page + [page[0]], fill=INK, width=3)
    d.line([(4, 52), (w - 12, 52)], fill=INK, width=2)
    for x in (40, w - 48):
        d.ellipse((x - 7, 12, x + 7, 30), outline=(60, 60, 64, 255), width=4)
    d.text(((w - 8) / 2, 37), "冬 至 后", font=font(fp, 18), fill=(250, 236, 214, 255), anchor="mm")
    d.text(((w - 8) / 2 - 10, 96), str(day), font=font(fp, 62), fill=(46, 32, 24, 255), anchor="mm")
    d.text(((w - 8) / 2 + 30, 108), "天", font=font(fp, 24), fill=(46, 32, 24, 255), anchor="mm")
    d.text(((w - 8) / 2, 140), "再撑 %d 天开春" % left, font=font(fp, 15), fill=(120, 92, 70, 255), anchor="mm")
    return im


def matchbox(fp, total, left):
    """拉开的火柴盒：外壳（带一块红白标签）+ 往右抽出来的内盒，火柴横躺着一根根排好；用掉的烧黑、短一截。"""
    w, h = 270, 128
    im = Image.new("RGBA", (w, h))
    d = ImageDraw.Draw(im)
    # 内盒（抽出来的部分在右边）
    tray = wobble([(70, 14), (w - 8, 12), (w - 6, h - 10), (72, h - 8)])
    d.polygon(tray, fill=(196, 160, 112, 255))
    d.polygon(wobble([(80, 22), (w - 16, 20), (w - 14, h - 18), (82, h - 16)]), fill=(150, 116, 78, 255))
    im = watercolor(im, 8, 4)
    d = ImageDraw.Draw(im)
    d.line(tray + [tray[0]], fill=INK, width=3)
    # 火柴：从上往下一根根，left 根是新的
    gap = (h - 40) / max(1, total - 1)
    for i in range(total):
        y = 26 + i * gap
        alive = i < left
        x0 = 92
        x1 = w - 40 if alive else w - 80
        d.line([(x0, y), (x1, y)], fill=INK, width=6)
        d.line([(x0 + 1, y), (x1 - 1, y)], fill=(232, 200, 140, 255) if alive else (190, 160, 118, 255), width=3)
        if alive:
            d.ellipse((x1 - 4, y - 6, x1 + 10, y + 6), fill=(178, 40, 30, 255), outline=INK, width=2)
        else:
            d.ellipse((x1 - 4, y - 5, x1 + 8, y + 5), fill=(30, 24, 20, 255), outline=INK, width=1)
    # 外壳（盖在左边）：侧面有擦火的砂纸条，正面红白标签
    shell = wobble([(6, 6), (118, 4), (120, h - 4), (8, h - 2)])
    sh = Image.new("RGBA", (w, h))
    ds = ImageDraw.Draw(sh)
    ds.polygon(shell, fill=(222, 206, 176, 255))
    ds.rectangle((18, 22, 108, h - 22), fill=(176, 52, 40, 255))
    ds.rectangle((6, 4, 118, 14), fill=(96, 70, 52, 255))
    sh = watercolor(sh, 8, 4)
    ds = ImageDraw.Draw(sh)
    ds.line(shell + [shell[0]], fill=INK, width=3)
    ds.rectangle((18, 22, 108, h - 22), outline=INK, width=2)
    ds.text((63, h / 2 - 12), "火柴", font=font(fp, 26), fill=(250, 236, 214, 255), anchor="mm")
    ds.text((63, h / 2 + 20), "%d / %d" % (left, total), font=font(fp, 20), fill=(250, 236, 214, 255), anchor="mm")
    im.alpha_composite(sh)
    return im


def disc(r):
    """原木切片：外圈树皮、里面一圈圈年轮、一道裂纹。"""
    s = r * 2 + 8
    im = Image.new("RGBA", (s, s))
    d = ImageDraw.Draw(im)
    c = s / 2
    d.ellipse((c - r, c - r, c + r, c + r), fill=(92, 70, 52, 255))
    ri = r - 7
    d.ellipse((c - ri, c - ri, c + ri, c + ri), fill=(214, 182, 140, 255))
    im = watercolor(im, 9, 5)
    d = ImageDraw.Draw(im)
    for k in range(1, 5):
        rr = ri * k / 5 + R.uniform(-1, 1)
        d.ellipse((c - rr + 2, c - rr, c + rr + 2, c + rr), outline=(176, 140, 100, 200), width=1)
    d.line([(c - ri * 0.85, c + ri * 0.35), (c - ri * 0.5, c + ri * 0.25)], fill=(120, 90, 64, 220), width=2)   # 一道小裂纹，避开图标和字
    d.ellipse((c - r, c - r, c + r, c + r), outline=INK, width=3)
    d.ellipse((c - ri, c - ri, c + ri, c + ri), outline=(60, 44, 32, 255), width=2)
    return im


def flame(size):
    """火苗：底下圆、往上收成尖、尖往右甩一下；外橙里黄。"""
    im = Image.new("RGBA", (size, size))
    d = ImageDraw.Draw(im)

    def shape(sc, dy):
        c, by = size / 2, size * 0.66 + dy
        rb = size * 0.30 * sc
        tip = (c + size * 0.08 * sc, by - size * 0.62 * sc)
        pts = []
        for t in np.linspace(math.pi * 0.15, math.pi * 0.85, 20):          # 底下半圆（左→右经过底部）
            a = math.pi - t
            pts.append((c + math.cos(a + math.pi / 2 + math.pi / 2) * rb * -1, by + math.sin(t) * rb))
        right = (c + rb, by)
        left = (c - rb, by)
        curve_r = [(right[0] + (tip[0] - right[0]) * u - math.sin(u * math.pi) * size * 0.06 * sc,
                    right[1] + (tip[1] - right[1]) * u) for u in np.linspace(0, 1, 14)]
        curve_l = [(tip[0] + (left[0] - tip[0]) * u - math.sin(u * math.pi) * size * 0.10 * sc,
                    tip[1] + (left[1] - tip[1]) * u) for u in np.linspace(0, 1, 14)]
        return [left] + pts + [right] + curve_r + curve_l

    outer = shape(1.0, 0)
    d.polygon(outer, fill=(226, 104, 38, 255))
    d.polygon(shape(0.58, 0), fill=(252, 206, 86, 255))
    d.line(outer + [outer[0]], fill=INK, width=2)
    return im


def crystal(size):
    im = Image.new("RGBA", (size, size))
    d = ImageDraw.Draw(im)
    c = size / 2
    for k in range(3):
        a = math.pi / 3 * k
        dx, dy = math.cos(a) * size * 0.42, math.sin(a) * size * 0.42
        d.line([(c - dx, c - dy), (c + dx, c + dy)], fill=INK, width=6)
        d.line([(c - dx, c - dy), (c + dx, c + dy)], fill=(150, 200, 236, 255), width=3)
    d.regular_polygon((c, c, size * 0.16), 6, fill=(200, 230, 250, 255), outline=INK)
    return im


def tag(fp, icon, text, r=52):
    im = disc(r)
    c = im.width / 2
    ic = icon.resize((int(r * 0.78), int(r * 0.78 * icon.height / icon.width)), Image.LANCZOS)
    im.alpha_composite(ic, (int(c - ic.width / 2), int(c - r * 0.62)))
    d = ImageDraw.Draw(im)
    d.text((c, c + r * 0.38), text, font=font(fp, int(r * 0.5)), fill=(46, 32, 24, 255), anchor="mm",
           stroke_width=2, stroke_fill=(240, 222, 190, 255))
    return im


def shadow_of(im, off=(6, 8), blur=6, alpha=0.45):
    a = im.split()[3].point(lambda v: int(v * alpha))
    sh = Image.new("RGBA", im.size, (18, 12, 8, 0))
    sh.putalpha(a)
    out = Image.new("RGBA", (im.width + off[0] + blur * 3, im.height + off[1] + blur * 3))
    out.alpha_composite(sh, off)
    return out.filter(ImageFilter.GaussianBlur(blur))


def put(canvas, im, xy, shadow=True):
    if shadow:
        canvas.alpha_composite(shadow_of(im), (int(xy[0]), int(xy[1])))
    canvas.alpha_composite(im, (int(xy[0]), int(xy[1])))


def hud(fp):
    """整组左上角（透明底），1080 高屏幕上的大小。
    一根带雪的原木横梁当架子：挂历、火柴盒立在梁上；梁底下麻绳吊三块原木切片。"""
    W, H = 520, 340
    c = Image.new("RGBA", (W, H))
    beam_y = 158
    # 麻绳（先画，在横梁和切片后面）
    d = ImageDraw.Draw(c)
    xs = (82, 212, 342)
    for x in xs:
        for dx in (-16, 16):
            d.line([(x + dx, beam_y + 30), (x, beam_y + 72)], fill=(60, 44, 30, 255), width=6)
            d.line([(x + dx, beam_y + 30), (x, beam_y + 72)], fill=(176, 146, 100, 255), width=3)
    put(c, calendar(fp, 5, 5), (24, beam_y - 160))
    put(c, matchbox(fp, 8, 5), (196, beam_y - 120))
    pl = plank(486, 52)
    put(c, pl, (8, beam_y - 6))
    snow = snow_cap(150, "ui_snow_heavy.png")
    c.alpha_composite(snow, (170, beam_y - snow.height + 6))       # 挂历和火柴盒中间露出来的那段梁上积一点雪
    snow2 = snow_cap(70, "ui_snow_heavy.png")
    c.alpha_composite(snow2, (436, beam_y - snow2.height + 4))
    icons = [Image.open(os.path.join(ART, "UI", "icon_heart.png")).convert("RGBA"), flame(80), crystal(80)]
    texts = ["44.0°", "3", "34"]
    for x, ic, t in zip(xs, icons, texts):
        tg = tag(fp, ic, t)
        put(c, tg, (x - tg.width / 2, beam_y + 62))
    return c


def main():
    fp = sys.argv[1]
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "docs", "design", "img", "hud_mock_2026-12-13.jpg")
    room = Image.open(os.path.join(ART, "Room", "room_main.jpg")).convert("RGBA").resize((1920, 1080), Image.LANCZOS)
    h = hud(fp)
    room.alpha_composite(h, (10, 6))
    # 配上游戏里已经有的：顶上转盘、右上便签、左边缩小的温度计（看整体搭不搭）
    dial = Image.open(os.path.join(ART, "UI", "ui_daydial.png")).convert("RGBA")
    k = 760 / dial.width
    dial = dial.resize((760, int(dial.height * k)), Image.LANCZOS)
    room.alpha_composite(dial, ((1920 - 760) // 2, -int(10 * k)))
    note = Image.open(os.path.join(ART, "UI", "ui_note.png")).convert("RGBA")
    note = note.resize((540, int(note.height * 540 / note.width)), Image.LANCZOS)
    room.alpha_composite(note, (1920 - 554, 10))
    th = Image.open(os.path.join(ART, "UI", "ui_thermometer.png")).convert("RGBA")
    th = th.resize((int(th.width * 240 / th.height), 240), Image.LANCZOS)
    room.alpha_composite(th, (22, 360))
    # 旁边并排放一张「现在的样子」示意不现实（现在的是游戏里画的），只放新的；右边放大一倍看细节
    big = h.resize((h.width * 2, h.height * 2), Image.LANCZOS)
    sheet = Image.new("RGBA", (1920 + 40 + big.width, max(1080, big.height + 40)), (52, 44, 38, 255))
    sheet.alpha_composite(room, (0, 0))
    sheet.alpha_composite(big, (1960, 20))
    sheet.convert("RGB").save(out, quality=88)
    print(out)


if __name__ == "__main__":
    main()
