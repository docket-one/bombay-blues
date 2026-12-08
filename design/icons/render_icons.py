"""Renders design/icons/*.svg to white-on-transparent PNG sprites for Unity (design.md 5.3).
Run from the repo root: python design/icons/render_icons.py"""
import pathlib
import fitz  # PyMuPDF

SIZE = 128  # px: 4x a 32 dp icon's largest use
src = pathlib.Path("design/icons")
dst = pathlib.Path("unity/Assets/BombayBlues/Art/Icons")
dst.mkdir(parents=True, exist_ok=True)
count = 0
for svg in sorted(src.glob("*.svg")):
    text = svg.read_text(encoding="utf-8").replace("currentColor", "#FFFFFF")
    doc = fitz.open(stream=text.encode("utf-8"), filetype="svg")
    page = doc[0]
    zoom = SIZE / max(page.rect.width, page.rect.height)
    pix = page.get_pixmap(matrix=fitz.Matrix(zoom, zoom), alpha=True)
    pix.save(dst / (svg.stem + ".png"))
    count += 1
print(f"rendered {count} icons at {SIZE}px into {dst}")
