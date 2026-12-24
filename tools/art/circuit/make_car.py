# Night Circuit's own single-seater, cockpit, steering wheel and gloved hands, all made here.
#   blender -b --python make_car.py -- <right hand fbx> <work folder>
# Metres; x right, y forward, z up; the front axle is at y = 0. Vertex colour = base colour (linear), alpha =
# how open to the sky. Second UV, x = what it is: 0 paint, 1 carbon, 2 rubber, 3 metal, 4 cloth, 5 the
# wheel's face, 6 a light, 7 mirror glass, 8 rim cover, 9 the screen.
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
hand_file, out = sys.argv[sys.argv.index('--') + 1:][:2]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
PAINT, CARBON, RUBBER, METAL, CLOTH, FACE, LIGHT, GLASS, COVER = range(9)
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
# Side pods, their mouths and undercut.
loft(b, [(-1.02, .50, .455, .14, .085, 3.0), (-1.10, .535, .455, .205, .110, 3.4), (-1.5, .555, .425, .235, .135, 3.6), (-2.2, .53, .38, .225, .15, 3.0), (-2.9, .40, .30, .17, .13, 2.6), (-3.45, .24, .24, .09, .08, 2.2)], WHITE, PAINT, 44, 36)
loft(b, [(-1.016, .535, .452, .115, .058, 3.2), (-1.012, .535, .452, .113, .056, 3.2)], (.004, .004, .005), CARBON, 2, 28)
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
plate(b, [(1.24, .07), (1.24, .16), (1.05, .27), (.72, .30), (.66, .24), (.66, .07)], .012, lambda y, z, d: (.955 + d + .03*(z-.07), y, z), WHITE, PAINT)
plate(b, [(-.55, .08), (-.62, .30), (-.95, .33), (-1.02, .08)], .010, lambda y, z, d: (.50 + d, y, z), COAL, CARBON)
plate(b, [(-.66, .08), (-.72, .24), (-1.0, .27), (-1.05, .08)], .010, lambda y, z, d: (.62 + d, y, z), COAL, CARBON)
plate(b, [(-3.72, .42), (-3.72, .80), (-3.78, .90), (-4.16, .92), (-4.20, .84), (-4.02, .42)], .014, lambda y, z, d: (.485 + d, y, z), WHITE, PAINT)
b.mirror(v0, f0)
# Wings.
wing(b, .955, 1.26, .085, .24, .016, .06, COAL, CARBON, .16, .02)
wing(b, .955, 1.06, .115, .15, .014, .28, WHITE, PAINT, .17, .035)
wing(b, .955, .93, .160, .13, .012, .46, WHITE, PAINT, .17, .045)
wing(b, .955, .82, .215, .11, .011, .60, COAL, CARBON, .17, .05)
wing(b, .485, -3.72, .77, .30, .030, .22, COAL, CARBON)
wing(b, .485, -4.00, .855, .20, .022, .62, WHITE, PAINT)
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
def knob(x, z, r, h, color, kind=CARBON, n=18):
    v = [(x + r*k*math.cos(2*math.pi*j/n), -.013 - y, z + r*k*math.sin(2*math.pi*j/n)) for k, y in ((1, 0), (1, h*.75), (.82, h)) for j in range(n)]
    f = [[i*n+j, i*n+(j+1) % n, (i+1)*n+(j+1) % n, (i+1)*n+j] for i in range(2) for j in range(n)] + [list(range(2*n, 3*n))]
    s.add(v, f, color, kind)
G, R, B, Y, WH, O, V = (.02, .45, .12), (.75, .03, .03), (.03, .16, .75), (.85, .55, .02), (.8, .8, .8), (.95, .27, .02), (.42, .10, .75)
for x, z, r, c in [(-.108, .055, .0105, G), (-.084, .068, .0075, R), (-.092, .042, .0070, WH), (-.076, .050, .0062, O), (-.106, .030, .0066, B), (-.070, .022, .0058, Y),
                   (.108, .055, .0105, O), (.084, .068, .0075, Y), (.092, .042, .0070, V), (.076, .050, .0062, WH), (.106, .030, .0066, G), (.070, .022, .0058, B)]: knob(x, z, r, .007, c)
for x, z, r, c in [(0, -.052, .0165, Y), (-.048, -.047, .0125, B), (.048, -.047, .0125, R), (-.078, -.070, .0115, O), (.078, -.070, .0115, G)]:
    knob(x, z, r, .010, (.03, .031, .035)); knob(x, z, r*.62, .015, c)
    s.add([(x-.0012, -.030, z), (x+.0012, -.030, z), (x+.0012, -.030, z+r*.55), (x-.0012, -.030, z+r*.55)], [[0, 1, 2, 3]], (1, 1, 1), CARBON)
for i in range(13):   # rev lights: which one, in the UV
    x = (i-6)*.0092; s.add([(x-.0032, -.0142, .0762), (x+.0032, -.0142, .0762), (x+.0032, -.0142, .0812), (x-.0032, -.0142, .0812)], [[0, 1, 2, 3]], (1, 1, 1), LIGHT, [((i+.5)/13, 1)]*4)
v0, f0 = len(s.v), len(s.f)
tube(s, [(.112, -.002, .078), (.132, -.004, .066), (.143, -.004, .035), (.143, -.004, 0), (.137, -.003, -.035), (.124, 0, -.066), (.108, 0, -.078)], [.012, .0165, .0175, .0165, .0175, .016, .010], (.028, .029, .033), CLOTH, 14)
plate(s, [(.045, -.03), (.125, -.034), (.130, .03), (.045, .024)], .004, lambda a, c, d: (a, .030 + d, c), STEEL, METAL)
s.mirror(v0, f0)
tube(s, [(0, .012, 0), (0, .30, -.03)], .028, COAL, CARBON, 16)

