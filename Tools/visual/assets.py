"""The art of the Mushroom Cellar in the new art direction: sheets drawn by gpt-6.2-astra after the approved reference frame, then cut,
pressed to the palette of that frame, scaled to their size in the world and put into the project (Assets/Game/Art/Generated + Tools/art/sprites.csv).

  python Tools/visual/assets.py props            # draw the sheet, cut it, write the pictures and their table rows
  python Tools/visual/assets.py props --recut 2  # cut drawing number 2 again, no new request
  python Tools/visual/assets.py --list
Kinds of sheets: "grid" (things in cells on a transparent sheet), "strip" (one band repeating sideways, a texture of the stone),
"tile" (a texture repeating both ways), "panel" (a backdrop layer: panels of one layer share their left and right edges), "one" (one picture).
Raw drawings stay in Recordings/visual/gen/<sheet>/. Seams are solved by the model (seams.py), the code only measures them."""
import argparse
import glob
import json
import os
import re
import sys
import time

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai  # noqa: E402
import gen  # noqa: E402
import seams  # noqa: E402

OUT = os.path.join(ai.ROOT, 'Assets', 'Game', 'Art', 'Generated')
TABLE = os.path.join(ai.ROOT, 'Tools', 'art', 'sprites.csv')
REF = os.path.join(ai.REC, 'ref', 'cellar_ref.png')
STYLE_REFS = [REF] + ai.STYLE
HEAD = ('{style}\n\nImage 1 is the approved reference frame of the Mushroom Cellar: copy its finish exactly: the same thick even dark outline on '
        'play-field objects, the same flat fills with one flat shadow patch, the same fine print grain, the same colours, the same crooked playful shapes. '
        'Images 2, 3 and 4 are the style references of the game, style only. ')
SHEET = ('Draw a SPRITE SHEET on a fully transparent background: {n} separate objects in a grid of {cols} columns and {rows} rows, every object '
         'centred in its own cell with wide empty transparent gaps between objects; nothing touches the edge of its cell or another object; '
         'strict side view; no ground, no cast shadow, no frame, no labels, no text. In reading order:\n{items}\n{extra}\n{palette}')

