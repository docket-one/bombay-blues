# Night Circuit's own single-seater, cockpit, steering wheel and gloved hands, all made here.
#   blender -b --python make_car.py -- <right hand fbx> <work folder>
# Metres; x right, y forward, z up; the front axle is at y = 0. Vertex colour = base colour (linear), alpha =
# how open to the sky. Second UV, x = what it is: 0 paint, 1 carbon, 2 rubber, 3 metal, 4 cloth, 5 the
# wheel's face, 6 a light, 7 mirror glass, 8 rim cover, 9 the screen, 10 soft things
# and 11 hard things painted in cockpit.png (paint_cockpit.py). Hands, arms and cockpit are apart: only your own car has them.
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
hand_file, out = sys.argv[sys.argv.index('--') + 1:][:2]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
PAINT, CARBON, RUBBER, METAL, CLOTH, FACE, LIGHT, GLASS, COVER = range(9); SOFT, HARD = 10, 11
WHEEL = (0, -1.225, .600)      # where the steering wheel sits, as CircuitSetup.Wheel
WHITE = (1, 1, 1); COAL = (.018, .019, .022); TYRE = (.016, .016, .017); STEEL = (.30, .31, .33); SUIT = (.045, .05, .065)

class Part:
    def __init__(self): self.v, self.f, self.c, self.k, self.u = [], [], [], [], []
    def add(self, verts, faces, color, kind, uv=None):
        n = len(self.v); self.v += [tuple(p) for p in verts]
        for i, f in enumerate(faces):
            self.f.append([a + n for a in f]); self.c.append(color[i] if isinstance(color, list) else color); self.k.append(kind[i] if isinstance(kind, list) else kind)
            self.u.append([uv[a] for a in f] if uv is not None else None)
    def mirror(self, start_v, start_f):
        n = len(self.v); base = self.v[start_v:]
        self.v += [(-x, y, z) for x, y, z in base]
        for i in range(start_f, len(self.f)):
            self.f.append([a - start_v + n for a in reversed(self.f[i])]); self.c.append(self.c[i]); self.k.append(self.k[i])
            self.u.append(list(reversed(self.u[i])) if self.u[i] else None)

def smooth(keys, t):  # Catmull through rows of numbers, first column is where
    k = np.array(keys, float); from scipy.interpolate import PchipInterpolator
    order = np.argsort(k[:, 0]); return PchipInterpolator(k[order, 0], k[order, 1:])(t)
try: import scipy
except ImportError:
    def smooth(keys, t):
        k = np.array(keys, float); k = k[np.argsort(k[:, 0])]; x = k[:, 0]; y = k[:, 1:]
        h = np.diff(x)[:, None]; d = np.diff(y, axis=0) / h; m = np.zeros_like(y); m[0], m[-1] = d[0], d[-1]
        same = d[:-1] * d[1:] > 0
        m[1:-1] = np.where(same, 2 * d[:-1] * d[1:] / np.where(same, d[:-1] + d[1:], 1), 0)
        out = []
        for q in np.atleast_1d(t):
            i = int(np.clip(np.searchsorted(x, q) - 1, 0, len(x) - 2)); s = (q - x[i]) / (x[i + 1] - x[i])
            out.append((2*s**3-3*s**2+1)*y[i]+(s**3-2*s**2+s)*h[i]*m[i]+(-2*s**3+3*s**2)*y[i+1]+(s**3-s**2)*h[i]*m[i+1])
        return np.array(out)

def ring(cx, cz, w, h, power, n):
    a = np.linspace(0, 2 * np.pi, n, endpoint=False); c, s = np.cos(a), np.sin(a)
    return cx + w * np.sign(c) * abs(c) ** (2 / power), cz + h * np.sign(s) * abs(s) ** (2 / power)

def loft(part, keys, color, kind, stations=40, n=32, caps=True):
    # keys: y, middle x, middle z, half width, half height, squareness
    ys = np.linspace(min(k[0] for k in keys), max(k[0] for k in keys), stations); rows = smooth(keys, ys)
    v = []; f = []
    for y, (cx, cz, w, h, p) in zip(ys, rows):
        xs, zs = ring(cx, cz, w, h, p, n); v += list(zip(xs, [y] * n, zs))
    for i in range(stations - 1):
        for j in range(n):
            f.append([i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j][::-1])
    if caps: f += [list(range(n)), list(range((stations-1)*n, stations*n))[::-1]]
    part.add(v, f, color, kind)

def tube(part, path, r, color, kind, n=10, flat=1.0, up=(0, 0, 1)):
    path = [Vector(p) for p in path]; r = r if isinstance(r, (list, tuple)) else [r] * len(path); v = []; f = []
    for i, p in enumerate(path):
        d = (path[min(i+1, len(path)-1)] - path[max(i-1, 0)]).normalized(); a = d.cross(Vector(up)); a = a.normalized() if a.length > .01 else Vector((1, 0, 0)); b = a.cross(d)
        v += [p + a * math.cos(t) * r[i] + b * math.sin(t) * r[i] * flat for t in [2*math.pi*j/n for j in range(n)]]
    for i in range(len(path)-1):
        for j in range(n): f.append([i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j])
    f += [list(range(n))[::-1], list(range((len(path)-1)*n, len(path)*n))]
    part.add(v, f, color, kind)

def wing(part, half, y, z, chord, thick, tilt, color, kind, sweep=0., lift=0., spans=17, start=None):
    # An aerofoil across the car.
    prof = [(1, 0), (.75, .35), (.45, .62), (.2, .6), (.05, .32), (0, 0), (.05, -.2), (.25, -.3), (.6, -.18)]
    v = []; f = []; n = len(prof); lo = -half if start is None else start
    for i in range(spans):
        x = lo + (half - lo) * i / (spans - 1); e = abs(x) / half
        for c, t in prof:
            a, b = -c * chord, t * thick; ct, st = math.cos(tilt), math.sin(tilt)
            v.append((x, y + a * ct + b * st - sweep * e * e, z - a * st * 1 + b * ct + lift * e ** 3))
    for i in range(spans-1):
        for j in range(n): f.append([i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j])
    f += [list(range(n))[::-1], list(range((spans-1)*n, spans*n))]
    part.add(v, f, color, kind)

