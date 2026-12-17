"""Bombay Blues / Sea Salt, dining for two. Blender 5.2 background build.
blender --background --factory-startup --python-exit-code 1 --python dining.py
Units metres. All meshes and textures generated here. No linked assets.
"""
import bpy as b, numpy as np, math, os
from math import cos,sin,pi,tau
from mathutils import Vector, Matrix
from pathlib import Path
root=Path.cwd()
os.chdir(root)
b.ops.wm.read_factory_settings(use_empty=True)
scene=b.context.scene
scene.unit_settings.system='METRIC'
b.context.preferences.filepaths.save_version=0
scene.world=b.data.worlds.new('Studio')
scene.world.color=(.23,.22,.26)
rng=np.random.default_rng(4961)
def mat(name,rgb,rough=.45,metal=0):
    size=512 if name in ['teak','linen','lagoon'] else 128
    y,x=np.indices((size,size))*tau/size
    f=rng.normal(1,.025,(size,size))
    if name=='teak':
        wave=y+.015*np.sin(3*x+np.cos(y*4))+.02*np.sin(8*y+x)
        f+=.085*np.sin(55*wave)+.06*np.sin(16*wave)+.045*np.sin(140*wave)+.12*np.cos(7*wave)+.02*np.cos(5*x)
    if name in ['linen','lagoon']:
        f+=.13*np.sin(x*128)*np.sin(y*128)+.055*np.cos(y*63)+.04*np.cos(x*73)
    if name=='brass': f+=.045*np.sin(y*53)
    img=b.data.images.new(name,size,size,alpha=False)
    buf=np.ones((size,size,4),dtype=np.float32)
    buf[:,:,:3]=np.clip(f[:,:,None]*np.array(rgb)/255,0,1)
    img.pixels.foreach_set(buf.ravel());img.filepath_raw=str(root/(name+'_diff.jpg'));img.file_format='JPEG';img.save()
    m=b.data.materials.new(name);m.use_nodes=True
    n=m.node_tree.nodes.get('Principled BSDF')
    n.inputs['Roughness'].default_value=rough;n.inputs['Metallic'].default_value=metal
    tex=m.node_tree.nodes.new('ShaderNodeTexImage');tex.image=img
    m.node_tree.links.new(tex.outputs[0],n.inputs['Base Color'])
    return m
wood=mat('teak',(157,91,53),.32); dark=mat('lagoon',(32,94,98),.67)
gold=mat('brass',(227,175,93),.26,.7);linen=mat('linen',(228,192,152),.78)
china=mat('ceramic',(251,241,217),.17); blue=mat('celadon',(66,144,141),.21)
parts={}
rot=Matrix.Identity(4)
def make(name,vs,faces,m,bev=0,smooth=False):
    mesh=b.data.meshes.new(name);mesh.from_pydata(vs,[],faces);mesh.update()
    ob=b.data.objects.new(name,mesh);scene.collection.objects.link(ob);mesh.materials.append(m)
    if bev:
        mod=ob.modifiers.new('Cushioned edges','BEVEL');mod.width=bev;mod.segments=3;mod.limit_method='ANGLE'
        mod=ob.modifiers.new('Highlights','WEIGHTED_NORMAL');mod.keep_sharp=True
    for face in mesh.polygons:face.use_smooth=smooth or bool(bev)
    ob.matrix_world=rot.copy()
    parts.setdefault(m,[]).append(ob)
    return ob
def turn(name,profile,m,x=0,y=0,n=40,waves=0,amp=0):
    vs=[];fs=[]
    for i,(r,z) in enumerate(profile):
        for k in range(n):
            a=tau*k/n;d=r+amp*cos(waves*a)
            vs.append((x+d*cos(a),y+d*sin(a),z))
            if i:
                a=(i-1)*n+k;j=(i-1)*n+(k+1)%n
                fs.append((a,j,j+n,a+n))
    if profile[0]!=profile[-1]: fs.extend([tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))])
    return make(name,vs,fs,m,smooth=True)
