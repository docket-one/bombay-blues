# Paints what surrounds the driver into one picture: gloves, sleeves, padding, belts and the side panels. Colour, and in
# alpha how high the surface stands (seams, stitches, creases, weave), which the shader turns into light and shade.
#   python paint_cockpit.py <repo> <work folder with glove.npz> <out folder>
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy.ndimage import gaussian_filter, distance_transform_edt, zoom
sys.argv, args = [sys.argv[0], sys.argv[1], sys.argv[3]], sys.argv[1:]
repo, work, out = args
src = open(f'{repo}/tools/art/circuit/paint_car.py', encoding='utf-8').read(); exec(src[src.index('import sys'):src.index("RED, NAVY")].replace('repo, out = sys.argv[1:3]', ''))      # our logo
F = lambda n, s: ImageFont.truetype(f'{repo}/unity/Assets/BombayBlues/Art/Fonts/{n}.ttf', s)
S = 2048; H = S//2; rnd = np.random.default_rng(4)
RED, NAVY, CREAM, AMBER = (196, 38, 22), (20, 28, 72), (232, 226, 212), (244, 160, 44)
col = np.zeros((S, S, 3)); high = np.full((S, S), .5)       # rows from the bottom, as v runs
def noise(h, w, size, seed): return np.clip(zoom(np.random.default_rng(seed).normal(0, 1, (int(h/size)+3, int(w/size)+3)), size, order=1)[:h, :w], -2.5, 2.5)
def cloth(h, w, seed, fine=1.): return noise(h, w, 2, seed)*.5*fine + noise(h, w, 7, seed+1)*.3 + noise(h, w, 40, seed+2)*.4

# ---- Gloves: worked out in the hand's own space, so seams run where a glove has them ----
d = np.load(f'{work}/glove.npz', allow_pickle=True); P, N, tri, U, main = d['P'], d['N'], d['F'], d['U'], d['main']
names = list(d['names']); bones = list(d['bones']); head = dict(zip(bones, d['head'])); back = dict(zip(bones, d['back']))
pos = np.zeros((H, H, 3)); nor = np.zeros((H, H, 3)); which = np.full((H, H), -1)
for t, u in zip(tri, U):
    q = u*H - .5; lo = np.maximum(np.floor(q.min(0)).astype(int)-1, 0); hi = np.minimum(np.ceil(q.max(0)).astype(int)+2, H)
    if (hi <= lo).any(): continue
    y, x = np.mgrid[lo[1]:hi[1], lo[0]:hi[0]]; a, b, c = q; e = (b[0]-a[0])*(c[1]-a[1]) - (c[0]-a[0])*(b[1]-a[1])
    if abs(e) < 1e-9: continue
    w1 = ((x-a[0])*(c[1]-a[1]) - (c[0]-a[0])*(y-a[1]))/e; w2 = ((b[0]-a[0])*(y-a[1]) - (x-a[0])*(b[1]-a[1]))/e; w0 = 1-w1-w2
    m = (w0 > -.02) & (w1 > -.02) & (w2 > -.02); W = np.stack([w0, w1, w2], -1)[m]
    pos[y[m], x[m]] = W @ P[t]; nor[y[m], x[m]] = W @ N[t]; which[y[m], x[m]] = main[t[0]]
have = which >= 0; p = pos[have]; n = nor[have]; n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
seg = []
for f in ('Index', 'Middle', 'Ring', 'Little'): seg += [(f, i, f'R_{f}{a}', f'R_{f}{b}') for i, (a, b) in enumerate((('Proximal', 'Intermediate'), ('Intermediate', 'Distal'), ('Distal', 'Tip')))]
seg += [('Thumb', 0, 'R_ThumbMetacarpal', 'R_ThumbProximal'), ('Thumb', 1, 'R_ThumbProximal', 'R_ThumbDistal'), ('Thumb', 2, 'R_ThumbDistal', 'R_ThumbTip')]
best = np.full(len(p), 9.); ang = np.zeros(len(p)); along = np.zeros(len(p)); part = np.full(len(p), -1); joint = np.full(len(p), 9.); length = np.zeros(len(p))
for k, (f, i, a, b) in enumerate(seg):
    A, B = head[a], head[b]; v = B-A; L = np.linalg.norm(v); v = v/L; t = (p-A) @ v; q = np.clip(t, 0, L); far = np.linalg.norm(p-A-q[:, None]*v, axis=1)
    up = back[a] - v*(back[a] @ v); up /= np.linalg.norm(up); side = np.cross(v, up); r = p-A-q[:, None]*v; g = np.arctan2(r @ side, r @ up); m = far < best
    best[m] = far[m]; ang[m] = g[m]; along[m] = t[m]; part[m] = k; length[m] = L; joint[m] = np.minimum(abs(t[m]), abs(t[m]-L))
