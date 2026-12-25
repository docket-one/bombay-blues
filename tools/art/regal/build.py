# The Regal, built and lit: blender -b --python tools/art/regal/build.py -- <folder> [look|bake] [samples]
# One list of flat pieces makes the walls you see, the solids you hit and the light baked on them. Metres; y goes from the street to the stage.
import bpy, sys, os, json, numpy as np
from math import pi, sin, cos, sqrt
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; MODE = A[1]; SPP = int(A[2]) if len(A) > 2 else 128
NAMES = 'medallion terrace carpet parquet rayswall lobbywall ceiling lobbyceiling mural posters posters2 signs curtain plain plaster leader'.split(); LAY = {n: i for i, n in enumerate(NAMES)}
PLAIN = {n: ((i % 4 + .5) / 4, 1 - (i // 4 + .5) / 4) for i, n in enumerate('brass wood velvet black ivory jade brick marble chrome leather paper rust light amber cream deep'.split())}
v = lambda *a: np.array(a, float); WALLS, THINGS = [], []; SOLID = []; RAMPS = []; LAMPS = []; GLOW = [0.]
def quad(p, uv, lay, big=True, glow=None):  # p: four corners, seen from outside anticlockwise
    (WALLS if big else THINGS).append((np.array(p, float), np.array(uv, float), LAY[lay], GLOW[0] if glow is None else glow))
def solid(a, b): SOLID.append([[(p + q) / 2 for p, q in zip(a, b)], [abs(q - p) for p, q in zip(a, b)]])
def box(a, b, stuff, big=False, hard=False, skip='', glow=None, tile=None):  # stuff: a plain one, or a layer with tile = metres a picture
    a, b = v(*a), v(*b); x, y, z = a; X, Y, Z = b
    F = dict(d=[(x, Y, z), (X, Y, z), (X, y, z), (x, y, z)], u=[(x, y, Z), (X, y, Z), (X, Y, Z), (x, Y, Z)], s=[(x, y, z), (X, y, z), (X, y, Z), (x, y, Z)], n=[(X, Y, z), (x, Y, z), (x, Y, Z), (X, Y, Z)], w=[(x, Y, z), (x, y, z), (x, y, Z), (x, Y, Z)], e=[(X, y, z), (X, Y, z), (X, Y, Z), (X, y, Z)])
    for k, p in F.items():
        if k in skip: continue
        if stuff in PLAIN: quad(p, [PLAIN[stuff]] * 4, 'plain', big, glow)
        else:
            p = np.array(p); i, j = ((0, 1) if k in 'ud' else (0, 2) if k in 'sn' else (1, 2)); tu, tv = tile; quad(p, np.c_[p[:, i] / tu, p[:, j] / tv], stuff, big, glow)
    if hard: solid(a, b)
def wall(axis, at, lo, hi, z0, z1, face, stuff, tile, holes=(), thick=.4, back=None):  # face +1/-1: the side you see
    cuts = sorted({lo, hi, *[h for q in holes for h in q[:2]]}); zs = sorted({z0, z1, *[h for q in holes for h in q[2:]]})
    for a, b in zip(cuts, cuts[1:]):
        for c, d in zip(zs, zs[1:]):
            if any(q[0] <= a and b <= q[1] and q[2] <= c and d <= q[3] for q in holes): continue
            for f, stuff_, til in ((face, stuff, tile),) + (((-face, *back),) if back else ()):
                o = at if f == face else at - face * thick; P = [(a, c), (b, c), (b, d), (a, d)]; flip = (f > 0) == (axis == 'x'); P = P if flip else [P[1], P[0], P[3], P[2]]
                pts = [(o, s, t) if axis == 'x' else (s, o, t) for s, t in P]; uv = [((s - lo if flip else hi - s) / til[0], (t - z0) / til[1]) for s, t in P]; uv = [PLAIN[stuff_]] * 4 if stuff_ in PLAIN else uv; quad(pts, uv, 'plain' if stuff_ in PLAIN else stuff_)
            e = sorted((at, at - face * thick)); solid((e[0], a, c) if axis == 'x' else (a, e[0], c), (e[1], b, d) if axis == 'x' else (b, e[1], d))
    for a, b, c, d in holes:  # jambs in brass
        e = sorted((at, at - face * thick)); w = .14
        for s0, s1, t0, t1 in ((a - .02, a + w, c, d), (b - w, b + .02, c, d), (a, b, d - w, d + .02)) + (((a, b, c - .02, c + w),) if c > z0 + .1 else ()): box((e[0] - .06, s0, t0) if axis == 'x' else (s0, e[0] - .06, t0), (e[1] + .06, s1, t1) if axis == 'x' else (s1, e[1] + .06, t1), 'brass')
def floor(x, X, y, Y, z, stuff, tile, thick=.4, under=None, cut=1):
    quad([(x, y, z), (X, y, z), (X, Y, z), (x, Y, z)], [((a - x) / tile[0], (b - y) / tile[1]) for a, b in ((x, y), (X, y), (X, Y), (x, Y))], stuff); solid((x, y, z - thick), (X, Y, z))
    if under: s, t = under; quad([(x, Y, z - thick), (X, Y, z - thick), (X, y, z - thick), (x, y, z - thick)], [((a - x) / t[0], (b - y) / t[1]) for a, b in ((x, Y), (X, Y), (X, y), (x, y))], s)
def picture(c, w, h, axis, face, lay, cell=(0, 0, 1, 1), frame='brass', big=True, glow=0):  # flat on a wall
    a, b = c[1 if axis == 'x' else 0] - w / 2, c[1 if axis == 'x' else 0] + w / 2; o = c[0 if axis == 'x' else 1] + face * .07; P = [(a, c[2] - h / 2), (b, c[2] - h / 2), (b, c[2] + h / 2), (a, c[2] + h / 2)]; U = [(cell[0], cell[1]), (cell[2], cell[1]), (cell[2], cell[3]), (cell[0], cell[3])]
    if (face > 0) != (axis == 'x'): P = [P[1], P[0], P[3], P[2]]
    quad([(o, s, t) if axis == 'x' else (s, o, t) for s, t in P], U, lay, big, glow); k = .09; q = sorted((o + face * .03, o - face * .07))
    for s0, s1, t0, t1 in ((a - k, a, c[2] - h / 2 - k, c[2] + h / 2 + k), (b, b + k, c[2] - h / 2 - k, c[2] + h / 2 + k), (a, b, c[2] + h / 2, c[2] + h / 2 + k), (a, b, c[2] - h / 2 - k, c[2] - h / 2)): box((q[0], s0, t0) if axis == 'x' else (s0, q[0], t0), (q[1], s1, t1) if axis == 'x' else (s1, q[1], t1), frame)
SIGN = lambda i: (0, 1 - (i + 1) / 8, 1, 1 - i / 8); POST = lambda i: (['posters', 'posters2'][i // 4], ((i % 2) / 2, 1 - (i % 4 // 2 + 1) / 2, (i % 2 + 1) / 2, 1 - (i % 4 // 2) / 2))
def turned(c, prof, stuff, n=12, glow=0, hard=None):  # a round thing: prof = [(radius, height)]
    for (r, z), (R, Z) in zip(prof, prof[1:]):
        for i in range(n): a, b = 2 * pi * i / n, 2 * pi * (i + 1) / n; quad([(c[0] + cos(a) * r, c[1] + sin(a) * r, c[2] + z), (c[0] + cos(b) * r, c[1] + sin(b) * r, c[2] + z), (c[0] + cos(b) * R, c[1] + sin(b) * R, c[2] + Z), (c[0] + cos(a) * R, c[1] + sin(a) * R, c[2] + Z)], [PLAIN[stuff]] * 4, 'plain', False, glow)
    if hard: solid((c[0] - hard, c[1] - hard, c[2]), (c[0] + hard, c[1] + hard, c[2] + prof[-1][1]))
def lamp(x, y, z, face, axis='x'):  # frosted cubes, stepped
    for w, h, d, m, g in ((.30, .95, .16, 'light', 9), (.62, .60, .11, 'amber', 6), (.92, .28, .07, 'light', 6), (.40, 1.10, .05, 'brass', 0)):
        a = sorted((0, face * d)); box((x + a[0], y - w / 2, z - h / 2) if axis == 'x' else (x - w / 2, y + a[0], z - h / 2), (x + a[1], y + w / 2, z + h / 2) if axis == 'x' else (x + w / 2, y + a[1], z + h / 2), m, glow=g)
def leaf(c, t, out, up):  # a palm leaf: folded down its middle, bending over
    P = [(q, c[0] + cos(t) * out * q, c[1] + sin(t) * out * q, c[2] + up * (1.9 * q - 1.15 * q * q)) for q in np.linspace(0, 1, 6)]
    for (q, x, y, z), (Q, X, Y, Z) in zip(P, P[1:]):
        w, W = .13 * sin(pi * min(q + .12, 1)), .13 * sin(pi * min(Q + .12, 1)) * (Q < 1)
        for f in (-1, 1): a = [(x, y, z), (X, Y, Z), (X - sin(t) * W * f, Y + cos(t) * W * f, Z - W * .5), (x - sin(t) * w * f, y + cos(t) * w * f, z - w * .5)]; [quad(k, [PLAIN['jade']] * 4, 'plain', False) for k in (a, a[::-1])]
def seat(x, y, z, face=1):  # looks at +y
    box((x - .29, y - .22, z + .30), (x + .29, y + .26, z + .42), 'velvet'); box((x - .29, y - .30, z + .38), (x + .29, y - .20, z + .92), 'velvet'); box((x - .25, y - .33, z + .30), (x + .25, y - .30, z + .90), 'wood', skip='n'); box((x - .29, y - .335, z + .90), (x + .29, y - .20, z + .95), 'brass'); box((x - .17, y - .29, z + .95), (x + .17, y - .21, z + 1.02), 'velvet', skip='d'); box((x - .05, y - .338, z + .76), (x + .05, y - .33, z + .82), 'brass', skip='n')
    box((x - .345, y - .28, z), (x - .295, y + .20, z + .56), 'wood', skip='d')
def rows(x0, n, y, z): [seat(x0 + i * .69, y, z) for i in range(n)]; e = x0 + (n - 1) * .69; box((e + .295, y - .28, z), (e + .345, y + .20, z + .56), 'wood', skip='d'); solid((x0 - .34, y - .32, z + .30), (e + .34, y + .24, z + .43)); solid((x0 - .34, y - .34, z + .43), (e + .34, y - .20, z + .96)); box((e + .345, y - .1, z + .30), (e + .36, y + .04, z + .44), 'light', glow=2)
def rail(a, b, z, h=.85):  # brass over jade fins, along x or y
    a, b = v(*a), v(*b); L = np.linalg.norm(b - a); u = (b - a) / L; w = v(.05, .05); lo, hi = np.minimum(a, b) - w, np.maximum(a, b) + w; box((*lo, z + h - .09), (*hi, z + h), 'brass'); box((*lo, z), (*hi, z + .07), 'brass'); solid((*lo, z), (*hi, z + h))
    for t in np.arange(.2, L, .42): c = a + u * t; box((*(c - .025), z + .07), (*(c + .025), z + h - .09), 'jade' if int(t / .42) % 4 else 'brass', skip='ud')
def stairs(x, X, y, Y, z, Z, n=22):
    for i in range(n): a, b = y + (Y - y) * i / n, y + (Y - y) * (i + 1) / n; h, H = z + (Z - z) * i / n, z + (Z - z) * (i + 1) / n; quad([(x, a, H), (X, a, H), (X, b, H), (x, b, H)], [(x / 3, a / 3), (X / 3, a / 3), (X / 3, b / 3), (x / 3, b / 3)], 'carpet'); quad([(x, a, h), (X, a, h), (X, a, H), (x, a, H)], [PLAIN['marble']] * 4, 'plain'); box((x, a - .02, H - .03), (X, a + .02, H + .012), 'brass')
    for q, f in ((x, -1), (X, 1)): P = [(q, y, z), (q, Y, z), (q, Y, Z)]; P = P if f > 0 else P[::-1]; quad(P + [P[-1]], [PLAIN['jade']] * 4, 'plain')
    RAMPS.append([x, X, y, Y, z, Z])
# ---- Lobby: x -12..12, y -16..0, 9.6 high ----
H = 9.6; floor(-12, 12, -16, 0, 0, 'terrace', (4, 4)); quad([(-4, -12, .012), (4, -12, .012), (4, -4, .012), (-4, -4, .012)], [(0, 0), (1, 0), (1, 1), (0, 1)], 'medallion')
for x in (-12, 12): wall('x', x, -16, 0, 0, H, -np.sign(x), 'lobbywall', (4.8, 4.8))
wall('y', -16, -12, 12, 0, H, 1, 'lobbywall', (4.8, 4.8)); doors = [(s * 5.6 - 1.6, s * 5.6 + 1.6, z, z + 3.1) for s in (-1, 1) for z in (0, 4.8)]
wall('y', 0, -12, 12, 0, H, -1, 'lobbywall', (4.8, 4.8), doors, back=('rayswall', (4.8, 9.6)))
quad([(-12, 0, H), (12, 0, H), (12, -16, H), (-12, -16, H)], [(-3, 0), (3, 0), (3, -4), (-3, -4)], 'lobbyceiling'); solid((-12, -16, H), (12, 0, H + .4))
for i in range(-2, 3): box((i * 4 - .16, -16, H - .34), (i * 4 + .16, 0, H), 'cream', big=True); box((i * 4 - .19, -16, H - .40), (i * 4 + .19, 0, H - .34), 'brass')
for y in (-12, -8, -4): box((-12, y - .16, H - .30), (12, y + .16, H), 'cream', big=True)
for x, X, y, Y in ((-12, 12, -16, -15.72), (-12, 12, -.28, 0), (-12, -11.72, -16, 0), (11.72, 12, -16, 0)): box((x, y, H - .62), (X, Y, H - .34), 'brass'); box((x, y, H - .34), (X, Y, H - .30), 'light', glow=5)
floor(-12, 12, -4.6, 0, 4.8, 'carpet', (3, 3), under=('lobbyceiling', (4, 4.6))); box((-9, -4.75, 4.36), (9, -4.6, 4.86), 'jade', big=True); [box((-9, -4.79, z), (9, -4.75, z + .06), 'brass') for z in (4.38, 4.50, 4.74)]; rail((-9, -4.6), (9, -4.6), 4.8)
for s in (-1, 1):
    x, X = sorted((s * 9, s * 12)); stairs(x, X, -14.6, -4.6, 0, 4.8); n = 12
    for i in range(n): t = (i + .5) / n; y = -14.6 + 10 * t; z = 4.8 * t; box((s * 9 - .05, y - .38, z + .62), (s * 9 + .05, y + .40, z + .72 + .1), 'brass'); box((s * 9 - .03, y - .03, z), (s * 9 + .03, y + .03, z + .7), 'jade'); solid((s * 9 - .06, y - .42, z), (s * 9 + .06, y + .42, z + .8))
    box((s * 9 - .22, -15.0, 0), (s * 9 + .22, -14.56, 1.25), 'jade', hard=True); turned((s * 9, -14.78, 1.25), [(0.06, 0), (.30, .16), (.34, .34), (.22, .56), (0, .64)], 'light', 12, glow=8)
    for i, y in enumerate((-12.6, -9.6, -6.6)): l, c = POST(i + (4 if s > 0 else 0)); z = 1.9 + 4.8 * (y + 14.6) / 10 + .9; picture((s * 12, y, z), 1.9, 1.9, 'x', -s, l, c); lamp(s * 12, y + 1.5, z + .5, -s)
    turned((s * 4.0, -4.3, 0), [(.42, 0), (.42, .25), (.30, .32), (.27, 4.0), (.44, 4.2), (.44, 4.36)], 'marble', 14, hard=.3); turned((s * 4.0, -4.3, 0), [(.33, 3.4), (.33, 3.5)], 'brass', 14)
    picture((s * 5.6, 0, 3.55), 3.0, .5, 'y', -1, 'signs', SIGN(4), glow=.7); picture((s * 5.6, 0, 8.3), 3.0, .5, 'y', -1, 'signs', SIGN(5), glow=.7); lamp(s * 2.9, 0, 2.2, -1, 'y'); lamp(s * 8.4, 0, 2.2, -1, 'y'); lamp(s * 8.4, 0, 6.8, -1, 'y')
picture((0, 0, 7.1), 4.2, 4.2, 'y', -1, 'mural'); l, c = POST(3); picture((0, 0, 1.9), 2.2, 2.2, 'y', -1, l, c)
for i in range(4):  # street doors: rain blue glass
    x = -4.5 + i * 3; quad([(x + 1.25, -15.94, .1), (x - 1.25, -15.94, .1), (x - 1.25, -15.94, 3.2), (x + 1.25, -15.94, 3.2)], [PLAIN['deep']] * 4, 'plain', True, 3.0)
    for a in (-1.25, 0, 1.25): box((x + a - .06, -16, 0), (x + a + .06, -15.86, 3.3), 'brass')
    for z in (0, 1.1, 2.4, 3.2): box((x - 1.25, -16, z), (x + 1.25, -15.88, z + .1), 'brass')
    rng = np.linspace(-.5, .5, 5); [box((x + a * 1.9 - .03, -15.93, 1.2), (x + a * 1.9 + .03, -15.90, 2.4), 'brass') for a in rng]
picture((0, -16, 4.2), 8.4, 1.05, 'y', 1, 'signs', SIGN(6), glow=1.4); picture((0, -16, 6.6), 6.4, 1.9, 'y', 1, 'signs', SIGN(0), glow=1.6)
for s in (-1, 1): l, c = POST(5 + (s > 0)); picture((s * 8.4, -16, 2.4), 2.2, 2.2, 'y', 1, l, c); lamp(s * 6.7, -16, 5.6, 1, 'y')
box((-8.2, -12.6, 0), (-6.6, -7.0, 1.05), 'jade', hard=True); box((-8.3, -12.7, 1.05), (-6.5, -6.9, 1.14), 'marble'); [box((-6.56, y, .15), (-6.52, y + .5, .9), 'brass') for y in np.arange(-12.4, -7.2, .7)]; box((-8.2, -12.6, 2.7), (-6.6, -7.0, 3.3), 'rust', hard=True); picture((-6.6, -9.8, 3.0), 5.2, .5, 'x', 1, 'signs', SIGN(3), glow=1.0)  # soda counter
for y in (-12.5, -7.1): box((-8.15, y - .05, 1.1), (-8.05, y + .05, 2.7), 'brass'); box((-6.75, y - .05, 1.1), (-6.65, y + .05, 2.7), 'brass')
for i, y in enumerate(np.arange(-12.2, -7.3, .55)): turned((-7.8, y, 1.14), [(.09, 0), (.10, .22), (.04, .30), (.04, .38), (0, .39)], ['amber', 'rust', 'jade', 'velvet'][i % 4], 7); turned((-6.95, y + .2, 1.14), [(.05, 0), (.07, .16)], 'chrome', 7)
for y in (-11.8, -10.4, -9.0, -7.7): turned((-5.8, y, 0), [(.22, 0), (.22, .05), (.05, .08), (.05, .62), (.21, .64), (.22, .76), (0, .78)], 'velvet', 10, hard=.18)
box((6.2, -11.6, 0), (8.2, -9.2, 1.0), 'velvet', hard=True); box((6.1, -11.7, 1.0), (8.3, -9.1, 1.1), 'brass'); [box((x, y, 1.1), (x + .1, y + .1, 2.7), 'brass') for x in (6.2, 8.1) for y in (-11.6, -9.3)]; box((6.0, -11.8, 2.7), (8.4, -9.0, 2.85), 'brass'); box((6.2, -11.6, 2.85), (8.2, -9.2, 3.35), 'deep', hard=True); solid((6.2, -11.6, 1.0), (8.2, -9.2, 2.85)); picture((6.2, -10.4, 3.1), 2.2, .42, 'x', -1, 'signs', SIGN(2), glow=1.0); box((6.5, -11.3, 2.6), (7.9, -9.5, 2.7), 'light', glow=6)  # tickets
for s in (-1, 1): box((s * 2.6 - 1.1, -14.9, .12), (s * 2.6 + 1.1, -14.1, .46), 'velvet', hard=True); box((s * 2.6 - 1.1, -15.1, .3), (s * 2.6 + 1.1, -14.85, 1.0), 'velvet', hard=True); [box((s * 2.6 + a - .1, -15.1, .1), (s * 2.6 + a + .1, -14.05, .68), 'brass') for a in (-1.15, 1.15)]
for s in (-1, 1): turned((s * 3.4, -1.0, 0), [(.30, 0), (.38, .4), (.30, .62), (.34, .66)], 'brass', 12, hard=.3); [leaf((s * 3.4, -1.0, .6), t, 1.0 + .35 * sin(t * 5), 1.5 + .5 * sin(t * 3)) for t in np.arange(0, 6.2, .52)]
def chandelier(c, k):  # stepped rings of glass
    box((c[0] - .04, c[1] - .04, c[2]), (c[0] + .04, c[1] + .04, H), 'brass')
    for i, (r, z) in enumerate(((1.7, 0), (1.25, -.42), (.8, -.80), (.38, -1.15))): turned(v(*c) + v(0, 0, z), [(0, -.02), (r * k - .1, .02)], 'light', 20, glow=4); turned(v(*c) + v(0, 0, z), [(r * k, 0), (r * k, .30)], 'light', 20, glow=6); turned(v(*c) + v(0, 0, z), [(r * k - .1, .02), (r * k + .05, -.03), (r * k + .05, .02)], 'brass', 20); turned(v(*c) + v(0, 0, z), [(r * k + .05, .28), (r * k + .05, .34), (.05, .36)], 'brass', 20)
chandelier((0, -8, 7.6), 1.0)
[floor(s * 5.6 - 1.6, s * 5.6 + 1.6, -.4, .4, z + .004, 'carpet', (3.2, .8)) for s in (-1, 1) for z in (0, 4.8)]
# ---- Hall: x -14..14, y .4..36, walls to 9.6 then the ceiling curves in to 13 ----
floor(-14, 14, .4, 36, 0, 'carpet', (4, 4)); B = 6.0
for s in (-1, 1):
    wall('x', s * 14, .0, 36, 0, H, -s, 'rayswall', (B, H)); x, X = sorted((s * 12, s * 14)); wall('y', .4, x, X, 0, H, 1, 'jade', (1, 1))
    for i in range(6): lamp(s * 14, 3 + i * B, 1.95, -s); lamp(s * 14, 3 + i * B, 6.9, -s)
    a, b = sorted((s * 14, s * 12.9)); box((a, .4, H - .10), (b, 36, H + .14), 'cream', big=True, hard=True); box((a, .4, H - .16), (b, 36, H - .10), 'brass'); g = sorted((s * 13.7, s * 13.2)); box((g[0], .6, H + .15), (g[1], 35.8, H + .20), 'light', glow=14)  # hidden lights
    P = [(14, H)] + [(14 - 5.2 * (1 - cos(t)), H + 3.4 * sin(t)) for t in np.linspace(.15, pi / 2, 7)] + [(0, 13.0)]; L = [0]; [L.append(L[-1] + np.hypot(q[0] - p[0], q[1] - p[1])) for p, q in zip(P, P[1:])]
    for (p, q), (l, m) in zip(zip(P, P[1:]), zip(L, L[1:])):
        V = [(s * p[0], 0, p[1]), (s * p[0], 36, p[1]), (s * q[0], 36, q[1]), (s * q[0], 0, q[1])]; U = [(0, l / L[-1]), (3, l / L[-1]), (3, m / L[-1]), (0, m / L[-1])]; quad(V if s < 0 else V[::-1], U if s < 0 else U[::-1], 'ceiling')
    for y in (15, 27):  # boxes on the walls
        x, X = sorted((s * 14, s * 11.4)); floor(x, X, y - 2, y + 2, 4.9, 'carpet', (3, 3), under=('lobbyceiling', (2.6, 2))); box((x, y - 2.08, 4.46), (X, y - 2, 5.3), 'jade', big=True, hard=True); box((x, y + 2, 4.46), (X, y + 2.08, 5.3), 'jade', big=True, hard=True); f = sorted((s * 11.4, s * 11.3)); box((f[0], y - 2.08, 4.46), (f[1], y + 2.08, 5.5), 'jade', big=True, hard=True); [box((f[0] - .03, y - 2.1, z), (f[1] + .03, y + 2.1, z + .07), 'brass') for z in (4.46, 4.7, 5.24, 5.46)]; picture((s * 11.35, y, 4.97), 1.0, .46, 'x', -s, 'signs', SIGN(0), frame='brass'); [seat(s * 12.8, y + q, 4.9) for q in (-1.0, 0, 1.0)]; solid((min(s * 12.4, s * 13.2), y - 1.4, 5.2), (max(s * 12.4, s * 13.2), y + 1.3, 5.6))
        for q in np.arange(3): box((min(s * 14, s * (12.4 + q * .4)), y - 1.2 + q * .35, 4.46 - (q + 1) * .32), (max(s * 14, s * (12.4 + q * .4)), y + 1.2 - q * .35, 4.46 - q * .32), ['brass', 'cream', 'rust'][q])
wall('y', .4, -14, 14, H, 13.4, 1, 'cream', (1, 1)); turned_ = lambda a, r, z=10.3: (cos(a) * r, .46, z + sin(a) * r * .62)
for i in range(21): t0, t1 = pi * (.03 + .94 * i / 21), pi * (.03 + .94 * (i + 1) / 21); quad([turned_(t0, 1.0), turned_(t1, 1.0), turned_(t1, 9.6 if i % 2 else 8.2, 9.9), turned_(t0, 9.6 if i % 2 else 8.2, 9.9)], [PLAIN[['jade', 'amber', 'rust', 'ivory'][i % 4]]] * 4, 'plain')
box((-1.25, .4, 9.72), (1.25, .56, 11.2), 'black'); [box((a - .4, .5, 10.0), (a + .4, .60, 10.6), 'light', glow=g) for a, g in ((-.6, 2), (.6, 12))]; [box((-1.3, .4, z), (1.3, .64, z + .08), 'brass') for z in (9.70, 10.78, 11.18)]; turned((0, .62, 11.0), [(.01, -.01), (.01, .01)], 'brass', 4)
solid((-14, 0, 13.0), (14, 36, 13.4)); rng = np.random.default_rng(3)
for r in range(4): turned((0, 6 + r * 8, 12.55), [(1.9, .42), (1.9, .30), (1.5, .30), (1.5, .18), (1.05, .18), (1.05, .04), (.5, .04), (.5, -.1), (0, -.1)][::-1], 'cream', 24); turned((0, 6 + r * 8, 12.55), [(1.06, .17), (1.48, .17)], 'light', 24, glow=5); turned((0, 6 + r * 8, 12.55), [(0, -.12), (.5, -.11)], 'amber', 24, glow=8)
for r in range(14): y = 13 + r * 1.38; y > 31.2 or [rows(x, n, y, 0) for x, n in ((-11.5, 10), (-2.76, 9), (5.3, 10))]
for i, y in enumerate((14, 18, 22, 26, 30)): [box((x - .16, y - .16, 0), (x + .16, y + .16, .03), 'brass') for x in (-4.1, 4.1)]
floor(-14, 14, .4, 10.6, 4.8, 'carpet', (4, 4), under=('lobbyceiling', (3.5, 3.4)))  # balcony
for k in range(4): a, b, z = 1.4 + k * 1.9, 3.3 + k * 1.9, 4.8 + (3 - k) * .42; z > 4.81 and [(quad([(x, a if k else .4, z), (X, a if k else .4, z), (X, b, z), (x, b, z)], [(x / 4, a / 4), (X / 4, a / 4), (X / 4, b / 4), (x / 4, b / 4)], 'carpet'), quad([(X, b, z - .42), (x, b, z - .42), (x, b, z), (X, b, z)], [PLAIN['brass']] * 4, 'plain'), solid((x, a if k else .4, 4.8), (X, b, z)), quad([(e, a if k else .4, 4.8), (e, b, 4.8), (e, b, z), (e, a if k else .4, z)][::1 if e > 0 else -1], [PLAIN['jade']] * 4, 'plain')) for x, X, e in ((-14, -7.4, -7.4), (7.4, 14, 7.4), (-3.8, 3.8, 3.8), (-3.8, 3.8, -3.8))[:3]]; [rows(x, n, (a + b) / 2 + .2, z) for x, n in ((-13.4, 8), (-3.2, 10), (8.2, 8))]
box((-14, 10.6, 4.3), (14, 10.78, 5.72), 'jade', big=True, hard=True); [box((-14, 10.78, z), (14, 10.83, z + d), 'brass') for z, d in ((4.3, .1), (4.55, .05), (5.35, .05), (5.62, .12))]; [turned((x, 10.9, 4.98), [(.30, -.03), (.30, .03)], 'brass', 12) for x in np.arange(-12, 13, 3)]; [quad([(x + .6 + .0, 10.80, 4.66), (x - .6, 10.80, 4.66), (x, 10.80, 5.34), (x, 10.80, 5.34)], [PLAIN['amber']] * 4, 'plain', False, 1.2) for x in np.arange(-10.5, 11, 3)]
for x in (-9.5, -3.4, 3.4, 9.5): turned((x, 9.4, 0), [(.5, 0), (.5, .3), (.34, .4), (.30, 3.7), (.52, 4.0), (.52, 4.4)], 'jade', 16, hard=.34); turned((x, 9.4, 0), [(.36, 3.3), (.36, 3.42)], 'brass', 16); turned((x, 9.4, 0), [(.40, 3.55), (.50, 3.75)], 'light', 16, glow=5)
for x in (-7, 0, 7): turned((x, 4.4, 4.16), [(0, 0), (.55, 0), (.55, .1), (.9, .1), (.9, .2)], 'light', 20, glow=5)
for i, x in enumerate((-10.4, -1.6, 1.6, 10.4)): l, c = POST([1, 4, 6, 7][i]); picture((x, .4, 2.1), 2.0, 2.0, 'y', 1, l, c)
# ---- Proscenium, stage and backstage: y 36..46 ----
wall('y', 36, -14, 14, 0, 13.4, -1, 'cream', (1, 1), [(-10, 10, 1.1, 9.4)], thick=.7, back=('plaster', (9, 9)))
for k, (m, w) in enumerate((('brass', .22), ('jade', .5), ('brass', .12), ('rust', .5), ('brass', .22))):
    o = 10 + sum((.22, .5, .12, .5, .22)[:k]); z = 9.4 + o - 10; [box((min(s * o, s * (o + w)), 35.72 - k * .07, 1.1), (max(s * o, s * (o + w)), 36, z + w), m, big=True) for s in (-1, 1)]; box((-o, 35.72 - k * .07, z), (o, 36, z + w), m, big=True)
rays_ = [(-1) ** i for i in range(15)]
for i in range(15): t0, t1 = pi * (.06 + .88 * i / 15), pi * (.06 + .88 * (i + .55) / 15); quad([(cos(t0) * 1.2, 35.66, 11.0 + sin(t0) * .25), (cos(t0) * 8, 35.66, 11.0 + sin(t0) * 1.9), (cos(t1) * 8, 35.66, 11.0 + sin(t1) * 1.9), (cos(t1) * 1.2, 35.66, 11.0 + sin(t1) * .25)], [PLAIN['jade' if i % 2 else 'rust']] * 4, 'plain')
for s in (-1, 1):  # comedy and tragedy, our own two monkeys' faces
    c = (s * 12.6, 35.9, 5.6); turned_ = [(cos(t), sin(t)) for t in np.linspace(0, 2 * pi, 21)]
    for (a, b), (A_, B_) in zip(turned_, turned_[1:]): quad([(c[0] + a * .85, 35.80, c[2] + b * 1.1), (c[0] + A_ * .85, 35.80, c[2] + B_ * 1.1), (c[0] + A_ * .5, 35.45, c[2] + B_ * .7), (c[0] + a * .5, 35.45, c[2] + b * .7)], [PLAIN['ivory']] * 4, 'plain', False); quad([(c[0] + a * .5, 35.45, c[2] + b * .7), (c[0] + A_ * .5, 35.45, c[2] + B_ * .7), (c[0], 35.36, c[2]), (c[0], 35.36, c[2])], [PLAIN['ivory']] * 4, 'plain', False)
    for e in (-.27, .27): box((c[0] + e - .15, 35.28, c[2] + .14), (c[0] + e + .15, 35.44, c[2] + .30), 'black')
    for i in range(7): q = (i - 3) / 3; z = c[2] - .42 + s * .20 * q * q - s * .08; box((c[0] + q * .40 - .075, 35.28, z - .07), (c[0] + q * .40 + .075, 35.46, z + .07), 'black')
box((-14, 34.9, 0), (14, 35.3, .02), 'brass'); floor(-14, 14, 35.2, 46, 1.1, 'parquet', (4, 4), thick=1.1); quad([(-14, 35.2, 0), (14, 35.2, 0), (14, 35.2, 1.1), (-14, 35.2, 1.1)], [(0, .02), (7, .02), (7, .14), (0, .14)], 'rayswall'); [box((x - .22, 35.16, 1.1), (x + .22, 35.44, 1.24), 'brass') for x in np.arange(-9, 9.1, 1.5)]; [box((x - .16, 35.3, 1.24), (x + .16, 35.40, 1.30), 'amber', glow=14) for x in np.arange(-9, 9.1, 1.5)]
for s in (-1, 1): [box((min(s * (11.2 + q * 0), s * 13.6), 34.0 + q * .4, 0), (max(s * 11.2, s * 13.6), 35.2, .275 * (q + 1)), 'wood', big=True, hard=True) for q in range(3)]
for s in (-1, 1): a, b = sorted((s * 10.2, s * 7.6)); n = 14; xs = np.linspace(a, b, n); ys = 36.9 + .16 * np.sin(np.arange(n) * pi * .9); [quad([(x, y, 1.12), (X, Y, 1.12), (X, Y, 9.6), (x, y, 9.6)], [(i / 7, 0), ((i + 1) / 7, 0), ((i + 1) / 7, 1), (i / 7, 1)], 'curtain') or quad([(X, Y, 1.12), (x, y, 1.12), (x, y, 9.6), (X, Y, 9.6)], [((i + 1) / 7, 0), (i / 7, 0), (i / 7, 1), ((i + 1) / 7, 1)], 'curtain') for i, (x, X, y, Y) in enumerate(zip(xs, xs[1:], ys, ys[1:]))]
quad([(-10.2, 36.75, 7.9), (10.2, 36.75, 7.9), (10.2, 36.75, 9.6), (-10.2, 36.75, 9.6)], [(0, 0), (4, 0), (4, .5), (0, .5)], 'curtain')
quad([(-7, 39.0, 1.9), (7, 39.0, 1.9), (7, 39.0, 8.9), (-7, 39.0, 8.9)], [(0, 0), (1, 0), (1, 1), (0, 1)], 'leader', True, 3.2); solid((-7.3, 39.0, 1.6), (7.3, 39.2, 9.2)); quad([(7.2, 39.2, 1.7), (-7.2, 39.2, 1.7), (-7.2, 39.2, 9.1), (7.2, 39.2, 9.1)], [PLAIN['paper']] * 4, 'plain'); [box((a, 38.9, b), (c, 39.25, d), 'black') for a, b, c, d in ((-7.3, 1.6, -7, 9.2), (7, 1.6, 7.3, 9.2), (-7, 8.9, 7, 9.2), (-7, 1.6, 7, 1.9))]; [box((s * 6 - .1, 39.25, 1.1), (s * 6 + .1, 39.45, 9), 'wood', hard=True) for s in (-1, 1)]
[box((x - .07, 39.2, 1.3), (x + .07, 39.32, 9.1), 'wood') for x in (-3.5, 0, 3.5)]; [box((-7.2, 39.2, z - .07), (7.2, 39.3, z + .07), 'wood') for z in (3.2, 7.4)]; picture((-1.75, 39.24, 5.3), 2.6, 2.6, 'y', 1, 'posters', POST(1)[1], 'wood'); picture((5.2, 39.24, 5.2), 2.9, .5, 'y', 1, 'signs', SIGN(1)); picture((1.75, 39.24, 5.3), 2.6, 2.6, 'y', 1, *POST(6), 'wood')  # its back
for i, x in enumerate(np.arange(-6.4, 6.5, 1.6)): turned((x, 39.42, 8.9 - .28 * sin((i + .5) * 1.3) ** 2), [(0, -.12), (.09, -.04), (.07, .06), (.03, .10)], ['amber', 'rust', 'jade', 'light'][i % 4], 8, glow=7)
for s in (-1, 1): wall('x', s * 14, 36.7, 46, 1.1, 13, -s, 'plaster', (9, 9)); lamp(s * 14, 41.5, 4.2, -s)
wall('y', 46, -14, 14, 1.1, 13, -1, 'plaster', (9, 9)); quad([(-14, 46, 13), (14, 46, 13), (14, 36, 13), (-14, 36, 13)], [PLAIN['deep']] * 4, 'plain'); solid((-14, 36, 13), (14, 46, 13.4))
for y in (40.6, 42.4, 44.2): box((-13.8, y - .07, 9.2), (13.8, y + .07, 9.34), 'chrome'); [box((x - .02, y - .02, 9.3), (x + .02, y + .02, 13), 'paper') for x in np.arange(-13, 14, 3.2)]; [(turned((x, y, 8.6), [(.20, 0), (.24, .36), (.10, .56), (0, .57)], 'black', 10), turned((x, y, 8.6), [(0, .02), (.19, .01)], 'amber' if i % 2 else 'light', 10, glow=16)) for i, x in enumerate(np.arange(-11, 12, 5.5))]
quad([(-9, 43.4, 1.12), (0, 43.4, 1.12), (0, 43.4, 7.4), (-9, 43.4, 7.4)], [(0, .1), (1, .1), (1, .85), (0, .85)], 'mural'); quad([(0, 43.42, 1.12), (-9, 43.42, 1.12), (-9, 43.42, 7.4), (0, 43.42, 7.4)], [PLAIN['paper']] * 4, 'plain'); solid((-9, 43.38, 1.1), (0, 43.46, 7.4))  # a painted backdrop
for x, y, z, s_, m in ((4, 41.2, 1.1, 1.1, 'wood'), (5.3, 41.5, 1.1, .8, 'rust'), (4.4, 41.3, 2.2, .7, 'leather'), (11.6, 44, 1.1, 1.3, 'wood'), (11.4, 42.5, 1.1, .9, 'jade'), (-12, 40.4, 1.1, 1.0, 'leather'), (-12.2, 44.4, 1.1, 1.4, 'wood')): h = s_ / 2; box((x - h, y - h, z), (x + h, y + h, z + s_), m, hard=True); [box((x + a * h - .05, y - h - .02, z), (x + a * h + .05, y + h + .02, z + s_ + .02), 'brass') for a in (-.8, .8)]; [box((x - h - .015, y - h - .015, z + q * s_ - .04), (x + h + .015, y + h + .015, z + q * s_ + .04), 'brass') for q in (.12, .72)]
box((7.2, 45.4, 1.1), (10.4, 45.95, 1.95), 'wood', hard=True); picture((8.8, 46, 3.2), 2.8, 1.8, 'y', -1, 'plain', (.5, .52, .5, .52), 'wood'); [turned((8.8 + cos(t) * 1.65, 45.82, 3.2 + sin(t) * 1.1), [(.09, -.09), (.13, 0), (.09, .09), (0, .12)], 'light', 8, glow=8) for t in np.linspace(0, 2 * pi, 15)[:-1]]; picture((3, 46, 4), 4.4, .56, 'y', -1, 'signs', SIGN(7)); picture((12, 36.7, 3.4), 1.6, 1.6, 'y', 1, *POST(2))
for x in np.arange(-13, -9, .8): box((x - .03, 45.7, 1.1), (x + .03, 45.76, 12.8), 'paper'); turned((x, 45.7, 1.6), [(.1, 0), (.16, .2), (.16, .6), (.06, .8)], 'leather', 8)
print('pieces', len(WALLS), len(THINGS), 'triangles', 2 * (len(WALLS) + len(THINGS)), 'solids', len(SOLID))
# ---- Into Blender ----
def mesh(name, S):
    P = np.array([q[0] for q in S]).reshape(-1, 3); m = bpy.data.meshes.new(name); m.from_pydata(P.tolist(), [], np.arange(len(P)).reshape(-1, 4).tolist()); m.uv_layers.new(name='art').data.foreach_set('uv', np.array([q[1] for q in S]).ravel()); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o)
    keys = sorted({(q[2], q[3]) for q in S}); idx = {k: i for i, k in enumerate(keys)}
    for lay, glow in keys:
        t = bpy.data.materials.new('m'); t.use_nodes = True; N = t.node_tree; b = N.nodes['Principled BSDF']; i = N.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(f'{OUT}/{NAMES[lay]}.png', check_existing=True); N.links.new(i.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .55; b.inputs['Specular IOR Level'].default_value = .3
        if glow: N.links.new(i.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = glow
        m.materials.append(t)
    m.polygons.foreach_set('material_index', [idx[(q[2], q[3])] for q in S]); m.update(); return o
[bpy.data.objects.remove(o) for o in list(bpy.data.objects)]
wl, th = mesh('Walls', WALLS), mesh('Things', THINGS); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in pr.devices]; sc.cycles.device = 'GPU'; sc.cycles.samples = SPP; sc.cycles.max_bounces = 6; sc.cycles.diffuse_bounces = 5; sc.cycles.sample_clamp_indirect = 6
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 0
def area(at, size, power, col, turn=(0, 0, 0)): l = bpy.data.lights.new('l', 'AREA'); l.shape = 'RECTANGLE'; l.size, l.size_y = size; l.energy = power; l.color = col; o = bpy.data.objects.new('l', l); o.location = at; o.rotation_euler = turn; bpy.context.collection.objects.link(o)
area((0, -8, 7.2), (5, 5), 900, (1, .88, .72)); area((0, 20, 12.3), (12, 20), 1500, (1, .88, .72)); area((0, 38.8, 5.4), (13, 6.5), 500, (.86, .92, 1), (pi / 2, 0, pi)); area((0, 42.5, 8.4), (18, 5), 420, (1, .82, .62)); area((0, 5, 4.2), (20, 6), 260, (1, .86, .68)); area((0, -15.8, 2), (11, 3), 160, (.4, .62, .9), (pi / 2, 0, 0)); area((0, 5, 9.5), (20, 6), 220, (1, .87, .70))
if MODE == 'look':
    sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 960, 600; sc.view_settings.view_transform = 'AgX'; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens_unit = 'FOV'; import mathutils
    for i, (a, b) in enumerate((((0, -14.5, 1.2), (0, 0, 4.0)), ((-3, -2.5, 6.2), (2, -14, 2.5)), ((-4.1, 11, 1.0), (1, 36, 5.6)), ((0, 33.5, 2.2), (0, 2, 5.8)), ((2, 9.6, 6.4), (-3, 36, 6)), ((12, 37.8, 2.4), (-6, 46, 4)))): cam.data.angle = 1.45; cam.location = a; cam.rotation_euler = (mathutils.Vector(b) - mathutils.Vector(a)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{OUT}/look{i}.png'; bpy.ops.render.render(write_still=True)
else: exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'bake.py')).read())
