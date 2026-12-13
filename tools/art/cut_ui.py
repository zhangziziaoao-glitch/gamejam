#!/usr/bin/env python3
"""把 ui_kit_v1.jpg（用户定的界面画风）切成游戏里用的界面图。〔2026-12-12 Claude 新建〕

用法：python3 tools/art/cut_ui.py <ui_kit_v1.jpg> [输出目录，默认 Assets/Art/UI]

输出（都是透明底 PNG，纸底抠掉，阴影统一重画）：
  ui_board.png   带雪的木框告示板，里面的字擦掉了。九宫格用：边框宽见 BOARD_BORDER（按输出像素）。
                 用在：客人名牌、便签、按钮、价签。
  ui_bar.png     8 格物品栏。第 1 格的十字镐换成空格，右下角豆包水印擦掉。格子位置见 BAR_SLOTS。
  ui_scroll.png  卷轴小图标（「小单子」收起时的按钮）。
  ui_badge.png   圆形角标，里面的数字擦掉了（写按键提示用，例如「Esc」「1」）。
  〔2026-12-12 Claude 改〕下面三个是道具图标（用户：「设置」那块木牌太突兀，换成图里的齿轮；背包太单调）：
  ui_gear.png    齿轮：设置按钮。
  ui_bag.png     带雪的挎包：挂在物品栏左头，表示这一排是包里的东西。
  ui_book.png    书和放大镜：日记 / 图鉴按钮备用。
  〔2026-12-12 Claude 新建〕日夜转盘（用户：放到屏幕中上方，等比缩小；指针跟着今天做了几件事转）：
  ui_daydial.png       〔2026-12-13 Claude 改〕不再由这里出，见 tools/art/cut_daydial.py（下面三行是旧图的说明，daydial() 留着备查）
  ui_daydial.png       转盘整张，原图大小，不裁；画死的指针擦掉了（游戏里按进度画指针）
  ui_daydial_cap.png   指针顶上的铜扣（画在指针上面）
  ui_daydial_knob.png  指针末端的圆头
  指针转轴、长度见 DIAL_PIVOT / DIAL_KNOB（减去 DIAL_BOX 左上角 = ui_daydial.png 里的像素）。
  〔2026-12-12 Claude 新建〕icon_*.png：图上其余道具，原图大小抠成透明底存档（用户：「发给你的每一个物品都归到 git 库里」）。

切的位置是对着原图量的；换图后重新量一遍。
"""
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageFilter

SCALE = 0.5            # 原图太大：统一缩到一半
SHADOW_OFFSET = 5      # 重画的投影：往右下偏几像素（输出像素）
SHADOW_BLUR = 4
SHADOW_ALPHA = 0.30

