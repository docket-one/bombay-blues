# The monsters' tools, one each: you know a monster by its right arm from across the hall. Our own shapes; made to fit the monster in human.py.
#   blender -b --python tools.py -- <folder> [pictures]     writes tools.bytes, read by HunterBodies.cs
import sys, os, struct; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sculpt import *
args = sys.argv[sys.argv.index('--') + 1:]; out = args[0]; os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
unit = lambda a: np.array(a, float) / np.linalg.norm(a)
ELBOW, WRIST = np.array((.800, -.320, .760)), np.array((.835, .190, .160)); MID = (ELBOW + WRIST) / 2; U = unit(WRIST - ELBOW); N = unit(np.array((0, 1, 0)) - U * U[1]); X = np.cross(U, N); X = X if X[0] > 0 else -X
on = lambda along, up=0, side=0: tuple(ELBOW + (WRIST - ELBOW) * along + N * up + X * side)     # a place on the forearm: 0 elbow .. 1 wrist, over it, beside it
STEEL, DARK, BRASS, RED, WOOD, BONE, ROPE = (.42, .44, .47), (.10, .10, .11), (.62, .40, .11), (.52, .07, .04), (.27, .13, .05), (.16, .13, .11), (.46, .36, .22)
def rod(P, a, b, r, flat=.012):  # a cylinder with soft edges
    a, b = np.array(a, float), np.array(b, float); w = unit(b - a); q = P - (a + b) / 2; y = q @ w; x = np.linalg.norm(q - np.outer(y, w), axis=1); return smax(x - r, np.abs(y) - np.linalg.norm(b - a) / 2, flat)
def ring(P, c, axis, R, r):
    w = unit(axis); q = P - np.array(c); y = q @ w; x = np.linalg.norm(q - np.outer(y, w), axis=1); return np.hypot(x - R, y) - r
def disc(P, c, axis, R, thick, teeth, deep):  # a round blade
    w = unit(axis); q = P - np.array(c); y = q @ w; f = q - np.outer(y, w); s = unit(np.cross(w, (0, 0, 1))); a = np.arctan2(f @ np.cross(w, s), f @ s); return np.maximum(np.linalg.norm(f, axis=1) - R - deep * (a / 6.2832 * teeth % 1), np.abs(y) - thick)
def bell(P, pts, radii, wall):  # a horn: hollow at the wide end
    d = rope(P, pts, radii, 40); a, b = np.array(pts[-2]), np.array(pts[-1]); w = unit(b - a); d = np.maximum(d, (P - b) @ w); return smax(d, -np.maximum(rope(P, pts, [max(.004, r - wall) for r in radii], 40), -((P - np.array(pts[0])) @ w - .02)), .006)
HAND = ((.835, .215, .105), (.03, 1, -.12), (0, -.12, -1), .400)
def tip(x, reach, splay):
    w, f, n, size = HAND; f = unit(f); n = unit(np.array(n) - f * np.dot(n, f)); s = np.cross(f, -n); s = s if s[0] > 0 else -s; return np.array(w) + (f * reach + s * (x + splay) + n * .05) * size
