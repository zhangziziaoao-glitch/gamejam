#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
界面和交互的短音效，全部用纯 Python 合成（原创，不依赖外部素材）。〔2026-12-12 Claude 新建〕

用户要「紧盯触感反馈、手感反馈」：点了东西要有回应。生成 8 个很短的音效：
  sfx_tap.wav     点按钮：木头轻轻一敲
  sfx_select.wav  点一下物件、它亮起来：轻轻「叮」
  sfx_whoosh.wav  进出第一视角：一阵风
  sfx_coin.wav    成交：冰晶「叮铃」
  sfx_refuse.wav  不行：闷闷的一下
  sfx_wood.wav    添柴：木头落进炉膛，带两声噼啪
  sfx_pick.wav    拿起一样东西
  sfx_drop.wav    东西放回去
  〔2026-12-12 Claude 新建〕第二批手感（docs/design/PLAY_FEEL.md 第 3 节）：
  sfx_knock.wav   客人「笃笃」敲窗：两下指节敲木头
  sfx_gust.wav    推开窗，冷风灌进来：低沉的风涌进来又散开，比 whoosh 长、低
  sfx_wipe.wav    手指在结霜的玻璃上擦：短促的沙沙声

用法： python tools/audio/gen_sfx.py <输出目录>   （默认 Assets/Audio）
搭场景菜单（GameJam → T05a Build Room）把它们挂到 UiKit 上。
"""
import math
import os
import random
import struct
import sys
import wave

SR = 22050


def write_wav(path, samples):
    frames = bytearray()
    for s in samples:
        frames += struct.pack('<h', int(max(-1.0, min(1.0, s)) * 32767))
    with wave.open(path, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(bytes(frames))


def n(seconds):
    return int(SR * seconds)


def env(i, total, attack, decay_k):
    """快起、指数衰减；最后 5 毫秒淡到 0，免得「咔」一声。"""
    t = i / SR
    a = min(1.0, t / attack) if attack > 0 else 1.0
    tail = min(1.0, (total - i) / max(1, n(0.005)))
    return a * math.exp(-t * decay_k) * tail


def lowpass(x, alpha):
    out, acc = [], 0.0
    for v in x:
        acc += alpha * (v - acc)
        out.append(acc)
    return out


def normalize(x, peak):
    m = max(1e-9, max(abs(v) for v in x))
    return [v / m * peak for v in x]


def mix(*tracks):
    length = max(len(t) for t in tracks)
    return [sum(t[i] if i < len(t) else 0.0 for t in tracks) for i in range(length)]


def tap():
    total = n(0.07)
    rnd = random.Random(3)
    out = []
    for i in range(total):
        t = i / SR
        body = math.sin(2 * math.pi * 820 * t) * 0.7 + math.sin(2 * math.pi * 1430 * t) * 0.3
        click = rnd.uniform(-1, 1) * math.exp(-t * 900)
        out.append((body * env(i, total, 0.001, 70) + click * 0.5))
    return normalize(lowpass(out, 0.55), 0.55)


def bell(freqs, seconds, decay, peak, start=0.0):
    total = n(seconds)
    off = n(start)
    out = [0.0] * (off + total)
    for i in range(total):
        t = i / SR
        v = 0.0
        for k, f in enumerate(freqs):
            v += math.sin(2 * math.pi * f * t) * (0.6 ** k)
        out[off + i] = v * env(i, total, 0.002, decay)
    return normalize(out, peak)


def select():
    return mix(bell([1318.5, 2637.0, 3955.5], 0.22, 16, 0.32), bell([1760.0, 3520.0], 0.18, 20, 0.16, 0.03))


def whoosh():
    total = n(0.38)
    rnd = random.Random(7)
    raw = [rnd.uniform(-1, 1) for _ in range(total)]
    out, acc = [], 0.0
    for i, v in enumerate(raw):
        p = i / total
        alpha = 0.03 + 0.10 * math.sin(math.pi * p)   # 中间亮、两头闷：像一阵风扫过
        acc += alpha * (v - acc)
        out.append(acc * math.sin(math.pi * p) ** 1.5)
    return normalize(out, 0.45)


def coin():
    a = bell([1567.98, 3135.96, 4703.9], 0.35, 9, 0.35)
    b = bell([2093.0, 4186.0], 0.32, 10, 0.28, 0.06)
    c = bell([2637.0, 5274.0], 0.40, 8, 0.22, 0.12)
    return normalize(mix(a, b, c), 0.5)


def refuse():
    total = n(0.16)
    out = []
    for i in range(total):
        t = i / SR
        f = 210 - 70 * (i / total)
        out.append(math.sin(2 * math.pi * f * t) * env(i, total, 0.003, 22))
    return normalize(lowpass(out, 0.25), 0.5)


def wood():
    total = n(0.45)
    rnd = random.Random(11)
    out = []
    for i in range(total):
        t = i / SR
        thunk = math.sin(2 * math.pi * 140 * t) * math.exp(-t * 28) + math.sin(2 * math.pi * 310 * t) * 0.4 * math.exp(-t * 40)
        rustle = rnd.uniform(-1, 1) * 0.25 * math.exp(-t * 18)
        out.append(thunk + rustle)
    out = lowpass(out, 0.35)
    for at in (0.16, 0.27, 0.36):      # 两三声噼啪
        s0 = n(at)
        for j in range(n(0.012)):
            if s0 + j < total:
                out[s0 + j] += rnd.uniform(-1, 1) * 0.5 * math.exp(-j / SR * 400)
    tail = n(0.01)
    for j in range(tail):
        out[total - 1 - j] *= j / tail
    return normalize(out, 0.6)


def pick():
    total = n(0.05)
    out = []
    for i in range(total):
        t = i / SR
        f = 900 + 900 * (i / total)    # 往上一挑
        out.append(math.sin(2 * math.pi * f * t) * env(i, total, 0.001, 60))
    return normalize(out, 0.3)


def drop():
    total = n(0.09)
    rnd = random.Random(5)
    out = []
    for i in range(total):
        t = i / SR
        out.append(math.sin(2 * math.pi * 260 * t) * env(i, total, 0.001, 45) + rnd.uniform(-1, 1) * 0.2 * math.exp(-t * 120))
    return normalize(lowpass(out, 0.4), 0.4)


def knock():
    """两下指节敲木窗：低沉的木头声，第二下轻一点。〔2026-12-12 Claude 新建〕"""
    total = n(0.42)
    rnd = random.Random(21)
    out = [0.0] * total
    for at, amp in ((0.0, 1.0), (0.17, 0.8)):
        s0 = n(at)
        for j in range(n(0.16)):
            if s0 + j >= total:
                break
            t = j / SR
            body = math.sin(2 * math.pi * 180 * t) * math.exp(-t * 38) + math.sin(2 * math.pi * 420 * t) * 0.45 * math.exp(-t * 60)
            click = rnd.uniform(-1, 1) * math.exp(-t * 700) * 0.6
            out[s0 + j] += (body + click) * amp
    out = lowpass(out, 0.3)
    tail = n(0.01)
    for j in range(tail):
        out[total - 1 - j] *= j / tail
    return normalize(out, 0.6)


def gust():
    """冷风灌进来：噪声慢慢涌起、再散开，低频为主。〔2026-12-12 Claude 新建〕"""
    total = n(1.1)
    rnd = random.Random(33)
    out, acc, acc2 = [], 0.0, 0.0
    for i in range(total):
        p = i / total
        v = rnd.uniform(-1, 1)
        alpha = 0.012 + 0.05 * math.sin(math.pi * min(1.0, p * 1.3))
        acc += alpha * (v - acc)
        acc2 += 0.5 * (acc - acc2)
        shape = (min(1.0, p / 0.18) ** 1.5) * (1 - p) ** 1.2
        out.append(acc2 * shape)
    return normalize(out, 0.5)


def wipe():
    """擦霜：一下短促的沙沙声，中间亮、两头闷。〔2026-12-12 Claude 新建〕"""
    total = n(0.12)
    rnd = random.Random(44)
    out, acc = [], 0.0
    for i in range(total):
        p = i / total
        acc += (0.25 + 0.35 * math.sin(math.pi * p)) * (rnd.uniform(-1, 1) - acc)
        out.append(acc * math.sin(math.pi * p))
    return normalize(out, 0.25)


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join('Assets', 'Audio')
    os.makedirs(out_dir, exist_ok=True)
    for name, fn in [('sfx_tap.wav', tap), ('sfx_select.wav', select), ('sfx_whoosh.wav', whoosh),
                     ('sfx_coin.wav', coin), ('sfx_refuse.wav', refuse), ('sfx_wood.wav', wood),
                     ('sfx_pick.wav', pick), ('sfx_drop.wav', drop),
                     ('sfx_knock.wav', knock), ('sfx_gust.wav', gust), ('sfx_wipe.wav', wipe)]:
        path = os.path.join(out_dir, name)
        samples = fn()
        write_wav(path, samples)
        print('%-16s %.2fs' % (name, len(samples) / SR))


if __name__ == '__main__':
    main()
