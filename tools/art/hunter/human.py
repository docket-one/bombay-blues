# Hunter Inbound's two bodies: a head, a chest and two huge arms that carry it, so everything you see is something you move.
#   blender -b --python human.py -- <player|monster> <folder> [rig]     (pictures, or with rig the game's version)
# Set BLENDER_USER_RESOURCES to an empty folder first: starting clean otherwise clears unpacked add-on libraries.
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sculpt import *
who, out = sys.argv[sys.argv.index('--') + 1:][:2]; os.makedirs(out, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
unit = lambda a: np.array(a, float) / np.linalg.norm(a)
CLAW = ((-.120, 1.0, -.08), (.115, .96, .12)); TWO = ((-.115, 1.0, -.09), (.115, .95, .13))   # each finger: where across the palm, how long, how far it spreads
def hand(P, wrist, f, n, size, thick, pad, fingers=CLAW, nail=0):  # f: where the fingers point, n: out of the palm. Thumb on the inside. size: wrist to middle fingertip
    f = unit(f); n = unit(np.array(n) - f * np.dot(n, f)); s = np.cross(f, -n); s = s if s[0] > 0 else -s; w = np.array(wrist, float); at = lambda a, b, c: tuple(w + (f * a + s * b + n * c) * size)
    T = np.stack([s, f, -n], 1).astype(F)
    d = ell(P, at(.24, 0, 0), (.225 * size, .27 * size, .115 * size), T)
    for x, reach, splay in fingers:
        a, b, c, e = at(.40, x, -.01), at(.40 + (reach - .40) * .42, x + splay * .3, -.045), at(.40 + (reach - .40) * .75, x + splay * .62, -.015), at(reach, x + splay, .05)
        g = smin(smin(cone(P, a, b, thick * 1.12, thick), cone(P, b, c, thick, thick * .92), .01), cone(P, c, e, thick * .92, thick * .80), .01)
        if nail: g = smin(g, smin(cone(P, at(reach - .01, x + splay, .035), at(reach + .10, x + splay * 1.08, .055), thick * .62, thick * .36), cone(P, at(reach + .10, x + splay * 1.08, .055), at(reach + .19, x + splay * 1.1, .115), thick * .36, .006), .01), .008)
        if pad: g = smin(g, ell(P, at(reach - .01, x + splay, .06), (pad, pad * 1.1, pad * .55), T), .012)
        d = smin(d, g, thick * .7)
    a, b, c = at(.12, -.13, .03), at(.36, -.33, .09), at(.58, -.40, .10); g = smin(cone(P, a, b, thick * 1.35, thick * 1.05), cone(P, b, c, thick * 1.05, thick * .85), .01)
    if nail: g = smin(g, cone(P, c, at(.76, -.43, .16), thick * .55, .006), .008)
    if pad: g = smin(g, ell(P, c, (pad * 1.05, pad * 1.1, pad * .6), T), .012)
    return smin(d, g, thick * .9)
def socket(d, A, eye, gaze, r):
    g = unit(gaze); q = A - v(*eye); along = q @ v(*g); off = np.linalg.norm(q - along[:, None] * v(*g), axis=1)
    return smax(d, -np.minimum(np.linalg.norm(q, axis=1) - r * 1.03, np.maximum(off - r * .86, -along)), r * .10)
# The same joints in both, so both move by the same rules. No legs: the arms do the walking. Metres, right side.
if who == 'player':  # kept simple: a rounded head, a pill of a body, two tubes for arms
    EYE, GAZE, ER = (.062, .134, .957), (.05, .99, .02), .066
    def whole(P, cut=True):
        A = np.c_[np.abs(P[:, 0]), P[:, 1:]]; x = A[:, 0]
        d = smin(ell(A, (0, .000, .985), (.168, .165, .170)), ell(A, (0, .030, .865), (.158, .150, .120)), .10)                   # a tall, soft head
        d = smin(d, ell(A, (0, .125, .845), (.122, .075, .075)), .05); d = smin(d, ell(A, (.063, .095, .955), (.080, .072, .080)), .04)
        d = smax(d, -ell(A, (.020, .200, .880), (.0075, .014, .0095)), .005)
        ear = ell(A, (.182, -.015, .945), (.040, .024, .056)); d = smin(d, smax(ear, -ell(A, (.194, .010, .943), (.024, .020, .036)), .010), .02)
        t = tube(P[:, [0, 2, 1]] * v(1, 1, -1), [(0, .285, .010, .120, .100), (0, .36, .005, .160, .135), (0, .50, .005, .178, .148), (0, .64, .015, .185, .142), (0, .74, .020, .150, .120)], 16)
        arm = smin(ell(A, (.200, -.015, .690), (.095, .092, .092)), rope(A, [(.200, -.015, .690), (.345, -.095, .555), (.425, -.100, .390), (.440, .010, .210), (.450, .105, .095)], [.084, .082, .080, .075, .068], 28), .05)
        arm = smin(arm, hand(A, (.450, .125, .075), (.04, 1, -.10), (0, -.10, -1), .350, .0480, 0, TWO), .04)
        d = smin(d, t, .050); d = smin(d, arm, .055)
        m = np.maximum(np.abs(P[:, 2] - .818 - .006 * np.cos(x * 30)) - .010 * np.sqrt(np.clip(1 - (x / .102)**2, 0, 1)) - .001, np.maximum(x - .102, .07 - P[:, 1])); d = smax(d, -m, .006) if cut else d
        return socket(d, A, EYE, GAZE, ER) if cut else d
    def bare(P):
        A = np.c_[np.abs(P[:, 0]), P[:, 1:]]
        f = smin(ell(A, (.060, .16, .955), (.080, .13, .080)), ell(A, (0, .17, .845), (.132, .17, .090)), .05); q = ell(A, (0, .17, .490), (.128, .13, .185))
        return np.minimum(np.minimum(f, q), np.maximum(np.maximum(.34 - A[:, 0], .10 - A[:, 1]), A[:, 2] - .042))
    box = ((-.90, -.32, -.03), (.90, .60, 1.22), .0046); furc, facec, eyec = (.04, .62, .05), (.27, .25, .235), (.94, .94, .90); shots = [((1.15, 2.05, .95), 50, (0, .05, .55)), ((2.5, .25, .8), 50, (0, .10, .55)), ((.18, 1.10, .98), 60, (0, .05, .88)), ((0, .215, .985), 14, (0, .75, .48)), ((.95, .95, .42), 55, (.46, .28, .06))]
else:
    EYE, GAZE, ER = (.120, .600, 2.190), (.12, .99, -.06), .034
    def whole(P, cut=True):
        A = np.c_[np.abs(P[:, 0]), P[:, 1:]]; x = A[:, 0]
        d = ell(A, (0, .360, 2.210), (.235, .260, .280)); d = smin(d, ell(A, (.110, .520, 2.080), (.120, .110, .130)), .08)                   # a long skull, hollow cheeks
        d = smin(d, ell(A, (0, .500, 1.970), (.220, .160, .120)), .07)                                                                        # a jaw too wide for it
        for n in (0, 1): d = smax(d, -ell(A, (.122, .585, 2.195), (.088, .115, .098)), .030)                                                  # empty sockets
        d = smax(d, -ell(A, (.026, .640, 2.075), (.018, .050, .036), turn((0, 1, .3))), .012)
        ear = ell(A, (.256, .27, 2.17), (.050, .026, .078), turn((.25, 1, 0))); ear = smax(ear, -ell(A, (.268, .300, 2.17), (.030, .024, .052)), .015); d = smin(d, ear, .03)
        t = smin(ell(A, (0, -.120, 1.700), (.440, .300, .280)), ell(A, (0, .020, 1.230), (.225, .185, .340)), .16); t = smin(t, ell(A, (0, -.05, .930), (.190, .165, .150)), .10)
        t = smin(t, cone(A, (0, -.10, 1.86), (0, .27, 2.10), .230, .165), .12); t = smin(t, ell(A, (.17, .09, 1.68), (.21, .13, .15)), .06)
        for i in range(4):                                                                                                                       # ribs
            z = 1.50 - i * .095; t = smin(t, rope(A, [(.045, .215 - i * .008, z + .02), (.170, .170 - i * .006, z + .015), (.235, .020, z + .06)], [.020, .024, .018], 8), .028)
        for i in range(7): t = smin(t, ell(P, (0, -.355 + i * .030, 1.88 - i * .135), (.030, .050, .040)), .03)                                 # knuckles of the spine
        arm = smin(ell(A, (.480, -.10, 1.780), (.185, .175, .185)), cone(A, (.480, -.10, 1.780), (.985, -.40, 1.080), .130, .090), .09)
        arm = smin(arm, cone(A, (.985, -.40, 1.080), (1.010, .300, .250), .105, .088), .07); arm = smin(arm, ell(A, (1.000, -.12, .750), (.118, .330, .120), turn((.02, .70, -.83))), .08)
        arm = smin(arm, hand(A, (1.010, .330, .170), (.03, 1, -.12), (0, -.12, -1), .860, .0700, 0, CLAW, 1), .06)
        d = smin(d, t, .06); d = smin(d, arm, .10)
        lip = 1.975 + .110 * np.clip(x / .20, 0, 1)**2; m = np.maximum(np.abs(P[:, 2] - lip) - .040 * np.sqrt(np.clip(1 - (x / .205)**2, 0, 1)) - .002, np.maximum(x - .205, .40 - P[:, 1])); return smax(d, -m, .010) if cut else d
    def bare(P):  # a pale cracked mask of a face, and raw hands
        A = np.c_[np.abs(P[:, 0]), P[:, 1:]]; return np.minimum(ell(A, (0, .58, 2.14), (.218, .17, .270)), np.maximum(.30 - A[:, 0], ell(A, (1.02, .70, .10), (.40, .62, .42))))
    box = ((-1.62, -.80, -.04), (1.62, 1.42, 2.62), .0100); furc, facec, eyec = (.060, .030, .036), (.66, .57, .43), (1.0, .16, .02); shots = [((2.9, 5.0, 2.1), 48, (0, .15, 1.25)), ((6.3, .5, 1.7), 48, (0, .15, 1.25)), ((.62, 2.7, 2.15), 60, (0, .35, 2.05)), ((0, .70, 2.22), 14, (0, 1.9, 1.10))]
if 'rig' in sys.argv: exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'rig.py')).read()); sys.exit()
pts, quads = skin(whole, *box); body = mesh('Body', pts, quads); modify(body, 'SMOOTH', factor=.5, iterations=2); thin(body, 24000)
def paint(o, c, rough=.45, glow=0, fuzz=0, crack=None):
    m = bpy.data.materials.new('m'); m.use_nodes = True; N = m.node_tree; b = N.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*c, 1); b.inputs['Roughness'].default_value = rough
    if glow: b.inputs['Emission Color'].default_value = (*c, 1); b.inputs['Emission Strength'].default_value = glow
    if fuzz or crack:
        n = N.nodes.new('ShaderNodeTexNoise' if fuzz else 'ShaderNodeTexVoronoi'); n.inputs['Scale'].default_value = fuzz or crack; r = N.nodes.new('ShaderNodeValToRGB'); g = N.nodes.new('ShaderNodeTexCoord'); N.links.new(g.outputs['Object'], n.inputs['Vector'])
        if fuzz: n.inputs['Detail'].default_value = 6; lo, hi, at = .52, 1.25, (.36, .64)
        else: n.feature = 'DISTANCE_TO_EDGE'; lo, hi, at = .10, 1.0, (.0, .035)
        for q, k, w in zip(r.color_ramp.elements, (lo, hi), at): q.color = (*[min(1, a * k) for a in c], 1); q.position = w
        u = N.nodes.new('ShaderNodeBump'); u.inputs['Strength'].default_value = .55; u.inputs['Distance'].default_value = .012; N.links.new(n.outputs[0], r.inputs[0]); N.links.new(r.outputs[0], b.inputs['Base Color']); N.links.new(r.outputs[0], u.inputs['Height']); N.links.new(u.outputs[0], b.inputs['Normal'])
    o.data.materials.append(m); return m
