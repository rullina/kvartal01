"""Синтез шагов по покрытиям для игрока (свод 9.4): трава, металл, вода.
python3 tools/sound/steps.py audio/sfx   (нужен только numpy)
Результат step_grass0..3, step_metal0..3, step_water0..2: моно 44,1 кГц, фиксированные seed, повтор даёт те же файлы.
Плитка и асфальт остаются на записях boot0/1. Слух не проверен: тембры подобраны по спектру, послушать в наушниках."""
import sys, wave, numpy as np
SR = 44100; TAU = 2 * np.pi
out = sys.argv[1] if len(sys.argv) > 1 else "."

def lp(d, fc):
    a = 1 - np.exp(-TAU * fc / SR); y = 0.0; o = np.empty_like(d)
    for i, x in enumerate(d):
        y += a * (x - y); o[i] = y
    return o

def hp(d, fc): return d - lp(d, fc)
def band(d, lo, hi): return lp(hp(d, lo), hi)

def env(n, attack, decay):
    t = np.arange(n) / SR
    return (1 - np.exp(-t / max(attack, 1e-4))) * np.exp(-t / decay)

def save(name, d, peak=0.8):
    d = d - d.mean()
    d = d / (np.abs(d).max() or 1) * peak
    fade = int(SR * 0.01); d[-fade:] *= np.linspace(1, 0, fade)
    with wave.open(f"{out}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((d * 32767).astype("<i2").tobytes())
    print(name, round(len(d) / SR, 3))

def grass(seed):
    r = np.random.default_rng(100 + seed); n = int(SR * 0.28)
    t = np.arange(n) / SR
    swish = band(r.uniform(-1, 1, n), 900 + 150 * seed, 3800 - 200 * seed) * env(n, 0.030, 0.07)
    heel = lp(r.uniform(-1, 1, n), 260) * env(n, 0.004, 0.035)
    thud = np.sin(TAU * (78 + 6 * seed) * t) * env(n, 0.002, 0.04)
    blades = hp(r.uniform(-1, 1, n), 5000) * env(n, 0.020, 0.025) * (r.uniform(0, 1, n) > 0.985)
    return swish * 0.8 + heel * 0.9 + thud * 0.8 + blades * 2.0

def metal(seed):
    r = np.random.default_rng(200 + seed); n = int(SR * 0.4)
    t = np.arange(n) / SR; base = 1.0 + 0.04 * (seed - 1.5)
    click = band(r.uniform(-1, 1, n), 1500, 7000) * env(n, 0.0005, 0.006)
    thud = np.sin(TAU * 118 * base * t) * env(n, 0.001, 0.05)
    ring = sum(np.sin(TAU * f * base * t + k) * env(n, 0.001, d) * a
               for k, (f, d, a) in enumerate([(640, 0.11, 0.5), (1070, 0.09, 0.4), (1730, 0.07, 0.3), (2590, 0.05, 0.2)]))
    return click * 0.9 + thud * 1.1 + ring * 0.7

def water(seed):
    r = np.random.default_rng(300 + seed); n = int(SR * 0.45)
    t = np.arange(n) / SR
    splash = band(r.uniform(-1, 1, n), 700, 6500) * env(n, 0.004, 0.09)
    d = splash * 0.9 + lp(r.uniform(-1, 1, n), 220) * env(n, 0.003, 0.06)
    for k in range(3 + seed):
        t0 = 0.015 + 0.05 * k + 0.02 * r.random(); f0 = 420 + 260 * r.random()
        m = t > t0; tt = np.where(m, t - t0, 0)
        d += np.where(m, np.sin(TAU * (f0 * tt + 2600 * tt * tt)) * np.exp(-tt / 0.03), 0) * 0.35
    return d

for i in range(4): save(f"step_grass{i}", grass(i), 0.55)
for i in range(4): save(f"step_metal{i}", metal(i), 0.7)
for i in range(3): save(f"step_water{i}", water(i), 0.7)