# name, width in world units (or "h=…" for height), pivot (b bottom, t top, c centre; + also a padded copy), group, description
SHEETS = {
    'props': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_prop0', 'h=0.95', 'b', 'cellar', 'a plump burlap sack of flour tied at the top with a string, a patch sewn on'),
        ('cellar_prop1', 'h=1.0', 'b', 'cellar', 'a small round wooden barrel with two iron hoops, slightly lopsided'),
        ('cellar_prop2', 'h=1.4', 'b', 'cellar', 'two wooden crates stacked a little crooked, the top one smaller'),
        ('cellar_prop3', 'h=0.7', 'b', 'cellar', 'a wicker basket full of brown truffles and small mushrooms'),
        ('cellar_prop4', 'h=0.85', 'b', 'cellar', 'a dented copper pot with a wooden ladle sticking out'),
        ('cellar_prop5', 'h=0.75', 'b', 'cellar', 'a cluster of five small plain cellar mushrooms with dusty violet caps, not glowing'),
        ('cellar_prop6', 'h=0.6', 'b', 'cellar', 'a small stack of firewood logs'),
        ('cellar_prop7', 'h=0.9', 'b', 'cellar', 'a wooden bucket with a coil of rope leaning on it'),
    ], extra='Each object stands on an invisible flat floor line at its own bottom.'),
    'light': dict(kind='grid', cols=4, rows=3, items=[
        ('cellar_glow0', 'h=0.9', 'b', 'cellar', 'a cluster of three glowing honey-amber cellar mushrooms on a mossy stone, caps bright pale yellow with a light core, thick outline'),
        ('cellar_glow1', 'h=0.7', 'b', 'cellar', 'a cluster of five small glowing honey-amber mushrooms growing from a crack, bright caps, thick outline'),
        ('cellar_glow2', 'h=1.2', 'b', 'cellar', 'one tall glowing honey-amber mushroom with two small ones at its foot, thick outline'),
        ('cellar_lamp', 'h=1.3', 't', 'cellar', 'an iron lantern hanging from a short chain with a ring at the top, lit with a warm flame, thick outline; the chain ring is the top of the picture'),
        ('cellar_halo', 1.8, 'c', 'cellar_light', 'a flat round glow patch of pale honey colour, one flat tone, hard edge, no gradient'),
        ('cellar_light', 'h=5', 't', 'cellar_light', 'a flat vertical wedge of lantern light: a tall narrow triangle that widens downward, one flat pale honey tone, hard straight edges, no gradient, nothing else'),
        ('cellar_pool', 2.2, 'c', 'cellar_light', 'a flat wide low oval pool of pale honey light, one flat tone, hard edge, no gradient'),
        ('cellar_mote0', 0.12, 'c', 'cellar_light', 'a tiny round spore, flat pale honey dot, no outline'),
        ('cellar_mote1', 0.09, 'c', 'cellar_light', 'a tiny speck of dust, flat pale lavender dot, no outline'),
        ('cellar_mote2', 0.14, 'c', 'cellar_light', 'a tiny water drop, flat pale lavender, no outline'),
        ('cellar_web0', 1.6, 't', 'cellar_bg', 'a cobweb filling an upper left corner: thin pale lavender threads, flat, no outline, the corner is the top left of the picture'),
        ('cellar_web1', 1.2, 't', 'cellar_bg', 'a small torn cobweb for an upper left corner, thin pale lavender threads, flat, no outline'),
    ], extra='Draw the light shapes as solid flat shapes: the game makes them see-through.'),
    'boards': dict(kind='grid', cols=2, rows=4, items=[
        ('cellar_shelf_cap', 0.9, 't', 'cellar', 'the LEFT END of a thick wooden shelf board: the board end is rounded, a black iron bracket under it'),
        ('cellar_shelf_m0', 2.4, 't', 'cellar', 'a straight middle piece of the same thick wooden shelf board, wood grain, a black iron bracket under its left end'),
        ('cellar_shelf_m1', 2.0, 't', 'cellar', 'another middle piece of the same shelf board with a knot and a little olive moss dripping from its front edge, a black iron bracket under its left end'),
        ('cellar_shelf_m2', 2.8, 't', 'cellar', 'another middle piece of the same shelf board, slightly sagging in the middle, a black iron bracket under its left end'),
        ('cellar_shelf_cloth0', 2.4, 't', 'cellar', 'a middle piece of the same shelf board with a red-and-white checkered cloth draped over its front edge, a black iron bracket under its left end'),
        ('cellar_plank_cap', 0.8, 't', 'cellar', 'the LEFT END of a thinner hanging wooden plank: a thick rope knot tied around the end, a round iron bolt'),
        ('cellar_plank_m0', 2.2, 't', 'cellar', 'a straight middle piece of the same hanging plank, wood grain, an iron bolt at its left end'),
        ('cellar_plank_m1', 1.8, 't', 'cellar', 'another middle piece of the same hanging plank with olive moss dripping from its underside, an iron bolt at its left end'),
    ], extra=('All shelf pieces are the SAME board thickness and all plank pieces the same thickness, so they can be joined end to end. The top edge '
              'of every board is perfectly straight and horizontal and is the very top of the object: nothing sticks up above it (the cloth hangs over the '
              'FRONT edge only). The boards are warm ochre wood, thick outline.')),
    'places': dict(kind='grid', cols=4, rows=3, items=[
        ('cellar_gate', 'h=3', 'c', 'cellar', 'a tall narrow portcullis of dark iron bars shaped like big forks in a wooden frame'),
        ('cellar_exit_arch', 2.6, 'b+', 'cellar', 'a crooked mossy stone archway doorway, pitch dark passage inside with a few stairs going on, a flat pale rim light on its stones'),
        ('cellar_lantern_way', 'h=1.15', 'c', 'cellar', 'a brightly lit brass wall lantern with a warm yellow flame hanging from a small hook'),
        ('cellar_campfire_logs', 1.5, 'b+', 'cellar', 'a ring of round grey stones with charred crossed logs, no flames'),
        ('cellar_camp_pot', 2.3, 'b', 'cellar', 'a tall camp tripod of three sticks with a big dented copper pot hanging from it'),
        ('cellar_crate', 1.1, 'b', 'cellar', 'a simple wooden crate turned upside down used as a stand'),
        ('cellar_cracked_wall', 2, 'b', 'cellar', 'a rectangle of the cellar stone wall in big rounded violet-grey blocks with one huge dark crack across them and a few loose stones, edge to edge, thick outline'),
        ('cellar_cracked_floor', 3, 'b', 'cellar', 'a wide rectangle of the cellar stone floor in big rounded violet-grey blocks broken by big dark cracks, loose stones, edge to edge, thick outline'),
        ('cellar_puddle_jam', 2.6, 'b', 'cellar', 'a flat wide very low puddle of deep plum-brown jam seen from the side, glossy, a drip or two'),
        ('cellar_spikes', 1, 'b', 'cellar', 'three rusty roasting forks and a skewer sticking straight up, dull grey iron'),
        ('cellar_lift', 2.0, 'b+', 'cellar', 'a wooden dumbwaiter kitchen lift in a crooked stone frame, ropes and a pulley on top, an open little cabin'),
        ('cellar_ladder', 3, 'c', 'cellar', 'a SEGMENT of a wide wooden ladder seen from the front: two side rails and exactly four rungs, empty gaps between rungs, the rails run off the top and bottom edges of the picture'),
    ], extra='Thick even outline on every object.'),
    'jars': dict(kind='grid', cols=3, rows=1, items=[
        ('jam_jar0', 0.7, 'b', 'cellar', 'a glass jar of dark plum jam with a cloth lid tied by a string, glossy'),
        ('jam_jar1', 0.7, 'b', 'cellar', 'a glass jar of orange apricot jam with a cloth lid tied by a string, glossy'),
        ('jam_jar2', 0.65, 'b', 'cellar', 'a small squat glass jar of deep red cherry jam with a checkered cloth lid, glossy'),
    ], extra='Thick even outline, appetising, like the jars in image 1.'),
    'wall': dict(kind='grid', cols=4, rows=3, items=[
        ('cellar_bg_rack1', 4.6, 'b', 'cellar_bg', 'a big pantry rack with rows of jars of different sizes'),
        ('cellar_bg_rack2', 3.4, 'b', 'cellar_bg', 'a low crooked pantry rack with barrels and jars'),
        ('cellar_bg_barrels', 3.4, 'b', 'cellar_bg', 'a pile of old barrels and sacks'),
        ('cellar_bg_arch', 'h=5.2', 'b', 'cellar_bg', 'a lopsided bricked-up archway niche with small mushrooms at its foot'),
        ('cellar_bg_mushroom1', 'h=6', 'b', 'cellar_bg', 'a giant cellar mushroom with a wide spotted cap and a thick stem'),
        ('cellar_bg_mushroom2', 'h=4', 'b', 'cellar_bg', 'a cluster of three tall thin mushrooms'),
        ('cellar_bg_sacks', 3.0, 'b', 'cellar_bg', 'a heap of sacks with a broom leaning on them'),
        ('cellar_bg_cupboard', 'h=3.6', 'b', 'cellar_bg', 'a tall crooked kitchen cupboard with plates and a ladle'),
        ('cellar_hang_roots', 2.4, 't', 'cellar_bg', 'roots and moss hanging down from a ceiling'),
        ('cellar_hang_garlic', 2.0, 't', 'cellar_bg', 'strings of dried mushrooms and garlic hanging from a ceiling beam'),
        ('cellar_hang_bunting', 4.0, 't', 'cellar_bg', 'a string of little triangular bunting flags sagging between two hooks'),
        ('cellar_hang_ladles', 2.0, 't', 'cellar_bg', 'ladles, a sieve and a small pan hanging from hooks on a short rail'),
    ], extra=('These are BACK WALL silhouettes: NO OUTLINE at all, flat fills in deep violet tones only (#3d3459 body with #554a77 details and '
              'a little #2a2340), simplified to silhouettes like the darkest background layer of image 1.')),
    'front': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_fg_low0', 'h=3', 'b', 'cellar_fg', 'a clump of giant mushroom stems and caps rising up'),
        ('cellar_fg_low1', 'h=2.4', 'b', 'cellar_fg', 'a tangle of thick roots and a broken jar rising up'),
        ('cellar_fg_low2', 'h=2.8', 'b', 'cellar_fg', 'two crooked mushrooms and a fern'),
        ('cellar_fg_low3', 'h=2.0', 'b', 'cellar_fg', 'a lumpy rock with small mushrooms on top'),
        ('cellar_fg_high0', 'h=3', 't', 'cellar_fg', 'thick roots hanging down, with a few curls'),
        ('cellar_fg_high1', 'h=3.4', 't', 'cellar_fg', 'a heavy iron chain hanging down with a hook at its end'),
        ('cellar_fg_high2', 'h=2.6', 't', 'cellar_fg', 'a curtain of hanging roots and moss'),
        ('cellar_fg_high3', 'h=2.2', 't', 'cellar_fg', 'a hanging cluster of vines with small leaves'),
    ], extra=('These are FOREGROUND silhouettes like the dark shapes framing the corners of image 1: one flat almost-black violet #1d1729, '
              'a second flat tone #2a2340 for a few inner shapes, NO outline, no light. Rising ones are cut flat at the bottom; hanging ones are cut flat at the top.')),
    # textures of the stone: 200 px per unit
    'stone_top': dict(kind='strip', size='3840x2160', name='cellar_top', units=10.24, height=1.1, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width: the TOP EDGE of the cellar '
        'stone floor as in image 1: a row of big rounded capstones with a thick dark outline, one flat pale lavender rim light along their top, '
        'flat olive moss dripping over the edge here and there, the stones a little crooked. Above the stones is empty transparency. Below the row the '
        'band ends in a second row of smaller stones, fading to nothing but still flat. The left and right ends join seamlessly.')),
    'stone_under': dict(kind='strip', size='3840x2160', name='cellar_under', units=10.24, height=0.9, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width: the UNDERSIDE of the '
        'cellar stone vault as in image 1, seen from the side: a row of rounded stones whose BOTTOM edge has a thick dark outline facing down into the '
        'room, a few small roots and moss hanging down, a darker flat shadow on their lower part. Below the stones is empty transparency. The band is '
        'stones only at the top. The left and right ends join seamlessly.')),
    'stone_side': dict(kind='strip', size='3840x2160', name='cellar_side', units=10.24, height=0.75, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width: the EDGE of a cellar stone '
        'wall turned on its side: a row of rounded stones laid end to end whose TOP edge has a thick dark outline and one flat pale lavender rim, no moss. '
        'Above the stones is empty transparency. The left and right ends join seamlessly.')),
    'rope': dict(kind='vstrip', size='2160x3840', name='cellar_rope', width=0.16, prompt=(
        'Draw ONE vertical twisted hemp rope running from the very top edge to the very bottom edge of the picture, in the middle, on a transparent '
        'background, thick dark outline on both sides, warm ochre, it repeats seamlessly top to bottom.')),
    'stone_fill': dict(kind='tile', size='2048x2048', name='cellar_fill', units=10.24, axes='xy', prompt=(
        'Draw a square TEXTURE that repeats seamlessly in both directions: the deep inside of the cellar stone mass, behind the play: big rounded '
        'stone blocks in flat dark violet #3d3459 and #2a2340 with a few slightly lighter blocks #554a77, thin dark joints, no outline, very low '
        'contrast, fine print grain. Calm and simple so that the play field in front stays the most contrasting. The left edge continues into the right '
        'edge and the top into the bottom.')),
    'stone_corners': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_corner_t', 1.4, 'c', 'cellar', 'the TOP LEFT outer corner of the cellar stone floor: one big rounded capstone that turns the corner, thick dark outline on its top and left sides, flat pale lavender rim light on top, a drip of olive moss'),
        ('cellar_corner_b', 1.2, 'c', 'cellar', 'the BOTTOM LEFT outer corner of the cellar stone vault: one big rounded stone that turns the corner, thick dark outline on its bottom and left sides, a flat darker shadow underneath'),
    ], extra='Each corner stone is drawn so that the corner point of the stone mass is a quarter of the picture in from its two outlined sides.'),
}

