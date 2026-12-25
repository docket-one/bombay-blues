# The Regal's artwork, all drawn here: python tools/art/regal/paint.py <folder>. One square picture a layer; see NAMES.
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from math import pi, sin, cos
OUT = sys.argv[1]; N = 1024; M = N * 2; rng = np.random.default_rng(7)
CREAM, IVORY, ORANGE, RUST, JADE, DEEP, GOLD, INK, RED, WINE, SKY, ROSE = (240, 222, 184), (250, 240, 214), (232, 134, 52), (176, 74, 34), (70, 158, 128), (22, 74, 68), (214, 164, 72), (26, 22, 30), (186, 34, 40), (92, 16, 34), (120, 184, 196), (226, 142, 126)
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../unity/Assets/BombayBlues/Art/Fonts/')
font = lambda s, f='Fraunces-SemiBold.ttf': ImageFont.truetype(FONT + f, s)
new = lambda c, w=M, h=M: Image.new('RGB', (w, h), c)
def noise(n, cells, seed=0):  # smooth and repeating
    r = np.random.default_rng(seed).random((cells, cells)); g = np.arange(n) / n * cells; i = g.astype(int); f = g - i; f = f * f * (3 - 2 * f); a, b = i % cells, (i + 1) % cells
    x = r[:, a] * (1 - f) + r[:, b] * f; return x[a] * (1 - f)[:, None] + x[b] * f[:, None]
def wear(im, much=.12, speck=.03, seed=1):
    a = np.asarray(im.resize((N, N), Image.LANCZOS)).astype(float) / 255; k = sum(noise(N, c, seed + c) * w for c, w in ((4, .5), (16, .3), (64, .2)))
    a = a * (1 - much + 2 * much * k)[..., None] + (np.random.default_rng(seed).random((N, N, 1)) - .5) * speck; return Image.fromarray((np.clip(a, 0, 1) * 255).astype('uint8'))
def rays(d, c, r0, r1, a0, a1, n, cols):
    for i in range(n):
        u, v = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n
        d.polygon([(c[0] + cos(t) * r, c[1] - sin(t) * r) for t, r in ((u, r0), (u, r1), (v, r1), (v, r0))], fill=cols[i % len(cols)])
def ring(d, c, r, col, w): d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], outline=col, width=w)
def text(d, at, s, size, col, f='Fraunces-SemiBold.ttf', anchor='mm', fit=None):
    F = font(size, f)
    while fit and d.textlength(s, font=F) > fit: size -= 4; F = font(size, f)
    d.text(at, s, font=F, fill=col, anchor=anchor)
def terrazzo(im, seed=3, n=9000):
    d = ImageDraw.Draw(im); r = np.random.default_rng(seed)
    for x, y, s, k in zip(r.random(n) * M, r.random(n) * M, r.random(n) * 9 + 3, r.integers(0, 4, n)): d.polygon([(x + cos(t) * s * q, y + sin(t) * s * q) for t, q in zip(np.sort(r.random(5)) * 2 * pi, r.random(5) * .6 + .5)], fill=[(255, 250, 236), (150, 96, 70), (60, 62, 60), (206, 160, 104)][k])
    return im
