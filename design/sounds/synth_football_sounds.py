"""Makes GFC's effects and crowd, so they are our own and licence-free. Music is separate.

Run:  python design/sounds/synth_football_sounds.py [folder]      (needs numpy, scipy and ffmpeg)
"""
import os
import subprocess
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, fftconvolve

RATE = 44100
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "BombayBlues", "Audio", "Football")
rng = np.random.default_rng(10)


def T(s): return np.arange(int(s * RATE)) / RATE
def noise(n): return rng.standard_normal(n)
def band(x, a, b): return sosfilt(butter(2, [a, b], "bandpass", fs=RATE, output="sos"), x)
def low(x, f): return sosfilt(butter(2, f, "lowpass", fs=RATE, output="sos"), x)
def high(x, f): return sosfilt(butter(2, f, "highpass", fs=RATE, output="sos"), x)
def tone(f): return np.sin(2 * np.pi * np.cumsum(f) / RATE)


def hall(x, seconds=1.6, wet=0.25):
    """The bowl answering."""
    t = T(seconds)
    ir = band(noise(len(t)), 200, 4200) * np.exp(-t * 4.2 / seconds)
    ir /= np.sqrt(np.sum(ir ** 2))
    y = np.zeros(len(x) + len(ir) - 1)
    y[:len(x)] = x
    return y + wet * fftconvolve(x, ir)


def save(name, x, peak=0.85, loop=False):
    x = np.atleast_2d(x)
    x = x / np.max(np.abs(x)) * peak
    if not loop:
        n = int(0.012 * RATE)
        x[:, -n:] *= np.linspace(1, 0, n)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    wavfile.write(path, RATE, (x.T * 32767).astype(np.int16))
    if loop:
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", path, "-q:a", "4", path[:-3] + "ogg"], check=True)
        os.remove(path)


def thump(f0, f1, seconds, click, dull=1800):
    t = T(seconds)
    body = tone(f1 + (f0 - f1) * np.exp(-t * 38)) * np.exp(-t * 17)
    slap = band(noise(len(t)), 700, dull * 2.4) * np.exp(-t * 95)
    return body + click * slap


def whistle(blasts):
    """A pea whistle: two close notes, fluttering as the pea goes round."""
    out = []
    for seconds, rest in blasts:
        t = T(seconds)
        flutter = 1 + 0.45 * np.sin(2 * np.pi * 37 * t + 0.6 * np.sin(2 * np.pi * 5 * t))
        rise = np.minimum(1, t / 0.018) * np.minimum(1, (seconds - t) / 0.03)
        x = (np.sin(2 * np.pi * 2860 * t) + 0.75 * np.sin(2 * np.pi * 3090 * t) + 0.18 * band(noise(len(t)), 2300, 5200)) * flutter * rise
        out += [x, np.zeros(int(rest * RATE))]
    return hall(np.concatenate(out), 1.4, 0.22)


def people(seconds, pitch, open_, count=260, loop=False):
    """A crowd is many throats: each a buzz with its own note and vowel, near and far, over a wash."""
    n = int(seconds * RATE)
    spec = np.zeros((2, n), complex)
    f = np.abs(np.fft.fftfreq(n, 1 / RATE))
    # Voices as noise shaped by harmonics is what a stand sounds like from the grass.
    for side in range(2):
        x = np.fft.fft(noise(n))
        shape = np.zeros(n)
        for formant, wide, much in ((pitch * 2.1, 170, 1.0), (620 * open_, 230, 0.85), (1150 * open_, 330, 0.5), (2500, 700, 0.16)):
            shape += much * np.exp(-((f - formant) / wide) ** 2)
        spec[side] = x * shape
    y = np.real(np.fft.ifft(spec, axis=1))
    y /= np.std(y)
    t = np.arange(n) / RATE
    # Single voices poking out of it.
    for _ in range(count):
        length = rng.uniform(0.25, 0.9)
        m = min(int(length * RATE), n - 1)
        at = rng.integers(0, n)
        tt = np.arange(m) / RATE
        note = pitch * rng.uniform(0.7, 1.9) * (1 + 0.12 * np.sin(np.pi * tt / length))
        saw = 2 * np.mod(np.cumsum(note) / RATE, 1) - 1
        v = band(saw, 420 * open_, 1500 * open_) * np.sin(np.pi * tt / length) ** 0.7
        pan, much = rng.uniform(0.2, 0.8), rng.uniform(0.05, 0.55)
        idx = (at + np.arange(m)) % n if loop else np.clip(at + np.arange(m), 0, n - 1)
        y[0, idx] += v * much * (1 - pan) * 2
        y[1, idx] += v * much * pan * 2
    return y, t


