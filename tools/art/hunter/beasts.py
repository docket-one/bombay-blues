# The rest of what somebody can die of in Hunter Inbound: the thing in the flooded pit, a present, Bhalu's ears; and what each monster wears. Our own shapes.
#   blender -b --python beasts.py -- <folder> [pictures]     writes beasts.bytes, read by HunterProps.cs
import sys, os, struct; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sculpt import *
args = sys.argv[sys.argv.index('--') + 1:]; out = args[0]; os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
unit = lambda a: np.array(a, float) / np.linalg.norm(a)
def fan(P, a, b, tip, thick):  # a fin: a flat triangle with round edges
    a, b, tip = (np.array(p, float) for p in (a, b, tip)); n = unit(np.cross(b - a, tip - a)); q = P - a; h = np.abs(q @ n); mid = (a + b + tip) / 3; d = np.full(len(P), -9.)
    for p, r in ((a, b), (b, tip), (tip, a)):
        e = unit(np.cross(r - p, n)); e = e if (mid - p) @ e < 0 else -e; d = np.maximum(d, (P - p) @ e)
    return np.where(d > 0, np.hypot(d, h), np.maximum(d * .5, h)) - thick * (1 - .5 * np.clip((P - (a + b) / 2) @ unit(tip - (a + b) / 2) / np.linalg.norm(tip - (a + b) / 2), 0, 1))
HIDE, PALE, GILL, GUM, TOOTH, EYE, SCAR = (.075, .135, .130), (.46, .48, .40), (.12, .010, .012), (.34, .020, .024), (.78, .72, .52), (.90, .86, .62), (.40, .22, .20)
BODY = [(0, -.95, .02, .075, .11), (0, -.60, .03, .17, .21), (0, -.10, .01, .30, .33), (0, .35, .01, .34, .33), (0, .70, .04, .30, .25), (0, 1.0, .08, .20, .15), (0, 1.17, .10, .09, .07)]
arc = lambda n, wide, long, y, z, a=78: [(wide * np.sin(t), y + long * np.cos(t), z) for t in np.radians(np.linspace(-a, a, n))]
hinge = np.array((0, .53, -.12)); mouth = lambda P: ell(P, (0, .82, -.17), (.245, .37, .155))
def hide(P):
    d = tube(P, BODY); d = smin(d, fan(P, (0, -.22, .26), (0, .26, .28), (0, -.30, .66), .030), .05)
    for s in (-1, 1): d = smin(d, fan(P, (s * .27, .06, -.12), (s * .27, .36, -.10), (s * .74, -.10, -.34), .028), .05)
    for s in (-1, 1): d = smin(d, ell(P, (s * .20, .74, .20), (.10, .15, .06)), .05)     # a heavy brow
    for i, y in enumerate((.18, .26, .34, .42)): d = smax(d, -np.minimum(*[ell(P, (s * (.345 - .004 * i), y, -.02), (.06, .012, .13)) for s in (-1, 1)]), .012)
    return smax(d, -mouth(P), .02)
def shade(P):  # dark above, pale below, blotches, an old wound
    k = np.clip(.5 + (P[:, 2] + .07 + .03 * np.sin(P[:, 1] * 11) + .02 * np.sin(P[:, 0] * 17 + P[:, 1] * 5)) / .09, 0, 1)[:, None]; b = .75 + .35 * np.sin(P[:, 1] * 9 + 3 * np.sin(P[:, 0] * 8)) * np.sin(P[:, 2] * 13 + P[:, 1] * 6)
    c = (np.array(PALE) * (1 - k) + np.array(HIDE) * k) * b[:, None]; inside = mouth(P) < .012; c[inside] = GUM
    slit = np.min([np.abs(P[:, 1] - y) for y in (.18, .26, .34, .42)], 0) < .012; c[slit & (np.abs(P[:, 0]) > .22) & (np.abs(P[:, 2] + .02) < .12)] = GILL
    w = rope(P, [(.10, .55, .29), (.24, .62, .24), (.31, .50, .12)], [.018, .026, .012], 12) < .012; c[w] = SCAR; return c
def teeth(P, row, up, big):  # ragged: no two alike
    r = np.random.default_rng(5); d = np.full(len(P), 9.)
    for x, y, z in row: h = big * r.uniform(.65, 1.25); d = np.minimum(d, cone(P, (x, y, z), (x * .90 + r.uniform(-.015, .015), y - .02, z + up * h), .020, .002))
    return d
