"""Mock game frames for the judge, built only from the drawn pictures and approved animation frames."""
import os

import numpy as np
from PIL import Image, ImageDraw

from common import CONF, ROOT, final_path, rows

READY = os.path.join(ROOT, 'Assets', 'Game', 'Art', 'GameReady')
DANGER = (248, 27, 186, 255)
W, H = 1920, 1080


def small(im, side=1280):
    im = im.copy()
    im.thumbnail((side, side))
    return im


def actor(path, cell, feet, px):
    """First frame of an approved sheet; every sheet is drawn at Tim = 360 px."""
    im = Image.open(os.path.join(READY, path)).convert('RGBA').crop((0, 0, cell, feet))
    im = im.crop(im.getbbox())
    return im.resize((round(im.width * px / 360), round(im.height * px / 360)), Image.LANCZOS)


class Frame:
    def __init__(self, unit, new, fill=(40, 28, 42, 255)):
        self.unit, self.new, self.table = unit, new, rows()
        self.im = Image.new('RGBA', (W, H), fill)

    def get(self, name):
        """The picture being judged, or the passed one, or None."""
        if name in self.new:
            return self.new[name]
        return Image.open(final_path(name)).convert('RGBA') if os.path.exists(final_path(name)) else None

    def scaled(self, name, w=None, h=None):
        im = self.get(name)
        if im is None:
            return None
        w = w or self.table[name]['w'] * self.unit
        return im.convert('RGBa').resize((max(1, round(w)), max(1, round(h or w * im.height / im.width))), Image.LANCZOS).convert('RGBA')

    def paste(self, im, x, y, pivot='b'):
        if im is None:
            return 0
        top = y - im.height if pivot == 'b' else y if pivot == 't' else y - im.height / 2
        self.im.alpha_composite(im, (max(0, round(x - im.width / 2)), max(0, round(top)))) if im.width <= W else None
        return im.width

    def tile(self, name, box, fallback=None, size=None):
        """Repeats a texture over a box (x0, y0, x1, y1) in pixels."""
        im = self.scaled(name, *(size or ()))
        x0, y0, x1, y1 = map(round, box)
        if im is None:
            if fallback:
                ImageDraw.Draw(self.im).rectangle((x0, y0, x1, y1), fill=fallback)
            return
        area = Image.new('RGBA', (x1 - x0, y1 - y0))
        for y in range(0, area.height, im.height):
            for x in range(0, area.width, im.width):
                area.paste(im, (x, y))
        self.im.alpha_composite(area, (x0, y0))

    def ground(self, biome, x0, x1, y, depth):
        u = self.unit
        self.tile(biome + '_fill', (x0, y, x1, min(H, y + depth)), {'cellar': (95, 85, 64, 255), 'bakery': (134, 78, 54, 255), 'mine': (63, 90, 104, 255), 'pantry': (91, 90, 124, 255)}.get(biome, (94, 54, 70, 255)))
        if y + depth < H and biome != 'tavern':
            self.tile(biome + '_under', (x0, y + depth - 0.5 * u, x1, y + depth + 0.14 * u), size=(5.12 * u, 0.64 * u))
        self.tile(biome + '_top', (x0, y - 0.07 * u, x1, y + 0.57 * u), size=(5.12 * u, 0.64 * u))

    def sliced(self, name, cx, y, units):
        """A shelf: its ends keep their size, the middle stretches."""
        im = self.scaled(name)
        if im is None:
            return
        e, w = round(0.6 * self.unit), round(units * self.unit)
        out = Image.new('RGBA', (w, im.height))
        out.paste(im.crop((0, 0, e, im.height)), (0, 0))
        out.paste(im.crop((e, 0, im.width - e, im.height)).resize((w - 2 * e, im.height)), (e, 0))
        out.paste(im.crop((im.width - e, 0, im.width, im.height)), (w - e, 0))
        self.paste(out, cx, y, 't')

    def actors(self, y):
        u = self.unit
        self.paste(actor('tim/pan/tim_run_sheet__approved.png', 512, 500, 1.8 * u), 2.2 * u, y)
        if self.unit < 90:
            self.paste(actor('enemies/spore-toad/spore-toad_idle_sheet__approved.png', 608, 578, 1.8 * u), 4.6 * u, y)
            self.paste(actor('enemies/truffle-slime/truffle-slime_hop_sheet__approved.png', 624, 600, 1.8 * u), 6.6 * u, y)

    def danger(self, x0, x1, y):
        ImageDraw.Draw(self.im).rectangle((x0, y - 4, x1, y + 3), fill=DANGER)


