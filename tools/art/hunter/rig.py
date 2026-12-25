# The game's version of a body: joints, how the skin follows them, faces, teeth, eyes and lids, at three levels of detail.
# Run by human.py with "rig". Writes <who>.bytes, read by HunterBodies.cs. Every joint rests unturned, so the game can
# work out each one from where it is and which way it points.
import struct
big = who == 'monster'; S = 2.35 if big else 1.0
down = lambda a: (a[0], a[1], a[2] - LOW)
if big: TORSO = [down(q) for q in ((0, -.02, .90), (0, .00, 1.14), (0, -.02, 1.40), (0, -.09, 1.68), (0, .08, 1.95), (0, .26, 2.08))]; ARM = [(.22, -.09, 1.29), (.430, -.09, 1.270), (.800, -.320, .760), (.835, .190, .160)]; PALM = ((.835, .215, .105), (.03, 1, -.12), (0, -.12, -1), .400, .0420, CLAW); LIP = lambda x: 1.975 - LOW + .110 * np.clip(x / .20, 0, 1)**2; LIPW, LIPY, HINGE = .205, .40, down((0, .26, 2.02)); TIP = down((0, .42, 2.46))
else: TORSO = [down(q) for q in ((0, .006, .33), (0, .006, .43), (0, .006, .54), (0, .008, .65), (0, .012, .75), (0, .010, .83))]; ARM = [(.09, -.008, .562), (.182, -.010, .562), (.375, -.092, .325), (.410, .082, .074)]; PALM = ((.410, .098, .052), (.04, 1, -.10), (0, -.10, -1), .175, .0290, TWO); LIP = lambda x: .818 - LOW + .006 * np.cos(x * 30); LIPW, LIPY, HINGE = .102, .07, down((0, .0, .850)); TIP = down((0, .0, 1.15))
ARC = rope if 0 else None
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
bones = []; where = {}
def bone(name, at, parent): where[name] = len(bones); bones.append((name, np.array(at, float), where.get(parent, -1)))
for i, n in enumerate(('Hips', 'Belly', 'Waist', 'Chest', 'Neck', 'Head')): bone(n, TORSO[i], ('', 'Hips', 'Belly', 'Waist', 'Chest', 'Neck')[i])
bone('Crown', TIP, 'Head'); bone('Jaw', HINGE, 'Head')
mid = lambda a, b, t=.5: tuple(np.array(a) * (1 - t) + np.array(b) * t)
def finger_joints(x, reach, splay):
    w, f, n, size, _, _ = PALM; f = unit(f); n = unit(np.array(n) - f * np.dot(n, f)); s = np.cross(f, -n); s = s if s[0] > 0 else -s; at = lambda a, b, c: tuple(np.array(w) + (f * a + s * b + n * c) * size)
    return [at(.40, x, -.01), at(.40 + (reach - .40) * .42, x + splay * .3, -.045), at(.40 + (reach - .40) * .75, x + splay * .62, -.015), at(reach, x + splay, .05)], [at(.12, -.13, .03), at(.36, -.33, .09), at(.58, -.40, .10)]
FING = [finger_joints(*q)[0] for q in PALM[5]]; THUMB = finger_joints(*PALM[5][0])[1]
elbow_up, elbow_lo = mid(ARM[1], ARM[2]), mid(ARM[2], ARM[3])
if not big: elbow_up, elbow_lo = (.305, -.082, .452), (.396, -.004, .190)
for side, sg in (('R', 1), ('L', -1)):
    q = lambda p: (p[0] * sg, p[1], p[2]); eye = q(EYE)
    for n in ('Eye', 'LidUp', 'LidLow'): bone(n + side, eye, 'Head')
    chain = [('Clav', ARM[0], 'Chest'), ('Up', ARM[1], 'Clav'), ('Up2', elbow_up, 'Up'), ('Fore', ARM[2], 'Up2'), ('Fore2', elbow_lo, 'Fore'), ('Hand', ARM[3], 'Fore2')]
    for n, p, par in chain: bone(n + side, q(p), par if par == 'Chest' else par + side)
    for i, f in enumerate(FING):
        for j, p in enumerate(f): bone(f'F{i}{"abce"[j]}{side}', q(p), ('Hand' if j == 0 else f'F{i}{"abce"[j - 1]}') + side)
    for j, p in enumerate(THUMB): bone(f'T{"abe"[j]}{side}', q(p), ('Hand' if j == 0 else f'T{"abe"[j - 1]}') + side)
