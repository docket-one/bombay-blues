# Puts the tree pictures side by side: trees.png has colour and cover, trees-facing.png the leaves' directions.
#   python join_trees.py <work folder> <out folder>
import sys, zlib, struct
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt
work, out = sys.argv[1:3]
def png16(p):   # Pillow drops 16-bit colour to 8, and these are linear and dark
    b = open(p, 'rb').read(); w, h = struct.unpack('>II', b[16:24]); i = 8; d = b''
    while i < len(b):
        n = struct.unpack('>I', b[i:i+4])[0]
        if b[i+4:i+8] == b'IDAT': d += b[i+8:i+8+n]
        i += n + 12
    raw = np.frombuffer(zlib.decompress(d), 'u1').reshape(h, 1 + w*8); o = np.zeros((h, w*8), 'u1')
    for y in range(h):
        f, r = raw[y, 0], raw[y, 1:].astype(int); up = o[y-1].astype(int) if y else np.zeros(w*8, int)
        if f == 0: o[y] = r
        elif f == 2: o[y] = (r + up) & 255
        else:
            for x in range(w*8):
                a = int(o[y, x-8]) if x >= 8 else 0; c = int(up[x-8]) if x >= 8 else 0; u = int(up[x]); q = a+u-c
                o[y, x] = (r[x] + (a if f == 1 else (a+u)//2 if f == 3 else (a if abs(q-a) <= abs(q-u) and abs(q-a) <= abs(q-c) else u if abs(q-u) <= abs(q-c) else c))) & 255
    return o.reshape(h, w, 4, 2).astype('f')@np.array([256, 1], 'f') / 65535
C, N = [], []
for i in range(4):
    for kind, to in (('Col', C), ('Nor', N)):
        a = png16(f'{work}/tree-{i}-{kind}.png'); al = a[..., 3]; rgb = a[..., :3] / np.maximum(al, 1e-3)[..., None]
        near = distance_transform_edt(al < .35, return_distances=False, return_indices=True); rgb = rgb[near[0], near[1]]    # leaf colour carried out past the edge
        if kind == 'Col': rgb = np.where(rgb <= .0031308, rgb*12.92, 1.055*np.maximum(rgb, 1e-6)**(1/2.4)-.055); to.append(np.dstack([rgb, al]))
        else: to.append(rgb)
Image.fromarray((np.clip(np.hstack(C), 0, 1)*255).astype('u1')).save(f'{out}/trees.png'); Image.fromarray((np.clip(np.hstack(N), 0, 1)*255).astype('u1')).save(f'{out}/trees-facing.png')
