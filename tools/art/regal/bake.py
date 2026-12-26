# Run by light.py: light on every wall (one picture), on every small thing (its corners) and in the air (a box of points).
import time; T0 = time.time(); SIZE = globals().get('FINE', 2048); MANY = globals().get('PARTS', 3); PAD = 2  # FINE: points across the light picture; PARTS: rooms drawn apart
def pack(S):  # every flat piece gets its own rectangle, tallest first, in rows
    D = np.array([(np.linalg.norm(q[0][1] - q[0][0]) + np.linalg.norm(q[0][2] - q[0][3]), np.linalg.norm(q[0][3] - q[0][0]) + np.linalg.norm(q[0][2] - q[0][1])) for q in S]) / 2; turn = D[:, 1] > D[:, 0]; D = np.where(turn[:, None], D[:, ::-1], D); den = 40.
    while True:
        wh = np.maximum(np.ceil(D * den), 2).astype(int) + 2 * PAD; o = np.argsort(-wh[:, 1], kind='stable'); at = np.zeros((len(S), 2), int); x = y = h = 0; ok = True
        for i in o:
            if x + wh[i, 0] > SIZE: x, y, h = 0, y + h, 0
            if wh[i, 0] > SIZE or y + wh[i, 1] > SIZE: ok = False; break
            at[i] = x, y; h = max(h, wh[i, 1]); x += wh[i, 0]
        if ok: break
        den *= .95
    print('light picture: points a metre', round(den, 1)); U = np.zeros((len(S), 4, 2)); q = np.array([(0, 0), (1, 0), (1, 1), (0, 1)]); 
    for i in range(len(S)): c = q[:, ::-1] if turn[i] else q; U[i] = (at[i] + PAD + .5 + c * (wh[i] - 2 * PAD - 1)) / SIZE
    return U, at, wh
LM, LAT, LWH = pack(WALLS); wl.data.uv_layers.new(name='light'); wl.data.uv_layers['light'].data.foreach_set('uv', LM.ravel()); wl.data.uv_layers.active = wl.data.uv_layers['light']; wl.data.uv_layers['art'].active_render = True
for m in wl.data.materials:  # the picture on the wall uses the first set, the light the second
    N = m.node_tree; u = N.nodes.new('ShaderNodeUVMap'); u.uv_map = 'art'; [N.links.new(u.outputs[0], n.inputs[0]) for n in N.nodes if n.type == 'TEX_IMAGE']
