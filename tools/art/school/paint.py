# Banyan High's artwork, all drawn here: python tools/art/school/paint.py <folder>. One square picture a layer; see NAMES.
import sys, os, numpy as np
from PIL import Image, ImageDraw
from math import pi, sin, cos
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '../regal'))
from paint import new, noise, wear, ring, text, M, N, IVORY, INK, GOLD
OUT = sys.argv[1]
LIME, TEAL, NAVY, WINE, MUSTARD, BLUE, RED, KOTA, BOARD, CHALK, CORK = (240, 230, 206), (22, 108, 104), (28, 48, 104), (118, 24, 40), (216, 158, 50), (34, 84, 158), (178, 40, 40), (138, 146, 128), (24, 66, 54), (226, 232, 220), (186, 134, 82)
HAND, SANS = 'Fraunces-SemiBold.ttf', 'InstrumentSans-Medium.ttf'
L = {}
def layer(f): L[f.__name__] = f; return f
def lit(im, a): return Image.fromarray(np.clip(np.asarray(im).astype(float) * a, 0, 255).astype('uint8'))
def walled(low, line=INK):  # one storey, 4.4 m: plain cream over one band of colour as high as a shoulder
    im = new(LIME); d = ImageDraw.Draw(im); y = int(M * (1 - 1.42 / 4.4)); d.rectangle([0, y, M, M], fill=low); d.rectangle([0, y - 16, M, y], fill=line); d.rectangle([0, M - 60, M, M], fill=line); return im
@layer
def hallway():  # the long hall: white stone, a teal edge along both sides and small mustard squares down the middle
    im = new((226, 226, 216)); d = ImageDraw.Draw(im); r = np.random.default_rng(3)
    for x, y, s, k in zip(r.random(2600) * M, r.random(2600) * M, r.random(2600) * 6 + 2, r.integers(0, 3, 2600)): d.ellipse([x, y, x + s, y + s], fill=[(196, 194, 184), (208, 210, 206), (180, 184, 184)][k])
    [d.rectangle([0, M * y, M, M * (y + .05)], fill=TEAL) for y in (0, .95)]
    for k in range(2): x, c, q = (k + .5) * M / 2, M // 2, 74; d.polygon([(x - q, c), (x, c - q), (x + q, c), (x, c + q)], fill=MUSTARD)
    return im
@layer
def kota():  # grey green Kota stone, as in every Indian school
    im = new((104, 112, 98)); d = ImageDraw.Draw(im); r = np.random.default_rng(8); s = M // 4
    for i in range(4):
        for j in range(4): t = .93 + .14 * r.random(); d.rectangle([i * s + 3, j * s + 3, i * s + s - 3, j * s + s - 3], fill=tuple(int(q * t) for q in KOTA))
    return lit(im, (.96 + .08 * noise(M, 10, 5))[..., None])
@layer
def teal(): return walled(TEAL)
@layer
def wood():  # gym, stage and big hall: narrow honey boards
    im = new((92, 56, 28)); d = ImageDraw.Draw(im); r = np.random.default_rng(4); w = M // 16
    for i in range(16):
        y = int(r.integers(0, M))
        for k in range(-1, 3): t = r.random() * .24 + .88; d.rectangle([i * w, y + k * M // 2 - M // 2, i * w + w - 5, y + k * M // 2 - 5], fill=tuple(int(q * t) for q in (198, 136, 78)))
    return lit(im, (.90 + .2 * np.repeat(noise(M, 128, 5)[:1], M, 0))[..., None])
@layer
def ceiling():  # square white boards in a thin grid
    im = new((238, 236, 226)); d = ImageDraw.Draw(im); s = M // 4; [(d.rectangle([q * s - 6, 0, q * s + 6, M], fill=(188, 188, 180)), d.rectangle([0, q * s - 6, M, q * s + 6], fill=(188, 188, 180))) for q in range(5)]; return im
@layer
def signs():  # 2 x 8
    im = new(INK); d = ImageDraw.Draw(im); w, h = M // 2, M // 8; A = (NAVY, (255, 224, 140)); B = (IVORY, NAVY); C = (WINE, IVORY)
    for i, (s, (bg, fg)) in enumerate((('BANYAN HIGH', A), ('ASSEMBLY HALL', B), ('GYM', B), ('LIBRARY', B), ('CANTEEN', B), ('STAFF ROOM', B), ('POOL', B), ('NO RUNNING', C), ('CLASS 1', B), ('CLASS 2', B), ('CLASS 3', B), ('MUSIC', B), ('SCIENCE', B), ('WASHROOM', B), ('WAY OUT', C), ('CLOSED', C))):
        x, y = i % 2 * w, i // 2 * h; d.rectangle([x, y, x + w, y + h], fill=bg); d.rectangle([x + 12, y + 12, x + w - 12, y + h - 12], outline=fg, width=7); text(d, (x + w / 2, y + h / 2 + 6), s, 150, fg, fit=w - 110)
    return im
@layer
def navy(): return walled(NAVY)
@layer
def wine(): return walled(WINE)
@layer
def mustard(): return walled(MUSTARD, (112, 66, 24))
@layer
def old():  # the old end: the same wall, damp and peeling
    a = np.asarray(walled((40, 82, 78))).astype(float); k = noise(M, 4, 11) * .6 + noise(M, 14, 12) * .3 + noise(M, 50, 13) * .1; a *= (.62 + .4 * noise(M, 7, 14))[..., None]
    bare = np.array((112, 88, 70))[None, None] * (.8 + .3 * noise(M, 18, 15))[..., None]; e = k > .60; edge = (k > .585) & ~e; a[e] = bare[e]; a[edge] = (206, 192, 162)
    run = np.repeat(noise(M, 48, 16)[:1], M, 0); y = np.linspace(1, 0, M)[:, None]; a *= (1 - .45 * np.clip(run - .55, 0, 1) * 2 * y)[..., None]; return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))
