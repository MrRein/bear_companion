"""Иконките в assets/ui/ (само горната папка) – в клетка 14 x 14: по-малките (12 x 12,
13 x 13) получават прозрачна рамка, рисунката не се променя.

    python tools/pad_icons.py
"""
import glob
import os

from PIL import Image

N = 14
UI = os.path.join(os.path.dirname(__file__), "..", "assets", "ui")

for path in sorted(glob.glob(os.path.join(UI, "*.png"))):
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    if w != h or w >= N:
        continue
    off = (N - w) // 2
    out = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    out.paste(im, (off, off))
    out.save(path)
    print(f"{os.path.basename(path)}: {w}x{h} -> {N}x{N}")
