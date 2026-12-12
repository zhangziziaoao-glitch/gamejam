#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
把 AI 出的图往「北欧漫画手绘」拉一把（试验版）。〔2026-12-12 Claude 新建〕

用户 2026-12-12：「现在的画质太像 AI 了」「偏靠我给你发的第一段那种北欧的漫画手绘风」「更加展现你的美术审美和艺术技法」。
目标画法和 T15 第二阶段的新客人图一致（用户给的乌鸦、小熊参考）：粗墨线、暗部密排线、平涂加一层硬边暗部、低饱和、纸的颗粒。

AI 图「像 AI」主要是三样：到处都是细碎的小细节和柔和渐变（像喷枪），线条粗细一样、没有轻重，颜色饱和又干净。
这个脚本按画手的顺序一层层改：
  1. 压平：把细碎的小纹理和渐变抹成一块块平涂（保边滤波），像水粉先铺大色。
  2. 一层硬边暗部：亮度分成「亮 / 中 / 暗」三档，档和档之间是硬边，暗部偏冷、亮部偏暖（北欧冬天的光）。
  3. 降饱和：整体收一点，雪和木头不再发亮发艳。
  4. 墨线：从原图找轮廓（XDoG），暗处的线粗、亮处的线细，线条有一点手抖。
  5. 排线：暗部用斜线密排，最暗的地方再交叉一层，线疏密跟着暗的程度走，每根线长短不一。
  6. 纸：叠一层纸纹和颗粒。

