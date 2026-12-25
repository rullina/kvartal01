"""Synthesize audio for rotors, turbines, minigun and explosion sub-bass with python3 synth.py <out_dir>
This WAV port of heli-audio.js (WebAudio) loops over whole periods to avoid clicks at the seam."""
import sys, wave, numpy as np
SR = 44100; TAU = 2*np.pi
out = sys.argv[1]

def lp(d, fc):
    a = 1-np.exp(-TAU*fc/SR); y = 0.0; o = np.empty_like(d)
    for i, x in enumerate(d):
        y += a*(x-y); o[i] = y
    return o

def lp_fast(d, fc):  # Single-pole low-pass filter using recurrence without SciPy.
    return lp(d, fc)

def save(name, d, peak=0.89):
    d = d/ (np.abs(d).max() or 1) * peak
    with wave.open(f"{out}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((d*32767).astype("<i2").tobytes())
    print(name, len(d)/SR)

def rng(seed):
    return np.random.default_rng(seed)

def rotor(blades, rps, seed):
    pas = blades*rps; pulses = round(4*pas); n = round(pulses/pas*SR)
    r = rng(seed)
    rumble = lp(lp(r.uniform(-1, 1, n), 90), 90)
    slap = np.zeros(n); thump = np.zeros(n)
    L = int(SR*.09); t = np.arange(L)/SR
    for k in range(pulses):
        t0 = round(k/pas*SR); amp = .8+.2*np.sin(k*2.39)+(.25 if k % blades == 0 else 0)
        idx = (t0+np.arange(L)) % n
        slap[idx] += r.uniform(-1, 1, L)*np.exp(-t/.011)*amp
        thump[idx] += np.sin(TAU*52*t)*np.exp(-t/.035)*amp*(1-np.exp(-t/.002))
    slap = lp(slap, 1700)
    # Stronger blade slap and bass than in the browser.
    return slap*1.1 + thump*1.6 + rumble/np.abs(rumble).max()*0.35

def turbine(f0, seed):
    n = SR; t = np.arange(n)/SR; r = rng(seed)
    hiss = lp(r.uniform(-1, 1, n), 5200)
    return (np.sin(TAU*f0*t)*.5 + np.sin(TAU*f0*2*t)*.22 + np.sin(TAU*(f0*3+7)*t)*.08
            + np.sin(TAU*103*t)*.35*(.5+.5*np.sin(TAU*12*t)) + hiss*.35)

def brrt(rate, seed):
    n = round(round(rate*.5)/rate*SR); d = np.zeros(n); r = rng(seed)
    L = int(SR*.03); t = np.arange(L)/SR
    for k in range(round(n/SR*rate)):
        idx = (round(k/rate*SR)+np.arange(L)) % n
        d[idx] += r.uniform(-1, 1, L)*np.exp(-t/.006) + np.sin(TAU*95*t)*np.exp(-t/.012)*1.2
    return lp(d, 2600)

def sub_boom(seed):
    # Explosion thump with a falling 70→28 Hz tone and noise rumble over 2.6 s.
    n = int(SR*2.6); t = np.arange(n)/SR; r = rng(seed)
    f = 28+42*np.exp(-t/.25); ph = np.cumsum(TAU*f/SR)
    tone = np.sin(ph)*np.exp(-t/.7)*(1-np.exp(-t/.004))
    rum = lp(lp(r.uniform(-1, 1, n), 140), 140); rum = rum/np.abs(rum).max()*np.exp(-t/1.1)
    return tone*1.0 + rum*.55

def crack(seed):
    # Supersonic crack of a bullet passing the listener’s ear.
    n = int(SR*.12); t = np.arange(n)/SR; r = rng(seed)
    d = r.uniform(-1, 1, n)*np.exp(-t/.004)
    d = d - lp(d, 1800)  # High-pass filter
    return d + np.sin(TAU*1900*t)*np.exp(-t/.003)*.4

def tinnitus():
    n = int(SR*3.0); t = np.arange(n)/SR
    return np.sin(TAU*3950*t)*(.5+.5*np.sin(TAU*.33*t+1))*0.4 + np.sin(TAU*4010*t)*.25

save("rotor_police", rotor(4, 5.6, 1234))
save("rotor_gunship", rotor(5, 4.1, 4321))
save("turbine_police", turbine(1180, 99), .6)
save("turbine_gunship", turbine(860, 98), .6)
save("minigun", brrt(30, 7))
save("sub_boom", sub_boom(5))
save("crack", crack(11))
save("tinnitus", tinnitus(), .5)