def nail(at): a = np.array(at); return lambda P: rope(P, [tuple(a + (0, -.02, .012)), tuple(a + (0, .16, .050)), tuple(a + (0, .36, .040)), tuple(a + (0, .56, -.040))], [.020, .019, .013, .003], 18)
clasp = lambda t: (lambda P: ring(P, on(t), U, .128, .016), BRASS)
SAW = tuple(np.array(on(1.02, .235)) + (0, .02, .0)); TIPS = [tip(-.120, 1.0, -.08), tip(.115, .96, .12)]
# name, joint it hangs on, on both arms, spins about this axis (or none) at its pivot, the shapes with their colours, triangles
PARTS = [
    ('Tinker', 'Fore2', 0, None, [(lambda P: smin(rod(P, on(.10, .165), on(.62, .165), .080), rod(P, on(.62, .165), on(.72, .165), .055), .03), RED), (lambda P: rod(P, on(.02, .165), on(.10, .165), .060), DARK), clasp(.22), clasp(.58),
        (lambda P: cone(P, on(.66, .165), SAW, .034, .026), STEEL), (lambda P: rod(P, np.array(SAW) - X * .040, np.array(SAW) + X * .040, .042), BRASS), (lambda P: rope(P, [on(.06, .23), on(.30, .275), on(.60, .235)], [.012, .012, .012], 12), DARK)], 1700),
    ('Tinker', 'Fore2', 0, X, [(lambda P: disc(P, SAW, X, .185, .010, 22, .020), STEEL), (lambda P: rod(P, np.array(SAW) - X * .016, np.array(SAW) + X * .016, .085, .004), DARK)], 1300),
    ('Crusher', 'Hand', 0, None, [(lambda P: smax(rod(P, (.585, .27, .225), (1.085, .27, .225), .215, .035), -np.minimum(rod(P, (.55, .27, .225), (.605, .27, .225), .165), rod(P, (1.065, .27, .225), (1.12, .27, .225), .165)), .01), STEEL),
        (lambda P: np.minimum(ring(P, (.665, .27, .225), (1, 0, 0), .212, .018), ring(P, (1.005, .27, .225), (1, 0, 0), .212, .018)), BRASS), (lambda P: cone(P, (.832, .13, .24), (.835, .27, .235), .100, .125), DARK)], 1500),
    ('Hook', 'Fore2', 0, None, [(lambda P: rod(P, on(.42, .190, -.105), on(.42, .190, .105), .072), ROPE), (lambda P: np.minimum(rod(P, on(.42, .190, -.125), on(.42, .190, -.100), .112), rod(P, on(.42, .190, .100), on(.42, .190, .125), .112)), RED),
        (lambda P: np.min([ring(P, on(.42, .190, s), X, .074, .013) for s in np.linspace(-.085, .085, 8)], 0), ROPE), clasp(.28), clasp(.56), (lambda P: rope(P, [on(.50, .24), on(.78, .175), on(.98, .085)], [.012] * 3, 12), ROPE)], 1900),
    ('Hook', 'Hand', 0, None, [(lambda P: rope(P, [(.835, .16, .185), (.835, .27, .120), (.835, .44, .040), (.835, .62, .055), (.835, .70, .180), (.835, .62, .300), (.835, .52, .315)], [.050, .046, .044, .040, .034, .022, .005], 40), STEEL), (lambda P: rod(P, WRIST - U * .05, WRIST + U * .05, .092), BRASS)], 1300),
    ('Climber', 'Hand', 1, None, [(lambda P: cone(P, (.700, .37, .085), (1.300, .37, .100), .030, .026), WOOD), (lambda P: rope(P, [(1.235, -.02, .055), (1.270, .16, .100), (1.280, .37, .110), (1.270, .58, .100), (1.235, .76, .055)], [.006, .030, .046, .030, .006], 30), STEEL), (lambda P: rod(P, (1.215, .37, .098), (1.335, .37, .101), .046), DARK)], 1300),
    *[('Whisper', f'F{i}e', 1, None, [(nail(t), BONE)], 260) for i, t in enumerate(TIPS)],
    ('Bellows', 'Fore2', 0, None, [(lambda P: bell(P, [on(.02, .165), on(.30, .215), on(.60, .275), tuple(np.array(on(.76, .345)) + (0, .06, .05)), tuple(np.array(on(.80, .395)) + (0, .16, .09))], [.030, .040, .060, .110, .215], .014), BRASS), clasp(.20), clasp(.56), (lambda P: ring(P, on(.16, .215), X, .085, .020), BRASS)], 2400),
]
with open(f'{out}/tools.bytes', 'wb') as fh:
    put = lambda f_, *a: fh.write(struct.pack('<' + f_, *a)); put('i', len(PARTS)); where = 0.
    for n, (name, joint, both, spin, shapes, tris) in enumerate(PARTS):
        whole = lambda P: np.min([f(P) for f, _ in shapes], 0); pts, quads = skin(whole, (.45, -.55, -.03), (1.42, 1.25, 1.05), .0062 if name in ('Whisper', 'Hook', 'Climber') else .0078, 5); o = mesh(name, pts, quads); o_ = o; modify(o, 'DECIMATE', ratio=min(1, tris / count(o))); modify(o, 'TRIANGULATE')
        P = np.array([q.co[:] for q in o.data.vertices], F); T = np.array([list(q.vertices) for q in o.data.polygons]); D = np.stack([f(P) for f, _ in shapes], 1); e = .003
        G = np.stack([whole(P + v(*(e if i == k else 0 for i in range(3)))) - whole(P - v(*(e if i == k else 0 for i in range(3)))) for k in range(3)], 1); G /= np.linalg.norm(G, axis=1, keepdims=True) + 1e-9
        flip = (np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]) * G[T].mean(1)).sum(1) < 0; T[flip] = T[flip][:, ::-1]
        shade = np.clip(1 - sum(.6**i * np.clip(h - whole((P + G * h).astype(F)), 0, h) / h for i, h in enumerate((.012, .03, .07))) * .5, .2, 1); C = np.array([c for _, c in shapes])[D.argmin(1)] * shade[:, None]
        # Unity: y up, z forward; faces turn over.
        S = lambda a: np.asarray(a)[..., [0, 2, 1]].astype('<f4'); pivot = np.array(SAW if spin is not None else (0, 0, 0)); fh.write(name.encode().ljust(8, b'\0')); fh.write(joint.encode().ljust(8, b'\0')); put('i', both); fh.write(S(pivot).tobytes()); fh.write(S(spin if spin is not None else (0, 0, 0)).tobytes()); put('ii', len(P), len(T))
        for a in (S(P), S(G), C.astype('<f4'), T[:, ::-1].astype('<i4')): fh.write(a.tobytes())
        print('tool', name, joint, len(P), len(T), 'low', P[:, 2].min().round(3))
        m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .4; a = o.data.color_attributes.new('c', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.c_[C, np.ones(len(C))].astype(F).ravel()); t = m.node_tree.nodes.new('ShaderNodeAttribute'); t.attribute_name = 'c'; m.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color']); o.data.materials.append(m)
        for q in o.data.polygons: q.use_smooth = True
        slot = ['Tinker', 'Crusher', 'Hook', 'Climber', 'Whisper', 'Bellows'].index(name); o.location = ((slot % 3) * 1.25 - 2.1, 0, (1 - slot // 3) * 1.15)
if 'pictures' in args: look(out, 'tools', (0, 0, 1), [((2.6, 5.2, 2.4), 50, (0, .2, 1.0))], (1400, 950), 32)