# The ball
save("pass", thump(210, 95, 0.22, 0.55))
save("kick", thump(185, 72, 0.30, 0.9, 2300))
save("strike", hall(thump(165, 52, 0.42, 1.35, 3000), 1.2, 0.16))
save("bounce", thump(150, 88, 0.20, 0.28, 900), 0.6)
save("header", thump(300, 170, 0.14, 0.5, 1200), 0.7)
t = T(1.5)
save("post", hall(sum(a * np.sin(2 * np.pi * f * t) * np.exp(-t * d) for f, a, d in ((412, 1, 4.2), (1093, .7, 6), (2070, .45, 9), (3380, .28, 14))) + 0.6 * band(noise(len(t)), 900, 5000) * np.exp(-t * 90), 1.2, 0.18))
t = T(0.75)
save("net", band(noise(len(t)), 1400, 6500) * np.exp(-((t - 0.10) / 0.11) ** 2) * (1 + 0.5 * np.sin(2 * np.pi * 46 * t)) + 0.5 * low(noise(len(t)), 220) * np.exp(-t * 14), 0.6)
save("catch", thump(120, 70, 0.22, 0.9, 1100))
save("parry", thump(170, 90, 0.24, 1.0, 2400))
# Bodies on grass
t = T(0.30)
save("tackle", thump(130, 60, 0.30, 1.1, 1500) + 0.5 * band(noise(len(t)), 500, 3200) * np.exp(-t * 16))
t = T(0.85)
save("slide", band(noise(len(t)), 700, 5200) * np.minimum(1, t / 0.05) * np.exp(-t * 3.6) * (0.75 + 0.25 * low(noise(len(t)), 30) * 12), 0.55)
t = T(0.28)
save("skill", band(noise(len(t)), 900, 5200) * np.exp(-((t - 0.09) / 0.055) ** 2), 0.4)
save("wall", hall(tone(520 + 380 * np.exp(-T(0.5) * 16)) * np.exp(-T(0.5) * 9) + 0.35 * band(noise(len(T(0.5))), 2500, 9000) * np.exp(-T(0.5) * 22), 1.0, 0.25), 0.55)
# The referee
save("whistle", whistle([(0.34, 0.05)]), 0.6)
save("whistle-long", whistle([(0.28, 0.12), (0.28, 0.12), (0.95, 0.1)]), 0.6)
# The Pulse: gathered, let go, met
t = T(1.25)
k = t / t[-1]
rise = tone(70 + 330 * k ** 2) * 0.5 + tone(140 + 662 * k ** 2) * 0.3 + tone(211 + 1330 * k ** 2) * 0.16
save("gather", (rise * (0.7 + 0.3 * np.sin(2 * np.pi * np.cumsum(7 + 26 * k) / RATE)) + 0.5 * k * band(noise(len(t)), 900, 7000)) * k ** 1.3)
t = T(1.9)
save("release", hall(tone(42 + 130 * np.exp(-t * 7)) * np.exp(-t * 2.6) * 1.3 + band(noise(len(t)), 300, 9000) * np.exp(-t * 7) * 0.8 + tone(880 + 900 * np.exp(-t * 3)) * np.exp(-t * 4) * 0.18, 1.8, 0.3))
t = T(1.6)
save("pulse", hall(tone(55 + 240 * np.exp(-t * 11)) * np.exp(-t * 3.4) * 1.4 + band(noise(len(t)), 600, 11000) * np.exp(-t * 5.5) * 0.7 + tone(1500 * np.exp(-t * 1.6)) * np.exp(-t * 3) * 0.22, 1.6, 0.3))
t = T(1.4)
save("meet", hall(sum(np.sin(2 * np.pi * f * t + i) * np.exp(-t * d) for i, (f, d) in enumerate(((66, 3), (233, 5), (349, 6), (699, 8), (1109, 11)))) + band(noise(len(t)), 400, 8000) * np.exp(-t * 14), 1.6, 0.3))
t = T(1.6)
save("struggle", (tone(90 + 20 * np.sin(2 * np.pi * 6 * t)) + 0.6 * tone(271 + 40 * np.sin(2 * np.pi * 9 * t)) + 0.6 * band(noise(len(t)), 1200, 8000) * (0.6 + 0.4 * np.sin(2 * np.pi * 27 * t))) * np.minimum(1, t / 0.15), 0.6)
t = T(0.9)
save("ready", hall(sum(np.sin(2 * np.pi * f * np.maximum(0, t - d)) * np.exp(-np.maximum(0, t - d) * 7) * (t > d) for f, d in ((659, 0), (988, .09), (1319, .18))), 1.2, 0.3), 0.5)
# The stands
y, _ = people(14, 170, 1.0, 420, True)
swell = 1 + 0.16 * np.sin(2 * np.pi * np.arange(y.shape[1]) / y.shape[1] * 3)
save("crowd", y * swell, 0.55, True)
y, _ = people(9, 235, 1.12, 700, True)
save("crowd-loud", y, 0.7, True)
y, t = people(5.5, 260, 1.2, 620)
save("goal", y * np.minimum(1, t / 0.16) * np.exp(-np.maximum(0, t - 2.2) * 1.0))
y, t = people(1.9, 175, 0.72, 90)
save("ooh", y * np.minimum(1, t / 0.12) * np.exp(-np.maximum(0, t - 0.55) * 2.6), 0.6)
# Weather: a wash with single drops in it, and a soft wind
n = 9 * RATE
def loop(shape):
    f = np.abs(np.fft.fftfreq(n, 1 / RATE))
    y = np.array([np.real(np.fft.ifft(np.fft.fft(noise(n)) * shape(f))) for _ in range(2)])
    return y / np.std(y)
y = loop(lambda f: np.exp(-((f - 2600) / 3200.0) ** 2) * 0.6 + np.exp(-((f - 500) / 420.0) ** 2) * 0.35)
for _ in range(900):
    m = int(rng.uniform(0.006, 0.03) * RATE); at = rng.integers(0, n); tt = np.arange(m) / RATE
    drop = np.sin(2 * np.pi * rng.uniform(900, 4200) * tt) * np.exp(-tt * rng.uniform(120, 420)) * rng.uniform(0.5, 3.0)
    y[rng.integers(0, 2), (at + np.arange(m)) % n] += drop
save("rain", y, 0.5, True)
t = np.arange(n) / n
y = loop(lambda f: np.exp(-((f - 260) / 190.0) ** 2) + 0.10 * np.exp(-((f - 900) / 300.0) ** 2))
save("snow", y * (1 + 0.45 * np.sin(2 * np.pi * t) + 0.2 * np.sin(2 * np.pi * 3 * t + 1)), 0.4, True)
print("\n".join(sorted(os.listdir(OUT))))
