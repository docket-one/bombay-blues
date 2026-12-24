"""Makes Drone Racer's effects and place sounds, so they are our own and licence-free. Music is separate:
see unity/THIRD_PARTY_NOTICES.md. The player's own motors are made live in DroneSound.cs.

Run:  python design/sounds/synth_drone_sounds.py      (needs numpy, scipy and ffmpeg)
Motor and rush character follow a measured recording of real racing (docs/references/drone-racing.md).
"""
import os
import subprocess
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "BombayBlues", "Audio", "DroneRacer")
rng = np.random.default_rng(26)


def T(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(n):
    return rng.standard_normal(n)


def band(x, low, high):
    return sosfilt(butter(2, [low, high], "bandpass", fs=RATE, output="sos"), x)


def low(x, hz):
    return sosfilt(butter(2, hz, "lowpass", fs=RATE, output="sos"), x)


def glide(f0, f1, t, tau=None):
    """A sine sliding from f0 to f1."""
    k = t / t[-1] if tau is None else 1 - np.exp(-t / tau)
    return np.sin(2 * np.pi * np.cumsum(f0 + (f1 - f0) * k) / RATE)


def hump(t, peak, width):
    return np.exp(-(((t - peak) / width) ** 2))


def sweep(t, freqs, amp):
    """Air rushing past: noise whose colour moves through freqs."""
    n = noise(len(t))
    out = np.zeros(len(t))
    for i, f in enumerate(freqs):
        out += band(n, f * 0.7, f * 1.4) * hump(t, t[-1] * (i + 0.5) / len(freqs), t[-1] / len(freqs))
    return out * amp


def chime(f, t, decay, start=0.0):
    k = np.clip(t - start, 0, None)
    body = np.sin(2 * np.pi * f * k) + 0.35 * np.sin(2 * np.pi * f * 2.01 * k) * np.exp(-k / (decay * 0.5)) + 0.12 * np.sin(2 * np.pi * f * 3.98 * k) * np.exp(-k / (decay * 0.2))
    return body * np.exp(-k / decay) * np.clip((t - start) * 400, 0, 1)


def save(name, x, peak=0.85):
    x = np.asarray(x, float)
    x = x / np.max(np.abs(x)) * peak
    fade = min(len(x), int(0.012 * RATE))
    x[-fade:] = (x[-fade:].T * np.linspace(1, 0, fade)).T
    wavfile.write(os.path.join(OUT, name + ".wav"), RATE, (x * 32767).astype(np.int16))


def effects():
    t = T(0.55)
    save("gate", sweep(t, [500, 1400, 2600, 1200], 1.0) * 0.9 + 0.30 * (chime(880, t, 0.13, 0.05) + chime(1318.5, t, 0.16, 0.09)))
    t = T(1.1)
    save("stunt-gate", 0.8 * sweep(t, [400, 1500, 3200, 2000, 900], 1.0) + 0.26 * sum(chime(f, t, 0.28, 0.05 + 0.055 * i) for i, f in enumerate([659.3, 880, 1108.7, 1318.5, 1760])) + 0.5 * glide(120, 45, t, 0.08) * np.exp(-t / 0.18))
    t = T(0.30)
    save("hoop", sweep(t, [700, 2200, 1100], 1.0))
    t = T(0.45)
    save("missed", (glide(196, 185, t) + 0.4 * np.sign(glide(98, 92, t))) * np.where(t < 0.18, 1, 0.8) * np.exp(-t / 0.22) * np.clip(t * 200, 0, 1))
    # One full turn: the rush comes round twice.
    t = T(0.72)
    save("trick", sweep(t, [500, 900, 1700, 2600, 1500], 1.0) * (0.45 + 0.55 * np.sin(2 * np.pi * t / 0.62) ** 2))
    t = T(0.8)
    save("stunt", sum(chime(f, t, 0.2, 0.07 * i) for i, f in enumerate([587.3, 880, 1174.7])))
    t = T(0.5)
    save("near", band(noise(len(t)), 250, 1500) * hump(t, 0.13, 0.055) * 1.6 + band(noise(len(t)), 1500, 5500) * hump(t, 0.10, 0.045) + 0.35 * low(noise(len(t)), 220) * hump(t, 0.16, 0.09) * 4)
    t = T(0.38)
    grit = np.clip(np.abs(low(noise(len(t)), 60)) * 14, 0, 1)
    save("scrape", (band(noise(len(t)), 1800, 6500) * 0.8 + 0.5 * np.sin(2 * np.pi * 2310 * t + 6 * np.sin(2 * np.pi * 47 * t))) * (0.25 + grit) * np.exp(-t / 0.13))
    t = T(1.5)
    x = low(noise(len(t)), 900) * np.exp(-t / 0.10) * 3 + 1.2 * glide(110, 34, t, 0.07) * np.exp(-t / 0.22)
    for f, d in ((523, .20), (811, .16), (1287, .12), (1933, .09), (2871, .06)):
        x += 0.28 * np.sin(2 * np.pi * f * t) * np.exp(-t / d)
    # Carbon and plastic coming down after.
    for _ in range(16):
        s, f = rng.uniform(0.12, 1.15), rng.uniform(1100, 4200)
        k = np.clip(t - s, 0, None)
        x += (t >= s) * rng.uniform(0.08, 0.34) * (1.2 - s) * np.sin(2 * np.pi * f * k) * np.exp(-k / rng.uniform(0.008, 0.03))
    save("crash", x, 0.95)
    # The motors spin up again.
    t = T(0.9)
    save("back", (glide(60, 190, t) + 0.5 * glide(180, 570, t) + 0.25 * glide(360, 1140, t)) * np.sin(np.pi * np.clip(t / 0.9, 0, 1)) ** 0.7)
    t = T(1.0)
    save("boost", 1.3 * glide(150, 38, t, 0.06) * np.exp(-t / 0.16) + sweep(t, [300, 1100, 2400, 1500, 700], 1.0) * 1.1)
    t = T(0.22)
    save("count", chime(523.3, t, 0.07) + 0.4 * glide(220, 160, t) * np.exp(-t / 0.04), 0.75)
    t = T(0.9)
    save("go", chime(1046.5, t, 0.28) + 0.6 * chime(1568, t, 0.24, 0.02) + 0.8 * glide(160, 48, t, 0.07) * np.exp(-t / 0.18))
    t = T(1.0)
    save("lap", sum(chime(f, t, 0.24, 0.10 * i) for i, f in enumerate([659.3, 987.8, 1318.5])))
    t = T(2.6)
    x = sum(chime(f, t, 0.35, 0.13 * i) for i, f in enumerate([523.3, 659.3, 784.0])) + sum(chime(f, t, 0.9, 0.42) for f in (523.3, 659.3, 784.0, 1046.5)) + 0.9 * glide(140, 45, np.clip(t, 0, None), 0.08) * np.exp(-t / 0.2)
    save("finish", x)
    t = T(0.5)
    save("edge", chime(440, t, 0.08) + chime(440, t, 0.08, 0.2), 0.6)


def rival():
    # A whole number of turns in one second, so it loops without a click.
    t = T(1.0)
    x = np.zeros(len(t))
    for f, a in ((158, 1), (163, 1), (167, .9), (172, .9)):
        ph = 2 * np.pi * f * t
        x += a * (0.55 * np.sin(ph) + 0.45 * np.sin(2 * ph) + 0.8 * np.sin(3 * ph) + 0.45 * np.sin(6 * ph) + 0.2 * np.sin(9 * ph))
    hiss = np.fft.irfft(np.fft.rfft(noise(len(t))) * ((np.fft.rfftfreq(len(t), 1 / RATE) > 900) & (np.fft.rfftfreq(len(t), 1 / RATE) < 4500)), len(t))
    x = x / x.std() + 0.6 * hiss / hiss.std()
    wavfile.write(os.path.join(OUT, "rival.wav"), RATE, (x / np.max(np.abs(x)) * 0.8 * 32767).astype(np.int16))


class Loop:
    """Sounds laid round a ring, so the end runs into the start."""

    def __init__(self, seconds):
        self.n = int(seconds * RATE)
        self.x = np.zeros((self.n, 2))

    def bed(self, lo, hi, level, slow=0.0, periods=2):
        f = np.fft.rfftfreq(self.n, 1 / RATE)
        shape = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
        turn = np.arange(self.n) / self.n * 2 * np.pi
        for c in range(2):
            y = np.fft.irfft(np.fft.rfft(noise(self.n)) * np.sqrt(shape), self.n)
            swell = 1 + slow * (np.sin(periods * turn + c * 0.6) * 0.6 + np.sin((periods * 2 + 1) * turn + 1 + c) * 0.4)
            self.x[:, c] += y / y.std() * level * swell

    def add(self, start, y, level, pan=0.0):
        at = (int(start * RATE) + np.arange(len(y))) % self.n
        np.add.at(self.x[:, 0], at, y * level * np.sqrt((1 - pan) / 2))
        np.add.at(self.x[:, 1], at, y * level * np.sqrt((1 + pan) / 2))

    def save(self, name, rms_db):
        x = self.x * (10 ** (rms_db / 20) / self.x.std())
        x = np.tanh(x * 1.1) / 1.1
        raw = os.path.join(OUT, name + ".tmp.wav")
        wavfile.write(raw, RATE, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", raw, "-c:a", "libvorbis", "-q:a", "4", os.path.join(OUT, name + ".ogg")], check=True)
        os.remove(raw)


def places():
    # Night city in the rain: rain, traffic far below, horns, thunder rolling round.
    p = Loop(30)
    p.bed(900, 7000, 0.10, 0.25)
    p.bed(30, 160, 0.09, 0.5, 3)
    for _ in range(420):
        t = T(0.03)
        p.add(rng.uniform(0, 30), np.sin(2 * np.pi * rng.uniform(1500, 4800) * t) * np.exp(-t / 0.004), rng.uniform(0.02, 0.12), rng.uniform(-.9, .9))
    for s, pan in ((6.0, -.5), (21.5, .6)):
        t = T(6.5)
        roll = low(noise(len(t)), 130) * 9 * (np.exp(-t / 1.7) * (1 - np.exp(-t / 0.05))) * (0.6 + 0.4 * np.abs(low(noise(len(t)), 3) * 25).clip(0, 1.5))
        p.add(s, roll, 0.55, pan)
    for s, f, pan in ((2.2, 415, .7), (2.55, 415, .7), (13.4, 370, -.8), (17.9, 466, .3), (18.2, 466, .3), (27.0, 392, -.4)):
        t = T(0.28)
        p.add(s, low(np.sign(np.sin(2 * np.pi * f * t)) + np.sign(np.sin(2 * np.pi * f * 1.26 * t)), 1500) * np.sin(np.pi * t / t[-1]) ** 0.3, 0.018, pan)
    p.save("place-monsoon", -27)

    # Kite Day: sea breeze, sparrows, koel, temple bells, far-off horns and dhol from some rooftop.
    p = Loop(30)
    p.bed(150, 900, 0.05, 0.6, 3)
    p.bed(1800, 6000, 0.010, 0.5)
    for _ in range(46):
        s, pan, f = rng.uniform(0, 30), rng.uniform(-.9, .9), rng.uniform(3200, 5200)
        for k in range(rng.integers(2, 6)):
            t = T(rng.uniform(0.04, 0.09))
            p.add(s + k * 0.11, glide(f * rng.uniform(.9, 1.15), f * rng.uniform(.8, 1.3), t) * np.sin(np.pi * t / t[-1]), rng.uniform(.02, .07), pan)
    for s, pan in ((4.0, .6), (18.5, -.7)):
        for k in range(4):
            t = T(0.42)
            p.add(s + k * 0.85, glide(850 + 45 * k, 1220 + 60 * k, t) * np.sin(np.pi * t / t[-1]) ** 1.5, 0.07, pan)
    for s, f, pan in ((9.0, 640, -.3), (10.1, 640, -.3), (11.2, 640, -.3), (24.5, 712, .4), (25.7, 712, .4)):
        t = T(3.0)
        p.add(s, sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t / d) for r, a, d in ((1, 1, 1.1), (2.02, .6, .8), (2.74, .5, .5), (4.1, .3, .25))), 0.028, pan)
    for bar in range(8):
        for beat, deep in ((0, 1), (.75, 0), (1, 0), (1.5, 1), (2, 0), (2.75, 0), (3, 0)):
            t = T(0.3)
            y = glide(105, 62, t, .05) * np.exp(-t / .12) if deep else glide(330, 240, t, .02) * np.exp(-t / .045)
            p.add(bar * 3.75 + beat * 3.75 / 4, y, 0.05 if deep else 0.022, 0.75)
    p.save("place-kites", -30)

    # The Old Works: wind through empty windows, steel ticking and groaning, a drip, crows.
    p = Loop(30)
    p.bed(60, 420, 0.09, 0.7, 2)
    t = np.arange(p.n) / RATE
    turn = t / 30 * 2 * np.pi
    howl = np.fft.irfft(np.fft.rfft(noise(p.n)) * np.exp(-((np.fft.rfftfreq(p.n, 1 / RATE) - 520) / 22) ** 2), p.n)
    howl = howl / howl.std() * (0.5 + 0.5 * np.sin(2 * turn)) ** 2 * 0.035
    p.x[:, 0] += howl
    p.x[:, 1] += np.roll(howl, 700)
    for s, f, pan in ((3.5, 92, -.6), (15.2, 74, .5), (23.0, 118, .1)):
        t = T(2.4)
        bend = f * (1 + 0.10 * np.sin(2 * np.pi * 0.7 * t) + 0.02 * low(noise(len(t)), 9) * 8)
        ph = 2 * np.pi * np.cumsum(bend) / RATE
        p.add(s, sum(np.sin(h * ph) / h ** .7 for h in (1, 2, 3, 5, 7, 9)) * np.sin(np.pi * t / t[-1]) ** 2, 0.035, pan)
    for _ in range(26):
        t = T(0.35)
        f = rng.choice([1180, 1730, 2440])
        p.add(rng.uniform(0, 30), sum(np.sin(2 * np.pi * f * r * t) * np.exp(-t / d) for r, d in ((1, .07), (1.51, .04), (2.63, .02))), rng.uniform(.01, .05), rng.uniform(-.9, .9))
    for s, pan in ((8.0, .8), (19.4, -.5), (27.5, .3)):
        for k in range(3):
            t = T(0.26)
            caw = np.sin(2 * np.pi * np.cumsum(620 - 260 * t / t[-1]) / RATE)
            p.add(s + k * 0.42, band(np.sign(caw) * (1 + .7 * np.sign(np.sin(2 * np.pi * 88 * t))), 700, 2600) * np.sin(np.pi * t / t[-1]) ** .5, 0.05, pan)
    p.save("place-works", -28)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    effects()
    rival()
    places()
    print(sorted(os.listdir(OUT)))