PANEL = ('Draw a BACKDROP LAYER for a side-scrolling game, 16:9, that repeats seamlessly left to right: its left edge continues exactly into its '
         'right edge. {what} No outline anywhere, flat tonal fills only, fine print grain, simplified silhouettes. {palette}')
PANELS = {
    'cellar_back0': dict(n=2, transparent=False, what=('The FARTHEST layer of the cellar: light dusty lavender (#a59bbd with shapes in #8c80a8), almost one tone: '
                         'soft silhouettes of huge lopsided vaulted brick arches and of giant mushrooms in the distance, a flat pale haze over their feet. Fills the whole picture.')),
    'cellar_back1': dict(n=2, transparent=True, what=('Only HAZE: two or three flat wavy translucent bands of pale lavender haze (#a59bbd) across the picture at different heights, '
                         'mostly in its lower half, on a transparent background. Nothing else.')),
    'cellar_back2': dict(n=3, transparent=True, what=('A MIDDLE layer of the cellar on a transparent background: silhouettes in #6e6390 and #554a77 of enormous crooked pantry shelving with rows of jars, '
                         'stacked barrels and curtains of hanging roots, rising from the bottom edge to about two thirds of the height; transparent above.')),
    'cellar_back3': dict(n=2, transparent=True, what=('Only HAZE: one or two flat wavy translucent bands of lavender haze (#8c80a8) low in the picture, on a transparent background. Nothing else.')),
    'cellar_back4': dict(n=3, transparent=True, what=('The NEAREST background layer of the cellar on a transparent background: dark silhouettes in #3d3459 with details in #554a77 of giant mushrooms, '
                         'thick roots, a jam rack and sacks, rising from the bottom edge to about half of the height; transparent above.')),
}


