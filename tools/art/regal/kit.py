# What all of Hunter Inbound's places are put together from. A place sets NAMES (its sixteen pictures) and runs this.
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
    box((x - .29, y - .22, z + .30), (x + .29, y + .26, z + .42), 'velvet'); box((x - .29, y - .30, z + .38), (x + .29, y - .20, z + .92), 'velvet'); box((x - .25, y - .33, z + .30), (x + .25, y - .30, z + .90), 'wood', skip='n'); box((x - .29, y - .335, z + .90), (x + .29, y - .20, z + .95), 'brass')
    box((x - .345, y - .28, z), (x - .295, y + .20, z + .56), 'wood', skip='d')
def rows(x0, n, y, z): [seat(x0 + i * .69, y, z) for i in range(n)]; e = x0 + (n - 1) * .69; box((e + .295, y - .28, z), (e + .345, y + .20, z + .56), 'wood', skip='d'); solid((x0 - .34, y - .32, z + .30), (e + .34, y + .24, z + .43)); solid((x0 - .34, y - .34, z + .43), (e + .34, y - .20, z + .96)); box((e + .345, y - .1, z + .30), (e + .36, y + .04, z + .44), 'light', glow=2)
def rail(a, b, z, h=.85):  # brass over jade fins, along x or y
    a, b = v(*a), v(*b); L = np.linalg.norm(b - a); u = (b - a) / L; w = v(.05, .05); lo, hi = np.minimum(a, b) - w, np.maximum(a, b) + w; box((*lo, z + h - .09), (*hi, z + h), 'brass'); box((*lo, z), (*hi, z + .07), 'brass'); solid((*lo, z), (*hi, z + h))
    for t in np.arange(.45, L, .9): c = a + u * t; box((*(c - .025), z + .07), (*(c + .025), z + h - .09), 'brass', skip='ud')
def stairs(x, X, y, Y, z, Z, n=22):
    for i in range(n): a, b = y + (Y - y) * i / n, y + (Y - y) * (i + 1) / n; h, H = z + (Z - z) * i / n, z + (Z - z) * (i + 1) / n; quad([(x, a, H), (X, a, H), (X, b, H), (x, b, H)], [(x / 3, a / 3), (X / 3, a / 3), (X / 3, b / 3), (x / 3, b / 3)], 'carpet'); quad([(x, a, h), (X, a, h), (X, a, H), (x, a, H)], [PLAIN['marble']] * 4, 'plain'); box((x, a - .02, H - .03), (X, a + .02, H + .012), 'brass')
    for q, f in ((x, -1), (X, 1)): P = [(q, y, z), (q, Y, z), (q, Y, Z)]; P = P if f > 0 else P[::-1]; quad(P + [P[-1]], [PLAIN['jade']] * 4, 'plain')
    RAMPS.append([x, X, y, Y, z, Z])
def climb(x, X, y, Y, z, Z, back=False, n=18, rails=(True, True), tread='boards', riser='rust', flank='wood'):  # wide steps; back: it rises towards the road; rails: at which of its two sides
    f = (lambda p: (x + X - p[0], y + Y - p[1], p[2])) if back else (lambda p: p)
    for i in range(n):
        a, b = y + (Y - y) * i / n, y + (Y - y) * (i + 1) / n; h, H = z + (Z - z) * i / n, z + (Z - z) * (i + 1) / n
        quad([f(p) for p in ((x, a, H), (X, a, H), (X, b, H), (x, b, H))], [(0, i / 4), (1, i / 4), (1, i / 4 + .2), (0, i / 4 + .2)], tread); quad([f(p) for p in ((x, a, h), (X, a, h), (X, a, H), (x, a, H))], [PLAIN[riser]] * 4, 'plain')
    for q, s in ((x, -1), (X, 1)): P = [(q, y, z), (q, Y, z), (q, Y, Z)]; P = P if s > 0 else P[::-1]; P = [f(p) for p in P]; quad(P + [P[-1]], [PLAIN[flank]] * 4, 'plain')
    P = [f(p) for p in ((x, Y, Z - .3), (X, Y, Z - .3), (X, y, z - .3), (x, y, z - .3))]; quad(P, [PLAIN['cream']] * 4, 'plain')
    RAMPS.append([x, X, y, Y, Z, z] if back else [x, X, y, Y, z, Z])
    for e in [e for e, r in zip((x + .05, X - .05), rails) if r]:  # a hand rail that slopes with it
        C = [[f((e + a, q, k + .64 + b)) for a, b in ((-.05, 0), (.05, 0), (.05, .1), (-.05, .1))] for q, k in ((y, z), (Y, Z))]; [quad([C[0][i], C[0][j], C[1][j], C[1][i]][::-1], [PLAIN['wood']] * 4, 'plain', False) for i, j in ((0, 1), (1, 2), (2, 3), (3, 0))]
        for i in range(10): t = (i + .5) / 10; w = (Y - y) / 20; c = f((e, y + (Y - y) * t, z + (Z - z) * t)); box((c[0] - .025, c[1] - .025, c[2]), (c[0] + .025, c[1] + .025, c[2] + .64), 'brass'); solid((c[0] - .05, c[1] - w, c[2]), (c[0] + .05, c[1] + w, c[2] + .76))