# 原图里的位置（x0, y0, x1, y1）
BOARD_BOX = (978, 90, 1410, 488)
BOARD_TEXT = (1036, 168, 1350, 440)          # 字和分隔线都在这个框里
BOARD_KEEP = [(1290, 392, 1356, 452)]         # 右下角卷起的纸角：不擦
BAR_BOX = (38, 1260, 1527, 1500)
BAR_SLOT0 = (78, 1304, 228, 1460)            # 第 1 格（连内圈墨线）
BAR_PITCH = 178.4
BAR_WATERMARK = (1262, 1446, 1452, 1508)     # 水印压着的下框：用左边 3 格（535 像素）那段下框盖掉
BAR_RIGHT_CAP = 1452                         # 这条线往右整段用左端木框左右翻过来盖（水印压到了右端）
BAR_MIRROR = 1555                            # 左右翻：x' = BAR_MIRROR - x（让第 1 格内框 81 对上第 8 格内框 1474）
SCROLL_BOX = (838, 84, 992, 268)
BADGE_BOX = (387, 82, 449, 144)
BADGE_TEXT_R = 18                            # 角标中心半径多少以内是数字
BADGE_R = 30                                 # 角标外圈半径（外面是信封，抠掉）
GEAR_BOX = (500, 80, 682, 262)               # 〔2026-12-12 Claude 新建〕齿轮
BAG_BOX = (62, 326, 282, 512)                # 〔2026-12-12 Claude 新建〕带雪的挎包
BOOK_BOX = (92, 1006, 292, 1208)             # 〔2026-12-12 Claude 新建〕书和放大镜
DIAL_BOX = (395, 548, 1345, 800)             # 〔2026-12-12 Claude 新建〕日夜转盘
DIAL_PIVOT = (881.7, 585.0, 19.5)            # 指针转轴（铜扣）圆心和半径，原图坐标
DIAL_KNOB = (836.7, 681.7, 16.0)             # 指针末端圆头
ICONS = {                                     # 〔2026-12-12 Claude 新建〕名字: (框, 是否保留分开的小块——雨点、光芒、风)
    "hatface": ((96, 92, 258, 220), False),
    "envelope": ((268, 92, 452, 214), False),
    "heart": ((400, 374, 545, 500), False),
    "drop": ((620, 360, 712, 500), False),
    "stomach": ((780, 370, 910, 490), False),
    "camera": ((96, 570, 278, 718), False),
    "chestnut": ((86, 780, 278, 950), False),
    "w_rain": ((414, 846, 566, 1000), True),
    "w_snow": ((580, 846, 726, 1000), True),
    "w_storm": ((754, 846, 906, 1000), True),
    "w_sun": ((928, 852, 1068, 990), True),
    "w_wind": ((1084, 872, 1228, 980), True),
    "w_blizzard": ((1230, 864, 1406, 982), True),
    "pickaxe": ((404, 1040, 576, 1230), False),
    "sickle": ((604, 1040, 776, 1230), False),
    "axe": ((794, 1040, 956, 1230), False),
    "hammer": ((974, 1044, 1116, 1224), False),
    "basket": ((1134, 1030, 1288, 1200), False),
}
ICON_ERASE = {"hatface": (222.0, 118.0, 24.0), "envelope": (418.0, 113.0, 31.0)}  # 数字角标（圆心、半径）：先补成纸再抠

# 输出图上的九宫格边框（左、上、右、下，输出像素）和格子位置（0~1，相对 ui_bar.png）
BOARD_BORDER = (26, 40, 74, 62)              # 右、下含投影；右下角卷起的纸角整个在角块里，不会被拉伸


def paper_mask(rgb, shadow_is_paper=True):
    """和纸差不多颜色、并且连着图边的像素 = 背景。投影（偏灰的暗纸色）也算背景。"""
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)
    border = np.concatenate([f[0], f[-1], f[:, 0], f[:, -1]])
    paper = np.median(border, axis=0)
    dist = np.sqrt(((f - paper) ** 2).sum(axis=2))
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV).astype(np.float32)
    sat = hsv[..., 1] / 255.0
    val = hsv[..., 2] / 255.0
    pv = paper.max() / 255.0
    shadowish = (sat < 0.30) & (val > 0.45) & (val < pv + 0.02)
    cand = ((dist < 34) | (shadowish & shadow_is_paper)).astype(np.uint8)  # 〔2026-12-12 Claude 改〕可以不认投影（雪云）
    n, labels = cv2.connectedComponents(cand, connectivity=4)
    edge = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))) - {0}
    bg = np.isin(labels, list(edge))
    # 背景里夹着的小岛（纸纹斑点）也算背景
    fg = (~bg).astype(np.uint8)
    n2, lab2, stats, _ = cv2.connectedComponentsWithStats(fg, connectivity=8)
    for i in range(1, n2):
        if stats[i, cv2.CC_STAT_AREA] < 60:
            bg[lab2 == i] = True
    return bg