# ---------------------------------------------------------------- palette

def palette():
    """The colours of the approved reference frame: 40 most used after merging near ones (computed once)."""
    p = os.path.join(ai.REC, 'ref', 'palette.json')
    if os.path.exists(p): return np.array(json.load(open(p)), float)
    im = Image.open(REF).convert('RGB').resize((960, 540))
    q = im.quantize(40, method=Image.Quantize.MEDIANCUT)
    cols = np.array(q.getpalette()[:120], float).reshape(-1, 3)
    json.dump(cols.astype(int).tolist(), open(p, 'w'))
    return cols


def press(im, limit=26.0):
    """Flat fills go to the nearest colour of the palette; outlines' smoothing, glints and anything far from it stay as drawn."""
    a = np.array(im.convert('RGBA')).astype(float)
    pal = palette()
    rgb = a[..., :3].reshape(-1, 3)
    d = ((rgb[:, None, :] - pal[None, :, :]) ** 2).sum(2)
    k = d.argmin(1); near = np.sqrt(d[np.arange(len(k)), k]) < limit
    solid = a[..., 3].reshape(-1) > 250
    sel = near & solid
    rgb[sel] = pal[k[sel]]
    a[..., :3] = rgb.reshape(a.shape[:2] + (3,))
    return Image.fromarray(a.clip(0, 255).astype(np.uint8))


