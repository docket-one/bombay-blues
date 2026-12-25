# Night Circuit's pit crew: the CC0 Quaternius body (already in Footballer.fbx) dressed in overalls, helmet and gloves, and
# posed frame by frame round a wheel, a jack and a fuel hose.
#   blender -b --python make_crew.py -- <repo> <out folder> [preview]
# Writes crew.bytes for CircuitSetup: each role's points and normals in every frame, and where the wheels it carries are.
# The overalls' picture, crew.png, comes from paint_car.py.
# Metres; x right, y forward, z up. A wheel's three stand round its hub at (0, 0, .36), x away from the car.
import bpy, sys, math, struct, os, zlib
import numpy as np
from mathutils import Matrix, Vector
repo, out = sys.argv[sys.argv.index('--') + 1:][:2]; preview = 'preview' in sys.argv
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=f'{repo}/unity/Assets/BombayBlues/Art/Football/Footballer.fbx')
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); body = bpy.data.objects['Player_1']
SUIT, SHELL, VISOR, DARK, METAL, HOSE = range(6)
unit = lambda v: np.asarray(v, float) / max(np.linalg.norm(v), 1e-9)
V = lambda *a: np.array(a, float)
sm = lambda a, b, x: (lambda t: t*t*(3 - 2*t))(np.clip((x - a) / (b - a), 0, 1))

# ---- The body in overalls ----
bpy.context.view_layer.objects.active = body; bpy.ops.object.select_all(action='DESELECT'); body.select_set(True)
for m in list(body.modifiers): body.modifiers.remove(m)
W = body.matrix_world.copy(); names = [g.name for g in body.vertex_groups]
import bmesh
bm = bmesh.new(); bm.from_mesh(body.data)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if body.data.materials[f.material_index].name != 'Suit'], context='FACES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if (W @ v.co).z > 1.575 and abs((W @ v.co).x) < .2], context='VERTS')      # the helmet covers it
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(body.data); bm.free(); body.data.update()
P0 = np.array([W @ v.co for v in body.data.vertices]); N0 = np.array([(W.to_3x3() @ v.normal).normalized() for v in body.data.vertices])
F0 = np.array([list(p.vertices) for p in body.data.polygons])
bones = {b.name: b for b in arm.data.bones}; use = [n for n in names if n in bones]
Wt = np.zeros((len(P0), len(use)))
for i, v in enumerate(body.data.vertices):
    for g in v.groups:
        if names[g.group] in bones: Wt[i, use.index(names[g.group])] = g.weight
Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-6)
head = {n: np.array(arm.matrix_world @ b.head_local) for n, b in bones.items()}; up = {n: b.parent.name if b.parent else None for n, b in bones.items()}
order = []
def walk(n):
    order.append(n)
    for c in bones[n].children: walk(c.name)
walk('root')
# Cloth stands off the body, fuller where overalls hang, and bunches at elbows, knees, waist and ankles.
def near(p, name, reach): return np.exp(-(np.linalg.norm(p - head[name], axis=1) / reach) ** 2)
hand = np.abs(P0[:, 0]) > .70; foot = P0[:, 2] < .115; cuff = np.exp(-((np.abs(P0[:, 0]) - .69) / .02) ** 2) * (P0[:, 2] > 1.3)
full = .023 + .008 * np.exp(-((P0[:, 2] - .30) / .16) ** 2) + .009 * np.exp(-((P0[:, 2] - 1.02) / .10) ** 2) * (np.abs(P0[:, 0]) < .25)
fold = sum(near(P0, n, .13) for n in ('lowerarm_l', 'lowerarm_r', 'calf_l', 'calf_r', 'thigh_l', 'thigh_r')) + near(P0, 'foot_l', .16) + near(P0, 'foot_r', .16) + .7 * np.exp(-((P0[:, 2] - 1.08) / .05) ** 2) * (np.abs(P0[:, 0]) < .25)
along = np.where((P0[:, 2] > 1.3) & (np.abs(P0[:, 0]) > .25), np.abs(P0[:, 0]), P0[:, 2])
wave = np.sin(along * 62 + 2 * np.sin(P0[:, 1] * 30 + P0[:, 0] * 18)) * .0045 * np.clip(fold, 0, 1)
P0 = P0 + N0 * np.where(hand, .004, np.where(foot, .012, full + wave + cuff * .006))[:, None]
P0[foot, 2] = np.maximum(P0[foot, 2], .004)
kind0 = np.where(hand[F0].all(1) | (P0[F0][:, :, 2] < .13).all(1), DARK, SUIT)
# Front of the overalls on the left half of the picture, back on the right.
tri_n = np.cross(P0[F0][:, 1] - P0[F0][:, 0], P0[F0][:, 2] - P0[F0][:, 0]); front = tri_n[:, 1] > 0

