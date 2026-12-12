# -*- coding: utf-8 -*-
"""
〔2026-12-12 Claude 新建〕好结局、坏结局拆层：字拆出来做成立体浮字，底图补字、锐化。
用户：「结局图清晰还是不够，字体都要有漂浮立体感」。共用的做法在 screen_text.py。

输入：Assets/Art/Screens/screen_end_good.png、screen_end_bad.jpg（原图不动）
输出（Assets/Art/Screens/）：
  screen_end_<good|bad>_bg.png            底图：字补掉、锐化
  screen_end_<good|bad>_title.png         大字（立体：正面 + 描边 + 厚度）
  screen_end_<good|bad>_title_shadow.png  大字的影子（和字层一样大、同一个位置）
  screen_end_<good|bad>_sub.png / _sub_shadow.png   下面那行小字
  screen_end_layout.json                  每层在 1920×1080 画面里的位置
用法：python3 -B tools/art/split_endings.py [字体文件]
两行小字原图太糊，用字体重排：思源宋体粗体 NotoSerifSC-Bold.otf（开源 SIL OFL，可商用），
下载 https://raw.githubusercontent.com/notofonts/noto-cjk/main/Serif/SubsetOTF/SC/NotoSerifSC-Bold.otf
放到 tools/art/fonts/（这个文件夹不进 git，12 MB），或者把路径当参数传进来。
"""
import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import screen_text as st  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DIR = os.path.join(ROOT, "Assets", "Art", "Screens")
FONT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "fonts", "NotoSerifSC-Bold.otf")

ENDINGS = {
    "good": {
        "src": "screen_end_good.png",
        "layers": {
            # 「雪融 花开春已归」：奶油白字、金边，背后是粉蓝的天，按偏暖白认；左上那团卷草装饰留在底图
            "title": dict(box=(1028, 112, 1800, 548), mn=(165, 185), sat=(0.28, 0.36), loc=None, warm=(0, 6),
                          cut=[(1036, 95, 1200, 300)], min_size=300, close=3, soften=1.3,
                          face=(252, 246, 230), rim=(176, 128, 52), side=(120, 78, 44), depth=9),
            # 「你推开窗，听见了春天的铃响。」
            # 原图这行太糊：抠出来只用来擦掉原字，新字用字体重排（text、size、tracking）
            "sub": dict(box=(1120, 576, 1814, 645), mn=(170, 215), sat=(0.3, 0.45), loc=None, opening=False, min_size=15, close=1,
                        face=(255, 248, 226), rim=(92, 60, 40), side=(80, 52, 36), depth=4,
                        text="你推开窗，听见了春天的铃响。", size=46, tracking=3),
        },
    },
    "bad": {
        "src": "screen_end_bad.jpg",
        "layers": {
            # 「炉火已熄，春不再来。」：灰白粗糙字，背后是深蓝的床
            "title": dict(box=(335, 400, 1600, 604), mn=(150, 205), loc=(20, 50), close=2,
                          face=(236, 238, 242), rim=(20, 22, 34), side=(46, 50, 70), depth=9),
            # 「你永远睡在了这个冬天」
            "sub": dict(box=(612, 602, 1262, 680), mn=(105, 165), loc=(4, 20), opening=False, min_size=15, close=1,
                        face=(228, 230, 236), rim=(18, 20, 30), side=(40, 44, 62), depth=4,
                        text="你永远睡在了这个冬天", size=42, tracking=22),
        },
    },
}


def build():
    layout = {"canvas": [1920, 1080]}
    for name, spec in ENDINGS.items():
        img = np.asarray(Image.open(os.path.join(DIR, spec["src"])).convert("RGB")).astype(np.float64)
        holes = np.zeros(img.shape[:2], bool)
        layout[name] = {}
        for lname, p in spec["layers"].items():
            p = dict(p)
            face, rim, side, depth = p.pop("face"), p.pop("rim"), p.pop("side"), p.pop("depth")
            words, size, tracking = p.pop("text", None), p.pop("size", 0), p.pop("tracking", 0)
            a, near = st.extract(img, **p)
            holes |= near
            src = img
            if words:
                a = st.render_text(words, FONT, size, p["box"], img.shape[:2], tracking)
                src = None
            text, shadow, (x, y, w, h) = st.build3d(src, a, face, rim, side, depth=depth,
                                                    shadow_blur=11 if lname == "title" else 6,
                                                    shadow_alpha=0.6 if lname == "title" else 0.55)
            text.save(os.path.join(DIR, "screen_end_%s_%s.png" % (name, lname)), optimize=True)
            shadow.save(os.path.join(DIR, "screen_end_%s_%s_shadow.png" % (name, lname)), optimize=True)
            layout[name][lname] = {"x": x, "y": y, "w": w, "h": h}
            print(name, lname, layout[name][lname])
        bg = st.sharpen(st.fill_holes(img, holes))
        Image.fromarray(bg.round().astype(np.uint8)).save(os.path.join(DIR, "screen_end_%s_bg.png" % name), optimize=True)
    with open(os.path.join(DIR, "screen_end_layout.json"), "w", encoding="utf-8") as f:
        json.dump(layout, f, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    build()
