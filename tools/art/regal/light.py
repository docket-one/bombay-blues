# Puts a place into Blender, lights it, and looks at it or bakes it. A place sets PLACE, LIGHTS, LOOKS, LOW, DIM and ROOM.
def mesh(name, S):
    P = np.array([q[0] for q in S]).reshape(-1, 3); m = bpy.data.meshes.new(name); m.from_pydata(P.tolist(), [], np.arange(len(P)).reshape(-1, 4).tolist()); m.uv_layers.new(name='art').data.foreach_set('uv', np.array([q[1] for q in S]).ravel()); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o)
    keys = sorted({(q[2], q[3]) for q in S}); idx = {k: i for i, k in enumerate(keys)}
    for lay, glow in keys:
        t = bpy.data.materials.new('m'); t.use_nodes = True; N = t.node_tree; b = N.nodes['Principled BSDF']; i = N.nodes.new('ShaderNodeTexImage'); i.image = bpy.data.images.load(f'{OUT}/{NAMES[lay]}.png', check_existing=True); N.links.new(i.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .55; b.inputs['Specular IOR Level'].default_value = .3
        if glow: N.links.new(i.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = glow
        m.materials.append(t)
    m.polygons.foreach_set('material_index', [idx[(q[2], q[3])] for q in S]); m.update(); return o
[bpy.data.objects.remove(o) for o in list(bpy.data.objects)]
wl, th = mesh('Walls', WALLS), mesh('Things', THINGS); sc = bpy.context.scene; sc.render.engine = 'CYCLES'; pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); [setattr(d, 'use', d.type == 'OPTIX') for d in pr.devices]; sc.cycles.device = 'GPU'; sc.cycles.samples = SPP; sc.cycles.max_bounces = 6; sc.cycles.diffuse_bounces = 5; sc.cycles.sample_clamp_indirect = 6
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 0
def area(at, size, power, col, turn=(0, 0, 0)): l = bpy.data.lights.new('l', 'AREA'); l.shape = 'RECTANGLE'; l.size, l.size_y = size; l.energy = power; l.color = col; o = bpy.data.objects.new('l', l); o.location = at; o.rotation_euler = turn; bpy.context.collection.objects.link(o)
[area(*l) for l in LIGHTS]
if MODE == 'look':
    sc.cycles.use_denoising = True; sc.render.resolution_x, sc.render.resolution_y = 960, 600; sc.view_settings.view_transform = 'AgX'; cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.lens_unit = 'FOV'; import mathutils
    for i, (a, b) in enumerate(LOOKS): cam.data.angle = 1.45; cam.location = a; cam.rotation_euler = (mathutils.Vector(b) - mathutils.Vector(a)).to_track_quat('-Z', 'Y').to_euler(); sc.render.filepath = f'{OUT}/look{i}.png'; bpy.ops.render.render(write_still=True)
else: run('bake.py')