class Mesh:      # what a role is made of: groups of points that follow a bone, a body's skin, or a function of the frame
    def __init__(self): self.v, self.f, self.k, self.c, self.uv, self.how = [], [], [], [], [], []
    def add(self, how, v, f, kind, color=(.02, .02, .022), uv=None):
        n = sum(len(a) for a in self.v); self.v.append(np.asarray(v, float)); self.how.append(how)
        for i, face in enumerate(f):
            for a, b, c in [(face[0], face[j], face[j+1]) for j in range(1, len(face) - 1)]:
                self.f.append((a + n, b + n, c + n)); self.k.append(kind if np.isscalar(kind) else kind[i]); self.c.append(color)
                self.uv.append([uv(a, i), uv(b, i), uv(c, i)] if uv else [(0, 0)] * 3)
def suit_uv(a, i): return ((.25 if front[i] else .75) + (P0[a, 0] if front[i] else -P0[a, 0]) / 2 * .5, P0[a, 2] / 1.62)
def lathe(profile, n, axis=2, at=(0, 0, 0), squash=(1, 1)):
    v = []; m = len(profile)
    for i in range(n):
        a = 2 * math.pi * i / n
        for r, h in profile:
            p = [0, 0, 0]; p[axis] = h; p[(axis+1) % 3] = r * math.cos(a) * squash[0]; p[(axis+2) % 3] = r * math.sin(a) * squash[1]; v.append(p)
    f = [[i*m+j, ((i+1) % n)*m+j, ((i+1) % n)*m+j+1, i*m+j+1] for i in range(n) for j in range(m-1)]
    return np.array(v) + np.array(at), f
def tube(path, r, n=8):
    path = [np.asarray(p, float) for p in path]; v = []
    for i, p in enumerate(path):
        d = unit(path[min(i+1, len(path)-1)] - path[max(i-1, 0)]); a = unit(np.cross(d, V(0, .02, 1) if abs(d[2]) < .95 else V(1, 0, 0))); b = np.cross(a, d)
        v += [p + (a * math.cos(2*math.pi*j/n) + b * math.sin(2*math.pi*j/n)) * (r[i] if isinstance(r, (list, tuple)) else r) for j in range(n)]
    f = [[i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j] for i in range(len(path)-1) for j in range(n)] + [list(range(n)), list(range((len(path)-1)*n, len(path)*n))]
    return np.array(v), f
