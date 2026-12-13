# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕左上角状态栏：用户给的整块木框图（挂历 + 火柴盒 + 横梁 + 三块原木切片）→ 游戏底图。
用户：「擦掉火柴字样，用这一版」。

输入：Art_Source/ui/hud_panel_src.jpg（1280×720，米色纸底，右下角有水印）
输出：
  Assets/Art/UI/ui_hud_panel.png   木框整块，透明底。会变的字都擦掉了（游戏里写）：
                                   挂历上的「5 天」「再撑 5 天开春」、火柴盒标签上的「火柴 5/8」、三块切片上的数字和图标
                                   （用户：「ui小图标替换」→ 游戏里画 icon_heart / icon_flame / icon_crystal）；「冬至后」保留。火柴不擦：游戏里按剩几根，
                                   一行行盖上「新火柴」或「烧过的火柴」那一条（都从这张图自己身上取）。
  Assets/Art/UI/ui_hud_panel.json  上面这些东西在 ui_hud_panel.png 里的位置（像素，原点左上），DayHud 照这个画
用法：python3 tools/art/cut_hud_panel.py
"""
import json
import os
import sys

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cut_ui  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Art_Source", "ui", "hud_panel_src.jpg")
OUT_PNG = os.path.join(ROOT, "Assets", "Art", "UI", "ui_hud_panel.png")
OUT_JSON = os.path.join(ROOT, "Assets", "Art", "UI", "ui_hud_panel.json")

CROP = (58, 10, 1226, 702)      # 木框连雪，原图坐标
SCALE = 0.6                     # 游戏里只画 470 宽左右，原图太大
# 以下都是原图坐标
DARK_TEXT = [(340, 548, 458, 596),           # 切片「44.0°」
             (586, 548, 626, 596),           # 「3」
             (774, 548, 834, 596)]           # 「34」
CAL_TEXT = [(366, 212, 498, 308), (340, 312, 496, 345)]   # 挂历「5 天」「再撑 5 天开春」：整块按纸色补（字的灰边也带走）
ICONS = [(368, 484, 424, 542), (580, 486, 630, 552), (770, 488, 838, 548)]   # 切片上画的心 / 火苗 / 冰晶：用户要换成我们的小图标，整块补掉
LABEL = (616, 210, 748, 334)    # 火柴盒红标签里面（「火柴 5/8」是浅色字）
WATERMARK = (1062, 656, 1262, 704)
MATCH_X = (768, 978)            # 火柴盒内盒左右
MATCH_Y = [218, 237, 256, 276, 295, 314, 333, 353]   # 8 根火柴各自的中线（前 5 根原图是新的，后 3 根烧过）
MATCH_H = 19.2
ALIVE_ROW, BURNT_ROW = 0, 6     # 拿哪一行当「新火柴」「烧过的」的样子
CAL_DAY = (405, 262)            # 天数写在哪（中心）
CAL_TIAN = (468, 280)           # 「天」字
CAL_SUB = (419, 332)            # 「再撑 N 天开春」
LABEL_TEXT = (682, 272)         # 标签里写「5 / 8」
DISCS = [(400, 540, 80), (605, 542, 80), (802, 542, 80)]   # 体温、炉火、冰晶：圆心、半径
DISC_NUM_Y = 572


def build():
    img = np.asarray(Image.open(SRC).convert("RGB")).copy()
    f = img.astype(np.float32)
    lum = f.mean(axis=2)
    mx, mn = f.max(axis=2), f.min(axis=2)
    h, w = lum.shape

    mask = np.zeros((h, w), np.uint8)
    for x0, y0, x1, y1 in DARK_TEXT:                         # 深色字
        mask[y0:y1, x0:x1] |= (lum[y0:y1, x0:x1] < 150).astype(np.uint8)
    for x0, y0, x1, y1 in CAL_TEXT:
        mask[y0:y1, x0:x1] |= (lum[y0:y1, x0:x1] < 228).astype(np.uint8)
    for x0, y0, x1, y1 in ICONS:
        mask[y0:y1, x0:x1] = 1
    x0, y0, x1, y1 = LABEL                                   # 红标签上的浅色字
    mask[y0:y1, x0:x1] |= (f[y0:y1, x0:x1, 1] > 140).astype(np.uint8)
    mask = cv2.dilate(mask, np.ones((5, 5), np.uint8))
    x0, y0, x1, y1 = WATERMARK                               # 水印（白字 + 灰描边）整块补
    wm = np.zeros((h, w), np.uint8)
    wm[y0:y1, x0:x1] = (((mn[y0:y1, x0:x1] > 200) | ((lum[y0:y1, x0:x1] < 150) & (mx[y0:y1, x0:x1] - mn[y0:y1, x0:x1] < 30)))).astype(np.uint8)
    mask |= cv2.dilate(wm, np.ones((5, 5), np.uint8))
    img = cv2.inpaint(img[..., ::-1].copy(), mask * 255, 6, cv2.INPAINT_TELEA)[..., ::-1]

    cx0, cy0, cx1, cy1 = CROP
    rgb = np.ascontiguousarray(img[cy0:cy1, cx0:cx1])
    g = rgb.astype(np.float32)
    snow = (g.min(axis=2) > 190) & (g.max(axis=2) - g.min(axis=2) < 26)   # 木框四角的雪：别当纸抠掉
    snow = cv2.morphologyEx(snow.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)) > 0
    n, lab, st, _ = cv2.connectedComponentsWithStats(snow.astype(np.uint8), connectivity=8)
    keep = np.zeros_like(snow)
    for i in range(1, n):
        if st[i, cv2.CC_STAT_AREA] >= 400:
            keep |= lab == i
    bg = cut_ui.paper_mask(rgb) & ~keep
    im = cut_ui.to_rgba(rgb, scale=SCALE, bg_override=bg)
    im.save(OUT_PNG, optimize=True)

    def P(x, y):
        return [round((x - cx0) * SCALE, 1), round((y - cy0) * SCALE, 1)]

    info = {
        "size": [im.width, im.height],
        "calDay": P(*CAL_DAY), "calTian": P(*CAL_TIAN), "calSub": P(*CAL_SUB),
        "calRect": P(312, 128) + [round(214 * SCALE, 1), round(226 * SCALE, 1)],
        "labelText": P(*LABEL_TEXT),
        "matchX": [P(MATCH_X[0], 0)[0], P(MATCH_X[1], 0)[0]],
        "matchY": [P(0, y)[1] for y in MATCH_Y],
        "matchH": round(MATCH_H * SCALE, 2),
        "aliveRow": ALIVE_ROW, "burntRow": BURNT_ROW,
        "matchHeadX": P(940, 0)[0],
        "discs": [P(x, y) + [round(r * SCALE, 1)] for x, y, r in DISCS],
        "iconCenters": [P((a + c) / 2, (b + d) / 2) for a, b, c, d in ICONS],
        "discNumY": P(0, DISC_NUM_Y)[1],
        "note": "ui_hud_panel.png 里的像素，原点左上。DayHud 的 Hud* 常数照这里填",
    }
    with open(OUT_JSON, "w", encoding="utf-8") as fp:
        json.dump(info, fp, ensure_ascii=False, indent=2)
    print(json.dumps(info, ensure_ascii=False))


if __name__ == "__main__":
    build()
