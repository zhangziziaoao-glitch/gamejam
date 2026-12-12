import os, numpy as np
from PIL import Image, ImageFilter, ImageDraw
from scipy import ndimage
# 〔2026-12-12 Claude 新建〕把用户给的角色设定图、道具图、场景图抠成游戏用的图（Assets/Art/Characters、Items、Views）。
# 用户 2026-12-12 定：这批图就是游戏里的人物和物品，直接用。
#
# 准备（在一个空的工作目录里跑，例如 Art_Source/cut/）：
#   src/guest_<名字>_sheet.jpg   ← docs/art/characters/ 里的设定图（猞猁是备用，不放）
#   src/props_<nnn>.jpg          ← pdfimages -j docs/art/references/props.pdf  得到的 i-<nnn>.jpg
#   src/props2_<nnn>.jpg         ← pdfimages -j docs/art/references/props2.pdf 得到的 i-<nnn>.jpg
#   src/scene_window.jpg / scene_fireplace.jpg ← pdfimages -j docs/art/references/scenes.pdf 的 i-006 / i-000
# 依赖：pip install rembg onnxruntime numpy scipy pillow（rembg 第一次会下载 isnet-general-use 模型，约 180 MB）
# 运行：python3 <仓库>/tools/art/cut_assets.py    → 结果在 out/Assets/Art/，复制进工程
#
# 做法：rembg 只拿来出“形状”（它会把白毛抠成半透明，所以二值化后补成实心）；
# 再去掉和边缘连着的纸色区域、收 1 像素去白边。客人取设定图右边半身像第一排最左那张（正面、普通表情），
# 放进 512×512、底边对齐（窗台会挡住下沿）；物品放进 512×512、占 75% 居中；两件画在一张里的按左右拆（左生右熟）。
import glob
from rembg import remove, new_session

def make_masks():
    os.makedirs('masks', exist_ok=True); sess = None
    for f in sorted(glob.glob('src/*.jpg')):
        name = os.path.basename(f)[:-4]
        if name.startswith('scene_') or os.path.exists('masks/%s.png' % name): continue
        sess = sess or new_session('isnet-general-use')
        remove(Image.open(f).convert('RGB'), session=sess, only_mask=True).save('masks/%s.png' % name)
OUT = 'out/Assets/Art'
make_masks()
for d in ('Characters', 'Items', 'Views'): os.makedirs(OUT + '/' + d, exist_ok=True)

def solid_mask(name):
    m = np.asarray(Image.open('masks/%s.png' % name).convert('L')) > 40
    return ndimage.binary_fill_holes(ndimage.binary_closing(m, iterations=2))

def comps(m, min_frac=0.004):
    lab, n = ndimage.label(m)
    res = []
    for i, (sl, s) in enumerate(zip(ndimage.find_objects(lab), ndimage.sum(m, lab, range(1, n + 1)))):
        if s > min_frac * m.size: res.append((sl, lab[sl] == i + 1))
    return res

PAPER = {}
HOLLOW = {'props_003': 0.3, 'props_002': 0.3}  # 马灯提手、风铃挂绳围出来的纸（只看上面 30%）
def paper_color(name):
    if name not in PAPER:
        img = np.asarray(Image.open('src/%s.jpg' % name).convert('RGB')).astype(int)
        m = ndimage.binary_dilation(solid_mask(name), iterations=6)
        PAPER[name] = np.median(img[~m], 0)
    return PAPER[name]

def clean(name, sl, sub):
    img = np.asarray(Image.open('src/%s.jpg' % name).convert('RGB')).astype(int)[sl]
    paperlike = (np.abs(img - paper_color(name)).sum(2) < 48) & sub
    lab, n = ndimage.label(paperlike)
    edge = sub & ~ndimage.binary_erosion(sub, iterations=2)
    touch = np.unique(lab[edge & paperlike]); touch = touch[touch > 0]
    sub = sub & ~np.isin(lab, touch)
    if name in HOLLOW:   # 提手、挂绳围出来的纸也去掉（只对这几张，白毛、鱼肉这类浅色不能这样去）
        sizes = ndimage.sum(paperlike, lab, range(1, n + 1)); cy = ndimage.center_of_mass(paperlike, lab, range(1, n + 1))
        top = HOLLOW[name] * sub.shape[0]   # 只去上面这一截里的（马灯的灯罩发光也是纸色，不能去）
        sub = sub & ~np.isin(lab, [i + 1 for i, (z, c) in enumerate(zip(sizes, cy)) if z > 150 and c[0] < top])
    sub = ndimage.binary_opening(sub, iterations=2)
    lab, n = ndimage.label(sub)
    if n > 1:
        sizes = ndimage.sum(sub, lab, range(1, n + 1)); sub = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s > 0.05 * sizes.max()])
    return ndimage.binary_erosion(sub, iterations=1)