# ---------------------------------------------------------------- the table

def rows():
    return [l.rstrip('\n') for l in open(TABLE, encoding='utf-8')]


def set_row(name, group, w, h, pivot, text):
    """Several sheets may be cut at once: the table is changed under a lock file."""
    lock = TABLE + '.lock'
    for _ in range(600):
        try: fd = os.open(lock, os.O_CREAT | os.O_EXCL); break
        except FileExistsError: time.sleep(0.05)
    else: fd = None
    try:
        lines = rows(); row = f'{name};{group};{w:.3g};{h:.3g};200;{pivot};;{text}'
        for i, l in enumerate(lines):
            if l.split(';', 1)[0] == name: lines[i] = row; break
        else: lines.append(row)
        open(TABLE, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    finally:
        if fd is not None: os.close(fd); os.remove(lock)


def size_of(spec, im):
    """World width and height of a cut picture from "w" or "h=…"."""
    ar = im.height / im.width
    if isinstance(spec, str) and spec.startswith('h='): h = float(spec[2:]); return h / ar, h
    return float(spec), float(spec) * ar


def save_sprite(name, im, spec, pivot, group, text):
    w, h = size_of(spec, im)
    px = min(4096, int(round(w * 200)))
    if im.width > px: im = im.resize((px, max(1, int(round(px * im.height / im.width)))), Image.LANCZOS)
    im.save(os.path.join(OUT, name + '.png'))
    set_row(name, group, w, h, pivot, text)
    return w, h


# ---------------------------------------------------------------- kinds

def draw_raw(sheet, prompt, size, transparent, refs, n=1):
    d = os.path.join(ai.REC, 'gen', sheet); os.makedirs(d, exist_ok=True)
    open(os.path.join(d, 'prompt.txt'), 'w', encoding='utf-8').write(prompt)
    first = len(glob.glob(os.path.join(d, '[0-9]*.png'))) + 1
    out = []
    for k in range(first, first + n):
        im = ai.draw(prompt, size, transparent, refs); p = os.path.join(d, f'{k}.png'); im.save(p); out.append(p)
    return out


def raw(sheet, recut):
    d = os.path.join(ai.REC, 'gen', sheet)
    return os.path.join(d, f'{recut}.png') if recut else None


def grid(sheet, s, recut=None):
    items = s['items']
    text = '\n'.join(f'{i + 1}. {t}' for i, (_, _, _, _, t) in enumerate(items))
    prompt = gen.job_text(HEAD + SHEET.format(n=len(items), cols=s['cols'], rows=s['rows'], items=text, extra=s.get('extra', ''), palette='{palette}'))
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s.get('size', '3840x2160'), True, STYLE_REFS)[0]
    im = ai.make.clean(Image.open(p).convert('RGBA'))
    cut = ai.make.cut(im, [n for n, *_ in items], s['cols'], s['rows'])
    bad = {k: v for k, v in cut.items() if isinstance(v, str)}
    for name, spec, pivot, group, t in items:
        if name in bad: print(f'  {name}: {bad[name]}'); continue
        pic = cut[name] if group.endswith('_fg') or group.endswith('_light') else press(cut[name])
        w, h = save_sprite(name, pic, spec, pivot, group, t)
        print(f'  {name}: {w:.2f} x {h:.2f}')
    return bad


