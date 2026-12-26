"""Makes Hunter Inbound's voices, blows, doors and rooms, so they are our own and licence-free. Music is separate: see
unity/THIRD_PARTY_NOTICES.md.

Run:  python design/sounds/synth_hunter_sounds.py [folder]     (needs numpy, scipy and ffmpeg)
Voices are a throat (pulses with jitter) through a mouth (resonances that move from one vowel to the next).
"""
import os
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt, iirpeak, lfilter, fftconvolve

RATE = 44100
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "BombayBlues", "Audio", "Hunter")
rng = np.random.default_rng(81)
T = lambda s: np.arange(int(s * RATE)) / RATE
noise = lambda n: rng.standard_normal(n)


def band(x, a, b, order=2):
    return sosfilt(butter(order, [a, b], "bandpass", fs=RATE, output="sos"), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz, "lowpass", fs=RATE, output="sos"), x)


def high(x, hz, order=2):
    return sosfilt(butter(order, hz, "highpass", fs=RATE, output="sos"), x)


def curve(t, points):
    x, y = zip(*points)
    return np.interp(t / t[-1], x, y)


def sine(f, t):
    return np.sin(2 * np.pi * np.cumsum(np.broadcast_to(f, t.shape)) / RATE)


def slow(n, hz):
    """Something that wanders, about hz times a second, -1..1."""
    k = max(4, int(n / RATE * hz) + 3)
    return np.interp(np.linspace(0, k - 1, n), np.arange(k), rng.uniform(-1, 1, k))


VOWELS = {"a": (850, 1300, 2700), "i": (330, 2500, 3200), "u": (350, 800, 2400), "e": (550, 1950, 2700), "o": (500, 900, 2500), "m": (260, 1000, 2100)}


def voice(t, pitch, mouth, size=1.0, breath=0.1, rough=0.0, shake=0.0):
    """pitch and mouth: points over the whole of it. size: 0.7 small, 2 huge. rough: the false folds of a growl."""
    n = len(t)
    f = curve(t, pitch) * (1 + 0.012 * slow(n, 30) + shake * np.sin(2 * np.pi * 7.5 * t + slow(n, 5)))
    phase = np.cumsum(f) / RATE
    p = phase % 1
    pulse = np.where(p < 0.6, 3 * (p / 0.6) ** 2 - 2 * (p / 0.6) ** 3, np.where(p < 0.72, 1 - (p - 0.6) / 0.12, 0))
    pulse = np.diff(pulse, prepend=0) * 60
    if rough:
        pulse *= 1 + rough * np.sign(np.sin(np.pi * phase + slow(n, 20))) + rough * 0.7 * slow(n, 90)
    source = pulse + breath * noise(n) * (0.4 + 0.6 * (p < 0.6))
    out = np.zeros(n)
    marks = [m[0] for m in mouth]
    for i, (at, v) in enumerate(mouth):
        a, b = marks[max(0, i - 1)], marks[min(len(marks) - 1, i + 1)]
        k = t / t[-1]
        weight = np.interp(k, [a, at, b] if a < at < b else ([at, b] if at < b else [a, at]), [0, 1, 0] if a < at < b else ([1, 0] if at < b else [0, 1])) if len(mouth) > 1 else np.ones(n)
        part = np.zeros(n)
        for f0, wide, loud in zip(VOWELS[v], (90, 130, 190), (1, 0.6, 0.35)):
            c = min(f0 / size, RATE * 0.45)
            b_, a_ = iirpeak(c, c / (wide * (1 + size) / 2), fs=RATE)
            part += lfilter(b_, a_, source) * loud
        out += part * weight
    return out + 0.05 * high(source, 3000)


def shape(t, attack, decay):
    return np.clip(t / attack, 0, 1) * np.exp(-np.clip(t - attack, 0, None) / decay)


def hall(x, seconds=1.2, much=0.25):
    t = T(seconds)
    tail = low(noise(len(t)), 3500) * np.exp(-t / (seconds / 5))
    wet = fftconvolve(np.concatenate([x, np.zeros(len(t))]), tail / np.sqrt(np.sum(tail**2)))[: len(x) + len(t)]
    wet[: len(x)] += x / max(much, 1e-3)
    return wet * much


def tap(t, f, decay):
    return np.sin(2 * np.pi * f * t) * np.exp(-t / decay)


