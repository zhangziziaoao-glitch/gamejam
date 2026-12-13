# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕日夜转盘换成用户新给的长条图（左边白天青山、中间半圆转盘、右边夜里雪山）。
用户：「原先的那个转盘填色有问题，重新做一版，跟上一版一样指针随着时间推移变化，把底下的图换一下」。

输入：Art_Source/ui/daydial_src.webp（2000×612，米色纸底）
输出（和旧版同名，游戏里不用改读法）：
  Assets/Art/UI/ui_daydial.png       整条转盘，透明底；画死的指针（细杆 + 末端圆头）擦掉，用旁边同一片夜空 / 雪地的纹理补上
  Assets/Art/UI/ui_daydial_cap.png   转轴上的铜扣（游戏里盖在指针上面）
  Assets/Art/UI/ui_daydial_knob.png  指针末端的圆头（游戏里跟着指针转）
  Assets/Art/UI/ui_daydial.json      转轴、指针长度（ui_daydial.png 里的像素），DayHud 里的常数照这个填
用法：python3 tools/art/cut_daydial.py
"""
import json
import os
import sys

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cut_ui  # noqa: E402  抠纸底（to_rgba）、圆形遮罩、补图都用它的

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Art_Source", "ui", "daydial_src.webp")
OUT = os.path.join(ROOT, "Assets", "Art", "UI")

BOX = (130, 80, 1890, 512)        # 木框 + 两头的雪 + 底下转盘，连投影
PIVOT = (990.0, 141.0, 32.0)      # 转轴铜扣：圆心、半径（原图坐标）
KNOB = (1071.0, 309.0, 27.0)      # 指针末端圆头
HAND_HALF = 21.0                  # 细杆连墨线半宽（杆子是弯的，留宽一点）
HORIZON = [(1005, 318), (1015, 314), (1125, 312), (1135, 314), (1145, 318), (1160, 323)]  # 雪地弧线的墨线（原图量的）
SNOW_ROWS = 62                    # 雪只在裁出来的图最上面这几行（木框上沿以上）
DAY_X = 985                       # 白天 / 黑夜分界（转盘里竖着那条线），指针整根都在夜里这边


def build():
    src = np.asarray(Image.open(SRC).convert("RGB"))
    x0, y0 = BOX[0], BOX[1]
    rgb = src[y0:BOX[3], x0:BOX[2]].copy()
    h, w, _ = rgb.shape
    px, py, pr = PIVOT[0] - x0, PIVOT[1] - y0, PIVOT[2]
    kx, ky, kr = KNOB[0] - x0, KNOB[1] - y0, KNOB[2]

    def piece(cx, cy, r):
        b = int(np.ceil(r)) + 2
        sub = rgb[int(cy) - b:int(cy) + b + 1, int(cx) - b:int(cx) + b + 1].copy()
        sh, sw, _ = sub.shape
        m = cut_ui.disk(sh, sw, cx - (int(cx) - b), cy - (int(cy) - b), r).astype(np.float32)
        m = cv2.GaussianBlur(m, (0, 0), 0.8)
        im = Image.fromarray(sub).convert("RGBA")
        im.putalpha(Image.fromarray((m * 255).astype(np.uint8)))
        return im

    cap = piece(px, py, pr)
    knob = piece(kx, ky, kr)

    # 要擦的：细杆 + 圆头 + 圆头往右下投的影子；铜扣不擦（游戏里铜扣原样盖在上面）
    yy, xx = np.mgrid[0:h, 0:w]
    vx, vy = kx - px, ky - py
    L = np.hypot(vx, vy)
    t = ((xx - px) * vx + (yy - py) * vy) / (L * L)
    dist = np.abs((xx - px) * vy - (yy - py) * vx) / L
    hand = ((t > 0) & (t < 1) & (dist < HAND_HALF)) | cut_ui.disk(h, w, kx, ky, kr + 6)
    hand |= cut_ui.disk(h, w, kx + 10, ky + 16, kr + 8)            # 圆头往右下的影子
    hand &= ~cut_ui.disk(h, w, px, py, pr - 2)
    hand &= xx >= DAY_X - x0 + 3                                   # 白天那半边一点不动

    # 夜空 / 雪地的分界是一道弧（墨线 + 下面一道亮线）。自动找不准（圆头和它的影子正压在弧顶），
    # 用原图里量的几个点拟合：HORIZON = 墨线那一行（原图坐标）
    f = rgb.astype(np.float32)
    hx = np.array([p[0] for p in HORIZON], float) - x0
    hy = np.array([p[1] for p in HORIZON], float) - y0
    arc = np.poly1d(np.polyfit(hx, hy, 2))
    below = yy > arc(xx) + 1          # 雪地（墨线往下）

    # 月亮（亮黄）和转盘右边的木框（棕，红比蓝多）都不能搬：夜空、雪地都是蓝比红多
    bad = ((f[..., 0] > 150) & (f.mean(axis=2) > 170)) | (f[..., 0] > f[..., 2] - 5)
    bad = cv2.dilate(bad.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) | hand
    line_band = np.abs(yy - arc(xx)) < 5   # 弧线附近先不搬，最后单独画线
    bad |= line_band

    # 天和地分开搬：从右边 / 下面同一类的地方整块挪过来（只搬同类的像素，分界不会被拖歪）
    fill = rgb.copy()
    todo = hand.copy()
    for dx, dy in ((130, 0), (150, -10), (110, 10), (170, 0), (90, -20), (0, 40), (0, 70), (60, 50), (200, -30), (0, -60)):
        ys_, xs_ = np.nonzero(todo & ~line_band)
        sx, sy = xs_ + dx, ys_ + dy
        ok = (sx >= 0) & (sx < w) & (sy >= 0) & (sy < h)
        ok[ok] &= ~bad[sy[ok], sx[ok]] & (below[sy[ok], sx[ok]] == below[ys_[ok], xs_[ok]])
        fill[ys_[ok], xs_[ok]] = rgb[sy[ok], sx[ok]]
        todo[ys_[ok], xs_[ok]] = False

    # 弧线：从旁边没被压住的一列（HORIZON 第一个点）把「墨线 + 亮线」那一小段竖着的颜色抄过来，沿弧画过去
    ref_x = int(hx[1])
    ref_y = int(round(arc(ref_x)))
    prof = rgb[ref_y - 5:ref_y + 6, ref_x].copy()
    for x in np.unique(np.nonzero(hand)[1]):
        y = int(round(arc(x)))
        for j in range(-5, 6):
            if 0 <= y + j < h and hand[y + j, x]:
                fill[y + j, x] = prof[j + 5]
                todo[y + j, x] = False

    # 搬过来的块明暗和周围对齐：天、地各自算周围（没被擦的）的大块平均色，补上的地方按差值往回拉
    ff = fill.astype(np.float32)
    night = xx >= DAY_X - x0 + 4      # 只拿夜里这半边对齐（白天那半边亮得多）
    for cls in (below & ~line_band & night, ~below & ~line_band & night):
        keep = (cls & ~hand & ~bad).astype(np.float32)
        num = cv2.GaussianBlur(rgb.astype(np.float32) * keep[..., None], (0, 0), 9)
        den = cv2.GaussianBlur(keep, (0, 0), 9)[..., None]
        mine = (cls & hand).astype(np.float32)
        num2 = cv2.GaussianBlur(ff * (keep + mine)[..., None], (0, 0), 9)
        den2 = cv2.GaussianBlur(keep + mine, (0, 0), 9)[..., None]
        corr = num / np.maximum(den, 1e-3) - num2 / np.maximum(den2, 1e-3)
        sel = cls & hand & (den[..., 0] > 0.08)     # 周围几乎没有可参照的像素就不拉（不然会除出一团黑）
        ff[sel] += corr[sel] * 1.3
    fill = np.clip(ff, 0, 255).astype(np.uint8)
    edge = cv2.dilate(hand.astype(np.uint8), np.ones((3, 3), np.uint8)) & ~cv2.erode(hand.astype(np.uint8), np.ones((7, 7), np.uint8))
    clean = cut_ui.inpaint(fill, edge | todo.astype(np.uint8), 5)

    # 木框两头顶上的雪：又白又灰蓝，会被当成纸抠掉——先圈出来保护（只在木框上沿那几行找）
    g = clean.astype(np.float32)
    snow = ((g.min(axis=2) > 185) & (g.max(axis=2) - g.min(axis=2) < 28)) | ((g[..., 2] > g[..., 0] + 4) & (g.min(axis=2) > 140))
    snow[SNOW_ROWS:] = False
    snow = cv2.morphologyEx(snow.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)) > 0
    snow = cv2.morphologyEx(snow.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 0
    n_, lab_, st_, _ = cv2.connectedComponentsWithStats(snow.astype(np.uint8), connectivity=8)
    for i in range(1, n_):
        if st_[i, cv2.CC_STAT_AREA] < 300:   # 零星的白点是纸纹，不是雪
            snow[lab_ == i] = False
    dial = cut_ui.to_rgba(clean, scale=1, bg_override=cut_ui.paper_mask(clean) & ~snow)
    os.makedirs(OUT, exist_ok=True)
    dial.save(os.path.join(OUT, "ui_daydial.png"), optimize=True)
    cap.save(os.path.join(OUT, "ui_daydial_cap.png"), optimize=True)
    knob.save(os.path.join(OUT, "ui_daydial_knob.png"), optimize=True)

    # 透明边：最上面一行实心像素在第几行（游戏里把它挪到屏幕顶）
    a = np.asarray(dial)[..., 3]
    top = int(np.nonzero(a.max(axis=1) > 128)[0][0])
    ang = float(np.degrees(np.arctan2(kx - px, ky - py)))    # 原图指针偏离竖直往下多少度（正 = 往右）
    info = {
        "size": [w, h],
        "pivot": [round(px, 1), round(py, 1)],
        "handLen": round(float(L), 1),
        "topPad": top,
        "drawnAngle": round(ang, 1),
        "note": "ui_daydial.png 里的像素，原点左上；DayHud.DialPivot / DialHandLen / DialTopPad 照这里填",
    }
    with open(os.path.join(OUT, "ui_daydial.json"), "w", encoding="utf-8") as fp:
        json.dump(info, fp, ensure_ascii=False, indent=2)
    print(info, "remaining", int(todo.sum()))


if __name__ == "__main__":
    build()
