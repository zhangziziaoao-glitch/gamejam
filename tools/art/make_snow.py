# -*- coding: utf-8 -*-
"""
〔2026-12-12 Claude 新建〕物品栏顶上的积雪（ART_BIBLE 8.1 第 3 条：雪跟室温走，冷时厚、暖了化掉）。
ui_bar.png 自己只在两头有一点雪，这里另画两条压在木框顶上的雪，游戏按室温在两条之间淡入淡出：
  Assets/Art/UI/ui_snow_heavy.png   厚雪：整条盖满，前沿垂下来几处冰溜
  Assets/Art/UI/ui_snow_light.png   薄雪：只剩两头和几小堆
画法和界面图一致：奶白雪、底下一层霜蓝的暗面、深棕断续墨线勾边。
两张都是 1514×96（ui_bar.png 宽的 2 倍），雪落在第 BASE 行上（= 木框顶边），游戏里和物品栏一样宽地画。
用法：python3 tools/art/make_snow.py
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Art", "UI")
W, H = 1514, 96
BASE = 70                      # 雪底（木框顶边）在第几行；要和 UiKit.SnowBase 一致
SS = 3                         # 先画大 3 倍再缩小，边缘不起锯齿

SNOW = np.array([248.0, 249.0, 252.0])
SHADE = np.array([190.0, 207.0, 230.0])
INK = np.array([62.0, 42.0, 30.0])


def bumps(rng, xs, centers, amp, width):
    h = np.zeros_like(xs)
    for c, a, w in zip(centers, amp, width):
        h += a * np.exp(-0.5 * ((xs - c) / w) ** 2)
    return h


def profile(rng, heavy):
    xs = np.arange(W * SS, dtype=np.float64) / SS
    if heavy:
        n = 30
        centers = np.linspace(0, W, n) + rng.uniform(-22, 22, n)
        h = 16.0 + bumps(rng, xs, centers, rng.uniform(10, 26, n), rng.uniform(18, 40, n))
        for gx in rng.uniform(250, W - 250, 2):           # 两处被风吹薄的地方
            h *= 1.0 - 0.7 * np.exp(-0.5 * ((xs - gx) / 30.0) ** 2)
        drape = 5.0 + 2.5 * np.sin(xs / 37.0) ** 2
        for ix in rng.uniform(40, W - 40, 9):              # 垂下来的冰溜
            drape += rng.uniform(8, 16) * np.exp(-0.5 * ((xs - ix) / rng.uniform(4, 7)) ** 2)
    else:
        centers = np.concatenate([[22, 70, 120], [W - 120, W - 70, W - 24], rng.uniform(200, W - 200, 5)])
        amp = np.concatenate([[16, 12, 7], [8, 13, 17], rng.uniform(6, 10, 5)])
        width = np.concatenate([[34, 30, 26], [26, 30, 34], rng.uniform(14, 24, 5)])
        h = 1.6 * bumps(rng, xs, centers, amp, width) - 4.0
        drape = 4.0 + 0.0 * xs
    # 〔2026-12-12 Claude 改〕上沿加一层小疙瘩，不要一条光滑的线（游戏里缩一半显示，细节要画粗）
    fine = ndimage.gaussian_filter1d(rng.normal(0, 1, xs.size), 4 * SS)
    h = h + 4.0 * fine / (np.abs(fine).max() + 1e-9)
    edge = np.minimum(1.0, np.minimum(xs, W - xs) / 18.0)  # 两头收圆
    h = np.clip(h * np.sqrt(np.clip(edge, 0, 1)), 0, BASE - 4)
    drape = np.where(h > 1.5, drape, 0.0)
    return xs, h, drape


def render(heavy, seed):
    rng = np.random.default_rng(seed)
    xs, h, drape = profile(rng, heavy)
    ys = (np.arange(H * SS, dtype=np.float64) / SS)[:, None]
    top = BASE - h[None, :]
    bot = BASE + drape[None, :]
    inside = (ys >= top) & (ys <= bot) & (h[None, :] > 1.5)

    # 上色：越靠下越蓝；朝右下的坡在暗面
    depth = np.clip((ys - top) / np.maximum(1.0, (bot - top)), 0, 1)
    slope = np.gradient(h) * SS
    shade = np.clip(0.55 * depth ** 1.6 + np.clip(-slope[None, :] * 0.9, 0, 0.45) * (depth < 0.5), 0, 0.85)
    shade = ndimage.gaussian_filter(shade, 2.5 * SS)       # 〔2026-12-12 Claude 改〕按列算的坡会出竖条纹，抹匀
    rgb = SNOW[None, None, :] * (1 - shade[..., None]) + SHADE[None, None, :] * shade[..., None]

    # 墨线：上沿断断续续，下沿细一点
    m = inside.astype(np.float64)
    outline = m - ndimage.binary_erosion(inside, iterations=int(3.4 * SS)).astype(np.float64)
    upper = ys < (top + bot) / 2
    noise = ndimage.gaussian_filter1d(rng.uniform(0, 1, W * SS), 9 * SS)
    noise = (noise - noise.min()) / (np.ptp(noise) + 1e-9)
    ink_a = outline * np.where(upper, 0.75 + 0.25 * noise[None, :], 0.6)
    ink_a *= (noise[None, :] > 0.06)                       # 偶尔断开，像手画的

    # 〔2026-12-12 Claude 改〕排线去掉了：缩到游戏里的大小像条形码
    a = np.clip(ink_a, 0, 1)[..., None]
    rgb = rgb * (1 - a) + INK[None, None, :] * a

    # 压在木头上的影子
    shadow = ndimage.gaussian_filter(np.roll(m, int(3 * SS), axis=0), 2 * SS) * (1 - m)
    alpha = np.clip(m + shadow * 0.35, 0, 1)
    rgb = np.where(m[..., None] > 0, rgb, np.array([40.0, 24.0, 14.0]))

    big = np.dstack([rgb, alpha * 255.0]).clip(0, 255).astype(np.uint8)
    img = Image.fromarray(big, "RGBA").resize((W, H), Image.LANCZOS)
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    render(True, 7).save(os.path.join(OUT, "ui_snow_heavy.png"), optimize=True)
    render(False, 11).save(os.path.join(OUT, "ui_snow_light.png"), optimize=True)
    print("ok", OUT)


if __name__ == "__main__":
    main()
