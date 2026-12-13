# -*- coding: utf-8 -*-
"""
〔2026-12-12 Claude 新建〕用户给的木框温度计图 → 游戏里的温度计底图（水银、客人头像都由游戏画，跟着室温动）。

输入：Art_Source/ui/thermometer_src.webp（用户给的原图，2000×1125，米色纸底）
输出：
  Assets/Art/UI/ui_thermometer.png   木框 + 玻璃管 + 刻度 + 底下的红泡，透明底；原图里画死的那根水银、五个小头像都擦掉了
  Assets/Art/UI/ui_thermometer.json  界面要用的位置（都是这张图里的像素，原点左上）：
      tubeX / tubeW    玻璃管里面那一条（水银画在这里）
      y0 / pxPerDeg    0° 在哪一行、每升 1° 往上多少像素（按印好的 10–60° 刻度拟合）
      tubeTop          管子顶（再往上没地方了，约 77°）
      bulb             底下红泡的圆心和半径
      headX            客人头像那一列的中心（刻度右边的空白）
      size             图的宽高
用法：python3 tools/art/cut_thermometer.py
"""
import json
import os

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Art_Source", "ui", "thermometer_src.webp")
OUT_PNG = os.path.join(ROOT, "Assets", "Art", "UI", "ui_thermometer.png")
OUT_JSON = os.path.join(ROOT, "Assets", "Art", "UI", "ui_thermometer.json")

CROP = (820, 20, 1250, 1060)          # 原图里木框连投影的范围
TUBE = (997, 1016)                    # 玻璃管里面（原图 x，含两端）
BULB_TOP = 806                        # 再往下是红泡，保留
HEADS = (1053, 300, 1102, 705)        # 原图里五个小头像所在的那一条（x0, y0, x1, y1）
LABELS = [(10, 756), (20, 686), (30, 616), (40, 538), (50, 465), (60, 382)]  # 印好的刻度：(度数, 原图 y)
PAPER = np.array([252.0, 241.0, 224.0])


