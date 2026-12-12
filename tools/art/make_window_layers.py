#!/usr/bin/env python3
"""窗口第一视角拆成前后好几层，做出空间的叠加感。〔2026-12-12 Claude 新建〕

用户 2026-12-12：「要大概的空间感，把窗台和外面的风景分离」「要凸显空间的叠加感，不要全都是平面」。
只用现有的 view_window_bg.png / view_window_frame.png 拆、补，不新画人物和家具（view_window_bg.png 是原图，永远不改）。

用法：python3 tools/art/make_window_layers.py   （在仓库根目录跑）

坐标：「画面像素」= 窗框图的像素（864×486 正好铺满画面）。窗框整体往上挪 FRAME_SHIFT 像素，
腾出画面下方给加深的窗台台面。每层输出成同样大小的画布（画面四周各多 MARGIN 像素，留给视差移动），
GreyboxSceneBuilder 把它们都放在画面正中、同一个缩放，所以这里画在哪，游戏里就在哪。

从远到近（WindowSill 按这个顺序给视差）：
  view_window_far.png     远处的松林：从原图窗洞里取，四周镜像补边，放大一点，虚化、蒙一层冷雾
  view_window_ground.png  林子前面的雪地（同一块图的下半截，不虚化）：和松林错开移动
  （排队的客人站在雪地上，WindowSill 画）
  view_window_drift.png   一道雪堆，挡住排队客人的下半身
  （窗口前的客人，WindowSill 画）
  view_window_frame.png   窗框和墙：形状和光影取原图，画法重画成和台面一套（顺纹抹掉碎刮痕、墨线、木纹、纸纹），往上挪 FRAME_SHIFT〔2026-12-12 Claude 改〕
  view_window_sill.png    加深的窗台台面：手画的旧木板（透视收向窗口）、木纹、木节、钉子、中间一条红织毯、后沿吹进来的雪〔2026-12-12 Claude 改〕
  view_window_light.png   窗口投在台面上的光（白色，游戏里按屋外的光染色：白天亮、夜里几乎没有）
  view_shadow.png         货放在台面上的影子
"""
import math
import os

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

VIEW_DIR = "Assets/Art/Views"
W, H = 864, 486                 # 画面像素
MARGIN = 48                     # 四周多画多少（视差移动用）
FRAME_SHIFT = 96                # 窗框往上挪多少（要和 GreyboxSceneBuilder 的 FrameShiftPx 一致）

# 原图（窗框图坐标）里窗洞的范围
OPEN_L, OPEN_R, OPEN_T, OPEN_B = 236, 590, 111, 421
LAND_BOX = (284, 160, 586, 420)     # 原图里干净的风景（左下角有一丛叶子，从 284 开始避开）
LAND_PAD = (30, 20)                 # 左右、上镜像补边
LAND_SCALE = 1.25
LAND_TOP = -16                      # 放大后的风景顶边在画面的哪一行
FOREST_BASE_SRC = 266               # 原图里林子脚下那一行：往下是雪地层
GROUND_FADE = 22                    # 雪地层顶边渐隐多少像素

DRIFT_Y = 236                       # 雪堆顶边大概在画面哪一行（排队客人的胸口以下藏在后面）
DRIFT_SRC = (300, 330, 586, 420)    # 雪堆的雪取原图窗外近处这块雪地

SILL_TOP = 369                      # 台面后沿在画面哪一行（盖住原来窗台木板的前脸）
VANISH_X = 413                      # 透视中心（窗洞正中）
SILL_WOOD = np.array([132, 100, 108], np.float32)  # 〔2026-12-12 Claude 改〕木板底色：和窗框原图同一个偏紫褐的调子，稍暖一点
SILL_INK = np.array([40, 26, 34], np.float32)      # 板缝、后沿的墨线
SILL_VY = 120                       # 〔2026-12-12 Claude 新建〕木板透视线的消失点在画面哪一行（窗洞正中上方）
SILL_PLANK = 118                    # 底边上每块板多宽
SILL_RUG_HALF = 168                 # 织毯在底边上的半宽
SILL_RUG = np.array([122, 60, 58])         # 织毯：旧红
SILL_RUG_STRIPE = np.array([196, 172, 146])  # 织毯条纹、花纹、穗子：旧米白
# 〔2026-12-12 Claude 新建〕窗框重画用（窗框图像素坐标）
FRAME_VERT = [(136, 52, 240, 472), (584, 52, 694, 472)]   # 竖纹：两根立柱和窗洞两侧
FRAME_ISO = [                                              # 不顺纹抹：两根撑杆、木栓、上面的小窗、窗台上的叶子
    [(276, 140), (290, 146), (242, 226), (226, 226), (226, 214)],
    [(548, 138), (562, 134), (612, 200), (600, 214)],
    [(586, 168), (618, 160), (624, 176), (592, 236), (582, 236)],
    [(276, 106), (558, 106), (552, 164), (282, 164)],
    [(232, 322), (296, 322), (296, 424), (232, 424)],
]
FRAME_SMEAR = 9.0                                          # 顺纹抹多长（像素）


