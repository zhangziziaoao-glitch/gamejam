# -*- coding: utf-8 -*-
"""
〔2026-12-12 Claude 新建〕全屏画面（主界面、好结局、坏结局）共用：把画在图上的字拆出来，做成立体浮字；底图补字、锐化。
用户：「结局图清晰还是不够，字体都要有漂浮立体感」「主界面清晰继续优化」。

立体字分两张图（同样大小、同一个位置）：
  字层   正面（原图的飞白纹理 + 上亮下暗）+ 一圈描边 + 往右下堆出来的厚度（侧面）
  影子层 字形糊开的深色影子。游戏里字层上下浮动，影子层不动、跟着字的高低变淡变浓，看着就是字飘在画面上。
"""
import cv2
import numpy as np
from PIL import Image
from scipy import ndimage


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def sharpen(img):
    """底图变清楚：细节锐化（半径小）+ 一点局部对比（半径大），颜色不偏。img 是 0–255 的 float RGB。"""
    out = img.copy()
    blur = cv2.GaussianBlur(out, (0, 0), 1.4)
    out = out + 0.75 * (out - blur)
    blur = cv2.GaussianBlur(out, (0, 0), 28)
    out = out + 0.16 * (out - blur)
    return np.clip(out, 0, 255)


def extract(img, box, mn=(150, 215), sat=(0.18, 0.32), loc=(8, 28), cut=(), min_size=60, warm=None, opening=True, close=0, soften=0.0):
    """
    字的透明度（整张图大小）。字 = 亮、不饱和、比周围亮（loc：减去半径 20 的平均亮度）。cut 里的框不要（装饰、雪花）。
    warm=(a, b)：再要求偏暖白（(R+G)/2 − B 在 a→b 之间渐变），背景是粉、蓝的浅色天空时用。
    opening=False：细笔画的小字不做开运算，不然笔画会断。
    soften=σ：字边先糊一点再收紧，毛边变圆（立体字的厚度沿着边堆，毛边会堆成疙瘩）。
    close=r：笔画里干笔留下的小缝、小洞补上（半径 r 的闭运算 + 填 400 像素以下的洞）。
    """
    h, w = img.shape[:2]
    mx, mnc = img.max(axis=2), img.min(axis=2)
    s = (mx - mnc) / np.maximum(mx, 1.0)
    lum = img.mean(axis=2)
    local = lum - ndimage.gaussian_filter(lum, 20)
    a = smooth(mn[0], mn[1], mnc) * (1.0 - smooth(sat[0], sat[1], s))
    if loc is not None:
        a = a * smooth(loc[0], loc[1], local)
    if warm is not None:
        a = a * smooth(warm[0], warm[1], (img[..., 0] + img[..., 1]) / 2 - img[..., 2])
    keep = np.zeros((h, w), bool)
    x0, y0, x1, y1 = box
    keep[y0:y1, x0:x1] = True
    for cx0, cy0, cx1, cy1 in cut:
        keep[cy0:cy1, cx0:cx1] = False
    core = (a > 0.5) & keep
    if opening:
        core = ndimage.binary_opening(core, iterations=1)
    lab, n = ndimage.label(core)
    sizes = ndimage.sum(np.ones_like(lab), lab, range(1, n + 1))
    big = np.isin(lab, [i + 1 for i, sz in enumerate(sizes) if sz >= min_size])
    near = ndimage.binary_dilation(big, iterations=4)
    a = np.where(near, a, 0.0)
    a = np.clip((a - 0.5) * 1.4 + 0.5, 0.0, 1.0)   # 边收紧
    if close:
        y, x = np.mgrid[-close:close + 1, -close:close + 1]
        solid = ndimage.binary_closing(a > 0.5, structure=(x * x + y * y <= close * close)) & keep
        holes = ndimage.binary_fill_holes(solid) & ~solid
        hl, hn = ndimage.label(holes)
        if hn:
            hs = ndimage.sum(np.ones_like(hl), hl, range(1, hn + 1))
            solid |= np.isin(hl, [i + 1 for i, sz in enumerate(hs) if sz < 400])
        a = np.maximum(a, cv2.GaussianBlur(solid.astype(np.float32), (0, 0), 0.8))
        near = near | solid
    if soften:
        a = np.clip((cv2.GaussianBlur(a.astype(np.float32), (0, 0), soften) - 0.5) * 2.2 + 0.5, 0, 1).astype(np.float64)
    return a, near


def fill_holes(img, mask, radius=9):
    """把字的位置用周围补上。"""
    hole = ndimage.binary_dilation(mask, iterations=3).astype(np.uint8) * 255
    return cv2.inpaint(np.clip(img, 0, 255)[..., ::-1].astype(np.uint8), hole, radius, cv2.INPAINT_TELEA)[..., ::-1].astype(np.float64)


