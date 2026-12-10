"""Generates every placeholder sheet + JSON (same format as wiki game-ready) and static sprites.
Run: python Tools/placeholders/make_placeholders.py   (from the repo root)
Approved game-ready files are only read, never written."""
import json
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageFilter

sys.path.insert(0, os.path.dirname(__file__))
from draw import Canvas, hexc, pol, sheet, shade  # noqa: E402
import tim  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
GR = os.path.join(ROOT, 'wiki', '_attachments', 'game-ready')
OUT = os.path.join(ROOT, 'Assets', 'Game', 'Art', 'Placeholders')
ONLY = set(sys.argv[1:])


def want(group):
    return not ONLY or group in ONLY


def save_anim(folder, name, frames, frame_ms, loop, hit_frame, pivot_px, world_scale=1.0):
    cell = frames[0].size[0]
    d = os.path.join(OUT, folder)
    os.makedirs(d, exist_ok=True)
    sheet(frames, cell).save(os.path.join(d, f'{name}_sheet__placeholder.png'))
    meta = dict(name=name, frame_ms=frame_ms, fps=round(1000 / frame_ms[0]), loop=loop, hit_frame=hit_frame,
                cell_size=[cell, cell], sheet=f'{name}_sheet__placeholder.png', sheet_layout='1 row, Grid by Cell Size',
                pivot=dict(x_px=pivot_px[0], y_px_from_top=pivot_px[1], x_norm=pivot_px[0] / cell,
                           y_norm_from_bottom=round(1 - pivot_px[1] / cell, 4)),
                world_scale=world_scale, placeholder=True)
    with open(os.path.join(d, f'{name}__placeholder.json'), 'w', encoding='utf-8') as f:
        json.dump(meta, f, indent=1)
    print('anim', folder, name, len(frames))


def save_sprite(folder, name, img):
    d = os.path.join(OUT, folder)
    os.makedirs(d, exist_ok=True)
    img.save(os.path.join(d, f'{name}.png'))
    print('sprite', folder, name, img.size)


