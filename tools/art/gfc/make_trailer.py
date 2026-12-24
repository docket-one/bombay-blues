"""Cuts GFC's opening trailer from films of the game itself, with our song and sounds.

First film three scenes (Unity, see FootballStage.Film):
  -scene attack                               into <films>/grass
  -scene attack -place city -weather rain     into <films>/city
  -scene actions -weather snow                into <films>/snow
Run:  python tools/art/gfc/make_trailer.py <films>        (needs PIL, numpy and ffmpeg)
Song: "Tendency" by onlymeith, CC BY 3.0, from ccMixter; credited in the game's Settings.
"""
import os
import subprocess
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..", "..")
SOUNDS = os.path.join(ROOT, "unity", "Assets", "BombayBlues", "Audio")
OUT = os.path.join(ROOT, "unity", "Assets", "BombayBlues", "Video", "gfc-trailer.mp4")
films = sys.argv[1]
W, H, RATE = 1280, 720, 30


def words(big, small, colour):
    im = Image.new("RGB", (W, H), (4, 6, 14))
    glow = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(glow)
    f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", 150 if len(big) < 5 else 74)
    f.set_variation_by_axes([700, 85])
    g = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", 40)
    d.text((W / 2, H / 2 - 30), big, font=f, fill=colour, anchor="mm")
    d.text((W / 2, H / 2 + 70), small, font=g, fill=(200, 215, 240), anchor="mm")
    light = np.asarray(glow.filter(ImageFilter.GaussianBlur(26)), float) * 1.3 + np.asarray(glow, float) + np.asarray(im, float)
    return light


# What is shown: a film with first and last frame, or words with a length. Sounds: (seconds into the shot, file, level).
SHOTS = [
    (words("SEVEN A SIDE", "One of them is you", (90, 190, 255)), 50, [(0.1, "crowd-loud", 0.35)]),
    ("grass", 0, 100, [(1.45, "skill", 0.7), (0.4, "pass", 0.5), (2.4, "kick", 0.4)]),
    ("snow", 535, 590, [(0.45, "slide", 0.7), (0.7, "tackle", 0.7)]),
    ("snow", 800, 858, [(0.95, "strike", 1.0)]),
    ("city", 118, 354, [(0.0, "rain", 0.35), (0.0, "gather", 0.9), (1.05, "release", 1.0), (3.4, "pulse", 1.0), (5.6, "meet", 0.8), (6.2, "ooh", 0.7)]),
    ("snow", 972, 1030, [(0.0, "goal", 0.9)]),
    (words("GFC", "Galactic Football Center", (255, 255, 255)), 80, [(0.0, "strike", 0.8)]),
]

pipe = subprocess.Popen(["ffmpeg", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(RATE), "-i", "-",
                         "-c:v", "libx264", "-preset", "slow", "-crf", "29", "-maxrate", "4500k", "-bufsize", "6000k", "-pix_fmt", "yuv420p", "-profile:v", "main", films + "/silent.mp4"], stdin=subprocess.PIPE)
at, cues = 0, []
for shot in SHOTS:
    sounds = shot[-1]
    still = not isinstance(shot[0], str)
    count = shot[1] if still else shot[2] - shot[1] + 1
    for i in range(count):
        if still:
            # Words come up out of the dark and drift a little closer.
            ease = min(1, i / 8) * min(1, (count - i) / 8)
            frame = shot[0] * ease
        else:
            frame = np.asarray(Image.open(f"{films}/{shot[0]}/{shot[1] + i:04d}.jpg").convert("RGB"), float)
        pipe.stdin.write(np.clip(frame, 0, 255).astype(np.uint8).tobytes())
    cues += [((at + 0) / RATE + t, name, level, count / RATE - t) for t, name, level in sounds]
    at += count
pipe.stdin.close()
pipe.wait()
length = at / RATE

inputs, parts = ["-i", films + "/silent.mp4", "-ss", "62", "-t", str(length), "-i", os.path.join(SOUNDS, "Music", "epic-tendency.ogg")], []
parts.append(f"[1:a]volume=0.55,afade=t=in:d=0.6,afade=t=out:st={length - 1.6}:d=1.6[m]")
for i, (when, name, level, left) in enumerate(cues):
    path = os.path.join(SOUNDS, "Football", name)
    path += ".ogg" if os.path.exists(path + ".ogg") else ".wav"
    inputs += ["-i", path]
    ms = int(when * 1000)
    cut = f"atrim=0:{left + 0.4},afade=t=out:st={left}:d=0.4," if name in ("rain", "crowd-loud", "goal") else ""
    parts.append(f"[{i + 2}:a]aformat=channel_layouts=stereo,{cut}volume={level * 0.8},adelay={ms}|{ms}[s{i}]")
mix = "[m]" + "".join(f"[s{i}]" for i in range(len(cues))) + f"amix=inputs={len(cues) + 1}:normalize=0,alimiter=limit=0.9,atrim=0:{length}[a]"
os.makedirs(os.path.dirname(OUT), exist_ok=True)
subprocess.run(["ffmpeg", "-loglevel", "error", "-y", *inputs, "-filter_complex", ";".join(parts + [mix]), "-map", "0:v", "-map", "[a]",
                "-c:v", "copy", "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", OUT], check=True)
print(f"{length:.1f} s, {os.path.getsize(OUT) / 1e6:.1f} MB")