def bell(t, f, decay, partials=((1, 1), (2.0, 0.6), (2.76, 0.45), (5.4, 0.25), (8.9, 0.12))):
    return sum(a * np.sin(2 * np.pi * f * k * t) * np.exp(-t / (decay / k**0.6)) for k, a in partials)


MADE = {}


def make(name, x, peak=0.85, loop=False):
    MADE[name] = (np.asarray(x, float), peak, loop)


def write(item):
    name, (x, peak, loop) = item
    x = x / np.max(np.abs(x)) * peak
    if loop:
        k = int(0.6 * RATE)
        head = x[:k] * np.sin(np.linspace(0, np.pi / 2, k)) + x[-k:] * np.cos(np.linspace(0, np.pi / 2, k))
        x = np.concatenate([head, x[k:-k]])
    else:
        k = min(len(x), int(0.02 * RATE))
        x[-k:] *= np.linspace(1, 0, k)
    with tempfile.TemporaryDirectory() as d:
        wavfile.write(d + "/a.wav", RATE, (x * 32767).astype(np.int16))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", d + "/a.wav", "-c:a", "libvorbis", "-q:a", "5", os.path.join(OUT, name + ".ogg")], check=True)


def body():
    noise(4 * 2 * len(T(0.16)))  # sounds that are gone drew these; skipped, so that all the others stay as they were
    for i in range(2):
        t = T(0.30)
        make(f"jump{i + 1}", band(noise(len(t)), 300, 1500) * shape(t, 0.05, 0.07) + 0.7 * tap(t, 90, 0.04), 0.5)
        t = T(0.35)
        make(f"land{i + 1}", 1.5 * tap(t, 72 - 8 * i, 0.07) + 0.8 * band(noise(len(t)), 250, 1800) * np.exp(-t / 0.03), 0.75)
        t = T(0.25)
        make(f"grab{i + 1}", band(noise(len(t)), 500, 2200) * shape(t, 0.03, 0.03) + 0.9 * tap(t, 160 + 30 * i, 0.03), 0.6)
        t = T(0.40)
        make(f"throw{i + 1}", band(noise(len(t)), 500, 2400) * np.exp(-(((t - 0.14) / 0.06) ** 2)), 0.6)
        t = T(0.55)
        make(f"swing{i + 1}", band(noise(len(t)), 160, 900) * np.exp(-(((t - 0.36) / 0.10) ** 2)) + 0.3 * band(noise(len(t)), 1500, 4000) * np.exp(-(((t - 0.42) / 0.05) ** 2)), 0.75)
        t = T(0.5)
        wet = band(noise(len(t)), 900, 3800) * np.exp(-t / 0.035) * (1 + 0.8 * slow(len(t), 160))
        make(f"strike{i + 1}", 2.0 * tap(t, 62, 0.08) + wet + 0.6 * band(noise(len(t)), 200, 700) * np.exp(-t / 0.08), 0.9)
    for i in range(3):
        t = T(0.35)
        make(f"knock{i + 1}", 1.4 * tap(t, 105 + 25 * i, 0.05) + 0.9 * tap(t, 310 + 40 * i, 0.025) + 0.6 * band(noise(len(t)), 400, 2600) * np.exp(-t / 0.02), 0.8)
    t = T(0.55)
    make("free1", band(noise(len(t)), 400, 2800) * shape(t, 0.06, 0.12) + 0.8 * sine(curve(t, [(0, 180), (0.4, 520), (1, 620)]), t) * shape(t, 0.02, 0.12))


def steps():
    """Feet. A player's: heel, then sole, on a hard floor. A monster's: what a tyrannosaur's would be, a boom in the ground.
    A phone's speaker plays nothing under about 150 Hz, so the boom is bent until it has overtones there."""
    for i in range(4):
        t = T(0.24)
        toe = np.clip(t - 0.055 - 0.008 * i, 0, None)
        heel = 0.7 * tap(t, 165 + 18 * i, 0.018) + 1.5 * band(noise(len(t)), 500, 1700 + 200 * i) * np.exp(-t / 0.009)
        sole = 1.3 * band(noise(len(t)), 350, 1300 + 150 * i) * (toe > 0) * shape(toe, 0.006, 0.022)
        make(f"step{i + 1}", heel + sole, 0.6)
    for i in range(3):
        t = T(1.1)
        boom = sine(30 + (62 - 5 * i) * np.exp(-t / 0.07), t) * shape(t, 0.006, 0.22)
        crush = low(noise(len(t)), 260) * shape(t, 0.012, 0.16) * 2.2
        grit = band(noise(len(t)), 300, 1400) * shape(np.clip(t - 0.03, 0, None), 0.02, 0.07) * 0.9
        make(f"thump{i + 1}", hall(np.tanh(2.6 * (boom + 0.5 * crush)) + 0.9 * tap(t, 170 - 12 * i, 0.08) + grit, 0.6, 0.22), 0.95)


