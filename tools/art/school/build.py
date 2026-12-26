# Banyan High, built and lit: blender -b --python tools/art/school/build.py -- <folder> [look|bake] [samples]
# A Bombay school two floors high round an open courtyard: a long hall with everything off it, an assembly hall, a gym, a pool,
# a library, a canteen, classrooms, and an old end nobody uses. Metres; y goes from the road to the back. A storey is 4.4 m.
import bpy, sys, os, json, numpy as np
from math import pi, sin, cos, sqrt
A = sys.argv[sys.argv.index('--') + 1:]; OUT = A[0]; MODE = A[1]; SPP = int(A[2]) if len(A) > 2 else 128
NAMES = 'hallway kota teal wood ceiling signs navy wine mustard old lockers boards books tiles sky plain'.split(); LAY = {n: i for i, n in enumerate(NAMES)}
HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../regal'); run = lambda f: exec(open(os.path.join(HERE, f), encoding='utf8').read(), globals()); run('kit.py')
S = 4.4; H = 8.8; T = (4, 4.4); D = 1.6; TOP = 3.1; K = (3, 3); C = (2.4, 2.4)
way = lambda c, z=0: (c - D, c + D, z, z + TOP); CREAM = ('cream', (1, 1))
SIGN = lambda i: ((i % 2) / 2, 1 - (i // 2 + 1) / 8, (i % 2 + 1) / 2, 1 - (i // 2) / 8); BOARD = lambda i: ((i % 2) / 2, 1 - (i // 2 + 1) / 2, (i % 2 + 1) / 2, 1 - (i // 2) / 2)
LESSON, NOTES, MAP, PANE = range(4)
def sign(i, c, axis, face, w=1.9): picture(c, w, w / 4, axis, face, 'signs', SIGN(i), glow=.6)
def window(x, y, z, axis, face, w=2.4): picture((x, y, z + 2.3), w, 1.7, axis, face, 'boards', BOARD(PANE), glow=.5)
def panel(x, y, z, w=1.2, d=.6, glow=5): box((x - w / 2, y - d / 2, z - .05), (x + w / 2, y + d / 2, z - .005), 'light', skip='u', glow=glow)
def panels(xs, ys, z, **k): [panel(x, y, z, **k) for x in xs for y in ys]
def ceil(x, X, y, Y, z=H): quad([(x, Y, z), (X, Y, z), (X, y, z), (x, y, z)], [(a / C[0], b / C[1]) for a, b in ((x, Y), (X, Y), (X, y), (x, y))], 'ceiling'); solid((x, y, z), (X, Y, z + .4))
def upper(x, X, y, Y, stuff='kota', tile=K): floor(x, X, y, Y, S, stuff, tile, thick=.35, under=('ceiling', C))
def chair(x, y, z, face=1, stuff='leather'):  # looks along +y or -y
    for a in (-.17, .17):
        for b in (-.17, .17): box((x + a - .018, y + b - .018, z), (x + a + .018, y + b + .018, z + .44), 'chrome', skip='ud')
    box((x - .22, y - .21, z + .44), (x + .22, y + .21, z + .49), stuff); a = sorted((y - face * .21, y - face * .17)); box((x - .22, a[0], z + .56), (x + .22, a[1], z + .96), stuff); [box((x + q - .018, a[0], z + .44), (x + q + .018, a[1], z + .60), 'chrome', skip='ud') for q in (-.17, .17)]
def desk(x, y, z, face=1, seat=True):
    box((x - .45, y - .28, z + .70), (x + .45, y + .28, z + .76), 'paper'); solid((x - .45, y - .28, z + .62), (x + .45, y + .28, z + .76)); [box((x + a - .02, y + b - .02, z), (x + a + .02, y + b + .02, z + .70), 'chrome', skip='ud') for a in (-.41, .41) for b in (-.24, .24)]
    if seat: chair(x, y - face * .62, z, face); solid((x - .22, y - face * .62 - .21, z + .38), (x + .22, y - face * .62 + .21, z + .49))
def bigdesk(x, y, z, axis='x'): w, d = (.55, 1.1) if axis == 'x' else (1.1, .55); box((x - w, y - d, z), (x + w, y + d, z + .80), 'wood', hard=True); box((x - w - .06, y - d - .06, z + .80), (x + w + .06, y + d + .06, z + .86), 'rust')
def table(x, X, y, Y, z, h=.76, stuff='paper'): box((x, y, z + h - .06), (X, Y, z + h), stuff); solid((x, y, z + h - .14), (X, Y, z + h)); [box((a - .04, b - .04, z), (a + .04, b + .04, z + h - .06), 'chrome', skip='ud') for a in (x + .15, X - .15) for b in (y + .12, Y - .12)]
def bench(x, X, y, z): box((x, y - .16, z + .40), (X, y + .16, z + .46), 'leather'); solid((x, y - .16, z + .32), (X, y + .16, z + .46)); [box((a - .03, y - .13, z), (a + .03, y + .13, z + .40), 'chrome', skip='ud') for a in (x + .2, X - .2)]
def lockers(x, X, y, face, z=0, red=False):  # their backs to a wall along x
    n = max(1, round((X - x) / .5)); X = x + n * .5; a = sorted((y, y + face * .45)); f = a[1] if face > 0 else a[0]; v = (.0, .5) if red else (.5, 1.); P = [(x, f, z + .08), (X, f, z + .08), (X, f, z + 2.08), (x, f, z + 2.08)]; P = P if face < 0 else [P[1], P[0], P[3], P[2]]
    quad(P, [(0, v[0]), (n / 4, v[0]), (n / 4, v[1]), (0, v[1])], 'lockers'); m = 'brick' if red else 'leather'; box((x, a[0], z), (X, a[1], z + 2.08), m, big=True, skip='nsd'); box((x, a[0] + .03, z), (X, a[1] - .03, z + .08), 'black', skip='ud'); solid((x, a[0], z), (X, a[1], z + 2.08))
def shelf(x, X, y, z=0, h=2.3, d=.55):  # books on both sides
    box((x, y - d / 2, z), (X, y + d / 2, z + h), 'wood', big=True, hard=True, skip='nsd')
    for f in (-1, 1): P = [(x, y + f * (d / 2 + .004), z), (X, y + f * (d / 2 + .004), z), (X, y + f * (d / 2 + .004), z + h - .08), (x, y + f * (d / 2 + .004), z + h - .08)]; P = P if f < 0 else [P[1], P[0], P[3], P[2]]; quad(P, [(0, 0), ((X - x) / 2.3, 0), ((X - x) / 2.3, 1), (0, 1)], 'books')
def bookwall(at, lo, hi, axis, face, z=0, h=2.3):  # against a wall
    a = sorted((at, at + face * .34)); box((a[0], lo, z) if axis == 'x' else (lo, a[0], z), (a[1], hi, z + h) if axis == 'x' else (hi, a[1], z + h), 'wood', big=True, hard=True, skip='d'); picture((at + face * .28, (lo + hi) / 2, z + h / 2) if axis == 'x' else ((lo + hi) / 2, at + face * .28, z + h / 2), hi - lo - .16, h - .16, axis, face, 'books', (0, 0, (hi - lo) / 2.3, 1), frame='wood')
def tablelamp(x, y, z): turned((x, y, z), [(.10, 0), (.10, .03), (.025, .05), (.025, .34)], 'paper', 10); turned((x, y, z + .32), [(.20, 0), (.11, .20)], 'amber', 12, glow=9)
def limb(p, q, r, R, n=8, stuff='wood', hard=False):  # a round thing from here to there
    p, q = v(*p), v(*q); u = (q - p) / np.linalg.norm(q - p); a = np.cross(u, v(0, 0, 1) if abs(u[2]) < .9 else v(1, 0, 0)); a /= np.linalg.norm(a); b = np.cross(u, a)
    for i in range(n): s, t = 2 * pi * i / n, 2 * pi * (i + 1) / n; quad([p + (a * cos(t) + b * sin(t)) * r, p + (a * cos(s) + b * sin(s)) * r, q + (a * cos(s) + b * sin(s)) * R, q + (a * cos(t) + b * sin(t)) * R][::-1], [PLAIN[stuff]] * 4, 'plain', False)
def clump(x, y, z, r, k=.62): turned((x, y, z - r * k), [(0, 0), (r * .72, r * k * .28), (r, r * k * .95), (r * .74, r * k * 1.6), (0, r * k * 2)], 'jade', 9)
def wallz(axis, at, lo, hi, face, stuff, holes=(), z=0, top=None, thick=.35, back=None, tile=T): wall(axis, at, lo, hi, z, z + S if top is None else top, face, stuff, tile, holes, thick, back=(back, T) if isinstance(back, str) else back)
B = lambda s: (s, (3, 3.3)) if s == 'tiles' else (s, T)
# ---- Outside walls, room by room ----
TI = (3, 3.3)
for x, X, low, up in ((-37, -23, 'mustard', 'mustard'), (-23, -7, 'mustard', 'mustard'), (-7, 7, 'teal', 'teal'), (7, 23, 'mustard', 'old'), (23, 37, 'tiles', 'old')):
    wallz('y', -27, x, X, 1, low, tile=TI if low == 'tiles' else T); wallz('y', -27, x, X, 1, up, z=S)
for s, low, up in ((-1, 'mustard', 'mustard'), (1, 'tiles', 'old')):
    wallz('x', s * 37, -27, -15, -s, low, tile=TI if low == 'tiles' else T); wallz('x', s * 37, -27, -15, -s, up, z=S); wallz('x', s * 37, -15, -9, -s, 'teal'); wallz('x', s * 37, -15, -9, -s, 'teal' if s < 0 else 'old', z=S)
wallz('x', -37, -9, 27, 1, 'navy'); wallz('x', -37, -9, 27, 1, 'cream', z=S); wallz('y', 27, -37, -17, -1, 'navy'); wallz('y', 27, -37, -17, -1, 'cream', z=S)
wallz('x', 37, -9, 17, -1, 'wine'); wallz('x', 37, -9, 17, -1, 'cream', z=S); wallz('x', 37, 17, 27, -1, 'tiles', tile=TI); wallz('y', 27, 17, 37, -1, 'tiles', tile=TI)
wallz('y', 27, -17, -3, -1, 'mustard'); wallz('y', 27, -3, 17, -1, 'teal'); wallz('y', 27, -17, -3, -1, 'mustard', z=S); wallz('y', 27, -3, 17, -1, 'cream', z=S)
# ---- Between the long hall and the rooms on the road side ----
for x, X, low, holes, up, holesup in ((-37, -23, 'mustard', (-30,), 'mustard', (-30,)), (-23, -7, 'mustard', (-19, -11), 'mustard', (-19, -11)), (7, 23, 'mustard', (11, 19), 'old', (11, 19)), (23, 37, 'tiles', (30,), 'old', (30,))):
    wallz('y', -15, x, X, 1, 'teal', [way(c) for c in holes], back=B(low), thick=.3); wallz('y', -15, x, X, 1, 'teal' if x < 0 else 'old', [way(c, S) for c in holesup], z=S, back=B(up), thick=.3)
wallz('y', -15, -7, 7, 1, 'teal', [(-5, 5, 0, 3.5)], top=4.05, back='teal', thick=.3)
for x, face, low, back, up, backup in ((-23, -1, 'mustard', 'mustard', 'mustard', 'mustard'), (23, 1, 'tiles', 'mustard', 'old', 'old')):
    wallz('x', x, -27, -15.3, face, low, [way(-21)], back=back, thick=.3, tile=TI if low == 'tiles' else T); wallz('x', x, -27, -15.3, face, up, [way(-21, S)], z=S, back=backup, thick=.3)
for s in (-1, 1): wallz('x', s * 7, -27, -15.3, -s, 'teal', back='mustard', thick=.3); wallz('x', s * 7, -27, -15.3, -s, 'teal', z=S, back='mustard' if s < 0 else 'old', thick=.3)
# ---- Between the long hall and what lies behind it ----
for x, X, holes, back in ((-37, -17, [way(-27)], 'navy'), (-17, -12, [way(-14.4)], 'teal'), (-12, 12, [way(0), (-9, -4, 1.0, TOP), (4, 9, 1.0, TOP)], 'teal'), (12, 17, [way(14.4)], 'teal'), (17, 37, [way(27)], 'wine')): wallz('y', -9, x, X, -1, 'teal', holes, back=back)
for x, X, holes, front, back in ((-37, -17, [way(-27, S)], 'teal', 'cream'), (-17, -12, [way(-14.4, S)], 'teal', 'teal'), (-12, 12, [(a, a + 5, S, S + TOP) for a in (-11.6, -5.6, .6, 6.6)], 'teal', 'teal'), (12, 17, [way(14.4, S)], 'old', 'teal'), (17, 37, [way(27, S)], 'old', 'cream')): wallz('y', -9, x, X, -1, front, holes, z=S, back=back)
# ---- Assembly hall, gym, pool: the walls they share ----
wallz('x', -17, -9, 14, -1, 'navy', [way(-5), way(11.5)], back='teal'); wallz('x', -17, 14, 27, -1, 'navy', [way(23)], back='mustard'); wallz('x', -17, -9, 14, -1, 'cream', [way(11.5, S)], z=S, back='teal'); wallz('x', -17, 14, 27, -1, 'cream', [way(16.2, S)], z=S, back='mustard')
wallz('x', 17, -9, 14, 1, 'wine', [way(-5), way(11.5)], back='teal'); wallz('x', 17, 14, 17, 1, 'wine', back='teal'); wallz('x', 17, 17, 27, 1, 'tiles', [way(22)], back='teal', tile=TI)
wallz('x', 17, -9, 14, 1, 'cream', [(-7, -3, S + .9, S + 3), (9.9, 13.1, S + .9, S + 3)], z=S, back='teal'); wallz('x', 17, 14, 27, 1, 'cream', z=S, back='cream')
wallz('y', 17, 17, 37, -1, 'wine', [way(20.6)], back=B('tiles')); wallz('y', 17, 17, 37, -1, 'cream', z=S)
# ---- The back: canteen and library, staff room and the library's upper half ----
wallz('y', 14, -17, -3, -1, 'teal', [way(-13), (-9, -5, 1.0, 2.7)], back='mustard'); wallz('y', 14, -3, 17, -1, 'teal', [way(12)], back='teal'); wallz('y', 14, -17, -3, -1, 'teal', [way(-8, S)], z=S, back='mustard'); wallz('y', 14, -3, 17, -1, 'teal', [(-2.6, .6, S, S + TOP)], z=S, back='cream')
wallz('x', -3, 14.35, 27, -1, 'mustard', [way(22)], back='teal'); wallz('x', -3, 14.35, 27, -1, 'mustard', [way(20, S)], z=S, back='cream')
# ---- The courtyard's four sides ----
for s in (-1, 1): wallz('x', s * 12, -8.65, 9, -s, 'cream', [(-8.2, -3.2, 0, TOP), (-2.4, 2.4, .5, TOP), (3.2, 8.2, 0, TOP)], back='teal'); wallz('x', s * 12, -8.65, 9, -s, 'cream', [(a, b, S, S + TOP) for a, b in ((-8.2, -3.2), (-2.4, 2.4), (3.2, 8.2))], z=S, back='teal')
wallz('y', 9, -12, 12, -1, 'cream', [(-11.4, -6.4, .5, TOP), (-5.4, -.4, 0, TOP), (.4, 5.4, 0, TOP), (6.4, 11.4, .5, TOP)], back='teal'); wallz('y', 9, -12, 12, -1, 'cream', [(a, a + 5, S, S + TOP) for a in (-11.4, -5.4, .4, 6.4)], z=S, back='teal')
for s in (-1, 1): rail((s * 12.18, -8.2), (s * 12.18, 8.2), S, .9)
for s in (-1, 1): box((s * 12.18 - .18, 9, 0), (s * 12.18 + .18, 9.36, H), 'cream', big=True, hard=True)
rail((-11.4, 9.18), (11.4, 9.18), S, .9); rail((-11.6, -8.82), (11.6, -8.82), S, .9)
# ---- Floors below ----
floor(-37, 37, -15, -9, 0, 'hallway', (6, 6)); floor(-37, 23, -27, -15, 0, 'kota', K); floor(23, 37, -27, -15, 0, 'tiles', K); floor(-37, -17, -9, 27, 0, 'wood', K); floor(17, 37, -9, 17, 0, 'wood', K); floor(-17, 17, -9, 14, 0, 'kota', K); floor(-17, -3, 14, 27, 0, 'kota', K); floor(-3, 17, 14, 27, 0, 'wood', K)
P0, P1 = v(20, 19.6, -2.0), v(35, 25, 0)  # the pool
for q in ((17, 20, 17, 27), (35, 37, 17, 27), (20, 35, 17, 19.6), (20, 35, 25, 27)): floor(*q, 0, 'tiles', K)
quad([(20, 19.6, -2), (35, 19.6, -2), (35, 25, -2), (20, 25, -2)], [(0, 0), (5, 0), (5, 1.8), (0, 1.8)], 'tiles'); solid((20, 19.6, -2.4), (35, 25, -1.25))
for a, b in (((20, 19.6), (35, 19.6)), ((35, 19.6), (35, 25)), ((35, 25), (20, 25)), ((20, 25), (20, 19.6))): quad([(*b, -2), (*a, -2), (*a, 0), (*b, 0)], [(0, 0), (np.hypot(b[0] - a[0], b[1] - a[1]) / 3, 0), (np.hypot(b[0] - a[0], b[1] - a[1]) / 3, .66), (0, .66)], 'tiles'); solid((min(a[0], b[0]) - (.3 if a[0] == b[0] == 20 else 0), min(a[1], b[1]) - (.3 if a[1] == b[1] == 19.6 else 0), -2), (max(a[0], b[0]) + (.3 if a[0] == b[0] == 35 else 0), max(a[1], b[1]) + (.3 if a[1] == b[1] == 25 else 0), 0))
ceil(17, 37, 17, 27, S)
# ---- Floors above ----
upper(-37, 37, -15, -9, 'hallway', (6, 6)); upper(-37, -7, -27, -15); HOLE = (13.6, 16.6, -22.6, -19.6)
for q in ((7, HOLE[0], -27, -15), (HOLE[1], 37, -27, -15), (HOLE[0], HOLE[1], -27, HOLE[2]), (HOLE[0], HOLE[1], HOLE[3], -15)): upper(*q)
for s in (-1, 1): upper(*sorted((s * 12, s * 14.35)), -9, 9); upper(*sorted((s * 14.35, s * 17)), -9, -1.6)
upper(-17, 17, 9, 14); upper(-17, -3, 14, 27, 'wood'); upper(-3, .8, 14, 27, 'wood'); upper(.8, 17, 23.4, 27, 'wood')
upper(-37, -17, -9, -4.6, 'wood'); upper(-20.6, -17, -4.6, 18, 'wood'); upper(-37, -33.4, -4.6, 18, 'wood'); upper(17, 37, -9, -5.6, 'wood')
for a, b in (((-33.4, -4.6), (-20.6, -4.6)), ((-20.6, -4.6), (-20.6, 18)), ((-33.4, -4.6), (-33.4, 18)), ((-20.6, 18), (-17.4, 18)), ((-37, 18), (-33.4, 18)), ((17, -5.6), (37, -5.6)), ((.8, 14.35), (.8, 23.4)), ((.8, 23.4), (16.65, 23.4)), ((-4.4, -15.1), (4.4, -15.1))): rail(a, b, S, .9)
for s in (-1, 1): rail((s * 14.35, -1.6), (s * 14.35, 8.9), S, .9); rail(tuple(sorted((s * 14.35, s * 16.6))[:1]) + (-1.6,), tuple(sorted((s * 14.35, s * 16.6))[1:]) + (-1.6,), S, .9); climb(*sorted((s * 14.4, s * 16.65)), -1, 9, 0, S, n=20, rails=(s > 0, s < 0), tread='kota', riser='deep', flank='cream'); climb(*sorted((s * 4.5, s * 7)), -25, -15, 0, S, n=20, rails=(s > 0, s < 0), tread='kota', riser='deep', flank='cream')
for x, X, y in ((14.4, 16.65, -1), (-16.65, -14.4, -1), (4.5, 7, -25), (-7, -4.5, -25)): [solid((x, y + 10 * i / 6, 0), (X, y + 10 * (i + 1) / 6, S * i / 6)) for i in range(1, 6)]
# ---- Ceilings on top ----
for q in ((-37, 37, -27, -9), (-37, -17, -9, 27), (17, 37, -9, 17), (-17, 17, 9, 27), (-17, -12, -9, 9), (12, 17, -9, 9)): ceil(*q)
# ---- Front hall ----
[quad([(b + a, -26.95, .05), (a - 1.25 + b, -26.95, .05), (a - 1.25 + b, -26.95, 3.05), (a + b, -26.95, 3.05)], [PLAIN['black']] * 4, 'plain', True, .3) for a, b in ((0, 0), (1.25, 0))]; [box((x - .1, -27, 0), (x + .1, -26.8, 3.1), 'brass') for x in (-1.36, 1.36)]; box((-1.46, -27, 3.05), (1.46, -26.8, 3.25), 'brass'); sign(14, (0, -27, 3.65), 'y', 1, 1.8); picture((0, -27, 6.2), 7.2, 1.8, 'y', 1, 'signs', SIGN(0), glow=.9)
for s in (-1, 1):
    x = s * 3.0; box((x - .9, -26.95, 0), (x + .9, -26.45, .8), 'wood', hard=True); box((x - .9, -26.95, .8), (x + .9, -26.9, 2.3), 'deep'); box((x - .9, -26.95, 2.3), (x + .9, -26.45, 2.4), 'wood'); solid((x - .9, -26.95, .8), (x + .9, -26.45, 2.4)); [box((x + q - .03, -26.5, .8), (x + q + .03, -26.45, 2.3), 'wood') for q in (-.87, .87)]
    for k, (a, h) in enumerate(((-.5, .5), (0, .75), (.5, .45))): turned((x + a, -26.7, .8), [(.11, 0), (.11, .05), (.03, .08), (.03, h * .45), (.13, h * .6), (.15, h), (.12, h)], 'amber', 9)
box((-.03, -21, 5.9), (.03, -20.94, H), 'black'); [turned((0, -21, z), [(r - .1, 0), (r, .03), (r, .34), (r - .1, .37)], 'light', 18, glow=5) for r, z in ((1.0, 5.6), (.66, 6.2))]
# ---- The long hall, both floors ----
for x, X in ((-36.8, -31.8), (-28.2, -21), (-17.2, -13)): lockers(x, X, -15, 1); lockers(x, X, -15, 1, S)
for x, X in ((-36.8, -29), (-25, -17)): lockers(x, X, -9, -1)
for x, X in ((13, 17.2), (21, 28.2), (31.8, 36.8)): lockers(x, X, -15, 1, red=True)
for x, X in ((17, 25), (29, 36.8)): lockers(x, X, -9, -1, red=True)
lockers(-36.8, -29, -9, -1, S); lockers(21, 26, -15, 1, S, red=True); lockers(30, 35, -9, -1, S, red=True)
box((13.6, -10.5, S), (17.6, -10.05, S + .5), 'brick', big=True, hard=True)  # some that fell over
panels(np.arange(-34, 35, 4), (-12,), 4.05, w=1.8); panels(np.arange(-34, 6, 4), (-12,), H, w=1.8); panel(9, -12, H, glow=1.5)
picture((-8.6, -15, 1.9), 2.2, 1.5, 'y', 1, 'boards', BOARD(NOTES), frame='wood'); picture((8.6, -15, 1.9), 2.2, 1.5, 'y', 1, 'boards', BOARD(NOTES), frame='wood'); [window(s * 37, -12, z, 'x', -s) for s in (-1, 1) for z in (0, S)]
for i, x, z in ((11, -30, 0), (8, -19, 0), (9, 19, 0), (13, 30, 0), (12, -30, S), (10, -19, S), (15, 11, S), (15, 30, S)): sign(i, (x, -15, z + 3.5), 'y', 1)
for i, x in ((1, -27), (2, 27)): sign(i, (x, -9, 3.5), 'y', -1, 2.4)
sign(7, (0, -9, 3.6), 'y', -1); sign(3, (12, 14, 3.5), 'y', -1); sign(4, (-13, 14, 3.5), 'y', -1); sign(5, (-8, 14, S + 3.5), 'y', -1); sign(6, (20.6, 17, 3.5), 'y', -1); sign(3, (-1, 14, S + 3.5), 'y', -1)
# ---- Classrooms ----
def classroom(s, z, picture_, gone=(), tidy=True):
    b = s * 7.3; picture((b, -21, z + 1.95), 5.2, 1.9, 'x', s, 'boards', BOARD(picture_), frame='wood', glow=.12) if tidy else None; bigdesk(s * 9.7, -23.4, z, 'x')
    for i, x in enumerate((12.6, 15.2, 17.8, 20.4)):
        for j, y in enumerate((-25.4, -22.9, -20.4)):
            if (i, j) not in gone: desk(s * x, y, z, 1)
    [window(s * x, -27, z, 'y', 1) for x in (10.5, 15, 19.5)]; panels([s * 11, s * 15, s * 19], (-24, -18), z + (4.05 if z == 0 else S), glow=5)
classroom(-1, 0, LESSON); classroom(1, 0, LESSON, gone=((0, 1), (1, 1), (0, 2), (1, 2))); classroom(-1, S, MAP)
box((13.4, -22.4, 0), (15.2, -20.8, .32), 'marble', hard=True); box((14.6, -21.6, .0), (16.4, -20.0, .5), 'rust', hard=True); box((14.0, -21.8, .32), (15.0, -20.9, .7), 'marble', hard=True)  # what fell through
# Music, washroom, science
picture((-37, -21, 1.95), 4.4, 1.7, 'x', 1, 'boards', BOARD(NOTES), frame='wood'); box((-36.9, -26.6, 0), (-36.0, -24.4, 1.15), 'wood', hard=True); box((-36.0, -26.5, .62), (-35.65, -24.5, .74), 'black'); box((-35.95, -26.45, .741), (-35.68, -24.55, .75), 'ivory'); solid((-36, -26.5, .6), (-35.65, -24.5, .75)); turned((-34.9, -25.5, 0), [(.18, 0), (.05, .06), (.05, .4), (.2, .42), (.2, .5), (0, .5)], 'black', 10, hard=.17)
for i, a in enumerate(np.linspace(-1.0, 1.0, 6)): x, y = -32.4 + 5.4 * cos(a) * .7, -21.4 + 4.0 * sin(a) * .9; chair(x, y - .6, 0, -1 if y > -21 else 1); solid((x - .22, y - .82, .38), (x + .22, y - .38, .49))
[window(x, -27, 0, 'y', 1) for x in (-32.6, -27.4)]; panels((-33, -27), (-24, -18), 4.05)
for i in range(6):
    x = 24.6 + i * 1.75; box((x - .04, -26.95, .18), (x + .04, -24.7, 2.3), 'deep', big=True, hard=True)
    if i < 5: turned((x + .875, -26.3, 0), [(.16, 0), (.13, .2), (.24, .40), (.20, .40), (.12, .3), (0, .3)], 'ivory', 12, hard=.2); box((x + .5, -26.95, .4), (x + 1.25, -26.7, .95), 'ivory')
    if i in (0, 2, 3): box((x + .04, -24.76, .18), (x + 1.6, -24.7, 2.3), 'deep', big=True, hard=True)
box((27, -20.65, 0), (33, -20.35, 1.5), 'tiles', big=True, hard=True, tile=TI); box((26.95, -20.7, 1.5), (33.05, -20.3, 1.56), 'chrome'); [box((x - .4, min(-20.5 + f * .15, -20.5 + f * .65), .72), (x + .4, max(-20.5 + f * .15, -20.5 + f * .65), .86), 'ivory', hard=True) for x in (28, 29.4, 30.6, 32) for f in (-1, 1)]
for x in (33.6, 34.9, 36.2): box((x - .4, -15.85, .78), (x + .4, -15.32, .92), 'ivory', hard=True); picture((x, -15.3, 1.75), .7, .9, 'y', -1, 'plain', (.02, .30, .20, .45), frame='chrome')
panels((26, 31, 35), (-23, -17.5), 4.05, glow=4)
for y in (-24.6, -21.6, -18.6): box((-34, y - .5, S), (-27.4, y + .5, S + .86), 'cream', hard=True); box((-34.08, y - .58, S + .86), (-27.32, y + .58, S + .93), 'black'); [turned((x, y + .1, S + .93), [(.10, 0), (.13, .05), (.05, .2), (.05, .32)], ['jade', 'amber', 'chrome'][i % 3], 9, glow=.5) for i, x in enumerate((-33.2, -30.8, -28.4))]
picture((-37, -21, S + 1.95), 3.2, 2.0, 'x', 1, 'boards', BOARD(MAP), frame='wood'); [window(x, -27, S, 'y', 1) for x in (-34, -29)]; panels((-33, -27), (-24, -18), H)
def skeleton(x, y, z):
    box((x - .02, y + .1, z), (x + .02, y + .14, z + 1.95), 'black'); box((x - .3, y - .1, z), (x + .3, y + .3, z + .05), 'black'); turned((x, y, z + 1.55), [(.05, 0), (.12, .05), (.14, .16), (.10, .28), (0, .30)], 'ivory', 10); [box((x + a - .025, y - .125, z + 1.70), (x + a + .025, y - .10, z + 1.76), 'black') for a in (-.05, .05)]; box((x - .02, y - .02, z + .85), (x + .02, y + .02, z + 1.55), 'ivory'); [box((x - w, y - .10, z + h), (x + w, y + .08, z + h + .03), 'ivory') for w, h in ((.19, 1.44), (.18, 1.36), (.17, 1.28), (.15, 1.20), (.14, .84))]
    for s in (-1, 1): box((x + s * .20 - .02, y - .02, z + .80), (x + s * .20 + .02, y + .02, z + 1.44), 'ivory'); box((x + s * .09 - .025, y - .02, z + .1), (x + s * .09 + .025, y + .02, z + .85), 'ivory')
    solid((x - .2, y - .12, z), (x + .2, y + .15, z + 1.85))
skeleton(-36.0, -16.4, S)
# ---- The old end, upstairs ----
for x, y, z in ((9.5, -25.8, 0), (10.4, -25.9, 0), (9.9, -25.7, .76), (20.6, -17.2, 0), (21.5, -17.5, 0)): desk(x, y, S + z, 1, seat=False)
box((19.4, -25.2, S), (20.3, -24.6, S + .4), 'paper', hard=True); [chair(x, y, S, f) for x, y, f in ((11.8, -24, 1), (19, -22.5, -1), (12, -17.4, 1))]
for q in ((8.4, -16.9), (12.2, -25.1), (18.9, -19.0), (25, -11), (33, -13.2), (27, -18)): box((q[0] - .6, q[1] - .6, S), (q[0] + .5, q[1] + .55, S + .035), 'ivory')
for x in (10.5, 15, 19.5, 26.5, 32): window(x, -27, S, 'y', 1); [box((x - 1.35, -26.86, S + 2.3 + a), (x + 1.35, -26.80, S + 2.3 + a + .22), 'rust') for a in (-.75, -.2, .4)]
for x, y in ((15, -18), (31, -23), (24, -12)): box((x - .3, y - .15, H - .9), (x + .3, y + .15, H - .84), 'light', glow=1.2); [box((x + a - .008, y - .008, H - .84), (x + a + .008, y + .008, H), 'black') for a in (-.25, .25)]
for x, y in ((11, -12), (34.5, -12), (30, -15.9)): turned((x, y if y != -15.9 else -15.5, H - .32), [(0, 0), (.14, .04), (.16, .2), (.16, .3)], 'velvet', 10, glow=6)
for x, y, w, d in ((8.4, -12.6, 1, 2), (11.4, -10.8, 2, 1), (16.2, -13.2, 1, 1), (21, -12, 2, 2), (28.2, -10.8, 1, 2), (31.8, -13.8, 2, 1), (9.6, -24, 2, 1), (14.4, -21, 3, 3), (19.8, -18.6, 1, 2), (26.4, -22.2, 2, 2), (33, -19.2, 1, 2)):  # boards gone from its ceiling
    quad([(x, y + d * .6, H - .006), (x + w * .6, y + d * .6, H - .006), (x + w * .6, y, H - .006), (x, y, H - .006)], [PLAIN['black']] * 4, 'plain'); a = .5; [quad(q, [PLAIN['ivory']] * 4, 'plain', False) for q in (((x, y, H - .02), (x + .6, y, H - .02), (x + .6, y + .25, H - .55), (x, y + .25, H - .55)), ((x, y + .25, H - .55), (x + .6, y + .25, H - .55), (x + .6, y, H - .02), (x, y, H - .02)))]
for i, (x, y) in enumerate(((26, -25), (27.2, -25.4), (28.6, -24.8), (34.6, -25.4), (35.4, -24.2))): table(x - .5, x + .5, y - .3, y + .3, S); (i % 2) and table(x - .5, x + .5, y - .3, y + .3, S + .76)
box((33, -19.2, S), (36.6, -18.7, S + 2.0), 'rust', big=True, hard=True); box((24.2, -26.7, S), (25, -26, S + 1.7), 'wood', hard=True)
# ---- Assembly hall ----
box((-37, 19, 0), (-20.8, 27, 1.1), 'wood', big=True, skip='und', tile=(3, 1.1)); quad([(-37, 19, 1.1), (-20.8, 19, 1.1), (-20.8, 27, 1.1), (-37, 27, 1.1)], [(0, 0), (5.4, 0), (5.4, 2.7), (0, 2.7)], 'wood'); solid((-37, 19, 0), (-20.8, 27, 1.1)); box((-37, 18.9, 1.0), (-20.8, 19, 1.12), 'brass', big=True); quad([(-20.8, 18.99, 0), (-37, 18.99, 0), (-37, 18.99, 1.0), (-20.8, 18.99, 1.0)][::-1] if False else [(-37, 18.99, 0), (-20.8, 18.99, 0), (-20.8, 18.99, 1.0), (-37, 18.99, 1.0)], [PLAIN['brass']] * 4, 'plain')
for x in (-35.4, -23.4): [box((x - .9, 19 - .42 * (2 - k), 0), (x + .9, 19 - .42 * (1 - k), .37 * (k + 1)), 'wood', hard=True) for k in range(2)]
wall('x', -20.8, 19.3, 27, 0, H, -1, 'cream', T, [(23.4, 26.6, 1.1, 4.2)], thick=.3, back=('navy', T)); box((-20.4, 23.6, 0), (-19.7, 26.4, .55), 'wood', hard=True)
wall('y', 19.3, -37, -20.8, 6.9, H, -1, 'cream', T, thick=.2, back=CREAM)
def drape(x, X, y, z, Z, n):  # red cloth in folds, seen from both sides
    X_ = np.linspace(x, X, n * 2 + 1); Y_ = [y + (.16 if i % 2 else -.02) for i in range(len(X_))]
    for a, b, c, d in zip(X_, X_[1:], Y_, Y_[1:]): quad([(a, c, z), (b, d, z), (b, d, Z), (a, c, Z)], [PLAIN['velvet']] * 4, 'plain'); quad([(b, d + .02, z), (a, c + .02, z), (a, c + .02, Z), (b, d + .02, Z)], [PLAIN['velvet']] * 4, 'plain')
drape(-37, -33.2, 19.7, 1.12, 7.0, 7); drape(-24.6, -20.8, 19.7, 1.12, 7.0, 7); drape(-37, -20.8, 19.5, 6.0, 7.2, 24); drape(-37, -20.8, 26.6, 1.12, 7.6, 26); box((-37, 19.42, 5.94), (-20.8, 19.50, 6.04), 'amber')
box((-29.3, 20.6, 1.1), (-28.5, 21.2, 2.25), 'wood', hard=True); box((-29.4, 20.5, 2.25), (-28.4, 21.25, 2.31), 'rust'); picture((-28.9, 20.62, 1.75), .5, .5, 'y', -1, 'signs', (.0, .875, .25, 1.), frame='brass')
for y in (6.0, 7.6, 9.2, 10.8):
    for x0 in (-32.6, -26.4): [chair(x0 + i * .72, y, 0, 1) for i in range(6)]; solid((x0 - .24, y - .21, .38), (x0 + 3.84, y + .21, .49)); solid((x0 - .24, y - .23, .49), (x0 + 3.84, y - .15, .96))
for x, y in ((-33.5, -4.7), (-20.5, -4.7), (-33.5, 5.5), (-20.5, 5.5), (-33.5, 17.8), (-20.5, 17.8)): box((x - .16, y - .16, 0), (x + .16, y + .16, 4.05), 'cream', hard=True)
panels((-31, -27, -23), (0, 5, 10, 15), H, w=1.8, d=.9); panels((-31, -23), (-7,), 4.05); panels((-18.8, -35.2), (0, 6, 12), 4.05); [turned((x, 20.4, 5.7), [(0, 0), (.16, .02), (.12, .3)], 'light', 10, glow=9) for x in (-32, -29, -26)]
# ---- Gym ----
# A whole court, 22 by 12.6: its edge, half way, the ring in the middle; at each end a painted key, its ring and the long arc.
def paint(x, X, y, Y, stuff='ivory', z=.008): quad([(x, y, z), (X, y, z), (X, Y, z), (x, Y, z)], [PLAIN[stuff]] * 4, 'plain')
def arc(x, y, r, a, b, n, w=.08):
    for i in range(n): s, t = a + (b - a) * i / n, a + (b - a) * (i + 1) / n; quad([(x + cos(s) * r, y + sin(s) * r, .008), (x + cos(s) * (r + w), y + sin(s) * (r + w), .008), (x + cos(t) * (r + w), y + sin(t) * (r + w), .008), (x + cos(t) * r, y + sin(t) * r, .008)], [PLAIN['ivory']] * 4, 'plain')
COURT = (20, 32.6, -5.3, 16.7); MID = 26.3
for q in ((20, 32.6, -5.3, -5.22), (20, 32.6, 16.62, 16.7), (20, 20.08, -5.22, 16.62), (32.52, 32.6, -5.22, 16.62), (20.08, 32.52, 5.66, 5.74)): paint(*q)
arc(MID, 5.7, 1.75, 0, 2 * pi, 28)
for e, f, ring in ((-5.22, 1, -3.65), (16.62, -1, 15.05)):  # which end, which way into the court
    far = e + f * 5.4; lo, hi = sorted((e, far)); paint(24.08, 28.52, lo, hi, 'leather', .004); [paint(x, x + .08, lo, hi) for x in (24, 28.52)]; paint(24.08, 28.52, *sorted((far, far - f * .08)))
    arc(MID, far, 1.75, 0 if f > 0 else pi, pi if f > 0 else 2 * pi, 14); arc(MID, ring, 5.4, 0 if f > 0 else pi, pi if f > 0 else 2 * pi, 30); [paint(x, x + .08, *sorted((e, ring))) for x in (MID - 5.48, MID + 5.4)]
def hoop(x, y, face):  # its board against y, the ring in front
    b = sorted((y, y + face * .06)); box((x - .95, b[0], 2.95), (x + .95, b[1], 4.05), 'ivory', big=True, hard=True); f = y + face * .068; [box((x + a, min(f, f + face * .004), c), (x + A_, max(f, f + face * .004), d), 'black') for a, A_, c, d in ((-.32, .32, 3.12, 3.17), (-.32, .32, 3.58, 3.63), (-.32, -.27, 3.12, 3.63), (.27, .32, 3.12, 3.63))]
    c = (x, y + face * .55); [quad([(c[0] + cos(s) * r, c[1] + sin(s) * r, 3.0 + p), (c[0] + cos(t) * r, c[1] + sin(t) * r, 3.0 + p), (c[0] + cos(t) * R, c[1] + sin(t) * R, 3.0 + q), (c[0] + cos(s) * R, c[1] + sin(s) * R, 3.0 + q)], [PLAIN['amber']] * 4, 'plain', False, .5) for i in range(14) for s, t in ((2 * pi * i / 14, 2 * pi * (i + 1) / 14),) for r, R, p, q in ((.40, .44, .02, 0), (.44, .40, 0, -.02), (.40, .36, -.02, 0), (.36, .40, 0, .02))]
    [solid((c[0] + cos(t) * .41 - .06, c[1] + sin(t) * .41 - .06, 2.98), (c[0] + cos(t) * .41 + .06, c[1] + sin(t) * .41 + .06, 3.03)) for t in np.arange(8) * pi / 4]
    for i in range(10): t, w = 2 * pi * i / 10, 2 * pi * (i + .5) / 10; limb((c[0] + cos(t) * .39, c[1] + sin(t) * .39, 2.99), (c[0] + cos(w) * .27, c[1] + sin(w) * .27, 2.55), .009, .009, 3, 'ivory'); limb((c[0] + cos(t) * .39, c[1] + sin(t) * .39, 2.99), (c[0] + cos(w - .63) * .27, c[1] + sin(w - .63) * .27, 2.55), .009, .009, 3, 'ivory')
for y, face, back in ((15.6, -1, 17), (-4.2, 1, -5.6)):  # out over the court on two arms
    hoop(MID, y, face); [box((MID + a - .05, min(y, back), z), (MID + a + .05, max(y, back), z + .1), 'black', hard=True) for a in (-.5, .5) for z in (3.15, 3.75)]; box((MID - .10, min(y + face * .06, y + face * .15), 2.96), (MID + .10, max(y + face * .06, y + face * .15), 3.10), 'amber')
box((17, 1.2, 5.75), (17.12, 5.8, 7.45), 'black', big=True); [box((17, *p), (17.16, *q), 'brass') for p, q in (((1.1, 5.65), (5.9, 5.75)), ((1.1, 7.45), (5.9, 7.55)), ((1.1, 5.75), (1.2, 7.45)), ((5.8, 5.75), (5.9, 7.45)))]  # the score, written by the game
for k in range(5): x = 37 - .85 * (5 - k); box((x, 0, 0), (37 if k == 4 else x + .85, 12, .45 * (k + 1)), 'wood', big=True, skip='dn' if False else 'd'); solid((x, 0, 0), (37, 12, .45 * (k + 1))); box((x - .02, 0, .45 * (k + 1) - .07), (x, 12, .45 * (k + 1)), 'brass')
for y, c in ((-3, 'velvet'), (3.5, 'leather'), (10, 'jade'), (15.4, 'amber')): box((36.86, y - .6, 5.6), (36.94, y + .6, 7.8), c, big=True); box((36.84, y - .7, 7.8), (36.96, y + .7, 7.88), 'wood')
panels((20, 24.5, 29, 33.5), (-2, 4, 10, 15), H, w=1.8, d=.9); panels((22, 32), (-7.2,), 4.05); [box((x - .16, -5.9, 0), (x + .16, -5.58, 4.05), 'cream', hard=True) for x in (20, 34)]
# ---- Pool ----
panels((19, 27, 36), (18.4, 26), S, glow=2.5); [box((20 + a, y, -.02), (20 + b, y + .28, .03), 'leather') for a, b in ((0, 15),) for y in (19.34, 24.98)]; [box((x, 19.34, -.02), (x + .28, 25.26, .03), 'leather') for x in (19.74, 34.98)]; window(24, 27, 0, 'y', -1); window(31, 27, 0, 'y', -1); bench(28, 33, 17.75, 0); box((36.1, 21.6, .55), (36.9, 23, .62), 'ivory', hard=True); box((35.0, 22, .5), (36.4, 22.6, .56), 'ivory'); solid((34.7, 22, .45), (36.4, 22.6, .56)); sign(7, (28, 27, 2.6), 'y', -1, 2.2)
for x in (20.5, 34.5): [limb((x + (a - .25), 19.62, .9), (x + (a - .25), 19.62, -1.2), .025, .025, 6, 'chrome') for a in (0, .5)]; [box((x - .25, 19.6, h), (x + .25, 19.68, h + .04), 'chrome') for h in (.3, -.1, -.5)]
# ---- Library ----
for x, X, y in ((2.4, 8.6, 17), (11, 14.6, 17), (-.2, 4.4, 19.5), (7.4, 13.8, 19.5), (2.6, 6.6, 22), (9.4, 14, 22)): shelf(x, X, y)
for i, h in enumerate((3.3, 2.2, 1.1)): shelf(.95 + i * 1.25, .95 + i * 1.25 + 1.2, 15.4, h=h, d=1.1)  # like steps, up to the deck
bookwall(27, 1.5, 15, 'y', -1); bookwall(27, 2, 15.5, 'y', -1, S); bookwall(-2.65, 23.8, 26.9, 'x', 1, S, 2.0)
for x in (3.2, 9.4): table(x, x + 3.2, 25.1, 26.0, 0, stuff='wood'); [tablelamp(x + a, 25.55, .76) for a in (.7, 2.5)]; [chair(x + a, 24.7, 0, 1, 'wood') for a in (.8, 2.4)]
table(9, 12, 24.6, 25.5, S, stuff='wood'); tablelamp(10.5, 25.05, S + .76); bench(4, 7, 25.8, S)
for x, y in ((5.5, 18.2), (12, 18.2), (5, 20.8), (11.5, 20.8)): box((x - .008, y - .008, 5.0), (x + .008, y + .008, H), 'black'); turned((x, y, 4.6), [(.44, 0), (.38, .16), (.1, .32), (0, .33)], 'deep', 16); turned((x, y, 4.6), [(0, 0), (.40, .01)], 'light', 16, glow=8)
panels((-1, 5, 11), (25.4,), 4.05, glow=2)
# ---- Canteen ----
for y in (17.0, 20.0): table(-13.4, -7.4, y - .4, y + .4, 0, stuff='ivory'); [bench(-13.2, -7.6, y + a, 0) for a in (-.75, .75)]
box((-15, 23.6, 0), (-5.6, 24.4, .95), 'cream', big=True, hard=True, skip='d'); box((-15.1, 23.5, .95), (-5.5, 24.5, 1.02), 'chrome', big=True); solid((-15.1, 23.5, .95), (-5.5, 24.5, 1.02)); [turned((x, 24, 1.02), [(.22, 0), (.30, .16), (.32, .17), (0, .12)], c, 12) for x, c in ((-13.6, 'chrome'), (-12.4, 'chrome'), (-8, 'chrome'))]; box((-16.6, 26.2, 0), (-4, 26.95, .9), 'cream', big=True, hard=True, skip='d'); box((-16.6, 26.15, .9), (-4, 26.95, .96), 'marble', big=True)
[turned((x, 26.55, .96), [(.24, 0), (.27, .05), (.27, .40), (.1, .48), (0, .5)], c, 14, hard=.24) for x, c in ((-14.6, 'chrome'), (-13.6, 'amber'), (-6.6, 'chrome'))]; box((-15, 26.65, 2.0), (-5, 26.98, 2.06), 'wood'); [turned((x, 26.8, 2.06), [(.08, 0), (.10, .08), (.10, .24), (0, .25)], ['amber', 'velvet', 'leather'][i % 3], 9) for i, x in enumerate(np.arange(-14.6, -5.2, .9))]; panels((-14, -10, -6), (17, 21, 25), 4.05)
# ---- Staff room ----
bigdesk(-10, 23.6, S, 'y'); tablelamp(-10.8, 23.6, S + .86); box((-10.35, 24.6, S), (-9.65, 25.2, S + .5), 'wood', hard=True); box((-10.35, 25.1, S + .5), (-9.65, 25.25, S + 1.5), 'velvet'); bookwall(27, -15.6, -11.6, 'y', -1, S); bookwall(27, -8.4, -4.4, 'y', -1, S); picture((-10, 27, S + 2.5), 1.6, 1.6, 'y', -1, 'boards', BOARD(MAP), frame='wood'); table(-14.6, -11.6, 17.2, 18.4, S, stuff='wood'); [chair(x, y, S, f, 'wood') for x in (-14, -12.2) for y, f in ((16.8, 1), (18.8, -1))]; box((-5.4, 15.0, S), (-3.5, 15.9, S + .45), 'velvet', hard=True); box((-5.4, 14.6, S + .3), (-3.5, 15.0, S + 1.0), 'velvet', hard=True); picture((-3, 24.6, S + 1.9), 2.0, 1.5, 'x', -1, 'boards', BOARD(NOTES), frame='wood'); panels((-13, -7), (17, 22), H)
# ---- Walks round the courtyard ----
[panel(s * 14.5, y, 4.05, glow=2.5) for s in (-1, 1) for y in (-6, 0, 11.5)]; [panel(x, 11.5, z, glow=2.5) for x in (-8, 0, 8) for z in (4.05, H)]; [panel(s * 14.5, y, H, glow=2.5) for s in (-1, 1) for y in (-5, 4)]
bench(-3, 3, 13.5, 0); [picture((s * 6.5 - 1, 14, S + 1.9), 1.9, 1.4, 'y', -1, 'boards', BOARD(NOTES), frame='wood') for s in (1,)]
for s in (-1, 1): box((s * 12.62 - .2, -.5, 0), (s * 12.62 + .2, .5, .95), 'marble', hard=True); turned((s * 12.62, 0, .95), [(.18, 0), (.2, .02), (.16, .02), (.1, -.03)], 'chrome', 12)  # drinking water
# ---- The banyan in its courtyard ----
for i in range(12): a, b = 2 * pi * i / 12, 2 * pi * (i + 1) / 12; f = lambda t, r, z: (cos(t) * r, sin(t) * r, z); quad([f(a, 3.0, 0), f(b, 3.0, 0), f(b, 3.0, .5), f(a, 3.0, .5)], [PLAIN['brick']] * 4, 'plain'); quad([f(a, 3.0, .5), f(b, 3.0, .5), f(b, 2.5, .5), f(a, 2.5, .5)], [PLAIN['ivory']] * 4, 'plain'); quad([f(a, 2.5, .47), f(b, 2.5, .47), (0, 0, .47), (0, 0, .47)], [PLAIN['rust']] * 4, 'plain')
for w, d in ((2.85, 1.2), (1.2, 2.85), (2.15, 2.15)): solid((-w, -d, 0), (w, d, .49))
r_ = np.random.default_rng(4)
for i in range(7): t = 2 * pi * i / 7; limb((cos(t) * 1.15, sin(t) * 1.15, .4), (cos(t + .5) * .52, sin(t + .5) * .52, 2.6), .42, .40, 8); limb((cos(t + .5) * .52, sin(t + .5) * .52, 2.6), (cos(t + .9) * .5, sin(t + .9) * .5, 5.2), .40, .36, 8)
solid((-.95, -.95, .4), (.95, .95, 5.2))
LIMBS = [((0, 0, 4.9), (-10.6, .4, 6.0), .42, .20), ((0, 0, 4.9), (10.4, -.5, 6.2), .42, .20), ((0, 0, 5.0), (.5, 7.6, 6.4), .38, .20), ((0, 0, 5.0), (-.6, -7.4, 6.6), .38, .20), ((0, 0, 5.1), (-6.4, 5.4, 7.4), .34, .16), ((0, 0, 5.1), (6.6, 5.2, 7.2), .34, .16), ((0, 0, 5.1), (6.2, -5.4, 7.5), .34, .16), ((0, 0, 5.1), (-6.4, -5.2, 7.2), .34, .16)]
for n, (p, q, r, R) in enumerate(LIMBS):
    limb(p, q, r, R, 7); p, q = v(*p), v(*q)
    if n < 4: [solid(np.minimum(p + (q - p) * a, p + (q - p) * b) - v(.22, .22, .15), np.maximum(p + (q - p) * a, p + (q - p) * b) + v(.22, .22, .12)) for a, b in zip(np.linspace(.08, .9, 9), np.linspace(.17, 1, 9))]
    for t in (.45, .72, .95): c = p + (q - p) * t; clump(c[0] + r_.uniform(-.5, .5), c[1] + r_.uniform(-.5, .5), c[2] + 1.0 + r_.uniform(0, .7), r_.uniform(1.3, 1.9))
    for t in (.36, .58, .8):
        c = p + (q - p) * t
        for k in range(3):  # roots in loose bunches: some reach the ground, the rest still hang
            top = c + v(*r_.uniform(-.32, .32, 2), -.05); knee = top + v(*r_.uniform(-.16, .16, 2), -(c[2]) * r_.uniform(.4, .6)); foot = v(*(knee[:2] + r_.uniform(-.16, .16, 2)), 0); w = r_.uniform(.03, .06) * (1.7 if k == 0 else 1)
            limb(knee, top, w, w * .8, 5); (k == 0 or r_.random() < .3) and limb(foot, knee, w * 1.5, w, 5)
        solid((c[0] - .16, c[1] - .16, 0), (c[0] + .16, c[1] + .16, c[2] - .2)) if t < .8 else None
[clump(x, y, z, r) for x, y, z, r in ((0, 0, 8.6, 2.6), (1.8, 1.6, 7.9, 1.9), (-1.9, -1.4, 8.0, 2.0), (1.6, -1.9, 8.1, 1.8), (-1.6, 1.9, 7.8, 1.8))]
# ---- The roof's edge, the night, and what keeps everybody in ----
for a, b, c, d in ((-12.4, 12.4, 8.98, 9.35), (-12.4, 12.4, -9.35, -8.98), (-12.35, -11.98, -9, 9), (11.98, 12.35, -9, 9)): box((a, c, H - .02), (b, d, H + .7), 'cream', big=True); box((a, c, H + .7), (b, d, H + .78), 'brick')
for a, b, c, d in ((-12.4, 12.4, 9, 9.4), (-12.4, 12.4, -9.4, -9), (-12.4, -12, -9, 9), (12, 12.4, -9, 9)): solid((a, c, H), (b, d, 12.4))
solid((-12.4, -9.4, 12.2), (12.4, 9.4, 12.6)); R_ = 50
for p, q in (((-R_, R_), (R_, R_)), ((R_, R_), (R_, -R_)), ((R_, -R_), (-R_, -R_)), ((-R_, -R_), (-R_, R_))): quad([(*p, 9), (*q, 9), (*q, 44), (*p, 44)], [(0, 0), (3, 0), (3, 1), (0, 1)], 'sky', False, .9)
quad([(-R_, R_, 44), (R_, R_, 44), (R_, -R_, 44), (-R_, -R_, 44)], [(0, 0), (2, 0), (2, 2), (0, 2)], 'sky', False, .9)
for i in range(14): a, b = 2 * pi * i / 14, 2 * pi * (i + 1) / 14; f = lambda t: (-14 + cos(t) * 2.2, 24 + sin(t) * 2.2, 43); quad([(-14, 24, 43), f((a + b) / 2 + .2), f(b + .2), f(b + .2)][::-1] if False else [(-14, 24, 43), f(b), f((a + b) / 2), f(a)], [PLAIN['ivory']] * 4, 'plain', False, 3.)
print('pieces', len(WALLS), len(THINGS), 'triangles', 2 * (len(WALLS) + len(THINGS)), 'solids', len(SOLID))
PLACE = 'school'; FINE = 4096; PARTS = 8; LOW = (-37.5, -27.5, -.25); DIM = (75, 55, 11)
ROOM = lambda c: np.select([(c[:, 1] > -9.2) & (c[:, 0] < -16.8), (c[:, 1] > -9.2) & (c[:, 0] > 16.8), (c[:, 1] <= -9.2) & (c[:, 2] < 4.02) & (c[:, 0] < 0), (c[:, 1] <= -9.2) & (c[:, 2] < 4.02), (c[:, 1] <= -9.2) & (c[:, 0] < 0), c[:, 1] <= -9.2, c[:, 1] > 13.8], range(7), 7)
DAY, SOFT, WARM, MOON, POOL, EMBER = (1, .95, .86), (1, .90, .74), (1, .80, .54), (.52, .66, 1), (.50, 1, .84), (1, .16, .10)
LIGHTS = [((x, -12, 3.95), (17, 3), 300, DAY) for x in (-28, -9.5, 9.5, 28)] + [((x, -12, 8.7), (17, 3), 280, DAY) for x in (-28, -9.5)] + [((x, y, 3.95), (10, 8), 420, SOFT) for x, y in ((-30, -21), (-15, -21), (15, -21))] + [((30, -21, 3.95), (10, 8), 380, DAY)] + [((x, -21, 8.7), (10, 8), 420, SOFT) for x in (-30, -15)] + [((0, -21, 8.6), (9, 9), 520, SOFT)]
LIGHTS += [((-27, 7, 8.7), (14, 20), 1500, SOFT), ((-29, 23, 6.6), (12, 4), 520, WARM), ((-27, -7, 3.95), (18, 3), 130, SOFT), ((-18.8, 23, 8.6), (2, 6), 90, SOFT), ((27, 4, 8.7), (16, 20), 1700, DAY), ((27, -7.2, 3.95), (18, 2.5), 130, DAY), ((27, 18.4, 4.3), (18, 1.6), 150, POOL), ((27, 26, 4.3), (18, 1.4), 150, POOL), ((27.5, 22.3, -.7), (14, 5), 420, POOL, (pi, 0, 0))]
LIGHTS += [((7, 18.5, 8.6), (16, 8), 620, WARM), ((7, 25.2, 3.95), (16, 2.5), 90, WARM), ((-10, 20.5, 3.95), (11, 10), 420, SOFT), ((-10, 20.5, 8.7), (11, 10), 420, SOFT), ((0, 0, 30), (20, 14), 5200, MOON)] + [((s * 14.4, 0, z), (3, 15), 130, SOFT) for s in (-1, 1) for z in (3.95, 8.7)] + [((0, 11.6, z), (26, 3), 190, SOFT) for z in (3.95, 8.7)] + [((x, y, 8.3), (.6, .6), 50, EMBER) for x, y in ((11, -12), (34.5, -12), (30, -16.4))] + [((15, -20, 8.6), (9, 8), 60, MOON), ((30, -21, 8.6), (9, 8), 50, MOON), ((22, -12, 8.7), (20, 2), 40, MOON)]
LOOKS = [q for i, q in enumerate((((-34, -12, 1.5), (10, -12, 1.4)), ((0, -26, 1.6), (0, -9, 3.4)), ((-11.4, -8.2, 1.6), (4, 5, 4.6)), ((-27, -7.6, 1.6), (-27, 22, 3.4)), ((-29, 24, 2.6), (-26, -6, 4)), ((19, -4.5, 1.6), (33, 14, 2.6)), ((36, 26, 2.2), (20, 19, .4)), ((1.2, 24.6, 1.5), (14, 15, 2.2)), ((15.6, 26, 5.8), (0, 15, 2.6)), ((-16, 15.4, 1.6), (-6, 26, 1.2)), ((-21.6, -16.4, 1.6), (-8, -24, 1.5)), ((24, -16.2, 1.7), (36, -26, 1.0)), ((8.4, -11, 5.9), (36, -12.6, 5.6)), ((21.6, -16.2, 6.1), (9, -25, 4.8)), ((-4, 15.4, 6), (-14, 26, 5)), ((-14, 12.6, 6.1), (8, -8, 5)), ((-24.6, -16.4, 6), (-36, -26, 5)), ((-24.2, -16.5, 1.6), (-36.5, -25.5, 1)), ((26.3, 3.0, 1.7), (26.3, 16.5, 2.4)), ((34.5, 3, 3.6), (17, 5.5, 2.4)))) if len(A) < 4 or str(i) in A[3].split(',')]
run('light.py')
