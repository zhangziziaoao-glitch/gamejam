# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕用户给的特殊道具图和对话框图 → 游戏用的透明底图（GDD「数值总表」第 3、10 条）。
  特殊道具（左上角的标题字不在裁框里；纸底、画的地面投影都抠掉，再加统一的投影），放进 512×512 透明方图、居中：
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
from PIL import Image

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
    # 第三项：开运算核大小（排线投影越密越大）；第四项：这个框（裁过以后的像素）里被圈住的亮色不抠（马灯：提手和灯身之间是纸要抠，玻璃罩里的亮光不能抠）
    "special_handwarmer": ((300, 600, 1700, 1760), "ink", 9, None),
    "special_shutter": ((380, 270, 920, 1120), "ink", 9, None),
    "special_premiumtea": ((170, 210, 1124, 990), "ink", 21, None),   # 右边裁到盒子侧边为止：右下那片排线投影和盒子连成一片
    "special_windchime": ((350, 10, 930, 1230), "paper", 0, None),
    "special_lampoil": ((370, 30, 960, 1130), "ink", 9, (165, 380, 425, 880)),
}
INK_LUM = 80                   # 比这暗的算墨线 / 东西本身，背景从图边往里漫，碰到就停
DIALOG_BOX = (110, 225, 1895, 955)
DIALOG_SCALE = 0.5
DIALOG_BORDER = (40, 40, 40, 40)   # 左、上、右、下：毛边 + 棕线，九宫格时不拉伸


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
    holes = cut_ui.enclosed_paper(rgb)
    if holes_above is not None:
        x0, y0, x1, y1 = holes_above
        holes[y0:y1, x0:x1] = False
    return (fg == 0) | holes


def build():
    for name, (box, mode, open_k, holes_above) in JOBS.items():
        rgb = np.asarray(Image.open(os.path.join(ITEMS_SRC, name + "_src.jpg")).convert("RGB"))
        rgb = np.ascontiguousarray(rgb[box[1]:box[3], box[0]:box[2]])
        k = FIT / max(rgb.shape[0], rgb.shape[1])
        if mode == "ink":
            im = trim(cut_ui.to_rgba(rgb, scale=k, bg_override=ink_bg(rgb, open_k, holes_above)))
        else:
            im = trim(cut_ui.to_rgba(rgb, scale=k, extra_bg=cut_ui.enclosed_paper(rgb)))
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
