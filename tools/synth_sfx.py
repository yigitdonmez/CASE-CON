"""Procedurally synthesizes the CASE:CON SFX set (numpy only). Output: 16-bit mono 44.1 kHz WAV."""
import sys, os, wave
import numpy as np

SR = 44100
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(1977)


def t_axis(dur):
    return np.arange(int(dur * SR)) / SR


def noise(dur):
    return rng.standard_normal(int(dur * SR))


def band(x, lo=None, hi=None):
    """Brick-ish FFT band filter with soft edges."""
    n = len(x)
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.ones_like(f)
    if lo:
        g *= 1 / (1 + (lo / np.maximum(f, 1)) ** 4)
    if hi:
        g *= 1 / (1 + (f / hi) ** 4)
    return np.fft.irfft(X * g, n)


def onepole_lp(x, cutoff):
    """Time-varying one-pole lowpass; cutoff may be an array."""
    cutoff = np.broadcast_to(np.asarray(cutoff, float), x.shape)
    a = 1 - np.exp(-2 * np.pi * cutoff / SR)
    y = np.empty_like(x)
    s = 0.0
    for i in range(len(x)):
        s += a[i] * (x[i] - s)
        y[i] = s
    return y


def env_exp(dur, tau, attack=0.001):
    t = t_axis(dur)
    e = np.exp(-t / tau)
    na = max(1, int(attack * SR))
    e[:na] *= np.linspace(0, 1, na)
    return e


def modes(dur, freqs, taus, amps, attack=0.0005):
    t = t_axis(dur)
    y = np.zeros_like(t)
    for f, tau, a in zip(freqs, taus, amps):
        y += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t / tau)
    na = max(1, int(attack * SR))
    y[:na] *= np.linspace(0, 1, na)
    return y


def place(buf, x, at):
    i = int(at * SR)
    end = min(len(buf), i + len(x))
    buf[i:end] += x[: end - i]
    return buf


def reverb(x, tail=0.6, mix=0.2, bright=4000):
    ir = noise(tail) * env_exp(tail, tail / 6)
    ir = band(ir, 200, bright)
    ir /= np.sqrt(np.sum(ir ** 2))
    N = len(x) + len(ir)
    wet = np.fft.irfft(np.fft.rfft(x, N) * np.fft.rfft(ir, N), N)
    out = np.concatenate([x, np.zeros(len(ir))])
    return out + mix * wet / (np.max(np.abs(wet)) + 1e-9) * np.max(np.abs(x))


def finish(x, name, peak_db=-1.0, max_dur=1.5):
    x = x - np.mean(x)
    # trim trailing silence (< -60 dB)
    thr = np.max(np.abs(x)) * 10 ** (-60 / 20)
    idx = np.nonzero(np.abs(x) > thr)[0]
    x = x[: idx[-1] + 1] if len(idx) else x
    x = x[: int(max_dur * SR)]
    # short fades
    fi = min(len(x), 16)
    x[:fi] *= np.linspace(0, 1, fi)
    fo = min(len(x), int(0.01 * SR))
    x[-fo:] *= np.linspace(1, 0, fo)
    x = x / np.max(np.abs(x)) * 10 ** (peak_db / 20)
    pcm = np.clip(np.round(x * 32767), -32768, 32767).astype("<i2")
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    print(f"{name:10s} {len(x)/SR:5.2f}s {os.path.getsize(path)/1024:6.1f} KB")


# ---- Tap: soft, short paper/button click
def tap():
    x = band(noise(0.05), 1500, 7000) * env_exp(0.05, 0.004)
    x += 0.5 * modes(0.05, [1900], [0.012], [1])
    return x


# ---- Type: typewriter key (3 variants): key+typebar strike, platen clack, body thump
def typekey(v):
    d = 0.11
    buf = np.zeros(int(d * SR))
    p = 1 + 0.06 * (v - 1)
    place(buf, 0.35 * band(noise(0.02), 1500, 6000) * env_exp(0.02, 0.003), 0.0)          # key press
    strike = band(noise(0.04), 2500 * p, 9000) * env_exp(0.04, 0.0025)
    strike += 0.6 * modes(0.04, [3100 * p, 4700 * p, 1350 * p], [0.006, 0.004, 0.01], [1, .6, .7])
    place(buf, strike, 0.012 + 0.003 * v)                                                # typebar hits platen
    place(buf, 0.5 * modes(0.06, [210 * p, 420 * p], [0.012, 0.008], [1, .4]), 0.012)      # body
    place(buf, 0.2 * band(noise(0.02), 2000, 6000) * env_exp(0.02, 0.004), 0.055)       # key release
    return buf