def biome(name, new):
    f = Frame(74, new)
    u, floor, ledge = f.unit, 860, 430
    f.tile(name + '_far', (0, 0, W, H))
    backs = [n for n, r in f.table.items() if r['group'] == name + '_bg' and f.get(n) is not None]
    backs.sort(key=lambda n: n not in new)                  # the judged ones first, the rest fills what is left
    x = 0.4 * u
    for n in [n for n in backs if f.table[n]['pivot'] == 'b']:
        w = f.table[n]['w'] * u
        if x + w < W:
            f.paste(f.scaled(n), x + w / 2, floor + 4)
            x += w + 0.5 * u
    for i, n in enumerate([n for n in backs if f.table[n]['pivot'] == 't']):
        f.paste(f.scaled(n), (9 + 6 * i) * u, 0, 't')
    things = [n for n in new if f.table[n]['group'] in (name, 'common', 'gadget') and not f.table[n]['border'] and n not in (name + '_rope', name + '_post')]
    two = sum(f.table[n]['w'] + 0.4 for n in things) > 16
    f.ground(name, 0, W, floor, H)
    if two:
        f.ground(name, 0, W * 0.62, ledge, 1.5 * u)
    else:
        for x in (1.5, 5.5):
            f.tile(name + '_post', ((x - 0.18) * u, ledge, (x + 0.18) * u, floor), (112, 62, 67, 255))
        for x in (19.2, 23.2):
            f.tile(name + '_rope', ((x - 0.08) * u, 0, (x + 0.08) * u, ledge), (210, 153, 88, 255))
        f.sliced(name + '_shelf', 3.5 * u, ledge, 5)
        f.sliced('conveyor' if 'conveyor' in new else name + '_plank', 21.2 * u, ledge, 5)
    f.danger(W * 0.3, W * 0.45, floor)
    f.actors(floor)
    x, y = 8 * u, floor
    for n in things:
        r = f.table[n]
        if x + r['w'] * u > W:
            x, y = 0.4 * u, ledge
        x += f.paste(f.scaled(n), x + r['w'] * u / 2, y if r['pivot'] == 'b' else y - 1.2 * u - (r['h'] * u / 2 if r['h'] > 2 else 0), r['pivot'] if r['pivot'] == 'b' else 'c') + 0.4 * u
    if 'hud_boss' in new:
        f.paste(f.scaled('hud_boss', 700), W / 2, 1010, 'c')
    return f.im


def cellar(new):
    return biome('cellar', new)


def bakery(new):
    return biome('bakery', new)


def mine(new):
    return biome('mine', new)


def pantry(new):
    return biome('pantry', new)


def tavern(new):
    f = Frame(100, new, (51, 29, 47, 255))
    u, floor = f.unit, 900
    room = f.scaled('tavern_room')
    if room is not None:
        f.im.alpha_composite(room.crop((0, max(0, room.height - floor), W, room.height)), (0, max(0, floor - room.height)))
    f.ground('tavern', 0, W, floor, H)
    if f.get('tavern_shelf') is not None:
        for x in (13.2, 17.8):
            f.tile('tavern_post', ((x - 0.2) * u, 380, (x + 0.2) * u, floor), (112, 62, 67, 255))
        f.sliced('tavern_shelf', 15.5 * u, 380, 6)
    f.actors(floor)
    x = 4 * u
    for n in [n for n in new if f.table[n]['group'] == 'tavern' and not f.table[n]['border'] and n != 'tavern_post']:
        w = f.table[n]['w'] * u
        f.paste(f.scaled(n), x + w / 2, floor)
        x += w + 0.6 * u
    return f.im


def tint(im, rgb):
    a = np.array(im).astype(np.float32)
    a[..., :3] *= np.array(rgb, np.float32) / 255
    return Image.fromarray(a.astype(np.uint8))


CUISINES = [('cuisine_spicy', (209, 64, 51)), ('cuisine_sea', (33, 143, 140)), ('cuisine_sweet', (237, 173, 41)), ('cuisine_ferment', (115, 158, 64)), ('cuisine_ice', (219, 237, 247))]


