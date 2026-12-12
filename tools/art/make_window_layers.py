#!/usr/bin/env python3
"""窗口第一视角拆成前后好几层，做出空间的叠加感。〔2026-12-12 Claude 新建〕

用户 2026-12-12：「要大概的空间感，把窗台和外面的风景分离」「要凸显空间的叠加感，不要全都是平面」。
只用现有的 view_window_bg.png / view_window_frame.png 拆、补，不新画人物和家具。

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
  view_window_frame.png   窗框和墙（原图，不改，往上挪 FRAME_SHIFT）
  view_window_sill.png    加深的窗台台面：接着窗台木板往近处铺几块板，越近越宽、越暗
  view_window_light.png   窗口投在台面上的光（白色，游戏里按屋外的光染色：白天亮、夜里几乎没有）
  view_shadow.png         货放在台面上的影子
"""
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

SILL_SRC = (245, 430, 585, 462)     # 原图窗台木板顶面（两根窗柱中间），台面的木纹从这里取
SILL_TOP = 369                      # 台面后沿在画面哪一行（盖住原来窗台木板的前脸）
SILL_BOARDS = [26, 34, 44, 61]      # 从后往前每块板的高度：越近越高（透视）
VANISH_X = 413                      # 透视中心（窗洞正中）
SILL_WOOD = np.array([118, 90, 112], np.float32)   # 窗框木头的中间色（偏紫褐）：台面往这个颜色靠
SILL_INK = np.array([40, 26, 34], np.float32)      # 板缝、后沿的墨线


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


def sill(frame):
    """加深的窗台台面：取窗台木板顶面的木纹，往近处铺几块板。越近越宽（横向放大）、越高、越暗。"""
    src = np.asarray(frame.convert("RGB")).astype(np.float32)
    x0, y0, x1, y1 = SILL_SRC
    band = src[y0:y1, x0:x1]
    band = np.concatenate([band, band[:, ::-1]], axis=1)       # 左右镜像接一份，横向能一直铺
    # 原图窗台顶面太亮（窗外的雪光），压到和窗框木头差不多：降对比、往窗框的紫褐色靠
    mean = band.mean(axis=(0, 1))
    band = SILL_WOOD + (band - mean) * 0.7 + (mean - SILL_WOOD) * 0.3
    bh_src, bw = band.shape[:2]
    cw, ch = W + 2 * MARGIN, H + 2 * MARGIN
    out = np.zeros((ch, cw, 4), np.float32)
    rng = np.random.default_rng(11)
    total = sum(SILL_BOARDS)
    xs = (np.arange(cw) - MARGIN).astype(np.float32)
    y = SILL_TOP
    for bi, bh in enumerate(SILL_BOARDS):
        shift = rng.uniform(0, bw)
        rows = np.arange(bh, dtype=np.float32)
        depth = (y + rows - SILL_TOP) / total                  # 0 = 靠窗，1 = 最近
        scale = 1.0 + depth * 0.9                              # 越近木纹越宽
        u = ((xs[None, :] - VANISH_X) / scale[:, None] + VANISH_X + shift) % bw
        v = np.repeat((rows / max(1, bh - 1) * (bh_src - 1))[:, None], cw, axis=1)
        tile = cv2.remap(band, u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR,
                         borderMode=cv2.BORDER_WRAP)
        light = 1.0 - 0.45 * depth                              # 越近越暗（窗口的光照不到）
        bevel = 1.0 - 0.14 * (rows / bh) ** 2                  # 每块板靠前的地方暗一点
        tile *= (light * bevel)[:, None, None]
        cy0 = y + MARGIN
        cy1 = min(ch, cy0 + bh)
        out[cy0:cy1, :, :3] = tile[:cy1 - cy0]
        out[cy0:cy1, :, 3] = 255
        if bi > 0:                                              # 板缝：深墨线 + 下面一像素亮边
            out[cy0:cy0 + 2, :, :3] = SILL_INK
            out[cy0 + 2, :, :3] = np.minimum(out[cy0 + 2, :, :3] * 1.15, 255)
        y += bh
    # 后沿：贴着墙和窗台的接触阴影 + 一条墨线
    top = SILL_TOP + MARGIN
    for i in range(12):
        out[top + i, :, :3] *= 0.50 + 0.50 * (i / 11)
    out[top:top + 2, :, :3] = SILL_INK
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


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
        "view_window_sill.png": sill(frame),
        "view_window_light.png": light_pool(),
        "view_shadow.png": shadow(),
    }
    for name, im in outs.items():
        im.save(os.path.join(VIEW_DIR, name))
        print("wrote", name, im.size)


if __name__ == "__main__":
    main()