L = {}
def layer(f): L[f.__name__] = f; return f
@layer
def medallion():  # one great sun, middle of the lobby floor
    im = terrazzo(new((226, 204, 166))); d = ImageDraw.Draw(im); c = (M // 2, M // 2)
    rays(d, c, 300, 1000, 0, 2 * pi, 32, [JADE, (226, 204, 166), RUST, (226, 204, 166)]); rays(d, c, 300, 720, pi / 32, 2 * pi + pi / 32, 16, [DEEP, GOLD]); d.ellipse([c[0] - 330, c[1] - 330, c[0] + 330, c[1] + 330], fill=INK); rays(d, c, 90, 300, 0, 2 * pi, 24, [GOLD, WINE]); d.ellipse([c[0] - 110, c[1] - 110, c[0] + 110, c[1] + 110], fill=GOLD); text(d, c, 'R', 190, INK)
    for r, w in ((330, 14), (720, 10), (1004, 20)): ring(d, c, r, GOLD, w)
    return Image.blend(im, terrazzo(im.copy(), 5, 5000), .35)
@layer
def terrace():  # lobby floor: fans within squares, brass lines
    im = terrazzo(new((224, 200, 160))); d = ImageDraw.Draw(im); s = M // 2
    for i in range(2):
        for j in range(2):
            x, y = i * s, j * s; e = [(x, y), (x + s, y), (x + s, y + s), (x, y + s)][(i + 2 * j) % 4]; a = [-pi / 2, -pi, pi / 2, 0][(i + 2 * j) % 4]
            for k, col in enumerate((DEEP, (224, 200, 160), JADE, (224, 200, 160), RUST)): r = s * (.96 - k * .17); d.pieslice([e[0] - r, e[1] - r, e[0] + r, e[1] + r], -np.degrees(a) - 90, -np.degrees(a), fill=col, outline=GOLD, width=8)
            d.rectangle([x, y, x + s, y + s], outline=GOLD, width=8)
    return Image.blend(im, terrazzo(im.copy(), 6, 7000), .4)
@layer
def carpet():  # hall and stairs: overlapping fans
    im = new(WINE); d = ImageDraw.Draw(im); r = M // 8
    for j in range(-1, 18):
        for i in range(-1, 6):
            c = (i * 2 * r + (r if j % 2 else 0), j * r // 1 * 1 // 1 // 1)
            for k, col in enumerate((GOLD, RED, INK, ORANGE, WINE, GOLD, DEEP)): q = r * (1 - k * .135); d.pieslice([c[0] - q, c[1] - q, c[0] + q, c[1] + q], 180, 360, fill=col)
    a = np.asarray(im).astype(int); a = a + rng.integers(-16, 16, (M, M, 1)); return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))
