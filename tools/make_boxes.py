"""
Шаблоните на кутиите, които досега се рисуваха от кода (assets/ui/menu/default):

    python tools/make_boxes.py

Шаблоните са СИВИ: черното става цветът на контура, бялото – цветът на фона (сивото помежду –
смесено). Цветовете идват от кода и от скина на менюто, затова 4 файла стигат за всички кутии:

  box.png       – рамка с контур от всички страни (в ъглите липсва по един пиксел)
  box_left.png  – рамка с по-дебел контур отляво (блоковете на задачите по часове)
  stripe.png    – само черта отляво (редовете в календара)
  fill.png      – само фон, със стъпала в ъглите (заоблените петна без контур)

И плъзгачът: scroll_track.png, scroll_thumb[_hover|_down].png (в цветовете на менюто).

ВНИМАНИЕ: презаписва файловете. Ако си ги прерисувал – не го пускай (или пусни с --only-missing).
"""
import json
import os
import sys

from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "assets", "ui", "menu", "default")
ONLY_MISSING = "--only-missing" in sys.argv

INK, HONEY, HOVER, PAPER_DARK = (13, 18, 28), (255, 209, 102), (255, 226, 154), (240, 221, 186)
BLACK, WHITE, CLEAR = (0, 0, 0, 255), (255, 255, 255, 255), (0, 0, 0, 0)

defs = {}


def save(name, im, slc, pad, recolor=True):
    path = os.path.join(OUT, name + ".png")
    if not (ONLY_MISSING and os.path.exists(path)):
        im.save(path)
    d = {"slice": slc, "pad": pad}
    if not recolor:
        d["recolor"] = False
    defs[name] = d


def frame(n, left, line, fill, corner=True):
    """n×n: контур (отляво – left пиксела, другаде 1), фон; в ъглите липсва по един пиксел."""
    im = Image.new("RGBA", (n, n), fill)
    px = im.load()
    for x in range(n):
        for y in range(n):
            if x < left or y == 0 or x == n - 1 or y == n - 1:
                px[x, y] = line
    if corner:
        # Ъгълът: липсва само крайният пиксел – контурите се срещат по диагонал.
        for x, y in ((0, 0), (n - 1, 0), (0, n - 1), (n - 1, n - 1)):
            px[x, y] = CLEAR
    return im


# pad = колко пиксела е контурът (съдържанието започва след него)
save("box", frame(7, 1, BLACK, WHITE), [3, 3, 3, 3], [1, 1, 1, 1], recolor=False)
save("box_left", frame(7, 2, BLACK, WHITE), [3, 3, 3, 3], [2, 1, 1, 1], recolor=False)
stripe = Image.new("RGBA", (3, 3), WHITE)
for y in range(3):
    stripe.putpixel((0, y), BLACK)
save("stripe", stripe, [1, 1, 1, 1], [1, 0, 0, 0], recolor=False)
fill = Image.new("RGBA", (5, 5), WHITE)
for x, y in ((0, 0), (4, 0), (0, 4), (4, 4)):
    fill.putpixel((x, y), CLEAR)
save("fill", fill, [2, 2, 2, 2], [0, 0, 0, 0], recolor=False)

# ── плъзгачът (в цветовете на класическото меню; другите скинове го преоцветяват) ──
save("scroll_track", frame(5, 1, INK + (255,), PAPER_DARK + (255,)), [2, 2, 2, 2], [1, 1, 1, 1])
for suf, f, light, shade in (("", HONEY, HOVER, (222, 168, 64)),
                             ("_hover", HOVER, (255, 240, 200), HONEY),
                             ("_down", (240, 170, 60), HONEY, (200, 130, 40))):
    # Палецът запълва улея (3 пиксела): медено, светла ивица вляво, сянка вдясно и долу.
    im = Image.new("RGBA", (3, 8), f + (255,))
    for y in range(8):
        im.putpixel((0, y), light + (255,))
        im.putpixel((2, y), shade + (255,))
    for x in range(3):
        im.putpixel((x, 0), INK + (255,))
        im.putpixel((x, 6), shade + (255,))
        im.putpixel((x, 7), INK + (255,))
    save("scroll_thumb" + suf, im, [1, 1, 1, 2], [0, 0, 0, 0])

# ── menu.json: махат се старите записи на кутиите и се добавят тези ──
path = os.path.join(OUT, "menu.json")
with open(path, encoding="utf-8") as fh:
    js = json.load(fh)
old = lambda k: k.startswith(("boxes/", "rank/", "tag")) or k in defs
js = {k: v for k, v in js.items() if not old(k)}
js.update(defs)
with open(path, "w", encoding="utf-8") as fh:
    fh.write("{\n" + ",\n".join(f'  "{k}": {json.dumps(v)}' for k, v in js.items()) + "\n}\n")
print("Шаблони:", len(defs))
