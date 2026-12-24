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
S = 2048; car = Image.new('RGB', (S, S), RED); d = ImageDraw.Draw(car)
top = lambda x, y: ((x + 1.05) / 2.1 * .6 * S, (1 - (y + 4.55) / 6) * S)
side = lambda y, z, left: ((.6 + (.2 if left else 0) + z / 1.2 * .2) * S, (1 - (y + 4.55) / 6) * S)
def both(points, color):
    d.polygon([top(x, y) for x, y in points], fill=color); d.polygon([top(-x, y) for x, y in points], fill=color)
def flank(points, color):
    for left in (False, True): d.polygon([side(y, z, left) for y, z in points], fill=color)
# Navy grows from the cockpit back over the engine; an amber line and a cream line lead it.
for grow, c in ((.075, CREAM), (.035, AMBER), (0, NAVY)):
    both([(0, -2.02 + grow), (.18 + grow, -2.05 + grow), (.34 + grow, -2.7), (.34 + grow, -4.6), (0, -4.6)], c)
    both([(1.05, -1.75 + grow*1.5), (.30, -2.55 + grow*1.5), (.30, -4.6), (1.05, -4.6)], c)
    flank([(-1.98 + grow, 1.2), (-2.75 + grow, 0), (-4.6, 0), (-4.6, 1.2)], c)
    both([(0, .62 - grow), (.10, .62 - grow), (.22, 1.5), (0, 1.5)], c)
    flank([(.62 - grow, 0), (.62 - grow, 1.2), (1.5, 1.2), (1.5, 0)], c)
both([(1.05, 1.5), (.45, 1.5), (.45, .70), (1.05, .70)], NAVY); both([(1.05, 1.5), (.86, 1.5), (.86, .70), (1.05, .70)], AMBER)
flank([(-3.70, .40), (-3.70, 1.2), (-4.6, 1.2), (-4.6, .40)], RED)
def put(im, at, size, color, turn=0, flip=False):   # centred
    im = im.resize((max(1, int(size[0])), max(1, int(size[1]))), Image.LANCZOS)
    if turn: im = im.rotate(turn, expand=True)
    if flip: im = im.transpose(Image.FLIP_TOP_BOTTOM)
    car.paste(Image.new('RGB', im.size, color), (int(at[0] - im.width/2), int(at[1] - im.height/2)), im)
px, py, pz = .6 * S / 2.1, S / 6, .2 * S / 1.2     # texels in a metre: across, along, up
# On the nose for the driver, drawn long because it is seen at a slant.
put(word, top(0, -.70), (.36*px, .19*py), CREAM); put(mark, top(0, -.36), (.17*px, .26*py), CREAM)
# On each flank, reading forwards, and over the engine for the car behind.
for left in (False, True):
    at = side(-1.93, .43, left)
    im = word.resize((int(1.05*py), int(.155*pz*1.05)), Image.LANCZOS).rotate(90, expand=True)     # along v; letters' up is +u
    im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if left: im = im.transpose(Image.FLIP_TOP_BOTTOM)
    car.paste(Image.new('RGB', im.size, CREAM), (int(at[0]-im.width/2), int(at[1]-im.height/2)), im)
    at = side(-3.95, .72, left); im = mark.resize((int(.27*py), int(.27*pz)), Image.LANCZOS).rotate(90, expand=True).transpose(Image.FLIP_LEFT_RIGHT)
    if left: im = im.transpose(Image.FLIP_TOP_BOTTOM)
    car.paste(Image.new('RGB', im.size, CREAM), (int(at[0]-im.width/2), int(at[1]-im.height/2)), im)
n = Image.new('L', (400, 260)); ImageDraw.Draw(n).text((200, 130), '26', font=F('InstrumentSans-SemiBold', 250), fill=255, anchor='mm'); n = n.crop(n.getbbox())
put(n, top(0, .22), (.13*px, .24*py), CREAM)
for s in (-1, 1): put(word, top(s*.56, -1.36), (.30*px, .10*py), CREAM)
car.save(f'{out}/car.png')

