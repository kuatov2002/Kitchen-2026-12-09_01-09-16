"""The stone of a biome as one drawn tileset (dual grid): 16 tiles, each sitting on a corner between four cells and chosen by which of them
are stone. The model paints the whole set as ONE picture over a grey guide in which every one of the 16 corner cases appears once, so the
tiles that meet in the guide meet in the picture. Only the rim of stones along the edges is drawn; the inside of the stone is painted in a key
colour that is cut away, and the seamless fill texture of the level shows there.

python Tools/visual/tiles.py [name] [--recut N] [--variant text]
Tile index: TL*8 + TR*4 + BL*2 + BR (the four cells around the corner; 1 = stone). Saved as <name>.png, a 4x4 atlas, tile i at column i % 4,
row i // 4 from the top, 200 px per tile (one world unit)."""
import argparse, os, sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai, assets, gen

CELL = 256          # px per cell in the guide; a tile is one cell wide, centred on a cell corner
M = 512             # a margin around the 4x4 tiles where the cells go on: whatever the model does at the picture's edge stays out of the tiles
SIDE = 4 * CELL + 2 * M
KEY = (255, 0, 255)


def pattern():
    """A 5x5 grid of cells whose 16 inner corners show the 16 cases once each; stone in as few pieces as can be. Found by backtracking, row by row."""
    g = np.zeros((5, 5), int); out = []

    def parts():
        cells = {(r, c) for r in range(5) for c in range(5) if g[r, c]}; n = 0
        while cells:
            todo = [cells.pop()]; n += 1
            while todo:
                r, c = todo.pop()
                for m in ((r + 1, c), (r - 1, c), (r, c + 1), (r, c - 1)):
                    if m in cells: cells.remove(m); todo.append(m)
        return n

    def go(k, seen):
        if k == 25: out.append((parts(), g.copy())); return
        r, c = divmod(k, 5)
        for v in (1, 0):
            g[r, c] = v; s2 = seen
            if r > 0 and c > 0:
                t = g[r - 1, c - 1] * 8 + g[r - 1, c] * 4 + g[r, c - 1] * 2 + g[r, c]
                if t in seen: continue
                s2 = seen | {t}
            go(k + 1, s2)
        g[r, c] = 0

    go(0, frozenset())
    assert out, 'no layout'
    return min(out, key=lambda o: o[0])[1]      # no layout is one piece of stone: the fewest pieces


def big(g):
    """The cells around the tiles go on past the picture's edge as the outer ones are."""
    return np.pad(g, 2, mode='edge')


def stone_mask(g):
    """True where the guide is stone, on the whole picture."""
    G = big(g); m = np.zeros((SIDE, SIDE), bool)
    for r in range(G.shape[0]):
        for c in range(G.shape[1]):
            if G[r, c]:
                x0 = M + (c - 2) * CELL - CELL // 2; y0 = M + (r - 2) * CELL - CELL // 2
                m[max(0, y0):max(0, y0 + CELL), max(0, x0):max(0, x0 + CELL)] = True
    return m


def guide(g):
    """The 4x4 tiles of the guide in the middle of the picture: each tile is centred on a cell corner, so the cells show offset by half a cell.
    Stone grey, air white; no cut lines: the model took them for edges of the stone."""
    a = np.where(stone_mask(g)[..., None], np.array([128, 128, 128], np.uint8), np.array([255, 255, 255], np.uint8))
    return Image.fromarray(a.astype(np.uint8))


PROMPT = ('{style}\n\nImage 1 is a GUIDE. Image 2 is the approved reference frame of the Mushroom Cellar: copy its stone exactly: the chunky '
          'lavender-grey stones with a thick even dark outline, flat fills with one flat shadow patch, fine print grain, crooked playful shapes. '
          'Images 3, 4 and 5 are the style references of the game, style only.\n\n'
          'Paint over the guide, keeping its layout EXACTLY, pixel for pixel: the grey area is solid cellar stone, the white area is open air. '
          'Draw ONLY a rim of stones along every edge where the grey meets the white: ONE single course of BIG CHUNKY stones, each stone about '
          '0.4 of a grey square tall and between HALF and a WHOLE grey square long, crooked, of different lengths, each with a thick dark outline; '
          'on the TOP of the stone the stones are slabs with a lighter flat top, like the floor of the reference frame. Outer corners get one big rounded '
          'corner stone, inner corners one stone that turns the corner. The rim is close to HALF a grey square deep but never deeper and lies on the grey side '
          'of the edge; the stones bulge a little over the edge into the air, never more than a tenth of a square. NOT small pebbles: few, big stones. '
          'EVERYTHING ELSE inside the grey area, deeper than that rim, is painted ONE flat pure magenta #FF00FF with no texture, no grain and no '
          'shading (it is cut away later), and the gaps between the rim stones are magenta too. The white air becomes fully transparent. '
          'The stone goes on past the edges of the picture: NO rim along the picture\'s own border. '
          'Every edge of the same kind looks the same everywhere: the same depth of rim, the same size of stones. '
          'No moss, no plants, no props, no background. {extra}\n{palette}')


