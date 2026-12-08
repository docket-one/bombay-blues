"""Exports Codex's artwork (design/art, brief: docs/codex-prompts/v3-art-brief.md) into Unity:
  tiles/*.png  -> unity/Assets/BombayBlues/Art/Tiles/<name>.jpg, 768x768 (a tile is about 9 degrees across,
                  so this holds detail for the 1.06x hover lift with mipmaps to spare);
  pano/*.png   -> unity/Assets/BombayBlues/Art/Pano/<name>.jpg, 4096x2048 via upscale_pano.py.
Re-run after Codex changes any image. Usage: python export_art.py"""
import glob, os, subprocess, sys
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = os.path.join(HERE, '..', '..', 'unity', 'Assets', 'BombayBlues', 'Art')

def newer(src, dst):
    return not os.path.exists(dst) or os.path.getmtime(src) > os.path.getmtime(dst)

os.makedirs(os.path.join(UNITY, 'Tiles'), exist_ok=True)
for src in sorted(glob.glob(os.path.join(HERE, 'tiles', '*.png'))):
    dst = os.path.join(UNITY, 'Tiles', os.path.splitext(os.path.basename(src))[0] + '.jpg')
    if newer(src, dst):
        Image.open(src).convert('RGB').resize((768, 768), Image.LANCZOS).save(dst, quality=90)
        print('tile', os.path.basename(dst))

os.makedirs(os.path.join(UNITY, 'Pano'), exist_ok=True)
for src in sorted(glob.glob(os.path.join(HERE, 'pano', '*.png'))):
    dst = os.path.join(UNITY, 'Pano', os.path.splitext(os.path.basename(src))[0] + '.jpg')
    if newer(src, dst):
        subprocess.run([sys.executable, os.path.join(HERE, 'upscale_pano.py'), src, dst], check=True)