用法：python3 tools/art/stylize.py <输入图> <输出图> [强度 0~1，默认 1]
现在只是试验：先出前后对比给用户看，用户点头了再决定用在哪些图上（房间、窗口、壁炉）。
"""
import sys

import cv2
import numpy as np

INK = np.array([34, 24, 18], np.float32) / 255.0          # 墨色：深褐，不是纯黑
SHADOW_TINT = np.array([0.80, 0.84, 0.98], np.float32)    # 暗部偏冷
LIGHT_TINT = np.array([1.04, 1.00, 0.93], np.float32)     # 亮部偏暖
SATURATION = 0.78                                          # 饱和度留几成


def lum(img):
    return img[..., 0] * 0.299 + img[..., 1] * 0.587 + img[..., 2] * 0.114


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def value_noise(h, w, cell, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((h // cell + 2, w // cell + 2)).astype(np.float32)
    return cv2.resize(small, (w, h), interpolation=cv2.INTER_CUBIC)


def flatten(rgb):
    """1. 压平：两遍保边滤波 + 一遍均值漂移，小纹理没了，大块的形和边还在。"""
    u8 = (rgb * 255).astype(np.uint8)
    bgr = cv2.cvtColor(u8, cv2.COLOR_RGB2BGR)
    small = cv2.resize(bgr, None, fx=0.5, fy=0.5, interpolation=cv2.INTER_AREA)
    small = cv2.pyrMeanShiftFiltering(small, sp=6, sr=16)
    for _ in range(2):
        small = cv2.bilateralFilter(small, 7, 28, 7)
    flat = cv2.resize(small, (bgr.shape[1], bgr.shape[0]), interpolation=cv2.INTER_CUBIC)
    return cv2.cvtColor(flat, cv2.COLOR_BGR2RGB).astype(np.float32) / 255.0


def cel(rgb):
    """2. 亮度分三档、硬边，颜色跟着亮度走；暗部偏冷、亮部偏暖。"""
    L = lum(rgb)[..., None]
    soft = 0.025
    band = 0.30 + 0.36 * smoothstep(0.28 - soft, 0.28 + soft, L) + 0.30 * smoothstep(0.62 - soft, 0.62 + soft, L)
    k = np.clip(band / np.maximum(L, 0.03), 0.4, 1.8)
    out = rgb * (0.55 + 0.45 * k)               # 不全换掉，留一半原来的明暗，免得像贴纸
    shade = 1.0 - smoothstep(0.30, 0.55, L)
    tint = SHADOW_TINT * shade + LIGHT_TINT * (1 - shade)
    return np.clip(out * tint, 0, 1)


def desaturate(rgb, amount):
    L = lum(rgb)[..., None]
    return np.clip(L + (rgb - L) * amount, 0, 1)


def ink_lines(rgb, h, w):
    """4. XDoG 找轮廓；暗处线粗、亮处线细；用低频噪声推一推，线有点手抖。"""
    g = lum(rgb)
    g1 = cv2.GaussianBlur(g, (0, 0), 1.0)
    g2 = cv2.GaussianBlur(g, (0, 0), 1.6)
    d = g1 - 0.98 * g2
    e = 1.0 - smoothstep(-0.020, 0.004, d)      # 1 = 线
    thick = cv2.dilate(e, np.ones((2, 2), np.uint8))
    dark = 1.0 - smoothstep(0.25, 0.6, cv2.GaussianBlur(g, (0, 0), 3))
    e = np.maximum(e * 0.75, thick * dark)       # 暗处用加粗那版
    nx = (value_noise(h, w, 24, 1) - 0.5) * 2.2
    ny = (value_noise(h, w, 24, 2) - 0.5) * 2.2
    xs, ys = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32))
    e = cv2.remap(e.astype(np.float32), xs + nx, ys + ny, cv2.INTER_LINEAR)
    e *= 0.75 + 0.25 * value_noise(h, w, 9, 3)   # 墨有浓有淡
    return np.clip(e, 0, 1)


def hatching(L, h, w):
    """5. 斜线排线：暗多少线就密多少；最暗处交叉一层。每根线断断续续、长短不一。"""
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    jitter = (value_noise(h, w, 16, 4) - 0.5) * 3.0
    spacing = 5.0
    p1 = np.abs(((xs + ys + jitter) / spacing) % 1.0 - 0.5) * 2.0       # 0 在线的中间
    p2 = np.abs(((xs - ys + jitter * 0.7) / (spacing * 1.15)) % 1.0 - 0.5) * 2.0
    breaks = smoothstep(0.30, 0.55, value_noise(h, w, 7, 5))          # 线断开的地方
    Ls = cv2.GaussianBlur(L, (0, 0), 2.0)
    d1 = 1.0 - smoothstep(0.18, 0.42, Ls)     # 第一层斜线从中暗开始
    d2 = 1.0 - smoothstep(0.08, 0.24, Ls)     # 交叉那层只在最暗处
    w1 = 0.10 + 0.30 * d1                     # 越暗线越粗
    w2 = 0.10 + 0.25 * d2
    l1 = (1.0 - smoothstep(w1 * 0.6, w1, p1)) * d1 * breaks
    l2 = (1.0 - smoothstep(w2 * 0.6, w2, p2)) * d2 * breaks
    return np.clip(np.maximum(l1, l2) * 0.55, 0, 1)


def paper(h, w):
    """6. 纸：大块的深浅 + 细颗粒，乘上去。"""
    big = value_noise(h, w, 90, 6)
    fine = np.random.default_rng(7).random((h, w)).astype(np.float32)
    fine = cv2.GaussianBlur(fine, (0, 0), 0.6)
    return (0.95 + 0.04 * big + 0.03 * (fine - 0.5))[..., None]


def stylize(rgb, strength=1.0):
    h, w = rgb.shape[:2]
    flat = flatten(rgb)
    out = cel(flat)
    out = desaturate(out, SATURATION)
    L = lum(out)
    lines = ink_lines(rgb, h, w)
    hatch = hatching(L, h, w)
    ink = np.clip(np.maximum(lines, hatch), 0, 1)[..., None]
    out = out * (1 - ink) + INK * ink
    out = np.clip(out * paper(h, w), 0, 1)
    return np.clip(rgb * (1 - strength) + out * strength, 0, 1)


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    src = cv2.imread(sys.argv[1], cv2.IMREAD_UNCHANGED)
    alpha = src[..., 3:4] if src.shape[2] == 4 else None
    rgb = cv2.cvtColor(src[..., :3], cv2.COLOR_BGR2RGB).astype(np.float32) / 255.0
    strength = float(sys.argv[3]) if len(sys.argv) > 3 else 1.0
    out = stylize(rgb, strength)
    bgr = cv2.cvtColor((out * 255).astype(np.uint8), cv2.COLOR_RGB2BGR)
    if alpha is not None:
        bgr = np.concatenate([bgr, alpha], axis=2)
    cv2.imwrite(sys.argv[2], bgr)
    print("wrote", sys.argv[2])


if __name__ == "__main__":
    main()
