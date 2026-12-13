"""src/nabiz.ico dosyasını üretir: py -3.12 tools/make_icon.py"""
from pathlib import Path

from PIL import Image, ImageDraw

PULSE = [(0.10, 0.54), (0.30, 0.54), (0.41, 0.24), (0.57, 0.80), (0.68, 0.54), (0.90, 0.54)]
SIZES = [256, 64, 48, 40, 32, 24, 20, 16]


def draw(size):
    n = size * 8
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, n - 1, n - 1], radius=n * 0.22, fill=(18, 22, 31, 255))
    w = int(n * (0.12 if size <= 24 else 0.085))
    pts = [(x * n, y * n) for x, y in PULSE]
    d.line(pts, fill=(90, 169, 255, 255), width=w, joint="curve")
    for x, y in pts:
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=(90, 169, 255, 255))
    return img.resize((size, size), Image.LANCZOS)


frames = [draw(s) for s in SIZES]
out = Path(__file__).resolve().parent.parent / "src" / "nabiz.ico"
frames[0].save(out, sizes=[(s, s) for s in SIZES], append_images=frames[1:], bitmap_format="bmp")
print(out, out.stat().st_size)
