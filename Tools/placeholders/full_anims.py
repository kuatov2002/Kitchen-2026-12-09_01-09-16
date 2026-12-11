"""Placeholder animations of 1.0: the beasts of the garden and the King's own game, the Sundew matriarch, the Glutton King, effects.
Same format and pen as ea_anims.py. Run: python Tools/placeholders/full_anims.py [group ...]; every run ends with Recordings/game/full/placeholders.png."""
import glob
import json
import math
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import demo_anims as da  # noqa: E402
import make_placeholders as mp  # noqa: E402
from demo_anims import Pen, save, want  # noqa: E402
from draw import hexc  # noqa: E402
import ea_anims as ea  # noqa: E402
import tim  # noqa: E402
from draw import pol  # noqa: E402
from ea_anims import D, DEEP, LUNGE, bent  # noqa: E402
from game_fx import recolour  # noqa: E402
from make_placeholders import GR, OUT  # noqa: E402

TAU = 2 * math.pi


# ---------------------------------------------------------------- beasts made of other beasts: another colour, another girth
def derive(new, src, tint=None, sx=1.0, sy=1.0, pad=0, extra=None):
    """Every animation of a beast (approved or placeholder) as another one: recoloured, fattened around its feet."""
    done = {}
    for f in sorted(glob.glob(os.path.join(GR, 'enemies', src, '*__approved.json'))) + sorted(glob.glob(os.path.join(OUT, 'enemies', src, '*__placeholder.json'))):
        m = json.load(open(f, encoding='utf-8')); end = m['name'].split('_', 1)[1]
        if end in done:
            continue
        c = m['cell_size'][0]; im = Image.open(os.path.join(os.path.dirname(f), m['sheet'])).convert('RGBA')
        pv = (m['pivot']['x_px'] + pad, m['pivot']['y_px_from_top'] + pad); out = []
        for i in range(im.size[0] // c):
            b = Image.new('RGBA', (c + 2 * pad,) * 2); b.paste(im.crop((i * c, 0, i * c + c, c)), (pad, pad))
            if tint:
                b = recolour(b, *tint)
            out.append(bent(b, pv, 0, sx, sy) if (sx, sy) != (1, 1) else b)
        done[end] = (out, m['frame_ms'], pv)
        save('enemies/' + new, f'{new}_{end}', out, m['frame_ms'], m['loop'], pv, m.get('hit_frame'))
    for end, (frm, pick, ms, loop, bend) in (extra or {}).items():
        fr, _, pv = done[frm]
        save('enemies/' + new, f'{new}_{end}', [bent(fr[i], pv, **bend[k]) for k, i in enumerate(pick)], ms, loop, pv)


# ---------------------------------------------------------------- Tim with the pepper mill and the pizza peel
def mill(cv, hand, ang, edge=-1):
    """120 px of turned wood held by its waist, the mouth looks along ang."""
    L, at = tim.C['line'], ea._at(hand, ang, edge)
    b = cv.new_mask(); cv.poly(b, [at(-40, -15), at(-18, -20), at(6, -11), at(34, -19), at(60, -22), at(60, 22), at(34, 19), at(6, 11), at(-18, 20), at(-40, 15)]); cv.part(b, hexc('#6b4630'), L, 4)
    for k in (-18, 34):
        r = cv.new_mask(); cv.capsule(r, at(k, -17), at(k, 17), 3); cv.part(r, hexc('#8a6040'))
    m = cv.new_mask(); cv.capsule(m, at(62, -16), at(62, 16), 6); cv.part(m, hexc('#c9a04a'), L, 4)
    c = cv.new_mask(); cv.capsule(c, at(-46, 0), at(-58, 0), 6); cv.capsule(c, at(-58, 0), at(-60, 16), 5); cv.part(c, hexc('#c9a04a'), L, 4)


def peel(cv, hand, ang, edge=-1):
    """160 px: a pole and a flat blade with round corners."""
    L, at = tim.C['line'], ea._at(hand, ang, edge)
    h = cv.new_mask(); cv.capsule(h, at(-26, 0), at(84, 0), 7, 7); cv.part(h, hexc('#8a5a34'), L, 4)
    b = cv.new_mask(); cv.poly(b, [at(74, -12), at(92, -28), at(126, -30), at(140, -18), at(140, 18), at(126, 30), at(92, 28), at(74, 12)]); cv.part(b, hexc('#d9ab6c'), L, 4)
    g = cv.new_mask(); cv.capsule(g, at(92, 6), at(130, 8), 2.5); cv.part(g, hexc('#b98a4c'))


def mill_attacks():
    a = ea.siphon_attacks(); out = {k: a[k] for k in ('attack-1', 'attack-2', 'attack-3')}
    aim = dict(armF=(-8, 4), pan=('hand', 2), armB=(-50, 0))
    out['spray'] = ([D(x=244 + 2 * k, lean=-4 + 2 * k, eyes='wide' if k else 'open', **aim, **LUNGE) for k in (0, 1)], [60, 60], None)
    back = D(x=250, lean=-14, armF=(40, 80), pan=('hand', 70), armB=(-30, 30), eyes='closed', mouth='o')
    out['throw'] = ([back, D(x=244, lean=20, armF=(-20, 0), pan=('hand', -6), armB=(-70, -20), eyes='closed', **DEEP), D(x=246, lean=8, **aim, **LUNGE), D(lean=6, armB=(-100, -70), **ea.HELD)], [120, 100, 100, 80], 1)
    return out


def peel_attacks():
    a = ea.pin_attacks()
    low = dict(armF=(-70, -20), pan=('hand', -14), armB=(-100, -40))
    return {'attack-1': (a['attack-2'][0], [60, 50, 50, 66, 74, 80], 2), 'attack-2': (a['attack-4'][0], [67, 60, 80, 93], 1), 'attack-3': (a['attack-1'][0], [83, 100, 50, 67, 83, 100], 2),
            'throw': ([D(x=244, lean=26, **low, **DEEP), D(x=246, lean=10, armF=(-10, 20), pan=('hand', 24), armB=(-30, 20), **LUNGE), D(x=248, lean=-10, armF=(60, 100), pan=('hand', 100), armB=(40, 90), eyes='wide'),
                       D(x=240, lean=22, armF=(0, -6), pan=('hand', -14), armB=(-30, -10), **LUNGE), D(x=246, lean=10, armB=(-110, -90), **da.SHOULDER)], [70, 80, 100, 100, 80], 3)}


def make_weapon(name, painter, carry, attacks):
    """make_tim knows that a pose without a hit frame may loop: the spray does."""
    keep = ea.save
    ea.save = lambda f, n, fr, ms, loop, pv, hit=None, *a: keep(f, n, fr, ms, loop or n.endswith('spray'), pv, hit, *a)
    try:
        ea.make_tim(name, painter, carry, attacks)
    finally:
        ea.save = keep


# ---------------------------------------------------------------- the garden
LEAF, LEAF_DK, LEAF_LT, STEM, BOTTLE = '#7fa84a', '#587a38', '#b4c95e', '#5d8a44', '#24361f'


def flytrap(jaw=0.2, dy=0, rot=0, sx=1, sy=1, eyes='half', lean=0.0, sway=0.0):
    """320 px: a jaw of two leaves on a short stalk among broad leaves. jaw 0 shut .. 1 wide."""
    p = Pen(704, (300, 640), BOTTLE)
    for a, s in ((150, 1.0), (28, 1.0), (112, 0.7), (62, 0.7)):
        with p.at(0, 14, a + 3 * sway, s, s):
            f = p.put(p.poly([(0, -20), (60, -34), (126, -8), (150, 12), (118, 24), (58, 26), (0, 18)]), LEAF_DK); p.stroke([(10, 0), (130, 8)], 3, LEAF_LT, clip=f)
    top = (34 * lean + 12 * sway, 128 + dy)
    p.put(p.tube([(0, 0, 24), (-16 + 10 * lean, 60, 18), (*top, 20)]), STEM)
    with p.at(top[0], top[1], rot + 10 * sway, sx, sy):
        o = 46 * jaw
        for s, col in ((1, LEAF), (-1, LEAF)):
            with p.at(0, 0, s * o):
                for i in range(5):                                  # teeth: long pale bristles
                    x = 44 + i * 30; p.put(p.poly([(x - 6, s * 2), (x + 8, s * 2), (x + 6, -s * (26 - 3 * i))]), '#fff8e0', 3)
                m = p.put(p.poly([(-34, 0), (-20, s * 52), (46, s * 86), (124, s * 70), (174, s * 16), (166, s * 2), (40, -s * 2)]), col)
                p.put(p.poly([(-10, s * 2), (40, s * 22), (120, s * 24), (166, s * 4)]), '#e8c547', clip=m)
                for x, y in ((20, 46), (70, 60), (116, 48)):
                    p.put(p.ell(x, s * y, 9, 7), LEAF_LT, clip=m)
                if s > 0:
                    p.eye(40, 92, 20, eyes, (0.3, -0.1), LEAF_DK, bulge=True); p.eye(84, 92, 16, eyes, (0.3, -0.1), LEAF_DK, bulge=True)
    return p.image()


def make_flytrap():
    def S(e, f, ms, loop=False):
        save('enemies/flytrap', 'flytrap_' + e, f, ms, loop, (300, 640))
    S('idle', [flytrap(0.06, sway=k, dy=4 * k) for k in (0, 1, 0, -1)], [190] * 4, True)
    S('notice', [flytrap(0.4, dy=14, sy=1.08, eyes='wide'), flytrap(0.25, eyes='wide')], [100, 140])
    S('windup', [flytrap(0.7, lean=-0.8, eyes='angry', rot=10), flytrap(1.05, lean=-1.2, eyes='angry', rot=16, sy=1.06)], [140, 460])
    S('snap', [flytrap(0.0, lean=1.6, rot=-16, sx=1.16, sy=0.9, eyes='angry'), flytrap(0.0, lean=1.3, rot=-10, eyes='shut')], [80, 160])
    S('chew', [flytrap(0.12, lean=0.5, eyes='shut', sx=1 + 0.05 * k, sy=1 - 0.06 * k) for k in (1, -1)], [150, 150], True)
    S('hurt', [flytrap(0.5, lean=-1, rot=20, eyes='x')], [100])


def wasp(wing=0.0, dy=0, rot=0, sx=1, sy=1, eyes='angry', sting=1.0, mouth=False, legs=0.0):
    """200 px long: a fat belly with olive stripes, a long dark sting. Hangs over the pivot: it flies."""
    p = Pen(576, (288, 400), '#33291c')
    with p.at(0, 64 + dy, rot, sx, sy):
        for x, s in ((-6, 0.82), (14, 1.0)):
            with p.at(x, 40, 50 + 42 * wing, s, s):
                w = p.put(p.hull((0, 6, 9), (6, 84, 26)), '#eef2ea'); p.stroke([(2, 14), (6, 92)], 2.4, '#b9c4b4', clip=w)
        p.put(p.poly([(-96, -14), (-96, 10), (-96 - 46 * sting, -10)]), '#4a3a2a')
        for x in (6, 28, 50):
            p.stroke([(x, -26), (x - 8 + 10 * legs, -52)], 4, '#4a3a2a')
        b = p.put(p.hull((-58, 0, 46), (-14, 4, 48), (-94, -2, 22)), '#e8c547')
        for x in (-88, -56, -22):
            p.put(p.poly([(x - 10, -60), (x + 8, -60), (x + 12, 60), (x - 6, 60)]), '#5a4a26', clip=b)
        p.put(p.ell(-50, -44, 70, 18), '#c39a34', clip=b)
        p.put(p.hull((30, 10, 30), (38, 8, 28)), '#8a6a34')
        p.put(p.hull((70, 18, 34), (80, 12, 28)), '#e8c547')
        for x in (76, 94):
            p.stroke([(x, 46), (x + 8, 74), (x + 26, 80)], 4, '#4a3a2a')
        p.eye(98, 24, 13, eyes, (0.35, 0), '#c39a34'); p.eye(70, 26, 17, eyes, (0.35, 0), '#c39a34')
        if mouth:
            p.put(p.ell(94, -4, 9, 8), '#6b2f2a', 3)
        else:
            p.stroke([(80, -6), (102, -2)], 3)
    return p.image()


def make_wasp():
    def S(e, f, ms, loop=False):
        save('enemies/pepper-wasp', 'pepper-wasp_' + e, f, ms, loop, (288, 400))
    S('idle', [wasp(wing=w, dy=4 * w, eyes='half', legs=w) for w in (1, 0, -1, 0)], [80] * 4, True)
    S('fly', [wasp(wing=w, dy=4 * w) for w in (1, 0, -1, 0)], [45] * 4, True)
    S('notice', [wasp(1, dy=12, eyes='wide', mouth=True), wasp(0, eyes='wide')], [110, 140])
    S('windup', [wasp(w, rot=30, sting=1.3, dy=10, sx=0.94, sy=1.08) for w in (1, -1)], [50, 50], True)
    S('dive', [wasp(0.9, rot=-128, sting=1.5, sx=1.12, sy=0.9)], [100])
    S('stuck', [wasp(w, rot=64, dy=10, eyes='x', mouth=True, sting=0.4) for w in (1, -1)], [60, 60], True)
    S('hurt', [wasp(1, rot=24, eyes='shut', mouth=True)], [100])


def spider(dy=0, rot=0, sx=1, sy=1, legs=0.0, eyes='angry', mouth=False, up=False, about=(0, 60), curl=0.0):
    """230 px: an ordinary spider with a round ginger belly; legs: phase of the walk; up: on its back."""
    p = Pen(704, (352, 560), '#3a241c')
    with p.at(0, dy, 180 if up else rot, sx, sy, about):
        for side in (-1, 1):
            for i in range(4):
                x = side * (26 + 8 * i); k = math.sin(legs * TAU + i * 1.6 + (0 if side > 0 else 2)) * 12
                knee = (x + side * (48 + 12 * i) * (1 - 0.4 * curl), 108 - 12 * i + k + 14 * curl); foot = (x + side * (70 + 22 * i) * (1 - 0.6 * curl), 4 + max(0, k) + 70 * curl)
                p.put(p.tube([(x, 62, 8), (*knee, 8), (*foot, 6)]), '#7a4a34')
        b = p.put(p.hull((-30, 84, 60), (10, 80, 50)), '#d9822f')
        for a in (-60, -30, 2, 34):
            p.stroke([(a - 10, 146), (a - 20, 84), (a - 8, 22)], 4, '#b5622a', clip=b)
        p.put(p.ell(-12, 26, 70, 18), '#b5622a', clip=b)
        p.put(p.hull((62, 64, 34), (74, 58, 28)), '#8a5238')
        for x, y, r in ((52, 88, 9), (92, 86, 8)):
            p.eye(x, y, r, eyes if eyes != 'angry' else 'open', (0.3, 0), '#7a4a34')
        p.eye(86, 66, 13, eyes, (0.3, 0), '#7a4a34'); p.eye(60, 66, 17, eyes, (0.3, 0), '#7a4a34')
        for x in (70, 88):
            p.put(p.poly([(x - 5, 40), (x + 6, 40), (x + 2, 24 if not mouth else 14)]), '#fff8ee', 3)
    return p.image()


def make_spider():
    def S(e, f, ms, loop=False):
        save('enemies/pumpkin-spider', 'pumpkin-spider_' + e, f, ms, loop, (352, 560))
    S('idle', [spider(sy=1 + 0.02 * k, eyes='half') for k in (0, 1, 0, -1)], [170] * 4, True)
    S('hang', [spider(up=True, legs=0.1 * k, eyes='half', curl=0.5) for k in (0, 1, 2, 1)], [160] * 4, True)
    S('walk', [spider(legs=k / 4, dy=3 * (k % 2)) for k in range(4)], [80] * 4, True)
    S('notice', [spider(dy=14, sy=1.1, eyes='wide'), spider(eyes='wide')], [110, 140])
    S('windup', [spider(sy=0.86, sx=1.06, rot=8), spider(sy=0.8, sx=1.1, rot=14, mouth=True)], [140, 520])
    S('spit', [spider(rot=-12, sx=1.1, mouth=True), spider(rot=-4)], [120, 260])
    S('drop', [spider(up=True, sy=1.16, sx=0.92, curl=1.0), spider(up=True, sy=1.1, sx=0.95, curl=0.9)], [70, 70], True)
    S('back', [spider(up=True, legs=0.25 * k, eyes='x', mouth=True) for k in (0, 1, 2, 3)], [90] * 4, True)
    S('hurt', [spider(rot=16, eyes='shut', mouth=True)], [100])


def make_thorn_mole():
    """The moss mole of the garden: green back with thorns, dark soil."""
    old, old_save = dict(mp.MC), mp.save_anim
    mp.MC.update({k: hexc(v) for k, v in dict(body='#7d8a4c', body_sh='#5f6c3a', belly='#cfc98e', nose='#b5764a', paw='#c9a06a', moss='#b4c95e', moss_dk='#587a38', flower='#f2eee2', flower_c='#e8c547', line='#2c331c', dirt='#6b5236', dirt_dk='#4c3a28').items()})
    mp.save_anim = lambda f, n, *a, **k: old_save(f.replace('moss-mole', 'thorn-mole'), n.replace('moss-mole', 'thorn-mole'), *a, **k)
    try:
        mp.make_mole()
    finally:
        mp.MC.clear(); mp.MC.update(old); mp.save_anim = old_save


# ---------------------------------------------------------------- the Sundew matriarch: 100 px = 1 unit, rooted at the pivot
def sundew(head=(150, 440), jaw=0.15, rot=0, eyes='angry', arms=0.0, phase=0.0, sag=0.0, drops=1.0, sy=1.0, whip=None, full=0.0):
    """head: where the head hangs; jaw 0..1; arms: feelers -1 folded .. 1 spread; whip: a feeler along the floor up to this x."""
    p = Pen(1408, (704, 1300), BOTTLE, 6, 7)
    with p.at(0, 0, 0, 1, sy):
        for a, s in ((158, 1.15), (22, 1.15), (136, 0.9), (44, 0.9)):       # the rosette
            with p.at(0, 20, a, s, s):
                f = p.put(p.poly([(0, -50), (120, -64), (240, -24), (292, 10), (230, 44), (110, 54), (0, 40)]), LEAF_DK); p.stroke([(20, 0), (250, 8)], 5, LEAF_LT, clip=f)
        for i, (a, n) in enumerate(((148, 300), (118, 330), (62, 330), (34, 300))):
            b = a + (a - 90) * 0.35 * arms + 5 * math.sin(phase + i); r = n * (1 - 0.25 * sag); x, y = math.cos(math.radians(b)) * r, 60 + math.sin(math.radians(b)) * r * (1 - 0.4 * sag)
            p.put(p.tube([(0, 50, 26), (x * 0.5 - 20 * math.sin(phase), y * 0.62, 18), (x, y, 12)]), STEM)
            for k in range(3):
                t = 0.6 + 0.2 * k; q = (x * t, 50 + (y - 50) * (t ** 0.8)); p.stroke([q, (q[0] + (20 if x > 0 else -20), q[1] + 24)], 5, LEAF_DK); p.put(p.ell(q[0] + (24 if x > 0 else -24), q[1] + 30, 10 * drops + 2), '#e0a030')
            p.put(p.ell(x, y + 6, 24 * drops + 4, 26 * drops + 4), '#e0a030'); p.put(p.ell(x - 6, y + 14, 7 * drops, 7 * drops), '#fbe3a0', 0)
        if whip is not None:
            p.put(p.tube([(0, 60, 26), (whip * 0.3, 34, 22), (whip * 0.7, 26, 18), (whip, 34, 14)]), STEM); p.put(p.ell(whip, 38, 28), '#e0a030')
        hx, hy = head
        p.put(p.tube([(0, 30, 62), (-40, hy * 0.4, 46), (hx * 0.3 - 30, hy * 0.8, 40), (hx, hy, 44)]), STEM)
        if full:
            p.put(p.ell(hx * 0.12 - 24, hy * 0.55, 60 + 26 * full, 70 + 26 * full), STEM)
        with p.at(hx, hy, rot):
            o = 40 * jaw
            for i in range(9):                                               # a mane of sticky hairs
                a = math.radians(60 + i * 30); q = (math.cos(a) * 168 - 10, math.sin(a) * 150); p.stroke([(math.cos(a) * 90, math.sin(a) * 80), q], 8, LEAF_DK); p.put(p.ell(*q, 17 * drops + 2), '#e0a030')
            for s in (-1, 1):
                with p.at(0, 0, s * o):
                    for i in range(5):
                        x = 30 + i * 34; p.put(p.poly([(x - 10, s * 4), (x + 12, s * 4), (x + 6, -s * 36)]), '#fff8e0', 4)
                    m = p.put(p.poly([(-100, 0), (-84, s * 84), (10, s * 122), (120, s * 98), (206, s * 26), (196, s * 4), (40, -s * 4)]), LEAF)
                    p.put(p.poly([(-60, s * 4), (40, s * 30), (140, s * 32), (196, s * 6)]), '#e8c547', clip=m)
                    for x, y in ((-40, 60), (20, 84), (90, 72)):
                        p.put(p.ell(x, s * y, 14, 10), LEAF_LT, clip=m)
                    if s > 0:
                        p.eye(16, 126, 30, eyes, (0.35, -0.1), LEAF_DK, bulge=True); p.eye(82, 120, 24, eyes, (0.35, -0.1), LEAF_DK, bulge=True)
    return p.image(floor=True)


def make_sundew():
    def S(e, f, ms, loop=False):
        save('bosses/sundew-matriarch', 'sundew-matriarch_' + e, f, ms, loop, (704, 1300), None, 2.0)
    S('idle', [sundew((150 + 10 * math.sin(k * TAU / 6), 440 + 8 * math.cos(k * TAU / 6)), phase=k * TAU / 6) for k in range(6)], [150] * 6, True)
    S('react', [sundew((60, 540), 0.8, 30, 'wide', 1.0, sy=1.05), sundew((90, 520), 1.0, 24, 'angry', 1.2), sundew((90, 520), 0.9, 20, 'angry', 1.2, 1.0)], [140, 160, 160])
    S('drip-windup', [sundew((60, 500), 0.2, 16, 'angry', 0.6, drops=1.3), sundew((50, 520), 0.3, 22, 'angry', 1.1, drops=1.75)], [160, 640])
    S('whip-windup', [sundew((90, 470), 0.2, 8, 'angry', whip=-180), sundew((70, 480), 0.2, 12, 'angry', whip=-360)], [160, 640])
    S('whip', [sundew((190, 400), 0.4, -10, 'angry', whip=340), sundew((210, 390), 0.4, -12, 'angry', whip=600), sundew((200, 400), 0.3, -10, 'angry', whip=560)], [60, 80, 260])
    S('spent', [sundew((190, 330 + 10 * k), 0.4, -24, 'half', -0.6, sag=0.6, drops=0.6) for k in (0, 1)], [220, 220], True)
    S('call', [sundew((40, 560), 0.9, 62, 'shut', 0.8), sundew((40, 560), 0.1, 62, 'shut', 0.9), sundew((40, 560), 1.0, 62, 'shut', 0.8)], [130, 110, 130], True)
    S('lunge-windup', [sundew((20, 500), 0.7, 20, 'angry', 0.6), sundew((-40, 520), 1.1, 26, 'angry', 1.0)], [180, 720])
    S('stuck', [sundew((440, 96 + 6 * k), 0.1, -78, 'x', -0.4, sag=0.5) for k in (0, 1)], [160, 160], True)
    S('eat', [sundew((120, 420), 0.0, 8, 'shut', full=1.0 + 0.2 * k, sy=1 - 0.01 * k) for k in (0, 1, 2, 1)], [110] * 4, True)
    S('dazed', [sundew((150 + 26 * k, 340), 0.5, -14 + 8 * k, 'x', -0.5, sag=0.7) for k in (-1, 1)], [180, 180], True)
    S('hurt', [sundew((110, 450), 0.6, 20, 'shut', 0.4)], [100])
    S('death', [sundew((170, 300), 0.5, -30, 'x', -0.6, sag=0.8, drops=0.5), sundew((220, 200), 0.4, -46, 'shut', -0.8, sag=1.2, drops=0.3, sy=0.9), sundew((250, 130), 0.2, -60, 'shut', -1.0, sag=1.5, drops=0.0, sy=0.75)], [200, 200, 400])


# ---------------------------------------------------------------- the Glutton King: 100 px = 1 unit, sits at the end of his table
def king(jaw=0.3, arm=(250, 210), tool=None, eyes='angry', sy=1.0, sx=1.0, rot=0, back=(-190, 190), crown=0.0, cheeks=0.0, napkin=0.0):
    """540 px of mouth. jaw 0..1.2; arm: the near hand; tool: None, 'tray', 'ladle' (angle in napkin's place is fixed by the arm)."""
    skin, dk, lt, gum = '#d9a184', '#b97f66', '#ecc3a8', '#8f3a36'
    p = Pen(1408, (704, 1300), '#3a2230', 6, 7)
    with p.at(0, 0, rot, sx, sy):
        p.put(p.poly([(-260, 0), (-280, 330), (-220, 372), (-150, 350), (-150, 0)]), '#46525c'); p.put(p.hull((-236, 366, 26), (-170, 358, 22)), '#6b7883')     # the back of the chair
        p.put(p.tube([(-150, 210, 40), (back[0], back[1], 34)]), dk); p.put(p.ell(back[0], back[1], 42), skin)
        b = p.put(p.hull((-60, 150, 190), (60, 160, 190), (0, 360, 150)), skin); p.put(p.ell(0, 0, 240, 60), dk, clip=b)
        robe = p.put(p.poly([(-250, 0), (-244, 120), (-120, 64), (0, 48), (120, 64), (244, 120), (250, 0)]), '#6b7883'); p.put(p.poly([(-250, 92), (-244, 124), (-120, 70), (0, 54), (120, 70), (244, 124), (250, 92), (120, 44), (0, 28), (-120, 44)]), '#e6ebee', clip=robe)
        o = 130 * jaw
        lip = p.put(p.hull((-60, 230, 64 + o * 0.35), (110, 230, 60 + o * 0.45)), dk); m = p.put(p.hull((-54, 230, 44 + o * 0.36), (106, 230, 40 + o * 0.46)), '#4a1c26')
        p.put(p.ell(40, 196 - o * 0.34, 110, 34), gum, clip=m)
        for i in range(6):
            x = -84 + i * 44; h = 22 + 12 * min(1, jaw); edge = 230 + (44 + o * 0.38)
            p.put(p.poly([(x - 18, edge + 10), (x + 18, edge + 10), (x + 14, edge - h), (x - 14, edge - h)]), '#fff8ee', 4, clip=None if jaw < 0 else m)
        if cheeks:
            for x in (-150, 170):
                p.put(p.ell(x, 230, 50 + 30 * cheeks, 54 + 26 * cheeks), lt)
        p.eye(96, 420, 24, eyes, (0.3, 0), skin, bulge=True); p.eye(30, 428, 30, eyes, (0.3, 0), skin, bulge=True)
        with p.at(6, 500 + crown, 4):
            c = p.put(p.poly([(-46, 0), (-52, 56), (-24, 30), (0, 66), (24, 30), (52, 56), (46, 0)]), '#d8c25a'); p.put(p.poly([(-46, 0), (46, 0), (46, 12), (-46, 12)]), '#a8923c', clip=c)
        with p.at(40, 90, 8 * napkin):
            p.put(p.poly([(-110, 40), (110, 40), (60, -60), (0, -96), (-60, -60)]), '#f2f4f4')
        hx, hy = arm
        if tool == 'ladle':
            a = math.atan2(hy - 250, hx - 60); e = (hx + math.cos(a) * 250, hy + math.sin(a) * 250); p.stroke([(hx, hy), e], 15); p.stroke([(hx, hy), e], 9, '#c9cfd3')
            p.put(p.ell(*e, 62, 48, math.degrees(a)), '#c9cfd3'); p.put(p.ell(e[0], e[1] + 8, 44, 28, math.degrees(a)), '#8c99a4')
        if tool == 'tray':
            p.put(p.hull((hx - 20, hy + 46, 12), (hx + 130, hy + 46, 12)), '#c9cfd3'); p.put(p.hull((hx - 20, hy + 66, 12), (hx + 130, hy + 66, 12)), '#c9cfd3'); p.put(p.hull((hx - 20, hy + 86, 12), (hx + 130, hy + 86, 12)), '#e6ebee')
        p.put(p.tube([(150, 210, 46), ((150 + hx) / 2 + 10, (210 + hy) / 2 - 20, 38), (hx, hy, 34)]), skin); p.put(p.ell(hx, hy, 46), lt)
        for k in (-18, 4, 26):
            p.stroke([(hx + 18, hy + k), (hx + 44, hy + k - 2)], 4, '#b97f66')
    return p.image(floor=True)


def make_king():
    def S(e, f, ms, loop=False):
        save('bosses/glutton-king', 'glutton-king_' + e, f, ms, loop, (704, 1300), None, 2.0)
    S('idle', [king(0.25 + 0.06 * k, (270, 120), sy=1 + 0.012 * k, crown=3 * k) for k in (0, 1, 2, 1)], [190] * 4, True)
    S('react', [king(1.1, (300, 330), eyes='wide', sy=1.05, crown=34, back=(-260, 320)), king(1.2, (310, 350), eyes='shut', sy=1.03, crown=20, back=(-270, 340))], [140, 160], True)
    S('tray-windup', [king(0.4, (60, 420), 'tray', rot=4), king(0.5, (-40, 440), 'tray', rot=9)], [180, 620])
    S('tray', [king(0.7, (350, 260), rot=-8, sx=1.05), king(0.5, (330, 190), rot=-4)], [120, 600])
    S('ladle-windup', [king(0.4, (200, 440), 'ladle', rot=4), king(0.6, (120, 520), 'ladle', rot=9, eyes='angry')], [180, 720])
    S('ladle', [king(0.9, (330, 130), 'ladle', rot=-8, sx=1.04, sy=0.96), king(0.5, (320, 110), 'ladle', rot=-5, eyes='half')], [120, 700])
    S('inhale-windup', [king(0.1, (240, 120), sy=0.94, cheeks=0.3, eyes='shut'), king(0.05, (230, 130), sy=0.9, sx=1.05, cheeks=1.0, eyes='shut')], [180, 720])
    S('inhale', [king(1.25, (260, 120), sx=1.04 + 0.01 * k, eyes='shut', crown=6 * k, napkin=k) for k in (-1, 1)], [70, 70], True)
    S('dazed', [king(0.8, (260, 60), rot=5 * k, eyes='x', crown=8 * k, cheeks=0.5) for k in (-1, 1)], [180, 180], True)
    S('spent', [king(0.5 + 0.1 * k, (260, 70), sy=0.96 + 0.02 * k, eyes='half') for k in (0, 1)], [220, 220], True)
    S('order', [king(0.2, (330, 420 + 14 * k), eyes='angry', crown=4 * k) for k in (0, 1)], [200, 200], True)
    S('chew', [king(0.02, (260, 100), cheeks=0.9, sy=1 + 0.03 * k, sx=1 - 0.02 * k, eyes='shut') for k in (1, -1)], [150, 150], True)
    S('waiting', [king(1.05, (250, 60), sy=0.98 + 0.012 * k, eyes='half', crown=-4) for k in (0, 1, 2, 1)], [320] * 4, True)
    for e in ('asleep', 'death'):
        S(e, [king(0.12, (240, 50), sy=0.95 + 0.015 * k, rot=3, eyes='shut', crown=-6, cheeks=0.25) for k in (0, 1, 2, 1)], [420] * 4, True)
    S('hurt', [king(0.8, (280, 200), eyes='shut', rot=5)], [100])


GROUPS = {
    'flytrap': make_flytrap, 'wasp': make_wasp, 'spider': make_spider, 'thorn-mole': make_thorn_mole,
    'nectar-toad': lambda: derive('nectar-toad', 'spore-toad', (0.14, 1.1, 1.12)),
    'fat-slime': lambda: derive('fat-slime', 'truffle-slime', (0.02, 0.8, 1.05), 1.22, 1.0, 90),
    'fat-toad': lambda: derive('fat-toad', 'spore-toad', (0.07, 0.8, 1.05), 1.22, 1.0, 90),
    'fat-hen': lambda: derive('fat-hen', 'fire-hen', (0.09, 0.55, 1.25), 1.35, 1.05, 90),
    'tin-mouse': lambda: derive('tin-mouse', 'ash-mouse', (0.6, 0.35, 1.0)),
    'soup-slime-small': lambda: derive('soup-slime-small', 'truffle-slime', (0.11, 1.3, 1.35), 0.72, 0.72),
    'mill': lambda: make_weapon('mill', mill, ea.HELD, mill_attacks), 'peel': lambda: make_weapon('peel', peel, da.SHOULDER, peel_attacks),
    'soup-slime': lambda: derive('soup-slime', 'truffle-slime', (0.11, 1.3, 1.35)),
    'sundew': make_sundew, 'king': make_king}

if __name__ == '__main__':
    for g, f in GROUPS.items():
        if want(g):
            f()
    os.makedirs(os.path.join(da.ROOT, 'Recordings', 'game', 'full'), exist_ok=True)
    da.contact(['enemies/' + g.replace('wasp', 'pepper-wasp').replace('spider', 'pumpkin-spider') for g in GROUPS if g not in ('sundew', 'king', 'mill', 'peel')] + ['tim/mill', 'tim/peel'] + ['bosses/sundew-matriarch', 'bosses/glutton-king'], (), 'full')
