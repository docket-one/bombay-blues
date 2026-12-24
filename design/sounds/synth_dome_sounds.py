"""The Dome's crowd, made from nothing: thousands of single claps, each a short burst of filtered noise.

    python design/sounds/synth_dome_sounds.py

Writes unity/Assets/BombayBlues/Audio/Dome/applause.wav. Same output every run.
"""
import pathlib
import wave

import numpy as np

RATE = 44100
OUT = pathlib.Path(__file__).resolve().parents[2] / "unity/Assets/BombayBlues/Audio/Dome"
rng = np.random.default_rng(8)


def applause(seconds=8.0, people=420):
    n = int(seconds * RATE)
    out = np.zeros((n + RATE, 2))
    for _ in range(people):
        # Everyone claps at their own speed, joins a little late and gives up at a different time.
        gap = rng.uniform(0.17, 0.30)
        start, stop = rng.gamma(2.0, 0.22), seconds * rng.uniform(0.45, 0.92)
        far = rng.uniform(0.0, 1.0)
        level = 0.9 * (1 - far) ** 2 + 0.10
        pan = rng.uniform(0.1, 0.9)
        length = int(RATE * rng.uniform(0.010, 0.022))
        tone = rng.uniform(900, 2400)
        t = np.arange(length) / RATE
        t0 = start
        while t0 < stop:
            clap = rng.standard_normal(length) * 0.5 + np.sin(2 * np.pi * tone * t + rng.uniform(0, 6)) * 0.7
            clap *= np.exp(-t * rng.uniform(260, 420))
            # The far ones have lost their edge.
            soft = int(1 + far * 9)
            clap = np.convolve(clap, np.ones(soft) / soft, "same")
            i = int(t0 * RATE)
            end = min(i + length, len(out))
            hit = clap[: end - i] * level * rng.uniform(0.6, 1.0)
            out[i:end, 0] += hit * np.sqrt(1 - pan)
            out[i:end, 1] += hit * np.sqrt(pan)
            t0 += gap * rng.uniform(0.93, 1.07)
    # The hall answers: a soft tail.
    tail = np.exp(-np.arange(int(0.9 * RATE)) / (0.22 * RATE))[:, None] * rng.standard_normal((int(0.9 * RATE), 2))
    size = len(out) + len(tail)
    wet = np.fft.irfft(np.fft.rfft(out, size, axis=0) * np.fft.rfft(tail, size, axis=0), size, axis=0)[: len(out)]
    out = out / np.abs(out).max() + 0.55 * wet / np.abs(wet).max()
    out[-RATE // 2:] *= np.linspace(1, 0, RATE // 2)[:, None]
    return out


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    sound = applause()
    sound *= 0.7 / np.abs(sound).max()
    with wave.open(str(OUT / "applause.wav"), "wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((sound * 32767).astype("<i2").tobytes())
