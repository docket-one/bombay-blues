# Blender: dresses the CC0 Quaternius body as a footballer. blender -b --python make_player.py -- <out folder>
import bpy,bmesh,sys,math
from mathutils import Vector
out=sys.argv[-1]
B="C:/Dev/gfc-src/characters/Universal Base Characters[Standard]/"
T=B+"Base Characters/"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=T+"Unity/Superhero_Male_FullBody.fbx")
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
body=bpy.data.objects['SuperHero_Male']
def world(b,tail=False):
    b=arm.data.bones[b]; return arm.matrix_world@(b.tail_local if tail else b.head_local)
SEG={'upperarm':('lowerarm',.80),'lowerarm':('hand',.86),'thigh':('calf',.88),'calf':('foot',.92)}
axis={}
for side in 'lr':
    for a,(b,s) in SEG.items(): axis[f'{a}_{side}']=(world(f'{a}_{side}'),world(f'{b}_{side}'),s)
    axis[f'clavicle_{side}']=(world('spine_03'),world(f'upperarm_{side}'),.90)
sp=[('pelvis','spine_01',.93),('spine_01','spine_02',.90),('spine_02','spine_03',.87),('spine_03','neck_01',.86),('neck_01','Head',.86)]
for a,b,s in sp: axis[a]=(world(a),world(b),s)
def slim(o):
    names=[g.name for g in o.vertex_groups]; m=o.matrix_world; mi=m.inverted()
    for v in o.data.vertices:
        p=m@v.co; d=Vector(); tot=0
        for g in v.groups:
            n=names[g.group]; tot+=g.weight
            if n in axis:
                a,b,s=axis[n]; ab=b-a; t=(p-a).dot(ab)/ab.length_squared
                if n not in('clavicle_l','clavicle_r'): t=t
                c=a+ab*t; d+=(p-c)*(s-1)*g.weight
        if tot>0: v.co=mi@(p+d/tot)
slim(body)
me=body.data; M=body.matrix_world.copy()
me.transform(M); body.matrix_world.identity()
par=body.parent
def mat(n,c,r=.7):
    m=bpy.data.materials.new(n); m.diffuse_color=(*c,1); m.use_nodes=True
    b=m.node_tree.nodes.get('Principled BSDF'); b.inputs['Base Color'].default_value=(*c,1); b.inputs['Roughness'].default_value=r; return m
me.materials.clear()
skin=mat('Skin',(.5,.3,.2)); 
img=bpy.data.images.load(next(__import__('pathlib').Path(B).rglob('T_Superhero_Male_Dark*.png')).as_posix())
n=skin.node_tree; t=n.nodes.new('ShaderNodeTexImage'); t.image=img; n.links.new(t.outputs[0],n.nodes['Principled BSDF'].inputs['Base Color'])
for m in (skin,mat('Kit',(.95,.32,.05)),mat('Kit2',(1,1,1))): me.materials.append(m)
kit=bpy.data.materials['Kit'].node_tree; t=kit.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load('C:/Dev/gfc-src/kit0.png'); kit.links.new(t.outputs[0],kit.nodes['Principled BSDF'].inputs['Base Color'])
bm=bmesh.new(); bm.from_mesh(me); bm.normal_update()
SL=.395
def region(c):
    x=abs(c.x)
    if c.z>1.53: return 0
    if c.z>1.3 and x>SL: return 0
    if c.z>.985 or x>.3:
        if x<.085+max(0,(1.50-c.z))*2 and c.z>1.475: return 0
        return 1
    if c.z>.60: return 2
    if c.z>.475: return 0
    if c.z>.115: return 3
    return 4