# ---- Bell: carriage-return ding with a short ratchet before it
def bell():
    d = 1.3
    buf = np.zeros(int(d * SR))
    for k in range(5):  # ratchet clicks
        place(buf, 0.25 * band(noise(0.015), 2500, 8000) * env_exp(0.015, 0.002), 0.012 * k)
    f0 = 2350
    ding = modes(1.2, [f0, f0 * 2.72, f0 * 5.15, f0 * 1.003], [0.45, 0.18, 0.06, 0.45], [1, .45, .2, .6])
    place(buf, ding, 0.075)
    return buf


# ---- Stamp: rubber stamp thud on a paper-covered desk
def stamp():
    d = 0.45
    t = t_axis(d)
    f = 55 + 85 * np.exp(-t / 0.03)
    thump = np.sin(2 * np.pi * np.cumsum(f) / SR) * env_exp(d, 0.07, 0.002)
    body = onepole_lp(noise(d), 900) * env_exp(d, 0.03, 0.001) * 6
    slap = band(noise(d), 900, 4000) * env_exp(d, 0.012)
    wood = modes(d, [180, 340, 610], [0.05, 0.03, 0.02], [0.6, .4, .25])
    return reverb(thump + 0.9 * body + 0.35 * slap + 0.5 * wood, 0.35, 0.12, 3000)


# ---- Paper: sheet / folder sliding across a desk
def paper():
    d = 0.5
    t = t_axis(d)
    shape = np.sin(np.pi * np.clip(t / d, 0, 1)) ** 1.5
    flutter = 0.6 + 0.4 * onepole_lp(np.abs(noise(d)), 40) / 0.8
    x = band(noise(d), 1200, 7500) * shape * flutter
    x += 0.4 * band(noise(d), 300, 1200) * shape
    return x


# ---- Tick: mechanical clock tick
def tick():
    x = band(noise(0.06), 2500, 9000) * env_exp(0.06, 0.0015)
    x += 0.7 * modes(0.06, [1250, 2900, 4400], [0.012, 0.006, 0.004], [1, .6, .4])
    return x


# ---- Alarm: interrogation-room buzzer (two harsh pulses)
def alarm():
    d = 0.95
    t = t_axis(d)
    saw = lambda f: 2 * ((f * t) % 1) - 1
    raw = saw(118) + saw(121.5) + 0.6 * np.sign(np.sin(2 * np.pi * 236 * t))
    raw = np.tanh(1.8 * raw)
    gate = ((t < 0.38) | ((t > 0.47) & (t < 0.88))).astype(float)
    gate = onepole_lp(gate, 120)
    x = band(raw, 90, 3500) * gate
    return x


# ---- Boom: explosion (crack + rumble + debris)
def boom():
    d = 2.4
    t = t_axis(d)
    n = noise(d)
    cutoff = 150 + 5000 * np.exp(-t / 0.08)
    rumble = onepole_lp(n, cutoff) * env_exp(d, 0.45, 0.004)
    rumble = onepole_lp(rumble, cutoff)
    f = 32 + 60 * np.exp(-t / 0.12)
    sub = np.sin(2 * np.pi * np.cumsum(f) / SR) * env_exp(d, 0.35, 0.003)
    crack = band(noise(d), 800, 9000) * env_exp(d, 0.02)
    debris = np.zeros(len(t))
    for _ in range(25):
        at = rng.uniform(0.15, 1.4)
        place(debris, rng.uniform(.05, .2) * band(noise(0.02), 2000, 8000) * env_exp(0.02, 0.003), at)
    debris *= np.exp(-t / 0.6)
    x = 3.0 * rumble / np.max(np.abs(rumble)) + 1.1 * sub + 0.6 * crack + debris
    x = np.tanh(1.4 * x)
    return x


