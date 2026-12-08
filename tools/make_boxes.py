"""
Картинките на кутиите, които досега се рисуваха от кода (assets/ui/menu/default):

    python tools/make_boxes.py

  boxes/<контур>_<фон>[_round|_square].png – рамка с контур и фон от цветовете на менюто
        (UiSkin ги слага сам на всяка такава рамка). Контури: ink, wood, woodlight, honey.
        Фонове: цветовете на менюто + „…soft<NN>“ (цвят, смесен NN% с кремавото), good, bad, clear.
  rank/plaque_<медал>[_hover].png, rank/frame_<медал>.png – плочката и рамката в цвета на ранга.
  tag.png, tagblock[_plain|_ghost].png, tagrow[_plain].png – СИВИ: оцветяват се в цвета на
        етикета (черното → цветът, бялото → кремавото на менюто).
  scroll_track.png, scroll_thumb[_hover|_down].png – плъзгачът.

ВНИМАНИЕ: презаписва файловете. Ако си ги прерисувал – не го пускай (или пусни с --only-missing).
Всичко е в класическите цветове; другите скинове на менюто ги преоцветяват.
"""
import json
import os
import sys

from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "assets", "ui", "menu", "default")
ONLY_MISSING = "--only-missing" in sys.argv

T = dict(ink=(13, 18, 28), wood=(139, 90, 43), wooddark=(98, 62, 32), woodlight=(181, 125, 70),
         paper=(255, 244, 220), paperdark=(240, 221, 186), tile=(251, 233, 200), tileart=(236, 208, 160),
         hover=(255, 226, 154), honey=(255, 209, 102), cream=(255, 248, 230), muted=(125, 98, 72),
         empty=(214, 190, 150), good=(120, 180, 80), bad=(220, 90, 80))
LINES = {"ink": T["ink"], "wood": T["wooddark"], "woodlight": T["woodlight"], "honey": T["honey"]}


def mix(c, m):
    cr = T["cream"]
    return tuple(round(cr[i] + (c[i] - cr[i]) * m) for i in range(3))


def fill_color(name):
    if name == "clear":
        return (0, 0, 0, 0)
    if "soft" in name:
        base, pct = name.split("soft")
        return mix(T[base], int(pct) / 100) + (255,)
    return T[name] + (255,)


# Само тези, които менюто ползва (самопроверката пише „ползвани спрайтове“). Нов: добави го тук.
# Липсващ вариант (_round/_square) → взима се обикновеният; липсваща кутия → рисува я кодът.
BOXES = [
    "honey_cream", "honey_honeysoft15", "honey_honeysoft15_round", "honey_honeysoft35", "ink_bad",
    "ink_cream", "ink_cream_round", "ink_cream_square", "ink_empty", "ink_good",
    "ink_goodsoft30", "ink_honey", "ink_honey_square", "ink_honeysoft25", "ink_honeysoft45",
    "ink_honeysoft55", "ink_hover", "ink_paper", "ink_paperdark", "ink_tile",
    "ink_tileart", "ink_tileart_round", "ink_woodlightsoft30", "wood_clear", "wood_cream",
    "wood_honeysoft35", "wood_hover", "wood_paper", "wood_paperdark", "wood_tile",
    "wood_tileart", "woodlight_clear", "woodlight_paper", "woodlight_paperdark",
]

RANKS = {  # светъл, тъмен – като PetWindow.RankColors
    "stone": ((176, 156, 128), (79, 66, 50)), "bronze": ((240, 150, 100), (96, 36, 23)),
    "silver": ((160, 192, 214), (50, 69, 76)), "gold": ((236, 176, 40), (90, 52, 4)),
    "emerald": ((90, 200, 70), (22, 65, 7)), "diamond": ((70, 214, 240), (4, 64, 73)),
    "amethyst": ((228, 110, 228), (63, 16, 69)), "ruby": ((240, 100, 110), (70, 14, 24)),
}

defs = {}


def save(name, im, slc, pad, recolor=True):
    path = os.path.join(OUT, name + ".png")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if not (ONLY_MISSING and os.path.exists(path)):
        im.save(path)
    d = {"slice": slc, "pad": pad}
    if not recolor:
        d["recolor"] = False
    defs[name] = d