def plate(part, outline, thick, place, color, kind, uv=None):  # outline (a, b); place(a, b, depth) -> point
    n = len(outline); v = [place(a, b, 0) for a, b in outline] + [place(a, b, thick) for a, b in outline]
    f = [list(range(n)), list(range(n, 2*n))[::-1]] + [[j, j+n, (j+1) % n + n, (j+1) % n] for j in range(n)]
    part.add(v, f, color, kind, None if uv is None else [uv(a, b) for a, b in outline] * 2)

def lathe(part, profile, color, kind, n=48, axis='x'):  # profile (along the axle, radius)
    v = []; f = []; m = len(profile)
    for i in range(n):
        a = 2*math.pi*i/n
        v += [(x, r*math.sin(a), r*math.cos(a)) for x, r in profile]
    uv = [(i / n, j / (m-1)) for i in range(n) for j in range(m)]
    for i in range(n):
        for j in range(m-1): f.append([i*m+j, ((i+1) % n)*m+j, ((i+1) % n)*m+j+1, i*m+j+1])
    col = [color[k % (m-1)] for k in range(len(f))] if isinstance(color, list) else color
    kin = [kind[k % (m-1)] for k in range(len(f))] if isinstance(kind, list) else kind
    part.add(v, f, col, kin, uv)

def rounded(w, h, r, n=6):
    pts = []
    for cx, cy, a0 in ((w-r, h-r, 0), (-w+r, h-r, 90), (-w+r, -h+r, 180), (w-r, -h+r, 270)):
        pts += [(cx + r*math.cos(math.radians(a0+90*i/n)), cy + r*math.sin(math.radians(a0+90*i/n))) for i in range(n+1)]
    return pts

# ---- Body ----
tub = Part()
loft(tub, [(1.16, 0, .20, .075, .030, 2.2), (.95, 0, .25, .115, .055, 2.4), (.5, 0, .335, .155, .10, 2.6), (0, 0, .42, .185, .155, 3.0),
           (-.55, 0, .455, .235, .205, 3.2), (-1.0, 0, .43, .315, .250, 3.4), (-1.5, 0, .40, .385, .275, 3.6), (-2.0, 0, .42, .37, .315, 3.0),
           (-2.6, 0, .44, .30, .33, 2.4), (-3.3, 0, .40, .19, .27, 2.2), (-3.95, 0, .36, .05, .08, 2.2)], WHITE, PAINT, 90, 48)
def build(name, part):
    me = bpy.data.meshes.new(name); me.from_pydata(part.v, [], part.f); me.update()
    col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER'); uv = me.uv_layers.new(name='UV'); kind = me.uv_layers.new(name='Kind')
    for poly, c, k, u in zip(me.polygons, part.c, part.k, part.u):
        for i, l in enumerate(poly.loop_indices):
            p = me.vertices[me.loops[l].vertex_index].co
            col.data[l].color = (*c, 1)
            uv.data[l].uv = u[i] if u else ((p.x + 1.05) / 2.1, (p.y + 4.55) / 6.0)
            kind.data[l].uv = (k + .5, 0)
        poly.use_smooth = True
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob
body = build('Tub', tub)
# The seat's opening, cut out; the cut's own faces become the inside.
cut = Part(); outline = []
for i in range(40):
    a = 2*math.pi*i/40; s = math.sin(a); c = math.cos(a)
    outline.append((.262*np.sign(c)*abs(c)**.75, -1.55 + (.60 if s > 0 else .50)*np.sign(s)*abs(s)**.8))
