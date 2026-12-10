"""The health ladle: one drawing with a flat cyan groove. The groove is keyed out: it becomes the hole in the frame and the shape of the soup.
python Tools/art/hud.py [--recut]  -> Generated/hud_ladle.png (frame), hud_soup.png (the soup's shape, white: the game tints it), hud_basket_empty.png"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, os.path.dirname(__file__))
import make  # noqa: E402

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Game", "Art", "Generated")
DRAFT = os.path.join(os.path.dirname(__file__), "..", "..", "Recordings", "game", "art-hud")


def main():
    os.makedirs(DRAFT, exist_ok=True)
    p = make.style() + (
        "\nOne single game HUD object on a transparent background: a long wooden soup ladle lying perfectly horizontal, seen from the side, used as a "
        "health bar. The round bowl of the ladle is at the RIGHT end, the straight thick handle goes to the LEFT and ends in a small curled hook. Along the whole handle "
        "and through the bowl runs one continuous carved groove that will hold soup; paint the groove as ONE flat solid area of pure cyan #00FFFF with no shading, no bubbles, no "
        "highlights and no outline inside it. The groove is as tall as half of the handle and widens into the bowl as a half-round. Warm brown wood with two cel tones, bold dark "
        "brown ink outline, two small brass rings on the handle. Aspect about 4.4 to 1. No text, no other objects, no drop shadow.")
    raw = os.path.join(DRAFT, "ladle_raw.png")
    if "--recut" not in sys.argv:
        make.draw(p, "1536x512", True, ["food_sheet__approved.png"]).save(raw)
    im = Image.open(raw).convert("RGBA")
    a = np.asarray(im).astype(int)
    hole = (a[..., 1] > 150) & (a[..., 2] > 150) & (a[..., 0] < 120) & (a[..., 3] > 100)
    lab, n = ndimage.label(ndimage.binary_closing(hole, iterations=2))
    size = ndimage.sum(hole, lab, range(1, n + 1))
    hole = np.isin(lab, 1 + np.where(size > 600)[0])            # the rings cut the groove into pieces
    box = im.getchannel("A").point(lambda v: 255 if v > 24 else 0).getbbox()
    grown = ndimage.binary_dilation(hole, iterations=3)        # the rim of mixed pixels goes with the groove
    f = a.copy(); f[..., 3] = np.where(grown, 0, a[..., 3])
    Image.fromarray(f.astype(np.uint8), "RGBA").crop(box).save(os.path.join(OUT, "hud_ladle.png"))
    soup = ndimage.binary_dilation(hole, iterations=8)          # tucked under the frame's edge
    s = np.full(a.shape, 255); s[..., 3] = ndimage.gaussian_filter(soup.astype(float), 1.0) * 255
    Image.fromarray(s.astype(np.uint8), "RGBA").crop(box).save(os.path.join(OUT, "hud_soup.png"))
    print("groove", hole.sum(), "box", box)


main()