def keep_main(alpha):
    """只留最大的那块和贴着它的碎块（雪团）；旁边别的图标漏进来的杂点去掉。"""
    fg = (alpha > 0).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(fg, connectivity=8)
    if n <= 2:
        return alpha
    big = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    x, y, w, h = stats[big, :4]
    x0, y0, x1, y1 = x - 4, y - 4, x + w + 4, y + h + 4
    for i in range(1, n):
        if i == big:
            continue
        ix, iy, iw, ih = stats[i, :4]
        inside = ix >= x0 and iy >= y0 and ix + iw <= x1 and iy + ih <= y1
        if not inside or stats[i, cv2.CC_STAT_AREA] < 25:
            alpha[lab == i] = 0
    return alpha


def cut(rgb, box):
    x0, y0, x1, y1 = box
    return np.ascontiguousarray(rgb[y0:y1, x0:x1])


def to_rgba(rgb, scale=SCALE, extra_bg=None, keep_all=False, shadow_is_paper=True, bg_override=None):
    bg = paper_mask(rgb, shadow_is_paper) if bg_override is None else bg_override   # 〔2026-12-13 Claude 改〕便签图要先把雪从纸底里扣出来

    if extra_bg is not None:  # 〔2026-12-12 Claude 改〕不连着图边、但也是纸的地方（齿轮中间的孔）
        bg = bg | extra_bg
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    alpha = cv2.erode(alpha, np.ones((2, 2), np.uint8))       # 去掉一圈纸色毛边
    if not keep_all:  # 〔2026-12-12 Claude 改〕天气图标的雨点、光芒是分开的小块，不能只留最大那块
        alpha = keep_main(alpha)
    im = Image.fromarray(rgb).convert("RGBA")
    im.putalpha(Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(0.7)))
    if scale != 1:
        im = im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)
    return add_shadow(im)


def add_shadow(im):
    pad = SHADOW_OFFSET + SHADOW_BLUR * 2
    out = Image.new("RGBA", (im.width + pad, im.height + pad), (0, 0, 0, 0))
    a = im.split()[3].point(lambda v: int(v * SHADOW_ALPHA))
    sh = Image.new("RGBA", im.size, (20, 12, 6, 0))
    sh.putalpha(a)
    layer = Image.new("RGBA", out.size, (0, 0, 0, 0))
    layer.alpha_composite(sh, (SHADOW_OFFSET, SHADOW_OFFSET))
    layer = layer.filter(ImageFilter.GaussianBlur(SHADOW_BLUR))
    out.alpha_composite(layer)
    out.alpha_composite(im)
    return out


def inpaint(rgb, mask, radius=4):
    return cv2.inpaint(rgb, mask.astype(np.uint8) * 255, radius, cv2.INPAINT_TELEA)