def align(a, stone):
    """The model keeps the layout, not the pixels: find the shift and scale that lay its rim on the guide's edges (code only moves and scales)."""
    from scipy.ndimage import distance_transform_edt
    n = 256; k = SIDE / n
    small = np.array(Image.fromarray(a.astype(np.uint8)).resize((n, n), Image.BILINEAR)).astype(float)
    rim = (small[..., 3] > 128) & (np.abs(small[..., 0] - small[..., 2]) < 70) & (small[..., 1] < 200)      # drawn stone: not key, not white
    st = np.array(Image.fromarray(stone).resize((n, n), Image.NEAREST))
    edge = distance_transform_edt(st) ; band = (edge > 0) & (edge < CELL * 0.45 / k)      # where the rim should lie: just inside the stone
    ys, xs = np.nonzero(rim)
    best = (-1, 1, 1, 0, 0)
    for sx in np.linspace(0.92, 1.08, 9):
        for sy in np.linspace(0.92, 1.08, 9):
            for dx in range(-12, 13, 2):
                for dy in range(-12, 13, 2):
                    X = ((xs - n / 2) * sx + n / 2 + dx).astype(int); Y = ((ys - n / 2) * sy + n / 2 + dy).astype(int)
                    ok = (X >= 0) & (X < n) & (Y >= 0) & (Y < n)
                    sc = band[Y[ok], X[ok]].sum() - 0.5 * (~band[Y[ok], X[ok]]).sum()
                    if sc > best[0]: best = (sc, sx, sy, dx, dy)
    _, sx, sy, dx, dy = best
    print(f'  align: scale {sx:.3f} x {sy:.3f}, shift {dx * k:.0f}, {dy * k:.0f} px')
    # the picture's point p goes to (p - c) * s + c + d: invert for the affine sampler
    c = SIDE / 2
    im = Image.fromarray(a.astype(np.uint8)).transform((SIDE, SIDE), Image.AFFINE,
        (1 / sx, 0, c - (c + dx * k) / sx, 0, 1 / sy, c - (c + dy * k) / sy), Image.BICUBIC)
    return np.array(im).astype(float)


def cut(im, g, base=None):
    """Key out the magenta (and the white haze the model leaves in it), lay the picture on the guide, cut 16 tiles into a 4x4 atlas."""
    from scipy.ndimage import binary_erosion, distance_transform_edt
    stone = stone_mask(g); air = ~stone
    a = np.array(im.convert('RGBA').resize((SIDE, SIDE), Image.LANCZOS)).astype(float)
    r, gg, b = a[..., 0], a[..., 1], a[..., 2]
    magenta = (gg < np.minimum(r, b) - 50) & (r > 120) & (b > 120)
    haze = (r > 200) & (gg > 170) & (b > 200)
    keyed = magenta | haze
    soft = np.clip((np.minimum(r, b) - gg - 30) / 40, 0, 1) * (r > 120) * (b > 120)      # the edge where an outline meets the key
    a[..., 3] = np.where(keyed, 0, a[..., 3] * (1 - soft))
    a = align(a, stone)
    a[binary_erosion(air, iterations=int(CELL * 0.08)), 3] = 0          # the stones bulge into the air a little, no more
    a[distance_transform_edt(stone) > CELL * 0.45, 3] = 0               # deeper than the rim is the fill; the centres of the cells stay empty
    pic = assets.press(Image.fromarray(a.clip(0, 255).astype(np.uint8)))
    return assemble(pic, g, base)


T, W = 200, 10      # px per tile in the atlas; width of the band at a tile's border where it is stitched to its neighbours


