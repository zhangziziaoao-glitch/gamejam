# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕状态牌上的小图标：用户给的冰晶、火苗图 → 透明底小图。
  Art_Source/ui/crystal_src.jpg（1280×1280 白底）→ Assets/Art/UI/icon_crystal.png
  Art_Source/ui/flame_src.jpg（613×282 米色纸底，右下水印不在裁框里）→ Assets/Art/UI/icon_flame.png
体温用现成的 icon_heart.png（tools/art/cut_ui.py 出的）。
用法：python3 tools/art/cut_hud_icons.py
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cut_ui  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Art_Source", "ui")
OUT = os.path.join(ROOT, "Assets", "Art", "UI")
JOBS = {
    # 名字: (原图, 裁框, 缩放, 认不认投影)。冰晶又白又淡，认投影会把它当纸抠掉，靠外圈的棕色墨线挡住
    "icon_crystal.png": ("crystal_src.jpg", (100, 60, 1180, 1220), 0.2, False),
    "icon_flame.png": ("flame_src.jpg", (235, 70, 385, 215), 1.0, True),
}


def build():
    for name, (src, box, scale, shadow) in JOBS.items():
        rgb = np.asarray(Image.open(os.path.join(SRC, src)).convert("RGB"))[box[1]:box[3], box[0]:box[2]].copy()
        im = cut_ui.to_rgba(rgb, scale=scale, shadow_is_paper=shadow)
        a = np.asarray(im)[..., 3]
        ys, xs = np.nonzero(a > 8)
        im = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
        im.save(os.path.join(OUT, name), optimize=True)
        print(name, im.size)


if __name__ == "__main__":
    build()