plate(cut, outline, -.9, lambda a, b, d: (a, b, 1.05 + d), COAL, CARBON)
cutter = build('Cut', cut)
bm = bmesh.new(); bm.from_mesh(cutter.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(cutter.data); bm.free()
m = body.modifiers.new('b', 'BOOLEAN'); m.object = cutter; m.operation = 'DIFFERENCE'; m.solver = 'EXACT'
bpy.context.view_layer.objects.active = body; bpy.ops.object.modifier_apply(modifier='b')
kind = body.data.uv_layers['Kind'].data; col = body.data.color_attributes['Col'].data
for poly in body.data.polygons:   # whatever the cutter left is carbon
    c = poly.center
    inside = abs(c.x) < .275 and -2.06 < c.y < -.94 and (abs(poly.normal.z) < .35 or c.z < .3) and c.z > .1 and (Vector((0 - c.x, -1.5 - c.y, 0)).dot(poly.normal) > 0)
    if inside:
        for l in poly.loop_indices: kind[l].uv = (CARBON + .5, 0); col[l].color = (*COAL, 1)
bpy.data.objects.remove(cutter)

b = Part()
def tub_top(x, y):   # height of the bodywork there
    cx, cz, w, h, p = smooth([(1.16, 0, .20, .075, .030, 2.2), (.95, 0, .25, .115, .055, 2.4), (.5, 0, .335, .155, .10, 2.6), (0, 0, .42, .185, .155, 3.0), (-.55, 0, .455, .235, .205, 3.2), (-1.0, 0, .43, .315, .250, 3.4), (-1.5, 0, .40, .385, .275, 3.6), (-2.0, 0, .42, .37, .315, 3.0), (-2.6, 0, .44, .30, .33, 2.4), (-3.3, 0, .40, .19, .27, 2.2)], [y])[0]
    return cz + h * max(0, 1 - (abs(x) / w) ** p) ** (1 / p)
rim = [(x, y, tub_top(x, y) + .004) for x, y in outline]; rim.append(rim[0]); rim.append(rim[1])
tube(b, rim, .017, (.022, .023, .027), CARBON, 10)
# headrest padding at the back and sides
for s in (-1, 1):
    tube(b, [(s*.235, -1.72, .655), (s*.225, -1.85, .70), (s*.17, -1.99, .725), (0, -2.03, .735)], [.03, .05, .055, .055], (.03, .031, .036), CLOTH, 12)
v0, f0 = len(b.v), len(b.f)
# Side pods, their mouths and undercut: apart, since they come off, and what is under them then shows: a radiator each.
pod, front, tail = Part(), Part(), Part()
loft(pod, [(-1.02, .50, .455, .14, .085, 3.0), (-1.10, .535, .455, .205, .110, 3.4), (-1.5, .555, .425, .235, .135, 3.6), (-2.2, .53, .38, .225, .15, 3.0), (-2.9, .40, .30, .17, .13, 2.6), (-3.45, .24, .24, .09, .08, 2.2)], WHITE, PAINT, 44, 36)
loft(pod, [(-1.016, .535, .452, .115, .058, 3.2), (-1.012, .535, .452, .113, .056, 3.2)], (.004, .004, .005), CARBON, 2, 28)
plate(b, [(-1.22, .16), (-1.30, .50), (-2.05, .46), (-2.05, .14)], .055, lambda y, z, d: (.44 + d + .10*(-1.22 - y) * -.6, y, z), (.16, .165, .175), METAL)
for q in range(9): tube(b, [(.505 + .0055*q, -1.30 - .088*q, .17), (.505 + .0055*q, -1.34 - .088*q, .47)], .010, COAL, CARBON, 6)
tube(b, [(.40, -2.05, .40), (.33, -2.45, .44), (.20, -2.75, .42)], .030, STEEL, METAL, 10); tube(b, [(.42, -1.25, .47), (.34, -1.02, .46), (.26, -.95, .42)], .022, COAL, CARBON, 10)
# Mirrors: housing, glass towards the driver, two stays.
loft(b, [(-.80, .665, .770, .085, .030, 3.2), (-.84, .665, .770, .112, .046, 3.6), (-.90, .665, .770, .116, .049, 4.0)], WHITE, PAINT, 8, 32)
xs, zs = ring(.665, .770, .106, .040, 4.0, 32)
yaw = .30
b.add([(x, -.902 + 0*(x-.665), z) for x, z in zip(xs, zs)], [list(range(32))], (.5, .5, .5), GLASS, [((x-.559)/.212, (z-.730)/.080) for x, z in zip(xs, zs)])
tube(b, [(.29, -.92, .585), (.45, -.90, .66), (.60, -.865, .728)], .013, COAL, CARBON, 8, .35)
tube(b, [(.62, -.87, .728), (.63, -1.0, .60), (.60, -1.10, .545)], .012, COAL, CARBON, 8, .35)
# Front suspension: two wishbones and a push rod, each a flat blade.
for a, e in [((.17, .10, .50), (.70, .02, .49)), ((.21, -.52, .55), (.70, -.03, .49)), ((.17, .12, .30), (.70, .02, .22)), ((.22, -.50, .30), (.70, -.03, .22)), ((.19, -.12, .54), (.70, -.02, .24)), ((.18, .20, .42), (.70, .13, .36))]:
    tube(b, [a, e], .020, COAL, CARBON, 10, .30)
for a, e in [((.12, -3.45, .45), (.66, -3.58, .50)), ((.14, -3.0, .42), (.66, -3.55, .50)), ((.12, -3.5, .22), (.66, -3.60, .22)), ((.16, -3.0, .24), (.66, -3.56, .22)), ((.05, -3.62, .32), (.66, -3.60, .36))]:
    tube(b, [a, e], .020, COAL, CARBON, 10, .35)
# Front wing end plates, floor fences, rear wing ends.
plate(front, [(1.24, .07), (1.24, .16), (1.05, .27), (.72, .30), (.66, .24), (.66, .07)], .012, lambda y, z, d: (.955 + d + .03*(z-.07), y, z), WHITE, PAINT)
plate(b, [(-.55, .08), (-.62, .30), (-.95, .33), (-1.02, .08)], .010, lambda y, z, d: (.50 + d, y, z), COAL, CARBON)
plate(b, [(-.66, .08), (-.72, .24), (-1.0, .27), (-1.05, .08)], .010, lambda y, z, d: (.62 + d, y, z), COAL, CARBON)
plate(tail, [(-3.72, .42), (-3.72, .80), (-3.78, .90), (-4.16, .92), (-4.20, .84), (-4.02, .42)], .014, lambda y, z, d: (.485 + d, y, z), WHITE, PAINT)
b.mirror(v0, f0); front.mirror(0, 0); tail.mirror(0, 0)
podl = Part(); podl.v = [(-x, y, z) for x, y, z in pod.v]; podl.f = [list(reversed(f)) for f in pod.f]; podl.c, podl.k, podl.u = pod.c, pod.k, pod.u
# Wings.
wing(front, .955, 1.26, .085, .24, .016, .06, COAL, CARBON, .16, .02)
wing(front, .955, 1.06, .115, .15, .014, .28, WHITE, PAINT, .17, .035)
wing(front, .955, .93, .160, .13, .012, .46, WHITE, PAINT, .17, .045)
wing(front, .955, .82, .215, .11, .011, .60, COAL, CARBON, .17, .05)
wing(tail, .485, -3.72, .77, .30, .030, .22, COAL, CARBON)
wing(tail, .485, -4.00, .855, .20, .022, .62, WHITE, PAINT)
wing(b, .44, -3.70, .44, .18, .018, .20, COAL, CARBON)
tube(b, [(0, -3.70, .30), (0, -3.80, .55), (0, -3.86, .76)], .022, COAL, CARBON, 8, .5)
# Floor and air box, camera pod, tail light, aerial on the nose.
plate(b, [(.30, -.95), (.62, -1.05), (.80, -1.6), (.80, -2.9), (.52, -3.2), (.52, -3.75), (-.52, -3.75), (-.52, -3.2), (-.80, -2.9), (-.80, -1.6), (-.62, -1.05), (-.30, -.95)], .022, lambda x, y, d: (x, y, .055 + d), COAL, CARBON)
loft(b, [(-2.02, 0, .80, .115, .12, 2.4), (-2.10, 0, .80, .15, .16, 2.6), (-2.5, 0, .72, .15, .20, 2.4), (-3.2, 0, .55, .07, .20, 2.2), (-3.75, 0, .42, .02, .14, 2.0)], WHITE, PAINT, 30, 28)
loft(b, [(-2.012, 0, .80, .092, .095, 2.4), (-2.008, 0, .80, .09, .093, 2.4)], (.004, .004, .005), CARBON, 2, 24)
plate(b, rounded(.045, .075, .012, 3), .02, lambda x, z, d: (x, -3.985 + d, z + .36), (1, .02, .01), LIGHT)
tube(b, [(0, -.62, .655), (0, -.63, .70), (0, -.65, .78)], [.010, .005, .0025], COAL, CARBON, 8)
loft(b, [(-.56, 0, .672, .014, .012, 2.4), (-.60, 0, .678, .020, .020, 2.6), (-.67, 0, .676, .020, .018, 2.6)], STEEL, METAL, 6, 14)
rest = build('Rest', b)
bpy.ops.object.select_all(action='DESELECT'); rest.select_set(True); body.select_set(True); bpy.context.view_layer.objects.active = body; bpy.ops.object.join(); body.name = body.data.name = 'Body'
SHELLS = ('Body', 'FrontWing', 'RearWing', 'PodLeft', 'PodRight')
for n, p in (('FrontWing', front), ('RearWing', tail), ('PodLeft', podl), ('PodRight', pod)): build(n, p)

# ---- Wheels ----
def wheel(name, r, w, amber):
    p = Part(); h = w/2
    prof = [(-h*.80, .245), (-h*.93, .275), (-h, r*.86), (-h*.96, r*.94), (-h*.80, r*.992), (-h*.4, r), (0, r), (h*.4, r), (h*.80, r*.992), (h*.96, r*.94), (h, r*.86), (h*.965, r*.80), (h*.955, r*.785), (h*.93, .275), (h*.80, .245)]
    ink = [TYRE]*11 + [amber, TYRE, TYRE]
    lathe(p, prof, ink, RUBBER, 56)
    lathe(p, [(h*.80, .246), (h*.86, .232), (h*.80, .20), (h*.66, .07), (h*.72, .045), (h*.72, 0)], (.05, .052, .058), COVER, 56)
    lathe(p, [(-h*.72, 0), (-h*.72, .20), (-h*.80, .246)], COAL, CARBON, 32)
    return build(name, p)
wheel('WheelFront', .36, .305, (.90, .42, .03)); wheel('WheelRear', .36, .405, (.90, .42, .03))
# The little fin over each front tyre, turning with it (right side; the game mirrors it).
fin = Part()
v = []; f = []
for i in range(13):
    a = math.radians(-32 + 82*i/12); rr = .395 + .012*math.sin(i/12*math.pi)
    for x in (-.155, -.145): 
        for q in (0, .010): v.append((x + (0 if x < -.15 else .10*math.sin(i/12*math.pi)**.7), -(rr+q)*math.sin(a), (rr+q)*math.cos(a)))
for i in range(12):
    k = i*4
    for q in ((0, 1, 5, 4), (1, 3, 7, 5), (3, 2, 6, 7), (2, 0, 4, 6)): f.append([k+a for a in q])
f += [[0, 2, 3, 1], [48, 49, 51, 50]]
fin.add(v, f, WHITE, PAINT); tube(fin, [(-.15, -.05, .10), (-.16, -.02, .30), (-.15, 0, .397)], .012, COAL, CARBON, 8, .4)
build('Fin', fin)

# ---- Steering wheel: its own space, x right, z up, facing the driver along -y ----
s = Part()
W, H = .143, .088
face = lambda x, z: ((x + .16) / .32, (z + .10) / .20)
half = [(0, H*.94), (.055, H*.96), (.098, H*.90), (.125, H*.62), (.128, H*.2), (.118, -H*.35), (.100, -H*.80), (.066, -H*1.02), (0, -H*1.06)]
outl = half + [(-x, z) for x, z in reversed(half[1:-1])]
from mathutils.geometry import interpolate_bezier
pts = []
for i in range(len(outl)):   # rounded outline
    p0, p1, p2, p3 = (Vector((*outl[(i+k) % len(outl)], 0)) for k in (-1, 0, 1, 2))
    for q in range(4):
        t = q/4; w3 = .5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t**3); pts.append((w3.x, w3.y))
