"""Placeholder animations of the whole game beyond the combat prototype: cooking effects and recoloured beasts.
Same format as make_placeholders.py. Run: python Tools/placeholders/game_fx.py [group ...]"""
import colorsys
import math
import os
import random
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
from draw import Canvas, hexc, pol  # noqa: E402
from make_placeholders import approved_frames, puff_cloud, save_anim, OUT  # noqa: E402

ONLY = set(sys.argv[1:])


def want(g):
    return not ONLY or g in ONLY


def flame(cv, x, base, h, w, phase, seed=0):
    """One cartoon tongue of fire: orange outside, yellow inside, dark red line."""
    for k, (col, s) in enumerate([('#e8641f', 1.0), ('#ffb531', 0.66), ('#fff0b0', 0.34)]):
        pts = []
        for i in range(13):
            t = i / 12
            side = math.sin(math.pi * min(1, t * 1.15)) * w * s
            pts.append((x - side + math.sin(phase + t * 4 + seed) * 7 * t, base - h * s * t))
        for i in range(12, -1, -1):
            t = i / 12
            side = math.sin(math.pi * min(1, t * 1.15)) * w * s
            pts.append((x + side + math.sin(phase + t * 4 + seed) * 7 * t, base - h * s * t))
        m = cv.new_mask(); cv.poly(m, pts)
        cv.part(m, hexc(col), hexc('#7a2a14') if k == 0 else None, 5 if k == 0 else 0)