def cheapest(E):
    """The path from top to bottom through E (rows x band columns) of least sum, one column of drift per row, never on the band's two outer columns."""
    h, w = E.shape; C = E.copy(); C[:, 0] = C[:, -1] = 1e12
    back = np.zeros((h, w), int)
    for y in range(1, h):
        prev = np.stack([np.r_[1e12, C[y - 1, :-1]], C[y - 1], np.r_[C[y - 1, 1:], 1e12]])
        k = prev.argmin(0); back[y] = k - 1; C[y] += prev.min(0)
    p = np.zeros(h, int); p[-1] = C[-1].argmin()
    for y in range(h - 1, 0, -1): p[y - 1] = p[y] + back[y, p[y]]
    return p


def err(a, b):
    pa = a[..., :3] * a[..., 3:4] / 255; pb = b[..., :3] * b[..., 3:4] / 255
    return np.abs(pa - pb).sum(-1) + np.abs(a[..., 3] - b[..., 3])


def stitch(t, C, side):
    """The band of t along one side takes C's pixels from the border in up to the cheapest cut (image quilting): at the border itself it IS C."""
    t = t.copy()
    if side in ('top', 'bottom'): return stitch(t.transpose(1, 0, 2), C.transpose(1, 0, 2), 'left' if side == 'top' else 'right').transpose(1, 0, 2)
    sl = slice(0, W) if side == 'left' else slice(T - W, T)
    p = cheapest(err(t[:, sl], C[:, sl]))
    x = np.arange(W)[None, :]
    take = x < p[:, None] if side == 'left' else x > p[:, None]
    band = t[:, sl]; band[take] = C[:, sl][take]; t[:, sl] = band
    return t


def periodic(t, axis):
    """A straight piece made to repeat with itself, exactly: stretched by the band's width, its end laid over its start along the cheapest cut."""
    if axis == 'y': return periodic(t.transpose(1, 0, 2), 'x').transpose(1, 0, 2)
    S = np.array(Image.fromarray(t.astype(np.uint8)).resize((T + W, T), Image.LANCZOS)).astype(float)
    A, B = S[:, T:T + W], S[:, :W]                    # what follows the end, and the start
    p = cheapest(err(A, B)); x = np.arange(W)[None, :]
    band = np.where((x < p[:, None])[..., None], A, B)
    return np.concatenate([band, S[:, W:T]], 1)