def build():
    img = np.asarray(Image.open(SRC).convert("RGB")).astype(np.float64)

    # 1) 擦掉画死的水银：管子里红的那段换成上面空管子的颜色（逐列取中位数）
    red = (img[..., 0] > 140) & (img[..., 1] < 110) & (img[..., 2] < 110)
    x0, x1 = TUBE
    rows = [y for y in range(200, BULB_TOP) if red[y, x0:x1 + 1].any()]
    merc_top = min(rows) if rows else BULB_TOP
    glass = np.median(img[290:merc_top - 20, x0:x1 + 1], axis=0)
    for y in range(merc_top - 14, BULB_TOP):   # 〔2026-12-12 Claude 改〕水银顶上淡红的弯月面也一起擦
        img[y, x0:x1 + 1] = glass + np.random.default_rng(y).normal(0, 1.2, glass.shape)

    # 2) 擦掉五个小头像：那一条里和米色面板差得多的像素，用周围补上
    hx0, hy0, hx1, hy1 = HEADS
    panel = np.median(img[hy0:hy1, hx0:hx1].reshape(-1, 3), axis=0)
    hole = np.zeros(img.shape[:2], np.uint8)
    diff = np.abs(img[hy0:hy1, hx0:hx1] - panel).max(axis=2) > 22
    hole[hy0:hy1, hx0:hx1] = ndimage.binary_dilation(diff, iterations=3)
    img = cv2.inpaint(np.clip(img, 0, 255).astype(np.uint8)[..., ::-1], hole * 255, 6, cv2.INPAINT_TELEA)[..., ::-1].astype(np.float64)

    # 3) 抠掉纸底：木框（棕色、墨线）连里面的面板是实心；框外面的灰投影变成半透明的深色
    cx0, cy0, cx1, cy1 = CROP
    c = img[cy0:cy1, cx0:cx1]
    dist = np.abs(c - PAPER).max(axis=2)
    mx, mn = c.max(axis=2), c.min(axis=2)
    sat = (mx - mn) / np.maximum(mx, 1)
    # 〔2026-12-13 Claude 改〕用户试玩：「温度计没扣干净」——右边那条排线投影（细墨线 + 白纸）被当成了框。
    # 墨线只要粗的（框的轮廓线），细的排线开运算去掉；投影不再从原图抠，改成按框的形状自己生成一块柔和的暗影
    dark = ndimage.binary_opening(mx < 90, iterations=2)
    body = ((sat > 0.28) & (mx < 235)) | dark                 # 木头和粗墨线
    # 排线投影只在框的右边：右半边再做一次开运算，把一根根细排线整条去掉（左半边框边有淡色高光，开运算会咬坏，不动）
    half = body.shape[1] // 2
    body[:, half:] = ndimage.binary_opening(body, iterations=3)[:, half:]
    body = ndimage.binary_closing(body, iterations=4)
    body = ndimage.binary_fill_holes(body)
    body = ndimage.binary_opening(body, iterations=2)
    lab, n = ndimage.label(body)
    if n > 1:
        sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
        body = lab == (int(np.argmax(sizes)) + 1)
    # 〔2026-12-13 Claude 改〕右边每一行：框的黑轮廓线以外一律不要（剩下的白渣都是投影纸）
    for y in range(body.shape[0]):
        xs = np.nonzero(dark[y, half:] & body[y, half:])[0]
        if len(xs):
            body[y, half + xs.max() + 2:] = False
    band = body & ~ndimage.binary_erosion(body, iterations=14)  # 右边外沿一圈里发白的纸渣也去掉
    pale = (mx > 150) & (sat < 0.4)
    band[:, :half] = False
    body &= ~ndimage.binary_dilation(band & pale, iterations=1)
    body = ndimage.binary_opening(body, iterations=1)
    lab, n = ndimage.label(body)                              # 按行裁完会剩几粒孤岛，只留最大那块
    if n > 1:
        body = lab == (int(np.argmax(ndimage.sum(np.ones_like(lab), lab, range(1, n + 1)))) + 1)
    body = ndimage.binary_fill_holes(ndimage.binary_closing(body, iterations=2))   # 裁出来的针眼小洞补上
    soft = ndimage.gaussian_filter(ndimage.binary_erosion(body, iterations=1).astype(np.float64), 1.0)
    shade = ndimage.gaussian_filter(ndimage.shift(body.astype(np.float64), (10, 8), order=0), 6.0) * 0.45   # 〔2026-12-13 Claude 改〕往右下的柔影
    alpha = np.maximum(soft, shade * (1.0 - soft))
    rgb = np.where(body[..., None], c, np.array([40.0, 28.0, 22.0]))   # 框外半透明的地方用深色，不带出纸色白边
    out = np.dstack([np.clip(rgb, 0, 255), alpha * 255.0]).round().astype(np.uint8)
    os.makedirs(os.path.dirname(OUT_PNG), exist_ok=True)
    Image.fromarray(out, "RGBA").save(OUT_PNG, optimize=True)

    # 4) 位置：刻度按 (度数, y) 拟合一条直线
    deg = np.array([d for d, _ in LABELS], float)
    ys = np.array([y for _, y in LABELS], float)
    k, b = np.polyfit(deg, ys, 1)  # y = k*deg + b
    tube_top = merc_top
    mid = (x0 + x1) // 2
    ink = next(y for y in range(230, merc_top) if img[y, mid].max() < 120)   # 管子顶的墨线
    top_glass = ink + 4
    # 〔2026-12-12 Claude 改〕只在管子正下方找红泡（整行找会碰到原图别处的红色）
    bys, bxs = np.nonzero(red[BULB_TOP:900, x0 - 25:x1 + 25])
    bulb_cy = BULB_TOP + (bys.min() + bys.max()) / 2.0
    bulb_r = (bys.max() - bys.min()) / 2.0
    info = {
        "size": [cx1 - cx0, cy1 - cy0],
        "tubeX": x0 - cx0,
        "tubeW": x1 - x0 + 1,
        "y0": round(float(b) - cy0, 1),
        "pxPerDeg": round(-float(k), 3),
        "tubeTop": top_glass - cy0,
        "bulb": [round((x0 + x1) / 2.0 - cx0, 1), round(bulb_cy - cy0, 1), round(bulb_r, 1)],
        "headX": (hx0 + hx1) // 2 - cx0,
        "note": "都是 ui_thermometer.png 里的像素，原点左上。度数 d 的那一行 = y0 - pxPerDeg * d",
    }
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump(info, f, ensure_ascii=False, indent=2)
    print(info, "原图水银顶", merc_top)


if __name__ == "__main__":
    build()
