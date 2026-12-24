# Puts the tree pictures together, four across and two down: trees.png has colour and cover, trees-facing.png the leaves' directions.
#   python join_trees.py <work folder> <out folder>
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt
work, out = sys.argv[1:3]; C, N = [], []
for i in range(8):
    d = np.load(f'{work}/tree-{i}.npz')
    for kind, to in (('Col', C), ('Nor', N)):
        a = d[kind]; al = a[..., 3]; rgb = a[..., :3] / np.maximum(al, 1e-3)[..., None]
        near = distance_transform_edt(al < .35, return_distances=False, return_indices=True); rgb = rgb[near[0], near[1]]    # leaf colour carried out past the edge
        if kind == 'Col': rgb = np.where(rgb <= .0031308, rgb*12.92, 1.055*np.maximum(rgb, 1e-6)**(1/2.4)-.055); to.append(np.dstack([rgb, al]))
        else: to.append(rgb)
sheet = lambda t: Image.fromarray((np.clip(np.vstack([np.hstack(t[4:]), np.hstack(t[:4])]), 0, 1)*255).astype('u1'))       # the first four at the bottom, where v = 0
sheet(C).save(f'{out}/trees.png'); sheet(N).save(f'{out}/trees-facing.png')
