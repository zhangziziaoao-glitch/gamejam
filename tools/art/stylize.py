#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
去 AI 味：把 AI 出的图往原版参考游戏那种手绘画风拉一把。〔2026-12-12 Claude 新建；同日改：用户看了排线版说「AI 的味道稍微淡一点，可以改上面的线条」
「要和原版游戏的画风稍微贴合一点，不要那种非常有 AI 感的强硬的线条」，又发了一张原版游戏截图——原来的「压平 + 三档暗部 + 降饱和 + 冷灰排线」把屋里的暖光洗成冷灰，整套换掉〕

对着原版截图看，那种画风是：颜色低饱和、偏米黄（像旧纸），雪是灰蓝；线是手画的深褐墨线，有轻有重、会抖；
暗部主要靠排线 / 交叉线压，不靠平滑渐变；填色是哑光的平涂，没有亮闪闪的渐变。
AI 图差在：线是数码的——黑、硬、一样粗、一点不抖；渐变太顺太亮；暗部黑得发死。脚本按这个一样样改，构图不动：
  1. 重画线：认出轮廓线，在线底下补出原来的底色，再用「底色压深」上线（木头上深褐、雪上蓝灰、毯子上深红，不再是黑）；
     线的位置用低频噪声推一点点（手抖），浓淡用另一层噪声（笔压）。线还是清楚的，不抹掉——抹掉会发糊。
  2. 颜色：饱和度收一点，往米黄纸色靠一点；黑场提一点。
  3. 平的地方做一次很轻的保边柔化，把太顺的数码渐变和太均匀的小细节收一收，边缘不动。
  4. 暗部加稀疏的褐色斜排线，越暗越密，最暗处交叉一层；线断断续续、长短不一。
  5. 灯和火周围一层很淡的暖光；最后叠米黄纸纹。

