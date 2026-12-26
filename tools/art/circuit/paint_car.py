# Paints Night Circuit's car and its steering wheel's face, with our own logo as the sponsor.
#   python paint_car.py <repo> <out folder>
import sys, re, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
repo, out = sys.argv[1:3]
F = lambda n, s: ImageFont.truetype(f'{repo}/unity/Assets/BombayBlues/Art/Fonts/{n}.ttf', s)

def svg(path, high):   # our logo: absolute M L Q C Z paths and circles, holes by even-odd
    t = open(path, encoding='utf-8').read(); w, h = map(float, re.search(r'viewBox="0 0 ([\d.]+) ([\d.]+)"', t).groups())
    k = high * 4 / h; im = np.zeros((int(h*k), int(w*k)), bool)
    for tag in re.findall(r'<(?:path|circle)[^>]*>', t):
        g = lambda a, d=0.: float(m.group(1)) if (m := re.search(rf'\b{a}="([\d.\-]+)"', tag)) else d
        m = re.search(r'translate\(([\d.\-]+)[ ,]*([\d.\-]*)\)', tag); ox, oy = (float(m.group(1)), float(m.group(2) or 0)) if m else (0, 0)
        polys = []
        if tag.startswith('<circle'):
            a = np.linspace(0, 6.2832, 60); polys.append(np.c_[g('cx') + g('r')*np.cos(a), g('cy') + g('r')*np.sin(a)])
        else:
            tok = re.findall(r'[A-Za-z]|-?[\d.]+', re.search(r'\bd="([^"]+)"', tag).group(1)); i = 0; cur = []; c = None
            def num(n):
                nonlocal i; v = [float(x) for x in tok[i:i+n]]; i += n; return np.array(v).reshape(-1, 2)
            while i < len(tok):
                if tok[i].isalpha(): c = tok[i]; i += 1
                if c == 'Z':
                    if cur: polys.append(np.array(cur)); cur = []
                elif c == 'M': cur = [num(2)[0]]; c = 'L'
                elif c == 'L': cur.append(num(2)[0])
                elif c == 'H': cur.append(np.array([float(tok[i]), cur[-1][1]])); i += 1
                elif c == 'V': cur.append(np.array([cur[-1][0], float(tok[i])])); i += 1
                elif c in 'CQ':
                    p = np.vstack([cur[-1], num(6 if c == 'C' else 4)]); s = np.linspace(0, 1, 13)[1:, None]
                    cur += list((1-s)**3*p[0]+3*(1-s)**2*s*p[1]+3*(1-s)*s*s*p[2]+s**3*p[3] if c == 'C' else (1-s)**2*p[0]+2*(1-s)*s*p[1]+s*s*p[2])
                else: raise ValueError(c)
        one = np.zeros_like(im)
        for p in polys:
            q = Image.new('1', (im.shape[1], im.shape[0])); ImageDraw.Draw(q).polygon([tuple(v) for v in (p + (ox, oy)) * k], fill=1); one ^= np.array(q)
        im |= one
    return Image.fromarray((im*255).astype('uint8')).resize((int(w*high/h), high), Image.LANCZOS)
word, mark = svg(f'{repo}/design/brand/logo.svg', 216), svg(f'{repo}/design/brand/logo-mark.svg', 432)
word, mark = word.crop(word.getbbox()), mark.crop(mark.getbbox())