def strip(sheet, s, recut=None):
    prompt = gen.job_text(HEAD + s['prompt'] + ' {palette}')
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s['size'], True, STYLE_REFS)[0]
    im = ai.make.clean(Image.open(p).convert('RGBA'), soft=True)
    a = np.array(im)[..., 3] > 24
    ys = np.where(a.mean(1) > 0.02)[0]
    im = im.crop((0, ys[0], im.width, ys[-1] + 1))          # the band only, full width
    fixed, r = seams.fix(im, s['axes'], 'a horizontal band of cellar stone edge', True)
    print(f'  {s["name"]} seams {r}')
    W = int(s['units'] * 200); H = int(round(W * fixed.height / fixed.width))
    press(fixed).resize((W, H), Image.LANCZOS).save(os.path.join(OUT, s['name'] + '.png'))
    set_row(s['name'], 'tex', s['units'], H / 200, 'c', s['prompt'][:120])
    return r


def vstrip(sheet, s, recut=None):
    prompt = gen.job_text(HEAD + s['prompt'] + ' {palette}')
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s['size'], True, STYLE_REFS)[0]
    im = ai.make.clean(Image.open(p).convert('RGBA'))
    xs = np.where((np.array(im)[..., 3] > 24).mean(0) > 0.3)[0]
    im = im.crop((xs[0] - 2, 0, xs[-1] + 3, im.height))
    fixed, r = seams.fix(im, 'y', 'a vertical rope that repeats top to bottom', True)
    print(f'  {s["name"]} seams {r}')
    w = s['width']; px = int(w * 400); h = w * fixed.height / fixed.width
    fixed.resize((px, int(px * fixed.height / fixed.width)), Image.LANCZOS).save(os.path.join(OUT, s['name'] + '.png'))
    set_row(s['name'], 'cellar', w, h, 'c', s['prompt'][:120])
    return r