def voices():
    for i in range(3):
        t = T(0.55 + 0.1 * i)
        make(f"whimper{i + 1}", voice(t, [(0, 520 + 60 * i), (0.3, 700 + 50 * i), (1, 430)], [(0, "m"), (0.4, "i"), (1, "m")], 0.72, 0.25, 0, 0.05) * shape(t, 0.08, 0.35), 0.5)
        t = T(1.15 + 0.15 * i)
        gulp = np.clip(np.sin(2 * np.pi * (2.6 + 0.3 * i) * t) + 0.35, 0, 1) ** 0.7
        make(f"sob{i + 1}", voice(t, [(0, 560), (0.2, 720 + 50 * i), (0.6, 560), (1, 420)], [(0, "e"), (0.5, "a"), (1, "u")], 0.74, 0.35, 0, 0.06) * gulp * shape(t, 0.05, 1.4), 0.6)
    for i in range(4):
        t = T(0.95 + 0.2 * i)
        top = 1350 + 180 * i
        x = voice(t, [(0, 700), (0.10, top), (0.6, top * 0.94), (1, 760)], [(0, "e"), (0.15, "a"), (0.8, "a"), (1, "e")], 0.68, 0.18, 0.18 + 0.05 * i, 0.03)
        make(f"shriek{i + 1}", np.tanh(1.6 * x / np.std(x) / 3) * np.clip(t / 0.02, 0, 1) * np.clip((t[-1] - t) / 0.25, 0, 1), 0.9)
        t = T(0.42 + 0.06 * i)
        beats = np.clip(np.sin(2 * np.pi * (6 + i) * t), 0, 1)
        make(f"chatter{i + 1}", voice(t, [(0, 480 + 60 * i), (0.5, 640 + 40 * i), (1, 520 - 40 * i)], [(0, "o"), (0.5, "a" if i % 2 else "i"), (1, "u")], 0.72, 0.12) * beats, 0.4)
    for i in range(3):
        t = T(1.5 + 0.3 * i)
        make(f"growl{i + 1}", voice(t, [(0, 52), (0.4, 68 + 6 * i), (1, 46)], [(0, "m"), (0.5, "o"), (1, "m")], 1.9, 0.5, 0.7) * shape(t, 0.25, 1.0) + 0.0, 0.7)
    for i in range(2):
        t = T(1.7 + 0.3 * i)
        x = voice(t, [(0, 85), (0.2, 150 + 20 * i), (0.7, 120), (1, 60)], [(0, "u"), (0.25, "a"), (0.75, "a"), (1, "o")], 1.75, 0.6, 0.8)
        make(f"roar{i + 1}", hall(np.tanh(2 * x / np.std(x) / 2.5) * shape(t, 0.10, 1.1), 1.4, 0.3), 0.95)
    t = T(3.0)
    x = voice(t, [(0, 60), (0.12, 105), (0.6, 92), (1, 44)], [(0, "u"), (0.2, "o"), (0.6, "a"), (1, "u")], 2.3, 0.45, 0.6)
    horn = sum(np.sin(2 * np.pi * np.cumsum(curve(t, [(0, 48), (0.12, 66), (0.7, 62), (1, 40)])) * k / RATE) / k for k in range(1, 9))
    make("bellow1", hall((np.tanh(1.8 * x / np.std(x) / 2) + 0.8 * horn / np.std(horn) / 2) * np.clip(t / 0.15, 0, 1) * np.clip((t[-1] - t) / 0.9, 0, 1), 2.4, 0.4), 0.98)
    t = T(1.3)
    make("warn1", sine(curve(t, [(0, 41), (1, 49)]), t) * curve(t, [(0, 0), (0.9, 1), (1, 0)]) + 0.25 * band(noise(len(t)), 60, 260) * curve(t, [(0, 0), (1, 1)]), 0.75)
    t = T(1.1)
    x = voice(t, [(0, 110), (0.15, 190), (1, 80)], [(0, "a"), (1, "o")], 1.6, 0.9, 0.7)
    make("shout1", hall(np.tanh(2.4 * x / np.std(x) / 2) * shape(t, 0.03, 0.5) + 0.7 * band(noise(len(t)), 80, 900) * shape(t, 0.02, 0.25), 1.2, 0.3), 0.98)
    t = T(0.75)
    make("pounce1", voice(t, [(0, 80), (0.4, 190), (1, 110)], [(0, "o"), (0.5, "a"), (1, "e")], 1.6, 0.5, 0.7) * shape(t, 0.05, 0.4) + 6 * band(noise(len(t)), 200, 1200) * np.exp(-(((t - 0.2) / 0.12) ** 2)), 0.85)
    t = T(0.62)
    make("whistle1", sine(curve(t, [(0, 1500), (0.35, 2300), (0.5, 1700), (0.8, 2600), (1, 2500)]), t) * np.clip(t / 0.03, 0, 1) * np.clip((t[-1] - t) / 0.1, 0, 1) + 0.12 * band(noise(len(t)), 1800, 3500), 0.55)


