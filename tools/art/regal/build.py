# The Regal, built and lit: blender -b --python tools/art/regal/build.py -- <folder> [look|bake] [samples]
# One list of flat pieces makes the walls you see, the solids you hit and the light baked on them. Metres; y goes from the street to the stage.
import bpy, sys, os, json, numpy as np
from math import pi, sin, cos, sqrt
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; MODE = A[1]; SPP = int(A[2]) if len(A) > 2 else 128
NAMES = 'medallion terrace carpet parquet rayswall lobbywall ceiling lobbyceiling mural posters posters2 signs curtain plain plaster leader'.split(); LAY = {n: i for i, n in enumerate(NAMES)}
HERE = os.path.dirname(os.path.abspath(__file__)); run = lambda f: exec(open(os.path.join(HERE, f), encoding='utf8').read(), globals()); run('kit.py')
# ---- Lobby: x -12..12, y -16..0, 9.6 high ----
H = 9.6; [floor(*q, 0, 'terrace', (4, 4)) for q in ((-12, 12, -16, -12), (-12, -4, -12, -4), (4, 12, -12, -4), (-12, 12, -4, 0))]; solid((-4, -12, -.4), (4, -4, 0)); quad([(-4, -12, 0), (4, -12, 0), (4, -4, 0), (-4, -4, 0)], [(0, 0), (1, 0), (1, 1), (0, 1)], 'medallion')
for x in (-12, 12): wall('x', x, -16, 0, 0, H, -np.sign(x), 'lobbywall', (4.8, 4.8))
wall('y', -16, -12, 12, 0, H, 1, 'lobbywall', (4.8, 4.8)); doors = [(s * 5.6 - 1.6, s * 5.6 + 1.6, z, z + 3.1) for s in (-1, 1) for z in (0, 4.8)]
wall('y', 0, -12, 12, 0, H, -1, 'lobbywall', (4.8, 4.8), doors, back=('rayswall', (4.8, 9.6)))
quad([(-12, 0, H), (12, 0, H), (12, -16, H), (-12, -16, H)], [(-3, 0), (3, 0), (3, -4), (-3, -4)], 'lobbyceiling'); solid((-12, -16, H), (12, 0, H + .4))
for i in (-1, 1): box((i * 4 - .16, -16, H - .34), (i * 4 + .16, 0, H), 'cream', big=True); box((i * 4 - .19, -16, H - .40), (i * 4 + .19, 0, H - .34), 'brass')
for y in (-12, -4): box((-12, y - .16, H - .30), (12, y + .16, H), 'cream', big=True)
for x, X, y, Y in ((-12, 12, -16, -15.72), (-12, 12, -.28, 0), (-12, -11.72, -16, 0), (11.72, 12, -16, 0)): box((x, y, H - .62), (X, Y, H - .34), 'brass'); box((x, y, H - .34), (X, Y, H - .30), 'light', glow=5)
floor(-12, 12, -4.6, 0, 4.8, 'carpet', (3, 3), under=('lobbyceiling', (4, 4.6))); box((-9, -4.75, 4.36), (9, -4.6, 4.86), 'cream', big=True); box((-9, -4.79, 4.36), (9, -4.75, 4.42), 'brass'); rail((-9, -4.6), (9, -4.6), 4.8)
for s in (-1, 1):
    x, X = sorted((s * 9, s * 12)); stairs(x, X, -13.4, -4.6, 0, 4.8); n = 12
    for i in range(n): t = (i + .5) / n; y = -13.4 + 8.8 * t; z = 4.8 * t; box((s * 9 - .05, y - .38, z + .62), (s * 9 + .05, y + .40, z + .72 + .1), 'brass'); box((s * 9 - .03, y - .03, z), (s * 9 + .03, y + .03, z + .7), 'jade'); solid((s * 9 - .06, y - .42, z), (s * 9 + .06, y + .42, z + .8))
    box((s * 9 - .22, -13.8, 0), (s * 9 + .22, -13.36, 1.25), 'jade', hard=True); turned((s * 9, -13.58, 1.25), [(0.06, 0), (.30, .16), (.34, .34), (.22, .56), (0, .64)], 'light', 12, glow=8)
    for i, y in enumerate((-9.6,)): l, c = POST(1 if s < 0 else 6); z = 1.9 + 4.8 * (y + 13.4) / 8.8 + .9; picture((s * 12, y, z), 1.9, 1.9, 'x', -s, l, c); [lamp(s * 12, y + q, z + .2 + q * .48, -s) for q in (-3, 3)]
    turned((s * 4.0, -4.3, 0), [(.42, 0), (.42, .25), (.30, .32), (.27, 4.0), (.44, 4.2), (.44, 4.36)], 'marble', 14, hard=.3); turned((s * 4.0, -4.3, 0), [(.33, 3.4), (.33, 3.5)], 'brass', 14)
    picture((s * 5.6, 0, 3.55), 3.0, .5, 'y', -1, 'signs', SIGN(4), glow=.5); picture((s * 5.6, 0, 8.3), 3.0, .5, 'y', -1, 'signs', SIGN(5), glow=.7); lamp(s * 2.6, 0, 2.2, -1, 'y'); lamp(s * 8.4, 0, 6.8, -1, 'y')
