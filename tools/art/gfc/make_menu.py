"""Draws GFC's menu pictures: club badges, the logo, the menu's back and the pitch tiles.

Run:  python make_menu.py <folder of six pictures 0040-0.jpg to 0040-5.jpg> <out>
The six pictures are the game itself (FootballStage, -scene places): grass then city, each clear, rain, snow.
"""
import math
import os
import sys
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

shots, out = sys.argv[1:3]
K = 4                                   # drawn four times as large, then made small


def font(size, weight=700, width=85):
    f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
    f.set_variation_by_axes([weight, width])
    return f


def smooth(points, n=24):
    """A closed curve through the points."""
    p = np.array(points, float)
    done = []
    for i in range(len(p)):
        a, b, c, d = p[i - 1], p[i], p[(i + 1) % len(p)], p[(i + 2) % len(p)]
        for t in np.linspace(0, 1, n, endpoint=False):
            done.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)))
    return done


def shield(inset=0):
    c = 128
    side = [(c, 14), (c + 50, 26), (c + 98, 28), (c + 98, 110), (c + 80, 172), (c + 40, 218), (c, 244)]
    pts = side + [(2 * c - x, y) for x, y in reversed(side[1:-1])]
    s = 1 - inset / 115
    return [((x - c) * s + c, (y - 128) * s + 128) for x, y in pts]


def badge(main, dark, emblem):
    im = Image.new("RGBA", (256 * K, 256 * K))
    d = ImageDraw.Draw(im)
    big = lambda pts: [(x * K, y * K) for x, y in pts]
    d.polygon(big(shield()), fill=(245, 248, 255, 255))
    d.polygon(big(shield(7)), fill=dark + (255,))
    # A lighter half, as real badges have, and light falling from above.
    half = Image.new("L", im.size)
    ImageDraw.Draw(half).polygon(big(shield(7)), fill=255)
    right = Image.new("L", im.size)
    ImageDraw.Draw(right).rectangle([128 * K, 0, 256 * K, 256 * K], fill=255)
    im.paste(Image.new("RGBA", im.size, tuple(min(255, int(v * 1.45 + 10)) for v in dark) + (255,)), (0, 0), ImageChops.multiply(half, right))
    ring = Image.new("RGBA", im.size)
    r = ImageDraw.Draw(ring)
    r.polygon(big(shield(13)), fill=main + (255,))
    r.polygon(big(shield(18)), fill=(0, 0, 0, 0))
    im.alpha_composite(ring)
    layer = Image.new("RGBA", im.size)
    emblem(ImageDraw.Draw(layer), main + (255,), K)
    im.alpha_composite(layer.filter(ImageFilter.GaussianBlur(7 * K)))
    im.alpha_composite(layer)
    return im.resize((256, 256), Image.LANCZOS)


WHITE = (255, 255, 255, 255)


def S(d, pts, fill, k):
    d.polygon([(x * k, y * k) for x, y in pts], fill=fill)