pts = pts[::-1]
plate(s, pts, .026, lambda a, c, d: (a, d - .013, c), (1, 1, 1), [FACE] + [CARBON]*(len(pts)+1), face)
for i in range(len(s.f)):
    if s.k[i] == CARBON: s.c[i] = COAL
s.add([(-.052, -.0136, -.0185), (.052, -.0136, -.0185), (.052, -.0136, .0675), (-.052, -.0136, .0675)], [[0, 1, 2, 3]], (1, 1, 1), 9, [(0, 0), (1, 0), (1, 1), (0, 1)])   # the screen
def knob(x, z, r, h, color, kind=CARBON, n=20, collar=True):
    prof = [(1, 0), (1, h*.55), (.93, h*.82), (.74, h*.97), (.40, h*1.02)]
    if collar: ring1 = [(1.15, 0), (1.15, .0016), (1.11, .0023), (1.03, .0023), (1.03, 0)]
    for shape, c, k in ([(ring1, (.10, .10, .11), METAL)] if collar else []) + [(prof, color, kind)]:
        v = [(x + r*q*math.cos(2*math.pi*j/n), -.013 - y, z + r*q*math.sin(2*math.pi*j/n)) for q, y in shape for j in range(n)]
        f = [[i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j] for i in range(len(shape)-1) for j in range(n)] + ([list(range((len(shape)-1)*n, len(shape)*n))] if k != METAL else [])
        s.add(v, f, c, k)
def strip(part, path, wide, tall, box, n=14, kind=SOFT, color=(1, 1, 1), turn=0., caps=False):
    # A padded bar along a path; box = (u0, v0, u1, v1) in cockpit.png, u along it, v round it.
    path = [Vector(p) for p in path]; far = [0]
    for q, w in zip(path, path[1:]): far.append(far[-1] + (w - q).length)
    wide = wide if isinstance(wide, (list, tuple)) else [wide]*len(path); tall = tall if isinstance(tall, (list, tuple)) else [tall]*len(path)
    v, f, uv = [], [], []
    for i, p in enumerate(path):
        d = (path[min(i+1, len(path)-1)] - path[max(i-1, 0)]).normalized(); a = d.cross(Vector((0, 0, 1))); a = a.normalized() if a.length > .01 else Vector((1, 0, 0)); b = a.cross(d)
        for j in range(n+1):
            q = 2*math.pi*j/n + turn
            v.append(p + a*math.cos(q)*wide[i] + b*math.sin(q)*tall[i]); uv.append((box[0] + (box[2]-box[0])*far[i]/far[-1], box[1] + (box[3]-box[1])*j/n))
    m = n+1
    for i in range(len(path)-1):
        for j in range(n): f.append([i*m+j, i*m+j+1, (i+1)*m+j+1, (i+1)*m+j])
    if caps: f += [list(range(n))[::-1], [(len(path)-1)*m+j for j in range(n)]]
    part.add(v, f, color, kind, uv)