RED, NAVY, CREAM, AMBER = (214, 48, 26), (17, 25, 66), (246, 238, 222), (244, 160, 44)
S = 2048
top = lambda x, y: ((x + 1.05) / 2.1 * .6 * S, (1 - (y + 4.55) / 6) * S)
side = lambda y, z, left: ((.6 + (.2 if left else 0) + z / 1.2 * .2) * S, (1 - (y + 4.55) / 6) * S)
px, py, pz = .6 * S / 2.1, S / 6, .2 * S / 1.2     # texels in a metre: across, along, up
def livery(main, second, cream, trim, style=0, number=None):
    car = Image.new('RGB', (S, S), main); d = ImageDraw.Draw(car)
    def both(points, color):
        d.polygon([top(x, y) for x, y in points], fill=color); d.polygon([top(-x, y) for x, y in points], fill=color)
    def flank(points, color):
        for left in (False, True): d.polygon([side(y, z, left) for y, z in points], fill=color)
    def put(im, at, size, color):   # centred
        im = im.resize((max(1, int(size[0])), max(1, int(size[1]))), Image.LANCZOS)
        car.paste(Image.new('RGB', im.size, color), (int(at[0] - im.width/2), int(at[1] - im.height/2)), im)
    if style == 0:
        # The second colour grows from the cockpit back over the engine; a trim line and a light line lead it.
        for grow, c in ((.075, cream), (.035, trim), (0, second)):
            both([(0, -2.02 + grow), (.18 + grow, -2.05 + grow), (.34 + grow, -2.7), (.34 + grow, -4.6), (0, -4.6)], c)
            both([(1.05, -1.75 + grow*1.5), (.30, -2.55 + grow*1.5), (.30, -4.6), (1.05, -4.6)], c)
            flank([(-1.98 + grow, 1.2), (-2.75 + grow, 0), (-4.6, 0), (-4.6, 1.2)], c)
            both([(0, .62 - grow), (.10, .62 - grow), (.22, 1.5), (0, 1.5)], c)
            flank([(.62 - grow, 0), (.62 - grow, 1.2), (1.5, 1.2), (1.5, 0)], c)
    elif style == 1:
        # Two bands run from the nose to the tail, and the low half of each side is dark.
        for grow, c in ((.022, cream), (0, second)):
            both([(.075 - grow, 1.5), (.16 + grow, 1.5), (.30 + grow, -.6), (.36 + grow, -4.6), (.20 - grow, -4.6), (.17 - grow, -.6)], c)
            both([(.70 - grow, -.9), (.84 + grow, -.9), (.80 + grow, -4.6), (.60 - grow, -4.6)], c)
            flank([(1.5, 0), (1.5, .14 + grow), (-1.0, .34 + grow), (-3.2, .26 + grow), (-4.6, .50 + grow), (-4.6, 0)], c)
        both([(0, .95), (.30, .95), (.30, 1.5), (0, 1.5)], trim); flank([(-3.70, .40), (-3.70, 1.2), (-4.6, 1.2), (-4.6, .40)], trim)
    else:
        # Slanted blocks, bigger toward the back.
        for k, (y0, y1) in enumerate(((-.20, -.42), (-1.10, -1.55), (-1.75, -2.45), (-2.70, -4.6))):
            for grow, c in ((.03, cream), (0, second if k % 2 == 0 or k == 3 else trim)):
                both([(0, y0 + grow), (1.05, y0 - .55 + grow), (1.05, y1 - .55 - grow), (0, y1 - grow)], c)
                flank([(y0 + .1 + grow, 1.2), (y0 - .35 + grow, 0), (y1 - .35 - grow, 0), (y1 + .1 - grow, 1.2)], c)
    both([(1.05, 1.5), (.45, 1.5), (.45, .70), (1.05, .70)], second); both([(1.05, 1.5), (.86, 1.5), (.86, .70), (1.05, .70)], trim)
    if style == 0: flank([(-3.70, .40), (-3.70, 1.2), (-4.6, 1.2), (-4.6, .40)], main)
    # On the nose for the driver, drawn long because it is seen at a slant.
    put(word, top(0, -.70), (.36*px, .19*py), cream); put(mark, top(0, -.36), (.17*px, .26*py), cream)
    # On each flank, reading forwards, and over the engine for the car behind.
    for left in (False, True):
        for logo, at, long, high in ((word, side(-1.93, .43, left), 1.05*py, .155*pz*1.05), (mark, side(-3.95, .72, left), .27*py, .27*pz)):
            im = logo.resize((int(long), int(high)), Image.LANCZOS).rotate(90, expand=True).transpose(Image.FLIP_LEFT_RIGHT)     # along v; letters' up is +u
            if left: im = im.transpose(Image.FLIP_TOP_BOTTOM)
            car.paste(Image.new('RGB', im.size, cream), (int(at[0]-im.width/2), int(at[1]-im.height/2)), im)
    if number:      # the others' numbers are drawn live
        n = Image.new('L', (400, 260)); ImageDraw.Draw(n).text((200, 130), number, font=F('InstrumentSans-SemiBold', 250), fill=255, anchor='mm'); n = n.crop(n.getbbox())
        put(n, top(0, .22), (.13*px, .24*py), cream)
    for s in (-1, 1): put(word, top(s*.56, -1.36), (.30*px, .10*py), cream)
    return car
car = livery(RED, NAVY, CREAM, AMBER, number='26'); car.save(f'{out}/car.png')
# Ten teams: the car's colour, its second, the light one, the trim.
TEAMS = [((18, 120, 116), (12, 32, 36), (240, 244, 240), (190, 230, 60)), ((236, 234, 228), (30, 58, 160), (20, 26, 60), (225, 60, 120)), ((242, 178, 28), (24, 24, 28), (250, 246, 236), (214, 48, 26)),
         ((16, 78, 48), (10, 30, 22), (246, 240, 220), (214, 170, 60)), ((92, 48, 160), (28, 20, 56), (240, 236, 250), (80, 220, 210)), ((74, 160, 226), (16, 34, 74), (250, 250, 250), (244, 130, 40)),
         ((30, 30, 34), (90, 92, 100), (246, 246, 246), (236, 40, 120)), ((150, 200, 40), (20, 40, 60), (250, 250, 240), (250, 210, 40)), ((186, 190, 198), (150, 20, 30), (30, 32, 38), (240, 90, 30)), ((120, 22, 44), (40, 10, 22), (248, 236, 214), (230, 160, 90))]
