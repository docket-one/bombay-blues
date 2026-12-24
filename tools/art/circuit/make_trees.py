# Eight park trees (four kinds, two of each), grown here and photographed once from the side: colour, cover and which way
# each leaf faces, so the game can light the same picture by sun, by lamps or under cloud.
#   blender -b --python make_trees.py -- <work folder>
import bpy, sys, math, os
import numpy as np
out = sys.argv[-1]; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; SIZE = 1024
def mat(mode):
    m = bpy.data.materials.new(mode); m.use_nodes = True; n = m.node_tree.nodes; l = m.node_tree.links; n.clear()
    e = n.new('ShaderNodeEmission'); o = n.new('ShaderNodeOutputMaterial'); l.new(e.outputs[0], o.inputs[0])
    a = n.new('ShaderNodeAttribute'); a.attribute_name = mode; l.new(a.outputs[0], e.inputs[0]); return m
mats = {k: mat(k) for k in ('Col', 'Nor')}
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)
BASE = {'broad': ((.012, .030, .010), (.060, .105, .028)), 'warm': ((.022, .034, .009), (.105, .120, .028)), 'pine': ((.010, .024, .013), (.036, .068, .028)), 'cypress': ((.008, .021, .012), (.026, .052, .024))}
def tree(seed, kind):
    r = np.random.default_rng(seed); V, F, C, N = [], [], [], []; count = 0
    def limb(a, b, r0, r1, k=8):
        nonlocal count
        a, b = np.array(a, float), np.array(b, float); d = unit(b-a); s = unit(np.cross(d, (.1, 1, .05))); t = np.cross(s, d); an = np.arange(k)*math.tau/k; ring = np.cos(an)[:, None]*s + np.sin(an)[:, None]*t
        V.append(np.r_[a + ring*r0, b + ring*r1]); j = np.arange(k); F.append(np.c_[j, (j+1) % k, k+(j+1) % k, k+j] + count); count += 2*k
        C.append(np.repeat([[.050, .040, .032]], k, 0) * r.uniform(.6, 1.2, (k, 1))); N.append(ring)
    lumps = []       # centre, radius, how flat
    if kind == 'pine':      # an umbrella pine: a bare forked trunk under a flat crown
        lean = r.uniform(-.5, .5); fork = np.array([lean*.6, 0, 6.2]); limb((0, 0, 0), fork, .30, .20)
        for i in range(34):
            a = r.uniform(0, math.tau); w = 3.5*math.sqrt(r.random()); p = np.array([lean + math.cos(a)*w, math.sin(a)*w*.8, 8.5 + 1.0*(1-(w/3.5)**2) + r.uniform(-.25, .25)]); lumps.append((p, r.uniform(.55, 1.0), .5))
            if i % 3 == 0: limb(fork, p, .11, .03)
    elif kind == 'cypress':
        limb((0, 0, 0), (0, 0, 3), .2, .15)
        for i in range(46): z = .9 + i/46*9.9; w = 1.05*(1-(i/46)**2.4)+.10; a = r.uniform(0, math.tau); lumps.append((np.array([math.cos(a)*w*.45, math.sin(a)*w*.45, z]), w*.62+.10, 1.5))
    else:                   # an old plane or horse chestnut: a tall broad crown in many tufts, on heavy limbs
        limb((0, 0, 0), (r.uniform(-.2, .2), 0, 3.1), .40, .29); wide = r.uniform(3.2, 3.9); top = r.uniform(10.2, 11.0)
        for i in range(74):
            a = r.uniform(0, math.tau); q = r.random(); z = 2.9 + (top-3.5)*q; w = wide*math.sin(min(1, (q+.16)/1.12)*math.pi)**.62 * r.uniform(.45, 1)
            p = np.array([math.cos(a)*w, math.sin(a)*w*.85, z]); lumps.append((p, r.uniform(.55, 1.12), .74))
            if i % 6 == 0: limb((0, 0, r.uniform(2.6, 4)), p, .13, .03)
    mid = np.mean([p for p, _, _ in lumps], 0); low = min(p[2] for p, _, _ in lumps); high = max(p[2] for p, _, _ in lumps); size = max(np.linalg.norm((p-mid)*(1, 1, .8)) for p, _, _ in lumps)
    dark, light = np.array(BASE[kind][0]), np.array(BASE[kind][1])
    for c, rad, squash in lumps:
        n = int(2600*rad*rad); d = unit(r.normal(0, 1, (n, 3))); dist = rad*(r.random(n)**.30)*(1 + .20*np.sin(7*d[:, 0]+seed+c[0]*3) + .16*np.sin(9*d[:, 2]+c[2]*5))
        p = c + d*np.array([1, 1, squash])*dist[:, None]; nn = unit(d*.8 + unit(p-mid)*.55 + r.normal((0, 0, .12), .30, (n, 3)))
        u = unit(np.cross(nn, r.normal(0, 1, (n, 3)))); v = np.cross(nn, u); s = r.uniform(.034, .074, (n, 1))*(.8 if kind == 'cypress' else 1.); u = u*s; v = v*s*(.24 if kind == 'pine' else .60)
        V.append(np.stack([p-u, p-v*.9+u*.1, p+u, p+v*.9+u*.1], 1).reshape(-1, 3)); F.append(np.arange(4*n).reshape(-1, 4) + count); count += 4*n
        # Dark inside a tuft, dark inside the crown, dark underneath: that is what gives a tree its depth.
        tuft = np.clip(dist/rad, 0, 1)**2.2 * np.clip((p[:, 2]-c[2])/(rad*squash)*.5+.62, .12, 1); crown = np.clip(np.linalg.norm((p-mid)*(1, 1, .8), axis=1)/size, 0, 1)**1.5; under = np.clip((p[:, 2]-low)/(high-low+.01), 0, 1)
        open_ = np.clip(.10 + .90*tuft*(.35+.65*crown)*(.50+.50*under), 0, 1); k = (r.random(n)*.5 + .5*tuft)[:, None]
        C.append((dark*(1-k)+light*k)*(.20+1.0*open_)[:, None]*r.uniform(.82, 1.18, (n, 1))); N.append(nn)
    V, F, C, N = (np.concatenate(q) for q in (V, F, C, N)); me = bpy.data.meshes.new(kind); me.vertices.add(len(V)); me.vertices.foreach_set('co', V.astype('f').ravel()); me.loops.add(4*len(F)); me.loops.foreach_set('vertex_index', F.astype('i').ravel())
    me.polygons.add(len(F)); me.polygons.foreach_set('loop_start', np.arange(len(F), dtype='i')*4); me.update(calc_edges=True)
    for name, data in (('Col', C), ('Nor', np.c_[N[:, 0], -N[:, 1], N[:, 2]]*.5+.5)):
        at = me.attributes.new(name, 'FLOAT_COLOR', 'FACE'); at.data.foreach_set('color', np.c_[data, np.ones(len(data))].astype('f').ravel())
    o = bpy.data.objects.new(kind, me); sc.collection.objects.link(o); o.data.materials.append(mats['Col']); print('TREE', kind, seed, len(F)); return o
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 12
cam.location = (0, -40, 5.9); cam.rotation_euler = (math.pi/2, 0, 0)
sc.render.engine = 'CYCLES'; sc.cycles.samples = 10; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 0; sc.render.threads_mode = 'FIXED'; sc.render.threads = max(2, (os.cpu_count() or 4) - 4)
sc.render.resolution_x = sc.render.resolution_y = SIZE; sc.render.film_transparent = True; sc.view_settings.view_transform = 'Raw'; sc.render.image_settings.file_format = 'OPEN_EXR'; sc.render.image_settings.color_mode = 'RGBA'; sc.render.image_settings.color_depth = '16'
for i, (seed, kind) in enumerate([(3, 'broad'), (8, 'warm'), (5, 'pine'), (2, 'cypress'), (14, 'broad'), (21, 'warm'), (17, 'pine'), (9, 'cypress')]):
    o = tree(seed, kind); got = {}
    for mode in ('Col', 'Nor'):
        o.data.materials[0] = mats[mode]; sc.render.filepath = f'{out}/tree.exr'; bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(f'{out}/tree.exr', check_existing=False); a = np.empty(SIZE*SIZE*4, 'f'); im.pixels.foreach_get(a); got[mode] = a.reshape(SIZE, SIZE, 4)[::-1]; bpy.data.images.remove(im)
    np.savez(f'{out}/tree-{i}.npz', **got); bpy.data.objects.remove(o)
