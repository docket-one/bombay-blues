# The Sea View Lodge, built and lit: blender -b --python tools/art/lodge/build.py -- <folder> [look|bake] [samples]
# A stairwell three floors tall with a corridor round it, six guest rooms, a dining room, a kitchen, and a verandah over the sea.
# Metres; y goes from the road to the water. A storey is 4 m.
import bpy, sys, os, json, numpy as np
from math import pi, sin, cos, sqrt
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; MODE = A[1]; SPP = int(A[2]) if len(A) > 2 else 128
NAMES = 'wall oxide boards ceiling signs numbers quilt rug sky paintings tiles panels keys outside plain shutters'.split(); LAY = {n: i for i, n in enumerate(NAMES)}
HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../regal'); run = lambda f: exec(open(os.path.join(HERE, f), encoding='utf8').read(), globals()); run('kit.py')
S = 4.; T = (4, 4); D = 1.6; TOP = 3.1  # half a doorway, and how high it is
SIGN = lambda i: (0, 1 - (i + 1) / 8, 1, 1 - i / 8); NUMBER = lambda i: ((i % 4) / 4, 1 - (i // 4 + 1) / 4, (i % 4 + 1) / 4, 1 - (i // 4) / 4); PAINTING = lambda i: ((i % 2) / 2, 1 - (i // 2 + 1) / 2, (i % 2 + 1) / 2, 1 - (i // 2) / 2)
way = lambda c, z: (c - D, c + D, z, z + TOP)
def bulb(x, y, z, face, axis='x'):  # one round glass on a brass arm
    c = (x + face * .22, y, z) if axis == 'x' else (x, y + face * .22, z); box(*[v(*p) for p in zip(*[sorted(q) for q in zip((x, y - .03, z - .05) if axis == 'x' else (x - .03, y, z - .05), (c[0], y + .03, z + .01) if axis == 'x' else (x + .03, c[1], z + .01))])], 'brass'); turned(c, [(0, -.04), (.12, .02), (.16, .14), (.12, .27), (0, .33)], 'light', 10, glow=10)
def climb(x, X, y, Y, z, Z, back=False, n=18):  # teak steps between oxide risers; back: it rises towards the road
    f = (lambda p: (x + X - p[0], y + Y - p[1], p[2])) if back else (lambda p: p)
    for i in range(n):
        a, b = y + (Y - y) * i / n, y + (Y - y) * (i + 1) / n; h, H = z + (Z - z) * i / n, z + (Z - z) * (i + 1) / n
        quad([f(p) for p in ((x, a, H), (X, a, H), (X, b, H), (x, b, H))], [(0, i / 4), (1, i / 4), (1, i / 4 + .2), (0, i / 4 + .2)], 'boards'); quad([f(p) for p in ((x, a, h), (X, a, h), (X, a, H), (x, a, H))], [PLAIN['rust']] * 4, 'plain')
    for q, s in ((x, -1), (X, 1)): P = [(q, y, z), (q, Y, z), (q, Y, Z)]; P = P if s > 0 else P[::-1]; P = [f(p) for p in P]; quad(P + [P[-1]], [PLAIN['wood']] * 4, 'plain')
    P = [f(p) for p in ((x, Y, Z - .3), (X, Y, Z - .3), (X, y, z - .3), (x, y, z - .3))]; quad(P, [PLAIN['cream']] * 4, 'plain')
    RAMPS.append([x, X, y, Y, Z, z] if back else [x, X, y, Y, z, Z])
    for e in (x + .05, X - .05):  # a hand rail that slopes with it
        if abs(e) > 4.5: continue
        C = [[f((e + a, q, k + .64 + b)) for a, b in ((-.05, 0), (.05, 0), (.05, .1), (-.05, .1))] for q, k in ((y, z), (Y, Z))]; [quad([C[0][i], C[0][j], C[1][j], C[1][i]][::-1], [PLAIN['wood']] * 4, 'plain', False) for i, j in ((0, 1), (1, 2), (2, 3), (3, 0))]
    for i in range(10):
        t = (i + .5) / 10; w = (Y - y) / 20
        for e in (x + .05, X - .05):
            if abs(e) > 4.5: continue
            c = f((e, y + (Y - y) * t, z + (Z - z) * t)); box((c[0] - .025, c[1] - .025, c[2]), (c[0] + .025, c[1] + .025, c[2] + .64), 'brass'); solid((c[0] - .05, c[1] - w, c[2]), (c[0] + .05, c[1] + w, c[2] + .76))
def bed(x, y, z, face=1):  # its head against the wall it looks away from
    f = lambda a, b: (min(x + a[0], x + b[0]), min(y + face * a[1], y + face * b[1]), z + a[2]); F = lambda a, b: (max(x + a[0], x + b[0]), max(y + face * a[1], y + face * b[1]), z + b[2]); B = lambda a, b, m, **k: box(f(a, b), F(a, b), m, **k)
    B((-1.0, 0, .14), (1.0, 2.2, .40), 'wood'); solid(f((-1, 0, 0), (1, 2.2, .72)), F((-1, 0, 0), (1, 2.2, .72))); B((-.96, .08, .40), (.96, 2.16, .72), 'quilt', tile=(2, 2.2)); [B((q - .38, .12, .72), (q + .38, .56, .88), 'ivory') for q in (-.46, .46)]; B((-1.0, 0, .4), (1.0, .10, 1.5), 'panels', tile=(1, 1.1))
    for a in (-1.02, 1.02):
        for b in (0, 2.2): B((a - .05, b - .05, 0), (a + .05, b + .05, 2.5), 'wood')
    for a, b in (((-1.07, -.05, 2.5), (1.07, .05, 2.58)), ((-1.07, 2.15, 2.5), (1.07, 2.25, 2.58)), ((-1.07, 0, 2.5), (-.97, 2.2, 2.58)), ((.97, 0, 2.5), (1.07, 2.2, 2.58))): B(a, b, 'wood')
def press(x, y, z, face, axis='x'):  # a wardrobe, its back to the wall
    a = ((min(x, x + face * .62), y - .75, z), (max(x, x + face * .62), y + .75, z + 2.2)) if axis == 'x' else ((x - .75, min(y, y + face * .62), z), (x + .75, max(y, y + face * .62), z + 2.2)); box(*a, 'panels', hard=True, tile=(1.5, 2.2)); box(v(*a[0]) + v(-.05, -.05, 2.2), v(*a[1]) + v(.05, .05, .10), 'wood')
def table(x, X, y, Y, z, h=.78): box((x, y, z + h - .07), (X, Y, z + h), 'panels', tile=(2, 2)); solid((x, y, z + h - .12), (X, Y, z + h)); [box((a - .05, b - .05, z), (a + .05, b + .05, z + h - .07), 'wood', hard=True) for a in (x + .12, X - .12) for b in (y + .12, Y - .12)]
def stool(x, y, z): turned((x, y, z), [(.19, 0), (.15, .42), (.20, .46), (0, .47)], 'wood', 8, hard=.16)
def window(x, y, z, axis, face): picture((x, y, z), 1.7, 1.7, axis, face, 'shutters', frame='wood', glow=.35)
# ---- Shell ----
for x in (-15, 15): wall('x', x, -8.6, 8.6, 0, 3 * S, -np.sign(x), 'wall', T)
wall('y', -8.6, -15, 15, 0, 3 * S, 1, 'wall', T)
sea = [way(x, 0) for x in (-11.3, 0, 11.3)] + [way(0, S)]; wall('y', 8.6, -15, 15, 0, 3 * S, -1, 'wall', T, sea, back=('outside', (8, 8)))
for x in (-7.6, 7.6): wall('x', x, -8.6, 8.6, 0, 3 * S, -np.sign(x), 'wall', T, [way(y, z) for y in (-4.5, 4.5) for z in (0, S, 2 * S)], thick=.3, back=('wall', T))
for s in (-1, 1): x, X = sorted((s * 7.9, s * 15)); wall('y', 0, x, X, S, 2 * S, -1, 'wall', T, [(s * 11.3 - 1.3, s * 11.3 + 1.3, S, S + TOP)], thick=.25, back=('wall', T))
# Floors. The well stays open; each storey's landing is where the stairs come up.
floor(-7.9, 7.9, -8.6, 8.6, 0, 'oxide', T); floor(-15, -7.9, -8.6, 8.6, 0, 'oxide', T); floor(7.9, 15, -8.6, 8.6, 0, 'tiles', (3, 3)); under = ('ceiling', (2, 2))
for k in (1, 2):
    z = k * S; [floor(*q, z, 'oxide', T, thick=.35, under=under) for q in ((-15, -5, -8.6, 8.6), (5, 15, -8.6, 8.6), (-5, 5, -8.6, -6), (-5, 5, 6, 8.6), (-5, -2.6, 4, 6) if k == 1 else (2.6, 5, -6, -4))]
    for a, b, c, d in ((-5.02, -4.96, -6, 6), (4.96, 5.02, -6, 6), (-5, 5, -6.02, -5.96), (-5, 5, 5.96, 6.02)): box((a, c, z - .37), (b, d, z + .02), 'wood')
for a, b, z in (((-5, -6), (-5, 6), S), ((5, -6), (5, 6), S), ((-5, -6), (5, -6), S), ((-2.6, 6), (2.6, 6), S), ((-2.6, 4), (-2.6, 6), S), ((-5, -6), (-5, 6), 2 * S), ((5, -6), (5, 6), 2 * S), ((-5, 6), (5, 6), 2 * S), ((-5, -6), (2.6, -6), 2 * S), ((2.6, -6), (2.6, -4), 2 * S)): rail(a, b, z, .9)
climb(-5, -2.6, -6, 4, 0, S); climb(2.6, 5, -4, 6, S, 2 * S, back=True)
quad([(-15, 8.6, 3 * S), (15, 8.6, 3 * S), (15, -8.6, 3 * S), (-15, -8.6, 3 * S)], [(0, 0), (15, 0), (15, 8.6), (0, 8.6)], 'ceiling'); solid((-15, -8.6, 3 * S), (15, 8.6, 3 * S + .4))
# ---- The hall ----
box((-1.6, -5.4, 0), (1.6, -4.7, 1.05), 'panels', hard=True, tile=(1.6, 1.05)) if False else None
box((5.2, -1.6, 0), (5.9, 1.6, 1.05), 'panels', hard=True, tile=(1.6, 1.05)); box((5.1, -1.7, 1.05), (6.0, 1.7, 1.12), 'marble'); picture((7.6, 0, 2.0), 2.6, 1.5, 'x', -1, 'keys', frame='wood', glow=.25); picture((7.6, 0, 3.2), 2.4, .30, 'x', -1, 'signs', SIGN(1), glow=.5)
turned((5.5, 1.1, 1.12), [(.09, 0), (.09, .03), (.03, .05), (.03, .30)], 'brass', 10); turned((5.5, 1.1, 1.40), [(.20, 0), (.09, .20)], 'amber', 12, glow=9)
box((-6.0, -8.4, 0), (-3.0, -7.7, .45), 'velvet', hard=True); box((-6.0, -8.55, .3), (-3.0, -8.3, 1.0), 'velvet', hard=True)
for s in (-1, 1): turned((s * 3.6 if s < 0 else 6.9, 7.8 if s < 0 else -7.8, 0), [(.30, 0), (.38, .4), (.30, .62), (.34, .66)], 'rust', 12, hard=.3); [leaf((s * 3.6 if s < 0 else 6.9, 7.8 if s < 0 else -7.8, .6), t, .9 + .25 * sin(t * 5), 1.5 + .5 * sin(t * 3)) for t in np.arange(0, 6.2, .62)]
quad([(-1.9, -7.8, .006), (1.9, -7.8, .006), (1.9, -3.4, .006), (-1.9, -3.4, .006)], [(0, 0), (1, 0), (1, 1), (0, 1)], 'rug')
box((-.03, -.03, 5.4), (.03, .03, 3 * S), 'brass')  # one lamp, three floors long
for i, (r, z) in enumerate(((.75, 5.4), (.95, 6.7), (1.1, 8.0), (.8, 9.3))): turned((0, 0, z), [(r - .08, 0), (r, .02), (r, .46), (r - .08, .48)], 'light', 18, glow=5); [turned((0, 0, z), [(r + .02, q), (r + .02, q + .05), (.04, q + .06)], 'brass', 18) for q in (-.02, .44)]
[quad([(-1.25 + a, -8.54, .08), (0 + a, -8.54, .08), (0 + a, -8.54, 3.0), (-1.25 + a, -8.54, 3.0)][::-1] if False else [(0 + a, -8.54, .08), (-1.25 + a, -8.54, .08), (-1.25 + a, -8.54, 3.0), (0 + a, -8.54, 3.0)], [PLAIN['deep']] * 4, 'plain', True, .8) for a in (0, 1.25)]
[box((x - .08, -8.6, 0), (x + .08, -8.42, 3.1), 'wood') for x in (-1.33, 1.33)]; box((-1.41, -8.6, 3.0), (1.41, -8.42, 3.16), 'wood'); picture((0, -8.6, 3.5), 3.4, .44, 'y', 1, 'signs', SIGN(0), glow=1.2)
for k in range(3):
    for x in (-7.6, 7.6): bulb(x, 0 if k else -7.2, k * S + 2.3, -np.sign(x)); bulb(x, 7.6, k * S + 2.3, -np.sign(x))
    for i, x in enumerate((-4.4, 4.4)): (k or i) and picture((x, -8.6, k * S + 2.2), 1.3, 1.3, 'y', 1, 'paintings', PAINTING((k + i) % 4), frame='wood')
for i, (x, y, k) in enumerate(((-7.6, -4.5, 1), (-7.6, 4.5, 1), (7.6, -4.5, 1), (7.6, 4.5, 1), (-7.6, -4.5, 2), (7.6, -4.5, 2))): picture((x, y + 2.15, k * S + 1.9), .5, .5, 'x', -np.sign(x), 'numbers', NUMBER(i), glow=.4)
picture((-7.6, -1.9, 2.7), 1.9, .24, 'x', 1, 'signs', SIGN(2), glow=.5); picture((7.6, 6.95, 2.7), 1.5, .22, 'x', -1, 'signs', SIGN(3), glow=.5); picture((0, 8.6, 3.45), 2.2, .30, 'y', -1, 'signs', SIGN(5), glow=.5)
# ---- Dining room and kitchen ----
for y in (-5.6, -.6, 4.4):
    table(-13.2, -9.8, y - .55, y + .55, 0); [stool(x, y + q, 0) for x in (-12.6, -11.5, -10.4) for q in (-.95, .95)]; turned((-11.5, y, 2.5), [(.5, 0), (.44, .16), (.1, .30), (0, .31)], 'jade', 16); turned((-11.5, y, 2.49), [(0, 0), (.42, .02)], 'light', 16, glow=9); box((-11.51, y - .01, 2.8), (-11.49, y + .01, S - .35), 'brass')
box((-14.95, -3.6, 0), (-14.4, -1.6, 1.0), 'panels', hard=True, tile=(1, 1)); picture((-15, 1.6, 2.1), 1.5, 1.5, 'x', 1, 'paintings', PAINTING(3), frame='wood'); [window(-15, y, 2.1, 'x', 1) for y in (-5.8, 5.4)]
box((9.6, -3.2, 0), (13.4, -1.9, .92), 'panels', hard=True, tile=(1.9, .92)); box((9.5, -3.3, .92), (13.5, -1.8, 1.0), 'marble'); box((14.3, -8.4, 0), (14.95, .6, .92), 'cream', hard=True); box((14.25, -8.45, .92), (14.95, .65, .98), 'marble')
for y in (-6.4, -5.2): turned((14.62, y, .98), [(.24, 0), (.24, .04)], 'black', 12); turned((14.62, y, .985), [(0, .045), (.18, .044)], 'amber', 10, glow=6)
turned((14.62, -6.4, 1.03), [(.20, 0), (.25, .08), (.25, .34), (.12, .42), (0, .44)], 'brass', 14); box((14.6, -8.2, 1.9), (14.95, .4, 1.96), 'wood'); [turned((14.76, y, 1.96), [(.10, 0), (.12, .10), (.12, .26), (0, .27)], ['brass', 'jade', 'cream'][i % 3], 9) for i, y in enumerate(np.arange(-7.8, .2, .8))]; [turned((x, -2.55, 1.0), [(.05, 0), (.20, .08), (.22, .12)], 'brass', 12) for x in (10.4, 11.5, 12.6)]
box((9.4, -2.6, 2.75), (13.6, -2.5, 2.83), 'brass'); [box((x - .01, -2.56, 2.8), (x + .01, -2.54, S - .35), 'brass') for x in (9.6, 13.4)]; [turned((x, -2.55, 2.32), [(0, 0), (.15, .01), (.17, .20)], 'rust', 10) for x in np.arange(9.9, 13.4, .7)]; turned((11.4, 4.6, 2.5), [(.5, 0), (.44, .16), (.1, .30), (0, .31)], 'cream', 16); turned((11.4, 4.6, 2.49), [(0, 0), (.42, .02)], 'light', 16, glow=9); table(10.2, 12.8, 3.9, 5.1, 0); window(15, 4.6, 2.1, 'x', -1)
# ---- Guest rooms: two on each side on the first floor, one long one on each side above ----
for s in (-1, 1):
    for k, y, f in ((1, -8.5, 1), (1, 8.5, -1), (2, -8.5, 1)):
        z = k * S; bed(s * 11.5, y, z, f); press(s * 14.95, y + f * 6.4, z, -s); picture((s * 11.5, y - f * .1, z + 2.9), .9, .6, 'y', f, 'paintings', PAINTING((k + (f > 0) + (s > 0)) % 4), frame='wood'); window(s * 15, y + f * 3.6, z + 1.9, 'x', -s); table(min(s * 14.9, s * 14.2), max(s * 14.9, s * 14.2), y + min(f * .3, f * 1.3), y + max(f * .3, f * 1.3), z, .62); turned((s * 14.55, y + f * .8, z + .62), [(.10, 0), (.12, .12), (.04, .26)], 'jade', 10); turned((s * 14.55, y + f * .8, z + .86), [(.24, 0), (.13, .26)], 'light', 12, glow=8)
        quad([(s * 11.5 - 1.5, y + f * (2.6 if f > 0 else 4.8), z + .006), (s * 11.5 + 1.5, y + f * (2.6 if f > 0 else 4.8), z + .006), (s * 11.5 + 1.5, y + f * (4.8 if f > 0 else 2.6), z + .006), (s * 11.5 - 1.5, y + f * (4.8 if f > 0 else 2.6), z + .006)], [(0, 0), (1, 0), (1, .74), (0, .74)], 'rug')
    z = 2 * S; box((s * 11.4 - 1.0, 5.6, z), (s * 11.4 + 1.0, 7.0, z + .62), 'marble', hard=True); box((s * 11.4 - .86, 5.74, z + .60), (s * 11.4 + .86, 6.86, z + .625), 'deep'); turned((s * 11.4, 7.1, z), [(.03, 0), (.03, 1.0), (.09, 1.02), (0, 1.1)], 'brass', 8); bulb(s * 11.4, 8.6, z + 2.4, -1, 'y'); window(s * 15, 5.6, z + 1.9, 'x', -s); box((s * 11.4 - 1.6, 1.5, z), (s * 11.4 + 1.6, 1.62, z + 1.9), 'panels', hard=True, tile=(.8, 1.9)); bulb(s * 11.4, 1.5, z + 2.2, -1, 'y')
# ---- Verandah, its roof to walk on, and the sea ----
floor(-15, 15, 8.6, 11.6, 0, 'boards', (3, 3), thick=.3); floor(-15, 15, 8.6, 11.6, S, 'boards', (3, 3), thick=.25, under=('boards', (3, 3))); box((-15, 11.55, S - .3), (15, 11.68, S + .04), 'wood', big=True)
box((-15, 11.52, -2.2), (15, 11.62, -.02), 'wood', big=True)
for x in (-14.8, -9.4, -3.2, 3.2, 9.4, 14.8): box((x - .11, 11.3, 0), (x + .11, 11.52, S - .25), 'wood', hard=True)
for a, b in ((-14.7, -9.5), (-9.3, -3.3), (3.3, 9.3), (9.5, 14.7)): rail((a, 11.45), (b, 11.45), 0, .8)
rail((-15, 11.5), (15, 11.5), S, .5); [bulb(x, 8.6, 2.5, 1, 'y') for x in (-6, 6)]; [bulb(x, 8.6, S + 2.5, 1, 'y') for x in (-4, 4)]; picture((-6, 8.6, 1.7), 2.4, .30, 'y', 1, 'signs', SIGN(4), glow=.5)
for x in (-8.2, 8.2): box((x - .9, 8.75, .42), (x + .9, 9.35, .50), 'wood', hard=True); box((x - .9, 8.68, .5), (x + .9, 8.76, 1.1), 'wood', hard=True); [box((x + a - .04, 8.8, 0), (x + a + .04, 9.3, .42), 'wood') for a in (-.8, .8)]
solid((-15.4, 11.2, -2.2), (15.4, 22, -1.25)); solid((-15.4, 18.6, -1.3), (15.4, 19, 13)); [solid((min(s * 15, s * 15.4), 8.6, -1.3), (max(s * 15, s * 15.4), 19, 13)) for s in (-1, 1)]; solid((-15, 11.55, -1.3), (15, 11.65, -.3)); solid((-15.4, 8.6, 12.0), (15.4, 19, 12.4))
P = [(-60, 6), (-42, 34), (-16, 48), (16, 48), (42, 34), (60, 6)]
for i, (p, q) in enumerate(zip(P, P[1:])): quad([(*p, -3), (*q, -3), (*q, 30), (*p, 30)][::1], [(i, 0), (i + 1, 0), (i + 1, 1), (i, 1)], 'sky', False, 1.0)
quad([(-60, 48, 30), (60, 48, 30), (60, 6, 30), (-60, 6, 30)], [PLAIN['black']] * 4, 'plain', False); quad([(-60, 11.6, -2.2), (60, 11.6, -2.2), (60, 48, -2.2), (-60, 48, -2.2)], [PLAIN['black']] * 4, 'plain', False)
for s, u in ((-1, 0), (1, 5)):  # and round the ends of the house
    ring = [((s * 60, 6, -3), (u, 0)), ((s * 15, 8.6, -3), (u + s * 1.3, 0)), ((s * 15, 8.6, 30), (u + s * 1.3, 1)), ((s * 60, 6, 30), (u, 1))][::s]; quad([a for a, _ in ring], [b for _, b in ring], 'sky', False, 1.0)
quad([(-15.3, 8.61, 3 * S), (15.3, 8.61, 3 * S), (15.3, 8.61, 30), (-15.3, 8.61, 30)][::-1], [PLAIN['black']] * 4, 'plain', False)
for i in range(14): a, b = 2 * pi * i / 14, 2 * pi * (i + 1) / 14; quad([(9, 45, 17), (9 + cos(a) * 1.7, 45, 17 + sin(a) * 1.7), (9 + cos((a + b) / 2) * 1.7, 45, 17 + sin((a + b) / 2) * 1.7), (9 + cos(b) * 1.7, 45, 17 + sin(b) * 1.7)], [PLAIN['ivory']] * 4, 'plain', False, 3.)  # the moon
def boat(x, y, s): box((x - 1.6 * s, y - .5 * s, -.7), (x + 1.6 * s, y + .5 * s, -.2 * s), 'rust'); box((x - .05, y - .05, -.3), (x + .05, y + .05, 2.6 * s), 'wood'); quad([(x + .1, y, .4), (x + 1.4 * s, y, .5), (x + .1, y, 2.5 * s), (x + .1, y, 2.5 * s)], [PLAIN['ivory']] * 4, 'plain', False); quad([(x + 1.4 * s, y, .5), (x + .1, y, .4), (x + .1, y, 2.5 * s), (x + .1, y, 2.5 * s)], [PLAIN['ivory']] * 4, 'plain', False)
boat(-9, 27, 1.5); boat(18, 34, 1.8)
print('pieces', len(WALLS), len(THINGS), 'triangles', 2 * (len(WALLS) + len(THINGS)), 'solids', len(SOLID))
PLACE = 'lodge'; LOW = (-15.5, -9.0, -.25); DIM = (31, 29, 13); ROOM = lambda c: np.where(c[:, 2] < 3.62, 0, np.where(c[:, 2] < 7.62, 1, 2))
WARM = (1, .84, .62); MOON = (.55, .68, 1); LIGHTS = [((0, 0, 11.6), (7, 9), 700, WARM), ((-11.4, 0, 3.5), (4, 13), 330, WARM), ((11.4, 0, 3.5), (4, 13), 330, (1, .88, .72)), ((0, 7.3, 3.5), (12, 2), 110, WARM), ((0, -7.3, 3.5), (12, 2), 110, WARM), ((-3, 17, 11), (26, 6), 900, MOON, (-.5, 0, 0)), ((0, 10, 3.6), (24, 2), 110, WARM)] + [((s * 11.4, y, k * S + 3.5), (4, 5), 170, WARM) for s in (-1, 1) for k in (1, 2) for y in (-4.3, 4.3)] + [((0, y, k * S + 3.5), (12, 2), 80, WARM) for k in (1,) for y in (-7.3, 7.3)] + [((s * 6.3, 0, k * S + 3.5), (2, 12), 80, WARM) for k in (0, 1) for s in (-1, 1)]
LOOKS = (((0, -8.2, 1.4), (0, 6, 4)), ((-6.4, 7.6, 9.4), (4, -6, 3)), ((-14.2, 7.8, 1.6), (-9, -6, 1.2)), ((14.2, 8, 1.8), (10, -7, 1)), ((-8.6, -.6, 5.6), (-14, -8, 4.8)), ((13.6, .4, 9.8), (9, 8, 8.6)), ((-13, 10.6, 1.6), (6, 20, 2.4)), ((3, 18, 2.0), (-3, 8, 4)))
run('light.py')