jawbone = lambda P: smax(smax(ell(P, (0, .80, -.19), (.27, .37, .15)), -ell(P, (0, .80, -.12), (.215, .335, .13)), .02), P[:, 2] + .175, .02)
EYES = lambda P: np.minimum(*[ell(P, (s * .272, .76, .118), (.058, .058, .058)) for s in (-1, 1)]); PUPIL = lambda P: np.minimum(*[ell(P, (s * .318, .782, .118), (.018, .024, .040)) for s in (-1, 1)])
def stick(P, a, b, r): a, b = np.array(a, float), np.array(b, float); w = unit(b - a); q = P - (a + b) / 2; y = q @ w; return smax(np.linalg.norm(q - np.outer(y, w), axis=1) - r, np.abs(y) - np.linalg.norm(b - a) / 2, .006)
RED, PAPER, BOW, FUSE, SPARK, BROWN, CREAM = (.62, .035, .020), (.70, .58, .36), (.85, .55, .03), (.10, .09, .08), (1.6, .75, .10), (.16, .075, .030), (.62, .44, .26)
three = [(.036 * np.cos(a), .036 * np.sin(a)) for a in np.radians((90, 210, 330))]
# What each of the seven wears, so that they are told apart by their outline. The head's joint is the middle; the skull is about (0, .10, .13), half .27 wide, .30 deep, .32 high with its fur.
SK, SR = (0, .10, .13), (.262, .285, .305); shell = lambda P, more=0.: ell(P, SK, tuple(r + more for r in SR)); lean = lambda P, about, deg, axis=1: tilt(P, about, deg, axis)
def tilt(P, about, deg, axis):  # P seen from a thing that leans
    a, b = [(1, 2), (0, 2), (0, 1)][axis]; q = P - np.array(about); t = np.radians(deg); o = q.copy(); o[:, a] = q[:, a] * np.cos(t) + q[:, b] * np.sin(t); o[:, b] = -q[:, a] * np.sin(t) + q[:, b] * np.cos(t); return o + np.array(about)
def drum(P, a, b, r, soft=.008): a, b = np.array(a, float), np.array(b, float); w = unit(b - a); q = P - (a + b) / 2; y = q @ w; return smax(np.linalg.norm(q - np.outer(y, w), axis=1) - r, np.abs(y) - np.linalg.norm(b - a) / 2, soft)
IRON, BRASS, LENS, LEATHER, BONE, ROOT, NAVY, SAIL, BLACK, YELLOW, LAMP, SILK, HAIRS = (.10, .10, .11), (.55, .34, .08), (.05, .75, .30), (.12, .055, .025), (.62, .54, .38), (.20, .13, .08), (.025, .05, .16), (.62, .60, .52), (.012, .012, .016), (.72, .42, .02), (2.2, 1.7, .8), (.46, .015, .03), (.020, .022, .035)
eyeglass = [((s * .100, .315, .275), unit((s * .18, .80, .42))) for s in (-1, 1)]
horn = lambda P, s, n: rope(P, [(s * .17, .06, .33), (s * .33, .05, .42), (s * .45, .10, .55), (s * .40, .20, .72)][:n], [.082, .068, .046, .010][:n] if n == 4 else [.082, .070, .058], 26)
strand = np.random.default_rng(8); LOCKS = []
for i in range(30):  # long wet hair, down the sides and the back, two locks across the face
    t = np.radians(np.linspace(-52, 232, 28)[i] if i < 28 else (70, 112)[i - 28]); side, back = np.cos(t), -np.sin(t); k = strand.uniform(.92, 1.06); low = strand.uniform(-.62, -.34) if i < 28 else -.02
    LOCKS.append([(side * .05, .08 + back * .05, .455), (side * .215 * k, .09 + back * .23 * k, .36), (side * .305 * k, .10 + back * .335 * k, .13), (side * .315 * k, .09 + back * .34 * k, low * .45), (side * .29 * k + strand.uniform(-.03, .03), .08 + back * .32 * k, low)])
