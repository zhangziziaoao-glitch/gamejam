#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""
T05a 用的环境音，全部用纯 Python 合成（原创，不依赖任何外部素材，没有版权问题）。

生成三个循环音频：
  fire_loop.wav  炉火噼啪声（音量随火势调）
  wind_loop.wav  屋外风声（火越小越明显）
  bgm_loop.wav   一段安静的背景音乐

用法： python tools/audio/gen_audio.py <输出目录>
"""
import math
import os
import random
import struct
import sys
import wave

SAMPLE_RATE = 22050


def write_wav(path, samples):
    """samples: -1..1 的浮点序列"""
    frames = bytearray()
    for s in samples:
        v = int(max(-1.0, min(1.0, s)) * 32767)
        frames += struct.pack('<h', v)

    with wave.open(path, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(bytes(frames))


def lowpass(samples, alpha):
    """一阶低通，alpha 越小越闷"""
    out = []
    acc = 0.0
    for s in samples:
        acc += (s - acc) * alpha
        out.append(acc)
    return out


def highpass(samples, alpha):
    out = []
    acc = 0.0
    for s in samples:
        acc += (s - acc) * alpha
        out.append(s - acc)
    return out


def normalize(samples, peak):
    top = max(1e-6, max(abs(s) for s in samples))
    return [s / top * peak for s in samples]


def make_fire(seconds, seed):
    """炉火：低频隆隆 + 随机噼啪爆点"""
    rnd = random.Random(seed)
    n = int(SAMPLE_RATE * seconds)

    rumble = [rnd.uniform(-1, 1) for _ in range(n)]
    rumble = lowpass(rumble, 0.02)
    rumble = normalize(rumble, 0.35)

    crackle = [0.0] * n
    t = 0
    while t < n:
        t += rnd.randint(400, 2600)
        if t >= n:
            break
        length = rnd.randint(60, 420)
        amp = rnd.uniform(0.25, 1.0)
        for i in range(length):
            if t + i >= n:
                break
            decay = (1.0 - i / float(length)) ** 2
            crackle[t + i] += rnd.uniform(-1, 1) * amp * decay

    crackle = highpass(crackle, 0.25)
    out = [rumble[i] + crackle[i] * 0.9 for i in range(n)]
    return normalize(out, 0.85)


def make_wind(seconds, seed):
    """风声：带通噪声 + 缓慢起伏"""
    rnd = random.Random(seed)
    n = int(SAMPLE_RATE * seconds)

    noise = [rnd.uniform(-1, 1) for _ in range(n)]
    body = lowpass(noise, 0.06)
    body = highpass(body, 0.004)

    out = []
    for i in range(n):
        t = i / float(SAMPLE_RATE)
        # 两个不同周期的起伏，叠起来不那么规律
        swell = 0.55 + 0.30 * math.sin(2 * math.pi * t / 5.3) + 0.15 * math.sin(2 * math.pi * t / 2.1 + 1.0)
        out.append(body[i] * swell)

    return normalize(out, 0.8)


def make_bgm(seconds):
    """背景音乐：缓慢的暖色和弦铺底 + 很轻的钟音"""
    n = int(SAMPLE_RATE * seconds)

    # D 大调的一个安静进行：D - Bm - G - A
    chords = [
        (146.83, 220.00, 293.66, 369.99),
        (123.47, 185.00, 246.94, 369.99),
        (98.00, 146.83, 246.94, 392.00),
        (110.00, 164.81, 220.00, 329.63),
    ]
    chord_len = seconds / float(len(chords))

    out = [0.0] * n
    for i in range(n):
        t = i / float(SAMPLE_RATE)
        idx = int(t / chord_len) % len(chords)
        local = (t - idx * chord_len) / chord_len

        # 每个和弦内部缓慢淡入淡出，避免切换时突兀
        env = math.sin(math.pi * min(1.0, max(0.0, local))) ** 0.6

        v = 0.0
        for k, f in enumerate(chords[idx]):
            detune = 1.0 + 0.002 * math.sin(2 * math.pi * 0.31 * t + k)
            v += math.sin(2 * math.pi * f * detune * t) * (0.5 if k == 0 else 0.28)
            v += math.sin(2 * math.pi * f * 2.0 * t) * 0.06

        out[i] = v * env

    # 很轻的钟音点缀
    rnd = random.Random(7)
    for _ in range(int(seconds / 2.5)):
        start = rnd.randint(0, max(1, n - SAMPLE_RATE))
        freq = rnd.choice([587.33, 739.99, 880.00])
        length = int(SAMPLE_RATE * 1.2)
        for i in range(length):
            if start + i >= n:
                break
            decay = math.exp(-3.5 * i / float(length))
            out[start + i] += math.sin(2 * math.pi * freq * i / float(SAMPLE_RATE)) * 0.10 * decay

    out = lowpass(out, 0.35)
    return normalize(out, 0.7)


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else "Assets/Audio"
    if not os.path.isdir(out_dir):
        os.makedirs(out_dir)

    jobs = [
        ("fire_loop.wav", lambda: make_fire(8.0, 11)),
        ("wind_loop.wav", lambda: make_wind(10.0, 23)),
        ("bgm_loop.wav", lambda: make_bgm(16.0)),
    ]

    for name, fn in jobs:
        path = os.path.join(out_dir, name)
        samples = fn()
        write_wav(path, samples)
        print("wrote %s  %.1fs  %d samples" % (path, len(samples) / float(SAMPLE_RATE), len(samples)))


if __name__ == "__main__":
    main()