def box(lo, hi):
    v = [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
    return np.array(v, float), [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [0, 2, 6, 4], [1, 5, 7, 3]]
def dressed():
    m = Mesh(); m.add('skin', P0, F0, kind0, uv=suit_uv)
    # A full-face helmet: shell, dark visor with a rim, chin bar, and the edge at the neck.
    c = head['Head'] + V(0, .035, .085); v = []; f = []; k = []; n, rows = 28, 16
    for i in range(rows + 1):
        phi = -math.pi/2 + math.pi * i / rows
        for j in range(n):
            a = 2 * math.pi * j / n; d = V(math.cos(phi) * math.cos(a), math.cos(phi) * math.sin(a), math.sin(phi))
            r = V(.128, .158, .152) * (1 + .07 * max(0, d[1]) * max(0, .25 - d[2]))      # the chin juts
            v.append(c + d * r + (V(0, 0, max(0, -.112 - d[2] * .152)) if d[2] < -.5 else 0))
    for i in range(rows):
        for j in range(n):
            q = [i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j]; mid = sum(np.array(v[a]) for a in q) / 4 - c
            f.append(q); k.append(VISOR if mid[1] > .035 and -.030 < mid[2] < .068 else SHELL)
    m.add('Head', v, f, k, uv=lambda a, i: (.5 + (v[a] - c)[0], .5 + (v[a] - c)[2]))
    rim, rf = tube([c + V(math.sin(a) * .130, math.cos(a) * .160, z) for z, a in [(.071, t) for t in np.linspace(-1.35, 1.35, 12)] + [(-.033, t) for t in np.linspace(1.35, -1.35, 12)]], .0045, 5); m.add('Head', rim, rf, DARK)
    v2, f2 = lathe([(.060, -.02), (.076, .0), (.080, .03), (.070, .06)], 18, 2, head['neck_01'] + V(0, .01, .01), (1, 1.05)); m.add('neck_01', v2, f2, DARK)     # collar and hood
    v3, f3 = tube([V(-.172, .025, 1.045 - .0), V(-.10, .118, 1.05), V(0, .137, 1.05), V(.10, .118, 1.05), V(.172, .025, 1.045), V(.10, -.115, 1.055), V(0, -.135, 1.06), V(-.10, -.115, 1.055), V(-.172, .025, 1.045)], .013, 6)
    m.add('spine_01', v3, f3, DARK)
    return m

# ---- Poses ----
def rx(a): c, s = math.cos(a), math.sin(a); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]], float)
def ry(a): c, s = math.cos(a), math.sin(a); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]], float)
def rz(a): c, s = math.cos(a), math.sin(a); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]], float)
def frame(d, h): d = unit(d); h = unit(h - d * (h @ d)); return np.stack([d, h, np.cross(d, h)], 1)
def limb(root, to, l1, l2, pole, d0, h0):
    d = to - root; far = np.clip(np.linalg.norm(d), .12, (l1 + l2) * .998); d = unit(d); to = root + d * far
    q = (l1*l1 + far*far - l2*l2) / (2 * far); side = unit(pole - root - d * ((pole - root) @ d)); mid = root + d * q + side * math.sqrt(max(l1*l1 - q*q, 1e-6))
    a, b = unit(mid - root), unit(to - mid); h = np.cross(a, b); h = np.cross(d, side) * -1 if np.linalg.norm(h) < 1e-4 else h
    return mid, to, frame(a, h) @ frame(d0, h0).T, frame(b, h) @ frame(d0, h0).T
