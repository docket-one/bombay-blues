# Blender: GFC's players, from the CC0 Quaternius body. blender -b --python make_player.py -- <out folder>
# Writes Footballer.fbx: Player_0/1/2 (three levels of detail), Aura (a simple closed body the light and the
# shadow are drawn from), five hairstyles in the head's rest place, and body.npz + ao.png for paint_suits.py.
import bpy,bmesh,sys,math,random,pathlib
import numpy as np
from mathutils import Vector,noise
out=sys.argv[-1]; B="C:/Dev/gfc-src/characters/Universal Base Characters[Standard]/"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=B+"Base Characters/Unity/Superhero_Male_FullBody.fbx")
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE'); body=bpy.data.objects['SuperHero_Male']
eyes,brows=bpy.data.objects['Eyes'],bpy.data.objects['Eyebrows']; sc=bpy.context.scene
bone=lambda n:arm.matrix_world@arm.data.bones[n].head_local
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(min(1,max(0,(x-a)/(b-a))))
# ---- Build: broad shoulders, narrow waist, long lean limbs
axis={}
for s in 'lr':
    for a,b,k in(('upperarm','lowerarm',.84),('lowerarm','hand',.88),('thigh','calf',.88),('calf','foot',.92)): axis[f'{a}_{s}']=(bone(f'{a}_{s}'),bone(f'{b}_{s}'),k)
for a,b,k in(('pelvis','spine_01',.90),('spine_01','spine_02',.77),('spine_02','spine_03',.84),('spine_03','neck_01',.93),('neck_01','Head',.86)): axis[a]=(bone(a),bone(b),k)
def lean(o):
    names=[g.name for g in o.vertex_groups]; m=o.matrix_world; mi=m.inverted()
    for v in o.data.vertices:
        p=m@v.co; d=Vector(); tot=0
        for g in v.groups:
            tot+=g.weight
            if names[g.group] in axis:
                a,b,k=axis[names[g.group]]; ab=b-a; c=a+ab*((p-a).dot(ab)/ab.length_squared); d+=(p-c)*(k-1)*g.weight
        if tot: v.co=mi@(p+d/tot)
for o in(body,eyes,brows): lean(o)
# The shoulder itself: a smaller, sloping cap
for v in body.data.vertices:
    p=body.matrix_world@v.co; x=abs(p.x)
    if .15<x<.36 and p.z>1.2:
        k=.24*sm(.15,.21,x)*(1-sm(.27,.36,x)); c=Vector((p.x,-.068,1.442)); q=c+(p-c)*(1-k); q.z-=.010*sm(.15,.21,x)*(1-sm(.26,.36,x)); v.co=body.matrix_world.inverted()@q
# ---- Face: larger eyes, a narrower jaw and a smaller nose, as animation draws a hero
def face(o):
    m=o.matrix_world; mi=m.inverted()
    for v in o.data.vertices:
        p=m@v.co
        if p.z<1.56 or abs(p.x)>.12: continue
        for s in(-1,1):
            c=Vector((s*.033,.075,1.699)); r=((p-c)*Vector((1,.6,1.2))).length if False else (p-c).length
            k=.34*math.exp(-(r/.030)**2); p=Vector((c.x+(p.x-c.x)*(1+k),p.y,c.z+(p.z-c.z)*(1+k*1.05)))
        jaw=1-sm(1.60,1.68,p.z); p.x*=1-.17*jaw
        n=math.exp(-(((p.x)/.018)**2+((p.z-1.668)/.022)**2)); p.y-=.008*n*(1 if p.y>.06 else 0)
        v.co=mi@p
for o in(body,eyes,brows): face(o)
# ---- One surface: flat cloth over the muscle, raised guards, real boots and cuffs
me=body.data; me.transform(body.matrix_world); body.matrix_world.identity()
bm=bmesh.new(); bm.from_mesh(me)
key={}
for v in bm.verts: key.setdefault(tuple(round(c,4) for c in v.co),[]).append(v)
rest=[v.co.copy() for v in bm.verts]
rep={v:vs[0] for vs in key.values() for v in vs}
near={}
for e in bm.edges:
    a,b=rep[e.verts[0]],rep[e.verts[1]]
    if a is not b: near.setdefault(a,set()).add(b); near.setdefault(b,set()).add(a)
