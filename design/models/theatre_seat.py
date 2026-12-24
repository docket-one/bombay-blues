"""Sculpts the Dome's theatre seat as solid shapes, then thins it for the phone.

  blender -b --factory-startup --python design/models/theatre_seat.py -- <Seat.json> [preview folder]

Units are metres. x right, y up, z toward the stage; the origin is the floor under the seat.
Every shape is ours: nothing is downloaded.
"""
import json, math, os, sys
import numpy as np, openvdb, bpy

args = sys.argv[sys.argv.index("--") + 1:]
out, preview = args[0], args[1] if len(args) > 1 else None
V = lambda *a: np.array(a, float)

# ---- Solid shapes: distance to the surface, negative inside ----
def ball(p, c, r):
    r = np.broadcast_to(np.array(r, float), 3); q = p - V(*c)
    a = np.linalg.norm(q / r, axis=-1); b = np.linalg.norm(q / r**2, axis=-1)
    return a * (a - 1) / np.maximum(b, 1e-6)
def limb(p, a, b, ra, rb, flat=1.0):
    a, b = V(*a), V(*b); d = b - a
    t = np.clip(((p - a) @ d) / (d @ d), 0, 1); q = p - a - t[..., None] * d
    if flat != 1: q = q * V(1, 1, 1 / flat)
    return np.linalg.norm(q, axis=-1) - (ra + (rb - ra) * t)
def box(p, c, h, r):
    q = np.abs(p - V(*c)) - (V(*h) - r)
    return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - r
def join(k, *d):
    e = d[0]
    for f in d[1:]:
        h = np.clip(0.5 + 0.5 * (f - e) / k, 0, 1); e = f + (e - f) * h - k * h * (1 - h)
    return e
def cut(a, b, k=0.004): return -join(k, -a, b)
def turned(p, pivot, pitch, yaw, roll):
    a, b, c = (math.radians(v) for v in (pitch, yaw, roll))
    X = np.array([[1,0,0],[0,math.cos(a),-math.sin(a)],[0,math.sin(a),math.cos(a)]])
    Y = np.array([[math.cos(b),0,math.sin(b)],[0,1,0],[-math.sin(b),0,math.cos(b)]])
    Z = np.array([[math.cos(c),-math.sin(c),0],[math.sin(c),math.cos(c),0],[0,0,1]])
    return (p - V(*pivot)) @ (Y @ X @ Z) + V(*pivot)

# ---- The seat ----
def lean(p): return turned(p, (0, .45, -.16), -10, 0, 0)
def cloth(p):
    q = lean(p); bend = q + V(0, 0, 1) * (-.55 * q[..., :1]**2)  # The sides come round you.
    back = box(bend, (0, .72, -.175), (.232, .275, .050), .045)
    lumbar = box(bend, (0, .585, -.150), (.190, .075, .040), .038)
    rest = box(bend, (0, .985, -.165), (.215, .085, .050), .048)
    pads = join(.020, back, lumbar)
    # Two seams down the back and one between it and the headrest.
    for x in (-.105, .105): pads = cut(pads, limb(bend, (x, .50, -.118), (x, .93, -.128), .006, .006), .010)
    r = turned(p, (0, .42, -.1), -5, 0, 0)
    pan = join(.03, box(r, (0, .405, .055), (.236, .060, .235), .050), limb(r, (-.18, .405, .265), (.18, .405, .265), .050, .050))
    return np.minimum(np.minimum(pads, rest), pan)
def shell(p):
    q = lean(p); bend = q + V(0, 0, 1) * (-.55 * q[..., :1]**2)
    back = box(bend, (0, .705, -.238), (.246, .345, .022), .020)
    back = cut(back, box(bend, (0, .735, -.268), (.200, .270, .016), .012), .008)
    return np.minimum(back, box(p, (0, .335, .03), (.215, .022, .205), .018))
def arms(p):
    def one(s):
        top = join(.010, box(p, (s*.31, .630, .015), (.036, .018, .215), .017), limb(p, (s*.31, .626, .215), (s*.31, .600, .240), .026, .020, 1))
        side = box(turned(p, (0, .3, 0), 0, 0, 0), (s*.31, .325, -.015), (.017, .305, .165), .015)
        return np.minimum(join(.014, top, side), box(p, (s*.31, .012, -.01), (.040, .014, .200), .012))
    return np.minimum(one(1), one(-1))
def plate(p):
    q = lean(p)
    return box(q, (0, .955, -.264), (.034, .014, .010), .006)

# ---- From solids to thin meshes ----
def skin(f, low, high, step):
    axes = [np.arange(l, h, step) for l, h in zip(low, high)]
    p = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
    grid = openvdb.FloatGrid(1.0); grid.copyFromArray(f(p).astype(np.float32))
    points, _, quads = grid.convertToPolygons(0.0)
    return points * step + V(*low), quads
