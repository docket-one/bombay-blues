# The Sea View Lodge's artwork, all drawn here: python tools/art/lodge/paint.py <folder>. One square picture a layer; see NAMES.
import sys, os, numpy as np
from PIL import Image, ImageDraw
from math import pi, sin, cos
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '../regal'))
import paint as R
from paint import new, noise, wear, rays, ring, text, M, N, IVORY, INK, GOLD
OUT = sys.argv[1]
OCHRE, OXIDE, INDIGO, MADDER, SAND, TEAK, SEA, LIME, BRASS = (226, 168, 84), (138, 46, 30), (30, 42, 86), (150, 38, 34), (238, 218, 178), (104, 60, 32), (12, 34, 52), (238, 230, 208), (206, 152, 62)
L = {}
def layer(f): L[f.__name__] = f; return f
def block(d, x, y, s, a, b):  # one printed flower: eight petals round a dot
    for t in np.arange(8) * pi / 4: p = (x + cos(t) * s * .52, y + sin(t) * s * .52); d.ellipse([p[0] - s * .20, p[1] - s * .20, p[0] + s * .20, p[1] + s * .20], fill=a)
    d.ellipse([x - s * .2, y - s * .2, x + s * .2, y + s * .2], fill=b)
@layer
def wall():  # one storey: plain ochre plaster, one printed band at shoulder height, a madder base
    im = new(OCHRE); d = ImageDraw.Draw(im); y = int(M * .60); h = 150; d.rectangle([0, y, M, y + h], fill=SAND); n = 12
    for i in range(n): block(d, (i + .5) * M / n, y + h / 2, 62, MADDER, INDIGO)
    for q in (y, y + h): d.rectangle([0, q - 7, M, q + 7], fill=INDIGO)
    d.rectangle([0, int(M * .93), M, M], fill=OXIDE); return im