# ---- The wheel's face: 0.32 m by 0.20 m ----
W, H = 1600, 1000; face = Image.new('RGB', (W, H), (17, 18, 21)); d = ImageDraw.Draw(face)
weave = (np.indices((H, W)).sum(0) // 5 % 4 < 2) * 7 + 14
face = Image.fromarray(np.stack([weave, weave, weave + 3], -1).astype('uint8')); d = ImageDraw.Draw(face)
P = lambda x, z: ((x + .16) / .32 * W, (.10 - z) / .20 * H)
def text(x, z, s, size=26, color=(225, 226, 232)): d.text(P(x, z), s, font=F('InstrumentSans-SemiBold', size), fill=color, anchor='mm')
for x, z, s in [(-.108, .0412, 'BOOST'), (-.084, .0804, 'PAUSE'), (-.0895, .0331, 'BACK'), (-.0735, .0424, 'LIGHT'), (-.106, .0168, 'RADIO'), (-.070, .0118, 'LINE'),
                (.108, .0412, 'PIT'), (.084, .0804, 'RESET'), (.0895, .0331, 'VIEW'), (.0735, .0424, 'SNAP'), (.106, .0168, 'HELP'), (.070, .0118, 'MUSIC')]: text(x, z, s, 19)
for x, z, r, s in [(0, -.052, .0165, 'POWER'), (-.048, -.047, .0125, 'BRAKES'), (.048, -.047, .0125, 'TYRES'), (-.078, -.070, .0115, 'SLIDE'), (.078, -.070, .0115, 'DIFF')]:
    cx, cy = P(x, z)
    for i in range(11):
        a = np.radians(-140 + 28*i); u = r / .32 * W; q = (np.sin(a), -np.cos(a))
        d.line([(cx+q[0]*u*1.12, cy+q[1]*u*1.12), (cx+q[0]*u*1.30, cy+q[1]*u*1.30)], fill=(210, 212, 218), width=4)
    text(x, z + r + .0095, s, 21)
im = word.resize((330, int(330*word.height/word.width))); face.paste(Image.new('RGB', im.size, CREAM), (W//2-165, int(P(0, -.0815)[1])-im.height//2), im)
d.rounded_rectangle([*P(-.056, .0725), *P(.056, -.0225)], 14, fill=(4, 4, 6), outline=(60, 62, 70), width=4)
face.save(f'{out}/wheel.png')

def dash(name, place, lap, gap, power, hot):   # what the game will draw live, 0.104 m by 0.086 m
    W, H = 1040, 860; im = Image.new('RGB', (W, H), (3, 4, 7)); d = ImageDraw.Draw(im)
    t = lambda x, y, s, size, c=(240, 242, 248), a='mm', f='InstrumentSans-SemiBold': d.text((x, y), s, font=F(f, size), fill=c, anchor=a)
    grey = (150, 156, 172)
    t(40, 70, 'KM/H', 44, grey, 'lm'); t(W-40, 70, 'PLACE', 44, grey, 'rm'); t(W-36, 170, place, 150, AMBER, 'rm')
    t(40, 300, 'LAP', 44, grey, 'lm'); t(36, 375, lap, 90, a='lm'); t(W-40, 300, 'AHEAD', 44, grey, 'rm'); t(W-36, 375, gap, 90, (120, 230, 140), 'rm')
    d.rounded_rectangle([30, 490, W-30, 585], 16, fill=(24, 28, 40)); d.rounded_rectangle([30, 490, 30+(W-60)*power, 585], 16, fill=(52, 196, 108)); t(W/2, 538, 'BOOST', 52, (4, 10, 8))
    for i, h in enumerate(hot):
        x = 30 + i*(W-60)/4; c = (52, 150, 220) if h < 85 else (52, 196, 108) if h < 105 else (240, 90, 50)
        d.rounded_rectangle([x+8, 625, x+(W-60)/4-8, 820], 16, fill=tuple(v//4 for v in c), outline=c, width=6); t(x+(W-60)/8, 722, f'{h}°', 78)
    im.save(f'{out}/dash-{name}.png')
dash('day', '3', '4/12', '0.6', .72, (96, 98, 101, 99)); dash('night', '2', '9/12', '1.1', .44, (92, 95, 99, 97)); dash('rain', '5', '2/12', '0.9', .88, (74, 77, 82, 80))

digits = Image.new('L', (1600, 256)); d = ImageDraw.Draw(digits)     # speed and gear are live: ten cells, 160 by 256
for i in range(10): d.text((i*160+80, 128), str(i), font=F('InstrumentSans-SemiBold', 258), fill=255, anchor='mm')
digits.save(f'{out}/digits.png')

# ---- Rivals wear the same shapes in their own colours ----
base = np.array([RED, NAVY, CREAM, AMBER], float); im = np.array(car.resize((1024, 1024), Image.LANCZOS), float)
w = np.exp(-((im[:, :, None] - base) ** 2).sum(-1) / 900.); w /= w.sum(-1, keepdims=True)
for i, colours in enumerate([((18, 120, 116), (12, 32, 36), (240, 244, 240), (190, 230, 60)), ((236, 234, 228), (30, 58, 160), (20, 26, 60), (225, 60, 120)), ((242, 178, 28), (24, 24, 28), (250, 246, 236), (214, 48, 26))]):
    Image.fromarray((w @ np.array(colours, float)).clip(0, 255).astype('u1')).save(f'{out}/rival-{i}.png')

# ---- The boards beside the track: our own names only. Eight, one above another, 16 to 1 ----
sheet = Image.new('RGB', (1024, 512)); d = ImageDraw.Draw(sheet)
def board(i, back, front, words=None, logo=False):
    d.rectangle([0, i*64, 1024, i*64+63], fill=back)
    for x in (256, 768):
        if logo: m = word.resize((int(38*word.width/word.height), 38), Image.LANCZOS); sheet.paste(Image.new('RGB', m.size, front), (x-m.width//2, i*64+13), m)
        else: d.text((x, i*64+31), words, font=F('InstrumentSans-SemiBold', 44), fill=front, anchor='mm')
board(0, NAVY, CREAM, logo=True); board(1, RED, CREAM, 'NIGHT CIRCUIT'); board(2, CREAM, NAVY, logo=True); board(3, (14, 14, 18), AMBER, 'ScreenSnap')
board(4, (18, 120, 116), CREAM, 'Hey Bombay'); board(5, AMBER, NAVY, 'ROYAL PARK'); board(6, (30, 58, 160), CREAM, 'GFC'); board(7, CREAM, RED, 'DRONE RACER')
sheet.save(f'{out}/boards.png')