picture((0, 0, 7.1), 4.2, 4.2, 'y', -1, 'mural')
for i in range(4):  # street doors: rain blue glass
    x = -4.5 + i * 3; quad([(x + 1.25, -15.94, .1), (x - 1.25, -15.94, .1), (x - 1.25, -15.94, 3.2), (x + 1.25, -15.94, 3.2)], [PLAIN['deep']] * 4, 'plain', True, 3.0)
    for a in (-1.25, 0, 1.25): box((x + a - .06, -16, 0), (x + a + .06, -15.86, 3.3), 'brass')
    for z in (0, 1.1, 2.4, 3.2): box((x - 1.25, -16, z), (x + 1.25, -15.88, z + .1), 'brass')
picture((0, -16, 6.6), 6.4, 1.9, 'y', 1, 'signs', SIGN(0), glow=1.6)
for s in (-1, 1): lamp(s * 6.7, -16, 5.6, 1, 'y')
box((-8.2, -12.6, 0), (-6.6, -7.0, 1.05), 'jade', hard=True); box((-8.3, -12.7, 1.05), (-6.5, -6.9, 1.14), 'marble'); box((-8.2, -12.6, 2.7), (-6.6, -7.0, 3.3), 'cream', hard=True); picture((-6.6, -9.8, 3.0), 5.2, .5, 'x', 1, 'signs', SIGN(3), glow=1.0)  # soda counter
for y in (-12.5, -7.1): box((-8.15, y - .05, 1.1), (-8.05, y + .05, 2.7), 'brass'); box((-6.75, y - .05, 1.1), (-6.65, y + .05, 2.7), 'brass')
for i, y in enumerate(np.arange(-11.9, -7.4, 1.5)): turned((-7.8, y, 1.14), [(.09, 0), (.10, .22), (.04, .30), (.04, .38), (0, .39)], ['amber', 'jade'][i % 2], 9); turned((-6.95, y + .2, 1.14), [(.05, 0), (.07, .16)], 'chrome', 7)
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
[floor(*q, 0, 'carpet', (4, 4)) for q in ((-14, 14, .4, 30), (-14, -10, 30, 36), (10, 14, 30, 36))]; B = 6.0
for s in (-1, 1):
    wall('x', s * 14, .0, 36, 0, H, -s, 'rayswall', (B, H)); x, X = sorted((s * 12, s * 14)); wall('y', .4, x, X, 0, H, 1, 'jade', (1, 1))
    for i in range(6): lamp(s * 14, 3 + i * B, 1.95, -s)
    a, b = sorted((s * 14, s * 12.9)); box((a, .4, H - .10), (b, 36, H + .14), 'cream', big=True, hard=True); box((a, .4, H - .16), (b, 36, H - .10), 'brass'); g = sorted((s * 13.7, s * 13.2)); box((g[0], .6, H + .15), (g[1], 35.8, H + .20), 'light', glow=14)  # hidden lights
    P = [(14, H)] + [(14 - 5.2 * (1 - cos(t)), H + 3.4 * sin(t)) for t in np.linspace(.15, pi / 2, 7)] + [(0, 13.0)]; L = [0]; [L.append(L[-1] + np.hypot(q[0] - p[0], q[1] - p[1])) for p, q in zip(P, P[1:])]
    for (p, q), (l, m) in zip(zip(P, P[1:]), zip(L, L[1:])):
        V = [(s * p[0], 0, p[1]), (s * p[0], 36, p[1]), (s * q[0], 36, q[1]), (s * q[0], 0, q[1])]; U = [(0, l / L[-1]), (3, l / L[-1]), (3, m / L[-1]), (0, m / L[-1])]; quad(V if s < 0 else V[::-1], U if s < 0 else U[::-1], 'ceiling')
    for y in (15, 27):  # boxes on the walls
        x, X = sorted((s * 14, s * 11.4)); floor(x, X, y - 2, y + 2, 4.9, 'carpet', (3, 3), under=('lobbyceiling', (2.6, 2))); box((x, y - 2.08, 4.46), (X, y - 2, 5.3), 'jade', big=True, hard=True); box((x, y + 2, 4.46), (X, y + 2.08, 5.3), 'jade', big=True, hard=True); f = sorted((s * 11.4, s * 11.3)); box((f[0], y - 2.08, 4.46), (f[1], y + 2.08, 5.5), 'jade', big=True, hard=True); [box((f[0] - .03, y - 2.1, z), (f[1] + .03, y + 2.1, z + .07), 'brass') for z in (4.46, 5.46)]; [seat(s * 12.8, y + q, 4.9) for q in (-1.0, 0, 1.0)]; solid((min(s * 12.4, s * 13.2), y - 1.4, 5.2), (max(s * 12.4, s * 13.2), y + 1.3, 5.6))
        for q in np.arange(3): box((min(s * 14, s * (12.4 + q * .4)), y - 1.2 + q * .35, 4.46 - (q + 1) * .32), (max(s * 14, s * (12.4 + q * .4)), y + 1.2 - q * .35, 4.46 - q * .32), 'cream')
