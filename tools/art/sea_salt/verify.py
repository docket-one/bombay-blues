import bpy, pathlib,math
root=pathlib.Path.cwd()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.fbx_import(filepath=str(root/'sea_salt.fbx'))
names={}
for ob in bpy.context.scene.objects:
    if ob.type!='MESH':continue
    me=ob.data
    me.calc_loop_triangles()
    assert len(me.uv_layers)>0
    assert all(math.isfinite(v) for p in me.uv_layers[0].data for v in p.uv)
    names[ob.name]=len(me.loop_triangles)
    print(ob.name,len(me.loop_triangles),ob.dimensions,ob.location)
print(sum(names.values()))
assert len(names)==6
