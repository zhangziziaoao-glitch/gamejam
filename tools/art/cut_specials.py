# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕用户给的特殊道具图和对话框图 → 游戏用的透明底图（GDD「数值总表」第 3、10 条）。
  特殊道具（左上角的标题字不在裁框里；纸底、画的地面投影都抠掉，不加投影——用户：「把影子直接修掉」），放进 512×512 透明方图、居中：
    Art_Source/items/special_handwarmer_src.jpg → Assets/Art/Items/special_handwarmer.png   兔子·暖手炉（新）
    Art_Source/items/special_shutter_src.jpg    → Assets/Art/Items/special_shutter.png      灰狼·护窗板（新）
    Art_Source/items/special_premiumtea_src.jpg → Assets/Art/Items/special_premiumtea.png   白狐·高级茶（换图）
    Art_Source/items/special_windchime_src.jpg  → Assets/Art/Items/special_windchime.png    猫头鹰·风铃（换图）
    Art_Source/items/special_lampoil_src.jpg    → Assets/Art/Items/special_lampoil.png      红狐·夜灯油（换图）
  对话框（随机剧情、首次出现剧情用）：
    Art_Source/ui/dialog_src.jpg（白底，右下「豆包 AI 生成」水印不在裁框里）→ Assets/Art/UI/ui_dialog.png，九宫格边见 DIALOG_BORDER