def piece(faces_ok,idx,smooth,push,hem):
    fs=[f for f in base if faces_ok(f.calc_center_median())]
    g=bmesh.ops.duplicate(bm,geom=fs+list({e for f in fs for e in f.edges})+list({v for f in fs for v in f.verts}))['geom']
    nf=[e for e in g if isinstance(e,bmesh.types.BMFace)]; nv=[e for e in g if isinstance(e,bmesh.types.BMVert)]; ne=[e for e in g if isinstance(e,bmesh.types.BMEdge)]
    # one skin: seams of the texture map would tear apart when smoothed
    bmesh.ops.remove_doubles(bm,verts=nv,dist=1e-4)
    nf=[f for f in nf if f.is_valid]; nv=[v for v in nv if v.is_valid]
    for f in nf: f.material_index=idx; f.smooth=True
    s=set(nv)
    if idx==4:
        for v in nv:
            if v.co.y>.03: v.co.z=min(v.co.z,.075)
    edge={v for v in nv if any(len(e.link_faces)==1 for e in v.link_edges)}
    for _ in range(smooth):
        new={}
        for v in nv:
            nb=[e.other_vert(v) for e in v.link_edges if e.other_vert(v) in s and (v not in edge or e.other_vert(v) in edge)]
            if nb: new[v]=v.co.lerp(sum((q.co for q in nb),Vector())/len(nb),.5)
        for v,c in new.items(): v.co=c
        for v in edge:
            c=v.co
            if idx==1 and abs(c.x)>.3: c.x=math.copysign(SL,c.x)
            elif idx==1 and c.z<1.1: c.z=.925
            elif idx==2: c.z=.605 if c.z<.75 else 1.0
            elif idx==3: c.z=.488 if c.z>.3 else .105
            elif idx==4: c.z=.135
    for v in nv: v.normal_update()
    bm.normal_update()
    for v in nv: v.co+=v.normal*push(v.co)
    # a hem with thickness
    be=[e for e in {e for f in nf for e in f.edges} if len(e.link_faces)==1]
    r=bmesh.ops.extrude_edge_only(bm,edges=be)['geom']
    rv=[e for e in r if isinstance(e,bmesh.types.BMVert)]
    for f in (e for e in r if isinstance(e,bmesh.types.BMFace)): f.material_index=idx; f.smooth=True
    bm.normal_update()
    for v in rv:
        c=hem(v.co); v.co+=(c-v.co).normalized()*.014
    return nf
base=[f for f in bm.faces]
keep_reg={f:region(f.calc_center_median()) for f in base}
def near(b1,b2):
    a,b=world(b1),world(b2)
    return lambda p:(a+(b-a)*max(-.5,min(1.5,(p-a).dot(b-a)/(b-a).length_squared)))
def limb(kind):
    def h(p):
        s='l' if p.x<0 else 'r'
        if kind=='leg': return near(f'thigh_{s}',f'calf_{s}')(p) if p.z<.8 else Vector((0,0,p.z))
        if kind=='calf': return near(f'calf_{s}',f'foot_{s}')(p)
        return near(f'upperarm_{s}',f'lowerarm_{s}')(p) if abs(p.x)>.25 else Vector((0,-.02,p.z))
    return h
def cloth(p): 
    if abs(p.x)>.2 and p.z>1.3: return .014+.022*min(1,max(0,(abs(p.x)-.2)/.2))
    return .012+.018*max(0,min(1,(1.25-p.z)/.3))
shirt=piece(lambda c:region(c)==1 or(.94<c.z<=.985 and abs(c.x)<.3),1,22,cloth,limb('arm'))
shorts=piece(lambda c:region(c)==2 or(.985<c.z<1.02 and abs(c.x)<.3),2,12,lambda p:.008+.018*max(0,min(1,(.95-p.z)/.33)),limb('leg'))
socks=piece(lambda c:region(c)==3 or .475<c.z<.49 and False,3,2,lambda p:.006,limb('calf'))
boots=piece(lambda c:region(c)==4 or c.z<.135,4,14,lambda p:.013,limb('calf'))
# skin hidden under cloth goes; a strip stays under every hem
gone=[f for f in base if (lambda c:(region(c)==1 and abs(c.x)<SL-.05) or(region(c)==2 and c.z>.66) or(region(c)==3 and c.z<.44) or region(c)==4)(f.calc_center_median())]
bmesh.ops.delete(bm,geom=gone,context='FACES')
bm.normal_update()
tuck={v for f in base if f.is_valid and region(f.calc_center_median()) in(1,2,3) for v in f.verts}|{v for f in base if f.is_valid for v in f.verts if 1.40<v.co.z<1.505 and .06<abs(v.co.x)<.3}
for v in tuck: v.co-=v.normal*.014
# cloth lies flat on a front and a back half, for the kit picture
uv=bm.loops.layers.uv.active
for f in bm.faces:
    if f.material_index in(1,2):
        back=f.normal.y<0
        for l in f.loops:
            p=l.vert.co; l[uv].uv=((.5-p.x)*.5 if not back else .5+(p.x+.5)*.5,.25+(p.z-.55)*.75)
