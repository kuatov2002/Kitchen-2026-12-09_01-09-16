"""Paths, the table of sprites and small picture helpers shared by make.py and frames.py."""
import json
import os

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
TABLE = os.path.join(ROOT, 'Tools', 'art', 'sprites.csv')
OUT = os.path.join(ROOT, 'Assets', 'Game', 'Art', 'Generated')
REFS = os.path.join(ROOT, 'wiki', '_attachments', 'refs')
CONF = json.load(open(os.path.join(ROOT, 'Tools', 'art', 'prompts.json'), encoding='utf-8'))
STAGE = os.path.join(ROOT, 'Recordings', 'game', CONF['stage']['name'])
WORK = os.path.join(STAGE, 'art')


def rows():
    out = {}
    for line in open(TABLE, encoding='utf-8'):
        line = line.strip()
        if not line or line[0] == '#':
            continue
        p = line.split(';', 7)
        out[p[0]] = {'name': p[0], 'group': p[1], 'w': float(p[2]), 'h': float(p[3]), 'ppu': float(p[4]), 'pivot': p[5].rstrip('+'), 'border': p[6], 'text': p[7]}
    return out


def final_path(name):
    return os.path.join(OUT, name + '.png')


def fit(im, row, exact):
    """Scales to the size the table asks for, twice that for things listed below 200 px per unit (4K), never over 2048."""
    k = row['ppu'] * (1 if row['ppu'] >= 200 or row['group'] == 'screen' else 2)
    w, h = row['w'] * k, row['h'] * k
    s = 2 if max(w, h) < 256 else min(1, 2048 / max(w, h))          # the smallest things get spare pixels
    w, h = w * s, h * s
    if not exact:                       # keep the drawn shape, lean it at most 8 % toward the wanted one
        ratio = im.height / im.width
        h = w * min(max(h / w, ratio * 0.92), ratio * 1.08)
        if h > 2048:
            w, h = w * 2048 / h, 2048
    return im.convert('RGBa').resize((max(1, round(w)), max(1, round(h))), Image.LANCZOS).convert('RGBA')


def hsv(im):
    a = np.array(im.convert('RGB')).astype(np.float32) / 255
    v, lo = a.max(2), a.min(2)
    d = np.maximum(v - lo, 1e-6)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    h = np.where(v == r, (g - b) / d % 6, np.where(v == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return h, np.where(v > 0, (v - lo) / np.maximum(v, 1e-6), 0), v
