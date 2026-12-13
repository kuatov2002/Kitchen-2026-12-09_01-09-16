"""Seams of repeating art are solved by the model, never smeared by code: the picture is rolled by half so that its joints meet in the
middle, the model redraws only a band across that middle (an edit with a mask), and the joint is measured again.

  python Tools/visual/seams.py check <png> [x|y|xy]       # seam ratio along each axis (Tools/art/make.py: 1 = like an ordinary busy line)
  python Tools/visual/seams.py fix <png> <out> [x|y|xy] "what the picture is"
The pixels outside the band are the picture's own; inside it, the model's redrawing."""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai  # noqa: E402

LIMIT = 1.25      # a joint that stands out more than this from the busiest ordinary lines is a seam


def ratio(im, axis):
    return ai.make.seam_ratio(im.convert('RGBA'), axis)


def line(im, axis, pos):
    """The same measure at an inner line: how much the pair of lines at pos differs from the busiest ordinary pairs."""
    a = np.array(im.convert('RGBA')).astype(float)
    if axis == 0: a = a.transpose(1, 0, 2)
    d = np.abs(np.diff(a, axis=1)).mean((0, 2))
    return float(d[pos - 1] / max(np.percentile(d, 90), 0.5))


def check(im, axes):
    return {a: round(ratio(im, 1 if a == 'x' else 0), 2) for a in axes}


def roll(im, axes, back=False):
    a = np.array(im)
    for ax in axes:
        n = a.shape[1 if ax == 'x' else 0]; s = n // 2
        a = np.roll(a, -s if back else s, axis=1 if ax == 'x' else 0)
    return Image.fromarray(a)


SIZES = [(3840, 2160), (2160, 3840), (2048, 2048)]


def canvas(size):
    """The smallest usual size the picture fits in."""
    for W, H in sorted(SIZES, key=lambda t: t[0] * t[1]):
        if size[0] <= W and size[1] <= H: return W, H
    raise ValueError(f'{size} is larger than any size the model draws')


def mask_for(size, axes, band):
    """Opaque = keep, transparent = redraw: a band across the middle along each rolled axis."""
    w, h = size
    m = np.full((h, w, 4), 255, np.uint8)
    if 'x' in axes: m[:, int(w * (0.5 - band / 2)):int(w * (0.5 + band / 2)), 3] = 0
    if 'y' in axes: m[int(h * (0.5 - band / 2)):int(h * (0.5 + band / 2)), :, 3] = 0
    return Image.fromarray(m)


def fix(im, axes, what, transparent, band=0.18, tries=3, work=None):
    """Returns (picture, ratios). The model redraws the middle band of the rolled picture until every joint is under LIMIT."""
    best, best_r = im, check(im, axes)
    for k in range(tries):
        if max(best_r.values()) <= LIMIT: break
        r = roll(best, axes)
        m = mask_for(r.size, axes, band)
        # the proxy draws only at its usual sizes: a band is laid on such a canvas, the rest of it marked to keep
        W, H = canvas(r.size); ox, oy = (W - r.width) // 2, (H - r.height) // 2
        cr = Image.new('RGBA', (W, H), (0, 0, 0, 0)); cr.paste(r, (ox, oy))
        cm = Image.new('RGBA', (W, H), (255, 255, 255, 255)); cm.paste(m, (ox, oy))
        path = os.path.join(work or ai.REC, f'_seam_in.png'); cr.save(path)
        prompt = (f'Image 1 is {what}. It is a repeating tile that was cut and shifted, so a visible break runs through its middle '
                  f'{"vertically" if axes == "x" else "horizontally" if axes == "y" else "both vertically and horizontally"}. '
                  'Redraw only the masked middle band so that the left and right halves (and the top and bottom halves) join with no break at all: '
                  'continue every shape, line, stone and colour smoothly across the middle. Keep the same flat style, the same outline, the same grain, '
                  'the same colours and the same scale. Change nothing outside the band. No text.')
        try: out = ai.draw(prompt, f'{W}x{H}', transparent, [path], mask=cm)
        except RuntimeError as e: print('  seam fix:', e); break
        out = out.resize((W, H), Image.LANCZOS).crop((ox, oy, ox + r.width, oy + r.height))
        a, b, keep = np.array(r), np.array(out), np.array(m)[..., 3:] > 0
        comp = Image.fromarray(np.where(keep, a, b))
        res = roll(comp, axes, back=True)
        rr = check(res, axes); print(f'  seam try {k + 1}: {rr}', flush=True)
        # the band's own edges are new joints too: they must not stand out either
        edges = [line(comp, 1 if ax == 'x' else 0, int((comp.width if ax == 'x' else comp.height) * (0.5 + sg * band / 2))) for ax in axes for sg in (-1, 1)]
        print(f'           band edges {[round(e, 2) for e in edges]}', flush=True)
        if max(rr.values()) < max(best_r.values()) and max(edges) <= LIMIT: best, best_r = res, rr
    return best, best_r


if __name__ == '__main__':
    cmd, path = sys.argv[1], sys.argv[2]
    if cmd == 'check':
        print(check(Image.open(path), sys.argv[3] if len(sys.argv) > 3 else 'xy'))
    else:
        im = Image.open(path).convert('RGBA')
        out, r = fix(im, sys.argv[4], sys.argv[5], im.getextrema()[3][0] < 250)
        out.save(sys.argv[3]); print(r)