用法：python3 tools/art/cut_specials.py
"""
import os
import sys

import cv2
import numpy as np
from scipy.ndimage import binary_fill_holes
from PIL import Image, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cut_ui  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ITEMS_SRC = os.path.join(ROOT, "Art_Source", "items")
ITEMS_OUT = os.path.join(ROOT, "Assets", "Art", "Items")
UI_SRC = os.path.join(ROOT, "Art_Source", "ui")
UI_OUT = os.path.join(ROOT, "Assets", "Art", "UI")
CANVAS = 512
FIT = 452                      # 东西最长边（不含投影），和原来那几张特殊道具差不多大
JOBS = {
    # 名字: (裁框（原图像素，避开左上角标题字）, 抠法)
    #   "ink"：沿黑墨线外面整片算背景（画的排线投影也一起去掉），只留墨线圈住的那一大块
    #   "paper"：按纸色抠，再加上被圈在里面的纸（风铃的绳三角、马灯提手里）
    # 第三项：开运算核大小（排线投影越密越大）
    # 第四项：〔2026-12-13 Claude 改〕用户说「有些抠没了、有些里面还有白底」——
    #   None = 墨线里面一律不抠（暖手炉的高光、茶包原来被当成纸挖了洞）；
    #   ("ellipse", cx, cy, rx, ry) = 这个椭圆（裁过以后的像素）外面、墨线里面像纸的地方也抠掉（马灯：铁框和玻璃罩之间、提手圈里是纸，玻璃罩里的光要留）
    #   ("rect", x0, y0, x1, y1) = 只在这个框里把像纸的地方抠掉（暖手炉盖子上的提手圈）
    "special_handwarmer": ((300, 600, 1700, 1760), "ink", 9, ("rect", 470, 20, 770, 170, 110)),
    "special_shutter": ((380, 270, 920, 1120), "ink", 9, None),
    "special_premiumtea": ((90, 220, 1215, 1075), "ink", 9, None),   # 外轮廓按透视多边形 TEA_OUTLINE 裁（右边、底下那片排线投影和盒子连成一片）
    "special_windchime": ((350, 10, 930, 1230), "paper", 0, None),
    "special_lampoil": ((370, 30, 960, 1130), "ink", 9, ("ellipse", 272, 709, 168, 158, 80)),
}
# 〔2026-12-13 Claude 改〕用户：「茶盒本身有透视，要按它的透视来剪切」→ 沿盒盖、盒身的外沿点一圈（原图像素），圈外一律透明
TEA_OUTLINE = [(190, 470), (400, 228), (1197, 350), (1202, 375), (1124, 606), (1106, 790), (1075, 850),
               (1025, 965), (962, 1068), (103, 935), (98, 750)]   # 〔2026-12-13 Claude 改〕右下沿着盒身侧面的实色边走，排线投影的小三角不要
OUTLINES = {"special_premiumtea": TEA_OUTLINE}
# 〔2026-12-13 Claude 改〕马灯铁框和玻璃罩之间那两条缝：纸被灯光染成淡黄，按颜色认不出来，直接按位置（裁过以后的像素）把缝里亮的地方抠掉
GAPS = {"special_lampoil": [(76, 540, 112, 870), (426, 540, 460, 870)]}
GAP_LUM = 140
INK_LUM = 80                   # 比这暗的算墨线 / 东西本身，背景从图边往里漫，碰到就停
DIALOG_BOX = (110, 225, 1895, 955)
DIALOG_SCALE = 0.5
DIALOG_BORDER = (40, 40, 40, 40)   # 左、上、右、下：毛边 + 棕线，九宫格时不拉伸


def to_rgba_flat(rgb, scale, bg=None, extra_bg=None):
    """〔2026-12-13 Claude 改〕用户：「把影子直接修掉」——和 cut_ui.to_rgba 一样抠，但不加统一投影（画的地面投影本来就抠掉了）。"""
    if bg is None:
        bg = cut_ui.paper_mask(rgb)
    if extra_bg is not None:
        bg = bg | extra_bg
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    alpha = cv2.erode(alpha, np.ones((2, 2), np.uint8))
    alpha = cut_ui.keep_main(alpha)
    im = Image.fromarray(rgb).convert("RGBA")
    im.putalpha(Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(0.7)))
    return im.resize((round(im.width * scale), round(im.height * scale)), Image.LANCZOS)


def trim(im):
    a = np.asarray(im)[..., 3]
    ys, xs = np.nonzero(a > 8)
    return im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))


def ink_bg(rgb, open_k, holes_above):
    """背景 = 从图边漫进来、不碰墨线能到的地方；东西 = 剩下最大那块，开运算去掉排线细笔、补洞。"""
    lum = rgb.astype(np.float32).mean(axis=2)
    passable = (lum > INK_LUM).astype(np.uint8)
    n, lab = cv2.connectedComponents(passable, connectivity=4)
    edge = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    fg = (~np.isin(lab, list(edge))).astype(np.uint8)
    fg = cv2.morphologyEx(fg, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (open_k, open_k)))
    n, lab, st, _ = cv2.connectedComponentsWithStats(fg, connectivity=8)
    big = 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA]))
    fg = binary_fill_holes(lab == big).astype(np.uint8)
    fg = cv2.dilate(fg, np.ones((3, 3), np.uint8))
    holes = np.zeros(fg.shape, bool)
    if holes_above is not None:
        f = rgb.astype(np.float32)
        paper = np.median(np.concatenate([f[0], f[-1], f[:, 0], f[:, -1]]), axis=0)
        thr = holes_above[5] if len(holes_above) > 5 else 70
        paperish = np.sqrt(((f - paper) ** 2).sum(axis=2)) < thr          # 被灯光染黄的纸也算（第 6 项可以放宽：提手圈里背光偏灰、灯边被染黄）
        yy, xx = np.mgrid[0:fg.shape[0], 0:fg.shape[1]]
        if holes_above[0] == "ellipse":
            cx, cy, rx, ry = holes_above[1:5]
            where = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 > 1.0
        else:
            x0, y0, x1, y1 = holes_above[1:5]
            where = (xx >= x0) & (xx < x1) & (yy >= y0) & (yy < y1)
        holes = cv2.morphologyEx((paperish & where).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        holes = (cv2.morphologyEx(holes, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)) > 0) & where   # 补上零星没抠掉的点，不碰玻璃罩
    return (fg == 0) | holes


def build():
    for name, (box, mode, open_k, holes_above) in JOBS.items():
        rgb = np.asarray(Image.open(os.path.join(ITEMS_SRC, name + "_src.jpg")).convert("RGB"))
        rgb = np.ascontiguousarray(rgb[box[1]:box[3], box[0]:box[2]])
        k = FIT / max(rgb.shape[0], rgb.shape[1])
        if mode == "ink":
            bg = ink_bg(rgb, open_k, holes_above)
            if name in OUTLINES:
                poly = np.array([(x - box[0], y - box[1]) for x, y in OUTLINES[name]], np.int32)
                inside = np.zeros(bg.shape, np.uint8)
                cv2.fillPoly(inside, [poly], 1)
                bg = bg | (inside == 0)
            lum = rgb.astype(np.float32).mean(axis=2)
            for x0, y0, x1, y1 in GAPS.get(name, []):
                bg[y0:y1, x0:x1] |= lum[y0:y1, x0:x1] > GAP_LUM
            im = trim(to_rgba_flat(rgb, k, bg=bg))
        else:
            im = trim(to_rgba_flat(rgb, k, extra_bg=cut_ui.enclosed_paper(rgb)))
        out = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
        out.alpha_composite(im, ((CANVAS - im.width) // 2, (CANVAS - im.height) // 2))
        out.save(os.path.join(ITEMS_OUT, name + ".png"), optimize=True)
        print(name, im.size)

    rgb = np.asarray(Image.open(os.path.join(UI_SRC, "dialog_src.jpg")).convert("RGB"))
    x0, y0, x1, y1 = DIALOG_BOX
    rgb = np.ascontiguousarray(rgb[y0:y1, x0:x1])
    im = trim(cut_ui.to_rgba(rgb, scale=DIALOG_SCALE))
    im.save(os.path.join(UI_OUT, "ui_dialog.png"), optimize=True)
    print("ui_dialog", im.size, "border", DIALOG_BORDER)


if __name__ == "__main__":
    build()