nb = len(bones)
def along(P, line):  # how far along a line of joints, counted in joints, and how far from it
    best = np.full(len(P), 9e9); s = np.zeros(len(P))
    for i, (a, b) in enumerate(zip(line, line[1:])):
        a, b = np.array(a), np.array(b); ab = b - a; t = np.clip((P - a) @ ab / (ab @ ab), 0 if i else -1, 1 if i < len(line) - 2 else 2); d = np.linalg.norm(P - a - np.clip(t, 0, 1)[:, None] * ab, axis=1); m = d < best; best[m] = d[m]; s[m] = i + t[m]
    return s, best
def chain(P, line, names, soft=.5):  # each joint owns the stretch after it, melting into the next round the joint
    s, _ = along(P, line); W = np.zeros((len(P), nb)); n = len(names)
    for i in range(n):
        up = sm(i - soft, i + soft, s) if i else 1.0; down = 1 - sm(i + 1 - soft, i + 1 + soft, s) if i < n - 1 else 1.0; W[:, where[names[i]]] += up * down
    return W / W.sum(1, keepdims=True)
def weights(P):
    A = np.c_[np.abs(P[:, 0]), P[:, 1:]]; x = A[:, 0]; right = P[:, 0] >= 0
    W = chain(P, TORSO + [TIP], ('Hips', 'Belly', 'Waist', 'Chest', 'Neck', 'Head'), .55)
    # the jaw: hard along the lips, soft from their corners to the ears and down to the throat
    out_ = np.clip(x - LIPW, 0, 1); under = LIP(x) - P[:, 2]; wide = .003 * S + out_ * 1.6; depth = .150 * S
    j = sm(-wide, wide, under) * (1 - sm(depth * .55, depth, under)) * sm(HINGE[1], HINGE[1] + .10 * S, P[:, 1]) * (1 - sm(0, .06 * S, out_)); W *= (1 - j)[:, None]; W[:, where['Jaw']] += j
    line = [ARM[0], ARM[1], elbow_up, ARM[2], elbow_lo, ARM[3], PALM[0]]
    s, d = along(A, line); rad = np.interp(s, [0, 1, 3, 5, 7], [.10, .085, .080, .070, .068]) * S * (.72 if big else 1); torso_s, torso_d = along(A, TORSO + [TIP]); trad = np.interp(torso_s, [0, 1, 2, 3, 4, 5, 6], [.12, .165, .18, .185, .15, .16, .17]) * S * (1 if not big else .9)
    k = .034 * S; m = 1 / (1 + np.exp(np.clip(((d - rad) - (torso_d - trad)) / k, -30, 30))) * sm(ARM[0][0] * .55, ARM[1][0], x)
    m = np.maximum(m, (x > ARM[2][0] * .72) & (P[:, 2] < ARM[1][2])); headish = sm(TORSO[4][2], TORSO[5][2] + .01, P[:, 2]) * (x < ARM[1][0] * 1.15); m = m * (1 - headish)
    for side, sel in (('R', right), ('L', ~right)):
        if not sel.any(): continue
        Q = A[sel]; names = [n + side for n in ('Clav', 'Up', 'Up2', 'Fore', 'Fore2', 'Hand')]; H = chain(Q, line, names, .5)
        rays = [(f'F{i}', f) for i, f in enumerate(FING)] + [('T', THUMB)]; w, f = np.array(PALM[0]), unit(PALM[1]); D = []; C = []
        for n, r in rays:
            t, dist = along(Q, r); D.append(dist); seg = [n + c + side for c in 'abce'[:len(r) - 1]] if n != 'T' else ['Ta' + side, 'Tb' + side]
            c = np.zeros((len(Q), nb)); own = [names[-1]] + seg
            for i in range(len(own)):  # the palm, then each piece of the finger
                up = sm(i - 1 - .35, i - 1 + .35, t) if i else 1.0; dn = 1 - sm(i - .35, i + .35, t) if i < len(own) - 1 else 1.0; c[:, where[own[i]]] = up * dn
            C.append(c / np.maximum(c.sum(1, keepdims=True), 1e-6))
        D = np.array(D); g = np.exp(-(D - D.min(0)) / (.012 * S)); g /= g.sum(0); F_ = sum(a[:, None] * c for a, c in zip(g, C)); reach = (Q - w) @ f / PALM[3]; hold = sm(.08, .30, reach)[:, None]; H = H * (1 - hold) + F_ * hold
        W[sel] = W[sel] * (1 - m[sel])[:, None] + H * m[sel][:, None]
    return W