def canvas():
    return Image.new("RGBA", (W + 2 * MARGIN, H + 2 * MARGIN), (0, 0, 0, 0))


def at(x, y):
    """画面像素 → 画布像素。"""
    return int(round(x + MARGIN)), int(round(y + MARGIN))


def landscape(bg):
    x0, y0, x1, y1 = LAND_BOX
    a = np.asarray(bg.convert("RGB"))[y0:y1, x0:x1]
    px, pt = LAND_PAD
    a = np.pad(a, ((pt, 0), (px, px), (0, 0)), mode="reflect")
    im = Image.fromarray(a)
    im = im.resize((round(im.width * LAND_SCALE), round(im.height * LAND_SCALE)), Image.LANCZOS)
    left = (OPEN_L + OPEN_R) / 2 - im.width / 2
    return im, left


def far_and_ground(bg):
    land, left = landscape(bg)
    # 远处：虚化 + 冷雾（越远越淡、越蓝）
    far = land.filter(ImageFilter.GaussianBlur(1.8))
    fog = Image.new("RGB", far.size, (196, 206, 230))
    far = Image.blend(far, fog, 0.22)
    out_far = canvas()
    out_far.paste(far, at(left, LAND_TOP))

    # 雪地：同一张图林子脚下往下那截，清楚一点，顶边渐隐
    base = (FOREST_BASE_SRC - LAND_BOX[1] + LAND_PAD[1]) * LAND_SCALE
    g = land.convert("RGBA")
    alpha = np.zeros((g.height, g.width), np.uint8)
    rows = np.arange(g.height)
    ramp = np.clip((rows - base) / GROUND_FADE, 0, 1)
    alpha[:] = (ramp[:, None] * 255).astype(np.uint8)
    g.putalpha(Image.fromarray(alpha))
    g = g.filter(ImageFilter.GaussianBlur(0.5))
    out_ground = canvas()
    out_ground.alpha_composite(g, at(left, LAND_TOP))
    print("林子脚下在画面第 %.0f 行，雪堆顶边第 %d 行" % (LAND_TOP + base, DRIFT_Y))
    return out_far, out_ground


def drift(bg):
    """一道雪堆：几个鼓包连成的顶边，雪的质感取原图窗外近处的雪地（带蓝影和脚印），顶上一圈亮边和细墨线。"""
    cw, ch = W + 2 * MARGIN, H + 2 * MARGIN
    x0, y0, x1, y1 = DRIFT_SRC
    src = np.asarray(bg.convert("RGB"))[y0:y1, x0:x1].astype(np.float32)
    src = np.concatenate([src, src[:, ::-1]], axis=1)
    sh_, sw = src.shape[:2]
    rng = np.random.default_rng(7)
    xs = np.arange(cw, dtype=np.float32) - MARGIN
    # 顶边：几个高斯鼓包取最高的那个，像一个个堆起来的雪包
    top = np.full(cw, DRIFT_Y + 10.0, np.float32)
    for cx in np.linspace(-MARGIN, W + MARGIN, 9) + rng.uniform(-25, 25, 9):
        hgt = rng.uniform(8, 16)
        wid = rng.uniform(38, 70)
        top = np.minimum(top, DRIFT_Y + 10 - hgt * np.exp(-((xs - cx) / wid) ** 2))
    top = top + 1.0 * np.sin(xs / 5.3)                        # 一点点毛边
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)
    t = yy - MARGIN - top[None, :]                             # 顶边往下多少像素
    u = (xx * 0.9) % sw
    v = np.clip(t * 0.8 + 8, 0, sh_ - 1)
    tex = cv2.remap(src, u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR)
    # 体积：顶上一圈亮边；亮边下面一道蓝灰的影子（雪包往下弯过去），再往下慢慢转蓝灰
    rim = np.clip(1 - t / 5, 0, 1)[..., None]
    band = (np.exp(-((t - 12) / 7) ** 2))[..., None]
    face = np.clip(t / 70, 0, 1)[..., None]
    blue = np.array([150, 160, 200], np.float32)
    col = tex * (1 - 0.35 * rim) + 255 * 0.35 * rim
    col = col * (1 - 0.20 * band) + blue * 0.20 * band
    col = col * (1 - 0.22 * face) + blue * 0.22 * face
    out = np.zeros((ch, cw, 4), np.float32)
    out[..., :3] = col
    out[..., 3] = np.clip(t + 1, 0, 1) * 255                   # 顶边一像素软边
    im = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")
    # 顶边细墨线（和房间里的雪一样有描边，淡一点：它在窗外，离得远）
    S = 4
    line = Image.new("RGBA", (cw * S, ch * S), (0, 0, 0, 0))
    pts = [((x + MARGIN) * S, (y + MARGIN) * S) for x, y in zip(xs[::3], top[::3])]
    ImageDraw.Draw(line).line(pts, fill=(96, 96, 140, 120), width=int(1.1 * S), joint="curve")
    im.alpha_composite(line.resize((cw, ch), Image.LANCZOS))
    return im


