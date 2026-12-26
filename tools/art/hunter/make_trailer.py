"""Cuts Hunter Inbound's opening trailer from films of the game itself, with our song and the game's own sounds.

First film it (Unity, see HunterTrailer.cs), each into its own folder under <films>:
  -executeMethod ProjectBootstrap.HunterPlay.Run -do film -place 0 -film <films>/regal      (and -place 1 into lodge)
  ... -do filmnight -film <films>/night
  ... -do cast -film <films>/cast
Then: python tools/art/hunter/make_trailer.py <films> [out.mp4]        (needs PIL, numpy and ffmpeg)
Song: "Undercover" by Kraftamt, CC BY 3.0, from ccMixter; credited in the game's Settings. The shots: trailer_cut.py.
"""
import csv
import glob
import os
import random
import subprocess
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..", "..")
AUDIO = os.path.join(ROOT, "unity", "Assets", "BombayBlues", "Audio")
films = sys.argv[1]
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "unity", "Assets", "BombayBlues", "Video", "hunter-trailer.mp4")
W, H, RATE, HERTZ = 1280, 720, 30, 48000
random.seed(4)
from trailer_cut import SHOTS, SONG  # what is shown, in order: made for one set of films, so change it with them


def words(big, small=""):
    """Poster letters, lit from behind."""
    glow = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(glow)
    f = ImageFont.truetype("C:/Windows/Fonts/rockb.ttf" if os.path.exists("C:/Windows/Fonts/rockb.ttf") else "C:/Windows/Fonts/georgiab.ttf", 96 if small else 150)
    d.text((W / 2, H / 2 - (24 if small else 0)), big, font=f, fill=(255, 214, 140), anchor="mm")
    if small:
        d.text((W / 2, H / 2 + 62), small, font=ImageFont.truetype("C:/Windows/Fonts/georgia.ttf", 32), fill=(214, 190, 160), anchor="mm")
    sharp = np.asarray(glow, float)
    return np.asarray(glow.filter(ImageFilter.GaussianBlur(30)), float) * np.array([1.3, 0.55, 0.25]) + sharp + np.array([7, 4, 4.])


def sound(path, rate=1.0):
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", path, "-f", "f32le", "-ac", "2", "-ar", str(int(HERTZ / rate)), "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").reshape(-1, 2)


clips = {}


def clip(cue):
    if cue not in clips:
        clips[cue] = [sound(p) for p in sorted(glob.glob(os.path.join(AUDIO, "Hunter", cue + "[0-9].ogg")) or glob.glob(os.path.join(AUDIO, "Hunter", cue + ".ogg")))]
    return random.choice(clips[cue]) if clips[cue] else None


length = sum(s[3] - s[2] if s[0] == "film" else s[3] if s[0] == "words" else s[1] for s in SHOTS)
mix = np.zeros((int((length / RATE + 1) * HERTZ), 2), "f4")


def lay(what, at, level):
    a = int(at * HERTZ)
    if what is None or a < 0 or a >= len(mix):
        return
    n = min(len(what), len(mix) - a)
    mix[a:a + n] += what[:n] * level


LOUD = dict(Slap=.16, Jump=.12, Land=.2, Chatter=.35, Tick=.3, Stone=.4, Growl=.7, Roar=.9, Shriek=.6, Sob=.5, Whimper=.45, Bellow=1, Turn=.9, Knock=.5)
heard = {}
for folder in ("regal", "lodge", "night"):  # what was heard while each take was filmed, and from how far
    path = f"{films}/{folder}/heard.csv"
    if os.path.exists(path):
        for take, frame, cue, far, force, size in csv.reader(open(path)):
            heard.setdefault((folder, take), []).append((int(frame), cue, float(far), float(force)))

os.makedirs(os.path.dirname(OUT), exist_ok=True)
silent = films + "/silent.mp4"
pipe = subprocess.Popen(["ffmpeg", "-loglevel", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(RATE), "-i", "-",
                         "-c:v", "libx264", "-profile:v", "baseline", "-bf", "0", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-preset", "slow", "-crf", "26", "-maxrate", "5000k", "-bufsize", "7000k", "-pix_fmt", "yuv420p", "-profile:v", "main", silent], stdin=subprocess.PIPE)
at = 0
for shot in SHOTS:
    if shot[0] == "film":
        _, name, first, last, *more = shot
        count = last - first
        folder, take = name.split("/")
        for frame, cue, far, force in heard.get((folder, take), []):
            if first <= frame < last and far < 30:
                lay(clip(cue.lower()), (at + frame - first) / RATE, LOUD.get(cue, .5) * (0.3 + 0.7 * force) / (1 + (far / 6) ** 2))
    elif shot[0] == "words":
        _, big, small, count, *more = shot
        card = words(big, small)
    else:
        _, count = shot
        more = []
    fade = more[0] if more and isinstance(more[0], dict) else {}
    for cue, when, level in fade.get("sounds", []):
        lay(clip(cue), at / RATE + when, level)
    for i in range(count):
        if shot[0] == "film":
            image = Image.open(f"{films}/{folder}/{take}/{first + i:04d}.jpg").convert("RGB")
            # The game is filmed a little taller than the trailer.
            w, h = image.size
            keep = w * H // W
            frame = np.asarray(image.crop((0, (h - keep) // 2, w, (h - keep) // 2 + keep)).resize((W, H), Image.LANCZOS), float)
            frame = frame * min(1, (i + 1) / max(1, fade.get("up", 1))) * min(1, (count - i) / max(1, fade.get("down", 1)))
        elif shot[0] == "words":
            frame = card * min(1, (i + 1) / 7) * min(1, (count - i) / 7)
        else:
            frame = np.zeros((H, W, 3))
        pipe.stdin.write(np.clip(frame, 0, 255).astype(np.uint8).tobytes())
    at += count
pipe.stdin.close()
pipe.wait()

file, start, level = SONG
song = sound(os.path.join(AUDIO, "Music", file))[int(start * HERTZ):][:int(at / RATE * HERTZ)] * level
ramp = np.minimum(1, np.minimum(np.arange(len(song)) / (HERTZ * .8), (len(song) - np.arange(len(song))) / (HERTZ * 2.2)))[:, None]
mix[:len(song)] += song * ramp
mix = np.tanh(mix[:int(at / RATE * HERTZ)] * 1.1) * .92
subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", silent, "-f", "f32le", "-ar", str(HERTZ), "-ac", "2", "-i", "-", "-c:v", "copy", "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", OUT],
               input=mix.astype("<f4").tobytes(), check=True)
print(f"{at / RATE:.1f} s, {os.path.getsize(OUT) / 1e6:.1f} MB, loudest {np.abs(mix).max():.2f}")