def solve(p):
    R, H = {}, {}
    base = rz(p['yaw'][0]) @ rx(-p['lean'][0] * .45) @ ry(p.get('tip', V(0))[0])
    spine = {'pelvis': base}
    for i, n in enumerate(('spine_01', 'spine_02', 'spine_03')): spine[n] = rz(p['yaw'][0] + p['twist'][0] * (i + 1) / 3) @ rx(-p['lean'][0] * (.62 + .19 * i)) @ ry(p.get('tip', V(0))[0])
    look = unit(p['look'] - p['hips'] - V(0, 0, .6)); face = np.stack([unit(np.cross(look, V(0, 0, 1))), look, np.cross(unit(np.cross(look, V(0, 0, 1))), look)], 1)
    for n in order:
        par = up[n]
        if n == 'root': R[n], H[n] = np.eye(3), V(0, 0, 0); continue
        H[n] = p['hips'] + (head['pelvis'] - head['pelvis']) if n == 'pelvis' else H[par] + R[par] @ (head[n] - head[par])
        s = n[-1]; sx = 1 if s == 'r' else -1
        if n in spine: R[n] = spine[n]
        elif n == 'Head': R[n] = face
        elif n == 'neck_01': u, _, vt = np.linalg.svd(R['spine_03'] + face); R[n] = u @ vt
        elif n.startswith('upperarm'):
            hd = p['hand_' + s]; f, pl = unit(p['finger_' + s]), p['palm_' + s]; wrist = hd - f * .095
            mid, to, R[n], R['low' + s] = limb(H[n], wrist, .2505, .2435, p['elbow_' + s], V(sx, 0, 0), V(0, 0, sx))
        elif n.startswith('lowerarm'): R[n] = R['low' + s]
        elif n.startswith('hand'): R[n] = frame(p['finger_' + s], p['palm_' + s]) @ frame(V(sx, 0, 0), V(0, 0, -1)).T
        elif n.startswith('thigh'): mid, to, R[n], R['calf' + s] = limb(H[n], p['foot_' + s] + V(0, 0, .0), .429, .4575, p['knee_' + s], V(0, 0, -1), V(-1, 0, 0))
        elif n.startswith('calf'): R[n] = R['calf' + s]
        elif n.startswith('foot'): R[n] = rz(p['toe_' + s][0]) @ rx(p['heel_' + s][0])
        elif n.startswith(('index', 'middle', 'ring', 'pinky')): R[n] = R[par] @ ry(sx * p['grip_' + s][0] * (.55 if '01' in n else .95 if '02' in n else .6 if '03' in n else 0))
        elif n.startswith('thumb'): R[n] = R[par] @ rz(sx * -.25 * p['grip_' + s][0]) @ ry(sx * .25 * p['grip_' + s][0])
        else: R[n] = R[par]
    return R, H
def skin(pts, R, H):
    q = np.zeros_like(pts)
    for j, n in enumerate(use):
        w = Wt[:, j:j+1]; q += w * ((pts - head[n]) @ R[n].T + H[n])
    return q

def mix(a, b, t): return {k: (1 - t) * a[k] + t * b[k] for k in a}
def keyed(keys, t):
    ts = [k[0] for k in keys]
    if t <= ts[0]: return keys[0][1]
    for (t0, a), (t1, b) in zip(keys, keys[1:]):
        if t <= t1: return mix(a, b, sm(t0, t1, t))
    return keys[-1][1]
def path(keys, t): return keyed([(a, {'p': np.asarray(b, float)}) for a, b in keys], t)['p']
def stand(at, yaw, look):      # upright, arms hanging a little forward; `at` on the ground
    Rz = rz(yaw); g = lambda x, y, z: V(*at, 0) + Rz @ V(x, y, z)
    return dict(hips=g(0, 0, .945), yaw=V(yaw), lean=V(.06), twist=V(0), look=np.asarray(look, float), hand_r=g(.27, .16, .86), hand_l=g(-.27, .16, .86), finger_r=Rz @ V(0, .35, -1), finger_l=Rz @ V(0, .35, -1), palm_r=Rz @ V(-1, 0, 0), palm_l=Rz @ V(1, 0, 0),
                elbow_r=g(.6, -.6, 1.0), elbow_l=g(-.6, -.6, 1.0), foot_r=g(.14, 0, .087), foot_l=g(-.14, .05, .087), knee_r=g(.2, 1, .5), knee_l=g(-.2, 1, .5), toe_r=V(yaw - .15), toe_l=V(yaw + .15), heel_r=V(0), heel_l=V(0), grip_r=V(.6), grip_l=V(.6))
WORK = .78                     # the wheel change ends here; after it they step back
FRAMES = 28; HALF = math.pi / 2
old = lambda t: path([(0, (0, 0, .36)), (.24, (0, 0, .36)), (.32, (.36, -.04, .37)), (.46, (.62, -.92, .365)), (.52, (.66, -1.05, .36)), (1, (.66, -1.05, .36))], t / WORK)
new = lambda t: path([(0, (.64, 1.02, .38)), (.36, (.62, .92, .40)), (.50, (.36, .05, .37)), (.60, (0, 0, .36)), (1, (0, 0, .36))], t / WORK)