def approved_frames(rel):
    meta = json.load(open(os.path.join(GR, rel + '__approved.json'), encoding='utf-8'))
    im = Image.open(os.path.join(GR, os.path.dirname(rel), meta['sheet'])).convert('RGBA')
    c = meta['cell_size'][0]
    return [im.crop((i * c, 0, i * c + c, c)) for i in range(im.size[0] // c)], meta


# ---------------------------------------------------------------- Tim
def make_tim():
    for name, (frames, ms, loop, hit) in tim.anims().items():
        save_anim('tim/pan', name, frames, ms, loop, hit, (256, 500))


# ---------------------------------------------------------------- slime / toad (re-timed approved frames)
def make_slime_toad():
    hop, m = approved_frames('enemies/truffle-slime/truffle-slime_hop')
    pv = (m['pivot']['x_px'], m['pivot']['y_px_from_top'])
    save_anim('enemies/truffle-slime', 'truffle-slime_notice', [hop[0], hop[2], hop[0]], [100, 100, 150], False, None, pv)
    save_anim('enemies/truffle-slime', 'truffle-slime_windup', [hop[0], hop[1]], [100, 400], False, None, pv)
    save_anim('enemies/truffle-slime', 'truffle-slime_leap', [hop[2], hop[3]], [100, 100], True, None, pv)
    save_anim('enemies/truffle-slime', 'truffle-slime_pancake', [hop[4]], [600], False, None, pv)
    save_anim('enemies/truffle-slime', 'truffle-slime_hurt', [hop[0]], [100], False, None, pv)
    idle, m = approved_frames('enemies/spore-toad/spore-toad_idle')
    inf, _ = approved_frames('enemies/spore-toad/spore-toad_inflate')
    rel, _ = approved_frames('enemies/spore-toad/spore-toad_release')
    pv = (m['pivot']['x_px'], m['pivot']['y_px_from_top'])
    save_anim('enemies/spore-toad', 'spore-toad_notice', [inf[1], inf[2], inf[1], idle[0]], [100, 150, 100, 100], False, None, pv)
    save_anim('enemies/spore-toad', 'spore-toad_deflate', [rel[3], idle[0]], [500, 500], False, None, pv)
    save_anim('enemies/spore-toad', 'spore-toad_hurt', [idle[0]], [100], False, None, pv)
    save_anim('enemies/spore-toad', 'spore-toad_death', [rel[1], rel[2], rel[3], rel[3]], [83, 83, 83, 166], False, None, pv)   # deflates in offence: swelling is its attack


# ---------------------------------------------------------------- mole
MC = {k: hexc(v) for k, v in dict(body='#5d4b49', body_sh='#4a3b3a', belly='#8c7468', nose='#e98f8f', paw='#dca58e',
                                   claw='#f4eadb', moss='#7f9238', moss_dk='#5d6d28', flower='#f2eee2', flower_c='#e8c547',
                                   line='#2e2321', dirt='#6b4f3a', dirt_dk='#4e3929', eye='#1e1615').items()}
GROUND = 470


def mole(body_y=0.0, squash=1.0, paws=0.0, eyes='dot', clip_ground=False, mound=0.0, tilt=0.0, stretch=1.0, on_back=False):
    cv = Canvas(512, 512)
    L = MC['line']
    cx, base = 250, GROUND + body_y
    rx, ry = 96 * squash / max(0.6, stretch) ** 0.5, 64 / squash * stretch
    cy = base - ry

    def R(dx, dy):
        a = math.radians(tilt)
        return (cx + dx * math.cos(a) - dy * math.sin(a), cy + dx * math.sin(a) + dy * math.cos(a))
    # back paw
    m = cv.new_mask(); cv.ellipse(m, R(-60, ry - 10), 22, 14); cv.part(m, shade(MC['paw'], 0.85), L, 4)
    b = cv.new_mask(); cv.ellipse(b, R(0, 0), rx, ry, -tilt)
    cv.part(b, MC['body'], L, 5, shade_mask=cv.ellipse(cv.new_mask(), R(-10, ry * 0.5), rx, ry * 0.5, -tilt), shade_col=MC['body_sh'])
    be = cv.new_mask(); cv.ellipse(be, R(30, ry * 0.35), rx * 0.5, ry * 0.5, -tilt); cv.part(be, MC['belly'])
    sn = cv.new_mask(); cv.capsule(sn, R(rx * 0.6, -ry * 0.1), R(rx + 40, ry * 0.05), 28, 12); cv.part(sn, MC['body'], L, 4)
    no = cv.new_mask(); cv.ellipse(no, R(rx + 46, ry * 0.02), 14, 11); cv.part(no, MC['nose'], L, 3)
    ex, ey = R(rx * 0.55, -ry * 0.38)
    e = cv.new_mask()
    if eyes == 'x':
        cv.capsule(e, (ex - 7, ey - 7), (ex + 7, ey + 7), 2.5); cv.capsule(e, (ex - 7, ey + 7), (ex + 7, ey - 7), 2.5)
        cv.part(e, MC['eye'])
    elif eyes == 'wide':
        cv.ellipse(e, (ex, ey), 9, 10); cv.part(e, MC['claw'], L, 2)
        pu = cv.new_mask(); cv.ellipse(pu, (ex + 2, ey), 4, 4); cv.part(pu, MC['eye'])
    elif eyes == 'shut':
        cv.capsule(e, (ex - 7, ey), (ex + 7, ey - 2), 2.2); cv.part(e, MC['eye'])
    else:
        cv.ellipse(e, (ex, ey), 5, 6); cv.part(e, MC['eye'])
    # front digging paws
    for k, off in ((0, -1), (1, 1)):
        ph = paws * off
        p0 = R(rx * 0.45, ry * 0.4)
        p1 = (p0[0] + 34 + 20 * ph, p0[1] + 34 - 30 * ph)
        pm = cv.new_mask(); cv.capsule(pm, p0, p1, 13, 17); cv.part(pm, MC['paw'] if k else shade(MC['paw'], 0.9), L, 4)
        for c in range(3):
            cm = cv.new_mask(); cv.capsule(cm, (p1[0] + 10, p1[1] - 8 + c * 8), (p1[0] + 26, p1[1] - 4 + c * 9), 3, 2)
            cv.part(cm, MC['claw'], L, 2)
    # moss tuft + flower on head
    hx, hy = R(-10, -ry + 6)
    mm = cv.new_mask()
    for i in range(6):
        cv.ellipse(mm, (hx - 40 + i * 16, hy - 4 - (i % 2) * 8), 16, 13)
    cv.part(mm, MC['moss'], MC['moss_dk'], 3)
    fm = cv.new_mask()
    for i in range(5):
        cv.ellipse(fm, pol((hx + 12, hy - 22), 9, i * 72), 7, 7)
    cv.part(fm, MC['flower'], L, 2)
    fc = cv.new_mask(); cv.ellipse(fc, (hx + 12, hy - 22), 5, 5); cv.part(fc, MC['flower_c'])
    if clip_ground:
        cv.rgba[int(GROUND * 2):, :, :] = 0
    if mound > 0:
        md = cv.new_mask(); cv.ellipse(md, (cx, GROUND + 6), 110 * mound + 30, 40 * mound + 10)
        md[int((GROUND + 18) * 2):, :] = 0
        cv.part(md, MC['dirt'], MC['dirt_dk'], 4)
    cv.outline(L, 6)
    return cv.image()


def mound_frame(phase):
    cv = Canvas(512, 512)
    L = MC['line']
    cx = 256 + 6 * math.sin(phase)
    md = cv.new_mask(); cv.ellipse(md, (cx, GROUND + 2), 80, 46 + 4 * math.cos(phase)); md[int((GROUND + 12) * 2):, :] = 0
    cv.part(md, MC['dirt'], MC['dirt_dk'], 4, shade_mask=cv.ellipse(cv.new_mask(), (cx - 20, GROUND + 6), 70, 20), shade_col=MC['dirt_dk'])
    mm = cv.new_mask()
    for i in range(5):
        cv.ellipse(mm, (cx - 44 + i * 22, GROUND - 40 - (i % 2) * 6 + 3 * math.sin(phase + i)), 16, 12)
    cv.part(mm, MC['moss'], MC['moss_dk'], 3)
    fm = cv.new_mask()
    for i in range(5):
        cv.ellipse(fm, pol((cx + 8, GROUND - 58), 8, i * 72 + phase * 30), 6, 6)
    cv.part(fm, MC['flower'], L, 2)
    for k in range(3):
        cl = cv.new_mask(); cv.ellipse(cl, (cx - 60 + k * 55 + 8 * math.sin(phase * 2 + k), GROUND - 4 - 6 * abs(math.sin(phase + k))), 8, 6)
        cv.part(cl, MC['dirt_dk'])
    cv.outline(L, 6)
    return cv.image()


def make_mole():
    f = 'enemies/moss-mole'
    pv = (250, GROUND)
    save_anim(f, 'moss-mole_dig', [mole(paws=1, eyes='shut'), mole(paws=-1, eyes='shut', body_y=2),
                                   mole(paws=1, eyes='shut', tilt=6), mole(paws=-1, eyes='shut', body_y=2, tilt=6)], [100] * 4, True, None, pv)
    save_anim(f, 'moss-mole_notice', [mole(eyes='wide', stretch=1.15), mole(eyes='wide', stretch=1.1)], [120, 160], False, None, pv)
    save_anim(f, 'moss-mole_burrow', [mole(body_y=20, eyes='shut', squash=1.1, clip_ground=True, mound=0.3),
                                      mole(body_y=60, eyes='shut', clip_ground=True, mound=0.6),
                                      mole(body_y=100, eyes='shut', clip_ground=True, mound=0.8),
                                      mound_frame(0)], [83] * 4, False, None, pv)
    save_anim(f, 'moss-mole_mound', [mound_frame(i * math.pi / 2) for i in range(4)], [125] * 4, True, None, pv)
    save_anim(f, 'moss-mole_emerge', [mole(body_y=40, stretch=1.3, paws=1, eyes='wide', clip_ground=True, mound=1.0),
                                      mole(body_y=-20, stretch=1.45, paws=1, eyes='wide'),
                                      mole(body_y=-30, stretch=1.25, paws=0.5, eyes='wide', tilt=-10),
                                      mole(body_y=-10, stretch=1.1, paws=0, eyes='wide', tilt=-20)], [67] * 4, False, None, pv)   # no loop: the mound of frame 0 must not fly with it
    save_anim(f, 'moss-mole_stunned', [mole(eyes='x', squash=1.2, tilt=-8), mole(eyes='x', squash=1.15, tilt=8)], [150, 150], True, None, pv)
    save_anim(f, 'moss-mole_hurt', [mole(eyes='shut', squash=1.15, tilt=-12)], [100], False, None, pv)


# ---------------------------------------------------------------- vfx
def puff_cloud(cv, center, r, fill, line, lw=4, n=7, seed=0, jag=0.35):
    rnd = random.Random(seed)
    m = cv.new_mask()
    cv.ellipse(m, center, r * 0.75, r * 0.6)
    for i in range(n):
        a = i / n * 2 * math.pi + rnd.uniform(-0.3, 0.3)
        p = (center[0] + math.cos(a) * r * 0.62, center[1] - math.sin(a) * r * 0.48)
        cv.ellipse(m, p, r * (0.42 + rnd.uniform(-jag, jag) * 0.3), r * (0.38 + rnd.uniform(-jag, jag) * 0.3))
    cv.part(m, fill, line, lw)
    return m


def make_vfx():
    cream, cline = hexc('#f7ecdc'), hexc('#8e7a86')
    # pop cloud (enemy death "pop")
    fr = []
    for i, (r, k) in enumerate([(40, 1), (80, 1), (105, 1), (115, 0.8), (100, 0.55), (70, 0.3)]):
        cv = Canvas(384, 384)
        if k >= 0.8:
            puff_cloud(cv, (192, 200), r, cream, cline, 5, seed=3 + i)
            hl = cv.new_mask(); cv.ellipse(hl, (170, 180), r * 0.35, r * 0.22); cv.part(hl, hexc('#ffffff'))
        else:
            rnd = random.Random(i)
            for j in range(6):
                a = j / 6 * 2 * math.pi + i
                puff_cloud(cv, (192 + math.cos(a) * 120 * (1.2 - k), 200 - math.sin(a) * 90 * (1.2 - k)), r * 0.45, cream, cline, 4, n=5, seed=j)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_pop-cloud', fr, [50, 50, 67, 67, 83, 100], False, None, (192, 200))
    # dust puffs (ground anchored)
    dust, dline = hexc('#d8c8b4'), hexc('#7d6a62')
    fr = []
    for i, (r, sp) in enumerate([(16, 10), (26, 26), (32, 44), (28, 58), (18, 66)]):
        cv = Canvas(256, 256)
        for s in (-1, 1):
            puff_cloud(cv, (128 + s * sp, 226 - r * 0.6 - i * 3), r, dust, dline, 3, n=5, seed=i * 2 + (s > 0))
        fr.append(cv.image())
    save_anim('vfx', 'vfx_dust', fr, [50, 50, 67, 67, 83], False, None, (128, 236))
    # stun stars (loop)
    fr = []
    for i in range(6):
        cv = Canvas(256, 256)
        for k in range(3):
            a = (i / 6 + k / 3) * 2 * math.pi
            p = (128 + math.cos(a) * 70, 128 + math.sin(a) * 20)
            s = 18 + 6 * math.sin(a)
            pts = [pol(p, s if j % 2 == 0 else s * 0.45, 90 + j * 36) for j in range(10)]
            m = cv.new_mask(); cv.poly(m, pts); cv.part(m, hexc('#ffe9a8'), hexc('#8b5a2b'), 3)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_stun-stars', fr, [83] * 6, True, None, (128, 128))
    # spore cloud of the toad exhale: 768 cell, pivot near the left bottom (code places it in front of the toad)
    sp, sline = hexc('#d8d49c'), hexc('#7f7a4a')
    fr = []
    for i, (r, spread) in enumerate([(55, 0.25), (85, 0.55), (105, 0.85), (110, 1.0), (108, 1.03), (102, 1.06), (95, 1.1)]):
        cv = Canvas(768, 768)
        for k in range(4):
            x = 120 + k * 130 * spread
            rr = r * (0.85 + 0.08 * k)
            puff_cloud(cv, (x, 700 - rr * 0.62 - (k % 2) * 26), rr, sp, sline, 4, seed=k + 10 * i)
        rnd = random.Random(i)
        for k in range(24):
            d = cv.new_mask(); cv.ellipse(d, (rnd.uniform(70, 110 + 440 * spread), rnd.uniform(520, 690)), 6, 6)
            cv.part(d, hexc('#b8a3c4'), sline, 2)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_spore-cloud', fr, [50, 50, 67, 83, 250, 250, 250], False, None, (80, 720))
    # spore puff over the mushrooms (windup tell)
    fr = []
    for i in range(4):
        cv = Canvas(256, 256)
        rnd = random.Random(i)
        for k in range(5):
            y = 200 - ((i * 20 + k * 37) % 150)
            d = cv.new_mask(); cv.ellipse(d, (128 + math.sin(i + k * 2) * 50, y), 9 + (k % 3) * 3, 9 + (k % 3) * 3)
            cv.part(d, hexc('#e6dcef'), hexc('#7a6a86'), 3)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_spore-puff', fr, [125] * 4, True, None, (128, 200))
    # dirt clods (mole)
    fr = []
    for i in range(5):
        cv = Canvas(256, 256)
        for k in range(5):
            a = math.radians(60 + k * 15)
            t = (i + 1) / 5
            x = 128 + math.cos(a) * 160 * t * (1 if k % 2 else -0.6)
            y = 236 - math.sin(a) * 260 * t + 220 * t * t
            d = cv.new_mask(); cv.ellipse(d, (x, y), 12 - k, 10 - k * 0.8); cv.part(d, MC['dirt'], MC['dirt_dk'], 3)
        fr.append(cv.image())
    save_anim('vfx', 'vfx_dirt', fr, [67] * 5, False, None, (128, 236))


# ---------------------------------------------------------------- props, HUD
def soft_glow(size, col):
    y, x = np.mgrid[0:size, 0:size]
    d = np.sqrt((x - size / 2) ** 2 + (y - size / 2) ** 2) / (size / 2)
    a = np.clip(1 - d, 0, 1) ** 2
    arr = np.zeros((size, size, 4), np.uint8)
    arr[..., :3] = col[:3]
    arr[..., 3] = (a * 255).astype(np.uint8)
    return Image.fromarray(arr, 'RGBA')


def make_props():
    gold, gline = hexc('#f2b84b'), hexc('#8a5a1c')
    cv = Canvas(160, 160)
    b = cv.new_mask(); cv.ellipse(b, (80, 100), 46, 38); cv.part(b, gold, gline, 4,
                                                                  shade_mask=cv.ellipse(cv.new_mask(), (80, 122), 46, 18), shade_col=hexc('#d9952f'))
    k = cv.new_mask(); cv.poly(k, [(80, 66), (52, 40), (62, 34), (80, 58), (98, 34), (108, 40)]); cv.part(k, hexc('#f7d27a'), gline, 3)
    s = cv.new_mask(); cv.ellipse(s, (66, 92), 12, 8); cv.part(s, hexc('#fff2c8'))
    cv.outline(hexc('#6e4614'), 4)
    save_sprite('props', 'provision', cv.image())
    save_sprite('props', 'glow', soft_glow(128, hexc('#ffd980')))
    save_sprite('props', 'white', Image.new('RGBA', (8, 8), (255, 255, 255, 255)))
    cv = Canvas(96, 96)
    t = cv.new_mask()
    for i in range(6):
        cv.ellipse(t, pol((48, 60), 16, i * 60), 14, 13)
    cv.ellipse(t, (48, 60), 20, 20)
    cv.part(t, hexc('#4d3531'), hexc('#2a1c1a'), 3, shade_mask=cv.ellipse(cv.new_mask(), (54, 70), 20, 12), shade_col=hexc('#3c2926'))
    cv.outline(hexc('#2a1c1a'), 3)
    save_sprite('props', 'truffle', cv.image())
    # elite garnish: a sprig of parsley; the mole's clod of earth
    cv = Canvas(128, 160)
    st = cv.new_mask(); cv.capsule(st, (64, 156), (64, 70), 6); cv.capsule(st, (64, 112), (36, 78), 5); cv.capsule(st, (64, 104), (94, 72), 5)
    cv.part(st, hexc('#6f9a3a'), hexc('#34501c'), 3)
    for cx, cy, r in ((64, 46, 24), (32, 64, 19), (97, 60, 19)):
        lf = cv.new_mask()
        for i in range(6):
            cv.ellipse(lf, pol((cx, cy), r * 0.62, i * 60 + 15), r * 0.55, r * 0.55)
        cv.ellipse(lf, (cx, cy), r * 0.7, r * 0.7)
        cv.part(lf, hexc('#8fc04a'), hexc('#34501c'), 3)
    cv.outline(hexc('#2a1c1a'), 5)
    save_sprite('props', 'garnish', cv.image())
    cv = Canvas(96, 96)
    cl = cv.new_mask()
    for i in range(6):
        cv.ellipse(cl, pol((48, 50), 17, i * 60 + 10), 15, 14)
    cv.ellipse(cl, (48, 50), 22, 21)
    cv.part(cl, hexc('#7a5a3c'), hexc('#3b2412'), 4, shade_mask=cv.ellipse(cv.new_mask(), (54, 62), 22, 12), shade_col=hexc('#5e4229'))
    ms = cv.new_mask(); cv.ellipse(ms, (40, 34), 14, 7); cv.part(ms, hexc('#97a23e'), hexc('#5d6a22'), 2)
    cv.outline(hexc('#2a1c1a'), 4)
    save_sprite('props', 'clod', cv.image())
    for i in range(2):
        cv = Canvas(48, 48)
        w = cv.new_mask(); cv.ellipse(w, (20, 18 if i else 22), 9, 5, 30 if i else -10); cv.ellipse(w, (28, 18 if i else 22), 9, 5, -30 if i else 10)
        cv.part(w, hexc('#e8eef2', 210), hexc('#5a6470'), 2)
        bd = cv.new_mask(); cv.ellipse(bd, (24, 26), 6, 5); cv.part(bd, hexc('#2c2a30'))
        save_sprite('props', f'fly_{i}', cv.image())
    cv = Canvas(64, 32)
    t = cv.new_mask(); cv.capsule(t, (8, 16), (56, 16), 8); cv.part(t, hexc('#e88a8a'), hexc('#7a3a3a'), 2)
    save_sprite('props', 'tongue', cv.image())


def make_hud():
    wood, wsh, wline = hexc('#c28758'), hexc('#9a6440'), hexc('#41241e')
    soup = hexc('#f08a24')
    # ladle frame: handle (soup trough, hollow) on the left, bowl on the right
    W, H = 520, 120
    cv = Canvas(W, H)
    hm = cv.new_mask(); cv.capsule(hm, (22, 60), (380, 60), 26, 30)
    bm = cv.new_mask(); cv.ellipse(bm, (440, 62), 66, 46)
    cv.part(hm, wood, wline, 5, shade_mask=cv.poly(cv.new_mask(), [(0, 70), (W, 70), (W, H), (0, H)]), shade_col=wsh)
    cv.part(bm, wood, wline, 5, shade_mask=cv.poly(cv.new_mask(), [(0, 76), (W, 76), (W, H), (0, H)]), shade_col=wsh)
    hole = cv.new_mask(); cv.ellipse(hole, (26, 60), 9, 9)
    cv.part(hole, hexc('#41241e'))
    cv.outline(wline, 4)
    img = cv.image()
    # punch the trough and the bowl interior so the soup fill shows through
    cut = Canvas(W, H)
    tm = cut.new_mask(); cut.capsule(tm, (52, 60), (392, 60), 15, 17)
    bi = cut.new_mask(); cut.ellipse(bi, (440, 58), 52, 32)
    cut.comp(np.maximum(tm, bi), (255, 255, 255, 255))
    a = np.array(img).astype(np.float32)
    k = np.array(cut.image())[..., 3:4].astype(np.float32) / 255
    a[..., 3:4] *= (1 - k)
    save_sprite('hud', 'ladle_frame', Image.fromarray(a.astype(np.uint8), 'RGBA'))
    # trough background (empty soup channel)
    bg = Canvas(W, H)
    bm2 = bg.new_mask(); bg.capsule(bm2, (52, 60), (392, 60), 16, 18); bg.ellipse(bm2, (440, 58), 54, 34)
    bg.comp(bm2, hexc('#5a3328'))
    save_sprite('hud', 'ladle_back', bg.image())
    # soup fill strip (stretched by code): a solid orange bar with a highlight
    sf = Canvas(256, 64)
    m = sf.new_mask(); sf.poly(m, [(0, 0), (256, 0), (256, 64), (0, 64)]); sf.comp(m, soup)
    hl = sf.new_mask(); sf.poly(hl, [(0, 12), (256, 12), (256, 22), (0, 22)]); sf.comp(hl, hexc('#ffc06a'))
    save_sprite('hud', 'soup_fill', sf.image())
    # picnic basket with checkered napkin
    for full in (True, False):
        cv = Canvas(128, 128)
        wick, wkline = hexc('#c9944f'), hexc('#5e3b1c')
        h = cv.new_mask(); cv.arc_band(h, (64, 66), 30, 38, 0, 180, taper=False); cv.part(h, wick, wkline, 3)
        b = cv.new_mask(); cv.poly(b, [(20, 62), (108, 62), (98, 112), (30, 112)])
        cv.part(b, wick, wkline, 4, shade_mask=cv.poly(cv.new_mask(), [(0, 92), (128, 92), (128, 128), (0, 128)]), shade_col=hexc('#a8763c'))
        for x in range(30, 100, 14):
            st = cv.new_mask(); cv.capsule(st, (x, 70), (x + 2, 106), 1.4); cv.part(st, hexc('#8d5f2d'))
        if full:
            n = cv.new_mask(); cv.poly(n, [(16, 64), (112, 64), (104, 44), (64, 34), (24, 44)])
            cv.part(n, hexc('#fff3e6'), hexc('#8a2e22'), 3)
            for i in range(4):
                for j in range(2):
                    sq = cv.new_mask(); x0, y0 = 26 + i * 22 + j * 11, 42 + j * 11
                    cv.poly(sq, [(x0, y0), (x0 + 10, y0), (x0 + 10, y0 + 10), (x0, y0 + 10)])
                    cv.comp(np.minimum(sq, n), hexc('#d94a3a'))
        cv.outline(hexc('#3b2412'), 4)
        img = cv.image()
        if not full:
            a = np.array(img).astype(np.float32)
            a[..., :3] = a[..., :3] * 0.45 + 40
            a[..., 3] *= 0.6
            img = Image.fromarray(a.astype(np.uint8), 'RGBA')
        save_sprite('hud', 'basket_full' if full else 'basket_empty', img)


# ---------------------------------------------------------------- room
CELLAR = [hexc(c) for c in ('#3e2442', '#4f2c4f', '#65345e', '#89466a', '#b9765f')]


def desat(c, k=0.6, dark=0.85):
    g = sum(c[:3]) / 3
    return tuple(int((g + (v - g) * k) * dark) for v in c[:3]) + (255,)


def make_room():
    # stone floor strip (gameplay layer, outlined); 200 px = 1 unit
    stone, ssh, sline, moss = hexc('#86845a'), hexc('#676646'), hexc('#3a3326'), hexc('#97a23e')
    W, H = 1024, 512
    cv = Canvas(W, H)
    rnd = random.Random(7)
    for row in range(4):
        x = -rnd.randint(0, 80)
        y0 = 16 + row * 124
        while x < W:
            w = rnd.randint(150, 230)
            m = cv.new_mask(); cv.poly(m, [(x + 6, y0), (x + w - 6, y0), (x + w - 4, y0 + 116), (x + 4, y0 + 116)])
            k = 1.0 - row * 0.08
            cv.part(m, shade(stone, k), sline, 4, shade_mask=cv.poly(cv.new_mask(), [(x, y0 + 84), (x + w, y0 + 84), (x + w, y0 + 120), (x, y0 + 120)]), shade_col=shade(ssh, k))
            x += w
    # moss drips on top
    for i in range(7):
        x = rnd.randint(40, W - 80)
        m = cv.new_mask(); cv.capsule(m, (x, 16), (x + rnd.randint(40, 90), 16), 12)
        for d in range(rnd.randint(1, 3)):
            dx = x + rnd.randint(4, 60); cv.capsule(m, (dx, 16), (dx, 16 + rnd.randint(18, 44)), 7, 5)
        cv.part(m, moss, hexc('#5d6a1f'), 3)
    save_sprite('room', 'floor', cv.image())
    # wooden shelf plank (one-way platform)
    wood, wsh, wline = hexc('#ad7442'), hexc('#82522c'), hexc('#3f2416')
    cv = Canvas(1024, 96)
    m = cv.new_mask(); cv.poly(m, [(4, 14), (1020, 14), (1020, 70), (4, 70)])
    cv.part(m, wood, wline, 5, shade_mask=cv.poly(cv.new_mask(), [(0, 52), (1024, 52), (1024, 80), (0, 80)]), shade_col=wsh)
    for x in (180, 520, 860):
        g = cv.new_mask(); cv.capsule(g, (x, 30), (x + 60, 30), 2.5); cv.part(g, wsh)
    for i in range(4):
        x = rnd.randint(30, 950)
        mm = cv.new_mask(); cv.capsule(mm, (x, 16), (x + 50, 16), 10); cv.capsule(mm, (x + 20, 16), (x + 20, 50), 6, 4)
        cv.part(mm, moss, hexc('#5d6a1f'), 3)
    save_sprite('room', 'shelf', cv.image())
    # shelf post
    cv = Canvas(64, 512)
    m = cv.new_mask(); cv.poly(m, [(12, 0), (52, 0), (52, 512), (12, 512)]); cv.part(m, wsh, wline, 4)
    save_sprite('room', 'post', cv.image())
    # stone ledge block
    cv = Canvas(512, 256)
    for i, x in enumerate((8, 176, 344)):
        m = cv.new_mask(); cv.poly(m, [(x, 14), (x + 160, 14), (x + 160, 120), (x, 120)])
        cv.part(m, stone, sline, 4, shade_mask=cv.poly(cv.new_mask(), [(0, 96), (512, 96), (512, 130), (0, 130)]), shade_col=ssh)
        m = cv.new_mask(); cv.poly(m, [(x + 80, 128), (x + 240 if i < 2 else 504, 128), (x + 240 if i < 2 else 504, 240), (x + 80, 240)])
        cv.part(m, shade(stone, 0.9), sline, 4)
    mm = cv.new_mask(); cv.capsule(mm, (60, 16), (200, 16), 12); cv.capsule(mm, (120, 16), (120, 70), 8, 5); cv.part(mm, moss, hexc('#5d6a1f'), 3)
    save_sprite('room', 'ledge', cv.image())
    # door gate (locked): bars in an arch
    cv = Canvas(256, 512)
    a = cv.new_mask(); cv.poly(a, [(0, 512), (0, 120), (40, 40), (128, 10), (216, 40), (256, 120), (256, 512)])
    cv.part(a, hexc('#8c8a64'), sline, 4)
    i = cv.new_mask(); cv.poly(i, [(40, 512), (40, 140), (70, 80), (128, 60), (186, 80), (216, 140), (216, 512)]); cv.part(i, hexc('#241826'))
    for x in range(60, 210, 34):
        b = cv.new_mask(); cv.capsule(b, (x, 90), (x, 500), 8); cv.part(b, hexc('#6a5560'), sline, 3)
    b = cv.new_mask(); cv.capsule(b, (44, 260), (212, 260), 9); cv.part(b, hexc('#6a5560'), sline, 3)
    save_sprite('room', 'gate', cv.image())
    # back wall (no outline, ~40% less saturated): arches, shelves with jar silhouettes, giant mushrooms
    W, H = 2048, 1024
    img = Image.new('RGBA', (W, H), desat(CELLAR[1], 0.6, 0.95))
    cv = Canvas(W, H)
    for x in range(-100, W, 360):
        m = cv.new_mask(); cv.poly(m, [(x + 30, H), (x + 30, 380), (x + 90, 260), (x + 180, 220), (x + 270, 260), (x + 330, 380), (x + 330, H)])
        cv.comp(m, desat(CELLAR[0], 0.6, 0.95))
    for gx, gw, gh in ((420, 120, 620), (1380, 140, 700), (1820, 90, 480)):
        st = cv.new_mask(); cv.poly(st, [(gx - gw * 0.25, H), (gx - gw * 0.18, H - gh), (gx + gw * 0.18, H - gh), (gx + gw * 0.25, H)])
        cv.comp(st, desat(CELLAR[2], 0.6, 0.9))
        cap = cv.new_mask(); cv.ellipse(cap, (gx, H - gh), gw * 1.4, gw * 0.75); cv.poly(cap, [(gx - gw * 1.4, H - gh), (gx + gw * 1.4, H - gh), (gx + gw * 1.2, H - gh + 40), (gx - gw * 1.2, H - gh + 40)])
        cv.comp(cap, desat(CELLAR[3], 0.6, 0.9))
        for k in range(4):
            sp = cv.new_mask(); cv.ellipse(sp, (gx - gw * 0.8 + k * gw * 0.5, H - gh - gw * 0.35 + (k % 2) * 20), gw * 0.16, gw * 0.1)
            cv.comp(sp, desat(CELLAR[4], 0.6, 0.85))
    for sx, sy in ((700, 470), (980, 650), (60, 560)):
        sh = cv.new_mask(); cv.poly(sh, [(sx, sy), (sx + 300, sy), (sx + 300, sy + 16), (sx, sy + 16)]); cv.comp(sh, desat(CELLAR[2], 0.6, 0.9))
        for j in range(4):
            jx = sx + 20 + j * 70
            jm = cv.new_mask(); cv.poly(jm, [(jx, sy), (jx + 50, sy), (jx + 50, sy - 70), (jx + 40, sy - 84), (jx + 10, sy - 84), (jx, sy - 70)])
            cv.comp(jm, desat(CELLAR[3 if j % 2 else 4], 0.6, 0.8))
    wall = cv.image().resize((W, H))
    img.alpha_composite(wall)
    save_sprite('room', 'wall', img.convert('RGB').convert('RGBA'))
    # far parallax silhouettes: dark flat arches
    cv = Canvas(2048, 1024)
    for x in range(-60, 2048, 300):
        m = cv.new_mask(); cv.poly(m, [(x, 1024), (x, 300), (x + 40, 240), (x + 120, 200), (x + 200, 240), (x + 240, 300), (x + 240, 1024)])
        cv.comp(m, hexc('#2c1a30'))
    save_sprite('room', 'far', cv.image())


def make_room_wall():
    """One non-repeating back wall for the whole arena (24 x 14.6 units at half resolution, shown at x2).
    No outline, ~40% less saturated than the gameplay layer; arches, jar shelves and giant mushrooms."""
    W, H = 2400, 1460
    rnd = random.Random(11)
    img = Image.new('RGBA', (W, H), desat(CELLAR[1], 0.6, 0.95))
    cv = Canvas(W, H)
    for x in range(-60, W, 300):
        top = 300 + rnd.randint(-40, 40)
        m = cv.new_mask(); cv.poly(m, [(x + 25, H), (x + 25, top + 110), (x + 70, top + 30), (x + 150, top), (x + 230, top + 30), (x + 275, top + 110), (x + 275, H)])
        cv.comp(m, desat(CELLAR[0], 0.6, 0.95))
    for gx, gw, gh in ((330, 120, 900), (900, 90, 620), (1500, 150, 1020), (2050, 100, 760), (1180, 70, 430)):
        st = cv.new_mask(); cv.poly(st, [(gx - gw * 0.25, H), (gx - gw * 0.17, H - gh), (gx + gw * 0.17, H - gh), (gx + gw * 0.25, H)])
        cv.comp(st, desat(CELLAR[2], 0.6, 0.9))
        cap = cv.new_mask(); cv.ellipse(cap, (gx, H - gh), gw * 1.45, gw * 0.72)
        cv.comp(cap, desat(CELLAR[3], 0.6, 0.9))
        for k in range(4):
            sp = cv.new_mask(); cv.ellipse(sp, (gx - gw * 0.8 + k * gw * 0.52, H - gh - gw * 0.3 + (k % 2) * 22), gw * 0.15, gw * 0.09)
            cv.comp(sp, desat(CELLAR[4], 0.6, 0.85))
    for sx, sy, n in ((560, 700, 4), (1180, 560, 3), (1700, 820, 5), (80, 380, 3), (1900, 420, 4), (700, 1080, 3), (1250, 960, 4)):
        sh = cv.new_mask(); cv.poly(sh, [(sx, sy), (sx + n * 70 + 20, sy), (sx + n * 70 + 20, sy + 14), (sx, sy + 14)]); cv.comp(sh, desat(CELLAR[2], 0.6, 0.9))
        for j in range(n):
            jx = sx + 16 + j * 70; jh = rnd.randint(60, 90)
            jm = cv.new_mask(); cv.poly(jm, [(jx, sy), (jx + 48, sy), (jx + 48, sy - jh + 14), (jx + 38, sy - jh), (jx + 10, sy - jh), (jx, sy - jh + 14)])
            cv.comp(jm, desat(CELLAR[3 + (j + n) % 2], 0.6, 0.8))
    img.alpha_composite(cv.image())
    save_sprite('room', 'wall_room', img)


if __name__ == '__main__':
    if want('tim'):
        make_tim()
    if want('slime_toad'):
        make_slime_toad()
    if want('mole'):
        make_mole()
    if want('vfx'):
        make_vfx()
    if want('props'):
        make_props()
    if want('hud'):
        make_hud()
    if want('room'):
        make_room()
    if want('room') or want('wall'):
        make_room_wall()