on_hand = (p[:, 1] > np.interp(p[:, 0], [-.04, -.018, .002, .024], [-.002, -.013, -.020, -.020])) & ~((part >= 12) & (best < .020) & (p[:, 0] > .026))
dors = n[:, 2]; thumb = (part >= 12) & ~on_hand; mm = 1000.
c = np.tile(np.array(CREAM, float), (len(p), 1)); h = np.full(len(p), .5); fibre = cloth(H, H, 11)[have]
def paint(mask, color): c[mask] = color
line = lambda dist, half, soft=.25: np.clip((half - np.abs(dist))/soft + 1, 0, 1)         # millimetres
dash = lambda s, every, on=.62: ((s*mm/every) % 1 < on)
# palm and the insides of the fingers: grey suede with rows of raised grips
palm = np.where(on_hand, dors < -.15, np.abs(ang) > 1.9)
paint(palm, (74, 76, 86)); gx, gy = p[:, 0]*mm/3.2, p[:, 1]*mm/2.8; dots = np.hypot((gx + (np.floor(gy) % 2)*.5) % 1 - .5, gy % 1 - .5) < .28
h[palm & dots] += .20; c[palm & dots] = (30, 32, 40)
# the back: a red padded panel in quilted ribs, edged by a seam
edge = np.minimum.reduce([(p[:, 0] + .032)*mm, (.026 - p[:, 0])*mm, (p[:, 1] - np.interp(p[:, 0], [-.032, -.018, .002, .026], [.008, -.002, -.008, -.007]))*mm, (.066 - p[:, 1])*mm])
panel = on_hand & (dors > .1) & (edge > 0); paint(panel, RED); ribs = .5 + .5*np.cos(p[:, 1]*mm/6.5*2*np.pi); h[panel] += .06 + .16*ribs[panel]**.6 - .10*np.clip(1.4 - edge[panel], 0, 1)
border = on_hand & (dors > .05) & (edge > -1.9) & (edge <= 0); paint(border, NAVY); h[border] += .10
st = on_hand & (dors > 0) & (np.abs(edge + 3.0) < .42) & dash(p[:, 1] + p[:, 0], 2.6); paint(st, (150, 24, 14)); h[st] += .16
# knuckles: navy bars over each finger's root; creases and small pads at the joints
fing = ~on_hand & (part >= 0); top = fing & (np.abs(ang) < 1.15)
rootpad = top & ~thumb & (np.isin(part, [0, 3, 6, 9])) & (along > .006) & (along < .020); paint(rootpad, NAVY); h[rootpad] += .16*np.sin(np.clip((along[rootpad] - .006)/.014, 0, 1)*np.pi*3)**2
pad = top & (along*mm > 6) & (joint*mm > 5.5) & (np.abs(ang) < .72) & ~rootpad & (np.isin(part, [1, 4, 7, 10, 13])); paint(pad, RED); h[pad] += .12
crease = np.exp(-((joint*mm) % 2.7 - 1.35)**2/.16) * np.exp(-(joint*mm/7)**2) * fing; h -= .20*crease; c *= (1 - .22*crease)[:, None]
# the raised seams down both sides of each finger, with their thread
r_mm = best*mm
for a in (1.22, -1.22):
    off = (ang - a)*r_mm; s1 = line(off, .55)*fing; h += .24*s1; c = c*(1 - .35*s1[:, None]) + np.array((168, 158, 140.))*.35*s1[:, None]
    m = fing & (np.abs(np.abs(off) - 1.7) < .33) & dash(along, 2.4); paint(m, (176, 34, 20)); h[m] += .10
fold = np.sin(p[:, 0]*mm*.9 + p[:, 1]*mm*.45 + 2*np.sin(p[:, 1]*mm*.21)) * np.exp(-((p[:, 1] - .058)*mm/12)**2); h += .10*fold
grime = np.clip(cloth(H, H, 31)[have]*.5 + .1, -.4, 1); c *= (1 - .10*np.clip(grime, 0, 1))[:, None]; c += fibre[:, None]*4.5; h += fibre*.035
C = np.zeros((H, H, 3)); A = np.full((H, H), .5); C[have] = c; A[have] = h
near = distance_transform_edt(~have, return_distances=False, return_indices=True); C = C[near[0], near[1]]; A = A[near[0], near[1]]
col[H:, :H] = C; high[H:, :H] = A

