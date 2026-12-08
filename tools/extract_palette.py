"""
Палитрата (всички различни цветове) на картинките в папка:

    python tools/extract_palette.py <папка> <име>

Пише art_templates/palettes/<име>.png (квадратче за всеки цвят с кода му и колко пъти се
среща), <име>.gpl (за Aseprite/GIMP/Krita) и <име>.hex (по един код на ред, за Lospec/Aseprite).
Цветовете са подредени по оттенък и светлина; полупрозрачните са отделно, с алфата им.
"""
import colorsys
import os
import sys
from collections import Counter

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")


def collect(folder):
    count = Counter()
    for dirpath, _, files in os.walk(folder):
        for f in files:
            if not f.lower().endswith(".png"):
                continue
            im = Image.open(os.path.join(dirpath, f)).convert("RGBA")
            for n, c in im.getcolors(im.width * im.height):
                if c[3] == 0:
                    continue
                count[c] += n
    return count


def order(c):
    r, g, b, a = c
    h, l, s = colorsys.rgb_to_hls(r / 255, g / 255, b / 255)
    gray = s < 0.12
    return (a < 255, gray, round(h * 12) if not gray else 0, l)


def main():
    folder, name = sys.argv[1], sys.argv[2]
    count = collect(folder)
    colors = sorted(count, key=order)
    out = os.path.join(ROOT, "art_templates", "palettes")
    os.makedirs(out, exist_ok=True)

    with open(os.path.join(out, name + ".hex"), "w") as fh:
        for r, g, b, a in colors:
            fh.write(f"{r:02x}{g:02x}{b:02x}" + (f"{a:02x}" if a < 255 else "") + "\n")
    with open(os.path.join(out, name + ".gpl"), "w") as fh:
        fh.write(f"GIMP Palette\nName: {name}\nColumns: 8\n#\n")
        for r, g, b, a in colors:
            fh.write(f"{r:3d} {g:3d} {b:3d}\t#{r:02x}{g:02x}{b:02x}" + (f" alpha {a}" if a < 255 else "") + f" x{count[(r, g, b, a)]}\n")

    cols, sw, sh = 8, 120, 74
    rows = (len(colors) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * sw, rows * sh + 36), (250, 246, 236))
    d = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("DejaVuSans.ttf", 12)
        big = ImageFont.truetype("DejaVuSans-Bold.ttf", 16)
    except OSError:
        font = big = ImageFont.load_default()
    d.text((8, 8), f"{name}: {len(colors)} цвята", fill=(13, 18, 28), font=big)
    checker = Image.new("RGB", (sw - 12, 44), (255, 255, 255))
    cd = ImageDraw.Draw(checker)
    for y in range(0, 44, 8):
        for x in range(0, sw - 12, 8):
            if (x // 8 + y // 8) % 2:
                cd.rectangle([x, y, x + 7, y + 7], fill=(204, 204, 204))
    for i, c in enumerate(colors):
        x, y = (i % cols) * sw + 6, (i // cols) * sh + 36
        sheet.paste(checker, (x, y))
        swatch = Image.new("RGBA", (sw - 12, 44), c)
        sheet.paste(swatch, (x, y), swatch)
        d.rectangle([x, y, x + sw - 13, y + 43], outline=(13, 18, 28))
        r, g, b, a = c
        label = f"#{r:02x}{g:02x}{b:02x}" + (f" a{a}" if a < 255 else "")
        d.text((x, y + 46), label, fill=(13, 18, 28), font=font)
        d.text((x + sw - 46, y + 46), f"×{count[c]}", fill=(125, 98, 72), font=font)
    sheet.save(os.path.join(out, name + ".png"))
    print(name, len(colors), "цвята →", os.path.relpath(os.path.join(out, name + ".png"), ROOT))


if __name__ == "__main__":
    main()