def gunner(t):
    # Kneels right in front of the nut; the wheel passes between him and the car.
    q = t / WORK; gx = path([(0, (.62,)), (.05, (.44,)), (.22, (.44,)), (.29, (.93,)), (.57, (.93,)), (.65, (.44,)), (.90, (.44,)), (1, (.80,)), (1.2, (.80,))], q)[0]; gz = .36 + .10 * sm(.93, 1.1, q)
    back = sm(.46, .93, gx)
    p = stand((1.06, .06), HALF, (0, 0, .36))
    p.update(hips=V(1.10 + .10 * back, .10, .50 + .02 * back), lean=V(.62 - .26 * back), twist=V(-.12), foot_r=V(1.52, .30, .165), knee_r=V(1.04, .34, -.3), toe_r=V(HALF), heel_r=V(-1.0), foot_l=V(.80, -.26, .087), knee_l=V(.55, -.40, .8), toe_l=V(HALF + .25),
             hand_r=V(gx + .035, .015, gz - .085), finger_r=V(-.55, -.45, -.35), palm_r=V(-.5, -.75, .1), elbow_r=V(1.5, .75, .35), grip_r=V(1.45), hand_l=V(gx - .10, -.045, gz + .035), finger_l=V(-.25, .85, .30), palm_l=V(0, .35, -1), elbow_l=V(1.2, -.9, .35), grip_l=V(1.15))
    if t > WORK:      # up and back, one arm raised: done
        e = sm(WORK, 1, t); s = stand((1.55, .12), HALF, (0, .6, 1.2)); s['hand_l'] = V(1.30, -.30, 1.98); s['finger_l'] = V(0, 0, 1); s['palm_l'] = V(-1, 0, 0); s['elbow_l'] = V(1.5, -1.0, 1.5); s['hand_r'] = V(1.28, .28, .92); s['finger_r'] = V(-.55, -.45, -.35); s['palm_r'] = V(-.5, -.75, .1); s['grip_r'] = V(1.45); s['grip_l'] = V(.1)
        p = mix(p, s, e)
    return p, None
def carrier(t, where, holds):      # bent over a wheel, a hand on each side of the tyre; hands follow it while he holds it
    w = where(t) if holds(t) else where(t) + V(.0, -.0, 0); o = where(0)
    away = np.clip(-w[1] / 1.0, 0, 1)
    p = stand((.66, -.62), HALF, w)
    c = V(w[0] + .52 + .10 * (1 - away), w[1] - .42 - .10 * (1 - away) + .05 * away, .66 + .04 * away); yaw = HALF * (1 - .35) - .0 + .25 * away
    f = rz(yaw)
    p.update(hips=c, yaw=V(yaw), lean=V(1.02), twist=V(0), foot_r=V(*(c[:2] + (f @ V(.24, .06, 0))[:2]), .087), foot_l=V(*(c[:2] + (f @ V(-.24, .22, 0))[:2]), .087), knee_r=c + f @ V(.55, 1, -.1), knee_l=c + f @ V(-.55, 1, -.1), toe_r=V(yaw - .45), toe_l=V(yaw + .35),
             hand_r=w + V(.03, .345, .10), finger_r=V(-1, .05, -.10), palm_r=V(0, -1, -.25), elbow_r=c + f @ V(.9, .2, .1), hand_l=w + V(.03, -.345, .10), finger_l=V(-1, -.05, -.10), palm_l=V(0, 1, -.25), elbow_l=c + f @ V(-.9, .2, .1), grip_r=V(.35), grip_l=V(.35))
    return p
def off(t):
    p = carrier(min(t, WORK), old, lambda t: True)
    return p, old(t)