im = bpy.data.images.new('light', SIZE, SIZE, float_buffer=True, alpha=False); im.colorspace_settings.name = 'Non-Color'
for m in wl.data.materials: n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = im; m.node_tree.nodes.active = n
b = sc.render.bake; b.use_pass_direct = b.use_pass_indirect = True; b.use_pass_color = False; b.margin = PAD; b.margin_type = 'EXTEND'
LOW, STEP = v(*LOW), 1.0; G = np.stack(np.meshgrid(*[np.arange(n) for n in DIM], indexing='ij'), -1).reshape(-1, 3) * STEP + LOW + STEP / 2
O = np.array([(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]) * .03; F = np.array([(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)])
pm = bpy.data.meshes.new('air'); pm.from_pydata((G[:, None] + O).reshape(-1, 3).tolist(), [], (np.arange(len(G))[:, None, None] * 6 + F).reshape(-1, 3).tolist()); air = bpy.data.objects.new('air', pm); bpy.context.collection.objects.link(air); pm.materials.append(bpy.data.materials.new('air'))
air.hide_render = True
def inset(S):  # small things are measured a little in from their corners, where nothing touches them
    R = []
    for q in S: c = q[0].mean(0); n = np.cross(q[0][2] - q[0][0], q[0][3] - q[0][1]); n /= max(np.linalg.norm(n), 1e-9); R.append((c + (q[0] - c) * .62 + n * .012, q[1], q[2], 0.))
    return R
ti = mesh('Measured', inset(THINGS)); ti.hide_render = True
def bake(o, target):
    [x.select_set(False) for x in bpy.data.objects]; o.select_set(True); bpy.context.view_layer.objects.active = o; b.target = target; bpy.ops.object.bake(type='DIFFUSE'); print(o.name, 'lit', round(time.time() - T0), 's')
def corners(o):
    a = o.data.color_attributes.new('lit', 'FLOAT_COLOR', 'POINT'); o.data.color_attributes.active_color = a; bake(o, 'VERTEX_COLORS'); c = np.zeros(len(a.data) * 4, 'f4'); a.data.foreach_get('color', c); return c.reshape(-1, 4)[:, :3]
bake(wl, 'IMAGE_TEXTURES'); px = np.zeros(SIZE * SIZE * 4, 'f4'); im.pixels.foreach_get(px); px = px.reshape(SIZE, SIZE, 4)[..., :3]
def soft(a, g):
    k = np.arange(-15, 16); k = np.exp(-k * k / (2 * g * g)); k /= k.sum(); p = np.pad(a, ((15, 15), (15, 15), (0, 0)), 'edge'); h, w_ = a.shape[:2]
    p = sum(k[i] * p[i:i + h] for i in range(31)); return sum(k[i] * p[:, i:i + w_] for i in range(31))
px = px.copy()
for (x, y), (w_, h_) in zip(LAT, LWH):  # smooth the grain inside each piece, never across two; sharp edges of light stay
    c = px[y:y + h_, x:x + w_]
    if min(w_, h_) < 9: continue
    l = np.log(c + .01); near, far = soft(l, 5.0), soft(l, 1.2); e = np.clip(np.abs(near - far).max(-1, keepdims=True) * 4 - .4, 0, 1); px[y:y + h_, x:x + w_] = np.maximum(np.exp(near + (far - near) * e) - .01, 0)
grey = lambda a: a + (a.mean(-1, keepdims=True) - a) * .34  # lamps this warm turn cream yellow
px = grey(px); sc.cycles.samples = SPP; ti.hide_render = False; TL = grey(corners(ti)); ti.hide_render = True; air.hide_render = False; AL = grey(corners(air).reshape(*DIM, 6, 3).mean(3))
AL *= np.minimum(1, 2.2 / np.maximum(AL.max(-1, keepdims=True), 1e-6))  # a point right under a lamp must not blind what passes
dark = AL.max(-1) < .004  # points inside something borrow from their neighbours
for _ in range(4):
    if not dark.any(): break
    s_, n_ = np.zeros_like(AL), np.zeros(DIM); g = np.where(dark[..., None], 0, AL); k = (~dark).astype(float)
    for ax in range(3):
        for sh in (-1, 1): s_ += np.roll(g, sh, ax); n_ += np.roll(k, sh, ax)
    f = dark & (n_ > 0); AL[f] = s_[f] / n_[f][:, None]; dark &= ~f
TOP = 8.; enc = lambda a: (np.sqrt(np.clip(a / TOP, 0, 1)) * 255 + .5).astype('u1'); print('light: middle', np.median(px[px.max(-1) > .01]).round(3), 'top 1%', np.percentile(px, 99).round(2), 'air', np.median(AL).round(3), 'things', np.median(TL).round(3))
o_ = bpy.data.images.new('o', SIZE, SIZE, alpha=False); o_.colorspace_settings.name = 'Non-Color'; o_.pixels.foreach_set(np.concatenate([enc(px) / 255., np.ones((SIZE, SIZE, 1))], -1).astype('f4').ravel()); o_.filepath_raw = f'{OUT}/{PLACE}-light.png'; o_.file_format = 'PNG'; o_.save()
swap = lambda a: np.asarray(a)[..., [0, 2, 1]]
def pieces(S, lm, lit):
    P = np.array([q[0] for q in S]); n = np.cross(P[:, 2] - P[:, 0], P[:, 3] - P[:, 1]); n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); k = len(S); one = lambda a: np.repeat(np.asarray(a, float).reshape(k, 1, -1), 4, 1)
    V = np.concatenate([swap(P), swap(one(n)), np.array([q[1] for q in S]), one([q[2] for q in S]), one([q[3] for q in S]), lm if lm is not None else np.full((k, 4, 2), -1.), lit.reshape(k, 4, 3) if lit is not None else np.zeros((k, 4, 3))], -1).astype('<f4'); room = ROOM(P.mean(1)); return V, room
with open(f'{OUT}/{PLACE}.bytes', 'wb') as f:
    A_ = [pieces(WALLS, LM, None), pieces(THINGS, None, TL)]; f.write(np.array([2 * MANY], '<i4').tobytes())
    for V, room in A_:
        for k in range(MANY): q = V[room == k]; f.write(np.array([len(q)], '<i4').tobytes()); f.write(q.tobytes())
    S = np.array(SOLID); f.write(np.array([len(S)], '<i4').tobytes()); f.write(swap(S).astype('<f4').tobytes()); R = np.array(RAMPS, '<f4'); f.write(np.array([len(R)], '<i4').tobytes()); f.write(R.tobytes())
    f.write(np.array(DIM, '<i4')[[0, 2, 1]].tobytes()); f.write(swap(LOW).astype('<f4').tobytes()); f.write(AL.transpose(1, 2, 0, 3).astype('<f4').tobytes())  # x fastest, then up, then along
print('done', round(time.time() - T0), 's', os.path.getsize(f'{OUT}/{PLACE}.bytes'))