def shift(a, dx, dy):
    m = np.float32([[1, 0, dx], [0, 1, dy]])
    return cv2.warpAffine(a.astype(np.float32), m, (a.shape[1], a.shape[0]), flags=cv2.INTER_LINEAR)


def render_text(text, font_path, size, box, canvas=(1080, 1920), tracking=0):
    """
    〔2026-12-12 Claude 新建〕用字体重新排一行字（原图的小字太糊、太细，抠出来做立体会糊成一团）。
    字排在 box（x0, y0, x1, y1）的正中，返回整张画布大小的透明度。
    """
    from PIL import ImageDraw, ImageFont
    font = ImageFont.truetype(font_path, size)
    widths = [font.getbbox(ch)[2] - font.getbbox(ch)[0] if ch.strip() else size // 3 for ch in text]
    advance = [font.getlength(ch) + tracking for ch in text]
    total = sum(advance) - tracking
    im = Image.new("L", (canvas[1], canvas[0]), 0)
    d = ImageDraw.Draw(im)
    x0, y0, x1, y1 = box
    x = (x0 + x1) / 2 - total / 2
    asc, desc = font.getmetrics()
    y = (y0 + y1) / 2 - (asc + desc) / 2
    for ch, adv in zip(text, advance):
        d.text((x, y), ch, font=font, fill=255)
        x += adv
    del widths
    return np.asarray(im).astype(np.float64) / 255.0


def build3d(img, a, face, rim, side, depth=8, rim_px=2, shadow_alpha=0.6, shadow_blur=11, pad=None):
    """
    立体字。face / rim / side 是颜色（RGB）：正面、描边、侧面（厚度）。depth = 厚度几像素（往右下）。
    返回 (字层 RGBA, 影子层 RGBA, 框 (x, y, w, h))，两张图一样大、摆在同一个框。
    """
    h, w = a.shape
    face, rim, side = (np.asarray(c, np.float64) for c in (face, rim, side))
    # 正面：暖白 × 原图明暗（留住飞白），上沿提亮、下沿压暗 = 有起伏；img=None（用字体排的字）就不加纹理
    if img is None:
        tex = np.ones((h, w, 1))
    else:
        lum = img.mean(axis=2) / 255.0
        tex = np.clip(0.86 + 0.14 * (lum - 0.8) / 0.2, 0.8, 1.04)[..., None]
    top = np.clip(a - shift(a, 0, 3), 0, 1)[..., None]
    bottom = np.clip(a - shift(a, 0, -3), 0, 1)[..., None]
    face_rgb = face * tex * (1 + 0.16 * top - 0.14 * bottom)
    # 描边：字外面一圈
    ring = np.clip(ndimage.grey_dilation(a, size=(2 * rim_px + 1, 2 * rim_px + 1)), 0, 1)
    # 厚度：一层层往右下挪，越往后越暗
    ext = np.zeros_like(a)
    ext_rgb = np.zeros((h, w, 3))
    for k in range(depth, 0, -1):
        layer = shift(ring, 0.55 * k, 0.9 * k)
        t = k / depth
        col = side * (1.0 - 0.35 * t)
        ext_rgb = col * layer[..., None] + ext_rgb * (1 - layer[..., None])
        ext = layer + ext * (1 - layer)
    # 叠：厚度 → 描边 → 正面
    rgb, alpha = ext_rgb, ext
    rgb = rim * ring[..., None] + rgb * (1 - ring[..., None])
    alpha = ring + alpha * (1 - ring)
    rgb = face_rgb * a[..., None] + rgb * (1 - a[..., None])
    alpha = a + alpha * (1 - a)
    # 影子：整块字形（含厚度）糊开
    sh = np.clip(cv2.GaussianBlur(alpha.astype(np.float32), (0, 0), shadow_blur), 0, 1) * shadow_alpha

    if pad is None:
        pad = shadow_blur * 3 + depth + 10
    ys, xs = np.nonzero(np.maximum(alpha, sh) > 0.01)
    x0, y0 = max(0, xs.min() - pad), max(0, ys.min() - pad)
    x1, y1 = min(w, xs.max() + 1 + pad), min(h, ys.max() + 1 + pad)
    text = np.dstack([np.clip(rgb, 0, 255), alpha * 255]).round().astype(np.uint8)[y0:y1, x0:x1]
    shadow = np.dstack([np.zeros((h, w, 3)) + np.array([22, 14, 12]), sh * 255]).round().astype(np.uint8)[y0:y1, x0:x1]
    return Image.fromarray(text, "RGBA"), Image.fromarray(shadow, "RGBA"), (int(x0), int(y0), int(x1 - x0), int(y1 - y0))
