"""Still art of the game: draws the missing rows of Tools/art/sprites.csv, checks them and puts the passed ones into the project.

  python Tools/art/make.py                       # everything that is missing
  python Tools/art/make.py --only coin,spice     # these names (a pair such as chest + chest_open is drawn together)
  python Tools/art/make.py --only coin --force   # draw again even if it is already there
  python Tools/art/make.py --only coin --recut   # cut and judge the last drawn sheet again, no new drawing (--recut 2: sheet number 2)
  python Tools/art/make.py --sheet               # only the contact sheet Recordings/game/<stage>/art.png
  python Tools/art/make.py --test                # self-check of the cutting code, no requests

Drawing: gpt-6.2-astra through LiteLLM (Responses API, image_generation). Judge: gemini-4-carbon, sees the pictures, approved
references and a game frame built here at 74 px per unit. LITELLM_BASE_URL and LITELLM_API_KEY come from the environment.
Passed: Assets/Game/Art/Generated/<name>.png + <name>.verdict.json. Drafts, prompts, frames: Recordings/game/<stage>/art/;
the stage and its first row of the table are named at the top of prompts.json.
Sheets, references and clearer descriptions live in Tools/art/prompts.json; a row with no sheet there gets one by its group.
"""
import argparse
import base64
import io
import json
import os
import re
import sys
import threading
import time
from concurrent.futures import ThreadPoolExecutor

import numpy as np
import requests
from PIL import Image, ImageDraw
from scipy import ndimage

import frames
from common import CONF, OUT, REFS, ROOT, STAGE, TABLE, WORK, final_path, fit, hsv, rows

DRAW, JUDGE = 'gpt-6.2-astra', 'gemini-4-carbon'
LOCK = threading.Lock()


# ---------------------------------------------------------------- requests

def count(model, ok):
    """One line per request, so that runs side by side do not lose each other's."""
    with LOCK, open(os.path.join(WORK, 'calls.txt'), 'a') as f:
        f.write(f"{model} {'ok' if ok else 'failed'}\n")


def post(path, model, body):
    """Two more tries 10 minutes apart on a budget or rate refusal, two quick ones on anything else."""
    base, key = os.environ['LITELLM_BASE_URL'].rstrip('/'), os.environ['LITELLM_API_KEY']
    quick = slow = 0
    while True:
        try:
            r = requests.post(base + path, headers={'Authorization': 'Bearer ' + key}, json={'model': model, **body}, timeout=900)
            if r.status_code == 200:
                count(model, True)
                return r.json()
            err, limited = f'HTTP {r.status_code}: {r.text[:400]}', r.status_code == 429 or 'budget' in r.text.lower()
        except requests.RequestException as e:
            err, limited = type(e).__name__, False
        count(model, False)
        print(f'  {model}: {err}', flush=True)
        if limited:
            slow += 1
            if slow > 2:
                raise RuntimeError(err)
            time.sleep(600)
        else:
            quick += 1
            if quick > 4:
                raise RuntimeError(err)
            time.sleep(15 * quick)


def png64(im):
    b = io.BytesIO()
    im.save(b, 'PNG')
    return 'data:image/png;base64,' + base64.b64encode(b.getvalue()).decode()


def draw(prompt, size, transparent, refs):
    content = [{'type': 'input_text', 'text': 'Call the image_generation tool once. Pass it the prompt below word for word: do not shorten it, '
                'do not rephrase it, keep every constraint.\n\n' + prompt}]
    for r in refs:
        im = Image.open(os.path.join(REFS, r)).convert('RGB')
        im.thumbnail((1536, 1536))
        content.append({'type': 'input_image', 'image_url': png64(im)})
    tool = {'type': 'image_generation', 'quality': 'high', 'size': size, 'output_format': 'png', 'background': 'transparent' if transparent else 'opaque'}
    d = post('/v1/responses', DRAW, {'input': [{'role': 'user', 'content': content}], 'tools': [tool], 'tool_choice': {'type': 'image_generation'}})
    for o in d['output']:
        if o['type'] == 'image_generation_call' and o.get('result'):
            return Image.open(io.BytesIO(base64.b64decode(o['result']))).convert('RGBA')
    raise RuntimeError('no image in the answer')