用法：python3 tools/art/stylize.py <输入图> <输出图> [强度 0~1，默认 1]
〔2026-12-12 Claude 改〕用户看了房间的前后对比说「不用改了」「感觉 AI 更重」：现有的图保持原样，这个脚本没有用在任何图上，只留着备查。
"""
import sys

import cv2
import numpy as np

LINE_KERNEL = 5          # 多粗以内的暗线算「轮廓线」（像素，按 2000 宽的房间图）
LINE_DARK = 0.40         # 重新上线时，线 = 底色 × 这个数（越小线越深）
LINE_WEIGHT = 0.92       # 线留几成
LINE_WARM = np.array([1.06, 0.95, 0.86], np.float32)   # 线偏暖：深褐，而不是中性的灰黑
WOBBLE = 1.1             # 手抖：线的位置最多推几个像素
SATURATION = 0.84        # 饱和度留几成
PAPER_TONE = np.array([0.95, 0.88, 0.74], np.float32)  # 旧纸的米黄
PAPER_MIX = 0.07         # 往纸色靠几成
BLACK_LIFT = 0.03        # 黑场提多少
SOFTEN = 0.25            # 平的地方保边柔化混几成
HATCH = 0.30             # 暗部排线多浓
HATCH_SPACING = 6.0      # 排线间距（像素，按 2000 宽）
INK = np.array([0.20, 0.13, 0.09], np.float32)         # 排线的墨：深褐
GLOW = 0.10              # 灯火周围的暖光


def lum(img):
    return img[..., 0] * 0.299 + img[..., 1] * 0.587 + img[..., 2] * 0.114


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def value_noise(h, w, cell, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((h // cell + 2, w // cell + 2)).astype(np.float32)
    return cv2.resize(small, (w, h), interpolation=cv2.INTER_CUBIC)


def line_mask(rgb):
    """比周围暗一截的细线（黑帽变换）；粗的大块暗面不算线。"""
    L = lum(rgb)
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (LINE_KERNEL, LINE_KERNEL))
    bh = cv2.morphologyEx(L, cv2.MORPH_BLACKHAT, k)
    return smoothstep(0.04, 0.16, bh)


def under_color(rgb):
    """把细暗线抹掉，补出线下面原来的底色：每个通道做闭运算（暗线被两边的颜色填上），再中值一下去掉台阶。"""
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (LINE_KERNEL, LINE_KERNEL))
    closed = cv2.morphologyEx(rgb, cv2.MORPH_CLOSE, k)
    u8 = (np.clip(closed, 0, 1) * 255).astype(np.uint8)
    return cv2.medianBlur(u8, 3).astype(np.float32) / 255.0


def wobble(img, h, w, seed):
    nx = (value_noise(h, w, 30, seed) - 0.5) * 2 * WOBBLE
    ny = (value_noise(h, w, 30, seed + 1) - 0.5) * 2 * WOBBLE
    xs, ys = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32))
    return cv2.remap(img.astype(np.float32), xs + nx, ys + ny, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)


def grade(rgb):
    L = lum(rgb)[..., None]
    out = L + (rgb - L) * SATURATION
    out = out * (1 - PAPER_MIX) + (out * PAPER_TONE / PAPER_TONE.mean()) * PAPER_MIX
    return np.clip(out * (1 - BLACK_LIFT) + BLACK_LIFT, 0, 1)


def soften(rgb):
    u8 = (np.clip(rgb, 0, 1) * 255).astype(np.uint8)
    bil = cv2.bilateralFilter(u8, 7, 22, 5).astype(np.float32) / 255.0
    return rgb * (1 - SOFTEN) + bil * SOFTEN


def hatching(L, h, w):
    """暗部斜排线：越暗越密越粗，最暗处交叉一层；线断断续续。"""
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    jitter = (value_noise(h, w, 16, 4) - 0.5) * 3.0
    p1 = np.abs(((xs + ys + jitter) / HATCH_SPACING) % 1.0 - 0.5) * 2.0
    p2 = np.abs(((xs - ys + jitter * 0.7) / (HATCH_SPACING * 1.2)) % 1.0 - 0.5) * 2.0
    breaks = smoothstep(0.32, 0.58, value_noise(h, w, 8, 5))
    Ls = cv2.GaussianBlur(L, (0, 0), 3.0)
    d1 = 1.0 - smoothstep(0.16, 0.36, Ls)
    d2 = 1.0 - smoothstep(0.06, 0.20, Ls)
    w1 = 0.12 + 0.22 * d1
    w2 = 0.12 + 0.18 * d2
    l1 = (1.0 - smoothstep(w1 * 0.6, w1, p1)) * d1 * breaks
    l2 = (1.0 - smoothstep(w2 * 0.6, w2, p2)) * d2 * breaks
    return np.clip(np.maximum(l1, l2), 0, 1)


def glow(rgb):
    L = lum(rgb)
    warm = np.clip((rgb[..., 0] - rgb[..., 2]) * 4, 0, 1)
    src = smoothstep(0.62, 0.92, L) * warm
    h, w = L.shape
    blur = cv2.GaussianBlur(src, (0, 0), max(h, w) / 90)
    tint = np.array([1.0, 0.78, 0.48], np.float32)
    return np.clip(rgb + (GLOW * blur)[..., None] * tint, 0, 1)


def paper(h, w):
    big = value_noise(h, w, 90, 6)
    fine = np.random.default_rng(7).random((h, w)).astype(np.float32)
    fine = cv2.GaussianBlur(fine, (0, 0), 0.6)
    return (0.97 + 0.03 * big + 0.03 * (fine - 0.5))[..., None]


def stylize(rgb, strength=1.0):
    h, w = rgb.shape[:2]
    m = line_mask(rgb)
    base = under_color(rgb)
    # 底子：去掉线的底色 → 调色 → 轻柔化
    fill = soften(grade(base))
    # 暗部排线（按原图的明暗）
    hatch = hatching(lum(rgb), h, w) * HATCH
    fill = fill * (1 - hatch[..., None]) + INK * hatch[..., None]
    # 重画线：颜色 = 调过色的底色压深，位置抖一点，浓淡有笔压
    line_col = np.clip(fill * LINE_DARK * LINE_WARM, 0, 1)
    pressure = 0.70 + 0.30 * value_noise(h, w, 36, 11)
    weight = np.clip(wobble(m, h, w, 21) * LINE_WEIGHT * pressure, 0, 1)
    out = fill * (1 - weight[..., None]) + line_col * weight[..., None]
    out = glow(out)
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