def frame_redraw(bg, old_frame):
    """
    窗框和墙重画〔2026-12-12 Claude 新建：用户说新柜台和上面的窗框「两者相差太大」，窗框那种满是碎白点、碎刮痕的质感太扎眼，要一起修〕。
    不新画结构：形状、木头的位置、光影都取原图（view_window_bg.png，不动它），只把「画法」改成和柜台同一套：
      1. 先去掉碎白点（中值），再顺着木头的走向抹（墙上的圆木横着抹、两根立柱竖着抹）：碎刮痕被抹成顺纹的长丝理，
         木头之间的缝是顺着走向的，抹不掉，留下来；撑杆、上面的小窗、叶子不抹，只做一遍保边柔化。
      2. 墨线：从抹过的图里找「比周围暗一截的细线」（木缝、轮廓），去掉零碎的小点，按柜台的墨色画回去。
      3. 木纹：和柜台一样的暗色细长木纹，顺着木头走，雪和亮处不画。
      4. 和柜台一样：靠窗那头偏冷、离窗远的墙偏暖一点（屋里的火）；最后叠同一层纸纹。
    透明度用现在的窗框图（cut_assets.py 抠的窗洞），颜色每次都从原图重新算，所以这一步跑几遍结果都一样。
    """
    rgb = np.asarray(bg.convert("RGB")).astype(np.float32)
    alpha = np.asarray(old_frame)[..., 3].copy()
    h, w = rgb.shape[:2]
    rng = np.random.default_rng(31)

    # 区域：竖纹（两根立柱和窗洞两侧）、不抹（撑杆、小窗、叶子），其余横纹
    vert_im = Image.new("L", (w, h), 0)
    dv = ImageDraw.Draw(vert_im)
    for box in FRAME_VERT:
        dv.rectangle(box, fill=255)
    iso_im = Image.new("L", (w, h), 0)
    di = ImageDraw.Draw(iso_im)
    for poly in FRAME_ISO:
        di.polygon(poly, fill=255)
    iso = cv2.dilate((np.asarray(iso_im) > 0).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(np.float32)
    vert = (np.asarray(vert_im) > 0).astype(np.float32) * (1 - iso)
    horiz = (1 - vert) * (1 - iso)

    # 1. 去碎白点，再顺纹抹
    u8 = np.clip(rgb, 0, 255).astype(np.uint8)
    clean = cv2.medianBlur(u8, 3)
    clean = cv2.bilateralFilter(clean, 7, 30, 5).astype(np.float32)

    def masked_blur(img, m, sx, sy):
        num = cv2.GaussianBlur(img * m[..., None], (0, 0), sigmaX=sx, sigmaY=sy)
        den = cv2.GaussianBlur(m, (0, 0), sigmaX=sx, sigmaY=sy)[..., None]
        return num / np.maximum(den, 1e-4)

    hb = masked_blur(clean, horiz, FRAME_SMEAR, 0.7)
    vb = masked_blur(clean, vert, 0.7, FRAME_SMEAR)
    ib = cv2.GaussianBlur(cv2.medianBlur(u8, 5), (0, 0), 0.8).astype(np.float32)   # 保边滤波会把锯齿边压成色块，这里用中值 + 一点点糊
    out = hb * horiz[..., None] + vb * vert[..., None] + ib * iso[..., None]
    out = out * 0.82 + clean * 0.18                 # 留一点原来的笔触，不要抹成塑料

    # 2. 墨线：比周围暗一截的细线
    L = out @ np.array([0.299, 0.587, 0.114], np.float32) / 255.0
    close = cv2.morphologyEx(L, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
    bh = close - L
    ink = np.clip((bh - 0.05) / 0.10, 0, 1)
    n, lab, stats, _ = cv2.connectedComponentsWithStats((ink > 0.35).astype(np.uint8), 8)
    keep = np.zeros(n, bool)
    keep[1:] = stats[1:, cv2.CC_STAT_AREA] >= 40
    ink *= keep[lab]
    # 木头之间的缝：顺着木头走向找「谷」（横木找上下方向的谷，立柱找左右方向的谷），画成一道干脆的墨线，和柜台的板缝一样
    Ls = cv2.GaussianBlur(L, (0, 0), 1.6)
    vy = np.maximum(cv2.Sobel(Ls, cv2.CV_32F, 0, 2, ksize=5), 0)
    vx = np.maximum(cv2.Sobel(Ls, cv2.CV_32F, 2, 0, ksize=5), 0)
    valley = vy * horiz + vx * vert
    seam = np.clip((valley - 0.45) / 0.35, 0, 1) * (L < 0.45)   # 阈值取横木区里最「谷」的 3% 左右
    n, lab, stats, _ = cv2.connectedComponentsWithStats((seam > 0.3).astype(np.uint8), 8)
    keep = np.zeros(n, bool)
    longest = np.maximum(stats[:, cv2.CC_STAT_WIDTH], stats[:, cv2.CC_STAT_HEIGHT])
    keep[1:] = longest[1:] >= 24                     # 只要长的缝，碎的不要
    seam *= keep[lab]
    ink = np.maximum(ink, seam)
    ink = cv2.GaussianBlur(ink, (0, 0), 0.6)
    out = out * (1 - 0.8 * ink[..., None]) + SILL_INK * 0.8 * ink[..., None]

    # 3. 木纹：慢慢变化的场顺着木头拉长，取它的等高线当木纹（线宽按梯度归一，大概 1 像素）
    def grain(cell_along, cell_across, horizontal):
        if horizontal:
            small = rng.random((h // cell_across + 3, w // cell_along + 3)).astype(np.float32)
        else:
            small = rng.random((h // cell_along + 3, w // cell_across + 3)).astype(np.float32)
        f = cv2.resize(small, (w, h), interpolation=cv2.INTER_CUBIC) * 4.0
        gy, gx = np.gradient(f)
        gm = np.sqrt(gx * gx + gy * gy) + 1e-4
        dist = np.abs((f % 1.0) - 0.5) / gm
        return 1 - np.clip((dist - 0.35) / 0.6, 0, 1)

    gl = grain(220, 10, True) * horiz + grain(220, 10, False) * vert
    Lo = out @ np.array([0.299, 0.587, 0.114], np.float32) / 255.0
    wood = np.clip((0.62 - Lo) / 0.2, 0, 1)        # 雪和亮处不画
    gl *= wood * 0.32
    out = out * (1 - gl[..., None])                # 往暗里压（墙本身就暗，混一个固定颜色会变成亮线）

    # 4. 冷暖 + 纸纹
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dx = np.abs(xx - VANISH_X) / (w * 0.5)
    t = np.clip(dx, 0, 1)[..., None]
    warm = np.array([1.05, 1.0, 0.92], np.float32)
    cool = np.array([0.96, 0.99, 1.05], np.float32)
    out *= cool * (1 - t) + warm * t
    paper = cv2.GaussianBlur(rng.random((h, w)).astype(np.float32), (0, 0), 0.7)
    out *= (0.96 + 0.08 * (paper - 0.5))[..., None]

    res = np.dstack([np.clip(out, 0, 255), alpha.astype(np.float32)]).astype(np.uint8)
    return Image.fromarray(res, "RGBA")


def sill(frame):
    """
    加深的窗台台面〔2026-12-12 Claude 改：用户说柜台「太粗糙了」——原来是拿窗台木纹拉伸铺的，糊、没有板缝和厚度。改成按手绘的路子一笔笔画〕：
      - 木板顺着视线往窗口那边收（透视消失点在窗洞正中上方），一块块深浅、冷暖略有不同，像真的旧木板拼起来；
      - 板缝是墨线（近处粗、远处细，有一点手抖），缝边一道受光的亮线；
      - 每块板上手画木纹（顺着板子走的长曲线）和几个杏仁形木节；板子中间磨亮、靠缝发暗，有一点鼓起来的体积；
      - 每块板顺着透视有自己的深浅丝理和一些暗色细刮痕；多数板中间有一道横的对接缝（位置错开），缝两边各两颗钉；
      - 靠窗的后沿：一道墨线 + 贴墙的接触阴影 + 从窗缝吹进来的一点雪；每块板后头两颗钉子；
      - 中间铺一条旧的红色织毯（深色包边、横条纹、折线花纹、后头的穗子），货就摆在毯子上；毯子底下不画板缝；
      - 冷暖：靠窗那头被雪光照得偏冷，近处被屋里的火照得偏暖；越往近处越暗，两个前角用斜线排暗部（和新客人图同一种排线），最后叠纸纹。
      - 半透明的笔画都先画在单独的透明层再叠上去（PIL 直接画半透明线会把台面「挖洞」，后面的雪透出来像下雨）；台面最后整块不透明。
    颜色和窗框原图同一个偏紫褐的调子：游戏里台面和窗框都按屋里的光染色，染完还是一家人。
    """
    S = 3                                   # 超采样，墨线干净
    cw, ch = W + 2 * MARGIN, H + 2 * MARGIN
    big = Image.new("RGBA", (cw * S, ch * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(big)
    rng = np.random.default_rng(23)
    top = SILL_TOP                          # 画面像素
    bottom = H + MARGIN                     # 画到画布底
    vx, vy = VANISH_X, SILL_VY
    left, right = -MARGIN, W + MARGIN

    def P(x, y):
        return ((x + MARGIN) * S, (y + MARGIN) * S)

    def along(x_bottom, y):
        """底边 x = x_bottom 的那条透视线，在第 y 行的 x。"""
        t = (y - vy) / (bottom - vy)
        return vx + (x_bottom - vx) * t

    # 板缝在底边的位置（底边上每块板约 SILL_PLANK 宽，左右各多一块免得视差露边）
    seams = list(np.arange(vx - SILL_PLANK * 6.5, vx + SILL_PLANK * 7, SILL_PLANK))
    seams = [x + rng.uniform(-10, 10) for x in seams]

    # 1. 木板底色：每块板深浅、冷暖略有不同
    for i in range(len(seams) - 1):
        a, b = seams[i], seams[i + 1]
        c = SILL_WOOD + rng.normal(0, 1, 3) * np.array([7, 6, 6]) + rng.uniform(-10, 10)
        poly = [P(along(a, top), top), P(along(b, top), top), P(b, bottom), P(a, bottom)]
        d.polygon(poly, fill=tuple(int(v) for v in np.clip(c, 0, 255)) + (255,))

    # 2. 木纹：顺着板子走的长曲线；3. 木节
    grain = Image.new("RGBA", big.size, (0, 0, 0, 0))
    g = ImageDraw.Draw(grain)
    for i in range(len(seams) - 1):
        a, b = seams[i], seams[i + 1]
        for k in range(int(rng.integers(5, 8))):
            u = rng.uniform(0.08, 0.92)
            amp = rng.uniform(0.01, 0.05)
            freq = rng.uniform(1.5, 4.0)
            ph = rng.uniform(0, 6.3)
            s0, s1 = rng.uniform(0, 0.4), rng.uniform(0.6, 1.0)
            pts = []
            for j in range(48):
                s = s0 + (s1 - s0) * j / 47
                y = top + (bottom - top) * s
                uu = u + amp * math.sin(ph + freq * s * 6.28)
                xa, xb = along(a, y), along(b, y)
                pts.append(P(xa + (xb - xa) * uu, y))
            dark = SILL_WOOD * rng.uniform(0.48, 0.66)
            width = max(1, int(S * rng.uniform(0.8, 1.6)))
            g.line(pts, fill=tuple(int(v) for v in dark) + (int(rng.uniform(110, 190)),), width=width, joint="curve")
        if rng.random() < 0.35:
            s = rng.uniform(0.3, 0.9)
            y = top + (bottom - top) * s
            xa, xb = along(a, y), along(b, y)
            cx = xa + (xb - xa) * rng.uniform(0.3, 0.7)
            rw = (xb - xa) * rng.uniform(0.04, 0.07)
            rh = rw * (1.3 + 1.2 * s)        # 木节顺着木纹拉长（杏仁形），远处压扁
            for r in range(2):
                k = 1 + r * 0.8
                g.ellipse((P(cx - rw * k, y - rh * k)[0], P(cx - rw * k, y - rh * k)[1],
                           P(cx + rw * k, y + rh * k)[0], P(cx + rw * k, y + rh * k)[1]),
                          outline=tuple(int(v) for v in SILL_WOOD * 0.5) + (150 - r * 35,), width=max(1, int(S * 1.0)))
            g.ellipse((P(cx - rw * 0.5, y - rh * 0.5)[0], P(cx - rw * 0.5, y - rh * 0.5)[1],
                       P(cx + rw * 0.5, y + rh * 0.5)[0], P(cx + rw * 0.5, y + rh * 0.5)[1]),
                      fill=tuple(int(v) for v in SILL_WOOD * 0.45) + (190,))
    big.alpha_composite(grain)

    # 2b. 木头的丝理：顺着透视走的长条深浅（每块板自己的），再撒很多短短的刮痕，和窗框原图那种毛糙的笔触接上
    arr = np.asarray(big).astype(np.float32)
    hh, ww = arr.shape[:2]
    yy, xx = np.mgrid[0:hh, 0:ww].astype(np.float32)
    yv = yy / S - MARGIN
    xv = xx / S - MARGIN
    t = np.clip((yv - vy) / (bottom - vy), 0.05, None)
    xb = vx + (xv - vx) / t                     # 这一点顺着透视线落到底边的 x
    sv = np.clip((yv - top) / (bottom - top), 0, 1)
    streak_src = rng.random((24, 900)).astype(np.float32)
    streak_src = cv2.GaussianBlur(streak_src, (0, 0), 0.8)
    mx = ((xb + 400) / 2.2).astype(np.float32)
    my = (sv * 23).astype(np.float32)
    streak = cv2.remap(streak_src, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    arr[..., :3] *= (0.86 + 0.24 * streak)[..., None]
    # 每块板中间被手和货磨得亮一点、两边靠缝的地方暗一点，板子就有了一点鼓起来的体积
    sx = np.array(seams, np.float32)
    idx = np.clip(np.searchsorted(sx, xb) - 1, 0, len(sx) - 2)
    uu = (xb - sx[idx]) / (sx[idx + 1] - sx[idx])
    sheen = 1.0 + 0.07 * np.cos((uu - 0.5) * math.pi * 2) * (0.5 + 0.5 * sv)
    arr[..., :3] *= sheen[..., None]
    big = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    # 半透明的笔画都画在单独的透明层上再叠上去：PIL 直接往图上画半透明的线是「写进去」不是「叠上去」，台面上会漏出一个个洞（后面的雪透出来，看着像下雨）
    scr_layer = Image.new("RGBA", big.size, (0, 0, 0, 0))
    scr = ImageDraw.Draw(scr_layer)
    for i in range(len(seams) - 1):
        a, b = seams[i], seams[i + 1]
        for _ in range(28):                     # 短刮痕：大多是暗的细丝，亮的很少很淡（太多太亮会看成在下雨）
            u = rng.uniform(0.03, 0.97)
            s0 = rng.uniform(0, 0.95)
            s1 = min(1.0, s0 + rng.uniform(0.05, 0.22))
            pts = []
            for j in range(5):
                s_ = s0 + (s1 - s0) * j / 4
                y = top + (bottom - top) * s_
                xa, xb2 = along(a, y), along(b, y)
                pts.append(P(xa + (xb2 - xa) * (u + rng.normal(0, 0.003)), y))
            light = rng.random() < 0.15
            col = (226, 200, 190, int(rng.uniform(14, 30))) if light else tuple(int(v) for v in SILL_WOOD * 0.52) + (int(rng.uniform(35, 75)),)
            scr.line(pts, fill=col, width=max(1, int(S * rng.uniform(0.35, 0.7))))
        # 板头接缝：一块板不是一整根，中间有一道横的对接缝（每块板位置错开），缝两边各一颗钉
        if rng.random() < 0.6:
            s_ = rng.uniform(0.25, 0.8)
            y = top + (bottom - top) * s_
            xa, xb2 = along(a, y), along(b, y)
            scr.line([P(xa, y), P(xb2, y + rng.uniform(-0.6, 0.6))], fill=tuple(SILL_INK.astype(int)) + (210,), width=max(1, int(S * (0.9 + 1.2 * s_))))
            scr.line([P(xa, y + 1.2 + s_), P(xb2, y + 1.2 + s_)], fill=(255, 226, 206, 50), width=max(1, int(S * 0.7)))
            for u in (0.22, 0.78):
                for dy in (-3 - 3 * s_, 3 + 3 * s_):
                    cx = xa + (xb2 - xa) * u
                    rr = 0.9 + 0.8 * s_
                    scr.ellipse((P(cx - rr, y + dy - rr * 0.6)[0], P(cx - rr, y + dy - rr * 0.6)[1],
                                 P(cx + rr, y + dy + rr * 0.6)[0], P(cx + rr, y + dy + rr * 0.6)[1]),
                                fill=tuple(SILL_INK.astype(int)) + (200,))
    big.alpha_composite(scr_layer)

    # 4. 织毯：中间一条，和屋里地毯一个调子
    rug = Image.new("RGBA", big.size, (0, 0, 0, 0))
    r = ImageDraw.Draw(rug)
    ra, rb = vx - SILL_RUG_HALF, vx + SILL_RUG_HALF
    rug_top = top + 6
    r.polygon([P(along(ra, rug_top), rug_top), P(along(rb, rug_top), rug_top), P(rb, bottom), P(ra, bottom)],
              fill=tuple(SILL_RUG) + (255,))
    deco = Image.new("RGBA", big.size, (0, 0, 0, 0))   # 花纹单独一层，理由同上
    r = ImageDraw.Draw(deco)
    # 横条纹：近处间距大、远处小（按透视算）
    for s in (0.06, 0.10, 0.30, 0.34, 0.62, 0.66):
        y = rug_top + (bottom - rug_top) * (s ** 1.25)
        hh = 2 + 5 * s
        r.polygon([P(along(ra, y), y), P(along(rb, y), y), P(along(rb, y + hh), y + hh), P(along(ra, y + hh), y + hh)],
                  fill=tuple(SILL_RUG_STRIPE) + (235,))
    # 两条长边各一道深色边带（织毯的包边）
    for e0, e1 in ((ra, ra + 14), (rb - 14, rb)):
        r.polygon([P(along(e0, rug_top), rug_top), P(along(e1, rug_top), rug_top), P(e1, bottom), P(e0, bottom)],
                  fill=tuple(int(v) for v in np.array(SILL_RUG) * 0.62) + (255,))
    for e in (ra + 18, rb - 18):
        r.line([P(along(e, rug_top), rug_top), P(e, bottom)], fill=tuple(SILL_RUG_STRIPE) + (170,), width=max(1, int(S * 1.0)))
    # 中间一道细细的折线花纹（织出来的那种，不抢货的戏）
    for s_ in (0.20, 0.50, 0.82):
        y = rug_top + (bottom - rug_top) * (s_ ** 1.25)
        xa, xb = along(ra + 24, y), along(rb - 24, y)
        n = 16
        amp = 1.2 + 2.6 * s_
        pts = [P(xa + (xb - xa) * q / n, y + (amp if q % 2 else -amp)) for q in range(n + 1)]
        r.line(pts, fill=tuple(SILL_RUG_STRIPE) + (235,), width=max(1, int(S * (1.0 + 1.4 * s_))))
    # 后头的穗子
    for q in range(40):
        x = along(ra, rug_top) + (along(rb, rug_top) - along(ra, rug_top)) * (q + 0.5) / 40
        r.line([P(x, rug_top), P(x + rng.uniform(-0.6, 0.6), rug_top - rng.uniform(4, 7))],
               fill=tuple(SILL_RUG_STRIPE) + (220,), width=max(1, int(S * 0.9)))
    rug.alpha_composite(deco)
    # 织纹：细细的竖线
    rug_np = np.asarray(rug).astype(np.float32)
    ys, xs = np.mgrid[0:rug_np.shape[0], 0:rug_np.shape[1]].astype(np.float32)
    weave = 0.92 + 0.08 * (np.sin(xs / (2.2 * S)) > 0.2)
    rug_np[..., :3] *= weave[..., None]
    rug = Image.fromarray(np.clip(rug_np, 0, 255).astype(np.uint8), "RGBA")
    # 毯子边上一道墨线
    edge = Image.new("RGBA", big.size, (0, 0, 0, 0))
    ImageDraw.Draw(edge).line([P(along(ra, rug_top), rug_top), P(ra, bottom)], fill=tuple(SILL_INK.astype(int)) + (230,), width=int(S * 1.6))
    ImageDraw.Draw(edge).line([P(along(rb, rug_top), rug_top), P(rb, bottom)], fill=tuple(SILL_INK.astype(int)) + (230,), width=int(S * 1.6))
    rug.alpha_composite(edge)
    big.alpha_composite(rug)

    # 5. 板缝：墨线（近处粗、远处细，带一点手抖）+ 缝右边一道亮线
    ink = Image.new("RGBA", big.size, (0, 0, 0, 0))
    k = ImageDraw.Draw(ink)
    for x in seams:
        if ra - 2 < x < rb + 2:                # 毯子底下的板缝看不见，不画（不然一道墨线从毯子中间穿过去）
            continue
        pts, hil = [], []
        for j in range(30):
            y = top + (bottom - top) * j / 29
            wob = rng.normal(0, 0.35)
            xx = along(x, y) + wob
            pts.append(P(xx, y))
            hil.append(P(xx + 1.6 + 1.2 * (y - top) / (bottom - top), y))
        for j in range(29):                   # 一段一段画，线宽跟着远近变
            t = j / 29
            k.line([pts[j], pts[j + 1]], fill=tuple(SILL_INK.astype(int)) + (235,), width=max(1, int(S * (1.0 + 1.8 * t))))
            k.line([hil[j], hil[j + 1]], fill=(255, 232, 214, int(60 + 40 * (1 - t))), width=max(1, int(S * 0.8)))
    # 钉子：每块板靠窗那头两颗
    for i in range(len(seams) - 1):
        y = top + 9
        xa, xb = along(seams[i], y), along(seams[i + 1], y)
        for u in (0.25, 0.75):
            cx = xa + (xb - xa) * u
            if along(ra, y) < cx < along(rb, y):
                continue
            k.ellipse((P(cx - 1.3, y - 0.8)[0], P(cx - 1.3, y - 0.8)[1], P(cx + 1.3, y + 0.8)[0], P(cx + 1.3, y + 0.8)[1]),
                      fill=tuple(SILL_INK.astype(int)) + (230,))
            k.point(P(cx - 0.4, y - 0.3), fill=(230, 220, 230, 200))
    big.alpha_composite(ink)

    out = big.resize((cw, ch), Image.LANCZOS)
    a = np.asarray(out).astype(np.float32)
    rows = np.arange(ch, dtype=np.float32)[:, None] - MARGIN
    depth = np.clip((rows - top) / (bottom - top), 0, 1)
    # 6. 越往近处越暗（窗口的光照不到）；两个前角更暗
    cols = np.arange(cw, dtype=np.float32)[None, :] - MARGIN
    side = np.clip(np.abs(cols - vx) / (W * 0.62), 0, 1) ** 2
    shade = (1.0 - 0.42 * depth ** 1.2) * (1.0 - 0.45 * side * depth)
    a[..., :3] *= shade[..., None]
    # 6b. 冷暖：靠窗那头被雪光照得偏冷，近处被屋里的火照得偏暖——一张台面上就有两种光
    warm = np.array([1.07, 1.0, 0.90], np.float32)
    cool = np.array([0.94, 0.98, 1.08], np.float32)
    tint = cool[None, None, :] * (1 - depth[..., None]) + warm[None, None, :] * depth[..., None]
    a[..., :3] *= tint
    # 后沿：贴墙的接触阴影 + 墨线
    contact = np.clip((rows - top) / 14.0, 0, 1)
    a[..., :3] *= (0.45 + 0.55 * contact)[..., None]
    t0 = top + MARGIN
    a[t0:t0 + 2, :, :3] = SILL_INK
    # 7. 前角的排线（和新客人图同一种斜线）
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)
    hatch_amt = np.clip(side * depth * 2.4 - 0.15, 0, 1)
    jitter = cv2.resize(rng.random((ch // 12 + 2, cw // 12 + 2)).astype(np.float32), (cw, ch), interpolation=cv2.INTER_CUBIC)
    p = np.abs(((xx + yy * 1.4 + jitter * 3) / 6.0) % 1.0 - 0.5) * 2
    lines = (1 - np.clip((p - 0.12) / 0.12, 0, 1)) * hatch_amt * 0.55
    a[..., :3] = a[..., :3] * (1 - lines[..., None]) + SILL_INK * lines[..., None]
    # 8. 从窗缝吹进来的一点雪：贴着后沿的白点和小撮
    snow = Image.new("RGBA", (cw * S, ch * S), (0, 0, 0, 0))
    sd = ImageDraw.Draw(snow)
    for _ in range(120):
        x = rng.uniform(left, right)
        y = top + 1.5 + abs(rng.normal(0, 2.2))
        rr = rng.uniform(0.35, 1.1)
        sd.ellipse((P(x - rr, y - rr * 0.6)[0], P(x - rr, y - rr * 0.6)[1], P(x + rr, y + rr * 0.6)[0], P(x + rr, y + rr * 0.6)[1]),
                   fill=(240, 240, 250, int(rng.uniform(140, 230))))
    snow = np.asarray(snow.resize((cw, ch), Image.LANCZOS)).astype(np.float32)
    sa = snow[..., 3:4] / 255.0
    a[..., :3] = a[..., :3] * (1 - sa) + snow[..., :3] * sa
    # 9. 纸纹
    grainy = rng.random((ch, cw)).astype(np.float32)
    grainy = cv2.GaussianBlur(grainy, (0, 0), 0.7)
    a[..., :3] *= (0.96 + 0.08 * (grainy - 0.5))[..., None]
    a[: t0, :, 3] = 0
    a[t0:, :, 3] = 255
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")


def light_pool():
    """窗口投在台面上的一块光：靠窗窄、往近处变宽变淡。白色，游戏里按屋外的光染色、调透明度（夜里几乎看不见）。"""
    S = 2
    cw, ch = (W + 2 * MARGIN) * S, (H + 2 * MARGIN) * S
    im = Image.new("L", (cw, ch), 0)
    d = ImageDraw.Draw(im)
    steps = 30
    y0, y1 = SILL_TOP, H + MARGIN
    for i in range(steps):
        t0, t1 = i / steps, (i + 1) / steps
        ya, yb = y0 + (y1 - y0) * t0, y0 + (y1 - y0) * t1
        def edge(t):
            half = (OPEN_R - OPEN_L) / 2 * (1 + 1.1 * t)
            return VANISH_X - half, VANISH_X + half
        la, ra = edge(t0)
        lb, rb = edge(t1)
        val = int(255 * (1 - t0) ** 1.6)
        d.polygon([((la + MARGIN) * S, (ya + MARGIN) * S), ((ra + MARGIN) * S, (ya + MARGIN) * S),
                   ((rb + MARGIN) * S, (yb + MARGIN) * S), ((lb + MARGIN) * S, (yb + MARGIN) * S)], fill=val)
    im = im.filter(ImageFilter.GaussianBlur(14 * S)).resize((W + 2 * MARGIN, H + 2 * MARGIN), Image.LANCZOS)
    # 只落在台面上：台面后沿以上不要
    a = np.asarray(im).astype(np.float32)
    a[:SILL_TOP + MARGIN + 2] = 0
    out = Image.new("RGBA", im.size, (255, 255, 255, 0))
    out.putalpha(Image.fromarray(a.astype(np.uint8)))
    return out


def shadow():
    S = 4
    w, h = 96, 32
    im = Image.new("L", (w * S, h * S), 0)
    ImageDraw.Draw(im).ellipse([8 * S, 8 * S, (w - 8) * S, (h - 8) * S], fill=150)
    im = im.filter(ImageFilter.GaussianBlur(4 * S)).resize((w, h), Image.LANCZOS)
    out = Image.new("RGBA", (w, h), (24, 14, 18, 0))
    out.putalpha(im)
    return out


def main():
    bg = Image.open(os.path.join(VIEW_DIR, "view_window_bg.png"))
    frame = Image.open(os.path.join(VIEW_DIR, "view_window_frame.png"))
    far, ground = far_and_ground(bg)
    outs = {
        "view_window_far.png": far,
        "view_window_ground.png": ground,
        "view_window_drift.png": drift(bg),
        "view_window_frame.png": frame_redraw(bg, frame),   # 〔2026-12-12 Claude 改〕颜色每次从原图重算，透明度沿用
        "view_window_sill.png": sill(frame),
        "view_window_light.png": light_pool(),
        "view_shadow.png": shadow(),
    }
    for name, im in outs.items():
        im.save(os.path.join(VIEW_DIR, name))
        print("wrote", name, im.size)


if __name__ == "__main__":
    main()