wall('y', .4, -14, 14, H, 13.4, 1, 'cream', (1, 1))
box((-1.25, .4, 9.72), (1.25, .56, 11.2), 'black'); [box((a - .4, .5, 10.0), (a + .4, .60, 10.6), 'light', glow=g) for a, g in ((-.6, 2), (.6, 12))]; [box((-1.3, .4, z), (1.3, .64, z + .08), 'brass') for z in (9.70, 10.78, 11.18)]; turned((0, .62, 11.0), [(.01, -.01), (.01, .01)], 'brass', 4)
solid((-14, 0, 13.0), (14, 36, 13.4)); [solid((min(s * x, s * 14.4), 0, z), (max(s * x, s * 14.4), 36, 13.4)) for s in (-1, 1) for x, z in ((14, H), (13, 11.6), (11.5, 12.5))]; rng = np.random.default_rng(3)
for r in range(4): turned((0, 6 + r * 8, 12.55), [(1.9, .42), (1.9, .30), (1.5, .30), (1.5, .18), (1.05, .18), (1.05, .04), (.5, .04), (.5, -.1), (0, -.1)][::-1], 'cream', 24); turned((0, 6 + r * 8, 12.55), [(1.06, .17), (1.48, .17)], 'light', 24, glow=5); turned((0, 6 + r * 8, 12.55), [(0, -.12), (.5, -.11)], 'amber', 24, glow=8)
for r in range(14): y = 13 + r * 1.38; y > 28.4 or [rows(x, n, y, 0) for x, n in ((-11.5, 10), (-2.76, 9), (5.3, 10))]
floor(-14, 14, .4, 10.6, 4.8, 'carpet', (4, 4), under=('lobbyceiling', (3.5, 3.4)))  # balcony
for k in range(4): a, b, z = 1.4 + k * 1.9, 3.3 + k * 1.9, 4.8 + (3 - k) * .42; z > 4.81 and [(quad([(x, a if k else .4, z), (X, a if k else .4, z), (X, b, z), (x, b, z)], [(x / 4, a / 4), (X / 4, a / 4), (X / 4, b / 4), (x / 4, b / 4)], 'carpet'), quad([(X, b, z - .42), (x, b, z - .42), (x, b, z), (X, b, z)], [PLAIN['brass']] * 4, 'plain'), solid((x, a if k else .4, 4.8), (X, b, z)), [quad([(e, a if k else .4, 4.8), (e, b, 4.8), (e, b, z), (e, a if k else .4, z)][::way], [PLAIN['jade']] * 4, 'plain') for e, way in ends]) for x, X, ends in ((-14, -7.4, ((-7.4, 1),)), (7.4, 14, ((7.4, -1),)), (-3.8, 3.8, ((3.8, 1), (-3.8, -1))))]; [rows(x, n, (a + b) / 2 + .2, z) for x, n in ((-13.4, 8), (-3.2, 10), (8.2, 8))]
box((-14, 10.6, 4.3), (14, 10.78, 5.72), 'cream', big=True, hard=True); [box((-14, 10.78, z), (14, 10.82, z + .08), 'brass') for z in (4.3, 5.64)]
for x in (-9.5, -3.4, 3.4, 9.5): turned((x, 9.4, 0), [(.5, 0), (.5, .3), (.34, .4), (.30, 3.7), (.52, 4.0), (.52, 4.4)], 'cream', 24, hard=.34); turned((x, 9.4, 0), [(.36, 3.3), (.36, 3.42)], 'brass', 16); turned((x, 9.4, 0), [(.40, 3.55), (.50, 3.75)], 'light', 16, glow=5)
for x in (-7, 0, 7): turned((x, 4.4, 4.16), [(0, 0), (.55, 0), (.55, .1), (.9, .1), (.9, .2)], 'light', 20, glow=5)
for i, x in enumerate((-1.6, 1.6)): l, c = POST([1, 6][i]); picture((x, .4, 2.1), 2.0, 2.0, 'y', 1, l, c)
# The orchestra pit, full of monsoon water: its surface is put in by HunterMaps, .55 down. One can stand on its floor.
box((-10, 30, -2.2), (10, 35.2, -2.1), 'deep', big=True, skip='dsnwe'); solid((-10, 30, -2.2), (10, 35.2, -1.25)); solid((-10.4, 29.7, -2.2), (-10, 35.2, -.4)); solid((10, 29.7, -2.2), (10.4, 35.2, -.4)); solid((-10, 29.6, -2.2), (10, 30, -.4))
for a, b in (((-10, 30), (-10, 35.2)), ((10, 35.2), (10, 30)), ((10, 30), (-10, 30)), ((-10, 35.2), (10, 35.2))): quad([(*a, -2.1), (*b, -2.1), (*b, 0), (*a, 0)], [PLAIN['jade']] * 4, 'plain')
solid((-10, 35.2, -2.2), (10, 35.6, 0))
for a, b in (((-10.12, 29.88, 0), (10.12, 30.02, .05)), ((-10.12, 30, 0), (-9.98, 35.2, .05)), ((9.98, 30, 0), (10.12, 35.2, .05))): box(a, b, 'brass')
rail((-10, 29.9), (-3, 29.9), 0, .6); rail((3, 29.9), (10, 29.9), 0, .6)
for x, y in ((-7.2, 32.4), (-4.1, 33.6), (3.4, 33.4), (6.9, 32.2)): turned((x, y, -2.1), [(.03, 0), (.03, 2.35)], 'brass', 6); box((x - .28, y - .05, .18), (x + .28, y + .03, .56), 'brass'); box((x - .22, y - .07, .24), (x + .22, y - .05, .50), 'paper')  # the band's stands
# ---- Proscenium, stage and backstage: y 36..46 ----
wall('y', 36, -14, 14, 0, 13.4, -1, 'cream', (1, 1), [(-10, 10, 1.1, 9.4)], thick=.7, back=('plaster', (12, 12)))
for k, (m, w) in enumerate((('brass', .14), ('cream', .9), ('brass', .14))):
    o = 10 + sum((.14, .9, .14)[:k]); z = 9.4 + o - 10; [box((min(s * o, s * (o + w)), 35.72 - k * .07, 1.1), (max(s * o, s * (o + w)), 36, z + w), m, big=True) for s in (-1, 1)]; box((-o, 35.72 - k * .07, z), (o, 36, z + w), m, big=True)