for f in bm.faces:
    if f.material_index==4 and f.calc_center_median().z<.022: f.material_index=5
    if f.material_index>=3:
        # socks and boots: flat colours along the bottom of the kit picture
        for l in f.loops: l[uv].uv=({3:.125,4:.375,5:.625}[f.material_index],.02+.2*min(1,l.vert.co.z/.5))
    if f.material_index: f.material_index=1
bm.to_mesh(me); bm.free(); me.update()
for o in bpy.data.objects:
    if o.type=='MESH' and o is not body:
        slim(o)
# hair, already placed on this head's bone
def hair(name):
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=B+f"Hairstyles/Rigged to Head Bone/FBX (Unity)/{name}.fbx")
    new=[o for o in bpy.data.objects if o not in before]
    print(name,[(o.name,o.type,tuple(round(x,2) for x in o.dimensions)) for o in new]); return new
for m in bpy.data.materials:
    if m.name.startswith(('MI_Eyes','MI_Hair')):
        q='T_Eye_Brown*.png' if 'Eyes' in m.name else 'T_Hair_1_BaseColor*.png'
        f=next(__import__('pathlib').Path(B).rglob(q),None)
        for n in m.node_tree.nodes:
            if n.type=='TEX_IMAGE':
                if f and n.outputs[0].links and n.outputs[0].links[0].to_socket.name=='Base Color': n.image=bpy.data.images.load(f.as_posix())
                else: m.node_tree.nodes.remove(n)
H=hair('Hair_SimpleParted')
for o in H:
    if o.type=='MESH':
        for i,m in enumerate(o.data.materials): o.data.materials[i]=bpy.data.materials.get('Hair') or mat('Hair',(.05,.03,.02),.5)
print('triangles',sum(len(p.vertices)-2 for p in me.polygons))
for o in bpy.data.objects: o.hide_render=o.type!='MESH'
sc=bpy.context.scene; cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam
cam.data.type='ORTHO'; cam.data.ortho_scale=2.0
for e,r in((3,(.8,.2,.5)),(1.5,(.9,-.3,3.5))):
    sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sun.data.energy=e; sun.rotation_euler=r; sc.collection.objects.link(sun)
w=bpy.data.worlds.new('w'); sc.world=w; w.color=(.35,.38,.42)
sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=700; sc.render.resolution_y=700
for n,a in(('front',math.pi),('side',math.pi*1.7),('back',0)):
    cam.location=(math.sin(a)*5,-math.cos(a)*5,.95); cam.rotation_euler=(math.pi/2,0,a); sc.render.filepath=f'{out}/{n}.png'; bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath='C:/Dev/gfc-src/player.blend')
# one skinned mesh for Unity
bpy.ops.object.select_all(action='DESELECT')
ms=[o for o in bpy.data.objects if o.type=='MESH']
for o in ms:
    o.hide_set(False); o.select_set(True)
    for m in o.modifiers:
        if m.type=='ARMATURE': m.object=arm
bpy.context.view_layer.objects.active=body; bpy.ops.object.join(); body.name='Player'
me.materials.pop(index=2) if False else None
for i in range(len(body.material_slots)-1,-1,-1):
    if not any(p.material_index==i for p in body.data.polygons): body.active_material_index=i; bpy.ops.object.material_slot_remove()
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True)
for n,ratio in((1,.34),(2,.10)):
    c=body.copy(); c.data=body.data.copy(); c.name=f'Player_{n}'; sc.collection.objects.link(c)
    d=c.modifiers.new('d','DECIMATE'); d.ratio=ratio; bpy.context.view_layer.objects.active=c
    bpy.ops.object.modifier_move_to_index(modifier='d',index=0); bpy.ops.object.modifier_apply(modifier='d'); c.select_set(True)
    print('lighter',n,sum(len(p.vertices)-2 for p in c.data.polygons))
body.name='Player_0'; body.select_set(True)
bpy.ops.export_scene.fbx(filepath='C:/Dev/gfc-src/Footballer.fbx',use_selection=True,add_leaf_bones=False,bake_anim=False,mesh_smooth_type='FACE',object_types={'ARMATURE','MESH'})
print('materials',[m.name for m in body.data.materials],'total',sum(len(p.vertices)-2 for p in body.data.polygons))
