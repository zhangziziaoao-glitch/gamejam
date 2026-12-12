# 〔2026-12-12 Claude 新建〕T05a 灯光离线模拟：按 URP 2D（Gamma 色彩空间）的算法近似算出主视角画面，
# 用来在没有 Unity 的环境里调灯光，并和实机截图、参考视频对数值（ART_BIBLE 9.1）。
# 已校准：和沃克巴蒂第二次实机截图在 6 个取样点上误差 ≤ 0.03（当时后期没生效，用 --no-post 对比）。
#
# 用法（在仓库根目录）：
#   python3 tools/look/light_sim.py out.png                 # 出 4 张验收状态的模拟图（2×2）并打印取样点数值
#   python3 tools/look/light_sim.py out.png --shot a.png --state night 12   # 把一张实机截图和同一状态的模拟逐点对比
# 依赖：numpy、Pillow。数值和 GreyboxController / GreyboxSceneBuilder 里的一致，改了那边这里也要改。
import sys, json, colorsys
import numpy as np
from PIL import Image

ROOM = 'Assets/Art/Room/'
LIGHT = dict(  # 与 GreyboxController 一致
    day=((0.880, 0.950, 1.000), 1.4), dusk=((0.780, 0.639, 0.706), 1.12), night=((0.760, 0.640, 1.000), 0.68),
    indoor_warm=(0.890, 0.745, 0.561), cold_scale=0.8, warm_intensity=1.0, warm_over_cold=1.15,
    fire_color=(1.0, 0.690, 0.400), fire_max=0.7, fire_radius=9.6, fire_falloff=0.4,
    vignette=0.25, vignette_smooth=0.5, contrast=1.12, saturation=-6, split_shadows=(0.42, 0.44, 0.58))
# 取样点（房间图像素）和参考视频夜里火 12 的实测（色相°、饱和度、亮度）
POINTS = {'snow': [(1950, 650), (1000, 12)], 'floor_nearfire': [(1240, 535), (1050, 455)],
          'floor_mid': [(950, 700), (700, 600), (800, 900)], 'floor_far': [(480, 640), (950, 1080), (1550, 950)],
          'wall_back': [(800, 200), (1450, 250)]}
REF_NIGHT12 = {'snow': (248, .49, .39), 'floor_nearfire': (31, .60, .93), 'floor_mid': (28, .55, .68),
               'floor_far': (25, .50, .55), 'wall_back': (22, .43, .55)}

room = json.load(open(ROOM + 'room_main.json', encoding='utf-8'))
W, H = room['width'], room['height']; PPU = H / 10.8
outside = np.asarray(Image.open(ROOM + room['image']).convert('RGB')).astype(float) / 255
inside = np.asarray(Image.open(ROOM + room['image'].rsplit('.', 1)[0] + '_inside.png').convert('RGBA')).astype(float) / 255
yy, xx = np.mgrid[0:H, 0:W]

def point_light(pos, intensity, inner, outer, falloff, color):
    # Light2D.shader：半径内线性，再查衰减表 pow(t, ln(1-b)/ln(b))，b = 0.25 + 0.5 × falloffIntensity
    d = np.hypot(xx - pos[0], yy - pos[1]) / PPU
    a = np.clip((1 - d / outer) / max(1e-4, 1 - inner / outer), 0, 1)
    b = 0.25 + 0.5 * falloff
    return (a ** (np.log(1 - b) / np.log(b)))[..., None] * np.array(color) * intensity

def post(img, L):
    img = np.clip((np.clip(img, 0, 1) - 0.45) * L['contrast'] + 0.45, 0, 1)
    lum = (img * [0.2126, 0.7152, 0.0722]).sum(2, keepdims=True)
    img = lum + (img - lum) * (1 + L['saturation'] / 100)
    lum = np.clip((img * [0.2126, 0.7152, 0.0722]).sum(2, keepdims=True), 0, 1)
    bl = 0.5 + (np.array(L['split_shadows']) - 0.5) * (1 - lum)          # URP 分离色调（只染暗部）
    soft1 = 2 * img * bl + img * img * (1 - 2 * bl)
    soft2 = np.sqrt(np.clip(img, 0, 1)) * (2 * bl - 1) + 2 * img * (1 - bl)
    img = np.where(bl >= 0.5, soft2, soft1)
    k = L['vignette'] * 3; u = (xx / W - 0.5) * k; v = (yy / H - 0.5) * k     # URP 暗角
    return np.clip(img * (np.clip(1 - (u * u + v * v), 0, 1) ** (L['vignette_smooth'] * 5))[..., None], 0, 1)

def render(tod, fire, L=LIGHT, use_post=True):
    t = fire / 12.0
    col, inten = np.array(L[tod][0]), L[tod][1]
    cold = inten * L['cold_scale']
    in_col = col * (1 - t) + np.array(L['indoor_warm']) * t
    in_int = cold * (1 - t) + max(L['warm_intensity'], cold * L['warm_over_cold']) * t
    light = in_col * in_int + point_light(room['lantern'], 0.25, 0.36, 1.2, 0.7, L['fire_color'])
    if fire > 0:
        outer = L['fire_radius'] * t
        light = light + point_light(room['fireMouth'], L['fire_max'] * t, outer * 0.2, outer, L['fire_falloff'], L['fire_color'])
    m = inside[..., 3:4]
    img = outside * col * inten * (1 - m) + inside[..., :3] * light * m
    return post(img, L) if use_post else np.clip(img, 0, 1)

def measure(img):
    out = {}
    for k, pts in POINTS.items():
        c = np.mean([img[y-8:y+8, x-8:x+8].reshape(-1, 3).mean(0) for x, y in pts], 0)
        h, s, v = colorsys.rgb_to_hsv(*c); out[k] = (h * 360, s, v)
    return out

if __name__ == '__main__':
    args = sys.argv[1:]; outpng = args[0]; use_post = '--no-post' not in args
    if '--shot' in args:
        shot = np.asarray(Image.open(args[args.index('--shot') + 1]).convert('RGB').resize((W, H))).astype(float) / 255
        i = args.index('--state'); tod, fire = args[i + 1], int(args[i + 2])
        sim = render(tod, fire, use_post=use_post); ms, mm = measure(shot), measure(sim)
        for k in POINTS: print('%-15s 实机 h%3.0f s%.2f v%.2f | 模拟 h%3.0f s%.2f v%.2f' % (k, *ms[k], *mm[k]))
        Image.fromarray((sim * 255).astype(np.uint8)).save(outpng)
    else:
        tiles = []
        for tod, fire in (('day', 0), ('day', 6), ('night', 0), ('night', 12)):
            img = render(tod, fire, use_post=use_post); m = measure(img); print('== %s 火 %d' % (tod, fire))
            for k in POINTS:
                ref = ('   | 参考 h%3.0f s%.2f v%.2f' % REF_NIGHT12[k]) if (tod, fire) == ('night', 12) else ''
                print('  %-15s h%3.0f s%.2f v%.2f%s' % (k, *m[k], ref))
            tiles.append(Image.fromarray((img * 255).astype(np.uint8)).resize((W // 2, H // 2)))
        S = Image.new('RGB', (W, H))
        for i, t in enumerate(tiles): S.paste(t, ((i % 2) * W // 2, (i // 2) * H // 2))
        S.save(outpng)