def campfire(new):
    """The dish cards and buttons, laid out as Screens.cs does it at 1920x1080."""
    f = Frame(100, new)
    base = cellar({})
    f.im = Image.blend(base, Image.new('RGBA', base.size, (30, 18, 32, 255)), 0.6)
    dishes = [n for n in new if f.table[n]['group'] == 'dish'] or [n for n, r in f.table.items() if r['group'] == 'dish' and f.get(n) is not None]
    cards = max(3, min(5, len(dishes)))
    w = 400 if cards == 3 else 330
    for i in range(cards):
        cx, cy = W / 2 + (i - (cards - 1) / 2) * (w + 24), 400
        name, rgb = CUISINES[i]
        card = f.scaled('ui_card', w, w * 1.5)
        if card is not None:
            f.paste(tint(card, rgb), cx, cy, 'c')
        paper = f.scaled('ui_paper', w - 44, w * 1.5 - 56)
        if paper is not None:
            f.paste(paper, cx, cy + 6, 'c')
        else:
            ImageDraw.Draw(f.im).rounded_rectangle((cx - w / 2 + 22, cy - w * 0.7, cx + w / 2 - 22, cy + w * 0.7), 20, fill=(250, 226, 186, 255))
        if i == 1:
            f.paste(f.scaled('ui_shine', w * 0.86), cx, cy - w * 0.25, 'c')
        if i < len(dishes):
            f.paste(f.scaled(dishes[i], w * 0.66), cx, cy - w * 0.25, 'c')
        badge = f.scaled('ui_badge', w * 0.36)
        if badge is not None:
            f.paste(tint(badge, rgb), cx, cy - w * 0.75 + 10, 'c')
        f.paste(f.scaled(name, w * 0.17), cx, cy - w * 0.75 + 10, 'c')
        f.paste(f.scaled('sprig', 44), cx + w / 2 - 46, cy - w * 0.75 + 60, 'c')
    icons = [n for n in new if f.table[n]['group'] == 'ui' and (n.startswith('icon_') or n == 'basket')] or ['icon_rest', 'icon_second', 'icon_cards']
    for i, n in enumerate(icons):
        x = W / 2 + (i - (len(icons) - 1) / 2) * 150
        f.paste(f.scaled('ui_round', 130), x, 860, 'c')
        f.paste(f.scaled(n, 84), x, 860, 'c')
    row = f.scaled('ui_row', 700, 70)
    if row is not None:
        f.paste(tint(row, (184, 115, 77)), 380, 1010, 'c')
    f.paste(f.scaled('ui_bubble', 400), 1650, 940, 'c')
    f.paste(f.scaled('ui_map_room', 100), 900, 1010, 'c')
    return f.im


def shot(layer, new):
    return {'mine': mine, 'mine_wall': mine, 'mine_tex': mine, 'pantry': pantry, 'pantry_wall': pantry, 'pantry_tex': pantry, 'bakery': bakery, 'bakery_wall': bakery, 'bakery_tex': bakery, 'hud': bakery, 'game': cellar, 'wall': cellar, 'tex': cellar, 'tavern': tavern, 'tavern_wall': tavern, 'ui': campfire, 'dish': campfire}.get(layer, lambda _: None)(new)


def contact(items, side=420, cols=4):
    """Named pictures on a neutral backing, each fitted into its own box."""
    cols = min(cols, len(items))
    if len(items) == 1:
        side = 1100
    sheet = Image.new('RGBA', (cols * (side + 20) + 20, -(-len(items) // cols) * (side + 50) + 20), (120, 112, 116, 255))
    d = ImageDraw.Draw(sheet)
    for i, (name, im) in enumerate(items):
        x, y = 20 + i % cols * (side + 20), 10 + i // cols * (side + 50)
        d.text((x, y), name, fill=(255, 255, 255, 255), font_size=24 if side > 300 else 15)
        k = min(side / im.width, side / im.height)
        t = im.convert('RGBa').resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS).convert('RGBA')
        sheet.alpha_composite(t, (x + (side - t.width) // 2, y + 32 + (side - t.height) // 2))
    return sheet.convert('RGB')


def tiled(items):
    """Every repeating picture three times along its repeating directions."""
    parts = []
    for _, im, mode in items:
        nx, ny = 3 if 'x' in mode else 1, 3 if 'y' in mode else 1
        t = Image.new('RGBA', (im.width * nx, im.height * ny), (40, 28, 42, 255))
        for y in range(ny):
            for x in range(nx):
                t.alpha_composite(im, (x * im.width, y * im.height))
        t.thumbnail((1800, 1400))
        parts.append(t)
    out = Image.new('RGBA', (max(p.width for p in parts), sum(p.height + 30 for p in parts)), (120, 112, 116, 255))
    y = 0
    for p in parts:
        out.paste(p, (0, y))
        y += p.height + 30
    return out.convert('RGB')


def overview(path):
    """Contact sheet of everything of this stage that passed."""
    names = list(rows())
    names = names[names.index(CONF['stage']['from']):]
    items = [(n, Image.open(final_path(n)).convert('RGBA')) for n in names if os.path.exists(final_path(n))]
    if items:
        contact(items, side=230, cols=12).save(path, optimize=True)
        print(f'{len(items)} of {len(names)} passed, {path}')