for i, team in enumerate(TEAMS): livery(*team, style=(0, 1, 2, 0, 2, 1, 1, 2, 0, 2)[i]).resize((1024, 1024), Image.LANCZOS).save(f'{out}/rival-{i}.png')

# ---- The crew's overalls: front on the left half, back on the right; r = second colour, g = trim, b = light and shade ----
W, H = 2048, 1024; X = lambda x, back=False: ((.75 if back else .25) + (-x if back else x) / 4) * W; Z = lambda z: (1 - z / 1.62) * H
layer = {k: Image.new('L', (W, H), v) for k, v in (('r', 0), ('g', 0), ('b', 128))}; D = {k: ImageDraw.Draw(v) for k, v in layer.items()}
def quad(k, pts, v, back):
    for s in (-1, 1): D[k].polygon([(X(s*x, back), Z(z)) for x, z in pts], fill=v)
for back in (False, True):
    quad('r', [(0, 1.62), (.95, 1.62), (.95, 1.40), (.24, 1.40), (.13, 1.34), (0, 1.34)], 255, back)                    # yoke and the tops of the sleeves
    quad('r', [(.52, 1.62), (.95, 1.62), (.95, 1.30), (.52, 1.30)], 255, back)
    quad('r', [(.175, 1.30), (.30, 1.30), (.24, .09), (.185, .09)], 255, back)                                          # down each side
    quad('g', [(0, 1.343), (.13, 1.343), (.24, 1.403), (.52, 1.403), (.52, 1.396), (.24, 1.394), (.13, 1.333), (0, 1.333)], 255, back)
    quad('g', [(.166, 1.30), (.175, 1.30), (.185, .09), (.176, .09)], 255, back)
    quad('g', [(.52, 1.62), (.532, 1.62), (.532, 1.30), (.52, 1.30)], 255, back); quad('g', [(.655, 1.62), (.672, 1.62), (.672, 1.30), (.655, 1.30)], 255, back)
    for pts in ([(.03, .60), (.20, .60)], [(.03, .44), (.20, .44)]): quad('b', [pts[0], pts[1], (pts[1][0], pts[1][1] - .006), (pts[0][0], pts[0][1] - .006)], 84, back)     # knee pads
    quad('b', [(.05, .97), (.15, .985), (.15, .977), (.05, .962)], 80, back); quad('b', [(.02, .90), (.03, .90), (.035, .09), (.03, .09)], 96, back)                                 # pockets, inner seams
D['b'].line([(X(0), Z(1.50)), (X(0), Z(.90))], fill=70, width=6); D['b'].line([(X(.006), Z(1.50)), (X(.006), Z(.90))], fill=190, width=2)     # the zip
D['b'].line([(X(0, True), Z(1.33)), (X(0, True), Z(.80))], fill=92, width=3)
def stamp(im, x, z, wide, back):
    im = im.resize((int(wide * W / 4), int(wide * W / 4 * im.height / im.width * (H / 1.62) / (W / 4))), Image.LANCZOS); layer['g'].paste(255, (int(X(x, back) - im.width / 2), int(Z(z) - im.height / 2)), im)