def disc(d, x, y, r, fill, k):
    d.ellipse([(x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k], fill=fill)


def star(x, y, a, b, n=5, turn=-90):
    return [(x + (a if i % 2 == 0 else b) * math.cos(math.radians(turn + i * 180 / n)), y + (a if i % 2 == 0 else b) * math.sin(math.radians(turn + i * 180 / n))) for i in range(2 * n)]


def comets(d, c, k):
    for off, w, col in ((0, 26, c), (0, 12, (255, 190, 90, 255))):
        S(d, [(150 + w * .55, 98 + w * .55), (150 - w * .55, 98 - w * .55), (62, 194)], col, k)
    S(d, [(168, 118), (150, 128), (96, 206)], c, k)
    S(d, [(134, 74), (126, 96), (54, 142)], c, k)
    disc(d, 156, 92, 29, WHITE, k)
    S(d, star(156, 92, 21, 9), (30, 90, 230, 255), k)


def moons(d, c, k):
    disc(d, 122, 124, 56, c, k)
    disc(d, 146, 112, 48, (0, 0, 0, 0), k)
    S(d, star(156, 112, 25, 10), WHITE, k)
    S(d, star(92, 196, 11, 5), WHITE, k)
    S(d, star(164, 184, 11, 5), WHITE, k)


def lights(d, c, k):
    S(d, [(110, 190), (146, 190), (139, 102), (117, 102)], WHITE, k)
    for y in (122, 150, 178):
        e = (y - 102) / 88 * 7
        S(d, [(117 - e, y), (139 + e, y), (140 + e, y + 10), (116 - e, y + 10)], c, k)
    S(d, [(112, 102), (144, 102), (144, 96), (112, 96)], WHITE, k)
    d.rectangle([118 * k, 78 * k, 138 * k, 96 * k], fill=c)
    S(d, [(114, 78), (142, 78), (128, 62)], WHITE, k)
    S(d, [(114, 84), (114, 92), (54, 108), (54, 66)], c, k)
    S(d, [(142, 84), (142, 92), (202, 108), (202, 66)], c, k)
    S(d, smooth([(62, 194), (90, 186), (112, 196), (128, 188), (150, 196), (172, 186), (194, 194), (176, 206), (128, 210), (80, 206)]), c, k)


def orchard(d, c, k):
    S(d, [(120, 200), (136, 200), (134, 126), (122, 126)], WHITE, k)
    S(d, [(126, 160), (160, 132), (156, 126), (126, 146)], WHITE, k)
    S(d, [(130, 172), (96, 140), (101, 134), (130, 158)], WHITE, k)
    for x, y, r in ((128, 92, 30), (90, 118, 23), (166, 116, 23)):
        S(d, star(x, y, r, r * .8, 10), c, k)
        disc(d, x, y, r * .38, (20, 26, 8, 255), k)
    S(d, [(88, 206), (168, 206), (160, 196), (96, 196)], c, k)


def thunder(d, c, k):
    S(d, [(142, 48), (92, 128), (124, 128), (106, 190), (168, 104), (134, 104), (158, 48)], WHITE, k)
    for y, col in ((166, c), (190, c)):
        S(d, smooth([(56, y), (82, y - 14), (106, y), (130, y - 14), (154, y), (178, y - 14), (200, y - 4), (178, y + 4), (154, y + 14), (130, y + 2), (106, y + 14), (82, y + 2)]), col, k)


def meridian(d, c, k):
    for i in range(12):
        a = math.radians(i * 30)
        S(d, [(128 + 70 * math.cos(a), 122 + 70 * math.sin(a)), (128 + 44 * math.cos(a - .16), 122 + 44 * math.sin(a - .16)), (128 + 44 * math.cos(a + .16), 122 + 44 * math.sin(a + .16))], c, k)
    disc(d, 128, 122, 40, WHITE, k)
    for w in (31, 11):
        d.arc([(128 - w) * k, 82 * k, (128 + w) * k, 162 * k], 0, 360, fill=c, width=5 * k)
    d.rectangle([88 * k, 119 * k, 168 * k, 125 * k], fill=c)


def kings(d, c, k):
    S(d, [(68, 88), (98, 124), (128, 70), (158, 124), (188, 88), (176, 164), (80, 164)], c, k)
    d.rectangle([80 * k, 172 * k, 176 * k, 184 * k], fill=WHITE)
    for x, y in ((68, 82), (128, 62), (188, 82)):
        disc(d, x, y, 9, WHITE, k)
    disc(d, 128, 140, 14, WHITE, k)
    disc(d, 134, 136, 12, c, k)


BADGES = [((242, 191, 38), (58, 36, 92), moons), ((26, 242, 140), (8, 50, 66), lights), ((191, 255, 26), (40, 48, 40), orchard),
          ((178, 90, 255), (24, 22, 74), thunder), ((255, 96, 30), (92, 14, 22), meridian), ((255, 40, 110), (20, 14, 40), kings),
          ((255, 122, 30), (14, 46, 150), comets)]
sheet = Image.new("RGBA", (1024, 512))
for i, b in enumerate(BADGES):
    sheet.paste(badge(*b), (i % 4 * 256, i // 4 * 256))
sheet.save(os.path.join(out, "badges.png"))

# The logo: leaning letters, a comet cutting under them.
W, H = 1024 * 2, 320 * 2
word = Image.new("L", (W, H))
d = ImageDraw.Draw(word)
d.text((W / 2 - 20, H * .43), "GFC", font=font(500, 700, 100), anchor="mm", fill=255)
word = word.transform(word.size, Image.AFFINE, (1, .22, -.22 * H * .43, 0, 1, 0), Image.BICUBIC)
cut = Image.new("L", (W, H))
ImageDraw.Draw(cut).polygon([(500, 470), (1560, 250), (1580, 262), (500, 486)], fill=255)
word = ImageChops.subtract(word, cut)
y = np.linspace(0, 1, H)[:, None, None]
fill = np.clip((1 - y * 1.2) * np.array([255, 255, 255.]) + y * 1.2 * np.array([110, 185, 255.]), 0, 255) * np.ones((H, W, 1))
logo = Image.fromarray(np.dstack([fill, np.asarray(word)]).astype("uint8"), "RGBA")
tail = Image.new("RGBA", (W, H))
d = ImageDraw.Draw(tail)
d.polygon([(420, 494), (1590, 246), (1600, 262), (440, 502)], fill=(255, 122, 30, 255))
d.ellipse([1572, 232, 1612, 272], fill=(255, 225, 170, 255))
glow = Image.new("RGBA", (W, H))
glow.alpha_composite(logo)
light = np.asarray(word.filter(ImageFilter.GaussianBlur(26)), float) * .75
halo = Image.fromarray(np.dstack([np.full((H, W), 40.), np.full((H, W), 120.), np.full((H, W), 255.), light]).astype("uint8"), "RGBA")
halo.alpha_composite(tail.filter(ImageFilter.GaussianBlur(14)))
halo.alpha_composite(logo)
halo.alpha_composite(tail)
d = ImageDraw.Draw(halo)
d.text((W / 2, H * .89), "GALACTIC  FOOTBALL  CENTER", font=font(62, 600, 100), anchor="mm", fill=(196, 216, 246, 255))
halo.resize((1024, 320), Image.LANCZOS).save(os.path.join(out, "logo.png"))


def rounded(w, h, r):
    m = Image.new("L", (w * 2, h * 2))
    ImageDraw.Draw(m).rounded_rectangle([0, 0, w * 2 - 1, h * 2 - 1], radius=r * 2, fill=255)
    return m.resize((w, h), Image.LANCZOS)


# The back of every page: night blue, light from the top, slanted lines, a thin bright edge.
w, h = 1024, 832
yy, xx = np.mgrid[0:h, 0:w]
v = yy / h
base = np.stack([9 + 9 * (1 - v), 13 + 17 * (1 - v), 30 + 38 * (1 - v)], -1)
base += (np.exp(-(((xx - w / 2) / 420) ** 2 + (yy / 190) ** 2)))[..., None] * np.array([16, 42, 96.])
base += (((xx + yy * .45) % 92 < 38) * (.25 + .75 * v))[..., None] * np.array([2.5, 4, 9.])
base += (np.exp(-(((xx - w) / 300) ** 2 + ((yy - h) / 240) ** 2)))[..., None] * np.array([50, 18, 4.])
base += np.random.default_rng(1).uniform(-.7, .7, base.shape)
back = Image.fromarray(np.clip(base, 0, 255).astype("uint8")).convert("RGBA")
edge = Image.new("RGBA", (w, h))
ImageDraw.Draw(edge).rounded_rectangle([1, 1, w - 2, h - 2], radius=43, outline=(120, 170, 255, 120), width=3)
back.alpha_composite(edge)
back.putalpha(rounded(w, h, 44))
back.save(os.path.join(out, "menu.png"))

# Pitch tiles: the game itself, trimmed to the stands, the player and the ball.
tiles = Image.new("RGBA", (1536, 576))
for i in range(6):
    im = Image.open(os.path.join(shots, f"0040-{i}.jpg")).convert("RGB")
    a, b = im.size
    im = im.crop((int(a * .16), int(b * .10), int(a * .90), int(b * .84))).resize((512, 288), Image.LANCZOS)
    arr = np.asarray(im, float) * (1.12 - .42 * np.linspace(0, 1, 288)[:, None, None] ** 2)
    im = Image.fromarray(arr.clip(0, 255).astype("uint8")).convert("RGBA")
    im.putalpha(rounded(512, 288, 26))
    tiles.paste(im, (i % 3 * 512, i // 3 * 288))
tiles.save(os.path.join(out, "grounds.png"))