def tools():
    t = T(4.0)
    rev = curve(t, [(0, 25), (0.10, 60), (0.24, 128), (0.95, 134), (1, 90)])
    phase = np.cumsum(rev) / RATE
    motor = np.sign(np.sin(2 * np.pi * phase)) * 0.4 + sum(np.sin(2 * np.pi * phase * k) / k for k in (1, 2, 3, 5, 7))
    x = np.tanh(1.5 * motor * (1 + 0.3 * slow(len(t), 40))) + 0.5 * band(noise(len(t)), 1800, 6500) * (rev / 134) ** 2 + 0.25 * np.sin(2 * np.pi * phase * 23)
    make("saw1", x * np.clip(t / 0.1, 0, 1) * np.clip((t[-1] - t) / 0.2, 0, 1), 0.85)
    t = T(1.6)
    make("slam1", hall(2.4 * sine(curve(t, [(0, 85), (0.1, 38), (1, 28)]), t) * np.exp(-t / 0.35) + band(noise(len(t)), 120, 1800) * np.exp(-t / 0.10) + 0.5 * band(noise(len(t)), 800, 5000) * np.exp(-t / 0.4) * np.clip(slow(len(t), 60), 0, 1), 1.2, 0.35), 0.98)
    t = T(0.8)
    links = sum(tap(np.clip(t - a, 0, None), f, 0.012) * (t >= a) for a, f in zip(np.arange(0.02, 0.6, 0.028), rng.uniform(1800, 4200, 40)))
    make("rope1", links + 0.6 * band(noise(len(t)), 600, 3000) * np.exp(-(((t - 0.12) / 0.09) ** 2)), 0.7)
    for i in range(2):
        t = T(0.12)
        make(f"click{i + 1}", tap(t, 2300 + 500 * i, 0.006) + 0.7 * tap(np.clip(t - 0.03, 0, None), 1500, 0.008) * (t > 0.03), 0.5)
    t = T(0.7)
    make("leap1", sine(curve(t, [(0, 140), (0.5, 620), (1, 760)]), t) * shape(t, 0.03, 0.18) + 0.7 * band(noise(len(t)), 500, 3500) * shape(t, 0.04, 0.16), 0.7)
    t = T(1.3)
    make("smoke1", low(noise(len(t)), 1600) * shape(t, 0.03, 0.4) + 1.2 * tap(t, 58, 0.10), 0.7)
    t = T(3.1)
    make("fuse1", band(noise(len(t)), 2500, 9000) * (0.6 + 0.4 * np.abs(slow(len(t), 45))) * curve(t, [(0, 0.4), (1, 1)]), 0.45)
    t = T(2.4)
    make("boom1", hall(np.tanh(3 * sine(curve(t, [(0, 110), (0.06, 44), (1, 24)]), t) * np.exp(-t / 0.5) + 2.2 * low(noise(len(t)), 900) * np.exp(-t / 0.22)) + 0.4 * band(noise(len(t)), 700, 5000) * np.exp(-t / 0.7) * np.clip(slow(len(t), 50), 0, 1), 2.0, 0.45), 0.99)


