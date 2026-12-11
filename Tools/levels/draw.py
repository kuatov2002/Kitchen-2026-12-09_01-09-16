"""The map of one level for a reviewer: rooms, the main way, branches, beasts, rewards. python Tools/levels/draw.py map.json out.png"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(__file__))
from level import Level, REWARDS  # noqa: E402

S = 11
STONE, AIR, MAIN, SIDE, INK = (74, 66, 78), (28, 25, 33), (255, 224, 120), (110, 210, 235), (235, 232, 240)
ROOM = {'Combat': (44, 36, 46), 'Climb': (36, 42, 56), 'Arena': (70, 34, 38), 'Campfire': (66, 48, 24), 'Shop': (34, 54, 44), 'Event': (34, 54, 44), 'Start': (40, 56, 40), 'Exit': (40, 56, 40), 'Intro': (44, 44, 60)}
CELL = {'~': (48, 110, 150), '{': (48, 110, 150), '}': (48, 110, 150), ';': (70, 92, 40), '^': (235, 235, 235), '*': (150, 200, 230), '_': (150, 200, 230), '>': (205, 140, 60), '<': (205, 140, 60), '%': (150, 92, 70), '"': (90, 170, 80), '+': (190, 110, 60)}
PRIZE = {'Chest': ('T', (255, 190, 40)), 'GadgetStand': ('U', (255, 150, 70)), 'Merchant': ('$', (120, 230, 140)), 'VipNote': ('!', (240, 240, 160)), 'Campfire': ('C', (255, 120, 40)), 'WayOut': ('EXIT', (120, 255, 120)), 'Morsel': ('p', (230, 200, 150))}
TRAP = {'Oven': 'oven', 'Boiler': 'boiler', 'Icicle': 'v', 'MineCart': 'cart', 'Bud': 'bud', 'Tray': 'tray', 'Dew': 'dew', 'CrackedWall': 'cracked wall'}


def font(n):
    for f in ('arialbd.ttf', 'arial.ttf'):
        try: return ImageFont.truetype(f, n)
        except OSError: pass
    return ImageFont.load_default()


def draw(l, out):
    W, H = (l.c.w - 18) * S, (l.c.h - 18) * S + 70
    im = Image.new('RGB', (W, H), STONE); d = ImageDraw.Draw(im)
    X = lambda x: (x - l.x - 9) * S
    Y = lambda y: H - 70 - (y - l.y - 9) * S
    box = lambda x, y, w, h: (X(x), Y(y + h), X(x + w) - 1, Y(y) - 1)
    tint = {}
    for r in l.rooms:
        c = ROOM.get(r['type'], (58, 50, 30)); x, y, w, h = r['rect']
        for i in range(w):
            for j in range(h): tint[x + i, y + j] = c
    for cy in range(l.c.h):
        for cx in range(l.c.w):
            ch = l.c.at(cx, cy); x, y = cx + l.x, cy + l.y
            if ch in '#DS': continue
            b = box(x, y, 1, 1); d.rectangle(b, fill=tint.get((x, y), AIR))
            if ch in '-=': d.rectangle((b[0], b[1], b[2], b[1] + 3), fill=(176, 122, 84))
            elif ch in CELL:
                if ch in '<>%"+_': d.rectangle((b[0], b[1], b[2], b[1] + 4), fill=CELL[ch])
                elif ch == '^': d.polygon([(b[0], b[3]), (b[0] + S // 2, b[1]), (b[2], b[3])], fill=CELL[ch])
                else: d.rectangle(b, fill=CELL[ch])
    legs = l.route() + l.route(False); f, big, small = font(15), font(19), font(12)
    for kind, col, wd in (('branch', SIDE, 3), ('main', MAIN, 5)):
        for leg in (legs[:len(legs) - len(l.route(False))] if kind == 'branch' else l.route(False)):
            if leg[1] != kind: continue
            pts = [(X(p[1]), Y(p[2] + 0.5)) for p in l.timed([leg])]
            if len(pts) > 1: d.line(pts, fill=col, width=wd, joint='curve')
    for r in l.rooms:
        x, y, w, h = r['rect']; col = (255, 110, 110) if r['type'] == 'Arena' else SIDE if not r['main'] else (150, 146, 160)
        d.rectangle(box(x, y, w, h), outline=col, width=2)
    for t in l.things:
        x, y = X(t['x']), Y(t['y'])
        if t['kind'] in PRIZE:
            s, c = PRIZE[t['kind']]; k = 9 if t['kind'] == 'Morsel' else 13; wd = d.textlength(s, font=f)
            d.rectangle((x - max(k, wd / 2 + 3), y - 2 * k, x + max(k, wd / 2 + 3), y), fill=c, outline=(20, 16, 20), width=2); d.text((x, y - k), s, font=f if k > 9 else small, fill=(20, 16, 20), anchor='mm')
        elif t['kind'] == 'ShortCut':
            tx, ty = X(t['to'][0]), Y(t['to'][1]); d.line([(x, y - 10), (tx, ty - 10)], fill=SIDE, width=2)
            d.rectangle((x - 13, y - 26, x + 13, y), fill=SIDE, outline=(20, 16, 20), width=2); d.text((x, y - 13), 'L', font=f, fill=(20, 16, 20), anchor='mm')
            d.text((tx, ty - 22), 'lift arrives', font=small, fill=SIDE, anchor='mm')
        elif t['kind'] == 'Jar': d.ellipse((x - 4, y - 9, x + 4, y - 1), fill=(170, 60, 150))
        elif t['kind'] in TRAP: d.text((x, y - 8), TRAP[t['kind']], font=small, fill=(255, 200, 210), anchor='mm')
    for r in l.rooms:
        for s in r['spawns']:
            if s['wave'] < 0: continue
            x, y = X(s['x']), Y(s['y'] + 0.7); k = 11 if s['heavy'] else 8
            c = (235, 70, 60) if not s['flies'] else (235, 120, 220)
            if s['flies']: d.polygon([(x, y - k), (x + k, y + k), (x - k, y + k)], fill=c, outline=(20, 10, 10))
            else: d.ellipse((x - k, y - k, x + k, y + k), fill=c, outline=(20, 10, 10), width=2)
            if s['elite']: d.ellipse((x - k - 4, y - k - 4, x + k + 4, y + k + 4), outline=(90, 240, 90), width=3)
            d.text((x, y), ''.join(p[0] for p in s['id'].split('-')).upper(), font=small, fill=(255, 255, 255), anchor='mm')
    for r in l.rooms:
        x, y, w, h = r['rect']; s = f"#{r['id']} {r['type']} \"{r['name'].rstrip('~')}\""; b = box(x, y, w, h)
        if d.textlength(s, font=f) > b[2] - b[0] - 8: s = f"#{r['id']} {r['type']}"
        d.rectangle((b[0] + 3, b[1] + 3, b[0] + 9 + d.textlength(s, font=f), b[1] + 21), fill=(16, 12, 18)); d.text((b[0] + 6, b[1] + 4), s, font=f, fill=INK)
    # the frame of the game, to scale, and what the signs mean
    kinds = sorted({s['id'] for r in l.rooms for s in r['spawns']})
    d.rectangle((0, H - 70, W, H), fill=(16, 12, 18))
    st = l.stats()
    d.text((10, H - 64), f"{l.biome}, seed {l.seed}. START = green room, yellow = main way, blue = side branches. Walk {st['walk']} units, {st['beasts']} beasts. Tim is 1.8 units tall, runs 4.7 units/s, jumps 3 units. A game screen is 26 x 14.6 units (white box, left).", font=f, fill=INK)
    d.text((10, H - 42), 'Circles: beasts (big = heavy, triangle = flies, green ring = elite): ' + ', '.join(''.join(p[0] for p in k.split('-')).upper() + '=' + k for k in kinds) + '.   Arena: all waves are drawn at once.', font=f, fill=INK)
    d.text((10, H - 21), 'T chest, U gadget, p food, C campfire, $ shop, ! order board, L dumbwaiter back to the way (thin line: where it arrives), purple dot: jam jar. Thin brown = shelf one can jump through and drop from; grey = stone. Blue = water, orange bar = conveyor, pale blue = ice.', font=f, fill=INK)
    d.rectangle((4, H - 78 - 14.6 * S, 4 + 26 * S, H - 78), outline=(255, 255, 255), width=2)
    # a long level is cut into strips one under another, or a reviewer sees it through the wrong end of a telescope
    n = max(1, round((W / 2600)))
    if n > 1:
        step = W // n; pad = 60; o = Image.new('RGB', (step + pad, (H - 70 + 26) * n + 70), (16, 12, 18)); od = ImageDraw.Draw(o)
        for i in range(n):
            o.paste(im.crop((i * step, 0, min(W, (i + 1) * step + pad), H - 70)), (0, i * (H - 44) + 26))
            od.text((10, i * (H - 44) + 4), f'PART {i + 1} of {n}' + (' (goes on to the right of the strip above)' if i else ''), font=f, fill=INK)
        o.paste(im.crop((0, H - 70, step + pad, H)), (0, o.height - 70)); im = o
    im.save(out)


if __name__ == '__main__': draw(Level(sys.argv[1]), sys.argv[2])
