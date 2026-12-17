"""Рамките за рисуване на ръка (вместо оцветения шаблон box.png) – 24 x 24, ъглите 4 пиксела –
и другите малки рисунки на менюто (книжката, опашката на балончето).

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
}
N, SLICE = 24, 4

LEATHER = (122, 74, 42)


def art(rows, colors):
    """Малка рисунка от редове със знаци (. – празно)."""
    im = Image.new("RGBA", (len(rows[0]), len(rows)), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != ".":
                im.putpixel((x, y), colors[ch] + (255,))
    return im


def donut(n=30, hole=8.5):
    """Поничката за „Как прекара времето“: черен контур отвън и отвътре, бяло – частите."""
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    c, R = (n - 1) / 2, n / 2 - 0.5
    inside = lambda x, y, r: (x - c) ** 2 + (y - c) ** 2 <= r * r
    for y in range(n):
        for x in range(n):
            if not inside(x, y, R) or inside(x, y, hole):
                continue
            edge = any(not inside(x + dx, y + dy, R) or inside(x + dx, y + dy, hole)
                       for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
            im.putpixel((x, y), (13, 18, 28, 255) if edge else (255, 255, 255, 255))
    return im


def small(line, fill, n=8):
    im = Image.new("RGBA", (n, n), line + (255,))
    for y in range(1, n - 1):
        for x in range(1, n - 1):
            im.putpixel((x, y), fill + (255,))
    for x, y in ((0, 0), (n - 1, 0), (0, n - 1), (n - 1, n - 1)):
        im.putpixel((x, y), (0, 0, 0, 0))
    return im


# Другите рисунки (не рамки): име: (рисунка, slice [ляво, горе, дясно, долу], pad, за какво е)
EXTRAS = {
    # Корицата на книжката („Мечо“): кожа с черен ръб.
    "book_cover": (lambda: frame(INK, LEATHER, 1), [SLICE] * 4, [1, 1, 1, 1], "корицата на книжката"),
    # Гръбчето между страниците – повтаря се надолу.
    "book_spine": (lambda: art(["dml"] * 4, {"d": (90, 55, 30), "m": (120, 78, 45), "l": (150, 100, 60)}), [0, 0, 0, 0], [0, 0, 0, 0], "гръбчето"),
    # Опашката на балончето с репликата (сочи наляво, към мечока).
    # Червеното квадратче: „спри“ и знакът „!“ (има нещо за теб) – малки, затова 8 x 8.
    "red": (lambda: small(INK, (220, 90, 80)), [3, 3, 3, 3], [1, 1, 1, 1], "спри / „!“"),
    # Поничката: сивото (бялото и всички сиви) се оцветява в цвета на частта по ъгъла
    # (бяло – чистият цвят, по-тъмно сиво – по-тъмен); черното и цветните пиксели остават.
    "donut": (donut, [0, 0, 0, 0], [0, 0, 0, 0], "кръгът „Как прекара времето“"),
    "bubble_tail": (lambda: art(["..k", ".kc", "kcc", ".kc", "..k"], {"k": INK, "c": CREAM}), [0, 0, 0, 0], [0, 0, 0, 0], "опашка на балончето"),
    # Полетата за писане: обикновено и при посочване/писане (като wood и ink в началото).
    "input": (lambda: Image.open(os.path.join(KIT, "wood.png")).convert("RGBA"), [SLICE] * 4, [1, 1, 1, 1], "поле за писане"),
    "input_hover": (lambda: Image.open(os.path.join(KIT, "ink.png")).convert("RGBA"), [SLICE] * 4, [1, 1, 1, 1], "поле – посочено / пише"),
    # Страниците на книжката (дневника): лявата и дясната, без контур – гръбчето е между тях.
    "book_page_left": (lambda: Image.new("RGBA", (N, N), (255, 244, 230, 255)), [SLICE] * 4, [0, 0, 0, 0], "лява страница"),
    "book_page_right": (lambda: Image.new("RGBA", (N, N), (255, 244, 230, 255)), [SLICE] * 4, [0, 0, 0, 0], "дясна страница"),
    # Пътечката на проекта (прозорецът на проекта): сандъчетата, звената и линията.
    "project_box": (lambda: frame((181, 125, 70), (233, 216, 196), 1), [SLICE] * 4, [1, 1, 1, 1], "сандъче – още не (?)"),
    "project_box_now": (lambda: frame(HONEY, CREAM, 1), [SLICE] * 4, [1, 1, 1, 1], "сандъче – сегашното / за отваряне"),
    "project_box_done": (lambda: frame((120, 180, 80), (215, 233, 203), 1), [SLICE] * 4, [1, 1, 1, 1], "сандъче – взето"),
    "project_node": (lambda: frame(INK, CREAM, 1), [SLICE] * 4, [1, 1, 1, 1], "звено на линията"),
    "project_node_done": (lambda: frame(INK, (120, 180, 80), 1), [SLICE] * 4, [1, 1, 1, 1], "минато звено (с отметка)"),
    "project_track": (lambda: frame(INK, (214, 190, 150), 1), [SLICE] * 4, [1, 1, 1, 1], "линията – празна"),
    "project_track_fill": (lambda: small((103, 154, 77), (120, 180, 80), 12), [3, 3, 3, 3], [0, 0, 0, 0], "линията – изминатото (зелено)"),
}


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
    for name, (make, cut, pad, _) in EXTRAS.items():
        path = os.path.join(KIT, name + ".png")
        if not os.path.exists(path):
            make().save(path)
            print("нова:", name)
        if name not in defs:
            add.append(f'  "{name}": {{"slice": {json.dumps(cut)}, "pad": {json.dumps(pad)}}}')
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
    width, x, y = x - gap, 0, N + gap
    for name in EXTRAS:
        w, h = Image.open(os.path.join(KIT, name + ".png")).size
        rects[name] = [x, y, w, h]
        x += max(w, N) + gap
    width = max(width, x - gap)
    height = max(r[1] + r[3] for r in rects.values())
    out = Image.new("RGBA", (width, height), (0, 0, 0, 0))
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
    rows = sorted({r[1] for r in rects.values()})
    top = {ry: i * label + ry * s for i, ry in enumerate(rows, 1)}
    big = Image.new("RGBA", (out.width * s, out.height * s + label * len(rows)), (235, 235, 240, 255))
    d = ImageDraw.Draw(big)
    info = {**{k: (v[3], [SLICE] * 4) for k, v in FRAMES.items()}, **{k: (v[3], v[1]) for k, v in EXTRAS.items()}}
    for name, (rx, ry, w, h) in rects.items():
        x0, y0 = rx * s, top[ry]
        big.alpha_composite(out.crop((rx, ry, rx + w, ry + h)).resize((w * s, h * s), Image.NEAREST), (x0, y0))
        what, (L, T, R, B) = info[name]
        for k in (L, w - R):
            if 0 < k < w:
                d.line([(x0 + k * s, y0), (x0 + k * s, y0 + h * s)], fill=(60, 120, 230))
        for k in (T, h - B):
            if 0 < k < h:
                d.line([(x0, y0 + k * s), (x0 + w * s, y0 + k * s)], fill=(60, 120, 230))
        d.text((x0 + 2, y0 - label + 4), name, fill=(220, 40, 120), font=font)
        d.text((x0 + 2, y0 - label + 22), what, fill=(90, 90, 100), font=font)
    big.save(os.path.join(TEMPLATES, "frames_sheet_map.png"))
    print("Лист:", out.size, "→ art_templates/frames_sheet.png")


if __name__ == "__main__":
    files()
    if "--sheet" in sys.argv:
        sheet()