def smooth(which,times,amount=.5):
    vs=[v for v in near if which(v.co)>0]
    for _ in range(times):
        new={v:v.co.lerp(sum((n.co for n in near[v]),Vector())/len(near[v]),amount*which(v.co)) for v in vs}
        for v,c in new.items(): v.co=c
torso=lambda p:(sm(.10,.16,p.z)*(1-sm(1.50,1.55,p.z)))*(1-sm(.62,.70,abs(p.x)))
smooth(torso,7); smooth(lambda p:1-sm(.09,.13,p.z),12)
for v in near: v.co.z=max(v.co.z,.004) if v.co.z<.03 else v.co.z
def normals():
    n={v:Vector() for v in near}
    for f in bm.faces:
        a=f.normal*f.calc_area()
        for v in f.verts: n[rep[v]]+=a
    return {v:q.normalized() for v,q in n.items()}
bm.normal_update(); N=normals()
def raise_(p,n):
    x,h=abs(p.x),0.0
    if p.z<1.53: h=.006
    if x<.12 and 1.505<p.z<1.565: h=.012                       # collar
    if p.z>1.40 and .15<x<.30: h=.007                           # shoulder caps
    if .505<x<.66: h=.012*sm(.505,.53,x)                       # forearm guards
    if .66<=x<.70: h=.017                                       # cuffs
    if .955<p.z<1.0 and x<.25: h=.011                          # belt
    if .14<p.z<.47: h=.007+.010*max(0,n.y)                     # shin guards
    if .47<p.z<.60: h=.006+.010*max(0,n.y)                     # knees
    if p.z<.135: h=.015 if p.z>.1 else .012                    # boots
    if x>.70: h=.003
    return h
for v in near: v.co+=N[v]*raise_(v.co,N[v])
for vs in key.values():
    for v in vs: v.co=vs[0].co
for f in bm.faces: f.smooth=True
bm.to_mesh(me); bm.free(); me.update()
# ---- For the painter: where every bit of the suit's picture is on the body
me.calc_loop_triangles(); U=me.uv_layers.active.data
np.savez(out+'/body.npz',uv=np.array([U[i].uv[:] for t in me.loop_triangles for i in t.loops]).reshape(-1,3,2),
  p=np.array([rest[i][:] for t in me.loop_triangles for i in t.vertices]).reshape(-1,3,3),
  n=np.array([me.vertices[i].normal[:] for t in me.loop_triangles for i in t.vertices]).reshape(-1,3,3))
def mat(n,img=None):
    m=bpy.data.materials.new(n); m.use_nodes=True
    if img:
        t=m.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img; m.node_tree.nodes.active=t
    return m
# Soft dark where parts meet, baked once
ao=bpy.data.images.new('ao',1024,1024); me.materials.clear(); suit=mat('Suit',ao); me.materials.append(suit)
sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.device='CPU'; w=bpy.data.worlds.new('w'); sc.world=w; w.light_settings.distance=.25
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active=body
bpy.ops.object.bake(type='AO',margin=8); ao.filepath_raw=out+'/ao.png'; ao.file_format='PNG'; ao.save()
# ---- Hair: a cap cut from the head and locks that taper and bend
bmh=bmesh.new(); bmh.from_mesh(me)
top=Vector((0,-.02,1.715))
def line(p): return max(1.628,1.760-.012*abs(p.x)/.06 if p.y>.045 else 1.760-.012*abs(p.x)/.06-1.05*(.045-p.y))  # the hairline
H=hairs={}
def cap(b,lift,test=lambda p:True):
    vm={}
    for f in bmh.faces:
        c=f.calc_center_median()
        if any(v.co.z>line(v.co) for v in f.verts) and c.z>1.58 and abs(c.x)<.13 and test(c):
            q=[]
            for v in f.verts:
                k=tuple(round(a,4) for a in v.co)
                if k not in vm: vm[k]=b.verts.new(v.co+(v.co-top).normalized()*lift)
                q.append(vm[k])
            if len(set(q))==len(q):
                try:
                    for l in b.faces.new(q).loops: l[b.loops.layers.color.verify()]=(0,0,0,1)
                except ValueError: pass
    for v in b.verts:
        if v.co.z<line(v.co): v.co.z=line(v.co); v.co-=(v.co-top).normalized()*lift*.8
