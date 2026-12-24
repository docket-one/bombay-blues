# How Hunter Inbound's two bodies are sculpted: distances to round shapes, melted together, turned into a skin.
# Used by gecko.py and stork.py inside Blender. Metres; x right, y forward, z up.
import numpy as np, bpy, openvdb, sys, os
F = np.float32
def v(*a): return np.array(a, F)
def smin(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b + (a - b) * h - k * h * (1 - h)
def smax(a, b, k): return -smin(-a, -b, k)
def cone(P, a, b, ra, rb, wide=1.0):
    a, b = v(*a), v(*b); q = P - a; ab = b - a
    if wide != 1.0: q = q.copy(); q[:, 0] /= wide; ab = ab.copy(); ab[0] /= wide
    t = np.clip(q @ ab / (ab @ ab), 0, 1); return np.linalg.norm(q - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)
def ell(P, c, r, R=None):
    q = P - v(*c); r = v(*r)
    if R is not None: q = q @ R
    k0 = np.linalg.norm(q / r, axis=1); k1 = np.linalg.norm(q / (r * r), axis=1); return k0 * (k0 - 1) / np.maximum(k1, 1e-6)
def turn(forward, up=(0, 0, 1)):  # columns: right, forward, up
    f = v(*forward); f /= np.linalg.norm(f); r = np.cross(f, v(*up)); r /= np.linalg.norm(r); return np.stack([r, f, np.cross(r, f)], 1)
def curve(keys, n):  # smooth line through rows of numbers
    k = np.array(keys, float); m = len(k); t = np.linspace(0, m - 1, n); i = np.clip(t.astype(int), 0, m - 2); s = (t - i)[:, None]
    g = lambda j: k[np.clip(j, 0, m - 1)]
    p0 = np.where((i == 0)[:, None], 2 * g(i) - g(i + 1), g(i - 1)); p3 = np.where((i == m - 2)[:, None], 2 * g(i + 1) - g(i), g(i + 2)); p1, p2 = g(i), g(i + 1)
    return (.5 * (2 * p1 + (p2 - p0) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s**2 + (3 * p1 - p0 - 3 * p2 + p3) * s**3)).astype(F)
def tube(P, keys, n=40):  # keys: x, y, z, half width, half height, for a body lying along y
    k = curve(keys, n); d = np.full(len(P), 9, F)
    for a, b in zip(k, k[1:]):
        ab = b[:3] - a[:3]; q = P - a[:3]; t = np.clip(q @ ab / (ab @ ab), 0, 1); w = a[3] + (b[3] - a[3]) * t; h = a[4] + (b[4] - a[4]) * t
        off = q - t[:, None] * ab; along = ab / np.linalg.norm(ab); side = np.cross(along, v(0, 0, 1)); side /= np.linalg.norm(side) + 1e-9; up = np.cross(side, along)
        x, z, y = off @ side, off @ up, off @ along; s = np.sqrt((x / w)**2 + (z / h)**2 + (y / np.minimum(w, h))**2) + 1e-9
        d = np.minimum(d, (s - 1) * np.sqrt(x * x + y * y + z * z + 1e-9) / s)
    return d
def rope(P, pts, radii, n=30, wide=None):
    k = curve(np.c_[np.array(pts, float), np.array(radii, float)], n); d = np.full(len(P), 9, F)
    for a, b in zip(k, k[1:]): d = np.minimum(d, cone(P, a[:3], b[:3], a[3], b[3]))
    return d
def skin(shape, lo, hi, size, coarse=6):  # shape(P) -> distance. Only the places near the surface are worked out finely.
    lo, hi = np.array(lo, float), np.array(hi, float); n = np.ceil((hi - lo) / size / coarse).astype(int) * coarse; m = n // coarse + 1
    G = np.stack(np.meshgrid(*[lo[i] + np.arange(m[i]) * size * coarse for i in range(3)], indexing='ij'), -1).reshape(-1, 3).astype(F)
    c = shape(G).reshape(m); near = np.abs(c) < size * coarse * 1.9
    full = np.repeat(np.repeat(np.repeat(np.where(c > 0, 1, -1).astype(F) * size * 3, coarse, 0), coarse, 1), coarse, 2)
    hot = np.argwhere(near); step = np.stack(np.meshgrid(*[np.arange(coarse)] * 3, indexing='ij'), -1).reshape(-1, 3)
    I = (hot[:, None] * coarse + step).reshape(-1, 3); P = (lo + I * size).astype(F); out = np.empty(len(P), F)
    for i in range(0, len(P), 400000): out[i:i + 400000] = shape(P[i:i + 400000])
    full[I[:, 0], I[:, 1], I[:, 2]] = np.clip(out, -size * 3, size * 3)
    g = openvdb.FloatGrid(size * 3); g.copyFromArray(full); g.gridClass = openvdb.GridClass.LEVEL_SET
    pts, quads = g.convertToQuads(0.0); pts = lo + pts * size
    return pts.astype(F), quads[:, ::-1].astype(int)
def mesh(name, pts, faces):
    m = bpy.data.meshes.new(name); m.from_pydata([tuple(map(float, p)) for p in pts], [], [tuple(map(int, f)) for f in faces]); m.update()
    o = bpy.data.objects.new(name, m); bpy.context.scene.collection.objects.link(o); m.polygons.foreach_set('use_smooth', [True] * len(m.polygons)); return o
def modify(o, kind, **k):
    bpy.context.view_layer.objects.active = o; m = o.modifiers.new('m', kind)
    for a, b in k.items(): setattr(m, a, b)
    bpy.ops.object.modifier_apply(modifier='m')
def count(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
def thin(o, triangles, **k): modify(o, 'DECIMATE', ratio=min(1, triangles / count(o)), use_symmetry=True, symmetry_axis='X', **k)
def look(out, name, target, views, size=(900, 700), samples=32):  # quick pictures to judge the shape by
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.samples = samples; s.cycles.use_denoising = True
    try:
        p = bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type = 'OPTIX'; p.get_devices(); [setattr(d, 'use', True) for d in p.devices]; s.cycles.device = 'GPU'
    except Exception as e: print(e)
    if 'Sun' not in bpy.data.objects:
        for n, r, e, c in (('Sun', (.7, .2, .6), 3.2, (1, .93, .82)), ('Fill', (.9, -.3, -2.2), 1.0, (.6, .75, 1))):
            l = bpy.data.lights.new(n, 'SUN'); l.energy = e; l.color = c; l.angle = .2; q = bpy.data.objects.new(n, l); q.rotation_euler = r; s.collection.objects.link(q)
        w = bpy.data.worlds.new('W'); s.world = w; w.color = (.35, .38, .42); c = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); s.collection.objects.link(c); s.camera = c
        bpy.ops.mesh.primitive_plane_add(size=30); s.view_settings.view_transform = 'AgX'
    from mathutils import Vector
    cam = s.camera; cam.data.clip_start = .01; s.render.resolution_x, s.render.resolution_y = size
    for i, (at, lens, aim) in enumerate(views):
        t = Vector(aim or target); cam.location = at; cam.data.lens = lens; cam.rotation_euler = (t - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); s.render.filepath = f'{out}/{name}-{i}.png'; bpy.ops.render.render(write_still=True)
