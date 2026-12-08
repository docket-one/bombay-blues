"""Generates Bombay Blues' UI sounds, so they are our own and licence-free.

Run:  python -I design/sounds/synth_ui_sounds.py
Writes 48 kHz, 16-bit mono WAVs to assets/sounds/ui/ and the Unity app's Resources/BBSounds/. Every sound is built from the same
"bubble": a sine whose pitch rises as it dies away, which is how a real air bubble in water
sounds (its resonance climbs as it shrinks at the surface). That one source keeps the whole
set feeling like one family. Tune values here, re-run, listen, commit both the script and WAVs.
Design rules for when each sound plays are in docs/design.md, section 9.
"""
import math
import os
import struct
import wave

RATE = 48000
ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
# The master copies, and the copy the Unity app loads (BBSound reads Resources/BBSounds).
OUTS = [os.path.join(ROOT, "assets", "sounds", "ui"),
        os.path.join(ROOT, "unity", "Assets", "_Project", "Audio", "Resources", "BBSounds")]


def bubble(f0, rise=1.7, decay=0.045, length=0.16, gain=1.0, attack=0.002):
    """One bubble: pitch glides from f0 to f0*rise, amplitude decays with time constant `decay`."""
    n = int(length * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        # Pitch rises fast at first, then settles (1 - e^-t/tau shape).
        f = f0 * (1 + (rise - 1) * (1 - math.exp(-t / 0.03)))
        phase += 2 * math.pi * f / RATE
        env = math.exp(-t / decay) * min(1.0, t / attack)
        # A touch of the second harmonic gives body without sounding electronic.
        out.append(gain * env * (math.sin(phase) + 0.12 * math.sin(2 * phase)))
    return out


def thud(f0, decay=0.06, length=0.18, gain=1.0):
    """A soft, low, falling knock for errors: no rise, pitch drops slightly."""
    n = int(length * RATE)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = f0 * (1 - 0.15 * (1 - math.exp(-t / 0.05)))
        phase += 2 * math.pi * f / RATE
        env = math.exp(-t / decay) * min(1.0, t / 0.003)
        out.append(gain * env * math.sin(phase))
    return out


def mix(parts, length):
    """parts: list of (start_seconds, samples)."""
    buf = [0.0] * int(length * RATE)
    for start, samples in parts:
        s = int(start * RATE)
        for i, v in enumerate(samples):
            if s + i < len(buf):
                buf[s + i] += v
    return buf


def write(name, samples, peak_db):
    """Normalise to a peak level per role (quieter for frequent sounds), fade the tail, save."""
    peak = max(abs(v) for v in samples) or 1.0
    target = 10 ** (peak_db / 20)
    fade = int(0.01 * RATE)
    for i in range(fade):
        samples[-1 - i] *= i / fade
    data = b"".join(struct.pack("<h", int(max(-1, min(1, v * target / peak)) * 32767)) for v in samples)
    for out in OUTS:
        os.makedirs(out, exist_ok=True)
        with wave.open(os.path.join(out, name + ".wav"), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(data)
    print(f"{name}.wav  {len(samples) / RATE * 1000:.0f} ms  peak {peak_db} dBFS")


SOUNDS = {
    # name: (samples, peak dBFS). Frequent sounds are quieter and shorter (docs/design.md 9.2).
    # Notifications: the signature "Bubble" - two bubbles, the second higher ("blup-blip").
    "bubble": (mix([(0, bubble(620, decay=0.05, length=0.2)),
                    (0.085, bubble(930, decay=0.045, length=0.2, gain=0.8))], 0.32), -6),
    # Pinch / select: one small, high bubble. Plays many times a session, so very short and soft.
    "tap": (bubble(1150, rise=1.4, decay=0.018, length=0.06), -16),
    # A panel or window opens / closes: a rising or falling pair.
    "open": (mix([(0, bubble(520, decay=0.04)), (0.06, bubble(780, decay=0.04, gain=0.7))], 0.24), -12),
    "close": (mix([(0, bubble(780, rise=1.3, decay=0.035, gain=0.7)),
                   (0.055, bubble(520, rise=1.3, decay=0.04))], 0.22), -14),
    # Toggle on / off: a single bubble, up or down in pitch.
    "toggle_on": (bubble(880, rise=1.6, decay=0.025, length=0.09), -15),
    "toggle_off": (bubble(700, rise=1.15, decay=0.025, length=0.09), -16),
    # Success / reward: three rising bubbles on a major triad (C6 E6 G6).
    "success": (mix([(0, bubble(1047 / 1.7, decay=0.05)),
                     (0.09, bubble(1319 / 1.7, decay=0.05, gain=0.9)),
                     (0.18, bubble(1568 / 1.7, decay=0.07, length=0.3, gain=0.85))], 0.5), -8),
    # Error: two low, soft knocks. Never harsh; the message carries the meaning.
    "error": (mix([(0, thud(240)), (0.13, thud(200))], 0.36), -10),
    # Zero-point countdown: 3, 2, 1 ticks, then "go" (a big bubble with a high sparkle).
    "tick": (bubble(980, rise=1.2, decay=0.02, length=0.08), -12),
    "go": (mix([(0, bubble(440, rise=2.0, decay=0.09, length=0.4)),
                (0.07, bubble(1760, rise=1.3, decay=0.04, gain=0.35))], 0.45), -6),
}

if __name__ == "__main__":
    for name, (samples, peak_db) in SOUNDS.items():
        write(name, samples, peak_db)