E0 = np.array(EYE)
SHAPES = 12
def faces(P, W):  # moves of the skin: smile, frown, brows up, brows down and in, lips round, cheeks out, worry, sneer, squeezed eyes, lips pulled wide, mouth to one side, tongue out
    x = np.abs(P[:, 0]); sg = np.sign(P[:, 0]); y, z = P[:, 1], P[:, 2]; o = np.zeros((SHAPES, len(P), 3)); front = sm(LIPY - .03 * S, LIPY + .05 * S, y); g = lambda *q: np.exp(-sum(((a - b) / (c * S))**2 for a, b, c in q))
    corner = g((x, LIPW * .95, .040), (z, LIP(np.array([LIPW]))[0], .032)) * front; middle = g((x, 0, .055), (z, LIP(np.array([0.]))[0], .040)) * front
    o[0] = np.c_[sg * corner * .016, -corner * .014, corner * .034 - middle * .006]; o[1] = np.c_[-sg * corner * .004, corner * 0, -corner * .044 + middle * .014]
    r = np.linalg.norm(np.c_[x, y, z] - E0, axis=1); top = np.exp(-((r - ER * 1.15) / (.034 * S))**2) * sm(-.2 * ER, ER, z - E0[2]) * sm(E0[1] - .10 * S, E0[1] + .02 * S, y); inner = 1 - sm(0, E0[0] * 1.4, x)
    o[2] = np.c_[x * 0, top * 0, top * .030]; o[3] = np.c_[-sg * top * inner * .010, top * .012, -top * (.012 + .026 * inner)]
    lips = np.exp(-((z - LIP(x)) / (.034 * S))**2) * (x < LIPW * 1.25) * front; o[4] = np.c_[-P[:, 0] * lips * .50 / S, lips * .026, (z - LIP(x)) * lips * .25 / S]
    puff = g((x, LIPW * 1.0, .045), (z, LIP(np.array([LIPW]))[0] - .012 * S, .045)) * front; o[5] = np.c_[sg * puff * .030, puff * .012, puff * 0]
    above, below = sm(-.004, .010, (z - LIP(x)) / S), sm(-.004, .010, (LIP(x) - z) / S)
    o[6] = np.c_[-sg * top * inner * .006, top * inner * .008, top * (.034 * inner - .016 * (1 - inner))]                                      # worry: the inner ends of the brows go up
    fang = g((x, LIPW * .55, .050), (z, LIP(np.array([LIPW * .55]))[0], .046)) * front; o[7] = np.c_[x * 0, fang * above * .008, fang * (above * .026 - below * .012)]   # a sneer bares the teeth
    cheek = g((x, E0[0] * 1.05, .050), (z, E0[2] - ER * 1.75, .036)) * sm(E0[1] - .12 * S, E0[1], y); o[8] = np.c_[sg * cheek * .006, cheek * .016, cheek * .030 - top * .016]   # eyes squeezed between cheek and brow
    o[9] = np.c_[sg * corner * .026, -corner * .006, -corner * .014 - lips * below * .010 + lips * above * .004]                               # lips pulled wide and flat
    o[10] = np.c_[lips * .024 + corner * .006, lips * 0, corner * np.where(sg > 0, .026, -.010)]                                                # all to one side
    return (o * S).astype(F)