G, R, B, Y, WH, O, V = (.02, .45, .12), (.75, .03, .03), (.03, .16, .75), (.85, .55, .02), (.8, .8, .8), (.95, .27, .02), (.42, .10, .75)
BUTTONS = [(-.108, .056, .0100, G), (-.084, .069, .0070, R), (-.0895, .044, .0066, WH), (-.0735, .0525, .0058, O), (-.106, .0275, .0064, B), (-.070, .0215, .0055, Y),
           (.108, .056, .0100, O), (.084, .069, .0070, Y), (.0895, .044, .0066, V), (.0735, .0525, .0058, WH), (.106, .0275, .0064, G), (.070, .0215, .0055, B)]
for x, z, r, c in BUTTONS: knob(x, z, r, .007, c)
for x, z, r, c in [(0, -.052, .0165, Y), (-.048, -.047, .0125, B), (.048, -.047, .0125, R), (-.078, -.070, .0115, O), (.078, -.070, .0115, G)]:
    knob(x, z, r, .009, (.045, .047, .052)); knob(x, z, r*.62, .015, c, collar=False)
    s.add([(x-.0013, -.0290, z), (x+.0013, -.0290, z), (x+.0013, -.0290, z+r*.5), (x-.0013, -.0290, z+r*.5)], [[0, 1, 2, 3]], (1, 1, 1), CARBON)
for i in range(13):   # rev lights: which one, in the UV
    x = (i-6)*.0092; s.add([(x-.0032, -.0142, .0762), (x+.0032, -.0142, .0762), (x+.0032, -.0142, .0812), (x-.0032, -.0142, .0812)], [[0, 1, 2, 3]], (1, 1, 1), LIGHT, [((i+.5)/13, 1)]*4)
v0, f0 = len(s.v), len(s.f)
GRIP = [(.110, -.002, .080), (.120, -.003, .076), (.131, -.004, .067), (.139, -.004, .052), (.143, -.004, .035), (.144, -.004, .017), (.143, -.004, 0), (.141, -.004, -.018), (.137, -.003, -.035), (.131, -.002, -.052), (.124, 0, -.066), (.108, 0, -.080)]
RADII = [.011, .0145, .0165, .0172, .0178, .0172, .0166, .0172, .0178, .0172, .0160, .0105]
strip(s, GRIP, RADII, [q*1.08 for q in RADII], (.505, .255, .995, .495), 16)
plate(s, [(.050, -.03), (.122, -.034), (.127, .03), (.050, .024)], .004, lambda a, c, d: (a, .047 + d, c), STEEL, METAL)     # the paddle behind
for x, z in ((.060, .078), (.114, -.030), (.052, -.078)): knob(x, z, .0030, .0016, (.35, .36, .38), METAL, 10, False)
v = []; f = []      # a ribbed thumb wheel sunk in each side
for i in range(25):
    q = math.pi*i/24; rr = .0088 + (.0006 if i % 2 else 0)
    v += [(.0885, -.0125 - rr*math.sin(q)*.7, -.012 + rr*math.cos(q)), (.0955, -.0125 - rr*math.sin(q)*.7, -.012 + rr*math.cos(q))]
for i in range(24): f.append([2*i, 2*i+1, 2*i+3, 2*i+2])
s.add(v, f, (.85, .33, .02), CARBON)
s.mirror(v0, f0)
tube(s, [(0, .012, 0), (0, .045, -.002), (0, .046, -.002), (0, .30, -.03)], [.040, .040, .028, .028], COAL, CARBON, 20)
for q0, q1 in (((-.0545, .0695), (.0545, .0695)), ((.0545, .0695), (.0545, -.0205)), ((.0545, -.0205), (-.0545, -.0205)), ((-.0545, -.0205), (-.0545, .0695))):
    tube(s, [(q0[0], -.0140, q0[1]), (q1[0], -.0140, q1[1])], .0017, (.12, .12, .13), METAL, 8)       # round the screen

build('Steering', s)

# ---- Hands: the app's own hand model in racing gloves, its fingers closed until they touch the grip ----
before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=hand_file)
new = [o for o in bpy.data.objects if o not in before]
arm = next(o for o in new if o.type == 'ARMATURE'); hand = next(o for o in new if o.type == 'MESH')
for md in list(hand.modifiers): hand.modifiers.remove(md)
bpy.ops.object.select_all(action='DESELECT'); hand.select_set(True); bpy.context.view_layer.objects.active = hand
md = hand.modifiers.new('s', 'SUBSURF'); md.levels = 1; bpy.ops.object.modifier_apply(modifier='s')
md = hand.modifiers.new('d', 'DECIMATE'); md.ratio = .42; bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.012); bpy.ops.object.mode_set(mode='OBJECT')
P = np.array([hand.matrix_world @ v.co for v in hand.data.vertices]); N = np.array([(hand.matrix_world.to_3x3() @ v.normal).normalized() for v in hand.data.vertices])
names = [g.name for g in hand.vertex_groups]; Wt = np.zeros((len(P), len(names)))
for i, v in enumerate(hand.data.vertices):
    for g in v.groups: Wt[i, g.group] = g.weight
Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-6); main = Wt.argmax(1)
head = {bn.name: np.array(arm.matrix_world @ bn.head_local) for bn in arm.data.bones}; up = {bn.name: bn.parent.name if bn.parent else None for bn in arm.data.bones}
back = {bn.name: np.array((arm.matrix_world @ bn.tail_local) - (arm.matrix_world @ bn.head_local)) for bn in arm.data.bones}
def rot(axis, deg): return np.array(Matrix.Rotation(math.radians(deg), 3, Vector(axis)))
def posed(bend, pts):
    pose = {}
    def solve(nm):
        if nm in pose: return pose[nm]
        Rl = bend.get(nm, np.eye(3)); h = head[nm]; M = np.eye(4); M[:3, :3] = Rl; M[:3, 3] = h - Rl @ h
        pose[nm] = (solve(up[nm]) @ M) if up[nm] else M; return pose[nm]
    H4 = np.c_[pts, np.ones(len(pts))]; Q = np.zeros_like(pts)
    for j, nm in enumerate(names):
        if nm in head: Q += Wt[:, j:j+1] * (H4 @ solve(nm).T)[:, :3]
    return Q