def ring(name,x,y,z,r,h,m,n=32):
    return turn(name,[(r-h,z),(r,z-h),(r+h,z),(r,z+h),(r-h,z)],m,x,y,n)
def slat(name,origin,end,width,thick,m,bevel):
    line=Vector(end)-Vector(origin);q=line.to_track_quat('Z','Y') if line.xy.length>0 else Matrix.Identity(3)
    vs=[Vector(origin)+line*k+q@Vector((i*width/2,j*thick/2,0)) for k in (0,1) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))]
    return make(name,vs,[(0,3,2,1),(4,5,6,7)]+[(a,(a+1)%4,4+(a+1)%4,4+a) for a in range(4)],m,bevel)
def block(name,x,y,z,w,d,h,m,bev):
    return slat(name,(x,y,z-h*.5),(x,y,z+h*.5),w,d,m,bev)
# Pedestal on spun brass plinth, circular bookmatched edge.
turn('Tabletop',[(.46,.695),(.48,.696),(.495,.705),(.5,.716),(.5,.735),(.498,.74),(.493,.744),(.48,.745)],wood,n=80)
ring('Rim',0,0,.718,.5,.003,gold,80)
turn('Plinth',[(.25,.002),(.255,.009),(.255,.023),(.239,.031),(.19,.042)],gold,n=48)
turn('Fluted pedestal',[(.22,.029),(.222,.04),(.21,.072),(.122,.43),(.116,.56),(.15,.66),(.21,.695)],wood,n=96,waves=32,amp=.005)
turn('Collar',[(.153,.65),(.166,.68),(.213,.696)],gold)
# Bud vase with stylised brass palm fronds
turn('Bud vase',[(.042,.745),(.054,.752),(.068,.795),(.063,.845),(.041,.875),(.023,.89),(.023,.928),(.019,.929),(.017,.888)],blue)
ring('Neck',0,0,.928,.021,.002,gold)
for k in range(5):
    a=k*2.4;v=Vector((cos(a),sin(a),0));h=Vector((-sin(a),cos(a),0))
    start=Vector((0,0,.901));tip=start+v*(.065+k*.011)+Vector((0,0,.225-k*.023))
    slat('Stem',start,tip,.003,.003,gold,.001)
    for j in range(3):
        point=start.lerp(tip,.48+.17*j);s=(-1)**j
        axis=(tip-start).normalized();side=h*s*.033+axis*.01
        vertices=[point,point+axis*.033+side,point+axis*.079+side*1.22,point+axis*.037+side*.2,point+axis*.037+side*.62+v*.01]
        make('Leaf',vertices,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],gold)
for side in range(2):
    rot=Matrix.Rotation(side*pi,4,'Z')
    # Bentwood curved back and padded fabric seat
    x=.687
    block('Chair frame',x,0,.414,.396,.418,.044,wood,.021)
    block('Boucle seat',x,0,.46,.422,.445,.081,dark,.039)
    for i in (-1,1):
        for j in (-1,1):
            p=Vector((x+i*.189,j*.195,.002));q=Vector((x+i*.154,j*.16,.408))
            slat('Foot',p,p.lerp(q,.095),.032,.032,gold,.006)
            slat('Leg',p.lerp(q,.09),q,.033,.033,wood,.008)
        slat('Stile',(x+.154,i*.16,.395),(x+.188,i*.166,.823),.03,.033,wood,.008)
    for z,off,width,height,m in ((.768,0,.034,.148,wood),(.77,-.02,.032,.108,dark),(.827,.018,.004,.005,gold)):
        vs=[];fs=[]
        for j in range(21):
            a=-1.19+j*.119
            for r,h in ((-1,-1),(1,-1),(1,1),(-1,1)):
                radius=.263+off+r*width/2
                vs.append((x-.021+radius*cos(a),radius*sin(a),z+h*height*.5))
            if j:
                for k in range(4):
                    p=(j-1)*4+k;q=(j-1)*4+(k+1)%4
                    fs.append((p,p+4,q+4,q))
        fs.extend([(0,1,2,3),(83,82,81,80)])
        make('Curved back',vs,fs,m,.005 if width>.01 else 0)
    # Place setting, facing in along local X
    t=.302
    block('Mat',t,0,.746,.297,.394,.002,linen,.001)
    turn('Charger',[(.08,.747),(.117,.75),(.133,.761),(.134,.765),(.125,.766),(.09,.753)],blue,t)
    ring('Charger rim',t,0,.766,.13,.002,gold)
    turn('Plate',[(.067,.754),(.094,.76),(.111,.772),(.11,.776),(.096,.774),(.078,.763),(.04,.762)],china,t)
    ring('Plate rim',t,0,.776,.106,.001,gold)
    block('Napkin',t,0,.784,.157,.068,.015,dark,.006)
    block('Napkin fold',t,0,.792,.15,.042,.004,dark,.002)
    block('Napkin band',t,0,.795,.024,.069,.004,gold,.002)
    for y in (-.16,.16):
        block('Handle',t+.046,y,.751,.113,.013,.007,gold,.003)
    block('Knife',t-.049,.16,.751,.09,.016,.004,gold,.002)
    block('Fork',t-.03,-.16,.751,.044,.019,.005,gold,.002)
    for j in range(4):block('Tine',t-.07,-.168+j*.0054,.751,.041,.0026,.003,gold,.001)
    turn('Cup',[(.029,.745),(.032,.751),(.04,.831),(.037,.834),(.035,.831),(.027,.756)],china,.108,.19,24)
    ring('Lip',.108,.19,.833,.038,.0015,gold,24)
