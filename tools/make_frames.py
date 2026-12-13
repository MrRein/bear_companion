"""Рамките за рисуване на ръка (вместо оцветения шаблон box.png) – 24 x 24, ъглите 4 пиксела.

    python tools/make_frames.py            -> assets/ui/menu/default/<рамка>.png (само липсващите)
    python tools/make_frames.py --sheet    -> art_templates/frames_sheet.png (+ _map.png, .json)

Листът е за рисуване: всички рамки една до друга. Връщат се с
    python tools/menu_sheet.py import art_templates/frames_sheet.png
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
KIT = os.path.join(ROOT, "assets", "ui", "menu", "default")
TEMPLATES = os.path.join(ROOT, "art_templates")

INK, WOOD_DARK = (13, 18, 28), (98, 62, 32)
PAPER, CREAM, PAPER_DARK = (255, 244, 220), (255, 248, 230), (240, 221, 186)
HONEY, HONEY_SOFT = (255, 209, 102), (255, 234, 185)

# име: (контур, фон или None за празно, дебелина отляво, за какво е)
FRAMES = {
    "wood": (WOOD_DARK, PAPER, 1, "обикновените карти"),
    "wood_dark": (WOOD_DARK, PAPER_DARK, 1, "неактивното"),
    "wood_clear": (WOOD_DARK, None, 1, "рамка около неща"),
    "ink": (INK, CREAM, 1, "избраното"),
    "ink_honey": (INK, HONEY, 1, "включеното / днес"),
    "honey": (HONEY, HONEY_SOFT, 1, "подчертаното"),
    "wood_left": (WOOD_DARK, CREAM, 2, "с лента отляво"),
}
N, SLICE = 24, 4


def frame(line, fill, left):
    im = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    px = im.load()
    for y in range(N):
        for x in range(N):
            edge = x < left or y == 0 or x == N - 1 or y == N - 1
            if edge:
                px[x, y] = line + (255,)
            elif fill:
                px[x, y] = fill + (255,)
    for x, y in ((0, 0), (N - 1, 0), (0, N - 1), (N - 1, N - 1)):
        px[x, y] = (0, 0, 0, 0)
    return im


def files():
    with open(os.path.join(KIT, "menu.json"), encoding="utf-8") as fh:
        text = fh.read()
    defs = json.loads(text)
    add = []
    for name, (line, fill, left, _) in FRAMES.items():
        path = os.path.join(KIT, name + ".png")
        if not os.path.exists(path):
            frame(line, fill, left).save(path)
            print("нова:", name)
        if name not in defs:
            pad = [left, 1, 1, 1]
            add.append(f'  "{name}": {{"slice": [{SLICE}, {SLICE}, {SLICE}, {SLICE}], "pad": {json.dumps(pad)}}}')
    if add:
        i = text.rstrip().rfind("}")
        body = text[:i].rstrip()
        text = body + ",\n" + ",\n".join(add) + "\n}\n"
        with open(os.path.join(KIT, "menu.json"), "w", encoding="utf-8") as fh:
            fh.write(text)


def sheet(gap=4, s=8):
    rects, x = {}, 0
    for name in FRAMES:
        rects[name] = [x, 0, N, N]
        x += N + gap
    out = Image.new("RGBA", (x - gap, N), (0, 0, 0, 0))
    for name, (rx, ry, _, _) in rects.items():
        out.paste(Image.open(os.path.join(KIT, name + ".png")).convert("RGBA"), (rx, ry))
    os.makedirs(TEMPLATES, exist_ok=True)
    out.save(os.path.join(TEMPLATES, "frames_sheet.png"))
    with open(os.path.join(TEMPLATES, "frames_sheet.json"), "w", encoding="utf-8") as fh:
        fh.write("{\n" + ",\n".join(f'  "{k}": {json.dumps(v)}' for k, v in rects.items()) + "\n}\n")
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except OSError:
        font = ImageFont.load_default()
    label = 44
    big = Image.new("RGBA", (out.width * s, out.height * s + label), (235, 235, 240, 255))
    big.alpha_composite(out.resize((out.width * s, out.height * s), Image.NEAREST), (0, label))
    d = ImageDraw.Draw(big)
    for name, (rx, ry, w, h) in rects.items():
        x0 = rx * s
        for k in (SLICE, w - SLICE):
            d.line([(x0 + k * s, label), (x0 + k * s, label + h * s)], fill=(60, 120, 230))
            d.line([(x0, label + k * s), (x0 + w * s, label + k * s)], fill=(60, 120, 230))
        d.text((x0 + 2, 4), name, fill=(220, 40, 120), font=font)
        d.text((x0 + 2, 22), FRAMES[name][3], fill=(90, 90, 100), font=font)
    big.save(os.path.join(TEMPLATES, "frames_sheet_map.png"))
    print("Лист:", out.size, "→ art_templates/frames_sheet.png")


if __name__ == "__main__":
    files()
    if "--sheet" in sys.argv:
        sheet()