def jack(t):
    # Leans on the bar: the nose comes up. Afterwards he pulls it out and to the side.
    q = t / WORK; d = sm(0, .08, q) * (1 - sm(.93, 1, q)); e = sm(WORK, 1, t); shift = V(1.9, .9, 0) * e
    tilt = .62 - .42 * d; bar = V(0, .62 + .55 * math.cos(tilt) * 1.25, .10 + 1.25 * math.sin(tilt) * .92) + shift
    p = stand((0, bar[1] + .50), math.pi, (0, 0, .3))
    p.update(hips=V(0, bar[1] + .52, .93 - .07 * d) + V(shift[0], 0, 0), lean=V(.30 + .30 * d), foot_r=V(-.17, bar[1] + .42, .087) + V(shift[0], 0, 0), foot_l=V(.17, bar[1] + .72, .087) + V(shift[0], 0, 0), knee_r=V(-.2, bar[1] - .6, .5) + V(shift[0], 0, 0), knee_l=V(.2, bar[1] - .4, .5) + V(shift[0], 0, 0),
             hand_r=bar + V(-.20, .02, .012), hand_l=bar + V(.20, .02, .012), finger_r=V(0, -1, -.25), finger_l=V(0, -1, -.25), palm_r=V(0, 0, -1), palm_l=V(0, 0, -1), elbow_r=bar + V(-.75, .5, .1), elbow_l=bar + V(.75, .5, .1), grip_r=V(1.5), grip_l=V(1.5), look=V(0, -.6, .5) + shift)
    return p, (tilt, shift)
PORT = V(-.36, -2.30, .60)
def fuel(t):
    q = t / WORK; back = (1 - sm(0, .06, q)) + sm(.95, 1, q); e = sm(WORK, 1, t); n = PORT + V(-.30 * back - .55 * e, 0, .05 * back + .10 * e)
    p = stand((n[0] - .62, -2.38), -HALF, PORT)
    p.update(hips=V(n[0] - .66, -2.40, .84 + .06 * e), lean=V(.50 - .25 * e), foot_r=V(n[0] - .80, -2.68, .087), foot_l=V(n[0] - .42, -2.18, .087), knee_r=V(n[0], -2.72, .5), knee_l=V(n[0] + .3, -2.10, .5), hand_l=n + V(-.13, .055, .055), finger_l=V(.35, -.75, -.35), palm_l=V(.1, -.4, -1), elbow_l=n + V(-.6, .7, .1),
             hand_r=n + V(-.33, -.045, -.055), finger_r=V(.45, .75, .25), palm_r=V(.1, .3, 1), elbow_r=n + V(-.8, -.7, -.1), grip_r=V(1.1), grip_l=V(1.1))
    return p, n

roles = []
def role(name, pose, build, mirror=False): roles.append((name, pose, build, mirror))
def gun_parts(m):
    # In the right hand: body along the gun, grip, and a hose that falls away behind.
    f = frame(V(-.55, -.45, -.35), V(-.5, -.75, .1)); 
    v, fs = lathe([(0, -.20), (.020, -.20), (.022, -.11), (.047, -.10), (.050, .02), (.044, .10), (.020, .125), (0, .125)], 14, 0); m.add('gun', v, fs, SHELL, uv=lambda a, i: (0, 0))
    v, fs = box((-.005, -.018, -.15), (.050, .018, -.03)); m.add('gun', v, fs, DARK)
    v, fs = lathe([(0, -.235), (.026, -.235), (.026, -.19), (0, -.19)], 12, 0); m.add('gun', v, fs, METAL)