big = who == 'monster'; furm = paint(body, furc, .95, fuzz=16 if big else 42); paint(body, facec, .6, crack=9 if big else None); body.data.materials[1].name = 'bare'
V = np.array([q.co[:] for q in body.data.vertices], F); in_ = bare(V) < 0
for q in body.data.polygons: q.material_index = int(in_[list(q.vertices)].mean() > .5)
hair = body.modifiers.new('fur', 'PARTICLE_SYSTEM').particle_system.settings; hair.type = 'HAIR'; hair.count = 14000; hair.hair_length = .045 if big else .020; hair.child_type = 'INTERPOLATED'; hair.rendered_child_count = 12; hair.child_percent = 2
hair.root_radius = .9; hair.tip_radius = .1; hair.radius_scale = .0022 if big else .0012; hair.roughness_1 = .006; hair.roughness_endpoint = .010; hair.material = 1; hair.tangent_factor = .012; hair.object_align_factor = (0, 0, -.010)
g = body.vertex_groups.new(name='fur'); g.add([int(i) for i in np.where(~in_)[0]], 1, 'REPLACE'); body.particle_systems[0].vertex_group_density = 'fur'
if not big:  # short on the hands, so the fingers show, and near the eyes
    g = body.vertex_groups.new(name='long'); short = np.clip((.40 - V[:, 2]) / .30, 0, 1) * (np.abs(V[:, 0]) > .28) * .72; short = np.maximum(short, .6 * np.clip(1 - np.abs(bare(V)) / .035, 0, 1))
    for i, k in enumerate(short): g.add([i], float(1 - k), 'REPLACE')
    body.particle_systems[0].vertex_group_length = 'long'
