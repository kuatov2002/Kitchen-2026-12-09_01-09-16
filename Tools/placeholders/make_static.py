"""Plain stand-ins for every static sprite of Tools/art/sprites.csv: a flat shape of the right size and a colour of its own,
so the game runs before the drawn art arrives. A file of the same name in Assets/Game/Art/Generated replaces it.
Run: python Tools/placeholders/make_static.py"""
import colorsys
import os
import zlib

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Game', 'Art', 'Placeholders', 'auto')


def rows():
    with open(os.path.join(ROOT, 'Tools', 'art', 'sprites.csv'), encoding='utf-8') as f:
        for line in f:
            if line.strip() and not line.startswith('#'):
                name, group, w, h, ppu, pivot, border, text = line.rstrip('\n').split(';', 7)
                yield name, group, float(w), float(h), float(ppu), text


def colour(name, group):
    k = zlib.crc32(name.encode()) / 2 ** 32
    hue = 0.03 + k * 0.55            # never near magenta
    s, v = (0.3, 0.3) if group in ('cellar_bg', 'far') else (0.55, 0.75)
    return tuple(int(c * 255) for c in colorsys.hsv_to_rgb(hue, s, v))


def blocks(w, h, base, dark):
    im = Image.new('RGBA', (w, h), dark + (255,))
    d = ImageDraw.Draw(im)
    bh, bw = h // 8, w // 5
    for r in range(8):
        for c in range(-1, 6):
            x = c * bw + (bw // 2 if r % 2 else 0)
            k = 0.92 + 0.16 * (zlib.crc32(f'{r},{c % 5}'.encode()) % 100) / 100
            d.rounded_rectangle([x + 5, r * bh + 5, x + bw - 5, (r + 1) * bh - 5], 14, fill=tuple(min(255, int(v * k)) for v in base) + (255,))
    return im


def make(name, group, w, h, ppu):
    W, H = max(8, int(w * ppu)), max(8, int(h * ppu))
    c = colour(name, group)
    if name.endswith('_fill'):
        return blocks(W, H, (104, 96, 88), (70, 60, 66))
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    if group == 'far':
        im.paste((44, 28, 48, 255), [0, 0, W, H])
        for i in range(4):
            x = i * W // 4
            d.rounded_rectangle([x + 20, H // 5, x + W // 4 - 20, H + 80], W // 9, fill=(34, 20, 38, 255))
        return im
    if group == 'tex':
        top = name.endswith('_top') or name.endswith('_side')
        y0, y1 = (0, int(H * 0.55)) if top else (int(H * 0.3), H)
        d.rectangle([0, y0, W, y1], fill=(146, 138, 104, 255))
        d.rectangle([0, y0, W, y0 + 8], fill=(190, 182, 140, 255))
        if name.endswith('_top'):
            for x in range(60, W, 230):
                d.rounded_rectangle([x, 0, x + 110, int(H * 0.8)], 30, fill=(122, 142, 52, 255))
        return im
    if group == 'screen' or name == 'tavern_room':
        im.paste((52, 32, 44, 255), [0, 0, W, H])
        return im
    lw = max(4, int(min(W, H) * 0.05))
    if name in ('ui_card_half',):
        d.polygon([(W, 0), (W, H), (0, H)], fill=(255, 255, 255, 255))
        d.rounded_rectangle([40, 40, W - 40, H - 40], 40, fill=(0, 0, 0, 0))
        return im
    if group == 'ui' and name.startswith('ui_'):
        fill = (255, 255, 255, 255) if name in ('ui_row', 'ui_map_room', 'ui_badge') else (250, 236, 208, 255)
        if name == 'ui_shine':
            d.ellipse([0, 0, W, H], fill=(255, 226, 150, 110)); return im
        d.rounded_rectangle([2, 2, W - 2, H - 2], 26 if name != 'ui_round' else W // 2, fill=fill, outline=(64, 34, 30, 255), width=6)
        if name == 'ui_card':
            d.rounded_rectangle([2, 2, W - 2, H - 2], 40, fill=(255, 255, 255, 255), outline=(64, 34, 30, 255), width=8)
        return im
    dark = tuple(int(v * 0.4) for v in c)
    d.rounded_rectangle([lw // 2, lw // 2, W - lw // 2 - 1, H - lw // 2 - 1], min(W, H) // 4, fill=c + (255,), outline=None if group == 'cellar_bg' else dark + (255,), width=lw)
    d.ellipse([W * 0.2, H * 0.15, W * 0.45, H * 0.4], fill=tuple(min(255, int(v * 1.25)) for v in c) + (255,))
    return im


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    for name, group, w, h, ppu, _ in rows():
        make(name, group, w, h, ppu).save(os.path.join(OUT, name + '.png'))
    print('done')