def jack_parts(m):
    # A trolley on two wheels: long arms to a crossbar, and a cradle under the car.
    for x in (-.15, .15):
        v, fs = tube([(x, -.12, .0), (x * 1.25, 1.25, 0)], .020, 8); m.add('lever', v, fs, METAL)
    v, fs = tube([(-.34, 1.25, 0), (.34, 1.25, 0)], .019, 8); m.add('lever', v, fs, DARK)
    v, fs = box((-.24, -.20, -.012), (.24, -.08, .030)); m.add('lever', v, fs, DARK)
    v, fs = tube([(-.18, .0, 0), (.18, .0, 0)], .016, 8); m.add('lever', v, fs, METAL)
    for x in (-.21, .21):
        v, fs = lathe([(0, -.018), (.062, -.018), (.070, 0), (.062, .018), (0, .018)], 16, 0, (x, 0, 0)); m.add('lever', v, fs, DARK)
def fuel_parts(m):
    v, fs = lathe([(0, .02), (.040, .02), (.046, -.03), (.046, -.12), (.062, -.13), (.062, -.26), (.045, -.30), (.040, -.42), (0, -.42)], 16, 0); m.add('nozzle', v, fs, METAL)
    m.add('hose', hose(PORT)[0], hose(PORT)[1], HOSE)
def hose(n):
    q = [n + V(-.40, 0, 0), n + V(-.62, -.10, .10), n + V(-.80, -.34, .62), V(n[0] - 1.05, -2.92, 1.36), V(n[0] - 1.40, -3.06, 1.05), V(-2.35, -3.15, .30), V(-2.95, -3.10, .05), V(-3.8, -2.6, .045), V(-4.2, -2.2, .045)]
    fine = []
    for i in range(len(q) - 1):
        a, b, c, d = q[max(i-1, 0)], q[i], q[i+1], q[min(i+2, len(q)-1)]
        for s in np.linspace(0, 1, 5)[:-1]: fine.append(.5 * (2*b + (c-a)*s + (2*a-5*b+4*c-d)*s*s + (-a+3*b-3*c+d)*s**3))
    return tube(fine + [q[-1]], .038, 9)
role('Gun', gunner, gun_parts); role('Off', off, None); role('On', off, None, True); role('Jack', jack, jack_parts); role('Fuel', fuel, fuel_parts)

def posed(m, name, pose, t):
    p, extra = pose(t); R, H = solve(p); parts = []
    for how, v in zip(m.how, m.v):
        if how == 'skin': parts.append(skin(v, R, H))
        elif how == 'gun':      # points straight at the nut, wherever the right hand is
            e = sm(WORK, 1, t); aim = rz(0) @ ry(-1.1 * e); g = p['hand_r'] + aim @ V(-.035, -.015, .085); parts.append(v @ aim.T + g)
        elif how == 'lever': tilt, shift = extra; parts.append(v @ rx(tilt).T + V(0, .62, .105) + shift)
        elif how == 'nozzle': parts.append(v + extra)
        elif how == 'hose': parts.append(hose(extra)[0])
        else: parts.append((v - head[how]) @ R[how].T + H[how])
    return np.concatenate(parts), extra
def normals(v, f):
    n = np.zeros_like(v); t = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    for i in range(3): np.add.at(n, f[:, i], t)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

