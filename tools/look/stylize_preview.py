# 引擎侧风格化的参考实现（离线预览）。
# 用法：python tools/look/stylize_preview.py <底图> <输出.png>
# 每一段对应 Unity 里的一个做法，参数和 docs/art/ART_BIBLE.md 9.1、9.2 一致：
#   lighting  -> 屋里环境光 Global Light 2D（随火势由冷变暖）+ 炉火 Point Light 2D + 马灯；屋外单独一盏冷色全局光
#   hatching  -> 暗处排线叠加层（世界坐标排线贴图，按暗度和成团噪声显示）
#   glow      -> 炉口发光精灵
#   toning    -> URP Volume：Split Toning + Vignette
#   paper     -> 全屏纸纹（乘法，约 4%）
#   snow      -> 屋外落雪粒子
# 这是给实现者看效果和参数的，不进游戏。离线脚本没有分层，排线会落到地板上；游戏里按 ART_BIBLE 9.2 只放在墙、墙根和家具暗面。
import numpy as np, sys
from PIL import Image, ImageFilter
src, out = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(7)
im = Image.open(src).convert('RGB')
W, H = im.size
a = np.asarray(im).astype(np.float32) / 255.0
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
r, g, b = a[..., 0], a[..., 1], a[..., 2]
lum = 0.299*r + 0.587*g + 0.114*b
mx, mn = a.max(-1), a.min(-1)
sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
# outside = night sky (blue-dominant) or snow (bright, low saturation)
outside = ((b > r + 0.04) | ((lum > 0.70) & (sat < 0.18))).astype(np.float32)
outside = np.asarray(Image.fromarray((outside*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2))).astype(np.float32)/255
inside = 1 - outside
def hexc(h): return np.array([int(h[i:i+2], 16) for i in (1, 3, 5)], np.float32) / 255
# --- lighting (same model as Light2D: albedo * (global + point lights)) ---
glob = hexc('#E3BE8F') * 0.80          # interior fill at night with a strong fire (fire drives the whole room warm)
fx, fy = 0.675*W, 0.40*H                 # floor in front of the fireplace mouth
dx, dy = (xx - fx) / (0.50*W), (yy - fy) / (0.50*W*0.55)   # 2:1 ellipse on the floor
d = np.sqrt(dx*dx + dy*dy)
fall = np.clip(1 - d, 0, 1) ** 1.25
fire = hexc('#FFB066')[None, None, :] * (fall[..., None] * 0.38)
lx, ly = 0.395*W, 0.75*H                 # lantern on the table
dl = np.sqrt(((xx-lx)/(0.07*W))**2 + ((yy-ly)/(0.07*W*0.55))**2)
lant = hexc('#FFB066')[None, None, :] * (np.clip(1-dl, 0, 1)**2 * 0.25)[..., None]
light_in = glob[None, None, :] + fire + lant
light_out = hexc('#4E4F96')[None, None, :] * 0.80   # outside: cold, no fire
light = light_in*inside[..., None] + light_out*outside[..., None]
lit = np.clip(a * light * 1.15, 0, 1)
# --- shadow hatching, world-anchored, only where the light is weak (inside) ---
L = (0.299*light[..., 0] + 0.587*light[..., 1] + 0.114*light[..., 2]) / 1.2
dark = np.clip((0.78 - L) / 0.30, 0, 1) * inside
pn = rng.normal(0, 1, (H//40+2, W//40+2)).astype(np.float32)
pn = np.asarray(Image.fromarray(((pn*60+128).clip(0,255)).astype(np.uint8)).resize((W, H), Image.BICUBIC)).astype(np.float32)/255
dark = dark * np.clip((pn-0.42)*4, 0, 1)
wob = np.sin(yy * 0.05 + xx * 0.013) * 1.2
h1 = ((np.mod(xx + yy + wob, 7.0) < 1.15)).astype(np.float32)          # single hatch
h2 = ((np.mod(xx - yy + wob*0.7, 11.0) < 1.1)).astype(np.float32)      # cross hatch
hatch = np.clip(h1 * np.clip(dark*1.4, 0, 1) + h2 * np.clip((dark-0.55)*2.2, 0, 1), 0, 1) * 0.45
ink = hexc('#2A1D17')
lit = lit*(1-hatch[..., None]) + ink*hatch[..., None]
# --- fire glow sprite at the mouth ---
gx, gy = 0.675*W, 0.27*H
dg = np.sqrt(((xx-gx)/(0.05*W))**2 + ((yy-gy)/(0.05*W))**2)
glow = np.clip(1-dg, 0, 1)**2
lit = np.clip(lit + hexc('#FF9A3C')*glow[..., None]*0.8, 0, 1)
# --- split toning: shadows blue-violet, highlights warm ---
l2 = (0.299*lit[..., 0] + 0.587*lit[..., 1] + 0.114*lit[..., 2])[..., None]
lit = lit + (1-l2)*hexc('#3A3570')*0.10 - (1-l2)*0.03 + l2*(hexc('#FFE2B8')-0.5)*0.08
# --- vignette ---
v = np.sqrt(((xx-W/2)/(W/2))**2 + ((yy-H/2)/(H/2))**2)
lit = lit * (1 - 0.38*np.clip(v-0.55, 0, 1)**1.3)[..., None]
# --- paper texture (multiply, ~4%) ---
paper = rng.normal(0, 1, (H//3+1, W//3+1)).astype(np.float32)
paper = np.asarray(Image.fromarray(((paper*20+128).clip(0, 255)).astype(np.uint8)).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32)/255
lit = lit * (1 - 0.08*(0.5-paper))[..., None]
# --- falling snow, outside only (plus a few over the top edge) ---
img = Image.fromarray((np.clip(lit, 0, 1)*255).astype(np.uint8))
snow = Image.new('L', (W, H), 0); sp = np.zeros((H, W), np.float32)
for _ in range(260):
    x, y, s = rng.integers(0, W), rng.integers(0, H), rng.choice([1, 1, 2, 3])
    if outside[y, x] > 0.5 or y < 0.12*H:
        sp[max(0, y-s):y+s, max(0, x-s):x+s] = rng.uniform(0.5, 0.9)
sp = np.asarray(Image.fromarray((sp*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))).astype(np.float32)/255
o = np.asarray(img).astype(np.float32)/255
o = o*(1-sp[..., None]) + hexc('#DCDDEA')*sp[..., None]
Image.fromarray((np.clip(o, 0, 1)*255).astype(np.uint8)).save(out)
# report floor colour near fire and in a dark corner
def rep(name, box):
    x0, y0, x1, y1 = box; p = o[y0:y1, x0:x1].reshape(-1, 3)
    m = p.mean(0); pm, pn = p.max(1), p.min(1); s = np.where(pm > 0, (pm-pn)/np.maximum(pm, 1e-6), 0).mean()
    print(name, '#%02X%02X%02X' % tuple((m*255).astype(int)), 'S=%.2f V=%.2f' % (s, pm.mean()))
rep('near fire', (int(0.60*W), int(0.38*H), int(0.75*W), int(0.46*H)))
rep('far corner', (int(0.10*W), int(0.82*H), int(0.25*W), int(0.90*H)))