def tile(sheet, s, recut=None):
    prompt = gen.job_text(HEAD + s['prompt'] + ' {palette}')
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s['size'], False, STYLE_REFS)[0]
    im = Image.open(p).convert('RGBA')
    fixed, r = seams.fix(im, s['axes'], 'a repeating texture of deep cellar stone', False)
    print(f'  {s["name"]} seams {r}')
    W = int(s['units'] * 200)
    press(fixed).resize((W, W), Image.LANCZOS).save(os.path.join(OUT, s['name'] + '.png'))
    set_row(s['name'], 'tex', s['units'], s['units'], 'c', s['prompt'][:120])
    return r


def panels(name, s, recut=None):
    """The first panel is made to repeat with itself; every next one keeps its two outer edge strips and the model fills the middle."""
    d = os.path.join(ai.REC, 'gen', name); os.makedirs(d, exist_ok=True)
    prompt = gen.job_text(HEAD + PANEL.format(what=s['what'], palette='{palette}'))
    first = os.path.join(d, 'p0.png')
    if not os.path.exists(first):
        im = ai.draw(prompt, '3840x2160', s['transparent'], STYLE_REFS); im.save(os.path.join(d, 'raw0.png'))
        im, r = seams.fix(im, 'x', 'a backdrop layer of a cellar', s['transparent']); im.save(first); print(f'  {name} p0 seams {r}')
    base = Image.open(first).convert('RGBA'); W, H = base.size; e = int(W * 0.14)
    out = [base]
    for k in range(1, s['n']):
        p = os.path.join(d, f'p{k}.png')
        if not os.path.exists(p):
            canvas = Image.new('RGBA', (W, H), (0, 0, 0, 0)); canvas.paste(base.crop((0, 0, e, H)), (0, 0)); canvas.paste(base.crop((W - e, 0, W, H)), (W - e, 0))
            mask = np.full((H, W, 4), 255, np.uint8); mask[:, e:W - e, 3] = 0
            cp = os.path.join(d, f'canvas{k}.png'); canvas.save(cp)
            var = ('Image 1 shows only the two outer edges of this backdrop layer. Fill the empty middle with a DIFFERENT arrangement of the same kind of '
                   'shapes, continuing smoothly from both edges, so that it is another panel of the same layer. Keep the edges as they are. ' + prompt)
            new = ai.draw(var, f'{W}x{H}', s['transparent'], [cp] + STYLE_REFS, mask=Image.fromarray(mask)).resize((W, H), Image.LANCZOS)
            comp = np.where(mask[..., 3:] > 0, np.array(canvas), np.array(new)); Image.fromarray(comp).save(p)
            print(f'  {name} p{k} inner joints', [round(seams.line(Image.open(p), 1, x), 2) for x in (e, W - e)])
        out.append(Image.open(p).convert('RGBA'))
    for k, im in enumerate(out):
        nm = f'{name}_{k}'
        pic = im if s['transparent'] else im.convert('RGB').convert('RGBA')
        pic.resize((W // 2, H // 2), Image.LANCZOS).save(os.path.join(OUT, nm + '.png'))      # the far layers need less than 2x: 1920 px per 1.25 screen heights
        set_row(nm, 'cellar_back', 32.0, 18.0, 'b', s['what'][:120])
    print(f'  {name}: {len(out)} panels, wrap {seams.check(out[0], "x")}')


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    ap = argparse.ArgumentParser(); ap.add_argument('sheets', nargs='*'); ap.add_argument('--recut', type=int); ap.add_argument('--list', action='store_true')
    a = ap.parse_args()
    if a.list: print(' '.join(list(SHEETS) + list(PANELS))); return
    for sh in a.sheets:
        print(sh, flush=True)
        if sh in PANELS: panels(sh, PANELS[sh], a.recut); continue
        s = SHEETS[sh]
        {'grid': grid, 'strip': strip, 'tile': tile, 'vstrip': vstrip}[s['kind']](sh, s, a.recut)


if __name__ == '__main__':
    main()