glove = P + N * .0026
# hand (fingers -y, palm -z, thumb +x) to wheel (fingers away from the driver, palm inward, thumb up)
M = rot((1, 0, 0), 14) @ rot((0, 0, 1), 10) @ np.array([[0, 0, 1], [0, -1, 0], [1, 0, 0]], float)
held = np.array([.004, -.026, -.040]); at = np.array([.143, -.004, .002])
place = lambda Q: (Q - held) @ M.T + at
line = np.array(GRIP); rr = np.array(RADII)
def depth(K):     # how far inside the grip (or the wheel's plate) each point is
    best = np.full(len(K), -1.)
    for a, b, ra, rb in zip(line, line[1:], rr, rr[1:]):
        d = b - a; t1 = np.clip(((K - a) @ d) / (d @ d), 0, 1); best = np.maximum(best, ra + (rb-ra)*t1 - np.linalg.norm(K - a - t1[:, None]*d, axis=1))
    flat = np.minimum(.0145 - np.abs(K[:, 1]), .131 - np.abs(K[:, 0])); flat = np.where(np.abs(K[:, 2]) < .085, flat, -1)
    return np.maximum(best, flat)
palm = np.isin(main, [names.index(n) for n in names if 'Metacarpal' in n and 'Thumb' not in n or 'Palm' in n or 'Wrist' in n])
for _ in range(60):      # the palm rests on the grip
    d = depth(place(posed({}, glove))[palm]).max()
    if abs(d - .001) < .0005: break
    at[0] += (d - .001) * .7
bend = {}
for fng, fan in {'Index': 3, 'Middle': 0, 'Ring': -3, 'Little': -6}.items():
    for bone, start, stop in (('Proximal', -22, 62), ('Intermediate', 4, 78), ('Distal', 4, 52)):
        nm = f'R_{fng}{bone}'; mine = np.isin(main, [names.index(n) for n in names if fng in n and ('Metacarpal' not in n) and (bone == 'Proximal' or n != f'R_{fng}Proximal' and (bone == 'Intermediate' or n != f'R_{fng}Intermediate'))])
        for deg in range(start, stop, 2):
            bend[nm] = rot((1, 0, 0), deg) @ (rot((0, 0, 1), fan) if bone == 'Proximal' else np.eye(3))
            if depth(place(posed(bend, glove))[mine]).max() > .0012: break
        print('GRIP', nm, deg)
# The thumb lies over the front of the grip, its end on the wheel's face below the buttons.
thumb = np.isin(main, [names.index(n) for n in names if 'Thumb' in n]); tip = main == names.index('R_ThumbTip') if 'R_ThumbTip' in names and (main == names.index('R_ThumbTip')).any() else main == names.index('R_ThumbDistal')
want = np.array([.108, -.025, .008]); r1 = np.random.default_rng(3); best = (9., None)
def trial(q): return {**bend, 'R_ThumbMetacarpal': rot((1, 0, 0), q[0]) @ rot((0, 1, 0), q[1]) @ rot((0, 0, 1), q[2]), 'R_ThumbProximal': rot((0, 1, 0), q[3]) @ rot((1, 0, 0), q[4]), 'R_ThumbDistal': rot((0, 1, 0), q[5]) @ rot((1, 0, 0), q[6])}
q0 = np.zeros(7); lim = np.array([34, 34, 34, 26, 26, 24, 34.])
for k in range(1500):
    q = np.clip(q0 + r1.normal(0, 1, 7) * lim * (.55 if k < 500 else .18 if k < 1000 else .06), -lim, lim)
    K = place(posed(trial(q), glove)); cost = np.linalg.norm(K[tip].mean(0) - want)*1. + max(0, depth(K[thumb]).max() - .001)*9 + (np.abs(q)/lim).mean()*.006
    if cost < best[0]: best = (cost, q); q0 = q
print('THUMB', best); bend = trial(best[1]); K = posed(bend, glove)
low = np.clip((P[:, 1] - .046)/.014, 0, 1)[:, None]; core = np.c_[np.zeros(len(P)), np.minimum(K[:, 1], .066), np.full(len(P), .002)]      # what is under the cuff is drawn in, so nothing pokes out
off = K - core; K = core + off*np.where(low > 0, np.minimum(1, (1 - low) + low*.019/np.maximum(np.linalg.norm(off[:, [0, 2]], axis=1), 1e-4)[:, None]), 1); K = place(K)
g = Part(); uvs = hand.data.uv_layers.active.data
for poly in hand.data.polygons:
    vs = list(poly.vertices); u = [(uvs[l].uv[0]*.5, .5 + uvs[l].uv[1]*.5) for l in poly.loop_indices]
    g.f.append(vs); g.c.append((1, 1, 1)); g.k.append(SOFT); g.u.append(u)
g.v = [tuple(p) for p in K]
wrist = place(posed(bend, np.array([[0, .078, .004]]*len(P))))[0] if False else place(np.array([[0., .078, .002]]))[0]
np.savez(os.path.join(out, 'glove.npz'), P=P, N=N, F=np.array([list(p.vertices)[:3] for p in hand.data.polygons]), U=np.array([[tuple(uvs[l].uv) for l in list(p.loop_indices)[:3]] for p in hand.data.polygons]), main=main, names=np.array(names),
         bones=np.array(list(head)), head=np.array([head[n] for n in head]), back=np.array([back[n] for n in head]))