def cutout(name, sl, sub):
    sub = clean(name, sl, sub)
    ys, xs = np.where(sub); sl = (slice(sl[0].start + ys.min(), sl[0].start + ys.max() + 1), slice(sl[1].start + xs.min(), sl[1].start + xs.max() + 1))
    sub = sub[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    img = np.asarray(Image.open('src/%s.jpg' % name).convert('RGB'))[sl]
    a = Image.fromarray((sub * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    rgba = Image.fromarray(img).convert('RGBA'); rgba.putalpha(a)
    return rgba

def place(obj, size, frac, bottom=False):
    S = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    k = min(size * frac / obj.height, size * 0.96 / obj.width)
    o = obj.resize((max(1, round(obj.width * k)), max(1, round(obj.height * k))), Image.LANCZOS)
    y = size - o.height if bottom else (size - o.height) // 2
    S.alpha_composite(o, ((size - o.width) // 2, y)); return S

# ---- 客人：设定图右边一组半身像里，第一排最左那张（正面、普通表情）----
GUESTS = ['bear', 'crow', 'deer', 'goat', 'hedgehog', 'marten', 'owl', 'rabbit', 'raccoon', 'redfox', 'skunk', 'squirrel', 'tit', 'whitefox', 'wolf']
for g in GUESTS:
    name = 'guest_%s_sheet' % g; m = solid_mask(name); H, W = m.shape
    if g == 'hedgehog':   # 第一排半身像和第二排连在一起了，手工框
        sl = (slice(178, 395), slice(739, 925)); sub = ndimage.binary_opening(m[sl], iterations=4)
        lab, n = ndimage.label(sub); sizes = ndimage.sum(sub, lab, range(1, n + 1)); sub = ndimage.binary_dilation(lab == 1 + int(np.argmax(sizes)), iterations=4) & m[sl]
    else:
        cand = [(sl, sub) for sl, sub in comps(m) if sl[1].start > 0.4 * W and (sl[0].stop - sl[0].start) < 0.5 * H]
        y0 = min(sl[0].start for sl, _ in cand)
        top = [c for c in cand if c[0][0].start < y0 + 100]
        sl, sub = min(top, key=lambda c: c[0][1].start)
    place(cutout(name, sl, sub), 512, 0.85, bottom=True).save('%s/Characters/guest_%s.png' % (OUT, g))
    print('guest', g, sl)

# ---- 物品：一张图一件；两件画在一起的按左右拆（左生右熟）----
ITEMS = {  # 文件 → [(第几个部件, 输出名)]，部件按 (行, x) 排序
    'props_000': [(0, 'special_driedfruit')], 'props_002': [(0, 'special_windchime')], 'props_003': [(0, 'special_lampoil')],
    'props_005': [(0, 'special_mittens')], 'props_006': [(0, 'special_warmstone')], 'props_007': [(0, 'special_kindling')],
    'props_008': [(0, 'special_premiumtea')], 'props_009': [(0, 'item_wood')],
    'props_010': [(0, 'special_fruitsapling'), (0, 'special_woodsapling')],
    'props2_007': [(0, 'item_nut')], 'props2_009': [(0, 'item_fruit'), (1, 'cooked_fruit')],
    'props2_010': [(0, 'item_fish'), (1, 'cooked_fish')], 'props2_013': [(0, 'item_meat'), (1, 'cooked_meat')],
}
for name, picks in ITEMS.items():
    m = solid_mask(name); cs = sorted(comps(m), key=lambda c: (c[0][0].start // 150, c[0][1].start))
    if name == 'props2_010': cs = sorted(comps(m), key=lambda c: c[0][1].start)
    for idx, out in picks:
        sl, sub = cs[idx]
        place(cutout(name, sl, sub), 512, 0.75).save('%s/Items/%s.png' % (OUT, out)); print('item', out, sl)

# ---- 第一视角背景 ----
win = Image.open('src/scene_window.jpg').convert('RGB'); win.save(OUT + '/Views/view_window_bg.png')
Image.open('src/scene_fireplace.jpg').convert('RGB').save(OUT + '/Views/view_fireplace_mid.png')
# 窗框层：窗洞挖空（客人站在窗框后面的雪地里），两根撑杆和窗台上的叶子留着
hole = Image.new('L', win.size, 0); d = ImageDraw.Draw(hole)
d.polygon([(238, 112), (276, 112), (296, 160), (544, 160), (562, 112), (588, 112), (588, 421), (238, 421)], fill=255)
keep = Image.new('L', win.size, 0); k = ImageDraw.Draw(keep)
k.polygon([(276, 140), (290, 146), (242, 226), (226, 226), (226, 214)], fill=255)      # 左撑杆
k.polygon([(548, 138), (562, 134), (612, 200), (600, 214)], fill=255)                  # 右撑杆
k.polygon([(586, 168), (618, 160), (624, 176), (592, 236), (582, 236)], fill=255)      # 右边的木栓
leaf = Image.new('L', win.size, 0); ImageDraw.Draw(leaf).polygon([(236, 326), (290, 330), (292, 421), (236, 421)], fill=255)
wa = np.asarray(win).astype(int); notsnow = (wa.max(2) < 175) | ((wa[..., 1] - wa[..., 2]) > 8)
leafkeep = ndimage.binary_opening((np.asarray(leaf) > 0) & notsnow, iterations=1)
keepm = (np.asarray(keep) > 0) | leafkeep
alpha = Image.fromarray(np.where((np.asarray(hole) > 0) & ~keepm, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7))
frame = win.convert('RGBA'); frame.putalpha(alpha); frame.save(OUT + '/Views/view_window_frame.png')
print('views ok')
