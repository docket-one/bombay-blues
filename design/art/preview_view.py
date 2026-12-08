"""Renders what's straight ahead in a panorama as BombayBlues/Panorama draws it (yaw offset in degrees),
a 110 x 62 degree view, to check a scene's framing. Usage: python preview_view.py <pano.jpg> <yaw> <out.jpg>"""
import sys, math
import numpy as np
from PIL import Image
src, yaw, dst = sys.argv[1], float(sys.argv[2]), sys.argv[3]
pano = np.asarray(Image.open(src).convert('RGB'))
H, W = pano.shape[:2]
w, h = 880, 496
fx = (w / 2) / math.tan(math.radians(55))
xs, ys = np.meshgrid(np.arange(w) - w / 2, h / 2 - np.arange(h))
d = np.stack([xs, ys, np.full_like(xs, fx, dtype=float)], -1).astype(float)
d /= np.linalg.norm(d, axis=-1, keepdims=True)
lon = np.arctan2(d[..., 0], d[..., 2]) + math.radians(yaw)
u = (lon / (2 * math.pi) + 0.5) % 1.0
v = np.arcsin(np.clip(d[..., 1], -1, 1)) / math.pi + 0.5
px = (u * (W - 1)).astype(int)
py = ((1 - v) * (H - 1)).astype(int)
Image.fromarray(pano[py, px]).save(dst, quality=85)