@layer
def oxide():  # red oxide floor, polished by feet, laid in big squares
    im = new(OXIDE); a = np.asarray(im).astype(float) * (.86 + .28 * noise(M, 6, 2))[..., None]; im = Image.fromarray(np.clip(a, 0, 255).astype('uint8')); d = ImageDraw.Draw(im); [(d.rectangle([q - 3, 0, q + 3, M], fill=(96, 30, 20)), d.rectangle([0, q - 3, M, q + 3], fill=(96, 30, 20))) for q in (0, M // 2, M)]; return im
@layer
def boards():  # teak, for the verandah and the stairs
    im = new((40, 24, 14)); d = ImageDraw.Draw(im); r = np.random.default_rng(4); w = M // 10
    for i in range(10):
        for k in range(2): t = r.random() * .4 + .8; d.rectangle([i * w, k * M // 2, i * w + w - 9, k * M // 2 + M // 2 - 5], fill=tuple(int(q * t) for q in (128, 78, 44)))
    a = np.asarray(im).astype(float) * (.84 + .32 * np.repeat(noise(M, 128, 5)[:1], M, 0))[..., None]; return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))
@layer
def ceiling():  # limewash between teak beams
    im = new(LIME); d = ImageDraw.Draw(im); [d.rectangle([q, 0, q + 150, M], fill=TEAK) for q in (0, M // 2)]; return im
@layer
def signs():
    im = new(INK); d = ImageDraw.Draw(im); h = M // 8
    for i, (s, bg, fg) in enumerate((('SEA VIEW LODGE', INDIGO, (255, 214, 120)), ('RECEPTION', MADDER, IVORY), ('DINING ROOM', MADDER, IVORY), ('KITCHEN', MADDER, IVORY), ('NO BATHING AFTER DARK', IVORY, MADDER), ('TO THE SEA', INDIGO, IVORY), ('ALL KEYS TO BE RETURNED', IVORY, INDIGO), ('WAY OUT', INDIGO, IVORY))): d.rectangle([0, i * h, M, i * h + h], fill=bg); d.rectangle([12, i * h + 12, M - 12, i * h + h - 12], outline=fg, width=7); text(d, (M / 2, i * h + h / 2 + 6), s, 190, fg, fit=M - 160)
    return im
@layer
def numbers():  # brass figures on teak, 4 x 4
    im = new(TEAK); d = ImageDraw.Draw(im); q = M // 4
    for i, s in enumerate('101 102 103 104 201 202 1 2 3 4 5 6 7 8 9 10'.split()): text(d, ((i % 4 + .5) * q, (i // 4 + .5) * q), s, 230, (236, 186, 92))
    return im
@layer
def quilt():  # printed cotton for the beds
    im = new(IVORY); d = ImageDraw.Draw(im)
    for j in range(9):
        for i in range(9): block(d, (i + (.5 if j % 2 else 0)) * M / 8, j * M / 8, 70, INDIGO if (i + j) % 2 else MADDER, GOLD)
    d.rectangle([0, 0, M, 90], fill=INDIGO); d.rectangle([0, M - 90, M, M], fill=INDIGO); return im
@layer
def rug():
    im = new(MADDER); d = ImageDraw.Draw(im)
    for q, c in ((60, INDIGO), (150, MADDER), (190, SAND), (220, MADDER)): d.rectangle([q, q, M - q, M - q], fill=c)
    block(d, M / 2, M / 2, 620, INDIGO, SAND); return im
@layer
def sky():  # night over the bay: stars and thin cloud; it repeats
    y = np.linspace(0, 1, M)[:, None]; k = noise(M, 6, 1) * .6 + noise(M, 18, 2) * .3 + noise(M, 50, 3) * .1; a = np.array((8, 16, 40))[None, None] * (1 - y[..., None]) + np.array((46, 70, 104))[None, None] * y[..., None]
    a = np.broadcast_to(a, (M, M, 3)).copy(); a += (np.clip(k - .5, 0, 1) * 150)[..., None] * np.array((.7, .8, 1.0))
    r = np.random.default_rng(6); im = Image.fromarray(np.clip(a, 0, 255).astype('uint8')); d = ImageDraw.Draw(im); [d.ellipse([x, z, x + s, z + s], fill=(230, 232, 240)) for x, z, s in zip(r.random(260) * M, r.random(260) * M * .7, r.random(260) * 4 + 1)]
    return im
@layer
def paintings():  # four of the sea, 2 x 2
    im = new(INK); q = M // 2
    for i in range(4):
        f = new([(232, 134, 52), (120, 184, 196), (44, 60, 104), (238, 218, 178)][i], q, q); d = ImageDraw.Draw(f); d.rectangle([0, q * .6, q, q], fill=[(22, 74, 68), INDIGO, INK, (70, 158, 128)][i])
        if i == 0: d.ellipse([340, 440, 680, 780], fill=IVORY); d.rectangle([0, q * .62, q, q], fill=(22, 74, 68))
        for s, x, y in ((1.5, 420, 700), (.7, 760, 640)): d.polygon([(x - 150 * s, y), (x + 150 * s, y), (x + 100 * s, y + 50 * s), (x - 100 * s, y + 50 * s)], fill=INK if i != 2 else GOLD); d.polygon([(x, y - 8), (x, y - 300 * s), (x + 150 * s, y - 40 * s)], fill=IVORY)
        if i == 3: d.rectangle([700, 200, 780, 640], fill=MADDER); d.rectangle([690, 160, 790, 210], fill=INK)
        d.rectangle([0, 0, q - 1, q - 1], outline=IVORY, width=34); im.paste(f, ((i % 2) * q, (i // 2) * q))
    return im
plain = L['plain'] = R.plain
@layer
def tiles():  # kitchen: plain cement tiles, lime and indigo
    im = new(LIME); d = ImageDraw.Draw(im); s = M // 4; [d.rectangle([i * s, j * s, i * s + s, j * s + s], fill=(74, 92, 124)) for i in range(4) for j in range(4) if (i + j) % 2]; [(d.line([(q * s, 0), (q * s, M)], fill=(150, 146, 132), width=6), d.line([(0, q * s), (M, q * s)], fill=(150, 146, 132), width=6)) for q in range(5)]; return im
@layer
def panels():  # teak panels: wardrobes, doors, the desk
    im = new((112, 66, 36)); d = ImageDraw.Draw(im)
    for i in range(2):
        for a, b in ((.05, .45), (.52, .95)): x = i * M // 2; d.rectangle([x + 90, M * a, x + M // 2 - 90, M * b], fill=(134, 82, 46), outline=(70, 38, 20), width=16)
    a = np.asarray(im).astype(float) * (.86 + .28 * np.repeat(noise(M, 128, 8)[:1], M, 0))[..., None]; return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))
@layer
def keys():  # the board behind the desk: hooks, brass keys, one gone
    im = new(TEAK); d = ImageDraw.Draw(im); d.rectangle([30, 30, M - 30, M - 30], outline=BRASS, width=22)
    for i in range(15):
        x, y = 260 + i % 5 * 380, 300 + i // 5 * 600; d.ellipse([x - 16, y - 90, x + 16, y - 58], fill=BRASS)
        if i != 7: ring(d, (x, y), 62, (236, 186, 92), 24); d.rectangle([x - 12, y + 60, x + 12, y + 260], fill=(236, 186, 92)); [d.rectangle([x, y + q, x + 62, y + q + 24], fill=(236, 186, 92)) for q in (180, 232)]
    return im
@layer
def outside():  # the house from the sea: washed ochre, streaked by rain
    a = np.array((196, 140, 74))[None, None] * (.72 + .5 * (noise(M, 5, 6) * .5 + np.repeat(noise(M, 64, 7)[:1], M, 0) * .5))[..., None]; return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))
@layer
def shutters():  # window: teak louvres either side of night glass
    im = new(TEAK); d = ImageDraw.Draw(im); [d.rectangle([x + 40, 60 + i * 80, x + 440, 60 + i * 80 + 50], fill=(150, 96, 56)) for x in (0, M - 480) for i in range(24)]; d.rectangle([500, 60, M - 500, M - 60], fill=(38, 62, 98)); d.rectangle([M // 2 - 24, 60, M // 2 + 24, M - 60], fill=TEAK); d.rectangle([500, M // 2 - 24, M - 500, M // 2 + 24], fill=TEAK); return im
NAMES = 'wall oxide boards ceiling signs numbers quilt rug sky paintings tiles panels keys outside plain shutters'.split()
if __name__ == '__main__':
    from concurrent.futures import ThreadPoolExecutor
    def go(n): im = wear(L[n](), **({'much': .02, 'speck': .008} if n in ('sky', 'signs', 'numbers', 'plain', 'keys', 'paintings', 'shutters') else {'much': .05})); im.save(f'{OUT}/{n}.png'); return im
    with ThreadPoolExecutor(8) as p: I = list(p.map(go, NAMES))
    s = Image.new('RGB', (4 * 400, 4 * 400)); [s.paste(im.resize((396, 396)), (i % 4 * 400, i // 4 * 400)) for i, im in enumerate(I)]; s.save(OUT + '/sheet.jpg', quality=88); t = Image.new('RGB', (4 * N, 4 * N)); [t.paste(im, (i % 4 * N, i // 4 * N)) for i, im in enumerate(I)]; t.save(OUT + '/lodge-art.jpg', quality=93, subsampling=0); print(NAMES)
