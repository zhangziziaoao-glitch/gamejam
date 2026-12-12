#!/usr/bin/env python3
"""物品图抠图：用户给的物资图（豆包生成，纸底 + 墨线 + 投影 + 左上角字 + 右下角水印）→ 游戏里的 512×512 透明底图标。
〔2026-12-12 Claude 新建〕用户：「物品贴图全部更改，并且标注每个替换什么名字」。

用法：python3 -B tools/art/cut_items.py   （原图在 Art_Source/items/，输出到 Assets/Art/Items/）

做法：东西都有一圈墨线。用黑帽变换只找细的暗线（投影的芯再黑也是一大片，不算），闭合缺口后把圈里面填满 = 东西本身；
左上角的字、右下角水印不要；圈外面挨着东西的投影留下，但只给一半不透明（用户：「影子可以变淡保留」）。
输出：东西居中，长边占 82%，和原来的图标一样大。每样两张：<名字>.png 带淡影子（摆着、在格子里），
<名字>_drag.png 不带影子（鼠标拖着走的时候），两张位置大小完全一样。
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image
from scipy import ndimage

SRC = "Art_Source/items"
DST = "Assets/Art/Items"
SIZE = 512
FILL = 0.82
DARK = 48
SHADOW_ALPHA = 0.5     # 投影留一半深（用户：影子变淡保留）

# 原图文件名 → 游戏文件名（ItemId：Wood Charcoal Fruit Nut Mushroom Tea Fish Meat；item_ = 生的 / 原样，cooked_ = 烤熟 / 煮好）
MAP = {
    "wood_raw": "item_wood",
    "charcoal_raw": "item_charcoal",
    "fruit_raw": "item_fruit",
    "fruit_cooked": "cooked_fruit",
    "nut_raw": "item_nut",
    "nut_cooked": "cooked_nut",
    "mushroom_raw": "item_mushroom",
    "mushroom_cooked": "cooked_mushroom",
    "tea_raw": "item_tea",          # 茶叶
    "tea_cooked": "cooked_tea",     # 茶水（茶叶在壁炉里煮）
    "fish_raw": "item_fish",
    "fish_cooked": "cooked_fish",
    "meat_raw": "item_meat",
    "meat_cooked": "cooked_meat",
}


def disk_se(r):
    y, x = np.mgrid[-r:r + 1, -r:r + 1]
    return x * x + y * y <= r * r


def cutout(rgb, dark_body=False):
    h, w, _ = rgb.shape
    lum = rgb.astype(np.float32).mean(axis=2)
    # 墨线是细线，投影是一大片：黑帽变换只留下比周围暗、又细的东西（投影的芯再黑也不算）
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (17, 17))
    blackhat = cv2.morphologyEx(lum, cv2.MORPH_BLACKHAT, k)
    ink = ((blackhat > 45) & (lum < 120)) | (lum < DARK)   # 底边墨线贴着投影时黑帽看不出来，特别黑的也算
    ink[: int(h * 0.24), : int(w * 0.62)] = False     # 左上角的字
    ink[int(h * 0.9):, int(w * 0.7):] = False          # 右下角水印
    lab, n = ndimage.label(ink, structure=np.ones((3, 3)))
    if n == 0:
        raise ValueError("没找到墨线")
    sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
    keep = np.isin(lab, np.nonzero(sizes >= sizes.max() * 0.08)[0] + 1)   # 墨线断成几段时，大段都要
    best = None
    for r in (5, 9, 15, 25):   # 墨线有缺口：逐步加大闭合，直到圈里填满
        c = cv2.morphologyEx(keep.astype(np.uint8), cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (r, r))) > 0
        shape = ndimage.binary_fill_holes(c)
        if best is None or shape.sum() > best.sum() * 1.3:
            best = shape
    if not dark_body:
        # 投影的芯：特别黑、又粗（墨线最粗也就十来像素，塞不下直径 17 的圆）、贴在外边上的那块 = 影子，扣掉；
        # 不往外扩、扣完不再填洞，免得把墨线和东西本身扣掉（木炭本身就黑，跳过）
        thick = ndimage.binary_opening(lum < DARK, structure=disk_se(8))
        tl, tn = ndimage.label(thick)
        edge = best & ~ndimage.binary_erosion(best, iterations=3)
        for i in range(1, tn + 1):
            m = tl == i
            if (m & edge).any():
                best = best & ~m
    shape = ndimage.binary_opening(best, structure=disk_se(6))   # 去掉贴在边上的细丝影子
    # 开运算也会削掉叶子、果柄这种细的：削掉的部分里，整块不暗的加回来（影子丝是暗的）
    cutoff, nc = ndimage.label(best & ~shape)
    for i in range(1, nc + 1):
        m = cutoff == i
        if lum[m].mean() > 95 and ndimage.binary_dilation(m, iterations=2)[shape].any():
            shape |= m
    lab2, n2 = ndimage.label(shape)
    if n2 > 1:
        s2 = ndimage.sum(np.ones_like(lab2), lab2, range(1, n2 + 1))
        shape = lab2 == (int(np.argmax(s2)) + 1)
    obj = cv2.GaussianBlur(shape.astype(np.float32), (0, 0), 0.9)
    # 〔2026-12-12 Claude 改〕用户：「影子可以变淡保留」。东西外面、和纸底颜色差得多、挨着东西的那片 = 投影，留下但只给一半不透明
    f = rgb.astype(np.float32)
    paper = np.median(np.concatenate([f[:, :30].reshape(-1, 3), f[:, -30:].reshape(-1, 3)]), axis=0)
    plum = paper.mean()
    dark = np.clip((plum - lum) / plum, 0, 1)
    near = ndimage.binary_dilation(shape, structure=disk_se(5), iterations=20) & ~shape
    near[: int(h * 0.24), : int(w * 0.62)] = False
    near[int(h * 0.9):, int(w * 0.7):] = False
    cand = near & (dark > 0.12)
    sl, sn = ndimage.label(cand)
    touch = ndimage.binary_dilation(shape, iterations=3)
    keep_s = np.zeros_like(cand)
    for i in range(1, sn + 1):
        m = sl == i
        if (m & touch).any() and m.sum() > 200:
            keep_s |= m
    # 叶子轮廓没封口时会落到这里：偏绿的是东西本身（影子都是红褐、灰的），改回不透明
    green = keep_s & (f[..., 1] > f[..., 0] + 6) & (f[..., 1] > f[..., 2] + 6)
    gl, gn = ndimage.label(ndimage.binary_closing(green, iterations=2))
    for i in range(1, gn + 1):
        m = gl == i
        if m.sum() > 400:
            shape = shape | ndimage.binary_fill_holes(m)
            keep_s = keep_s & ~m
    obj = cv2.GaussianBlur(shape.astype(np.float32), (0, 0), 0.9)
    sh = cv2.GaussianBlur((keep_s * np.clip(dark * 1.4, 0, 1)).astype(np.float32), (0, 0), 2.0) * SHADOW_ALPHA
    return obj, np.maximum(obj, sh * (1 - obj))


def square(rgb, a, box=None):
    """东西居中放进 512×512。box 给了就用同一个框（带影子和不带影子两张对得上）。"""
    if box is None:
        ys, xs = np.nonzero(a > 0.05)
        box = (ys.min(), ys.max() + 1, xs.min(), xs.max() + 1)
    y0, y1, x0, x1 = box
    im = Image.fromarray(rgb[y0:y1, x0:x1]).convert("RGBA")
    im.putalpha(Image.fromarray((a[y0:y1, x0:x1] * 255).astype(np.uint8)))
    s = SIZE * FILL / max(im.size)
    im = im.resize((max(1, round(im.size[0] * s)), max(1, round(im.size[1] * s))), Image.LANCZOS)
    out = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    out.alpha_composite(im, ((SIZE - im.size[0]) // 2, (SIZE - im.size[1]) // 2))
    return out, box


def bag_grid():
    """〔2026-12-12 Claude 新建〕背包格子界面（用户给的图，3×3 格）：白底抠掉，左下角「背包格子UI」字和右下角水印去掉，原大小存。"""
    rgb = np.asarray(Image.open(os.path.join(SRC, "bag_grid.jpg")).convert("RGB")).copy()
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)
    lum = f.mean(axis=2)
    bg = (lum > 236) & (np.ptp(f, axis=2) < 22)          # 白底
    bg |= (lum > 185) & (f[..., 2] < f[..., 1] - 12) & (f[..., 0] > 200)   # 包外面一圈浅黄边
    fg = ~bg
    fg[int(h * 0.92):, : int(w * 0.36)] = False          # 左下角的字
    fg[int(h * 0.95):, int(w * 0.7):] = False            # 右下角水印
    lab, n = ndimage.label(fg)
    sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
    shape = ndimage.binary_fill_holes(lab == int(np.argmax(sizes)) + 1)   # 格子里的浅色也是包的一部分
    a = cv2.GaussianBlur(shape.astype(np.float32), (0, 0), 0.8)
    ys, xs = np.nonzero(shape)
    im = Image.fromarray(rgb[ys.min():ys.max() + 1, xs.min():xs.max() + 1]).convert("RGBA")
    im.putalpha(Image.fromarray((a[ys.min():ys.max() + 1, xs.min():xs.max() + 1] * 255).astype(np.uint8)))
    im.save("Assets/Art/UI/ui_bag_grid.png")
    print("bag_grid -> Assets/Art/UI/ui_bag_grid.png", im.size, "格子左上角原图坐标", (xs.min(), ys.min()))


def main():
    only = sys.argv[1:]
    if not only or "bag_grid" in only:
        bag_grid()
    for src, dst in MAP.items():
        if only and src not in only:
            continue
        rgb = np.asarray(Image.open(os.path.join(SRC, src + ".jpg")).convert("RGB"))
        obj, full = cutout(rgb, dark_body=(src == "charcoal_raw"))
        im, box = square(rgb, full)
        im.save(os.path.join(DST, dst + ".png"))
        # 〔2026-12-12 Claude 新建〕用户：「影子保留，但是鼠标拖动的时候没有」→ 再存一张不带影子的，位置大小和带影子的一样
        square(rgb, obj, box)[0].save(os.path.join(DST, dst + "_drag.png"))
        print(src, "->", dst + ".png", dst + "_drag.png")


if __name__ == "__main__":
    main()