def ask(text, images):
    content = [{'type': 'text', 'text': text}]
    for caption, im in images:
        content += [{'type': 'text', 'text': caption}, {'type': 'image_url', 'image_url': {'url': png64(im)}}]
    for _ in range(3):
        d = post('/v1/chat/completions', JUDGE, {'messages': [{'role': 'user', 'content': content}], 'max_tokens': 20000, 'temperature': 0.2,
                                                'response_format': {'type': 'json_object'}})
        t = d['choices'][0]['message']['content'] or ''
        try:
            return json.loads(t[t.find('{'):t.rfind('}') + 1])
        except ValueError:
            print('  judge: unreadable answer, asking again', flush=True)
    raise RuntimeError('the judge gave no JSON three times')


# ---------------------------------------------------------------- pictures

def clean(im, soft=False):
    """Everything here is solid with a crisp outline: thin smoke around it goes, the edge keeps its smoothing. The model's alpha never reaches 255."""
    a = np.array(im.convert('RGBA'))
    lo, hi = (14, 238) if soft else (80, 200)
    a[..., 3] = np.clip((a[..., 3].astype(float) - lo) * 255 / (hi - lo), 0, 255)
    return Image.fromarray(a)


def crop(im):
    a = np.array(im)[..., 3] > 24
    ys, xs = np.where(a.any(1))[0], np.where(a.any(0))[0]
    return im.crop((xs[0], ys[0], xs[-1] + 1, ys[-1] + 1))


def cut(im, names, cols, nrows):
    """Connected shapes of the sheet, each given to the cell its centre is in. Returns {name: picture or error text}."""
    a = np.array(im)
    solid = a[..., 3] > 24
    lab, n = ndimage.label(ndimage.binary_dilation(solid, iterations=5))
    H, W = solid.shape
    owner = np.zeros(n + 1, int)
    bad = set()
    for i, s in enumerate(ndimage.find_objects(lab), 1):
        if (solid[s] & (lab[s] == i)).sum() < 60:
            continue
        cx, cy = (s[1].start + s[1].stop) / 2, (s[0].start + s[0].stop) / 2
        cell = min(int(cy * nrows / H), nrows - 1) * cols + min(int(cx * cols / W), cols - 1)
        owner[i] = cell + 1
        if s[1].stop - s[1].start > W / cols * 1.15 or s[0].stop - s[0].start > H / nrows * 1.15:
            bad.add(cell)
    cells = owner[lab]
    out = {}
    for k, name in enumerate(names):
        m = (cells == k + 1) & solid
        if m.sum() < 400:
            out[name] = 'missing on the sheet: keep every object centred in its own cell'
        elif k in bad:
            out[name] = 'touches its neighbour or leaves its cell: leave wide empty gaps between objects'
        else:
            b = a.copy()
            b[~m] = 0
            out[name] = crop(Image.fromarray(b))
    return out


def bands(im, names):
    """Full-width strips stacked on one canvas: split at the empty rows."""
    a = np.array(clean(im))
    busy = (a[..., 3] > 24).mean(1) > 0.01
    lab, _ = ndimage.label(ndimage.binary_dilation(busy, iterations=6))
    spans = [s[0] for s in ndimage.find_objects(lab) if busy[s[0]].sum() > 20]
    if len(spans) != len(names):
        return {n: f'{len(spans)} strips on the canvas instead of {len(names)}: keep wide empty space between the strips' for n in names}
    return {n: im.crop((0, s.start, im.width, s.stop)) for n, s in zip(names, spans)}


def seam_path(cost):
    """Cheapest top-to-bottom path through a cost map; computed on three copies so that its two ends meet."""
    h = cost.shape[0]
    c = np.concatenate([cost] * 3).astype(np.float64)
    for y in range(1, len(c)):
        p = np.pad(c[y - 1], 1, constant_values=np.inf)
        c[y] += np.minimum(np.minimum(p[:-2], p[1:-1]), p[2:])
    x = int(c[-1].argmin())
    path = [x]
    for y in range(len(c) - 2, -1, -1):
        lo = max(0, x - 1)
        x = lo + int(c[y, lo:x + 2].argmin())
        path.append(x)
    return np.array(path[::-1][h:2 * h])