def rooms():
    for i in range(2):
        t = T(0.75)
        creak = sum(tap(np.clip(t - a, 0, None), 420 + 60 * i + 90 * slow(1, 1)[0], 0.02) * (t >= a) for a in np.cumsum(rng.uniform(0.012, 0.03, 18)))
        make(f"door{i + 1}", 0.5 * creak * np.exp(-t / 0.4) + 1.3 * tap(np.clip(t - 0.33, 0, None), 88, 0.08) * (t > 0.33) + 0.7 * band(noise(len(t)), 200, 1500) * np.exp(-np.clip(t - 0.33, 0, None) / 0.03) * (t > 0.33), 0.75)
    t = T(1.4)
    cracks = sum(band(noise(len(t)), 500, 4500) * np.exp(-np.clip(t - a, 0, None) / 0.02) * (t >= a) * g for a, g in ((0, 1), (0.05, 0.8), (0.13, 0.6), (0.62, 1.0)))
    make("break1", hall(cracks + 1.8 * tap(t, 66, 0.09) + 2.0 * tap(np.clip(t - 0.62, 0, None), 52, 0.12) * (t > 0.62), 1.0, 0.3), 0.95)
    t = T(1.0)
    rattle = band(noise(len(t)), 900, 6000) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 34 * t))) * (t < 0.33)
    make("shutter1", hall(0.6 * rattle + 2.0 * tap(np.clip(t - 0.33, 0, None), 74, 0.16) * (t > 0.33) + 0.7 * bell(np.clip(t - 0.33, 0, None), 260, 0.25) * (t > 0.33), 1.6, 0.35), 0.95)
    t = T(1.3)
    drops = sum(sine(curve(np.clip(t - a, 0, None) + 1e-6, [(0, f), (1, f * 1.7)]), t) * np.exp(-np.clip(t - a, 0, None) / 0.03) * (t >= a) for a, f in zip(rng.uniform(0.1, 0.9, 16), rng.uniform(500, 1500, 16)))
    make("splash1", 1.4 * band(noise(len(t)), 300, 5000) * shape(t, 0.02, 0.22) + 0.25 * drops + tap(t, 70, 0.10), 0.85)
    t = T(1.1)
    make("heal1", sum(bell(np.clip(t - 0.08 * i, 0, None), f, 0.35) * (t >= 0.08 * i) for i, f in enumerate((523.3, 659.3, 784.0, 1046.5))), 0.55)
    t = T(0.9)
    make("piece1", tap(t, 210, 0.05) + 0.6 * bell(t, 880, 0.3) + 0.6 * bell(np.clip(t - 0.12, 0, None), 1318.5, 0.4) * (t > 0.12), 0.65)
    t = T(4.0)
    click = np.clip(np.sin(2 * np.pi * curve(t, [(0, 3), (0.3, 18), (1, 18)]).cumsum() / RATE), 0.7, 1) - 0.7
    make("show1", high(click * noise(len(t)), 900) * 6 + 0.5 * sine(curve(t, [(0, 30), (0.3, 96), (1, 98)]), t) + 1.2 * tap(t, 140, 0.05), 0.7)
    t = T(2.6)
    make("bell1", hall(sum(bell(np.clip(t - a, 0, None), 1760, 0.9) * (t >= a) for a in (0, 0.35, 0.7)), 1.5, 0.3), 0.8)
    t = T(2.6)
    wet = band(noise(len(t)), 500, 3500) * np.clip(slow(len(t), 26), 0, 1) ** 2 * curve(t, [(0, 0), (0.4, 1), (0.8, 0.8), (1, 0)])
    make("turn1", 2.2 * wet + voice(t, [(0, 420), (0.4, 260), (0.7, 90), (1, 70)], [(0, "e"), (0.5, "a"), (1, "o")], 1.3, 0.4, 0.8) / 2 * curve(t, [(0, 0.2), (0.5, 1), (1, 0.4)]), 0.9)
    t = T(1.6)
    make("dead1", 1.5 * sine(curve(t, [(0, 150), (0.4, 62), (1, 48)]), t) * np.exp(-t / 0.5) + 0.4 * band(noise(len(t)), 150, 700) * np.exp(-t / 0.4), 0.8)
    t = T(1.1)
    make("back1", sine(curve(t, [(0, 120), (1, 420)]), t) * curve(t, [(0, 0), (0.7, 1), (1, 0)]) + 0.6 * band(noise(len(t)), 400, 2600) * curve(t, [(0, 0), (0.8, 1), (1, 0)]), 0.55)
    t = T(0.6)
    make("stone1", band(noise(len(t)), 180, 1300) * (0.4 + 0.6 * np.abs(slow(len(t), 70))) * curve(t, [(0, 0), (0.2, 1), (1, 0)]) + 0.6 * tap(t, 82, 0.06), 0.8)
    t = T(0.14)
    make("tick1", tap(t, 900, 0.02) + 0.5 * tap(t, 1800, 0.01), 0.45)
    t = T(2.2)
    make("unlock1", sum(bell(np.clip(t - 0.12 * i, 0, None), f, 0.6) * (t >= 0.12 * i) for i, f in enumerate((440, 554.4, 659.3, 880, 1108.7))), 0.6)
    t = T(3.4)
    make("lose1", hall(sum(voice(t, [(0, f), (0.6, f * 0.94), (1, f * 0.75)], [(0, "o"), (1, "u")], 1.4, 0.1) for f in (110, 130.8, 164.8)) * shape(t, 0.3, 1.4), 1.6, 0.4), 0.7)
    t = T(3.0)
    make("win1", hall(sum(bell(np.clip(t - a, 0, None), f, 0.9) * (t >= a) for a, f in ((0, 392), (0.14, 493.9), (0.28, 587.3), (0.42, 784), (0.42, 987.8), (0.42, 1174.7))), 1.4, 0.3), 0.7)


