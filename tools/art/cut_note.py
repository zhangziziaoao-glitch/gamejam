#!/usr/bin/env python3
"""
〔2026-12-12 Claude 新建〕外婆便签换图：用户给的「对话框」图（木框 + 羊皮纸 + 雪），只留主题，不要的去掉。
用户：「选取主题，抛弃不必要，把它替换便签 UI」。

去掉：标题「Dialogue」、正文、两条分隔线、右上角头像（连它旁边的小雪团）、底下的「Continue」按钮、两处水印、纸底。
留着：木框、框上的雪、羊皮纸、左下的叶子、右下的卷角。
按钮压着的那段木梁：用按钮左右两边的木梁接上。擦掉的字、头像：用附近的羊皮纸颜色逐点补（再加一点纸纹噪点）。

输入：Art_Source/ui/note_board_src.jpg
输出：Assets/Art/UI/ui_note.png（缩到一半，带统一投影）；九宫格边框和写字区域打印出来，抄进 DayHud（NoteBorder / NotePad）。
用法：python3 -B tools/art/cut_note.py
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import cut_ui  # noqa: E402

SRC = "Art_Source/ui/note_board_src.jpg"
DST = "Assets/Art/UI/ui_note.png"
SCALE = 0.5

BUTTON = (598, 744, 1008, 872)        # 「Continue」按钮（连投影）
BEAM_Y = (744, 808)                   # 按钮压着的那段底梁
PORTRAIT = (1250, 228, 72)            # 头像圆心、半径
SNOW_PUFF = (1250, 252, 1336, 302)    # 头像右下的小雪团
TEXT_BOXES = [(640, 195, 960, 278),   # Dialogue
              (440, 280, 1172, 310),  # 上分隔线
              (500, 345, 1110, 528),  # 正文三行
              (530, 562, 1082, 606)]  # 下分隔线


def main():
    rgb = np.asarray(Image.open(SRC).convert("RGB")).copy()
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)
    paper_bg = np.median(np.concatenate([f[0], f[-1], f[:, 0], f[:, -1]]), axis=0)

    # 1. 按钮：底梁用左右两边的接上（左半从左边 345 像素处拿，右半从右边 215 像素处拿），梁下面的按钮和投影改成纸底色
    x0, y0, x1, y1 = BUTTON
    by0, by1 = BEAM_Y
    mid = (x0 + x1) // 2
    for x in range(x0, x1):
        sx = x - 345 if x < mid else x + 215
        rgb[by0:by1, x] = rgb[by0:by1, sx]
    rgb[by1:y1, x0:x1] = paper_bg
    seam = np.zeros((h, w), bool)
    for x in (x0, mid, x1):
        seam[by0:by1, x - 3:x + 3] = True
    rgb = cut_ui.inpaint(rgb, seam, 3)

    # 2. 字、分隔线、头像、雪团：要擦的地方
    erase = np.zeros((h, w), bool)
    lum = f.mean(axis=2)
    for bx0, by0_, bx1, by1_ in TEXT_BOXES:
        sub = np.zeros((h, w), bool)
        sub[by0_:by1_, bx0:bx1] = True
        erase |= sub & (lum < 200)          # 只擦墨（深色），纸留着
    erase = cv2.dilate(erase.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    erase |= cut_ui.disk(h, w, PORTRAIT[0], PORTRAIT[1], PORTRAIT[2])
    sx0, sy0, sx1, sy1 = SNOW_PUFF
    erase[sy0:sy1, sx0:sx1] = True

    # 用附近的羊皮纸补：只取亮的、偏暖的纸色像素（木框、墨线不算），归一化卷积
    f = rgb.astype(np.float32)
    lum = f.mean(axis=2)
    paper = (~erase) & (lum > 185) & (f[..., 0] > f[..., 2] + 12)
    m = paper.astype(np.float32)
    est = np.zeros_like(f)
    got = np.zeros((h, w), bool)
    for sigma in (14, 40, 120):   # 离纸太远（头像中间）取不到就扩大范围再取
        wsum = cv2.GaussianBlur(m, (0, 0), sigma)
        e = cv2.GaussianBlur(f * m[..., None], (0, 0), sigma) / np.maximum(wsum[..., None], 1e-6)
        ok = (wsum > 0.02) & ~got
        est[ok] = e[ok]
        got |= ok
    rng = np.random.default_rng(7)
    noise = cv2.GaussianBlur(rng.normal(0, 1, (h, w)).astype(np.float32), (0, 0), 1.2) * 6
    fill = np.clip(est + noise[..., None], 0, 255)
    rgb[erase] = fill[erase].astype(np.uint8)
    edge = (cv2.dilate(erase.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0) & ~(cv2.erode(erase.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0)
    rgb = cut_ui.inpaint(rgb, edge, 3)

    # 3. 去纸底（水印在纸底上，是单独的小块，keep_main 会去掉），缩一半，加统一投影
    # 框顶上的雪是白的，和纸底很像：先标出来，不让它被当成纸底去掉
    f = rgb.astype(np.float32)
    snow = (f.min(axis=2) > 196) & (f.max(axis=2) - f.min(axis=2) < 20)   # 很亮、几乎不带颜色；纸底是带黄的米色（色差 30 以上）
    snow = cv2.morphologyEx(snow.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)) > 0
    bg = cut_ui.paper_mask(rgb) & ~snow
    im = cut_ui.to_rgba(rgb, scale=SCALE, extra_bg=None, bg_override=bg)
    im.save(DST)
    print(DST, im.size)


if __name__ == "__main__":
    main()