@layer
def lockers():  # four doors in two metres; blue above, red below
    im = new(INK); d = ImageDraw.Draw(im); w, h = M // 4, M // 2
    for j, c in enumerate((BLUE, RED)):
        for i in range(4):
            x, y = i * w, j * h; d.rectangle([x + 8, y + 10, x + w - 8, y + h - 10], fill=c); dark = tuple(int(q * .55) for q in c); d.rectangle([x + 30, y + 34, x + w - 30, y + h - 34], outline=tuple(int(q * .8) for q in c), width=8)
            [d.rectangle([x + 130, y + k, x + w - 130, y + k + 14], fill=dark) for k in (120, 156, 192, 820, 856)]; d.rectangle([x + w - 130, y + 470, x + w - 96, y + 590], fill=(196, 200, 202)); d.rectangle([x + 170, y + 270, x + w - 170, y + 340], fill=IVORY)
    return im
@layer
def boards():  # 2 x 2: today's lesson, the notice board, the map of the bay, a window at night
    im = new(INK); q = M // 2
    f = new(BOARD, q, q); d = ImageDraw.Draw(f); d.rectangle([0, 0, q, q], fill=BOARD); text(d, (70, 100), 'Monday', 84, CHALK, anchor='lm'); text(d, (70, 270), '9 + 10 = 21 ?', 120, CHALK, anchor='lm'); text(d, (70, 470), 'Do not run.', 120, CHALK, anchor='lm'); text(d, (70, 640), 'It hears you.', 120, (240, 176, 160), anchor='lm')
    for a, r in ((0, 96), (0, 60)): ring(d, (800, 790), r, CHALK, 7)
    d.line([(800, 700), (800, 880)], fill=CHALK, width=6); [d.line([(90 + k * 34, 780), (90 + k * 34, 880)], fill=CHALK, width=8) for k in range(4)]; d.line([(74, 860), (212, 796)], fill=CHALK, width=8); im.paste(f, (0, 0))
    f = new(CORK, q, q); d = ImageDraw.Draw(f); r = np.random.default_rng(5); d.rectangle([0, 0, q - 1, q - 1], outline=(96, 58, 28), width=34)
    for i, c in enumerate((IVORY, (250, 214, 110), (150, 196, 214), IVORY, (240, 168, 150), IVORY)):
        x, y = 90 + i % 3 * 300, 100 + i // 3 * 430; d.rectangle([x, y, x + 240, y + 330], fill=c); d.ellipse([x + 108, y + 10, x + 132, y + 34], fill=RED); [d.rectangle([x + 26, y + 80 + k * 44, x + 26 + int(r.integers(110, 190)), y + 92 + k * 44], fill=(110, 104, 96)) for k in range(5)]
    d.ellipse([410, 640, 550, 780], fill=INK); [d.ellipse([a, 685, a + 26, 711], fill=IVORY) for a in (444, 492)]; im.paste(f, (q, 0))
    f = new((176, 206, 214), q, q); d = ImageDraw.Draw(f); d.polygon([(520, 0), (q, 0), (q, q), (610, q), (560, 860), (470, 900), (500, 700), (560, 560), (470, 380), (540, 200)], fill=(226, 206, 150)); d.polygon([(470, 900), (420, 980), (520, 960)], fill=(226, 206, 150)); [d.line([(640, 40), (700, 420), (640, 760), (660, q)], fill=RED, width=12)]; text(d, (210, 480), 'Arabian', 80, NAVY); text(d, (210, 580), 'Sea', 80, NAVY); text(d, (800, 120), 'BOMBAY', 90, INK, fit=360); d.rectangle([0, 0, q - 1, q - 1], outline=(96, 58, 28), width=26); im.paste(f, (0, q))
    f = new(NAVY, q, q); d = ImageDraw.Draw(f)
    for i in range(3):
        for j in range(2): d.rectangle([40 + i * 322, 40 + j * 484, 40 + i * 322 + 300, 40 + j * 484 + 460], fill=(40, 74, 128)); d.polygon([(60 + i * 322, 60 + j * 484), (190 + i * 322, 60 + j * 484), (60 + i * 322, 260 + j * 484)], fill=(62, 100, 154))
    im.paste(f, (q, q)); return im