def board(kit):
    rgb = cut(kit, BOARD_BOX).copy()
    bx, by = BOARD_BOX[0], BOARD_BOX[1]
    x0, y0, x1, y1 = [v - o for v, o in zip(BOARD_TEXT, (bx, by, bx, by))]
    region = rgb[y0:y1, x0:x1]
    lum = cv2.cvtColor(region, cv2.COLOR_RGB2GRAY).astype(np.float32)
    local = cv2.GaussianBlur(lum, (0, 0), 9)
    ink = (lum < local - 18) | (lum < 120)                     # 字、圆点、分隔线、箭头
    mask = np.zeros(rgb.shape[:2], bool)
    mask[y0:y1, x0:x1] = ink
    for kx0, ky0, kx1, ky1 in BOARD_KEEP:
        mask[ky0 - by:ky1 - by, kx0 - bx:kx1 - bx] = False
    mask = cv2.dilate(mask.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    rgb = inpaint(rgb, mask, 6)
    # 擦过的地方纸纹会糊：轻轻加回一点颗粒
    noise = np.random.default_rng(3).normal(0, 3.0, rgb.shape).astype(np.float32)
    m3 = np.repeat(mask[..., None], 3, axis=2)
    rgb = np.where(m3, np.clip(rgb.astype(np.float32) + noise, 0, 255), rgb).astype(np.uint8)
    return to_rgba(rgb)


def bar(kit):
    rgb = kit.copy()
    # 第 1 格的十字镐：用第 2 格的空格盖掉
    x0, y0, x1, y1 = BAR_SLOT0
    dx = round(BAR_PITCH)
    rgb[y0:y1, x0:x1] = kit[y0:y1, x0 + dx:x1 + dx]
    # 水印压着右下的下框和右端：下框用左边 3 格那段盖，右端用左端翻过来盖（木框每格一样，看不出接缝）
    wx0, wy0, wx1, wy1 = BAR_WATERMARK
    dx3 = round(BAR_PITCH * 3)
    rgb[wy0:wy1, wx0:wx1] = kit[wy0:wy1, wx0 - dx3:wx1 - dx3]
    bx0, by0, bx1, by1 = BAR_BOX
    src = rgb.copy()                                          # 第 1 格已经换成空格的那份
    for x in range(BAR_RIGHT_CAP, bx1):
        sx = BAR_MIRROR - x
        rgb[by0:by1, x] = src[by0:by1, sx] if sx >= bx0 else src[by0:by1, bx1 - 1]
    return to_rgba(cut(rgb, BAR_BOX))


def bar_slots():
    """8 格的内框，相对 ui_bar.png（不含投影）的 0~1 坐标。"""
    bx0, by0, bx1, by1 = BAR_BOX
    w, h = bx1 - bx0, by1 - by0
    x0, y0, x1, y1 = BAR_SLOT0
    out = []
    for i in range(8):
        sx = x0 + BAR_PITCH * i
        out.append(((sx - bx0) / w, (y0 - by0) / h, (x1 - x0) / w, (y1 - y0) / h))
    return out


def badge(kit):
    rgb = cut(kit, BADGE_BOX).copy()
    h, w, _ = rgb.shape
    yy, xx = np.mgrid[0:h, 0:w]
    cx, cy = w / 2, h / 2
    lum = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
    mask = ((xx - cx) ** 2 + (yy - cy) ** 2 < BADGE_TEXT_R ** 2) & (lum < 170)
    mask = cv2.dilate(mask.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    rgb = inpaint(rgb, mask, 4)
    circle = ((xx - cx) ** 2 + (yy - cy) ** 2 < BADGE_R ** 2).astype(np.uint8) * 255
    im = Image.fromarray(rgb).convert("RGBA")
    im.putalpha(Image.fromarray(circle).filter(ImageFilter.GaussianBlur(0.8)))
    return add_shadow(im)


def gear(kit):
    """〔2026-12-12 Claude 新建〕齿轮：中间的圆孔里是纸，也要挖空（paper_mask 只认连着图边的纸）。"""
    rgb = cut(kit, GEAR_BOX)
    h, w, _ = rgb.shape
    f = rgb.astype(np.float32)
    yy, xx = np.mgrid[0:h, 0:w]
    cx, cy = w / 2.0, h / 2.0
    paperish = (f.min(axis=2) > 185) & (np.abs(f[..., 0] - f[..., 2]) < 70)
    hole = paperish & ((xx - cx) ** 2 + (yy - cy) ** 2 < (0.16 * w) ** 2)
    n, lab = cv2.connectedComponents(hole.astype(np.uint8))
    if n > 1:
        sizes = [(lab == i).sum() for i in range(1, n)]
        hole = lab == (1 + int(np.argmax(sizes)))
        hole = cv2.dilate(hole.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    return to_rgba(rgb, extra_bg=hole)


def disk(h, w, cx, cy, r):  # 〔2026-12-12 Claude 新建〕
    yy, xx = np.mgrid[0:h, 0:w]
    return (xx - cx) ** 2 + (yy - cy) ** 2 <= r * r


def daydial(kit):
    """
    〔2026-12-12 Claude 改〕日夜转盘：整张不裁（用户：等比例缩小），但指针要跟着实际进度转（用户：「要根据实际指针变化」），
    所以擦掉画死的细杆和圆头（连它往右下投的影子），铜扣和圆头另存两张小图，游戏里画指针。
    返回 (转盘, 铜扣, 圆头)。
    """
    x0, y0 = DIAL_BOX[0], DIAL_BOX[1]
    rgb = cut(kit, DIAL_BOX).copy()
    h, w, _ = rgb.shape
    px, py, pr = DIAL_PIVOT[0] - x0, DIAL_PIVOT[1] - y0, DIAL_PIVOT[2]
    kx, ky, kr = DIAL_KNOB[0] - x0, DIAL_KNOB[1] - y0, DIAL_KNOB[2]

    def piece(cx, cy, r):
        b = int(np.ceil(r)) + 2
        sub = rgb[int(cy) - b:int(cy) + b + 1, int(cx) - b:int(cx) + b + 1].copy()
        sh, sw, _ = sub.shape
        m = disk(sh, sw, cx - (int(cx) - b), cy - (int(cy) - b), r).astype(np.float32)
        m = cv2.GaussianBlur(m, (0, 0), 0.8)
        im = Image.fromarray(sub).convert("RGBA")
        im.putalpha(Image.fromarray((m * 255).astype(np.uint8)))
        return im

    cap = piece(px, py, pr)
    knob = piece(kx, ky, kr)

    # 要擦的：细杆（左右各 10 像素）+ 圆头 + 往右下的影子；铜扣不擦（游戏里铜扣原样盖在上面，木框不会断）
    yy, xx = np.mgrid[0:h, 0:w]
    vx, vy = kx - px, ky - py
    L = np.hypot(vx, vy)
    t = ((xx - px) * vx + (yy - py) * vy) / (L * L)
    dist = np.abs((xx - px) * vy - (yy - py) * vx) / L
    hand = ((t > 0) & (t < 1) & (dist < 10)) | disk(h, w, kx, ky, kr + 5)
    shadow = np.roll(np.roll(hand, 9, axis=0), 7, axis=1)
    hand = (hand | shadow) & ~disk(h, w, px, py, pr - 1)

    # 夜空还是地：地是一道弧，在圆头左右没被擦的列里找分界，拟合抛物线
    f = rgb.astype(np.float32)
    ground = (f[..., 2] > 150) & (f[..., 0] > 120) & (f[..., 2] >= f[..., 0] - 5)   # 星星、月亮偏黄，不算地
    ground3 = ground & np.roll(ground, -1, axis=0) & np.roll(ground, -2, axis=0)      # 连着三行才算地平线
    xs, ys = [], []
    for x in range(max(0, int(kx) - 70), min(w, int(kx) + 70)):
        if abs(x - kx) < kr + 14:
            continue
        col = ground3[:, x] & ~hand[:, x]
        rows = np.nonzero(col[int(ky) - 40:int(ky) + 40])[0]
        if rows.size:
            xs.append(x)
            ys.append(int(ky) - 40 + rows[0])
    arc = np.poly1d(np.polyfit(xs, ys, 2)) if len(xs) >= 10 else np.poly1d([ky])
    cls = yy >= arc(xx)

    # 从左边同一片天/地整块搬纹理过来（沿地平线弧平移，分界对得上），比算平均色自然；搬不到的再往左
    fill = rgb.copy()
    todo = hand.copy()
    for d in (52, 80, 110):
        ys_, xs_ = np.nonzero(todo)
        sx = xs_ - d
        sy = np.round(ys_ + arc(sx) - arc(xs_)).astype(int)
        ok = (sx >= 0) & (sy >= 0) & (sy < h)
        ok[ok] &= ~hand[sy[ok], sx[ok]]
        src = f[sy[ok], sx[ok]]
        ok[ok] &= ~(src[:, 0] > src[:, 2] + 10)   # 不搬月亮、星星
        fill[ys_[ok], xs_[ok]] = rgb[sy[ok], sx[ok]]
        todo[ys_[ok], xs_[ok]] = False
    edge = cv2.dilate(hand.astype(np.uint8), np.ones((3, 3), np.uint8)) & ~cv2.erode(hand.astype(np.uint8), np.ones((7, 7), np.uint8))
    clean = inpaint(fill, edge, 5)
    return to_rgba(clean, scale=1), cap, knob


def icons(kit):
    """〔2026-12-12 Claude 新建〕图上其余道具：数字角标先补成纸，再按原图大小抠。"""
    src = kit.copy()
    for name, (cx, cy, r) in ICON_ERASE.items():
        h, w, _ = src.shape
        m = disk(h, w, cx, cy, r + 2)
        src = inpaint(src, m.astype(np.uint8), 6)
    out = {}
    for name, (box, keep_all) in ICONS.items():
        rgb = cut(src, box)
        if name == "w_blizzard":
            out["icon_" + name + ".png"] = color_to_alpha(rgb)
            continue
        extra = enclosed_paper(rgb) if name == "basket" else None  # 提手圈里夹着的一块纸
        # 雪云的暗部是浅灰，会被当成投影抠掉：这一个不认投影
        im = to_rgba(rgb, scale=1, keep_all=keep_all, extra_bg=extra, shadow_is_paper=name != "w_snow")
        out["icon_" + name + ".png"] = im
    return out


def enclosed_paper(rgb):
    """〔2026-12-12 Claude 新建〕被图标圈在里面、和纸一个颜色的一大块（篮子提手圈里）。"""
    f = rgb.astype(np.float32)
    paper = np.median(np.concatenate([f[0], f[-1], f[:, 0], f[:, -1]]), axis=0)
    near = (np.sqrt(((f - paper) ** 2).sum(axis=2)) < 28).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(near, connectivity=4)
    out = np.zeros(near.shape, bool)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 120:
            out |= lab == i
    return out


def color_to_alpha(rgb):
    """〔2026-12-12 Claude 新建〕又细又浅的笔画（暴风雪的风线）：按和纸色差多少算透明度，颜色反算回去，浅线不会被抠没。"""
    f = rgb.astype(np.float32)
    paper = np.median(np.concatenate([f[0], f[-1], f[:, 0], f[:, -1]]), axis=0)
    a = np.clip((paper - f).max(axis=2) / 110.0, 0, 1)
    a[a < 0.12] = 0
    c = np.clip((f - paper * (1 - a[..., None])) / np.maximum(a[..., None], 1e-3), 0, 255)
    im = Image.fromarray(np.dstack([c, a * 255]).astype(np.uint8), "RGBA")
    return add_shadow(im)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    src = sys.argv[1]
    out_dir = sys.argv[2] if len(sys.argv) > 2 else "Assets/Art/UI"
    os.makedirs(out_dir, exist_ok=True)
    kit = np.asarray(Image.open(src).convert("RGB"))
    outs = {
        "ui_board.png": board(kit),
        "ui_bar.png": bar(kit),
        "ui_scroll.png": to_rgba(cut(kit, SCROLL_BOX)),
        "ui_badge.png": badge(kit),
        "ui_gear.png": gear(kit),   # 〔2026-12-12 Claude 新建〕
        "ui_bag.png": to_rgba(cut(kit, BAG_BOX)),
        "ui_book.png": to_rgba(cut(kit, BOOK_BOX)),
    }
    # 〔2026-12-13 Claude 改〕转盘换成用户新给的长条图，改由 tools/art/cut_daydial.py 出图；这里不再出，免得重跑时把新图盖掉
    outs.update(icons(kit))
    for name, im in outs.items():
        im.save(os.path.join(out_dir, name))
        print("wrote", name, im.size)
    print("bar slots (x, y, w, h 0~1, 不含投影):")
    for s in bar_slots():
        print("  %.4f, %.4f, %.4f, %.4f" % s)
    print("board border (l, t, r, b):", BOARD_BORDER)


if __name__ == "__main__":
    main()