# ---- Everything else is drawn flat with Pillow, bigger than a texel's worth where it matters ----
def area(u0, v0, u1, v1): return slice(int(v0*S), int(v1*S)), slice(int(u0*S), int(u1*S))
def put(box, im, hi):      # im rows from the top
    ys, xs = area(*box); col[ys, xs] = np.asarray(im, float)[::-1]; high[ys, xs] = np.asarray(hi, float)[::-1]
def size(box): ys, xs = area(*box); return xs.stop-xs.start, ys.stop-ys.start
def stitch(d1, d2, a, b, color, every=11, on=7, w=3):
    n1 = int(np.hypot(b[0]-a[0], b[1]-a[1])//every); v = np.subtract(b, a)/max(n1*every, 1)
    for i in range(n1):
        s0 = np.add(a, v*i*every); s1 = s0 + v*on; d1.line([*s0, *s1], fill=color, width=w); d2.line([*s0, *s1], fill=205, width=w)
def grain(im, hi, seed, much=5., deep=9., fine=1.):
    q = cloth(im.height, im.width, seed, fine); return np.clip(np.asarray(im, float) + q[..., None]*much, 0, 255), np.clip(np.asarray(hi, float) + q*deep, 0, 255)/255
# cuff
box = (.5, .5, 1, .625); w, h1 = size(box); im = Image.new('RGB', (w, h1), NAVY); hi = Image.new('L', (w, h1), 128); a, b = ImageDraw.Draw(im), ImageDraw.Draw(hi)
a.rectangle([0, 0, int(w*.16), h1], fill=RED); a.rectangle([int(w*.84), 0, w, h1], fill=RED); b.rectangle([int(w*.17), 0, int(w*.83), h1], fill=165)
for x in (.13, .20, .80, .87): stitch(a, b, (w*x, 0), (w*x, h1), CREAM, 10, 6, 4)
put(box, *grain(im, hi, 51))
# sleeves: red, quilted lengthways, a navy stripe over the top with our name along it
box = (.5, .625, 1, 1); w, h1 = size(box); im = Image.new('RGB', (w, h1), RED); hi = Image.new('L', (w, h1), 128); a, b = ImageDraw.Draw(im), ImageDraw.Draw(hi)
for mid in (0, h1):
    for half, color in ((h1*.128, CREAM), (h1*.110, NAVY)): a.rectangle([0, mid-half, w, mid+half], fill=color)
for y in np.linspace(0, h1, 19)[1:-1]:
    if abs(y - h1/2) < h1*.36: b.line([0, y, w, y], fill=92, width=4); stitch(a, b, (0, y+4), (w, y+4), (150, 26, 14), 10, 6, 2)
for y in (h1*.136, h1*.864): stitch(a, b, (0, y), (w, y), CREAM, 10, 6, 3)
put(box, *grain(im.filter(ImageFilter.GaussianBlur(.6)), hi.filter(ImageFilter.GaussianBlur(1.4)), 61, 6, 11))
name = word.resize((int(w*.50), int(w*.50*word.height/word.width*1.25)), Image.LANCZOS); half = name.height//2; ys, xs = area(*box); q = np.asarray(name, float)/255; x0 = xs.start + int(w*.34)
for rows, dest in ((q[:half][::-1], ys.start), (q[half:half*2][::-1], ys.stop - half)):          # the stripe's middle is where the sleeve closes
    m = rows[..., None]; sl = (slice(dest, dest+half), slice(x0, x0+name.width)); col[sl] = col[sl]*(1-m) + np.array(CREAM, float)*m; high[sl] += rows*.12
# padding round the opening: charcoal suede with a double seam
box = (0, 0, 1, .25); w, h1 = size(box); im = Image.new('RGB', (w, h1), (58, 60, 70)); hi = Image.new('L', (w, h1), 132); a, b = ImageDraw.Draw(im), ImageDraw.Draw(hi)
for y in np.linspace(h1*.06, h1*.94, 5):
    b.line([0, y, w, y], fill=70, width=6)
    for o in (-11, 11): stitch(a, b, (0, y+o), (w, y+o), (206, 60, 40), 17, 11, 4)
for x in (0, w): b.line([x, 0, x, h1], fill=40, width=26); a.line([x, 0, x, h1], fill=(30, 31, 37), width=16)
g1, g2 = grain(im, hi.filter(ImageFilter.GaussianBlur(1.2)), 71, 6, 12)
yy, xx = np.mgrid[0:h1, 0:w]; holes = np.hypot((xx % 16) - 8, ((yy*1.4 + (xx//16 % 2)*8) % 16) - 8) < 2.4; band = np.abs((yy/h1*5.68 + .5) % 1.0 - .5) > .17; m = holes & band; g1[m] *= .55; g2[m] -= .16
put(box, g1, g2)
# side panel: 0.57 m by 0.26 m
box = (0, .25, .5, .5); w, h1 = size(box); im = Image.new('RGB', (w, h1), (34, 35, 40)); hi = Image.new('L', (w, h1), 128); a, b = ImageDraw.Draw(im), ImageDraw.Draw(hi)
weave = ((np.indices((h1, w)).sum(0)//6 % 4 < 2)*10 + 30).astype('u1'); im = Image.fromarray(np.stack([weave, weave, weave+4], -1)); a = ImageDraw.Draw(im)
Y = lambda y: (y + 1.56)/.57*w; Z = lambda z: h1 - (z - .34)/.26*h1
def label(y, z, s, size1=17, color=(226, 226, 232)): a.text((Y(y), Z(z)), s, font=F('InstrumentSans-SemiBold', size1), fill=color, anchor='mm')
a.rounded_rectangle([Y(-1.25), Z(.548), Y(-1.08), Z(.490)], 10, fill=(18, 19, 23), outline=(120, 124, 134), width=3); b.rounded_rectangle([Y(-1.25), Z(.548), Y(-1.08), Z(.490)], 10, fill=150)
for y, s in ((-1.215, 'FIRE'), (-1.165, 'PUMP'), (-1.115, 'LAMP')): label(y, .499, s)
for i in range(13):
    q = np.radians(-130 + 260*i/12); a.line([Y(-1.20) + np.sin(q)*48, Z(.440) - np.cos(q)*48, Y(-1.20) + np.sin(q)*58, Z(.440) - np.cos(q)*58], fill=(220, 222, 228), width=4)
label(-1.20, .402, 'BALANCE'); label(-1.285, .440, 'FRONT', 15); label(-1.115, .440, 'REAR', 15)
a.polygon([(Y(-1.04), Z(.530)), (Y(-1.055), Z(.500)), (Y(-1.025), Z(.500))], fill=AMBER); label(-1.04, .508, '!', 24, (20, 20, 20))
for y in (-1.40, ): im.paste(Image.new('RGB', (m1 := word.resize((150, int(150*word.height/word.width)))).size, CREAM), (int(Y(y))-75, int(Z(.52))), m1)
for y, z in ((-1.54, .36), (-1.54, .575), (-1.30, .555), (-1.02, .36), (-1.02, .545), (-1.30, .36)):
    for r1, k, v in ((9, (150, 154, 162), 190), (4, (40, 42, 48), 90)): a.ellipse([Y(y)-r1, Z(z)-r1, Y(y)+r1, Z(z)+r1], fill=k); b.ellipse([Y(y)-r1, Z(z)-r1, Y(y)+r1, Z(z)+r1], fill=v)
put(box, *grain(im, hi, 81, 2, 3))
# grips: perforated suede with a seam facing you; belts and braided lines share a corner
box = (.5, .25, 1, .5); w, h1 = size(box); im = Image.new('RGB', (w, h1), (62, 64, 74)); hi = Image.new('L', (w, h1), 128); a, b = ImageDraw.Draw(im), ImageDraw.Draw(hi)
for y in (h1*.25, h1*.75):
    b.line([0, y, w, y], fill=60, width=5)
    for o in (-9, 9): stitch(a, b, (0, y+o), (w, y+o), (214, 62, 42), 13, 8, 4)
g1, g2 = grain(im, hi.filter(ImageFilter.GaussianBlur(1)), 91, 6, 12); yy, xx = np.mgrid[0:h1, 0:w]
holes = np.hypot((xx % 12) - 6, ((yy + (xx//12 % 2)*6) % 12) - 6) < 2.; g1[holes] *= .6; g2[holes] -= .14
put(box, g1, g2)
rgb = np.clip(col, 0, 255); im = Image.fromarray(np.dstack([rgb, np.clip(high, 0, 1)*255]).astype('u1')[::-1], 'RGBA'); im.save(f'{out}/cockpit.png'); print('cockpit.png', im.size)