def lock(b,at,way,length,wide,bend,flat=.55,steps=5,sides=5,tip=.05):
    loose=b.loops.layers.color.verify(); own=R.random()
    way=way.normalized(); side=way.cross(Vector((0,0,1)));
    side=(side if side.length>.1 else Vector((1,0,0))).normalized(); p=at-way*.012; rows=[]
    for i in range(steps+1):
        t=i/steps; r=wide*(max(0,1-t**1.7)*(.72+.6*t)*(1-tip)+tip)
        up=way.cross(side).normalized()
        rows.append([b.verts.new(p+side*math.cos(a)*r+up*math.sin(a)*r*flat) for a in(2*math.pi*k/sides for k in range(sides))])
        way=(way+bend/steps).normalized(); side=(side-way*side.dot(way)).normalized(); p=p+way*length/steps
    how={v:(min(1,(i/steps)**1.4*length/.30),own,0,1) for i,row in enumerate(rows) for v in row}
    made=[b.faces.new((a[k],a[(k+1)%sides],c[(k+1)%sides],c[k])) for a,c in zip(rows,rows[1:]) for k in range(sides)]+[b.faces.new(rows[-1])]
    for q in made:
        for l in q.loops: l[loose]=how[l.vert]
def scalp(yaw,pitch): # a place on the head: yaw 0 is the brow, 180 the back
    d=Vector((math.sin(yaw)*math.cos(pitch),math.cos(yaw)*math.cos(pitch),math.sin(pitch)))
    return top+Vector((d.x*.083,d.y*.098,d.z*.098)),d
R=random.Random(4)
def rows(b,spec,fn):
    for pitch,n in spec:
        for i in range(n):
            yaw=(i+.5*(pitch%2)+R.uniform(-.2,.2))/n*2*math.pi; a,d=scalp(yaw,math.radians(pitch))
            if a.z>line(a)-.004: fn(a,d,yaw)
def sweep(b):
    cap(b,.010); rows(b,((74,5),(46,8),(20,9),(-6,8)),lambda a,d,y:lock(b,a,d*.42+Vector((d.x*.35,-.7,.40)),R.uniform(.13,.20),.040,Vector((-d.x*.2,-.45,-.35)),.42,6))
def spikes(b):
    cap(b,.010); rows(b,((78,4),(50,8),(24,10),(-4,8)),lambda a,d,y:lock(b,a,d*.8+Vector((.25,.15 if d.y>0 else -.25,.55)),R.uniform(.10,.155),.038,Vector((.25,0,.15)),.45,6))
def crest(b):
    cap(b,.004)
    for i in range(9):
        t=i/8; a,d=scalp(0 if t<.4 else math.pi,math.radians(44+t/.4*46) if t<.4 else math.radians(90-(t-.4)/.6*92))
        for q in(-1,0,1): lock(b,a+Vector((q*.020,0,-.004*abs(q))),d+Vector((q*.20,-.55,.45)),.15-.035*abs(q)-.05*abs(t-.4),.034,Vector((0,-.6,-.1)),.5,6)
def locs(b):
    cap(b,.008); rows(b,((70,5),(45,10),(20,13),(-2,12)),lambda a,d,y:(lock(b,a,Vector((d.x*.9,d.y*.7-.55,.25)),R.uniform(.24,.30),.0125,Vector((0,-.2,-2.6)),1,8,5,.55) if d.y<.55 else lock(b,a,Vector((d.x,-.6,.55)),.2,.0125,Vector((0,-1.2,-1.2)),1,7,5,.55)))