@layer
def parquet():  # stage and backstage boards
    im = new((120, 72, 38)); d = ImageDraw.Draw(im); r = np.random.default_rng(2); w = M // 12
    for i in range(12):
        y = r.integers(0, M)
        for k in range(-1, 3): t = r.random() * .5 + .72; d.rectangle([i * w, y + k * M // 2 - M, i * w + w - 5, y + k * M // 2 + M // 2 - 5 - M], fill=tuple(int(q * t) for q in (142, 88, 48))); d.rectangle([i * w, y + k * M // 2, i * w + w - 5, y + k * M // 2 + M // 2 - 5], fill=tuple(int(q * t) for q in (142, 88, 48)))
    a = np.asarray(im).astype(float); g = noise(M, 256, 9)[:, :1] * 0 + np.repeat(noise(M, 128, 4)[:1], M, 0); return Image.fromarray(np.clip(a * (.82 + .36 * g)[..., None], 0, 255).astype('uint8'))
@layer
def rayswall():  # hall wall, one bay as tall as the wall: rays climb out of a lamp
    im = new(CREAM); d = ImageDraw.Draw(im); a = np.linspace(0, 1, M)[:, None]; g = np.array(ORANGE) * (1 - a) + np.array(CREAM) * a; im.paste(Image.fromarray(np.repeat(g[:, None], M, 1).astype('uint8').reshape(M, M, 3))); c = (M // 2, int(M * .80))
    rays(d, c, 120, M * 1.3, pi * .06, pi * .94, 23, [JADE, CREAM, ORANGE, IVORY, DEEP, CREAM, GOLD, IVORY])
    for x in (0, M): d.rectangle([x - 90, 0, x + 90, M], fill=DEEP); [d.rectangle([x + o - 9, 0, x + o + 9, M], fill=GOLD) for o in (-90, -45, 0, 45, 90)]
    d.rectangle([0, int(M * .82), M, M], fill=DEEP)
    for i in range(16): x = i * M // 16; d.polygon([(x, M * .97), (x + M // 32, M * .86), (x + M // 16, M * .97)], fill=JADE if i % 2 else RUST, outline=GOLD)
    for y in (.82, .845, .985): d.rectangle([0, M * y - 7, M, M * y + 7], fill=GOLD)
    return im
@layer
def lobbywall():  # jade panels, stepped frames, frozen fountains
    im = new((58, 134, 112)); d = ImageDraw.Draw(im); s = M // 2
    for i in range(2):
        x = i * s
        for k, col in enumerate((GOLD, DEEP, GOLD, (84, 166, 138))): e = 40 + k * 26; d.polygon([(x + e, M), (x + e, 260 + e), (x + e + 90, 260 + e), (x + e + 90, 130 + e), (x + s - e - 90, 130 + e), (x + s - e - 90, 260 + e), (x + s - e, 260 + e), (x + s - e, M)], fill=col)
        for k in range(7):
            for sgn in (-1, 1): h = 1180 - k * 130; w = 70 + k * 46; t = np.linspace(0, 1, 24); d.line([(x + s / 2 + sgn * w * q, M * .80 - h * (.55 + 1.8 * q * (1 - q)) + h * .55 * q * q * q) for q in t], fill=[IVORY, GOLD][k % 2], width=15, joint='curve')
        d.rectangle([x + s / 2 - 9, M * .24, x + s / 2 + 9, M * .80], fill=IVORY)
    d.rectangle([0, int(M * .80), M, M], fill=(38, 26, 26))
    for i in range(8): d.rectangle([i * M // 8 + 26, M * .835, (i + 1) * M // 8 - 26, M * .965], outline=GOLD, width=9)
    for y in (.80, .985): d.rectangle([0, M * y - 10, M, M * y + 10], fill=GOLD)
    return im
@layer
def ceiling():  # cream deepening to orange: v 0 = middle, 1 = the edge
    a = np.linspace(0, 1, M)[:, None, None]; g = np.array(IVORY) * (1 - a**1.6) + np.array(ORANGE) * a**1.6; im = Image.fromarray(np.repeat(g, M, 1).astype('uint8')); d = ImageDraw.Draw(im)
    for i in range(4):
        x = i * M // 4
        d.polygon([(x + M // 8 - 16, 0), (x + M // 8 + 16, 0), (x + M // 8 + 120, M), (x + M // 8 - 120, M)], fill=(246, 206, 142)); d.polygon([(x + M // 8 - 4, 0), (x + M // 8 + 4, 0), (x + M // 8 + 44, M), (x + M // 8 - 44, M)], fill=GOLD); d.line([(x, 0), (x, M)], fill=JADE, width=20)
        for k in range(5): y = M * (.3 + .15 * k); d.polygon([(x + 30, y), (x + 70, y - 60), (x + 110, y), (x + 70, y + 60)], fill=JADE if k % 2 else RUST)
    return im
@layer
def lobbyceiling():  # stars and stepped coffers
    im = new((28, 62, 74)); d = ImageDraw.Draw(im); s = M // 2
    for i in range(2):
        for j in range(2):
            x, y = i * s, j * s
            for k, col in enumerate((GOLD, IVORY, ORANGE, GOLD, (24, 52, 72))): e = k * 40 + 8; d.rectangle([x + e, y + e, x + s - e, y + s - e], fill=col)
            rays(d, (x + s / 2, y + s / 2), 70, 330, 0, 2 * pi, 32, [GOLD, (24, 52, 72)]); rays(d, (x + s / 2, y + s / 2), 40, 220, .1, 2 * pi + .1, 16, [IVORY, ORANGE])
    return im
@layer
def mural():  # the bay at sunset, a flat bold poster of it: above the lobby stairs
    im = new(ORANGE); d = ImageDraw.Draw(im); c = (M // 2, int(M * .56))
    rays(d, c, 0, M * 1.2, 0, pi, 27, [(244, 176, 84), ORANGE, (250, 206, 128)]); d.ellipse([c[0] - 260, c[1] - 260, c[0] + 260, c[1] + 260], fill=IVORY); d.rectangle([0, c[1], M, M], fill=DEEP)
    for k in range(9): y = c[1] + 24 + k * k * 8; d.rectangle([c[0] - 270 + k * 18, y, c[0] + 270 - k * 18, y + 9 + k * 2], fill=(250, 206, 128))
    r = np.random.default_rng(8)
    for side in (0, 1):
        for i in range(9):
            w = int(r.integers(90, 150)); x = i * 100 if side == 0 else M - i * 100 - w; h = int((9 - i) * 46 + r.integers(40, 160)); col = [JADE, RUST, CREAM, ROSE][i % 4]; d.rectangle([x, c[1] - h, x + w, c[1]], fill=col); d.rectangle([x + w // 3, c[1] - h - 50, x + 2 * w // 3, c[1] - h], fill=col)
            for q in range(3, h - 20, 44): d.rectangle([x + 14, c[1] - h + q, x + w - 14, c[1] - h + q + 14], fill=INK if q % 88 < 44 else GOLD)
    for x, y, s in ((520, 1450, 1.0), (1500, 1580, 1.3), (1060, 1330, .6)): d.polygon([(x - 150 * s, y), (x + 150 * s, y), (x + 110 * s, y + 46 * s), (x - 110 * s, y + 46 * s)], fill=INK); d.polygon([(x, y - 10), (x, y - 330 * s), (x + 170 * s, y - 40 * s)], fill=IVORY); d.polygon([(x - 12, y - 10), (x - 12, y - 270 * s), (x - 120 * s, y - 40 * s)], fill=RED)
    for bx, f in ((150, 1), (M - 150, -1)):
        d.line([(bx, M), (bx + 40 * f, M * .62), (bx + 130 * f, M * .30)], fill=INK, width=46, joint='curve')
        for t in np.linspace(-.5, 3.6, 9): e = (bx + 130 * f + cos(t) * 330, M * .30 - sin(t) * 210 + 80); d.polygon([(bx + 130 * f, M * .30 - 20), (e[0], e[1]), (bx + 130 * f + cos(t) * 160, M * .30 - sin(t) * 190 + 60)], fill=DEEP if int(t * 3) % 2 else JADE)
    d.rectangle([0, 0, M - 1, M - 1], outline=GOLD, width=44); return im
def poster(k, w=1024, h=1024):
    T = [('THE LAST TRAM', 'to Colaba', WINE, GOLD), ('MOON OVER', 'MALABAR', DEEP, IVORY), ('CAPTAIN', 'CHAMELI', RED, CREAM), ('THE SILENT', 'SITAR', INK, ROSE), ('KING OF', 'KITES', SKY, RUST), ('NINE STEPS', 'BELOW', JADE, INK), ('MONSOON', 'EXPRESS', (44, 60, 104), ORANGE), ('LADY OF THE', 'LIFT', ROSE, WINE)]
    a, b, bg, fg = T[k]; im = new(bg, w, h); d = ImageDraw.Draw(im); m = tuple((x + y) // 2 for x, y in zip(bg, fg)); c = (w // 2, int(h * .46))
    if k == 0: rays(d, (w // 2, h * .7), 0, 900, 0, pi, 15, [m, bg]); d.rounded_rectangle([250, 330, 774, 720], 60, fill=fg); d.rectangle([290, 380, 734, 520], fill=INK); [d.rectangle([310 + i * 108, 396, 396 + i * 108, 506], fill=ORANGE) for i in range(4)]; d.ellipse([462, 560, 562, 660], fill=IVORY); d.line([(512, 330), (600, 190)], fill=fg, width=12)
    if k == 1: d.ellipse([300, 130, 760, 590], fill=fg); [d.polygon([(0, 760 - i * 60), (300, 520 + i * 40), (560, 640 + i * 30), (w, 500 + i * 70), (w, h), (0, h)], fill=tuple(int(q * (1 - i * .3)) for q in JADE)) for i in range(3)]
    if k == 2: rays(d, c, 0, 900, 0, 2 * pi, 24, [bg, m]); d.ellipse([362, 240, 662, 560], fill=(150, 90, 60)); d.polygon([(330, 330), (512, 120), (694, 330)], fill=INK); d.ellipse([490, 220, 534, 264], fill=GOLD); d.rectangle([370, 372, 654, 430], fill=INK); d.polygon([(250, 760), (400, 560), (624, 560), (774, 760)], fill=DEEP)
    if k == 3: d.ellipse([360, 470, 664, 760], fill=RUST); d.ellipse([470, 570, 554, 654], fill=INK); d.polygon([(480, 480), (544, 480), (700, 90), (650, 70)], fill=GOLD); [d.arc([100 + i * 46, 160 + i * 46, 924 - i * 46, 984 - i * 46], 200, 340, fill=fg, width=7) for i in range(5)]
    if k == 4: [d.polygon([(x, y - s), (x + s * .75, y), (x, y + s), (x - s * .75, y)], fill=q) for x, y, s, q in ((330, 300, 170, RED), (660, 220, 120, GOLD), (720, 520, 200, JADE), (380, 620, 100, IVORY))]; [d.line([(x, y), (512, 860)], fill=INK, width=4) for x, y in ((330, 470), (660, 340), (720, 720), (380, 720))]
    if k == 5: [d.rectangle([180 + i * 74, 170 + i * 66, 844, 236 + i * 66], fill=tuple(int(q * (1 - i * .1)) for q in CREAM)) for i in range(9)]; d.ellipse([250, 560, 330, 640], fill=INK); d.polygon([(220, 760), (290, 620), (360, 760)], fill=INK)
    if k == 6: rays(d, (w // 2, 420), 0, 1000, 0, 2 * pi, 30, [bg, m]); d.polygon([(300, 770), (724, 770), (630, 250), (394, 250)], fill=INK); d.ellipse([452, 320, 572, 440], fill=IVORY); [d.line([(420 - i * 60, 780), (300 - i * 80, 820)], fill=fg, width=14) for i in range(4)]; [d.line([(x, y), (x - 26, y + 90)], fill=IVORY, width=4) for x, y in np.random.default_rng(4).integers(0, 760, (60, 2))]
    if k == 7: d.rectangle([260, 120, 764, 780], fill=INK); [d.line([(260 + i * 84, 120), (260 + i * 84, 780)], fill=GOLD, width=9) for i in range(7)]; [d.line([(260, 120 + i * 132), (764, 252 + i * 132 - 132)], fill=GOLD, width=9) for i in range(6)]; d.ellipse([440, 250, 584, 420], fill=fg); d.polygon([(380, 780), (512, 400), (644, 780)], fill=fg)
    d.rectangle([0, 800, w, h], fill=bg); text(d, (w / 2, 846), a, 92, fg, fit=860); text(d, (w / 2, 936), b, 80, fg, fit=860); d.rectangle([14, 14, w - 15, h - 15], outline=fg, width=16); return im
@layer
def posters():
    im = new(INK)
    for k in range(4): im.paste(poster(k).resize((M // 2 - 8, M // 2 - 8)), ((k % 2) * M // 2 + 4, (k // 2) * M // 2 + 4))
    return im
@layer
def posters2():
    im = new(INK)
    for k in range(4): im.paste(poster(k + 4).resize((M // 2 - 8, M // 2 - 8)), ((k % 2) * M // 2 + 4, (k // 2) * M // 2 + 4))
    return im
@layer
def signs():  # eight strips, one over another
    im = new(INK); d = ImageDraw.Draw(im); h = M // 8
    for i, (s, bg, fg) in enumerate((('REGAL', INK, (255, 214, 120)), ('HOUSE FULL', RED, IVORY), ('TICKETS', DEEP, GOLD), ('SODA  ·  SAMOSA  ·  CHAI', RUST, IVORY), ('STALLS', INK, GOLD), ('BALCONY', INK, GOLD), ('NOW SHOWING  ·  THE HUNTER', IVORY, WINE), ('STAGE DOOR  ·  SILENCE', WINE, CREAM))): d.rectangle([0, i * h, M, i * h + h], fill=bg); d.rectangle([12, i * h + 12, M - 12, i * h + h - 12], outline=fg, width=7); text(d, (M / 2, i * h + h / 2 + 6), s, 190, fg, fit=M - 160)
    return im
@layer
def curtain():
    x = np.linspace(0, 1, M); f = .5 + .5 * np.sin(x * 2 * pi * 8 + .6 * np.sin(x * 2 * pi * 2)); a = (np.array(WINE) * .55)[None] * (1 - f[:, None]) + np.array(RED)[None] * f[:, None]; im = Image.fromarray(np.repeat(a[None], M, 0).astype('uint8')); d = ImageDraw.Draw(im)
    d.rectangle([0, M * .90, M, M * .915], fill=GOLD); [d.line([(i * M // 128, M * .915), (i * M // 128, M * .985)], fill=GOLD, width=9) for i in range(128)]; return im
@layer
def plain():  # 4 x 4 plain stuffs: brass, dark wood, velvet, black, ivory, jade, brick, marble, chrome, leather, paper, rust, light, orange light, cream plaster, deep
    im = new(INK); d = ImageDraw.Draw(im); q = M // 4
    for i, c in enumerate(((206, 152, 62), (84, 46, 26), (168, 24, 36), (22, 20, 22), IVORY, JADE, (150, 72, 48), (222, 214, 200), (176, 182, 186), (110, 44, 26), (226, 206, 160), RUST, (255, 236, 190), (255, 160, 70), CREAM, DEEP)): d.rectangle([(i % 4) * q, (i // 4) * q, (i % 4) * q + q, (i // 4) * q + q], fill=c)
    return im
@layer
def plaster():  # backstage: brick showing through paint, ropes' shadows and chalk
    im = new((206, 176, 132)); d = ImageDraw.Draw(im); r = np.random.default_rng(12); k = noise(M, 5, 3) + .4 * noise(M, 20, 4)
    b = new((120, 84, 62)); e = ImageDraw.Draw(b)
    for j in range(24):
        for i in range(-1, 9): x = i * 256 + (128 if j % 2 else 0); t = .8 + .4 * r.random(); e.rectangle([x + 5, j * M / 24 + 5, x + 251, (j + 1) * M / 24 - 5], fill=tuple(int(v * t) for v in (158, 78, 52)))
    im = Image.composite(b, im, Image.fromarray(((k > .92) * 255).astype('uint8'))); d = ImageDraw.Draw(im); d.rectangle([0, M * .72, M, M * .74], fill=DEEP); text(d, (520, 700), 'ACT 2  >', 120, IVORY, 'InstrumentSans-Medium.ttf'); [d.line([(1500 + i * 34, 640), (1500 + i * 34, 780)], fill=IVORY, width=9) for i in range(4)]; d.line([(1480, 760), (1640, 660)], fill=IVORY, width=9); return im
@layer
def leader():  # the film: 4 x 4 pictures, counting down for ever and the Hunter looking in
    im = new((214, 204, 180)); q = M // 4; k0 = np.random.default_rng(5)
    for i in range(16):
        f = new((224, 214, 190), q, q); d = ImageDraw.Draw(f); c = (q // 2, q // 2); d.pieslice([-q, -q, 2 * q, 2 * q], -90, -90 + 360 * ((i % 4) + .5) / 4, fill=(186, 176, 152)); d.line([(0, c[1]), (q, c[1])], fill=INK, width=5); d.line([(c[0], 0), (c[0], q)], fill=INK, width=5)
        [ring(d, c, r, INK, 7) for r in (190, 160)]; text(d, c, str(4 - i // 4), 260, INK)
        if i == 13: d.rectangle([0, 0, q, q], fill=INK); d.ellipse([150, 130, 362, 400], fill=(196, 184, 160)); [d.ellipse([x - 34, 210, x + 34, 278], fill=INK) for x in (206, 306)]; [d.ellipse([x - 8, 236, x + 8, 252], fill=IVORY) for x in (206, 306)]; d.chord([180, 270, 332, 380], 10, 170, fill=INK); [d.line([(192 + k * 16, 318), (200 + k * 16, 372)], fill=IVORY, width=5) for k in range(9)]
        [d.line([(x, 0), (x, q)], fill=(120, 112, 96), width=2) for x in k0.integers(0, q, 2)]; im.paste(f, ((i % 4) * q, (i // 4) * q))
    return im
NAMES = list(L)
if __name__ == '__main__':
    from concurrent.futures import ThreadPoolExecutor
    def go(n): im = wear(L[n](), **({'much': .05, 'speck': .012} if n in ('posters', 'posters2', 'signs', 'plain', 'leader') else {})); im.save(f'{OUT}/{n}.png'); return im
    with ThreadPoolExecutor(8) as p: I = list(p.map(go, NAMES))
    s = Image.new('RGB', (5 * 400, 4 * 400)); [s.paste(im.resize((396, 396)), (i % 5 * 400, i // 5 * 400)) for i, im in enumerate(I)]; s.save(OUT + '/sheet.jpg', quality=88); t = Image.new('RGB', (4 * N, 4 * N)); [t.paste(im, (i % 4 * N, i // 4 * N)) for i, im in enumerate(I)]; t.save(OUT + '/regal-art.jpg', quality=93, subsampling=0); print(NAMES)
