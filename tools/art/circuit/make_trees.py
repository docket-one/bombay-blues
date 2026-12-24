# Four park trees, grown here and photographed once from the side: colour, cover and which way each leaf faces,
# so the game can light the same picture by sun, by lamps or under cloud.
#   blender -b --python make_trees.py -- <work folder>
import bpy, sys, math, random, os
import numpy as np
from mathutils import Vector, Matrix
out = sys.argv[-1]; bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def mat(name, mode):
    m = bpy.data.materials.new(name); m.use_nodes = True; n = m.node_tree.nodes; l = m.node_tree.links; n.clear()
    e = n.new('ShaderNodeEmission'); o = n.new('ShaderNodeOutputMaterial'); l.new(e.outputs[0], o.inputs[0])
    a = n.new('ShaderNodeAttribute'); a.attribute_name = mode; l.new(a.outputs[0], e.inputs[0]); return m
mats = {k: mat(k, k) for k in ('Col', 'Nor')}
def tree(seed, kind):
    r = random.Random(seed); V, F, C, N = [], [], [], []
    def quad(p, u, v, c, nn):
        i = len(V); V.extend([p-u-v, p+u-v, p+u+v, p-u+v]); F.append((i, i+1, i+2, i+3)); C.append(c); N.append(nn)
    def limb(a, b, r0, r1):
        d = (b-a).normalized(); s = d.cross(Vector((0, 1, 0))); s = s.normalized() if s.length > .01 else Vector((1, 0, 0)); t = s.cross(d); i = len(V)
        for q, rr in ((a, r0), (b, r1)):
            for k in range(7): an = k*math.tau/7; V.append(q + s*math.cos(an)*rr + t*math.sin(an)*rr)
        for k in range(7):
            an = (k+.5)*math.tau/7; F.append((i+k, i+(k+1) % 7, i+7+(k+1) % 7, i+7+k)); C.append((.085, .062, .045)); N.append(s*math.cos(an)+t*math.sin(an))
    lumps = []
    if kind == 'pine':     # an umbrella pine: a bare trunk and a flat crown
        limb(Vector((0, 0, 0)), Vector((.25, 0, 7.5)), .28, .17)
        for i in range(9): lumps.append((Vector((r.uniform(-2.9, 2.9), r.uniform(-2.2, 2.2), 8.6 + r.uniform(-.35, .55))), r.uniform(1.2, 1.9), .42))
        base = ((.030, .066, .026), (.075, .130, .040))
    elif kind == 'cypress':
        limb(Vector((0, 0, 0)), Vector((0, 0, 3)), .2, .15)
        for i in range(13): z = 1.1 + i*.78; lumps.append((Vector((r.uniform(-.15, .15), r.uniform(-.15, .15), z)), 1.0*(1-(i/13)**2.2)+.22, 1.15))
        base = ((.018, .046, .024), (.045, .090, .036))
    else:                  # an old plane or horse chestnut: a broad crown on heavy limbs
        limb(Vector((0, 0, 0)), Vector((0, 0, 3.0)), .42, .30)
        for i in range(19):
            a = r.uniform(0, math.tau); z = r.uniform(3.4, 9.6); w = 3.5*math.sin(min(1, (z-2.3)/5.4)*math.pi*.62)*r.uniform(.35, 1)
            p = Vector((math.cos(a)*w, math.sin(a)*w*.8, z)); lumps.append((p, r.uniform(1.15, 1.9), .8)); limb(Vector((0, 0, 2.6)), p, .13, .04)
        base = ((.034, .078, .020), (.115, .185, .042)) if kind == 'broad' else ((.050, .080, .018), (.185, .190, .040))
    for c, rad, squash in lumps:
        for i in range(int(900*rad*rad)):
            d = Vector((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1))).normalized(); dist = rad*(r.random()**.28)*(1+.14*math.sin(9*d.x+seed)+.12*math.sin(11*d.z))
            p = c + Vector((d.x, d.y, d.z*squash))*dist; nn = (d*1.0 + Vector((r.gauss(0, .28), r.gauss(0, .28), r.gauss(.15, .28)))).normalized()
            u = nn.cross(Vector((r.random(), r.random(), r.random()))).normalized(); s = r.uniform(.055, .115)*(1.15 if kind != 'cypress' else .8)
            deep = min(1, dist/rad)**2.4 * (.55+.45*max(0, min(1, (p.z-c.z)/rad*.6+.6))); k = r.random()*.55 + .45*deep
            quad(p, u*s, nn.cross(u)*s*.62, tuple((base[0][j]*(1-k)+base[1][j]*k)*(.35+.65*deep) for j in range(3)), nn)
    me = bpy.data.meshes.new(kind); me.from_pydata([tuple(v) for v in V], [], F); me.update()
    for name, data in (('Col', C), ('Nor', [(n.x*.5+.5, -n.y*.5+.5, n.z*.5+.5) for n in N])):
        at = me.color_attributes.new(name, 'FLOAT_COLOR', 'CORNER'); at.data.foreach_set('color', np.repeat(np.c_[np.array(data, 'f'), np.ones(len(data), 'f')], [len(f) for f in F], axis=0).ravel())
    o = bpy.data.objects.new(kind, me); sc.collection.objects.link(o); o.data.materials.append(mats['Col']); return o
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'; cam.data.ortho_scale = 12
cam.location = (0, -40, 5.9); cam.rotation_euler = (math.pi/2, 0, 0)
sc.render.engine = 'CYCLES'; sc.cycles.samples = 12; sc.cycles.use_denoising = False; sc.render.resolution_x = sc.render.resolution_y = 512; sc.render.film_transparent = True; sc.view_settings.view_transform = 'Raw'; sc.render.image_settings.color_mode = 'RGBA'; sc.render.image_settings.color_depth = '16'
for i, (seed, kind) in enumerate([(3, 'broad'), (8, 'autumn'), (5, 'pine'), (2, 'cypress')]):
    o = tree(seed, kind)
    for mode in ('Col', 'Nor'):
        o.data.materials[0] = mats[mode]; sc.render.filepath = f'{out}/tree-{i}-{mode}.png'; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(o)