# ---- Hands: the app's own hand model closed round the grips, as gloves ----
before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=hand_file)
new = [o for o in bpy.data.objects if o not in before]
arm = next(o for o in new if o.type == 'ARMATURE'); hand = next(o for o in new if o.type == 'MESH')
P = np.array([hand.matrix_world @ v.co for v in hand.data.vertices]); N = np.array([(hand.matrix_world.to_3x3() @ v.normal).normalized() for v in hand.data.vertices])
names = [g.name for g in hand.vertex_groups]; Wt = np.zeros((len(P), len(names)))
for i, v in enumerate(hand.data.vertices):
    for g in v.groups: Wt[i, g.group] = g.weight
Wt /= np.maximum(Wt.sum(1, keepdims=True), 1e-6)
head = {bn.name: np.array(arm.matrix_world @ bn.head_local) for bn in arm.data.bones}; up = {bn.name: bn.parent.name if bn.parent else None for bn in arm.data.bones}
def rot(axis, deg): return np.array(Matrix.Rotation(math.radians(deg), 3, Vector(axis)))
bend = {}
for fng, (a1, a2, a3, side) in {'Index': (24, 40, 18, 2), 'Middle': (30, 46, 20, 0), 'Ring': (32, 48, 20, -2), 'Little': (34, 46, 18, -4)}.items():
    bend[f'R_{fng}Proximal'] = rot((1, 0, 0), a1) @ rot((0, 0, 1), side); bend[f'R_{fng}Intermediate'] = rot((1, 0, 0), a2); bend[f'R_{fng}Distal'] = rot((1, 0, 0), a3)
bend['R_ThumbMetacarpal'] = rot((0, 1, 0), 18); bend['R_ThumbProximal'] = rot((1, 0, 0), 6) @ rot((0, 1, 0), 12); bend['R_ThumbDistal'] = rot((1, 0, 0), 24)
pose = {}
def solve(nm):
    if nm in pose: return pose[nm]
    Rl = bend.get(nm, np.eye(3)); h = head[nm]; M = np.eye(4); M[:3, :3] = Rl; M[:3, 3] = h - Rl @ h
    pose[nm] = (solve(up[nm]) @ M) if up[nm] else M; return pose[nm]
glove = P + N * .0022
Q = np.zeros_like(P); H4 = np.c_[glove, np.ones(len(P))]
for j, nm in enumerate(names):
    if nm in head: Q += Wt[:, j:j+1] * (H4 @ solve(nm).T)[:, :3]
faces = [list(p.vertices) for p in hand.data.polygons]
# hand (fingers -y, palm -z, thumb +x) to wheel (fingers away from the driver, palm inward, thumb up)
M = np.array([[0, 0, 1], [0, -1, 0], [1, 0, 0]], float); M = rot((0, 0, 1), 12) @ rot((0, 1, 0), 0) @ M
grip = M @ np.array([.004, -.012, -.030]); at = np.array([.147, .016, .004])
K = (Q @ M.T) - grip + at
v0, f0 = len(s.v), len(s.f)
seam = [(.035, .037, .045)] * len(faces)
s.add([tuple(p) for p in K], faces, seam, CLOTH)
wrist = (M @ np.array([0, .082, 0])) - grip + at
def sleeve():
    w = Vector(wrist); e = Vector((wrist[0] + .085, wrist[1] - .30, wrist[2] - .215)); d = e - w
    tube(s, [w - d*.10, w - d*.02, w + d*.10], [.031, .037, .040], (.95, .40, .03), CLOTH, 20, .92)          # cuff
    tube(s, [w + d*.08, w + d*.3, w + d*.55, w + d*.8, e], [.036, .043, .050, .055, .057], SUIT, CLOTH, 20, .95)
sleeve(); s.mirror(v0, f0)
for o in new: bpy.data.objects.remove(o)
build('Steering', s)

# ---- Finish: outward faces, soft edges, sky openness, export ----
objs = [o for o in bpy.data.objects if o.type == 'MESH']
for o in objs:
    if o.name == 'Body':
        uv = o.data.uv_layers['UV'].data; kd = o.data.uv_layers['Kind'].data
        for poly in o.data.polygons:
            if kd[poly.loop_start].uv[0] > 1: continue
            flank = abs(poly.normal.x) > .74
            for l in poly.loop_indices:
                q = o.data.vertices[o.data.loops[l].vertex_index].co; along = (q.y + 4.55) / 6
                uv[l].uv = (.6 + (.2 if poly.center.x < 0 else 0) + min(max(q.z / 1.2, .01), .99) * .2, along) if flank else ((q.x + 1.05) / 2.1 * .6, along)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    if o.name != 'Body': bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data); bm.free()
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38))
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    print('PART', o.name, len(o.data.polygons), [round(x, 2) for x in o.dimensions])
st = bpy.data.objects['Steering']; st.location = (0, -1.13, .575); st.rotation_euler = (math.radians(-14), 0, 0)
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
st.location = (0, 0, 0); st.rotation_euler = (0, 0, 0)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, 'car.blend'))
far = body.copy(); far.data = body.data.copy(); far.name = 'BodyFar'; sc.collection.objects.link(far)
dm = far.modifiers.new('d', 'DECIMATE'); dm.ratio = .22; bpy.context.view_layer.objects.active = far; bpy.ops.object.select_all(action='DESELECT'); far.select_set(True); bpy.ops.object.modifier_apply(modifier='d')
print('PART BodyFar', len(far.data.polygons))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=os.path.join(out, 'Car.fbx'), use_selection=True, object_types={'MESH'}, colors_type='LINEAR', apply_scale_options='FBX_SCALE_ALL', axis_forward='Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='OFF', use_tspace=False, bake_anim=False)