def make_fx():
    fr = []
    for i in range(6):                                    # a burning body, the campfire
        cv = Canvas(256, 256); ph = i / 6 * 2 * math.pi
        for k, (x, h, w) in enumerate([(84, 92, 22), (172, 100, 24), (128, 150, 34)]):
            flame(cv, x, 226, h * (0.9 + 0.16 * math.sin(ph + k * 2)), w, ph, k * 2)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_flame', fr, [83] * 6, True, None, (128, 128))
    fr = []
    for i in range(6):                                    # fire on the floor
        cv = Canvas(256, 256); ph = i / 6 * 2 * math.pi
        for k in range(4):
            flame(cv, 44 + k * 56, 236, (58 + 22 * (k % 2)) * (0.85 + 0.25 * math.sin(ph + k * 1.7)), 19, ph, k)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_fire-floor', fr, [83] * 6, True, None, (128, 238))

    def rising(name, col, line, n, r0, up=True, shape='dot', ms=110, frames=6):
        out = []
        for i in range(frames):
            cv = Canvas(256, 256)
            for k in range(n):
                t = ((i / frames + k / n) % 1.0)
                x = 128 + math.sin(k * 2.4 + t * 3) * 74
                y = (212 - 170 * t) if up else (50 + 165 * t)
                r = r0 * (0.6 + 0.5 * math.sin(math.pi * t)) * (1 + 0.25 * (k % 3))
                m = cv.new_mask()
                if shape == 'drop':
                    cv.ellipse(m, (x, y), r * 0.75, r); cv.poly(m, [(x - r * 0.6, y - r * 0.4), (x, y - r * 2), (x + r * 0.6, y - r * 0.4)])
                else:
                    cv.ellipse(m, (x, y), r, r)
                cv.part(m, hexc(col), hexc(line), 4)
                if shape == 'bubble':
                    h = cv.new_mask(); cv.ellipse(h, (x - r * 0.3, y - r * 0.35), r * 0.25, r * 0.2); cv.part(h, hexc('#ffffff'))
            out.append(cv.image())
        save_anim('vfx', name, out, [ms] * frames, True, None, (128, 128))
    rising('vfx_bubbles', '#b9d26a', '#4f6422', 6, 15, shape='bubble')
    rising('vfx_drops', '#8fd0dc', '#2c6473', 5, 12, up=False, shape='drop')
    rising('vfx_caramel', '#e0a545', '#7a4a1c', 5, 13, up=False, shape='drop', ms=150)

    def cloud(name, col, line, spots=None, n=6):
        out = []
        for i, (r, a) in enumerate([(60, 1), (105, 1), (120, 1), (124, 1), (120, 1), (116, 1)]):
            cv = Canvas(512, 400); rnd = random.Random(i // 2)
            for k in range(n):
                x = 256 + (k - (n - 1) / 2) * 62 * r / 124
                puff_cloud(cv, (x, 360 - r * 0.55 - (k % 2) * 30), r * (0.72 + 0.1 * math.sin(i + k)), hexc(col), hexc(line), 5, seed=k + i // 2)
            if spots:
                for k in range(16):
                    d = cv.new_mask(); cv.ellipse(d, (rnd.uniform(90, 420), rnd.uniform(220, 350)), 7, 7); cv.part(d, hexc(spots), hexc(line), 2)
            im = Image.new('RGBA', (512, 512), (0, 0, 0, 0)); im.paste(cv.image(), (0, 56)); out.append(im)
        save_anim('vfx', name, out, [50, 60, 120, 120, 120, 120], False, None, (256, 440))
    cloud('vfx_ferment-cloud', '#c7da7c', '#5d7229', '#eef6c4')
    cloud('vfx_flour-cloud', '#f4ecdf', '#a3938a')
    out = []
    for i in range(6):                                    # steam: two soft curls going up
        cv = Canvas(256, 256); t = i / 5
        for s in (-1, 1):
            m = cv.new_mask()
            p = [(128 + s * 26 + math.sin(t * 4 + y / 22 + s) * 13, 220 - y - t * 60) for y in range(0, 90, 10)]
            for a, b in zip(p, p[1:]):
                cv.capsule(m, a, b, 9 * (1 - t * 0.6), 9 * (1 - t * 0.6))
            cv.part(m, (255, 247, 232, int(190 * (1 - t) + 20)))
        out.append(cv.image())
    save_anim('vfx', 'vfx_steam', out, [100] * 6, False, None, (128, 200))

    def burst(name, col, line, n, kind):
        out = []
        for i in range(6):
            cv = Canvas(256, 256); t = (i + 1) / 6
            for k in range(n):
                a = k / n * 2 * math.pi + 0.3
                d = 30 + 85 * t
                x, y = 128 + math.cos(a) * d, 128 - math.sin(a) * d + 60 * t * t
                r = (20 - 9 * t) * (1 + 0.3 * (k % 2))
                m = cv.new_mask()
                if kind == 'shard':
                    cv.poly(m, [pol((x, y), r * 1.5, math.degrees(a)), pol((x, y), r * 0.8, math.degrees(a) + 110), pol((x, y), r * 0.8, math.degrees(a) - 110)])
                else:
                    cv.ellipse(m, (x, y), r, r * 0.85)
                cv.part(m, hexc(col), hexc(line), 4)
            out.append(cv.image())
        save_anim('vfx', name, out, [50, 50, 50, 60, 70, 80], False, None, (128, 128))
    burst('vfx_jam-splash', '#7c2f4c', '#42162a', 9, 'drop')
    burst('vfx_ice', '#cfe9f7', '#5b83a6', 9, 'shard')


def recolour(im, hue, sat, val, keep=None):
    """Variants of beasts are recoloured frames: hue replaced, saturation and value scaled; whites of the eyes stay."""
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:]
    mx, mn = rgb.max(-1), rgb.min(-1)
    s = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1e-6), 0)
    body = (s > 0.16)
    ns = np.clip(s * sat, 0, 1); nv = np.clip(mx * val, 0, 1)
    h6 = hue * 6; i = int(h6) % 6; f = h6 - int(h6)
    p, q, t = nv * (1 - ns), nv * (1 - f * ns), nv * (1 - (1 - f) * ns)
    ch = [(nv, t, p), (q, nv, p), (p, nv, t), (p, q, nv), (t, p, nv), (nv, p, q)][i]
    out = np.where(body[..., None], np.stack(ch, -1), rgb)
    return Image.fromarray((np.concatenate([out, al], -1) * 255).astype(np.uint8), 'RGBA')


def make_honey_slime():
    hop, m = approved_frames('enemies/truffle-slime/truffle-slime_hop')
    death, md = approved_frames('enemies/truffle-slime/truffle-slime_death')
    pv = (m['pivot']['x_px'], m['pivot']['y_px_from_top'])
    g = [recolour(f, 0.115, 1.55, 1.75) for f in hop]
    d = [recolour(f, 0.115, 1.55, 1.6) for f in death]
    F = 'enemies/honey-slime'; n = 'honey-slime'
    save_anim(F, n + '_hop', g, m['frame_ms'], True, None, pv)
    save_anim(F, n + '_death', d, md['frame_ms'], False, None, (md['pivot']['x_px'], md['pivot']['y_px_from_top']))
    save_anim(F, n + '_notice', [g[0], g[2], g[0]], [100, 100, 150], False, None, pv)
    save_anim(F, n + '_windup', [g[0], g[1]], [100, 400], False, None, pv)
    save_anim(F, n + '_leap', [g[2], g[3]], [100, 100], True, None, pv)
    save_anim(F, n + '_pancake', [g[4]], [600], False, None, pv)
    save_anim(F, n + '_hurt', [g[0]], [100], False, None, pv)


if __name__ == '__main__':
    if want('fx'): make_fx()
    if want('honey-slime'): make_honey_slime()