def wrap(a, axis, least=0.78):
    """Makes a float RGBA array repeat along an axis using only its own pixels: the best matching period, then the cheapest joint."""
    if axis == 0:
        return wrap(a.transpose(1, 0, 2), 1, least).transpose(1, 0, 2)
    W = a.shape[1]
    ov = max(8, W // 14)
    k = max(1, W // 700)
    s = a[::k, ::k]
    w, o = s.shape[1], max(4, ov // k)
    best = None
    for L in range(int(w * least) - o, w - o + 1):
        for x0 in range(0, w - o - L + 1, 2):
            d = np.abs(s[:, x0 + L:x0 + L + o] - s[:, x0:x0 + o]).mean()
            if best is None or d < best[0]:
                best = (d, x0 * k, L * k)
    _, x0, L = best
    L = min(L, W - ov - x0)
    head, tail = a[:, x0:x0 + ov], a[:, x0 + L:x0 + L + ov]
    path = seam_path(ndimage.gaussian_filter(np.abs(head - tail).sum(2), 1.5))
    m = np.clip((np.arange(ov)[None, :] - path[:, None]) / 3 + 0.5, 0, 1)[..., None]   # 3 px of blending along the joint
    out = a[:, x0:x0 + L].copy()
    out[:, :ov] = tail * (1 - m) + head * m
    return out


def seam_ratio(im, axis):
    """How much the wrap-around joint differs from an ordinary busy pair of neighbouring lines (1 = the same; 0 = too little to see)."""
    a = np.array(im).astype(float)
    if axis == 0:
        a = a.transpose(1, 0, 2)
    inner = np.abs(np.diff(a, axis=1)).mean((0, 2))
    joint = np.abs(a[:, 0] - a[:, -1]).mean()
    return float(joint / max(np.percentile(inner, 90), 0.5)) if joint > 4 else 0.0


def make_tile(im, mode, as_drawn=None, trim=0):
    """as_drawn: True or the names of the axes along which the drawing already repeats; None: decide by its edges; False: always look for the period."""
    a = np.array(im).astype(np.float32)
    a[..., :3] *= a[..., 3:] / 255
    for axis, n in ((1, 'x'), (0, 'y')):
        if n in mode:
            drawn = as_drawn is True or bool(as_drawn) and n in as_drawn
            cover = (a[..., 3] > 128).sum(1 - axis)
            full = np.where(cover > cover.max() * 0.5)[0]
            edge = (0 if drawn else 4) + int(trim * len(full))            # the outermost lines are often dirty, a post has an outlined end
            a = np.take(a, range(full[0] + edge, full[-1] + 1 - edge), axis)
            first, last = np.take(a, [0], axis), np.take(a, [-1], axis)
            if drawn or as_drawn is None and np.abs(first - last).mean() < (3 if mode == 'y' else 10):        # the model drew it repeating: only even out the tone at the joint
                n, shape = a.shape[axis], [1, 1, 1]
                shape[axis] = n
                k = np.clip(1 - np.minimum(np.arange(n), np.arange(n)[::-1]) / (n / 70), 0, 1) / 2 * np.where(np.arange(n) < n / 2, -1, 1)
                if drawn:
                    continue
                step = ndimage.gaussian_filter1d(first - last, min(40, a.shape[1 - axis] / 50), axis=1 - axis, mode='wrap')     # smooth, or it leaves streaks
                a = np.clip(a + step * k.reshape(shape), 0, 255)
            else:
                a = wrap(a, axis)
    a[..., :3] = a[..., :3] * 255 / np.maximum(a[..., 3:], 1)
    return Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8))


def between_bricks(im, want):
    """The piece of a brick strip from the middle of one upright joint to the middle of another, as near as possible to this width to height."""
    a = np.array(im).astype(float)
    dark = 255 - a[..., :3].mean(2) * a[..., 3] / 255 - (255 - a[..., 3])           # empty pixels are no joint
    line = ndimage.gaussian_filter1d((np.where(a[..., 3] > 128, dark, 0)).sum(0) / np.maximum((a[..., 3] > 128).sum(0), 1), 2)
    at = [x for x in range(3, len(line) - 3) if line[x] == line[x - 3:x + 4].max() and line[x] > np.median(line) + 0.5 * (line.max() - np.median(line))]
    pairs = [(abs(np.log((q - p) / im.height / want)) + np.abs(a[:, p] - a[:, q]).mean() / 60, p, q) for p in at for q in at if q - p > im.height]
    if not pairs:
        return im
    _, p, q = min(pairs)
    return im.crop((p, 0, q, im.height))


def even_rows(im):
    """Brickwork from the middle of one level mortar line to the middle of another, as many pairs of rows as there are."""
    y = ndimage.gaussian_filter1d(np.array(im)[..., :3].mean((1, 2)), 3)
    at = [i for i in range(1, len(y) - 1) if y[i] <= y[i - 1] and y[i] < y[i + 1] and y[i] < np.median(y) - 0.5 * (np.median(y) - y.min())]
    return im.crop((0, at[0], im.width, at[(len(at) - 1) // 2 * 2]))


def shorten(im, want):
    """Takes a piece out of the middle of a plank drawn too long, where the two sides match best, so that its bolts and rollers are not squashed."""
    a = np.array(im).astype(np.float32)
    a[..., :3] *= a[..., 3:] / 255
    W, o = im.width, im.height // 3
    extra = W - im.height * want
    if extra < W * 0.03:
        return im
    _, x, d = min((np.abs(a[:, x:x + o] - a[:, x + d:x + d + o]).mean(), x, d)
                  for d in range(int(extra * 0.8), min(int(extra * 1.25), W // 2) + 1, 2) for x in range(int(W * 0.2), int(W * 0.8) - d - o, 2))
    out = Image.new('RGBA', (W - d, im.height))
    out.paste(im.crop((0, 0, x + o // 2, im.height)), (0, 0))
    out.paste(im.crop((x + o // 2 + d, 0, W, im.height)), (x + o // 2, 0))
    return out


def band(im, which):
    """Framing of a stone edge strip: the level mesh expects the stone line at a fixed share of the height."""
    a = np.array(im)[..., 3] > 128
    cover = a.mean(1) / a.mean(1).max()
    ys = np.where(cover > 0.02)[0]
    if which == 'under':                # stones above, roots in the lowest 22 %
        stone = np.where(cover > 0.6)[0]
        h = max(ys[-1] - stone[-1], (stone[-1] - ys[0]) * 0.25) / 0.22
        return im.crop((0, max(ys[0], int(stone[-1] - h * 0.78)), im.width, int(stone[-1] + h * 0.22)))
    return im.crop((0, ys[0], im.width, ys[-1] + 1))


def forbidden(im):
    """Mask of magenta and hot pink: that colour means danger in the game."""
    h, s, v = hsv(im)
    return (h > 292) & (h < 343) & (s > 0.5) & (v > 0.55) & (np.array(im)[..., 3] > 40)


def snap_magenta(im):
    """Presses a few stray pink pixels to the nearest allowed hue: plum or red."""
    m = forbidden(im)
    a = np.array(im.convert('RGBA'))
    hs = np.array(im.convert('RGB').convert('HSV'))
    deg = hs[..., 0].astype(float) * 360 / 255
    hs[..., 0] = np.where(m, np.where(deg < 318, 286, 350) * 255 / 360, hs[..., 0]).astype(np.uint8)
    a[..., :3] = np.where(m[..., None], np.array(Image.fromarray(hs, 'HSV').convert('RGB')), a[..., :3])
    return Image.fromarray(a)


def flat(im, tones):
    """Presses a picture of a few flat tones to exactly these hex colours, darkest first: kills noise and smudges."""
    a = np.array(im)
    y = ndimage.median_filter(ndimage.gaussian_filter(a[..., :3] @ np.array([0.299, 0.587, 0.114]), 2), 9)
    h = ndimage.gaussian_filter1d(np.histogram(y, 512, (0, 256))[0].astype(float), 2)
    tops = sorted((i for i in range(1, 511) if h[i] >= h[i - 1] and h[i] > h[i + 1]), key=lambda i: -h[i])
    c = []
    for t in tops:                      # the biggest separate humps of the brightness histogram are the flat tones
        if len(c) < len(tones) and all(abs(t / 2 - x) > 4 for x in c):
            c.append(t / 2)
    print('  flat tones found at', sorted(c))
    pal = np.array([[int(t[i:i + 2], 16) for i in (1, 3, 5)] for t in tones], np.uint8)
    a[..., :3] = pal[ndimage.median_filter(np.abs(y[..., None] - np.sort(c)).argmin(-1), 25)]      # and no specks
    return Image.fromarray(a)


def main_part(im):
    """Drops the loose sparkles and steam the model likes to add: in the game they would hang there for ever."""
    a = np.array(im)
    lab, n = ndimage.label(a[..., 3] > 60)
    if n > 1:
        size = np.bincount(lab.ravel())
        size[0] = 0
        keep = ndimage.binary_dilation(np.isin(lab, np.where(size > size.max() * 0.06)[0]), iterations=3)
        a[~keep] = 0
    return crop(Image.fromarray(a))


def grade(im, g):
    """Presses the whole palette: 'sat' and 'val' multiply, 'mean' moves the average colour to a hex."""
    a = np.array(im).astype(np.float32)
    rgb = a[..., :3]
    y = (rgb @ np.array([0.299, 0.587, 0.114], np.float32))[..., None]
    rgb = (y + (rgb - y) * g.get('sat', 1)) * g.get('val', 1)
    if 'mean' in g:
        want = np.array([int(g['mean'][i:i + 2], 16) for i in (1, 3, 5)], np.float32)
        rgb = rgb * (want / np.maximum(rgb[a[..., 3] > 128].mean(0), 1))
    a[..., :3] = np.clip(rgb, 0, 255)
    return Image.fromarray(a.astype(np.uint8))


def finish(row, raw):
    """From a cut picture to the final one. Returns (picture, problem or None)."""
    c = CONF['items'].get(row['name'], {})
    im = clean(raw, c.get('soft'))
    tile = c.get('tile', '')
    if 'band' in c:
        im = band(im, c['band'])
    if 'crop' in c:                     # the canvas cannot be that long: cut the plain rims off, this share of it below
        h = round(im.width * row['h'] / row['w'])
        below = round((im.height - h) * c['crop'])
        im = im.crop((0, im.height - h - below, im.width, im.height - below))
    if c.get('rows'):
        im = even_rows(im)
    if c.get('bricks'):
        im = between_bricks(im, row['w'] / row['h'])
    elif tile == 'x' and im.width > 1.3 * im.height * row['w'] / row['h']:       # too long a strip: a shorter piece of it, not a squashed one
        im = im.crop((0, 0, int(1.2 * im.height * row['w'] / row['h']), im.height))
    if 'flat' in c:
        im = flat(im, c['flat'])
    if tile:
        im = make_tile(im, tile, c.get('as_drawn'), c.get('trim', 0))
    elif row['group'] not in ('screen', 'tavern_bg') and not c.get('opaque'):
        im = crop(im) if c.get('loose') or row['group'] in ('dish', 'cellar_bg') else main_part(im)
    if c.get('shorten'):
        im = shorten(im, row['w'] / row['h'])
    want, got = row['w'] / row['h'], im.width / im.height
    loose = bool(row['border'] or tile)
    if max(want / got, got / want) > c.get('tolerance', 1.7 if row['group'] == 'ui' else 1.6 if loose else 1.25):
        return im, f'wrong proportions: width to height is {got:.2f}, it must be {want:.2f}'
    im = fit(im, row, exact=loose or c.get('exact') or row['group'] == 'screen')
    if 'grade' in c:
        im = grade(im, c['grade'])
    share = forbidden(im).sum() / max((np.array(im)[..., 3] > 40).sum(), 1)
    if share > 0.02:
        return im, f'{share:.0%} of it is magenta or hot pink, which is forbidden: use plum, brick red or orange instead'
    im = snap_magenta(im)
    for axis, n in ((1, 'x'), (0, 'y')):
        if n in tile and not (c.get('as_drawn') is True or n in (c.get('as_drawn') or '')) and seam_ratio(im, axis) > 2.5:
            return im, f'a visible joint when repeated along {n} ({seam_ratio(im, axis):.1f})'
    return im, None


# ---------------------------------------------------------------- prompts

def style():
    t = open(os.path.join(ROOT, 'wiki', 'art', 'style-bible.md'), encoding='utf-8').read()
    return re.search(r'```\n(.+?)\n```', t, re.S).group(1)


def describe(row):
    return CONF['items'].get(row['name'], {}).get('text', row['text'])


GRIDS = {1: (1, 1), 2: (2, 1), 3: (3, 1), 4: (2, 2), 5: (3, 2), 6: (3, 2), 7: (4, 2), 8: (4, 2), 9: (3, 3)}


def layout(job, part):
    """Columns, rows and canvas size; cells get the mean shape of what is drawn in them, or wide things come out square."""
    n = len(part)
    if job.get('stack'):
        return 1, n, f'2304x{max(768, 480 * n)}'
    if job.get('row'):
        return n, 1, f'{max(1024, 512 * n)}x1536'
    cols, r = GRIDS[n]
    if 'size' in job and n == len(job['names']):
        return cols, r, job['size']
    cell = 1536 if n == 1 else 1024 if n <= 4 else 768
    shape = float(np.exp(np.mean([np.log(x['w'] / x['h']) for x in part])))
    shape = min(1.7, 2.9 * r / cols, max(0.6, shape)) ** 0.5       # the model refuses canvases longer than 3 to 1
    return cols, r, '{}x{}'.format(*(int(min(top, k) // 16 * 16) for k, top in ((cols * cell * shape, 3840), (r * cell / shape, 2160))))


def prompt_for(job, part, notes):
    cols, r, size = layout(job, part)
    cw, ch = int(size.split('x')[0]) // cols, int(size.split('x')[1]) // r
    p = [style(), CONF['rules']['all'], CONF['rules'][job.get('layer', 'game')]]
    if job.get('extra'):
        p.append(job['extra'])
    if job.get('opaque'):
        p.append(f'Draw one picture filling the whole canvas: {describe(part[0])}.')
    else:
        p.append(f'A sheet of exactly {len(part)} separate picture{"s" * (len(part) > 1)} on a fully transparent background, '
                 f'{cols} column{"s" * (cols > 1)} by {r} row{"s" * (r > 1)}, one per cell, in this order. '
                 + ('Every strip runs the full width of the canvas, from the left edge to the right edge, with wide empty space above and below it. ' if job.get('full') else
                    'Every object is whole, centred in its cell and fills about three quarters of it; at least 12% of the cell stays empty on every side. ')
                 + 'Nothing crosses into another cell. No grid lines, captions, ground, floor line or cast shadows.')
        for i, row in enumerate(part):
            k = 0.76 * min(cw / row['w'], ch / row['h'])
            p.append(f'Row {i // cols + 1}, column {i % cols + 1}: {describe(row)}. Its width to height is {row["w"] / row["h"]:.2f} to 1'
                     + (f': about {round(cw * row["h"] / row["w"])} px high.' if job.get('full') else f': about {round(k * row["w"])} px wide and {round(k * row["h"])} px high.'))
    if job.get('refs'):
        p.append('The attached sheets are for design only: take the line, the shading and the look of the named characters from them, not their layout, background or objects.')
    for name, n in notes.items():
        p.append(f'Last time the picture "{name}" was refused, fix this: {n}')
    return '\n\n'.join(p), size


# ---------------------------------------------------------------- judge

def judge(job, done):
    """Asks for a verdict on every picture of the sheet. done: [(row, picture)]."""
    layer = job.get('layer', 'game')
    images = [('Approved reference (the bar for style and palette):', frames.small(Image.open(os.path.join(REFS, f)).convert('RGB'))) for f in CONF['judge_refs'][layer]]
    images.append(('NEW PICTURES to judge, each with its name above it (the backing and the names are not part of the art):', frames.contact([(r['name'], im) for r, im in done])))
    tiles = [(r, im) for r, im in done if CONF['items'].get(r['name'], {}).get('tile')]
    if tiles:
        images.append(('The repeating ones laid side by side three times in each repeating direction, look for joints:', frames.tiled([(r['name'], im, CONF['items'][r['name']]['tile']) for r, im in tiles])))
    shot = frames.shot(layer, {r['name']: im for r, im in done})
    if shot:
        shot.save(os.path.join(WORK, 'frames', job['id'] + '.png'))
        images += [('The new pictures inside a mock game frame, 1920x1080, real scale. Where the things stand is chosen by a script only to show them: do not judge '
                    'the arrangement, overlaps or emptiness.', shot),
                   ('The same frame in greyscale:', shot.convert('L').convert('RGB'))]
    lines = '\n'.join(f"- {r['name']}: {describe(r)}" + ('' if layer == 'screen' else f" (size in the game {r['w']} x {r['h']} units, Tim is 1.8 units tall)") for r, _ in done)
    d = ask(CONF['judge'].replace('{style}', style()).replace('{layer}', CONF['rules'][layer]).replace('{items}', lines), images)
    return d.get('items', {}), d.get('frame', '')


# ---------------------------------------------------------------- the loop

def with_twins(names):
    """Adds the things that must be drawn on the same sheet: a thing and its open or empty twin."""
    out = []
    for n in names:
        out += [m for m in next((p for p in CONF['pairs'] if n in p), [n]) if m not in out]
    return out


def save(row, im, info):
    im.save(final_path(row['name']), optimize=True)
    json.dump(info, open(final_path(row['name'])[:-4] + '.verdict.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    if row['name'] == 'ui_card':            # its right diagonal half is the same picture cut by code, so the two always meet
        a = np.array(im)
        yy, xx = np.mgrid[0:im.height, 0:im.width]
        a[xx / im.width < 1 - yy / im.height] = 0
        save({'name': 'ui_card_half'}, Image.fromarray(a), {**info, 'cut_from': 'ui_card'})


def run(job, names, attempts, recut):
    table, raws = rows(), os.path.join(WORK, 'raw')
    todo, notes = with_twins(names), {}
    start = len([f for f in os.listdir(raws) if re.fullmatch(re.escape(job['id']) + r'_\d+\.png', f)])
    again = recut is not None
    for k in range(1 if again else attempts):
        n = recut or start if again else start + k + 1
        base = os.path.join(raws, f"{job['id']}_{n}")
        if again:
            part, raw = [table[x] for x in json.load(open(base + '.json'))['names']], Image.open(base + '.png')
        else:
            part = [table[x] for x in todo]
            prompt, size = prompt_for(job, part, notes)
            open(base + '.txt', 'w', encoding='utf-8').write(prompt)
            json.dump({'names': todo, 'size': size}, open(base + '.json', 'w'))
            raw = draw(prompt, size, not job.get('opaque'), job.get('refs', []))
            raw.save(base + '.png')
        order = [r['name'] for r in part]
        grid = layout(job, part)[:2]
        pieces = {order[0]: raw} if job.get('opaque') else bands(raw, order) if job.get('full') else cut(raw, order, *grid)
        if again:
            part = [r for r in part if r['name'] in todo]
            order = [r['name'] for r in part]
        done, notes = [], {}
        for row in part:
            p = pieces[row['name']]
            im, problem = (None, p) if isinstance(p, str) else finish(row, p)
            if im:
                im.save(os.path.join(WORK, 'cut', row['name'] + '.png'))
            if problem:
                notes[row['name']] = problem
            else:
                done.append((row, im))
        marks, frame = judge(job, done) if done else ({}, '')
        for row, _ in done:
            if marks.get(row['name'], {}).get('pass') is not True:
                notes[row['name']] = marks.get(row['name'], {}).get('notes') or 'the judge did not mention it'
        for x in with_twins(list(notes)):       # twins pass only together, or the open chest would not match the closed one
            notes.setdefault(x, 'nothing wrong with it, only its twin: draw it as the same object again')
        for row, im in done:
            if row['name'] not in notes:
                m = marks[row['name']]
                save(row, im, {'model': DRAW, 'judge': JUDGE, 'pass': True, 'score': m.get('score'), 'notes': m.get('notes', ''), 'frame': frame,
                               'attempt': n, 'sheet': os.path.basename(base) + '.png'})
        print(f"{job['id']} #{n} yes: {', '.join(x for x in order if x not in notes) or '-'}" + ''.join(f'\n    NO {x}: {why}' for x, why in notes.items()), flush=True)
        json.dump(notes, open(base + '.notes.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        if not notes:
            break
        todo = [x for x in order if x in notes]
    return notes


def jobs_for(names):
    """Sheets of prompts.json; a row with no sheet there goes to one made from its group, six to a sheet."""
    table, out, left = rows(), [], list(names)
    for j in CONF['jobs']:
        mine = [n for n in left if n in j['names']]
        if mine:
            out.append((j, mine))
            left = [n for n in left if n not in mine]
    for g in dict.fromkeys(table[n]['group'] for n in left):
        mine, base = [n for n in left if table[n]['group'] == g], CONF['group_defaults'].get(g, {})
        step = 1 if base.get('opaque') else 6
        out += [({'id': 'auto_' + mine[i], 'names': mine[i:i + step], **base}, mine[i:i + step]) for i in range(0, len(mine), step)]
    return out


def self_test():
    im = Image.new('RGBA', (600, 300))
    d = ImageDraw.Draw(im)
    d.ellipse((60, 60, 220, 220), fill=(200, 80, 30, 254))
    d.rectangle((130, 20, 140, 40), fill=(200, 80, 30, 254))      # a loose piece belongs to the same cell
    d.rectangle((380, 100, 520, 200), fill=(30, 80, 200, 254))
    got = cut(im, ['a', 'b'], 2, 1)
    assert got['a'].size == (161, 201) and got['b'].size == (141, 101), {k: v.size for k, v in got.items()}
    wave = np.zeros((90, 700, 4), np.float32) + 255
    wave[..., 0] = 128 + 100 * np.sin(np.arange(700) / 600 * 2 * np.pi * 5)
    as_image = lambda a: Image.fromarray(a.astype(np.uint8))
    assert seam_ratio(as_image(wrap(wave, 1)), 1) < 1.5 < seam_ratio(as_image(wave[:, :560]), 1)
    pink = Image.new('RGBA', (8, 8), (248, 27, 186, 255))
    assert forbidden(pink).all() and not forbidden(snap_magenta(pink)).any()
    assert not forbidden(Image.new('RGBA', (8, 8), (101, 52, 94, 255))).any()
    table, names = rows(), [n for j in CONF['jobs'] for n in j['names']]
    assert len(names) == len(set(names)) and not [n for n in names if n not in table], 'prompts.json and sprites.csv disagree'
    print('ok; rows with no sheet of their own:', [n for n in table if n not in names])


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--only', help='names through a comma')
    ap.add_argument('--group', help='groups of the table through a comma')
    ap.add_argument('--force', action='store_true')
    ap.add_argument('--recut', type=int, nargs='?', const=0, help='number of the drawn sheet, the last one by default')
    ap.add_argument('--attempts', type=int, default=5, help='after that many refusals in a row change the prompt, do not repeat it')
    ap.add_argument('--threads', type=int, default=4)
    ap.add_argument('--sheet', action='store_true')
    ap.add_argument('--test', action='store_true')
    a = ap.parse_args()
    if a.test:
        return self_test()
    for d in (OUT, *(os.path.join(WORK, x) for x in ('raw', 'cut', 'frames'))):
        os.makedirs(d, exist_ok=True)
    if not a.sheet:
        table = rows()
        names = a.only.split(',') if a.only else [n for n, r in table.items() if not a.group or r['group'] in a.group.split(',')]
        unknown = [n for n in names if n not in table]
        if unknown:
            sys.exit(f'not in {TABLE}: {", ".join(unknown)}')
        names = list(dict.fromkeys('ui_card' if n == 'ui_card_half' else n for n in names))
        names = [n for n in names if a.force or a.recut is not None or not os.path.exists(final_path(n))]
        failed = {}
        with ThreadPoolExecutor(a.threads) as pool:
            for j, mine, f in [(j, mine, pool.submit(run, j, mine, a.attempts, a.recut)) for j, mine in jobs_for(names)]:
                try:
                    failed.update(f.result())
                except Exception as e:        # one broken sheet must not stop the others
                    print(f"{j['id']}: stopped, {type(e).__name__}: {e}", flush=True)
                    failed.update({n: str(e) for n in mine})
        for n, why in failed.items():
            print(f'NOT DONE {n}: {why}')
    frames.overview(os.path.join(STAGE, 'art.png'))


if __name__ == '__main__':
    main()