# ---- Click: revolver cylinder turn + hammer dry fire
def revolver_click():
    d = 0.3
    buf = np.zeros(int(d * SR))
    def metal(scale, hi):
        x = band(noise(0.05), 2500, hi) * env_exp(0.05, 0.0015)
        x += 0.8 * modes(0.05, [3400 * scale, 5300 * scale, 7600 * scale, 1700 * scale],
                         [0.01, 0.007, 0.004, 0.015], [1, .7, .4, .5])
        return x
    place(buf, 0.45 * metal(1.1, 10000), 0.0)    # cylinder index
    place(buf, 0.25 * metal(1.3, 10000), 0.028)  # pawl
    place(buf, 1.0 * metal(0.9, 9000), 0.14)     # hammer falls
    place(buf, 0.4 * modes(0.08, [260, 520], [0.02, 0.01], [1, .5]), 0.14)
    return buf


# ---- Bang: revolver shot in a small room
def bang():
    d = 1.3
    t = t_axis(d)
    n = noise(d)
    blast = onepole_lp(n, 300 + 9000 * np.exp(-t / 0.015)) * env_exp(d, 0.06, 0.0003) * 4
    crack = band(n, 1500, 12000) * env_exp(d, 0.006, 0.0002)
    f = 45 + 90 * np.exp(-t / 0.04)
    thump = np.sin(2 * np.pi * np.cumsum(f) / SR) * env_exp(d, 0.09, 0.001)
    x = np.tanh(2.5 * (blast + 0.8 * crack + 0.9 * thump))
    return reverb(x, 0.9, 0.35, 3500)


# ---- Count: short score blip
def count():
    d = 0.07
    t = t_axis(d)
    f = 1480
    x = (np.sin(2 * np.pi * f * t) + 0.25 * np.sin(2 * np.pi * 2 * f * t)) * env_exp(d, 0.018, 0.002)
    return x


def tone(f, dur, tau, bright=0.3):
    t = t_axis(dur)
    x = np.sin(2 * np.pi * f * t) + bright * np.sin(2 * np.pi * 2 * f * t) * np.exp(-t / (tau / 3)) \
        + 0.12 * np.sin(2 * np.pi * 3 * f * t) * np.exp(-t / (tau / 5))
    return x * env_exp(dur, tau, 0.004)


# ---- Good: positive reveal (vibraphone-like rising major arpeggio)
def good():
    d = 1.1
    buf = np.zeros(int(d * SR))
    notes = [523.25, 659.25, 783.99, 1046.5]
    for i, f in enumerate(notes):
        place(buf, (0.8 if i < 3 else 1.0) * tone(f, 0.9, 0.28 if i < 3 else 0.4), 0.075 * i)
    return reverb(buf, 0.6, 0.18, 6000)


# ---- Bad: negative reveal (low descending detuned tritone, muted)
def bad():
    d = 1.1
    t = t_axis(d)
    saw = lambda f: 2 * ((f * t) % 1) - 1
    glide = 1 - 0.06 * np.clip(t / 0.8, 0, 1)
    def note(f):
        ph = np.cumsum(f * glide) / SR
        return (2 * (ph % 1) - 1) + (2 * ((ph * 1.006) % 1) - 1)
    a = note(185.0) * (t < 0.24)
    b = note(130.8) * (t >= 0.2)
    x = onepole_lp(a + b, 900 * np.exp(-t / 0.6) + 250)
    gate = onepole_lp(np.ones_like(t), 60) * np.exp(-np.clip(t - 0.2, 0, None) / 0.35)
    return reverb(x * gate, 0.5, 0.15, 3000)


# ---- Gavel: wooden gavel strike on a block, courtroom reverb
def gavel():
    d = 0.5
    x = modes(d, [520, 860, 1340, 2150, 190], [0.035, 0.025, 0.015, 0.008, 0.05], [1, .8, .5, .3, .7])
    x += 0.6 * band(noise(d), 600, 5000) * env_exp(d, 0.004, 0.0003)
    t = t_axis(d)
    f = 70 + 80 * np.exp(-t / 0.02)
    x += 0.8 * np.sin(2 * np.pi * np.cumsum(f) / SR) * env_exp(d, 0.05, 0.001)
    return reverb(np.tanh(1.5 * x), 1.0, 0.3, 3000)


finish(tap(), "tap")
for v in (1, 2, 3):
    finish(typekey(v), f"type{v}")
finish(bell(), "bell")
finish(stamp(), "stamp")
finish(paper(), "paper")
finish(tick(), "tick")
finish(alarm(), "alarm")
finish(boom(), "boom", max_dur=2.5)
finish(revolver_click(), "click")
finish(bang(), "bang")
finish(count(), "count")
finish(good(), "good")
finish(bad(), "bad")
finish(gavel(), "gavel")