hat = lambda P: tilt(P, (0, .06, .40), -9, 1)
# name, joint it turns about, its shapes with their colours, triangles, fineness, box
PARTS = [
    ('Body', (0, 0, 0), [(hide, shade), (lambda P: teeth(P, arc(17, .205, .315, .82, -.045), -1, .095), TOOTH), (EYES, EYE), (PUPIL, (.01, .01, .01))], 5200, .011, ((-.85, -1.1, -.55), (.85, 1.3, .75))),
    ('Jaw', hinge, [(jawbone, lambda P: np.where((ell(P, (0, .80, -.12), (.215, .335, .13)) < .014)[:, None], GUM, PALE)), (lambda P: teeth(P, arc(15, .235, .335, .80, -.185, 72), 1, .085), TOOTH), (lambda P: ell(P, (0, .74, -.235), (.11, .20, .035)), (.42, .07, .09))], 2200, .008, ((-.35, .35, -.42), (.35, 1.25, -.02))),
    ('Tail', (0, -.90, .02), [(lambda P: smin(smin(tube(P, [(0, -.84, .02, .080, .115), (0, -1.05, .03, .055, .08), (0, -1.26, .05, .03, .06)], 12), fan(P, (0, -1.10, .02), (0, -1.30, .02), (0, -1.66, .52), .024), .05), fan(P, (0, -1.12, .04), (0, -1.28, .04), (0, -1.48, -.30), .022), .05), shade)], 900, .010, ((-.2, -1.8, -.5), (.2, -.75, .7))),
    ('Stick', (0, 0, 0), [(lambda P: np.min([stick(P, (x, y, -.13), (x, y, .13), .034) for x, y in three], 0), RED), (lambda P: np.min([stick(P, (x, y, s * .128), (x, y, s * .138), .0345) for x, y in three for s in (-1, 1)], 0), PAPER),
        (lambda P: np.maximum(np.min([stick(P, (x, y, -.03), (x, y, .03), .040) for x, y in three], 0), np.abs(P[:, 2]) - .028), BOW), (lambda P: np.min([np.hypot(np.hypot(P[:, 0] - s * .055, (P[:, 2] - .03) * 1.3) - .040, P[:, 1] - .078) - .013 for s in (-1, 1)] + [ell(P, (0, .080, .02), (.022, .02, .022))], 0), BOW),
        (lambda P: rope(P, [(0, 0, .12), (.01, 0, .19), (.05, .01, .23), (.06, .02, .28)], [.008] * 4, 14), FUSE), (lambda P: ell(P, (.06, .02, .29), (.020, .020, .024)), SPARK)], 1500, .005, ((-.14, -.14, -.18), (.14, .14, .36))),
    ('Goggles', (0, 0, 0), [(lambda P: smax(np.abs(shell(P, .035)) - .012, smax(np.abs(P[:, 2] - .245 - .10 * (P[:, 1] - .1)) - .030, -np.min([drum(P, np.array(c) - n * .2, np.array(c) + n * .2, .085) for c, n in eyeglass], 0), .004), .006), LEATHER), (lambda P: np.min([smax(drum(P, np.array(c) - n * .05, np.array(c) + n * .045, .092), -drum(P, np.array(c) + n * .02, np.array(c) + n * .09, .070), .006) for c, n in eyeglass] + [drum(P, (-.03, .335, .28), (.03, .335, .28), .018)], 0), BRASS), (lambda P: np.min([drum(P, np.array(c), np.array(c) + n * .026, .074) for c, n in eyeglass], 0), LENS)], 1400, .007, ((-.36, -.25, .1), (.36, .5, .46))),
    ('Horns', (0, 0, 0), [(lambda P: np.minimum(horn(P, 1, 4) + .004 * np.sin(np.linalg.norm(P - np.array((.17, .06, .33)), axis=1) * 120), smax(horn(P, -1, 3), P[:, 2] - .50 + .5 * (P[:, 0] + .40) + .02 * np.sin(P[:, 1] * 90), .006)), lambda P: (lambda k: np.array(ROOT) * (1 - k) + np.array(BONE) * k)(np.clip((np.abs(P[:, 0]) - .18) / .16, 0, 1)[:, None]))], 1400, .008, ((-.6, -.12, .2), (.6, .34, .82))),
    ('Cap', (0, 0, 0), [(lambda P: ell(tilt(P, (0, .06, .40), 11, 1), (0, .04, .475), (.315, .325, .085)), SAIL), (lambda P: drum(tilt(P, (0, .06, .40), 11, 1), (0, .07, .36), (0, .06, .455), .268), NAVY), (lambda P: ell(tilt(tilt(P, (0, .06, .40), 11, 1), (0, .30, .37), -16, 0), (0, .37, .37), (.20, .13, .016)), BLACK), (lambda P: drum(tilt(P, (0, .06, .40), 11, 1), (0, .32, .425), (0, .352, .425), .040), BRASS)], 1200, .008, ((-.42, -.36, .2), (.42, .58, .65))),
    ('Helmet', (0, 0, 0), [(lambda P: np.minimum(smax(shell(P, .055), .255 - P[:, 2], .01), smax(np.abs(shell(P, .070)) - .034, np.abs(P[:, 2] - .262) - .011, .006)), YELLOW), (lambda P: smax(shell(P, .078), smax(.27 - P[:, 2], np.abs(P[:, 0]) - .026, .01), .01), YELLOW), (lambda P: drum(P, (0, .30, .36), (0, .43, .36), .078), IRON), (lambda P: ell(P, (0, .425, .36), (.062, .022, .062)), LAMP)], 1400, .008, ((-.42, -.32, .2), (.42, .52, .58))),
    ('Hair', (0, 0, 0), [(lambda P: np.min([rope(P, q, [.030, .042, .036, .026, .006], 18) for q in LOCKS], 0), lambda P: np.array(HAIRS) * (1 + .8 * np.sin(np.arctan2(P[:, 0], P[:, 1] - .1) * 34))[:, None])], 2600, .011, ((-.48, -.42, -.75), (.48, .55, .55))),
    ('Topper', (0, 0, 0), [(lambda P: np.minimum(drum(hat(P), (0, .06, .39), (0, .04, .80), .185 + .10 * np.clip(hat(P)[:, 2] - .45, 0, .4)), smax(ell(hat(P), (0, .06, .385 + 0), (.36, .38, .05)), np.abs(hat(P)[:, 2] - .385 - .35 * hat(P)[:, 0]**2) - .012, .008)), BLACK), (lambda P: smax(drum(hat(P), (0, .06, .41), (0, .06, .485), .200), -(hat(P)[:, 2] - .41), .004), SILK), (lambda P: drum(hat(P), (.10, .20, .44), (.13, .245, .44), .038), BRASS)], 1500, .009, ((-.5, -.42, .22), (.5, .55, .95))),
    ('Ears', (0, 0, 0), [(lambda P: np.minimum(*[smax(ell(P, (s * .235, -.05, .305), (.125, .055, .125)), -ell(P, (s * .240, .02, .310), (.085, .045, .085)), .015) for s in (-1, 1)]), lambda P: np.where(np.minimum(*[ell(P, (s * .240, .02, .310), (.090, .055, .090)) for s in (-1, 1)])[:, None] < .006, CREAM, BROWN))], 900, .008, ((-.45, -.2, .1), (.45, .15, .5))),
]
with open(f'{out}/beasts.bytes', 'wb') as fh:
    put = lambda f_, *a: fh.write(struct.pack('<' + f_, *a)); put('i', len(PARTS))
    for n, (name, pivot, shapes, tris, fine, box) in enumerate(PARTS):
        whole = lambda P: np.min([f(P) for f, _ in shapes], 0).astype(F); pts, quads = skin(whole, *box, fine, 5); o = mesh(name, pts, quads); modify(o, 'DECIMATE', ratio=min(1, tris / count(o))); modify(o, 'TRIANGULATE')
        P = np.array([q.co[:] for q in o.data.vertices], F); T = np.array([list(q.vertices) for q in o.data.polygons]); D = np.stack([f(P) for f, _ in shapes], 1); e = .003
        G = np.stack([whole(P + v(*(e if i == k else 0 for i in range(3)))) - whole(P - v(*(e if i == k else 0 for i in range(3)))) for k in range(3)], 1); G /= np.linalg.norm(G, axis=1, keepdims=True) + 1e-9
        flip = (np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]) * G[T].mean(1)).sum(1) < 0; T[flip] = T[flip][:, ::-1]
        dark = np.clip(1 - sum(.6**i * np.clip(h - whole((P + G * h).astype(F)), 0, h) / h for i, h in enumerate((.02, .05, .11))) * .45, .2, 1); C = np.zeros((len(P), 3)); near = D.argmin(1)
        for i, (_, c) in enumerate(shapes): C[near == i] = (c(P) if callable(c) else np.tile(c, (len(P), 1)))[near == i]
        C *= dark[:, None]
        S = lambda a: np.asarray(a)[..., [0, 2, 1]].astype('<f4'); fh.write(name.encode().ljust(8, b'\0')); fh.write(S(np.array(pivot, float)).tobytes()); put('ii', len(P), len(T))     # Unity: y up, z forward
        for a in (S(P - np.array(pivot, F)), S(G), C.astype('<f4'), T[:, ::-1].astype('<i4')): fh.write(a.tobytes())
        print('beast', name, len(P), len(T))
        m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .35; a = o.data.color_attributes.new('c', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.c_[C, np.ones(len(C))].astype(F).ravel()); t = m.node_tree.nodes.new('ShaderNodeAttribute'); t.attribute_name = 'c'; m.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color']); o.data.materials.append(m)
        for q in o.data.polygons: q.use_smooth = True
        o.location = {'Stick': (1.3, .6, .4), 'Ears': (1.3, -.2, .3), 'Goggles': (-1.2, 2.2, 0), 'Horns': (0, 2.2, 0), 'Cap': (1.2, 2.2, 0), 'Helmet': (-1.2, 3.4, 0), 'Hair': (0, 3.4, .8), 'Topper': (1.2, 3.4, 0)}.get(name, (0, 0, .9))
        if name == 'Jaw':
            from mathutils import Matrix, Vector
            h = Vector(hinge); o.data.transform(Matrix.Translation(h) @ Matrix.Rotation(np.radians(-40), 4, 'X') @ Matrix.Translation(-h))
if 'pictures' in args: look(out, 'worn', (0, 2.8, .4), [((0, 7.6, 2.2), 45, None)], (1300, 800), 24); look(out, 'beasts', (0, 0, .9), [((2.6, 2.8, 1.5), 42, (.2, .1, .9)), ((.9, 3.0, .6), 60, (0, .6, .85))], (1100, 750), 24)