# Bake modifiers then box project continuous metre-scale UVs. One draw per finish.
b.context.view_layer.update()
b.ops.object.select_all(action='SELECT');b.context.view_layer.objects.active=parts[wood][0]
b.ops.object.convert(target='MESH')
export=[]
for material,obs in parts.items():
    b.ops.object.select_all(action='DESELECT')
    for ob in obs:ob.select_set(True)
    b.context.view_layer.objects.active=obs[0];b.ops.object.join()
    ob=b.context.object;ob.name='SeaSalt_'+material.name;mesh=ob.data;mesh.name=ob.name
    uv=mesh.uv_layers.new(name='UVMap')
    for face in mesh.polygons:
        normal=face.normal;axis=max(range(3),key=lambda a:abs(normal[a]))
        for k in face.loop_indices:
            v=mesh.vertices[mesh.loops[k].vertex_index].co
            uv.data[k].uv=(v[(axis+1)%3],v[(axis+2)%3])
    mesh.calc_loop_triangles()
    print(ob.name,len(mesh.loop_triangles),flush=True)
    export.append(ob)
for ob in export:ob.select_set(True)
b.ops.export_scene.fbx(filepath=str(root/'sea_salt.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',bake_anim=False,path_mode='STRIP',add_leaf_bones=False)
b.ops.wm.save_as_mainfile(filepath=str(root/'sea_salt.blend'))

# Separate presentation set, excluded from FBX and blend.
b.ops.mesh.primitive_plane_add(size=200)
floor=b.data.materials.new('Backdrop');floor.diffuse_color=(.093,.066,.053,1)
b.context.object.data.materials.append(floor)
for pos,power,size,color in [((-1,-2.5,3.6),240,3,(1,.84,.68)),((1,2,2),160,2,(.75,.85,1)),((2,-1,2.6),120,2,(1,1,1))]:
    b.ops.object.light_add(type='AREA',location=pos)
    l=b.context.object;l.data.energy=power;l.data.size=size;l.data.color=color
    l.rotation_euler=(Vector((0,0,.55))-l.location).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add(location=(1.4,-3.1,2.35))
scene.camera=c=b.context.object;c.data.lens=63;c.rotation_euler=(Vector((0,0,.5))-c.location).to_track_quat('-Z','Y').to_euler()
scene.render.engine='CYCLES';scene.cycles.samples=10;scene.cycles.use_denoising=True
scene.render.resolution_x=900;scene.render.resolution_y=680;scene.render.resolution_percentage=100
scene.render.filepath=str(root/'preview.png')
b.ops.render.render(write_still=True)