def grad(fn, P, e):
    n = np.stack([fn(P + v(*(e if i == k else 0 for i in range(3)))) - fn(P - v(*(e if i == k else 0 for i in range(3)))) for k in range(3)], 1); return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-9)
def shade(P, N): return np.clip(1 - sum(.62**i * np.clip(h - whole((P + N * h).astype(F), False), 0, h) / h for i, h in enumerate(np.array((.015, .035, .08, .16)) * S)) * .52, .12, 1)
def sphere(r, n, half=None):  # verts, normals, faces; half: keep the part that way
    import bmesh; b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=n, v_segments=max(6, n * 2 // 3), radius=r)
    if half is not None: bmesh.ops.bisect_plane(b, geom=b.verts[:] + b.edges[:] + b.faces[:], plane_co=(0, 0, 0), plane_no=half, clear_inner=True)
    bmesh.ops.triangulate(b, faces=b.faces); b.verts.index_update(); V = np.array([q.co[:] for q in b.verts]); f = np.array([[a.index for a in q.verts] for q in b.faces]); b.free(); return V, V / np.linalg.norm(V, axis=1, keepdims=True), f
# ---- colour: r open to the light, g bare skin, b how long the fur is, a what it is
KIND = dict(skin=0.0, eye=.2, lid=.4, mouth=.6, tooth=.8, tongue=1.0)
pts, quads = skin(whole, *box); base = mesh('Body', pts, quads); modify(base, 'SMOOTH', factor=.4, iterations=1); print('skin', len(pts))
levels = []
for lod, (tris, round_, teeth) in enumerate(((17000, 24, 1), (5200, 14, 1), (1500, 8, 0))):
    o = base.copy(); o.data = base.data.copy(); bpy.context.scene.collection.objects.link(o)
    if lod == 0:  # keep the face and hands finer than the rest
        g = o.vertex_groups.new(name='fine'); P = np.array([q.co[:] for q in o.data.vertices]); face = np.exp(-((np.linalg.norm(P - (0, EYE[1], EYE[2] - .06 * S), axis=1)) / (.17 * S))**2); hand_ = np.exp(-(np.minimum(np.linalg.norm(np.c_[np.abs(P[:, 0]), P[:, 1:]] - (np.array(PALM[0]) + unit(PALM[1]) * PALM[3] * .6), axis=1), 9) / (.17 * S))**2)
        patch = np.exp(-(bare(P) / (.022 * S))**2) * (P[:, 2] < TORSO[4][2]) * (np.abs(P[:, 0]) < .2 * S)
        for i, k in enumerate(np.maximum(np.maximum(face, hand_ * .6), patch)): g.add([i], float(k), 'REPLACE')
        thin(o, tris, vertex_group='fine', invert_vertex_group=True, vertex_group_factor=2.0)
    else: thin(o, tris)
    modify(o, 'TRIANGULATE'); P = np.array([q.co[:] for q in o.data.vertices], F); T = np.array([list(q.vertices) for q in o.data.polygons]); N = grad(whole, P, .004 * S).astype(F)
    fn = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); flip = (fn * N[T].mean(1)).sum(1) < 0; print('lod', lod, len(P), len(T), 'turned', int(flip.sum()))
    W = weights(P.astype(float)); H = faces(P, W); b_ = bare(P); hidden = whole(P, False) < -.0045 * S; slit = hidden & (np.abs(P[:, 2] - LIP(np.abs(P[:, 0]))) < .06 * S) & (np.abs(P[:, 0]) < LIPW * 1.05) & (P[:, 1] > LIPY + .03 * S)
    far = np.clip((ARM[2][2] - P[:, 2]) / (ARM[2][2] * .8), 0, 1) * (np.abs(P[:, 0]) > ARM[1][0] * 1.3); long_ = np.clip(1 - .65 * far, 0, 1) * np.clip(b_ / (.05 * S), .15, 1)
    claw = np.zeros(len(P))
    if big: f_ = unit(PALM[1]); n_ = unit(np.array(PALM[2]) - f_ * np.dot(PALM[2], f_)); s_ = np.cross(f_, -n_); s_ = s_ if s_[0] > 0 else -s_; R_ = np.c_[np.abs(P[:, 0]), P[:, 1:]] - PALM[0]; a_, c_ = R_ @ f_ / PALM[3], R_ @ s_ / PALM[3]; claw = np.maximum(sm(.995, 1.03, a_), sm(.595, .63, a_) * (c_ < -.33)); long_ = long_ * (1 - claw)   # dark and bare
    C = np.c_[shade(P, N), (1 - sm(-.003 * S, .003 * S, b_)) * (1 - claw), long_, np.where(slit, KIND['mouth'], 0)]; U = np.zeros((len(P), 2))
    X = dict(p=[], n=[], c=[], w=[], h=[], u=[], f=[]); count_ = [0]
    def extra(V, Nn, f, bone_, kind, uv=None, ao=1.0, out_=None):
        w = np.zeros((len(V), nb)); w[:, where[bone_]] = 1
        for k_, q in zip('pncwuf', (V, Nn, np.c_[np.full(len(V), ao), np.ones(len(V)), np.zeros(len(V)), np.full(len(V), KIND[kind])], w, uv if uv is not None else np.zeros((len(V), 2)), f + count_[0])): X[k_].append(q)
        h_ = np.zeros((SHAPES, len(V), 3))
        for shape_, by_ in (out_ or {}).items(): h_[shape_] = by_
        X['h'].append(h_); count_[0] += len(V)
    for side, sg in (('R', 1), ('L', -1)):
        c = E0 * (sg, 1, 1); g = unit(GAZE) * (sg, 1, 1); R_ = np.asarray(turn(g), float); r = ER if not big else ER * 1.5
        V, Nn, f = sphere(r, round_); V2 = V[:, [0, 2, 1]] * (1, 1, -1); extra(V2 @ R_.T + c, V2 @ R_.T / r, f, 'Eye' + side, 'eye', uv=np.c_[V2[:, 0] / r * (1 if V2 is not None else 1), V2[:, 2] / r] * np.where(V2[:, 1:2] > 0, 1, 9))
        if not big and lod < 2:
            for n, h in (('LidUp', (0, 0, 1)), ('LidLow', (0, 0, -1))): V, Nn, f = sphere(ER * 1.065, round_, h); extra(V + c, Nn, f, n + side, 'lid')
        if not big and lod < 2:  # thick brows that do most of the talking: up, down, and the inner ends up when afraid
            V, Nn, f = sphere(1, 14); t_ = V[:, 0:1]; at_ = np.array(E0) * (sg, 1, 1) + (0, ER * .92, ER * 1.22); inner = .5 - .5 * t_ * sg; V_ = V * np.c_[t_ * 0 + ER * .98, t_ * 0 + ER * .30, ER * (.27 + .06 * inner)] - np.c_[t_ * 0, t_**2 * ER * .30, t_**2 * ER * .20] + at_; o_ = t_ * 0
            extra(V_, Nn, f, 'Head', 'skin', ao=.75, out_={2: np.c_[o_, o_ - .006, o_ + .046], 3: np.c_[-sg * inner * .010, o_ + .004, .010 - .046 * inner], 6: np.c_[-sg * inner * .006, o_, -.026 + .070 * inner], 8: np.c_[o_, o_, o_ - .016]}); X['c'][-1][:, 1] = 0
    if big and teeth:
        for up in (1, -1):
            for i in range(13):
                xx = -.180 + i * .030; yy = .50 + .150 * (1 - (xx / .235)**2)**.5 - .034 - abs(xx) * .10; h = (.075 if i % 3 else .105) * (1 - abs(xx) * 2.6); a = np.linspace(0, 2 * np.pi, 7)[:-1]; z0 = LIP(np.array([abs(xx)]))[0] + up * (.040 - abs(xx) * .10)
                V = np.r_[np.c_[xx + np.cos(a) * .0165, yy + np.sin(a) * .0165, np.full(6, z0)], [[xx, yy, z0 - up * h]]]; extra(V, unit((0, 1, 0)) * np.ones((7, 1)) * .6 + np.r_[np.c_[np.cos(a), np.sin(a), a * 0], [[0, 0, -up]]] * .8, np.array([[k, (k + 1) % 6, 6] for k in range(6)])[:, ::up], 'Head' if up > 0 else 'Jaw', 'tooth')
    if not big and lod < 2:  # two rows of small square teeth and a tongue
        for up in (1, -1):
            n = 9; xs = np.linspace(-.080, .080, n); ys = LIPY + .104 - (xs / .10)**2 * .030; z0 = .815 - LOW + up * .016; V = np.r_[np.c_[xs, ys, np.full(n, z0)], np.c_[xs, ys - .004, np.full(n, z0 - up * .038)]]; f = np.array([t for i in range(n - 1) for t in ((i, i + 1, n + i), (i + 1, n + i + 1, n + i))]); f = np.r_[f, f[:, ::-1]]; extra(V, np.tile((0, 1., 0), (2 * n, 1)), f, 'Head' if up > 0 else 'Jaw', 'tooth', out_={4: np.c_[-V[:, 0] * .55, V[:, 0] * 0, V[:, 0] * 0], 10: np.c_[V[:, 0] * 0 + .018, V[:, 0] * 0, V[:, 0] * .12]})
        V, Nn, f = sphere(1, 12); t_ = V[:, 1:2] * .5 + .5; extra(V * (.050, .062, .012) + (0, .098, .798 - LOW), Nn, f, 'Jaw', 'tongue', out_={11: np.c_[t_ * 0, t_ * .080, -t_**2 * .052]})
    if big and lod < 2:  # a long tongue behind the teeth
        V, Nn, f = sphere(1, 12); t_ = V[:, 1:2] * .5 + .5; extra(V * (.085, .150, .026) + (0, .455, 1.962 - LOW), Nn, f, 'Jaw', 'tongue', out_={11: np.c_[t_ * 0, t_ * .210, -t_**2 * .170]})
    q = {k_: np.concatenate(a, 1 if k_ == 'h' else 0) for k_, a in X.items()}; n0 = len(P); T[flip] = T[flip][:, ::-1]
    levels.append(dict(p=np.r_[P, q['p']], n=np.r_[N, q['n']], c=np.r_[C, q['c']], w=np.r_[W, q['w']], u=np.r_[U, q['u']], h=np.concatenate([H, q['h']], 1), skin=T, extra=q['f'] + n0))