def thin(points, quads, triangles, name):
    mesh = bpy.data.meshes.new(name); mesh.from_pydata(points.tolist(), [], [q[::-1].tolist() for q in quads]); mesh.validate()
    thing = bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(thing)
    m = thing.modifiers.new("t", "TRIANGULATE"); have = len(quads)*2
    if have > triangles: m = thing.modifiers.new("d", "DECIMATE"); m.ratio = triangles / have
    done = thing.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); done.calc_loop_triangles()
    v = np.array([x.co[:] for x in done.vertices]); t = np.array([x.vertices[:] for x in done.loop_triangles])
    bpy.data.objects.remove(thing)
    return v, t
def finish(v, t, f, every, kind):
    e = 1e-3; n = np.stack([f(v + V(*(e*np.eye(3)[i]))) - f(v - V(*(e*np.eye(3)[i]))) for i in range(3)], -1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    # Winding that agrees with the way out, for Unity's clockwise front.
    g = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); flip = (g * n[t].mean(1)).sum(1) < 0
    t = t.copy(); t[flip] = t[flip][:, ::-1]
    # How much of the room each point can see.
    shade = np.ones(len(v))
    for d in (.015, .035, .07, .13): shade -= .30 * np.clip(d - every(v + n*d), 0, d) / d * (1.15 - d*2)
    return dict(kind=kind, v=v, n=n, t=t, shade=np.clip(shade, .12, 1))

every = lambda p: np.minimum.reduce([cloth(p), shell(p), arms(p)])
def made(counts):
    parts = (("cloth", cloth), ("shell", shell), ("arms", arms), ("plate", plate))
    return [finish(*thin(*skin(f, (-.40, -.03, -.46), (.40, 1.16, .36), .009 if k != "plate" else .004), n, k), f, every, k) for (k, f), n in zip(parts, counts) if n]
near, far = made((560, 180, 260, 12)), made((84, 28, 48, 0))
print("MADE", [sum(len(p["t"]) for p in x) for x in (near, far)])
def plain(p): return dict(kind=p["kind"], v=[round(x, 4) for x in p["v"].ravel().tolist()], n=[round(x, 2) for x in p["n"].ravel().tolist()],
    shade=[round(x, 2) for x in p["shade"].tolist()], t=p["t"].ravel().tolist())
with open(out, "w") as f: json.dump(dict(near=[plain(p) for p in near], far=[plain(p) for p in far]), f, separators=(",", ":"))

if preview:
    COLOUR = dict(cloth=(.36,.05,.08), shell=(.035,.03,.035), arms=(.10,.065,.045), plate=(.8,.6,.3))
    sc = bpy.context.scene
    for o in list(sc.collection.all_objects): bpy.data.objects.remove(o)
    mat = bpy.data.materials.new("m"); mat.use_nodes = True; nt = mat.node_tree
    at = nt.nodes.new("ShaderNodeVertexColor"); at.layer_name = "c"; nt.links.new(at.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"]); nt.nodes["Principled BSDF"].inputs["Roughness"].default_value = .8
    def show(parts, x, back=0):
        for p in parts:
            m = bpy.data.meshes.new("p"); v = p["v"]; m.from_pydata([(a + x, back - c, b) for a, b, c in v], [], p["t"].tolist())
            c = m.color_attributes.new("c", "FLOAT_COLOR", "POINT"); base = np.array(COLOUR[p["kind"]])
            c.data.foreach_set("color", np.concatenate([base*(p["shade"])[:, None], np.ones((len(v), 1))], 1).ravel())
            m.materials.append(mat); m.polygons.foreach_set("use_smooth", [True]*len(m.polygons)); m.update()
            m.normals_split_custom_set_from_vertices([(a, -c, b) for a, b, c in p["n"]])
            sc.collection.objects.link(bpy.data.objects.new("p", m))
    for i in range(5):
        show(near, i*.62); show(far, i*.62, 1.05)
    sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 2.5; sc.collection.objects.link(sun)
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.35, .38, .45, 1)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam
    from mathutils import Vector
    sc.render.engine = "BLENDER_EEVEE"; sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = 1600, 560
    for name, at, to, lens in (("back", (1.9, 3.1, 1.5), (1.24, .3, .6), 34), ("front", (.5, -2.4, 1.35), (1.24, 0, .55), 34)):
        cam.location = at; cam.rotation_euler = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); cam.data.lens = lens
        sun.rotation_euler = (math.radians(50), 0, math.radians(25 if name != "back" else 205))
        sc.render.filepath = os.path.join(preview, name + ".png"); bpy.ops.render.render(write_still=True)