out1 = Vector(M @ np.array([0, 1., 0])).normalized(); w = Vector(wrist)
strip(g, [w - out1*.031, w - out1*.016, w + out1*.004, w + out1*.024, w + out1*.036], [.0300, .0322, .0330, .0345, .0335], [.0255, .0285, .0305, .0325, .0315], (.505, .505, .995, .62), 20)
g.mirror(0, 0); hands = build('Hands', g)
for o in new: bpy.data.objects.remove(o)

# ---- Arms: each hangs from the wrist to an elbow that stays where it is, so the wheel turns without them swinging ----
tilt = Matrix.Rotation(math.radians(-14), 3, 'X'); elbow = Vector((.232, -1.560, .395)); shoulder = Vector((.185, -1.80, .610))
start = Vector(WHEEL) + tilt @ (w + out1*.010); reach = (elbow - start).length
print('ARM wrist', tuple(round(x, 4) for x in w + out1*.010), 'elbow', tuple(elbow), 'reach', round(reach, 4))
rnd = np.random.default_rng(8)
for name, sx in (('ArmRight', 1), ('ArmLeft', -1)):      # along +y from the wrist, y up is z
    a = Part(); rows, n = 30, 28; v, f, uv = [], [], []; ph = rnd.uniform(0, 6.28, 6)
    for i in range(rows):
        q = i/(rows-1); base = .0300 + .0055*min(1, q*9) + .0205*min(1, q*1.5)**.8 + .004*math.sin(q*math.pi)
        for j in range(n+1):
            ang = 2*math.pi*j/n
            # Cloth bunches in slanting rolls, deepest near the wrist and inside the elbow.
            fold = .0030*math.sin(q*46 + 1.6*math.sin(ang + ph[0]) + ph[1]) * math.exp(-q*4.2) + .0042*math.sin(q*34 + 2.2*math.cos(ang + ph[2]) + ph[3]) * max(0, q-.55)*1.7 + .0014*math.sin(q*15 + 3*ang + ph[4])
            rad = base + fold; v.append((math.sin(ang)*rad, -q*reach*1.03, math.cos(ang)*rad*.96)); uv.append((.505 + .49*(q if sx > 0 else q), .625 + .37*((j/n + .5) % 1 if j < n else .5) if False else .625 + .37*(j/n)))
    for i in range(rows-1):
        for j in range(n): f.append([i*(n+1)+j, i*(n+1)+j+1, (i+1)*(n+1)+j+1, (i+1)*(n+1)+j])
    a.add(v, f, (1, 1, 1), SOFT, uv); build(name, a)

# ---- Cockpit: what lines the hole you sit in ----
c = Part(); inside = []
for i in range(97):
    a = 2*math.pi*(i/96) - math.pi/2; s1 = math.sin(a); c1 = math.cos(a)
    x, y = .262*np.sign(c1)*abs(c1)**.75, -1.55 + (.60 if s1 > 0 else .50)*np.sign(s1)*abs(s1)**.8
    inside.append(Vector((x*.905, -1.55 + (y+1.55)*.955, tub_top(x, y) - .030)))
for i in range(0, 96, 8): strip(c, inside[i:i+9], [.021]*9, [.031 if 0 < k < 8 else .0295 for k in range(9)], (.0, .005, 1, .245), 12)      # padded, in panels
for sx in (-1, 1):
    wall = lambda y, z, d, sx=sx: (sx*(.232 - d - .10*max(0, y + 1.12)), y, z)
    pl = [(-1.56, .34), (-1.02, .34), (-.99, .40), (-1.00, .565), (-1.56, .600)]
    uvp = lambda y, z, sx=sx: ((.0 + .5*((y + 1.56)/.57 if sx < 0 else 1 - (y + 1.56)/.57)), .25 + .25*(z - .34)/.26)
    v = [wall(y, z, 0) for y, z in pl]; c.add(v, [list(range(5)) if sx > 0 else list(range(5))[::-1]], (1, 1, 1), HARD, [uvp(y, z) for y, z in pl])
    for y, z, col in ((-1.215, .520, (.75, .03, .03)), (-1.165, .520, (.8, .8, .8)), (-1.115, .520, (.8, .8, .8))):        # switches
        p0 = Vector(wall(y, z, 0)); tube(c, [p0, p0 + Vector((-sx*.007, 0, 0))], .0065, STEEL, METAL, 12); tube(c, [p0 + Vector((-sx*.005, 0, 0)), p0 + Vector((-sx*.020, 0, .009))], [.0028, .0040], col, CARBON, 10)
    p0 = Vector(wall(-1.20, .440, 0)); tube(c, [p0, p0 + Vector((-sx*.010, 0, 0)), p0 + Vector((-sx*.011, 0, 0)), p0 + Vector((-sx*.024, 0, 0))], [.021, .021, .015, .013], (.85, .55, .02) if sx < 0 else (.03, .16, .75), CARBON, 24)
    for k in range(3):      # braided lines running forward along the wall
        strip(c, [wall(-1.52, .375 + k*.013, .010), wall(-1.30, .372 + k*.013, .012), wall(-1.10, .385 + k*.014, .010), wall(-.98, .41 + k*.014, .006)], .0052, .0052, (.0, .50 - .02 - .006*k, .2, .50 - .015 - .006*k) if False else (.505, .30, .995, .34), 8)
    e = Vector((sx*elbow.x, elbow.y, elbow.z)); sh = Vector((sx*shoulder.x, shoulder.y, shoulder.z)); d = (sh - e)
    strip(c, [e - d*.10, e, e + d*.3, e + d*.65, sh], [.046, .0575, .062, .066, .070], [.046, .0575, .062, .066, .070], (.505, .625, .995, .995), 20, caps=True)
    strip(c, [(sx*.075, -1.93, .60), (sx*.085, -1.80, .625), (sx*.085, -1.70, .585), (sx*.070, -1.60, .47), (sx*.045, -1.50, .34)], .026, .005, (.505, .26, .995, .30), 8)      # belts