@layer
def books():  # three shelves of spines, two metres
    im = new((58, 32, 18)); d = ImageDraw.Draw(im); r = np.random.default_rng(9); cols = [(120, 30, 34), (28, 74, 66), (30, 48, 100), (178, 126, 48), (90, 52, 30), (206, 190, 156), (54, 60, 66)]
    for j in range(3):
        y1 = (j + 1) * M // 3 - 44; x = 20
        while x < M - 60:
            w, h = int(r.integers(34, 86)), int(r.integers(400, 560)); c = cols[int(r.integers(0, 7))]; w = min(w, M - 20 - x)
            if r.random() > .06: d.rectangle([x, y1 - h, x + w - 5, y1], fill=c); d.rectangle([x, y1 - h + 60, x + w - 5, y1 - h + 74], fill=GOLD)
            x += w
        d.rectangle([0, y1, M, y1 + 44], fill=(96, 56, 30))
    return im
@layer
def tiles():  # pool and washroom: small white squares, a few of them green
    im = new((176, 188, 184)); d = ImageDraw.Draw(im); r = np.random.default_rng(6); s = M // 8
    for i in range(8):
        for j in range(8): k = .95 + .08 * r.random(); c = (110, 172, 162) if r.random() < .07 else tuple(int(q * k) for q in (232, 238, 232)); d.rectangle([i * s + 5, j * s + 5, i * s + s - 5, j * s + s - 5], fill=c)
    return im
@layer
def sky():  # monsoon night over the roofs; it repeats
    k = noise(M, 5, 1) * .55 + noise(M, 15, 2) * .3 + noise(M, 44, 3) * .15; a = np.array((14, 22, 46))[None, None] + (np.clip(k - .34, 0, 1) * 190)[..., None] * np.array((.62, .74, 1.0)); r = np.random.default_rng(6); im = Image.fromarray(np.clip(a, 0, 255).astype('uint8')); d = ImageDraw.Draw(im)
    [d.ellipse([x, z, x + 4, z + 4], fill=(230, 232, 240)) for x, z in zip(r.random(90) * M, r.random(90) * M) if k[int(z), int(x)] < .42]; return im
@layer
def plain():  # the kit's sixteen stuffs in the school's own colours: "brass" is navy pipe, "brick" and "leather" red and blue paint
    im = new(INK); d = ImageDraw.Draw(im); q = M // 4
    for i, c in enumerate(((30, 50, 96), (104, 62, 34), (172, 22, 34), (24, 24, 28), IVORY, (52, 122, 62), RED, (222, 218, 206), (176, 182, 186), BLUE, (190, 118, 60), (84, 60, 42), (255, 246, 226), (255, 170, 84), LIME, (30, 78, 66))): d.rectangle([(i % 4) * q, (i // 4) * q, (i % 4) * q + q, (i // 4) * q + q], fill=c)
    return im
NAMES = 'hallway kota teal wood ceiling signs navy wine mustard old lockers boards books tiles sky plain'.split()
if __name__ == '__main__':
    from concurrent.futures import ThreadPoolExecutor
    def go(n): im = wear(L[n](), much=.03, speck=.008); im.save(f'{OUT}/{n}.png'); return im
    with ThreadPoolExecutor(8) as p: I = list(p.map(go, NAMES))
    s = Image.new('RGB', (4 * 400, 4 * 400)); [s.paste(im.resize((396, 396)), (i % 4 * 400, i // 4 * 400)) for i, im in enumerate(I)]; s.save(OUT + '/sheet.jpg', quality=88); t = Image.new('RGB', (4 * N, 4 * N)); [t.paste(im, (i % 4 * N, i // 4 * N)) for i, im in enumerate(I)]; t.save(OUT + '/school-art.jpg', quality=93, subsampling=0); print(NAMES)
