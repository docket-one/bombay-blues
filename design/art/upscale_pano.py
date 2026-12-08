"""Readies Codex's equirectangular panoramas for Unity: 1774x887 up to 4096x2048 with Lanczos and a light
unsharp mask (about 11 px a degree, near the phone's per-eye density in a viewer), wrapping the left and
right edges first so the join stays seamless.
Usage: python upscale_pano.py <in.png> <out.jpg>"""
import sys
from PIL import Image, ImageFilter

PAD = 32
W, H = 4096, 2048
src, dst = sys.argv[1], sys.argv[2]
im = Image.open(src).convert('RGB')
w, h = im.size
wrapped = Image.new('RGB', (w + 2 * PAD, h))
wrapped.paste(im, (PAD, 0))
wrapped.paste(im.crop((w - PAD, 0, w, h)), (0, 0))
wrapped.paste(im.crop((0, 0, PAD, h)), (w + PAD, 0))
sx = W / w
big = wrapped.resize((round((w + 2 * PAD) * sx), H), Image.LANCZOS)
big = big.filter(ImageFilter.UnsharpMask(radius=1.6, percent=60, threshold=2))
off = round(PAD * sx)
big = big.crop((off, 0, off + W, H))
big.save(dst, quality=92)
print(f'{src} -> {dst} {big.size}')