def assemble(pic, g, base=None):
    """16 tiles whose borders are exact: each straight piece repeats with itself, and every other tile takes, along each of its borders that
    crosses a rim, the very pixels of the straight piece of that kind. Any two tiles that may meet in a level meet pixel for pixel."""
    f = T / CELL
    P = np.array(pic.resize((round(SIDE * f), round(SIDE * f)), Image.LANCZOS)).astype(float); m = round(M * f)
    at = {g[r, c] * 8 + g[r, c + 1] * 4 + g[r + 1, c] * 2 + g[r + 1, c + 1]: (r, c) for r in range(4) for c in range(4)}
    def raw(i, dx=0, dy=0): r, c = at[i]; return P[m + r * T + dy:m + (r + 1) * T + dy, m + c * T + dx:m + (c + 1) * T + dx]
    if base is None: O = {3: periodic(raw(3), 'x'), 12: periodic(raw(12), 'x'), 5: periodic(raw(5), 'y'), 10: periodic(raw(10), 'y')}
    else:      # a second set keeps the borders of the first, so the two may be mixed tile by tile: only the middles differ
        B = np.array(base.convert('RGBA')).astype(float); O = {i: B[(i // 4) * T:(i // 4 + 1) * T, (i % 4) * T:(i % 4 + 1) * T] for i in (3, 12, 5, 10)}
    def kinds(i):
        TL, TR, BL, BR = i >> 3 & 1, i >> 2 & 1, i >> 1 & 1, i & 1
        v = {(0, 1): 3, (1, 0): 12}; h = {(0, 1): 5, (1, 0): 10}
        return {'left': v.get((TL, BL)), 'right': v.get((TR, BR)), 'top': h.get((TL, TR)), 'bottom': h.get((BL, BR))}
    bands = {'left': (slice(None), slice(0, W)), 'right': (slice(None), slice(T - W, T)), 'top': (slice(0, W), slice(None)), 'bottom': (slice(T - W, T), slice(None))}
    tiles = dict(O) if base is None else {}
    for i in range(1, 15):
        if i in tiles: continue
        k = {s: c for s, c in kinds(i).items() if c is not None}
        # the drawn tile is nudged so that its rim meets the straight pieces where it will be stitched to them
        best = min(((sum(err(raw(i, dx, dy)[bands[s]], O[c][bands[s]]).sum() for s, c in k.items()), dx, dy)
                    for dx in range(-10, 11, 2) for dy in range(-10, 11, 2)))
        t = raw(i, best[1], best[2])
        for s, c in k.items(): t = stitch(t, O[c], s)
        tiles[i] = t
    # a border that crosses no rim is empty in every tile
    lost = 0
    for i, t in tiles.items():
        for s, c in kinds(i).items():
            if c is None:
                e = {'left': (slice(None), slice(0, 2)), 'right': (slice(None), slice(T - 2, T)), 'top': (slice(0, 2), slice(None)), 'bottom': (slice(T - 2, T), slice(None))}[s]
                lost += int((t[e][..., 3] > 8).sum()); t[e + (3,)] = 0
    print(f'  empty borders: {lost} drawn px cleared')
    # self-check: every border of a kind is the same pixels in every tile; a straight piece's two ends follow each other
    edge = {'left': (slice(None), 0), 'right': (slice(None), T - 1), 'top': (0, slice(None)), 'bottom': (T - 1, slice(None))}
    for i, t in tiles.items():
        for s, c in kinds(i).items():
            assert np.array_equal(t[edge[s]], O[c][edge[s]]) if c is not None else not t[edge[s]][..., 3].any(), (i, s)
    atlas = np.zeros((4 * T, 4 * T, 4))
    for i, t in tiles.items(): atlas[(i // 4) * T:(i // 4 + 1) * T, (i % 4) * T:(i % 4 + 1) * T] = t
    return Image.fromarray(atlas.clip(0, 255).astype(np.uint8))


def preview(atlas, path):
    """A made-up wall of stone drawn from the tiles over a flat fill: the joins can be judged by eye before the game."""
    lay = ['..........', '.####..##.', '.####...#.', '..##......', '.......##.', '##########', '##########']
    h, w = len(lay), len(lay[0]); S = T
    def st(x, y): return 0 <= y < h and 0 <= x < w and lay[y][x] == '#' or y >= h
    im = Image.new('RGBA', (w * S, h * S), (150, 140, 180, 255))
    for y in range(h):
        for x in range(w):
            if st(x, y): im.paste((70, 58, 95, 255), (x * S, y * S, x * S + S, y * S + S))
    small = atlas
    for y in range(h + 1):
        for x in range(w + 1):
            i = st(x - 1, y - 1) * 8 + st(x, y - 1) * 4 + st(x - 1, y) * 2 + st(x, y)      # rows go down here: the upper cells are y - 1
            if i in (0, 15): continue
            t = small.crop(((i % 4) * S, (i // 4) * S, (i % 4) * S + S, (i // 4) * S + S))
            im.alpha_composite(t, (x * S - S // 2, y * S - S // 2)) if x * S - S // 2 >= 0 and y * S - S // 2 >= 0 else None
    im.resize((im.width // 2, im.height // 2), Image.LANCZOS).save(path)


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    ap = argparse.ArgumentParser(); ap.add_argument('name', nargs='?', default='cellar_tiles'); ap.add_argument('--recut', type=int)
    ap.add_argument('--variant', default=''); ap.add_argument('--base', help='a set whose borders this one keeps')
    a = ap.parse_args()
    g = pattern(); print(g)
    d = os.path.join(ai.REC, 'gen', a.name); os.makedirs(d, exist_ok=True)
    gp = os.path.join(d, 'guide.png'); guide(g).save(gp)
    if a.recut: p = os.path.join(d, f'{a.recut}.png')
    else:
        prompt = gen.job_text(PROMPT.format(style='{style}', extra=a.variant, palette='{palette}'))
        p = assets.draw_raw(a.name, prompt, '2048x2048', True, [gp] + assets.STYLE_REFS)[0]
    atlas = cut(Image.open(p), g, Image.open(os.path.join(assets.OUT, a.base + '.png')) if a.base else None)
    atlas.save(os.path.join(assets.OUT, a.name + '.png')); preview(atlas, os.path.join(d, 'preview.png'))
    assets.set_row(a.name, 'tex', 4, 4, 'c', 'stone tileset, dual grid, 4x4 atlas')
    print('saved', a.name)


if __name__ == '__main__':
    main()