box((-14, 34.9, 0), (14, 35.3, .02), 'brass'); floor(-14, 14, 35.2, 46, 1.1, 'parquet', (4, 4), thick=1.1); quad([(-14, 35.2, 0), (14, 35.2, 0), (14, 35.2, 1.1), (-14, 35.2, 1.1)], [PLAIN['jade']] * 4, 'plain'); [box((x - .22, 35.16, 1.1), (x + .22, 35.44, 1.24), 'brass') for x in np.arange(-9, 9.1, 1.5)]; [box((x - .16, 35.3, 1.24), (x + .16, 35.40, 1.30), 'amber', glow=14) for x in np.arange(-9, 9.1, 1.5)]
for s in (-1, 1): [box((min(s * (11.2 + q * 0), s * 13.6), 34.0 + q * .4, 0), (max(s * 11.2, s * 13.6), 35.2, .275 * (q + 1)), 'wood', big=True, hard=True) for q in range(3)]
for s in (-1, 1): a, b = sorted((s * 10.2, s * 7.6)); n = 14; xs = np.linspace(a, b, n); ys = 36.9 + .16 * np.sin(np.arange(n) * pi * .9); [quad([(x, y, 1.12), (X, Y, 1.12), (X, Y, 9.6), (x, y, 9.6)], [(i / 7, 0), ((i + 1) / 7, 0), ((i + 1) / 7, 1), (i / 7, 1)], 'curtain') or quad([(X, Y, 1.12), (x, y, 1.12), (x, y, 9.6), (X, Y, 9.6)], [((i + 1) / 7, 0), (i / 7, 0), (i / 7, 1), ((i + 1) / 7, 1)], 'curtain') for i, (x, X, y, Y) in enumerate(zip(xs, xs[1:], ys, ys[1:]))]
quad([(-10.2, 36.75, 7.9), (10.2, 36.75, 7.9), (10.2, 36.75, 9.6), (-10.2, 36.75, 9.6)], [(0, 0), (4, 0), (4, .5), (0, .5)], 'curtain')
quad([(-7, 39.0, 1.9), (7, 39.0, 1.9), (7, 39.0, 8.9), (-7, 39.0, 8.9)], [(0, 0), (1, 0), (1, 1), (0, 1)], 'leader', True, 3.2); solid((-7.3, 39.0, 1.6), (7.3, 39.2, 9.2)); quad([(7.2, 39.2, 1.7), (-7.2, 39.2, 1.7), (-7.2, 39.2, 9.1), (7.2, 39.2, 9.1)], [PLAIN['paper']] * 4, 'plain'); [box((a, 38.9, b), (c, 39.25, d), 'black') for a, b, c, d in ((-7.3, 1.6, -7, 9.2), (7, 1.6, 7.3, 9.2), (-7, 8.9, 7, 9.2), (-7, 1.6, 7, 1.9))]; [box((s * 6 - .1, 39.25, 1.1), (s * 6 + .1, 39.45, 9), 'wood', hard=True) for s in (-1, 1)]
[box((x - .07, 39.2, 1.3), (x + .07, 39.32, 9.1), 'wood') for x in (-3.5, 0, 3.5)]; [box((-7.2, 39.2, z - .07), (7.2, 39.3, z + .07), 'wood') for z in (3.2, 7.4)]
for s in (-1, 1): wall('x', s * 14, 36.7, 46, 1.1, 13, -s, 'plaster', (12, 12)); lamp(s * 14, 41.5, 4.2, -s)
wall('y', 46, -14, 14, 1.1, 13, -1, 'plaster', (12, 12)); quad([(-14, 46, 13), (14, 46, 13), (14, 36, 13), (-14, 36, 13)], [PLAIN['deep']] * 4, 'plain'); solid((-14, 36, 13), (14, 46, 13.4))
for y in (40.6, 42.4, 44.2): box((-13.8, y - .07, 9.2), (13.8, y + .07, 9.34), 'chrome'); [box((x - .02, y - .02, 9.3), (x + .02, y + .02, 13), 'paper') for x in np.arange(-13, 14, 3.2)]; [(turned((x, y, 8.6), [(.20, 0), (.24, .36), (.10, .56), (0, .57)], 'black', 10), turned((x, y, 8.6), [(0, .02), (.19, .01)], 'amber' if i % 2 else 'light', 10, glow=16)) for i, x in enumerate(np.arange(-8, 9, 8))]
quad([(-9, 43.4, 1.12), (0, 43.4, 1.12), (0, 43.4, 7.4), (-9, 43.4, 7.4)], [(0, .1), (1, .1), (1, .85), (0, .85)], 'mural'); quad([(0, 43.42, 1.12), (-9, 43.42, 1.12), (-9, 43.42, 7.4), (0, 43.42, 7.4)], [PLAIN['paper']] * 4, 'plain'); solid((-9, 43.38, 1.1), (0, 43.46, 7.4))  # a painted backdrop
for x, y, z, s_, m in ((4, 41.2, 1.1, 1.1, 'wood'), (5.3, 41.5, 1.1, .8, 'rust'), (11.6, 44, 1.1, 1.3, 'wood'), (-12.2, 44.4, 1.1, 1.4, 'wood')): h = s_ / 2; box((x - h, y - h, z), (x + h, y + h, z + s_), m, hard=True); [box((x + a * h - .05, y - h - .02, z), (x + a * h + .05, y + h + .02, z + s_ + .02), 'brass') for a in (-.8, .8)]; [box((x - h - .015, y - h - .015, z + q * s_ - .04), (x + h + .015, y + h + .015, z + q * s_ + .04), 'brass') for q in (.12, .72)]
box((7.2, 45.4, 1.1), (10.4, 45.95, 1.95), 'wood', hard=True); picture((8.8, 46, 3.2), 2.8, 1.8, 'y', -1, 'plain', (.5, .52, .5, .52), 'wood'); [turned((8.8 + cos(t) * 1.65, 45.82, 3.2 + sin(t) * 1.1), [(.09, -.09), (.13, 0), (.09, .09), (0, .12)], 'light', 8, glow=8) for t in np.linspace(0, 2 * pi, 15)[:-1]]; picture((3, 46, 4), 4.4, .56, 'y', -1, 'signs', SIGN(7)); picture((12, 36.7, 3.4), 1.6, 1.6, 'y', 1, *POST(2))
for x in np.arange(-13, -11, .8): box((x - .03, 45.7, 1.1), (x + .03, 45.76, 12.8), 'paper'); turned((x, 45.7, 1.6), [(.1, 0), (.16, .2), (.16, .6), (.06, .8)], 'leather', 8)
print('pieces', len(WALLS), len(THINGS), 'triangles', 2 * (len(WALLS) + len(THINGS)), 'solids', len(SOLID))
PLACE = 'regal'; LOW = (-14.5, -16.5, -.25); DIM = (30, 64, 14); ROOM = lambda c: np.where(c[:, 1] < .2, 0, np.where(c[:, 1] < 35.4, 1, 2))
LIGHTS = [((0, -8, 7.2), (5, 5), 900, (1, .88, .72)), ((0, 20, 12.3), (12, 20), 1500, (1, .88, .72)), ((0, 38.8, 5.4), (13, 6.5), 500, (.86, .92, 1), (pi / 2, 0, pi)), ((0, 42.5, 8.4), (18, 5), 420, (1, .82, .62)), ((0, 5, 4.2), (20, 6), 260, (1, .86, .68)), ((0, -15.8, 2), (11, 3), 160, (.4, .62, .9), (pi / 2, 0, 0)), ((0, 5, 9.5), (20, 6), 220, (1, .87, .70))]
LOOKS = (((0, -14.5, 1.2), (0, 0, 4.0)), ((-3, -2.5, 6.2), (2, -14, 2.5)), ((-4.1, 11, 1.0), (1, 36, 5.6)), ((0, 33.5, 2.2), (0, 2, 5.8)), ((2, 9.6, 6.4), (-3, 36, 6)), ((12, 37.8, 2.4), (-6, 46, 4)))
run('light.py')