Yup = lambda a: np.asarray(a)[..., [0, 2, 1]].astype('<f4')  # Unity: y up, z forward; faces turn over
with open(f'{out}/{who}.bytes', 'wb') as fh:
    put = lambda f_, *a: fh.write(struct.pack('<' + f_, *a)); put('ii', nb, len(levels))
    for n, p, par in bones: fh.write(n.encode().ljust(8, b'\0')); put('i', par); fh.write(Yup(p).tobytes())
    put('4f', *[float(a) for a in Yup(E0)], ER)
    for L in levels:
        order = np.argsort(-L['w'], 1)[:, :4]; w = np.take_along_axis(L['w'], order, 1); w /= w.sum(1, keepdims=True); put('iii', len(L['p']), len(L['skin']), len(L['extra']))
        for a in (Yup(L['p']), Yup(L['n']), L['c'].astype('<f4'), L['u'].astype('<f4'), order.astype('<i4'), w.astype('<f4'), Yup(L['h']), L['extra'][:, ::-1].astype('<i4'), L['skin'][:, ::-1].astype('<i4')): fh.write(a.tobytes())
        print('level', len(L['p']), len(L['skin']) + len(L['extra']))
print('joints', nb, 'bytes', os.path.getsize(f'{out}/{who}.bytes'))
