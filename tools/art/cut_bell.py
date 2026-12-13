# -*- coding: utf-8 -*-
"""
〔2026-12-13 Claude 新建〕窗台餐铃：用户给的铜铃图 → Assets/Art/UI/ui_bell.png（透明底）。
左上角「餐铃」两个字、右下角水印都在裁框外面，不进图。
输入：Art_Source/ui/bell_src.jpg（1080×1028，米色纸底）
用法：python3 tools/art/cut_bell.py
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cut_ui  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Art_Source", "ui", "bell_src.jpg")
OUT = os.path.join(ROOT, "Assets", "Art", "UI", "ui_bell.png")
BOX = (200, 250, 900, 810)   # 铃连底下一圈，留点纸边好认背景


def build():
    rgb = np.asarray(Image.open(SRC).convert("RGB"))[BOX[1]:BOX[3], BOX[0]:BOX[2]].copy()
    im = cut_ui.to_rgba(rgb, scale=0.5)
    a = np.asarray(im)[..., 3]
    ys, xs = np.nonzero(a > 8)
    im = im.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))   # 裁掉四周透明边，游戏里按图的宽高摆
    im.save(OUT, optimize=True)
    print(im.size)


if __name__ == "__main__":
    build()