stamp(word, -.085, 1.27, .105, False); stamp(mark, .085, 1.27, .05, False); stamp(word, 0, 1.22, .27, True); stamp(mark, 0, 1.44, .09, True)
rng = np.random.default_rng(4); shade = np.array(layer['b'], float)
for size, k in ((24, 26), (70, 20), (6, 10)):      # creases that run mostly across
    n = rng.normal(0, 1, (H // size + 2, W // (size * 2) + 2)); shade += np.array(Image.fromarray(n.astype('f4')).resize((W, H), Image.BICUBIC)) * k * .5
layer['b'] = Image.fromarray(shade.clip(20, 235).astype('u1')); Image.merge('RGB', [layer[k] for k in 'rgb']).save(f'{out}/crew.png')

# ---- The wheel's face: 0.32 m by 0.20 m ----
W, H = 1600, 1000; face = Image.new('RGB', (W, H), (17, 18, 21)); d = ImageDraw.Draw(face)
weave = (np.indices((H, W)).sum(0) // 5 % 4 < 2) * 7 + 14
face = Image.fromarray(np.stack([weave, weave, weave + 3], -1).astype('uint8')); d = ImageDraw.Draw(face)
P = lambda x, z: ((x + .16) / .32 * W, (.10 - z) / .20 * H)
def text(x, z, s, size=26, color=(225, 226, 232)): d.text(P(x, z), s, font=F('InstrumentSans-SemiBold', size), fill=color, anchor='mm')
for x, z, s in [(-.108, .0412, 'BOOST'), (-.084, .0804, 'PAUSE'), (-.0895, .0331, 'BACK'), (-.0735, .0424, 'LIGHT'), (-.106, .0168, 'RADIO'), (-.070, .0118, 'LINE'),
                (.108, .0412, 'PIT'), (.084, .0804, 'RESET'), (.0895, .0331, 'VIEW'), (.0735, .0424, 'SNAP'), (.106, .0168, 'HORN'), (.070, .0118, 'MUSIC')]: text(x, z, s, 19)
for x, z, r, s in [(0, -.052, .0165, 'POWER'), (-.048, -.047, .0125, 'BRAKES'), (.048, -.047, .0125, 'TYRES'), (-.078, -.070, .0115, 'SLIDE'), (.078, -.070, .0115, 'DIFF')]:
    cx, cy = P(x, z)
    for i in range(11):
        a = np.radians(-140 + 28*i); u = r / .32 * W; q = (np.sin(a), -np.cos(a))
        d.line([(cx+q[0]*u*1.12, cy+q[1]*u*1.12), (cx+q[0]*u*1.30, cy+q[1]*u*1.30)], fill=(210, 212, 218), width=4)
    text(x, z + r + .0095, s, 21)
im = word.resize((330, int(330*word.height/word.width))); face.paste(Image.new('RGB', im.size, CREAM), (W//2-165, int(P(0, -.0815)[1])-im.height//2), im)
d.rounded_rectangle([*P(-.056, .0725), *P(.056, -.0225)], 14, fill=(4, 4, 6), outline=(60, 62, 70), width=4)
face.save(f'{out}/wheel.png')

W, H = 1040, 860; im = Image.new('RGB', (W, H), (3, 4, 7)); d = ImageDraw.Draw(im)   # the dash, 0.104 m by 0.086 m: labels only, the shader draws the rest live
t = lambda x, y, s, size, c=(150, 156, 172), a='mm': d.text((x, y), s, font=F('InstrumentSans-SemiBold', size), fill=c, anchor=a)
t(40, 70, 'KM/H', 44, a='lm'); t(W-40, 70, 'PLACE', 44, a='rm'); t(40, 300, 'LAP', 44, a='lm'); t(108, 375, '/', 90); t(W-40, 300, 'AHEAD', 44, a='rm')
t(40, 532, 'CAR', 44, a='lm'); d.rounded_rectangle([144, 494, 500, 570], 12, fill=(24, 28, 40)); t(536, 532, 'FUEL', 44, a='lm'); d.rounded_rectangle([660, 494, W-34, 570], 12, fill=(24, 28, 40))
for i in range(3):
    x = 30 + i*980/3; d.rounded_rectangle([x+8, 604, x+980/3-8, 706], 14, fill=(12, 14, 22), outline=(60, 66, 84), width=5); t(x+490/3, 656, f'{i+1}', 64, (240, 242, 248))
t(40, 786, 'TYRES', 44, a='lm')
for i in range(4): d.rounded_rectangle([216 + i*200, 736, 216 + i*200 + 184, 836], 14, fill=(24, 28, 40))
im.save(f'{out}/dash.png')
digits = Image.new('L', (1760, 256)); d = ImageDraw.Draw(digits)     # speed and gear are live: eleven cells, 160 by 256, the last for reverse
for i, c in enumerate('0123456789R'): d.text((i*160+80, 128), c, font=F('InstrumentSans-SemiBold', 258 if c < 'R' else 236), fill=255, anchor='mm')
digits.save(f'{out}/digits.png')

# ---- The boards beside the track: our own names only. Eight, one above another, 16 to 1 ----
sheet = Image.new('RGB', (1024, 512)); d = ImageDraw.Draw(sheet)
def board(i, back, front, words=None, logo=False):
    d.rectangle([0, i*64, 1024, i*64+63], fill=back)
    for x in (256, 768):
        if logo: m = word.resize((int(38*word.width/word.height), 38), Image.LANCZOS); sheet.paste(Image.new('RGB', m.size, front), (x-m.width//2, i*64+13), m)
        else: d.text((x, i*64+31), words, font=F('InstrumentSans-SemiBold', 44), fill=front, anchor='mm')
board(0, NAVY, CREAM, logo=True); board(1, RED, CREAM, 'NIGHT CIRCUIT'); board(2, CREAM, NAVY, logo=True); board(3, (14, 14, 18), AMBER, 'ScreenSnap')
board(4, (18, 120, 116), CREAM, 'Hey Bombay'); board(5, NAVY, CREAM, 'PITS   80'); board(6, (30, 58, 160), CREAM, 'GFC'); board(7, CREAM, RED, 'DRONE RACER')
sheet.save(f'{out}/boards.png')