# Chest and thighs, for when you look down.
loft(c, [(-1.96, 0, .44, .17, .17, 2.4), (-1.86, 0, .44, .20, .185, 2.6), (-1.74, 0, .40, .185, .165, 2.5), (-1.62, 0, .34, .165, .13, 2.4)], (.42, .045, .03), CLOTH, 16, 28)
for sx in (-1, 1): tube(c, [(sx*.09, -1.72, .27), (sx*.10, -1.45, .33), (sx*.095, -1.15, .37), (sx*.08, -.85, .33)], [.085, .080, .068, .058], (.42, .045, .03), CLOTH, 18, .95)
plate(c, rounded(.030, .030, .008, 4), .014, lambda x, z, d: (x, -1.585 - d*.4 + (z)*.5, .435 + z + d), STEEL, METAL)
build('Cockpit', c)

# ---- Finish: outward faces, soft edges, sky openness, export ----
objs = [o for o in bpy.data.objects if o.type == 'MESH']
for o in objs:
    if o.name in SHELLS:
        uv = o.data.uv_layers['UV'].data; kd = o.data.uv_layers['Kind'].data
        for poly in o.data.polygons:
            if kd[poly.loop_start].uv[0] > 1: continue
            flank = abs(poly.normal.x) > .74
            for l in poly.loop_indices:
                q = o.data.vertices[o.data.loops[l].vertex_index].co; along = (q.y + 4.55) / 6
                uv[l].uv = (.6 + (.2 if poly.center.x < 0 else 0) + min(max(q.z / 1.2, .01), .99) * .2, along) if flank else ((q.x + 1.05) / 2.1 * .6, along)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    if o.name not in SHELLS:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); left = set(bm.faces)
        while left:      # an open sleeve can come out inside out: turn each piece the right way
            todo = [left.pop()]; piece = list(todo)
            while todo:
                for e in todo.pop().edges:
                    for f in e.link_faces:
                        if f in left: left.remove(f); todo.append(f); piece.append(f)
            if all(e.is_manifold for f in piece for e in f.edges): continue
            mid = sum((f.calc_center_median() for f in piece), Vector()) / len(piece); out2 = sum(f.normal.dot(f.calc_center_median() - mid) * f.calc_area() for f in piece)
            if abs(out2) < 1e-7: out2 = -mid.x * sum((f.normal.x * f.calc_area() for f in piece))       # flat: a side panel, facing you
            if out2 < 0: bmesh.ops.reverse_faces(bm, faces=piece)
    bm.to_mesh(o.data); bm.free()
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38))
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    print('PART', o.name, len(o.data.polygons), [round(x, 2) for x in o.dimensions])
st = bpy.data.objects['Steering']; hands = bpy.data.objects['Hands']
for o in (st, hands): o.location = WHEEL; o.rotation_euler = (math.radians(-14), 0, 0)
def aim(o, sx):
    o.location = (sx*start.x, start.y, start.z); d = Vector((sx*(elbow.x - start.x), elbow.y - start.y, elbow.z - start.z)).normalized(); o.rotation_euler = (-d).to_track_quat('Y', 'Z').to_euler()
aim(bpy.data.objects['ArmRight'], 1); aim(bpy.data.objects['ArmLeft'], -1)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 48
sc.world = bpy.data.worlds.new('w'); sc.world.light_settings.distance = .8
bpy.context.view_layer.update()
for o in objs:
    ao = o.data.color_attributes.new('AO', 'FLOAT_COLOR', 'CORNER'); o.data.color_attributes.active_color = ao
    if not o.data.materials: o.data.materials.append(bpy.data.materials.get('m') or bpy.data.materials.new('m'))
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.bake(type='AO', target='VERTEX_COLORS')
    c = o.data.color_attributes['Col']; ao = o.data.color_attributes['AO']; n = len(c.data)
    A = np.empty(n*4, 'f'); ao.data.foreach_get('color', A); C = np.empty(n*4, 'f'); c.data.foreach_get('color', C); C[3::4] = np.clip(A[0::4], 0, 1); c.data.foreach_set('color', C)
    o.data.color_attributes.remove(ao); o.data.color_attributes.active_color = o.data.color_attributes['Col']; o.data.color_attributes.render_color_index = 0
for n in ('Steering', 'Hands', 'ArmRight', 'ArmLeft'): bpy.data.objects[n].location = (0, 0, 0); bpy.data.objects[n].rotation_euler = (0, 0, 0)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'car.blend'))
# Far off, one light shape stands in for the whole car, wheels and driver too.
bpy.ops.object.select_all(action='DESELECT'); bits = []
def bit(o, at=(0, 0, 0), flip=False, ratio=1.):
    q = o.copy(); q.data = o.data.copy(); sc.collection.objects.link(q); q.location = at; q.scale = (-1 if flip else 1, 1, 1)
    dm = q.modifiers.new('d', 'DECIMATE'); dm.ratio = ratio; bpy.context.view_layer.objects.active = q; bpy.ops.object.select_all(action='DESELECT'); q.select_set(True); bpy.ops.object.modifier_apply(modifier='d'); bpy.ops.object.transform_apply(location=True, scale=True); bits.append(q); return q
for n in SHELLS: bit(bpy.data.objects[n], ratio=.13)
for sx in (-1, 1): bit(bpy.data.objects['WheelFront'], (sx*.80, 0, .36), sx < 0, .11); bit(bpy.data.objects['WheelRear'], (sx*.76, -3.6, .36), sx < 0, .11)
h = Part(); loft(h, [(-1.50, 0, .80, .05, .06, 2), (-1.56, 0, .80, .115, .12, 2), (-1.66, 0, .80, .135, .15, 2), (-1.76, 0, .80, .115, .12, 2), (-1.82, 0, .80, .05, .06, 2)], (.80, .80, .78), CARBON, 6, 10); ho = build('Hat', h); bits.append(ho)
bpy.ops.object.select_all(action='DESELECT')
for q in bits: q.select_set(True)
bpy.context.view_layer.objects.active = bits[0]; bpy.ops.object.join(); far = bits[0]; far.name = far.data.name = 'CarFar'; far.location = (0, 0, 0)
print('PART CarFar', len(far.data.polygons))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'Car.fbx'), use_selection=True, object_types={'MESH'}, colors_type='LINEAR', apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=False, bake_anim=False)