def box(line, fill, steps, n=8, left=1, dashed=False, dash_gap=None):
    """Рамка n×n: контур (отляво – left пиксела), фон, стъпала в ъглите (0, 1 или 2)."""
    L = tuple(line) + (255,) if len(line) == 3 else line
    im = Image.new("RGBA", (n, n), fill)
    px = im.load()
    for x in range(n):
        for y in range(n):
            if x < left or y == 0 or x == n - 1 or y == n - 1:
                if dashed and (x + y) % 2 == 1:
                    px[x, y] = dash_gap
                else:
                    px[x, y] = L
    cut = {0: [], 1: [(0, 0)], 2: [(0, 0), (1, 0), (0, 1)]}[steps]
    inner = {0: [], 1: [(1, 1)], 2: [(1, 1)]}[steps]
    for fx in (0, 1):
        for fy in (0, 1):
            def m(p):
                return (n - 1 - p[0] if fx else p[0], n - 1 - p[1] if fy else p[1])
            for p in cut:
                px[m(p)] = (0, 0, 0, 0)
            for p in inner:
                if not (fx == 0 and left > 1):
                    px[m(p)] = L
    return im


# ── boxes/ ──
STEPS = {"": 1, "_round": 2, "_square": 0}
for name in BOXES:
    shape = next((x for x in ("_round", "_square") if name.endswith(x)), "")
    line, fill = name[: len(name) - len(shape)].split("_", 1)
    save(f"boxes/{name}", box(LINES[line], fill_color(fill), STEPS[shape]), [3, 3, 3, 3], [0, 0, 0, 0])

# ── rank/ ── (не се преоцветяват: цветът е на медала)
for mat, (light, dark) in RANKS.items():
    save(f"rank/plaque_{mat}", box(dark, mix(light, 0.45) + (255,), 1), [3, 3, 3, 3], [1, 1, 1, 1], recolor=False)
    save(f"rank/plaque_{mat}_hover", box(dark, mix(light, 0.65) + (255,), 1), [3, 3, 3, 3], [1, 1, 1, 1], recolor=False)
    save(f"rank/frame_{mat}", box(dark, light + (255,), 2), [3, 3, 3, 3], [1, 1, 1, 1], recolor=False)

# ── етикетите (сиви – оцветяват се) ──
BLACK, WHITE = (0, 0, 0), (255, 255, 255, 255)
GRAY45 = (140, 140, 140, 255)   # 45% цвят / 55% кремаво
GRAY30 = (178, 178, 178, 255)
save("tag", box(BLACK, (0, 0, 0, 70), 1, n=7), [2, 2, 2, 2], [1, 1, 1, 1], recolor=False)
save("tagblock", box(BLACK, GRAY45, 1, left=2), [3, 3, 3, 3], [2, 1, 1, 1], recolor=False)
save("tagblock_plain", box(BLACK, WHITE, 1, left=2), [3, 3, 3, 3], [2, 1, 1, 1], recolor=False)
save("tagblock_ghost", box(BLACK, GRAY30, 1, left=2, dashed=True, dash_gap=GRAY30), [3, 3, 3, 3], [2, 1, 1, 1], recolor=False)
for suf, f in (("", GRAY45), ("_plain", WHITE)):
    im = Image.new("RGBA", (4, 4), f)
    for y in range(4):
        im.putpixel((0, y), BLACK + (255,))
    save("tagrow" + suf, im, [1, 1, 1, 1], [1, 0, 0, 0], recolor=False)

# ── плъзгачът ──
save("scroll_track", box(T["ink"], T["paperdark"] + (255,), 1, n=5), [2, 2, 2, 2], [1, 1, 1, 1])
for suf, f, light, shade in (("", T["honey"], T["hover"], (222, 168, 64)),
                             ("_hover", T["hover"], (255, 240, 200), T["honey"]),
                             ("_down", (240, 170, 60), T["honey"], (200, 130, 40))):
    # Палецът запълва улея (3 пиксела): медено, светла ивица вляво, сянка вдясно и долу.
    im = Image.new("RGBA", (3, 8), f + (255,))
    for y in range(8):
        im.putpixel((0, y), light + (255,))
        im.putpixel((2, y), shade + (255,))
    for x in range(3):
        im.putpixel((x, 0), T["ink"] + (255,))
        im.putpixel((x, 6), shade + (255,))
        im.putpixel((x, 7), T["ink"] + (255,))
    save("scroll_thumb" + suf, im, [1, 1, 1, 2], [0, 0, 0, 0])

# ── menu.json: махат се старите записи на тези файлове и се добавят новите ──
path = os.path.join(OUT, "menu.json")
with open(path, encoding="utf-8") as fh:
    js = json.load(fh)
mine = lambda k: k.startswith(("boxes/", "rank/", "tag", "scroll_"))
js = {k: v for k, v in js.items() if not mine(k)}
js.update(defs)
with open(path, "w", encoding="utf-8") as fh:
    fh.write("{\n" + ",\n".join(f'  "{k}": {json.dumps(v)}' for k, v in js.items()) + "\n}\n")
print("Кутии:", len(defs))