for s in (1, -1):
    g = unit(GAZE) * (s, 1, 1); c = np.array(EYE) * (s, 1, 1)
    def orb(r, at, col, glow=0): bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=32, radius=r, location=tuple(at)); bpy.ops.object.shade_smooth(); paint(bpy.context.object, col, .06, glow)
    if big: orb(ER, c, eyec, 6)
    else:
        orb(ER, c, eyec); orb(ER * .50, c + g * ER * .57, (.004, .004, .004))
        import bmesh; b = bmesh.new(); bmesh.ops.create_uvsphere(b, u_segments=40, v_segments=28, radius=ER * 1.07)                        # a sleepy upper lid
        bmesh.ops.delete(b, geom=[q for q in b.verts if q.co.z < ER * (.30 - .05 * s * q.co.x / ER)], context='VERTS'); m = bpy.data.meshes.new('lid'); b.to_mesh(m); b.free(); o = bpy.data.objects.new('lid', m); bpy.context.scene.collection.objects.link(o); o.location = tuple(c); o.modifiers.new('t', 'SOLIDIFY').thickness = .004
        for q in m.polygons: q.use_smooth = True
        paint(o, tuple(a * .8 for a in facec), .6)
if big:  # a grin of teeth, along the lips
    for up in (1, -1):
        for i in range(13):
            x = -.180 + i * .030; z = 1.975 + .110 * (x / .20)**2; y = .50 + .150 * (1 - (x / .235)**2)**.5; h = (.075 if i % 3 else .105) * (1 - abs(x) * 1.6)
            bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=.0165, radius2=.003, depth=h, location=(x, y - .015, z + up * (.045 - h / 2)), rotation=(3.1416 if up > 0 else 0, 0, 0)); bpy.ops.object.shade_smooth(); paint(bpy.context.object, (.62, .50, .28), .35)
print('triangles', count(body)); look(out, who, (0, 0, 1), shots, (750, 750), 48)