# Points in fifths of a millimetre, each frame as what changed since the one before: small once packed.
step = lambda a: np.diff(np.round(a).astype('i2'), axis=0, prepend=np.zeros((1, *a.shape[1:]), 'i2')).astype('i2').tobytes()
made = {}; blob = [struct.pack('<ii', len(roles), FRAMES)]
for name, pose, build, mirror in roles:
    m = dressed()
    if build: build(m)
    f = np.array(m.f); kinds = np.array(m.k); uv = np.array(m.uv); pts, nrm, prop = [], [], []
    for i in range(FRAMES):
        t = i / (FRAMES - 1); u = t
        if mirror: u = WORK * (1 - min(t, WORK) / WORK * 1.0)      # putting a wheel on is taking one off, backwards and from the other side
        v, extra = posed(m, name, pose, u)
        if mirror: v = v * V(1, -1, 1); extra = extra * V(1, -1, 1)
        pts.append(v); prop.append(extra if name in ('Off', 'On') else V(0, 0, 0))
    if mirror: f = f[:, ::-1]; uv = uv[:, ::-1]; uv = np.stack([np.where(uv[..., 0] < .5, .5 - uv[..., 0], 1.5 - uv[..., 0]), uv[..., 1]], -1)
    # One corner each where the picture's halves or kinds meet, shared points everywhere else.
    corner = {}; idx = []; src = []
    for tri, k, w in zip(f, kinds, uv):
        for a, q in zip(tri, w):
            key = (a, k, round(q[0], 4), round(q[1], 4))
            if key not in corner: corner[key] = len(src); src.append((a, k, *q))
            idx.append(corner[key])
    src = np.array(src); a = src[:, 0].astype(int)
    smooth = [normals(v, f) for v in pts]
    P = np.array([v[a] for v in pts], 'f4'); N = np.array([n[a] for n in smooth], 'f4')
    # Unity: x right, y up, z forward; the triangles turn round with it.
    P, N = P[:, :, [0, 2, 1]], N[:, :, [0, 2, 1]]; I = np.array(idx, 'i4').reshape(-1, 3)[:, ::-1]; prop = np.array(prop, 'f4')[:, [0, 2, 1]]
    blob += [struct.pack('<ii', len(a), len(I) * 3), src[:, 1:].astype('f4').tobytes(), I.astype('i4').tobytes(), step(P * 5000), step(N * 120), prop.astype('f4').tobytes()]
    made[name] = (np.array(pts), f, kinds, prop); print('ROLE', name, len(a), 'points', len(I), 'triangles', 'x', P[..., 0].min().round(2), P[..., 0].max().round(2), 'low', P[..., 1].min().round(3))
open(f'{out}/crew.bytes', 'wb').write(zlib.compress(b''.join(blob), 9))

if preview:
    sc = bpy.context.scene
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    mats = []
    for c in ((.05, .10, .35), (.85, .85, .82), (.01, .01, .015), (.03, .03, .035), (.4, .4, .42), (.02, .02, .02)):
        mt = bpy.data.materials.new('m'); mt.diffuse_color = (*c, 1); mats.append(mt)
    def show(v, f, k, at=(0, 0, 0), turn=0):
        me = bpy.data.meshes.new('x'); me.from_pydata([tuple(p) for p in v], [], f.tolist()); 
        for mt in mats: me.materials.append(mt)
        me.polygons.foreach_set('material_index', k.astype(int)); me.polygons.foreach_set('use_smooth', [True] * len(f)); o = bpy.data.objects.new('x', me); o.location = at; o.rotation_euler = (0, 0, turn); sc.collection.objects.link(o)
    sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.show_shadows = True; sc.display.shading.show_cavity = True; sc.render.resolution_x = 1000; sc.render.resolution_y = 700
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 40
    for j, t in enumerate((0, .16, .30, .42, .60, 1)):
        for o in list(bpy.data.objects):
            if o.type == 'MESH': bpy.data.objects.remove(o)
        i = round(t * (FRAMES - 1))
        for n in made: show(made[n][0][i], made[n][1], made[n][2], (0, 1.5, 0) if n == 'Jack' else (-1.0, 0, 0) if n == 'Fuel' else (0, 0, 0))
        for n in ('Off', 'On'):
            w = made[n][3][i]; v, fs = lathe([(.25, -.15), (.34, -.15), (.36, -.10), (.36, .10), (.34, .15), (.25, .15), (.25, -.15)], 28, 0, (w[0], w[2], w[1])); show(v, np.array([[a[0], a[1], a[2]] for a in fs] + [[a[0], a[2], a[3]] for a in fs]), np.full(len(fs) * 2, HOSE))
        p = Vector((4.6, 1.6, 2.1)) if j != 5 else Vector((3.4, 5.2, 2.0)); cam.location = p; cam.rotation_euler = (Vector((.1, .2, .7)) - p).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{out}/crew-{j}.png'; bpy.ops.render.render(write_still=True)