def places():
    t = T(0.9)
    beat = lambda a, g: g * np.sin(2 * np.pi * (52 - 14 * np.clip(t - a, 0, None) / 0.2) * np.clip(t - a, 0, None)) * np.exp(-np.clip(t - a, 0, None) / 0.07) * (t >= a)
    make("heart", low(beat(0.02, 1) + beat(0.24, 0.7), 160), 0.95)
    t = T(24.6)
    n = len(t)
    rain = band(noise(n), 900, 7000) * (0.7 + 0.3 * slow(n, 0.4)) * 0.10 + low(noise(n), 220) * 0.5 * (0.6 + 0.4 * slow(n, 0.2))
    drips = np.zeros(n)
    for a in np.sort(rng.uniform(0.3, 23, 20)):
        k = int(a * RATE)
        d = T(0.5)
        f = rng.uniform(700, 1700)
        drips[k : k + len(d)] += (np.sin(2 * np.pi * (f + 500 * d) * d) * np.exp(-d / 0.04))[: n - k] * rng.uniform(0.2, 0.7)
    groan = voice(t, [(0, 60), (0.3, 70), (0.5, 52), (1, 60)], [(0, "u"), (1, "o")], 2.2, 0.05) * np.clip(slow(n, 0.25), 0, 1) ** 3
    make("regal-air", rain + hall(drips, 1.5, 0.35)[:n] * 0.5 + 0.10 * groan / np.std(groan), 0.5, True)
    waves = sum(band(noise(n), 200, 2600) * np.clip(np.sin(2 * np.pi * t / p + q), 0, 1) ** 2.5 for p, q in ((8.2, 0), (6.1, 2.0), (12.3, 4)))
    wind = band(noise(n), 250, 700) * (0.5 + 0.5 * slow(n, 0.3))
    boards = sum(tap(np.clip(t - a, 0, None), f, 0.05) * (t >= a) for a, f in zip(rng.uniform(1, 23, 7), rng.uniform(180, 420, 7)))
    make("lodge-air", 0.7 * waves + 0.5 * wind + 0.7 * boards, 0.5, True)
    # The school: rain in the banyan, tube lights humming, a tap, and a bell a long way off.
    leaves = band(noise(n), 1800, 9000) * (0.5 + 0.5 * slow(n, 0.5)) * 0.10 + low(noise(n), 260) * 0.35
    hum = sum(np.sin(2 * np.pi * 100 * k * t) / k ** 1.4 for k in (1, 2, 3, 4)) * (0.018 + 0.006 * slow(n, 0.6))
    tap_ = sum(tap(np.clip(t - a, 0, None), 1150 + 60 * (i % 3), 0.03) * (t >= a) for i, a in enumerate(np.arange(0.8, 23.5, 2.7)))
    far = hall(bell(np.clip(t - 9.0, 0, None), 660, 1.6) * (t >= 9.0), 2.4, 0.9)[:n]
    make("school-air", leaves + hum + 0.16 * hall(tap_, 1.2, 0.4)[:n] + 0.05 * far, 0.5, True)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for part in (body, voices, tools, rooms, places, steps):
        part()
    with ThreadPoolExecutor(8) as pool:
        list(pool.map(write, MADE.items()))
    print(len(MADE), "sounds", round(sum(os.path.getsize(os.path.join(OUT, n + ".ogg")) for n in MADE) / 1e3), "kB")
