# -*- coding: utf-8 -*-
"""
〔2026-12-12 Claude 新建〕主界面拆层：标题字单独一层、PLAY 单独一层、底图把字去掉。

输入：Assets/Art/Screens/screen_title.jpg（1920×1080，标题画在图上）
输出（都在 Assets/Art/Screens/）：
  screen_title_bg.png     底图：标题和 PLAY 的位置用周围的颜色补上（字会盖在上面，补得不完美也看不见）
  screen_title_logo.png   标题层：「雪屋 杂货铺」+ ZERO-HOUR，透明底，裁到外接框（两朵大雪花留在底图）
  screen_title_play.png   PLAY 层：透明底，裁到外接框
  screen_title_layout.json  两层在 1920×1080 画面里的位置（左上角像素坐标和宽高），界面按它摆

为了更清楚：
  - 字的颜色统一成暖白，保留原图的飞白（干笔）纹理；
  - 字边收紧一点（透明度曲线变陡）；
  - 字外面一圈 2 像素的深棕细描边，后面垫一层软投影，字从灯笼的暖光里跳出来。
用法：python3 tools/art/split_title.py
"""
import json
import os

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DIR = os.path.join(ROOT, "Assets", "Art", "Screens")
SRC = os.path.join(DIR, "screen_title.jpg")

LOGO_BOX = (860, 40, 1900, 800)    # x0, y0, x1, y1：标题和 ZERO-HOUR 在里面
PLAY_BOX = (850, 900, 1115, 1000)
NOT_TITLE = [(1616, 99, 26), (957, 400, 20)]  # 两颗雪粒：(x, y, 半径)
# 两朵大雪花（和左上灯笼的火苗）留在底图里不拆：它们是柔和的光，加描边会发团。按连通块的中心落在哪个框里判断
SNOW_REGIONS = [(855, 50, 1075, 280), (1650, 480, 1905, 800)]
CREAM = np.array([252.0, 248.0, 238.0])
SHADOW = np.array([38.0, 22.0, 18.0])


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def whiteness(img):
    mx = img.max(axis=2)
    mn = img.min(axis=2)
    sat = (mx - mn) / np.maximum(mx, 1.0)
    return smooth(150.0, 215.0, mn) * (1.0 - smooth(0.18, 0.32, sat))


def layer(img, box, extra_cut=(), drop_regions=()):
    x0, y0, x1, y1 = box
    h, w = img.shape[:2]
    a = whiteness(img)
    keep = np.zeros((h, w), bool)
    keep[y0:y1, x0:x1] = True
    yy, xx = np.mgrid[0:h, 0:w]
    for cx, cy, r in extra_cut:
        keep &= (xx - cx) ** 2 + (yy - cy) ** 2 > r * r
    core = (a > 0.5) & keep
    core = ndimage.binary_opening(core, iterations=1)
    lab, n = ndimage.label(core)
    sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
    centers = ndimage.center_of_mass(np.ones_like(lab), lab, range(1, n + 1))

    def dropped(c):
        return any(rx0 <= c[1] < rx1 and ry0 <= c[0] < ry1 for rx0, ry0, rx1, ry1 in drop_regions)

    big = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s >= 60 and not dropped(centers[i])])
    near = ndimage.binary_dilation(big, iterations=4)
    a = np.where(near, a, 0.0)
    a = np.clip((a - 0.5) * 1.35 + 0.5, 0.0, 1.0)  # 边收紧
    return a, near


def build():
    img = np.asarray(Image.open(SRC).convert("RGB")).astype(np.float64)
    h, w = img.shape[:2]
    logo_a, logo_near = layer(img, LOGO_BOX, NOT_TITLE, SNOW_REGIONS)
    play_a, play_near = layer(img, PLAY_BOX)

    # 底图：字的位置（放宽几像素）用周围补上
    hole = ndimage.binary_dilation(logo_near | play_near, iterations=3).astype(np.uint8) * 255
    bg = cv2.inpaint(img[..., ::-1].astype(np.uint8), hole, 9, cv2.INPAINT_TELEA)[..., ::-1]
    Image.fromarray(bg).save(os.path.join(DIR, "screen_title_bg.png"), optimize=True)

    # 字的颜色：暖白 × 原图亮度的起伏（留住飞白），字后面垫淡投影
    lum = img.mean(axis=2) / 255.0
    tex = np.clip(0.88 + 0.12 * (lum - 0.85) / 0.15, 0.82, 1.0)[..., None]
    layout = {"canvas": [w, h]}
    for name, a, box, pad, shadow_alpha in (("logo", logo_a, LOGO_BOX, 28, 0.8), ("play", play_a, PLAY_BOX, 18, 0.8)):
        # 一圈 2 像素的细描边 + 往右下偏一点的软投影，都是深棕色
        rim = ndimage.grey_dilation(a, size=(5, 5)) * 0.55
        sh = np.roll(ndimage.gaussian_filter(a, 9.0), (5, 3), axis=(0, 1)) * shadow_alpha
        sh = np.maximum(sh, rim)
        out_a = a + sh * (1.0 - a)
        rgb = (CREAM * tex * a[..., None] + SHADOW * (sh * (1.0 - a))[..., None]) / np.maximum(out_a, 1e-4)[..., None]
        rgba = np.dstack([np.clip(rgb, 0, 255), out_a * 255.0]).round().astype(np.uint8)
        ys, xs = np.nonzero(out_a > 0.01)
        x0 = max(0, xs.min() - pad)
        y0 = max(0, ys.min() - pad)
        x1 = min(w, xs.max() + 1 + pad)
        y1 = min(h, ys.max() + 1 + pad)
        Image.fromarray(rgba[y0:y1, x0:x1], "RGBA").save(os.path.join(DIR, "screen_title_%s.png" % name), optimize=True)
        layout[name] = {"x": int(x0), "y": int(y0), "w": int(x1 - x0), "h": int(y1 - y0)}
        print(name, layout[name])
    with open(os.path.join(DIR, "screen_title_layout.json"), "w", encoding="utf-8") as f:
        json.dump(layout, f, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    build()