def tail(b):
    cap(b,.010); rows(b,((64,5),(38,8),(12,8)),lambda a,d,y:lock(b,a,Vector((-d.x*.2,-1,.30))+d*.12,.10,.036,Vector((-d.x*.9,-.5,-.5 if d.y<0 else .05)),.32,6))
    a,d=scalp(math.pi,math.radians(38))
    for i in range(7): lock(b,a+Vector((R.uniform(-.012,.012),0,R.uniform(-.012,.012))),Vector((R.uniform(-.25,.25),-1,.45)),R.uniform(.26,.36),.032,Vector((R.uniform(-.2,.2),-.5,-2.0)),.7,7)
hairmat=mat('Hair')
for name,f in(('Hair_0',sweep),('Hair_1',spikes),('Hair_2',crest),('Hair_3',locs),('Hair_4',tail)):
    b=bmesh.new(); cl=b.loops.layers.color.new('loose'); f(b); bmesh.ops.recalc_face_normals(b,faces=b.faces)
    for q in b.faces: q.smooth=True
    m=bpy.data.meshes.new(name); b.to_mesh(m); b.free(); m.materials.append(hairmat); m.uv_layers.new()
    o=bpy.data.objects.new(name,m); sc.collection.objects.link(o); print(name,sum(len(p.vertices)-2 for p in m.polygons))
bmh.free()
# ---- The plain closed body for light and shadow
au=body.copy(); au.data=body.data.copy(); au.name='Aura'; sc.collection.objects.link(au)
bpy.ops.object.select_all(action='DESELECT'); au.select_set(True); bpy.context.view_layer.objects.active=au
for m in list(au.modifiers): au.modifiers.remove(m)
r=au.modifiers.new('r','REMESH'); r.mode='VOXEL'; r.voxel_size=.022; bpy.ops.object.modifier_apply(modifier='r')
s=au.modifiers.new('s','SMOOTH'); s.iterations=6; bpy.ops.object.modifier_apply(modifier='s')
d=au.modifiers.new('d','DECIMATE'); d.ratio=2400/sum(len(p.vertices)-2 for p in au.data.polygons); bpy.ops.object.modifier_apply(modifier='d')
au.vertex_groups.clear()
for g in body.vertex_groups: au.vertex_groups.new(name=g.name)
t=au.modifiers.new('t','DATA_TRANSFER'); t.object=body; t.use_vert_data=True; t.data_types_verts={'VGROUP_WEIGHTS'}; t.vert_mapping='POLYINTERP_NEAREST'; bpy.ops.object.modifier_apply(modifier='t')
a=au.modifiers.new('a','ARMATURE'); a.object=arm; au.parent=arm; au.data.materials.clear(); au.data.materials.append(mat('Aura'))
for p in au.data.polygons: p.use_smooth=True
print('Aura',sum(len(p.vertices)-2 for p in au.data.polygons))
# ---- Eyes and brows join the body; lighter copies
em,bmn=mat('Eyes'),mat('Brows')
for o,m in((eyes,em),(brows,bmn)): o.data.materials.clear(); o.data.materials.append(m)
for o in(eyes,brows):
    for p in o.data.polygons: p.material_index=0
bpy.ops.object.select_all(action='DESELECT')
for o in(eyes,brows,body): o.select_set(True)
bpy.context.view_layer.objects.active=body; bpy.ops.object.join(); body.name='Player_0'
for n,k in((1,.38),(2,.13)):
    c=body.copy(); c.data=body.data.copy(); c.name=f'Player_{n}'; sc.collection.objects.link(c); d=c.modifiers.new('d','DECIMATE'); d.ratio=k
    bpy.context.view_layer.objects.active=c; bpy.ops.object.modifier_move_to_index(modifier='d',index=0); bpy.ops.object.modifier_apply(modifier='d')
for o in bpy.data.objects:
    if o.type=='MESH': print(o.name,sum(len(p.vertices)-2 for p in o.data.polygons),[m.name for m in o.data.materials])
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=out+'/Footballer.fbx',use_selection=True,add_leaf_bones=False,bake_anim=False,mesh_smooth_type='FACE',colors_type='LINEAR',object_types={'ARMATURE','MESH'})
bpy.ops.wm.save_as_mainfile(filepath=out+'/player.blend')
