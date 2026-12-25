"""Synthesize player footsteps for grass, metal, water, parquet/wood, broken glass and gravel/dirt (rules §9.4).
python3 tools/sound/steps.py audio/sfx   (requires only NumPy)
Fixed seeds produce mono 44.1 kHz step_grass0..3, step_metal0..3, step_water0..2, step_wood0..3, step_glass0..3 and step_gravel0..3.
Tile and asphalt still use boot0/1 recordings. Timbres were chosen by spectrum without listening tests. Check with headphones."""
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

def wood(seed):
    r = np.random.default_rng(400 + seed); n = int(SR * 0.30)
    t = np.arange(n) / SR; pitch = 1.0 + 0.05 * (seed - 1.5)
    knock = np.sin(TAU * 155 * pitch * t) * env(n, 0.001, 0.032) + 0.45 * np.sin(TAU * 310 * pitch * t + 0.6) * env(n, 0.001, 0.022)
    heel = band(r.uniform(-1, 1, n), 450, 1500) * env(n, 0.0015, 0.018)
    creak = band(r.uniform(-1, 1, n), 1600, 3200) * env(n, 0.012, 0.045) * 0.22
    return knock * 1.0 + heel * 0.85 + creak

def glass(seed):
    r = np.random.default_rng(500 + seed); n = int(SR * 0.34)
    t = np.arange(n) / SR
    thud = lp(r.uniform(-1, 1, n), 320) * env(n, 0.002, 0.028) * 0.55
    crisp = band(r.uniform(-1, 1, n), 3200, 9500) * env(n, 0.003, 0.055) * 0.75
    d = thud + crisp
    for k in range(5 + seed):
        t0 = 0.006 + 0.028 * k + 0.015 * r.random(); f0 = 3600 + 4200 * r.random()
        m = t > t0; tt = np.where(m, t - t0, 0)
        d += np.where(m, np.sin(TAU * f0 * tt) * np.exp(-tt / 0.012), 0) * 0.42
    return d

def gravel(seed):
    r = np.random.default_rng(600 + seed); n = int(SR * 0.32)
    crunch = band(r.uniform(-1, 1, n), 850 + 80 * seed, 4400) * env(n, 0.008, 0.085)
    grit = hp(r.uniform(-1, 1, n), 3600) * env(n, 0.004, 0.055) * (r.uniform(0, 1, n) > 0.93)
    heel = lp(r.uniform(-1, 1, n), 280) * env(n, 0.003, 0.045)
    return np.tanh((crunch * 1.35 + grit * 0.95 + heel * 1.1) * 1.8)

for i in range(4): save(f"step_grass{i}", grass(i), 0.55)
for i in range(4): save(f"step_metal{i}", metal(i), 0.7)
for i in range(3): save(f"step_water{i}", water(i), 0.7)
for i in range(4): save(f"step_wood{i}", wood(i), 0.65)
for i in range(4): save(f"step_glass{i}", glass(i), 0.65)
for i in range(4): save(f"step_gravel{i}", gravel(i), 0.6)
