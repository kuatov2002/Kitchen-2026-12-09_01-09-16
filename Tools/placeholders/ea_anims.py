"""Placeholder animations of early access: Tim with the siphon and the rolling pin, the beasts of the mine and the frozen pantry, both bosses, effects.
Same format and pen as demo_anims.py. Run: python Tools/placeholders/ea_anims.py [siphon|pin|crayfish|eel|angler|bog-toad|rabbit|shrimp|moth|frost-slime|snow-mole|puffball-mouse|crab|mammoth|fx|sheet ...]
Every run ends with the contact sheet Recordings/game/ea/placeholders.png."""
import math
import os
import random
import sys

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import demo_anims as da  # noqa: E402
import make_placeholders as mp  # noqa: E402
import tim  # noqa: E402
from demo_anims import Pen, level_smear, pose, save, stretched, want  # noqa: E402
from draw import Canvas, hexc, pol  # noqa: E402
from game_fx import recolour  # noqa: E402
from make_placeholders import approved_frames  # noqa: E402


# ---------------------------------------------------------------- Tim
def _at(hand, ang, edge):
    return lambda along, across: pol(pol(hand, along, ang), across * edge, ang + 90)


def siphon(cv, hand, ang, edge=-1):
    """The hand holds the neck, the spout looks along ang, the bottle hangs below: 110 px high."""
    L, at = tim.C['line'], _at(hand, ang, edge)
    b = cv.new_mask(); cv.poly(b, [at(-12, 14), at(12, 14), at(24, 34), at(24, 92), at(18, 100), at(-18, 100), at(-24, 92), at(-24, 34)])
    cv.part(b, hexc('#c9d4d8'), L, 4)
    f = cv.new_mask(); cv.poly(f, [at(-19, 50), at(19, 50), at(19, 90), at(14, 95), at(-14, 95), at(-19, 90)]); cv.part(f, hexc('#e9f1f0'))
    g = cv.new_mask(); cv.poly(g, [at(-19, 44), at(19, 44), at(19, 56), at(6, 60), at(-6, 55), at(-19, 60)]); cv.part(g, hexc('#fffdf4'))
    for k in (-14, 14):
        s = cv.new_mask(); cv.capsule(s, at(k, 34), at(k, 88), 2.5); cv.part(s, hexc('#8d9ba4'))
    n = cv.new_mask(); cv.capsule(n, at(0, -8), at(0, 16), 10); cv.part(n, da.STEEL_DK, L, 4)
    t = cv.new_mask(); cv.capsule(t, at(-18, -4), at(34, -8), 6, 5); cv.capsule(t, at(34, -8), at(40, 4), 5); cv.part(t, da.STEEL, L, 4)


def pin(cv, hand, ang, edge=-1):
    """136 px rolling pin held by one handle."""
    L, at = tim.C['line'], _at(hand, ang, edge)
    h = cv.new_mask(); cv.capsule(h, at(-12, 0), at(124, 0), 8, 8); cv.part(h, hexc('#8a5a34'), L, 4)
    b = cv.new_mask(); cv.poly(b, [at(20, -22), at(96, -22), at(102, -13), at(102, 13), at(96, 22), at(20, 22), at(14, 13), at(14, -13)])
    cv.part(b, hexc('#cf9a5c'), L, 4)
    s = cv.new_mask(); cv.poly(s, [at(18, 6), at(100, 6), at(96, 20), at(20, 20)]); cv.part(s, hexc('#b07b42'))


def make_tim(name, painter, carry, attacks):
    """Locomotion and shared poses are the cleaver's with another weapon in the hand; attacks are the weapon's own."""
    old, old_carry, base, old_save, old_sprite = da.cleaver, da.SHOULDER, 'tim_' + name + '_', da.save, da.save_sprite

    def renamed(folder, n, frames, ms, loop, pivot, hit=None, world_scale=1.0):
        end = n.replace('tim_cleaver_', '')
        if not end.startswith(('attack', 'throw')) and (name == 'pin' or not end.startswith(('empty', 'catch'))):
            old_save('tim/' + name, base + end, frames, ms, loop, pivot, hit, world_scale)
    da.cleaver, da.SHOULDER, da.save, da.save_sprite = painter, carry, renamed, lambda *_: None
    try:
        da.make_tim()
        tim.Canvas, tim.WEAPON = da.TimCanvas, painter
        for end, (frames, ms, hit) in attacks().items():
            save('tim/' + name, base + end, frames, ms, False, (256, 500), hit)
    finally:
        da.cleaver, da.SHOULDER, da.save, da.save_sprite = old, old_carry, old_save, old_sprite
        tim.Canvas, tim.WEAPON = Canvas, tim.draw_pan


def D(**kw):
    return tim.draw(pose(**kw))


LUNGE = dict(legB=(-122, -98), legF=(-52, -96))
DEEP = dict(legB=(-140, -104), legF=(-36, -100))
HELD = dict(armF=(-64, 16), pan=('hand', 14))                     # the siphon rides in front of the chest


def foam(im, x0, x1, y, r0, r1, seed):
    """A flat jet of cream-white foam out of the spout."""
    cv, rnd = Canvas(512, 512), random.Random(seed)
    m = cv.new_mask(); cv.poly(m, [(x0, y - r0), (x1, y - r1), (x1, y + r1), (x0, y + r0)])
    for i in range(6):
        cv.ellipse(m, (x1 - 8 - i * 12, y + rnd.uniform(-r1, r1) * 0.7), r1 * rnd.uniform(0.6, 0.9), r1 * rnd.uniform(0.6, 0.9))
    cv.part(m, tim.SMEAR, tim.SMEAR_LINE, 3)
    return Image.alpha_composite(cv.image(), im)


def siphon_attacks():
    aim, back = dict(armF=(-8, 4), pan=('hand', 2), armB=(-50, 0)), dict(armF=(2, 24), pan=('hand', 16), armB=(-44, 10))
    end = D(lean=6, armB=(-100, -70), **HELD)

    def shot(lean, flip):
        return [D(x=248, lean=lean, **aim, **LUNGE), D(x=244, lean=lean - 10, eyes='wide', **back, **LUNGE),
                D(x=246, lean=lean - 5, **dict(aim, armB=(-60 + flip, 0)), **LUNGE), end]
    shake = [D(x=248, lean=4 + 4 * s, armF=(-30, 60 + 26 * s), pan=('hand', 80 + 16 * s), armB=(-40, 40 + 20 * s), eyes='wide') for s in (1, -1, 1)]
    fly = dict(x=236, lean=-18, legB=(-96, -110), legF=(-30, -62), eyes='wide', mouth='o')
    return {
        'attack-1': (shot(10, 0), [33, 67, 83, 117], 1),
        'attack-2': (shot(6, 14), [33, 67, 83, 117], 1),
        'attack-3': ([D(x=248, lean=-2, armF=(-30, 40), pan=('hand', 40), armB=(-60, 20)), D(x=246, lean=12, **aim, **DEEP),
                      D(x=236, lean=-14, eyes='wide', armF=(10, 40), pan=('hand', 30), armB=(-40, 20), **LUNGE), D(x=242, lean=-4, **aim, **LUNGE), end], [83, 84, 83, 83, 100], 2),
        'attack-4': ([D(x=244, lean=20, armF=(-100, -70), pan=('hand', -40), armB=(-140, -120), **LUNGE),      # the toss: the bottle goes up under the chin
                      D(x=240, lean=4, armF=(0, 50), pan=('hand', 60), smear=(-70, 60, 90, 160), armB=(-120, -100), **LUNGE),
                      D(x=244, lean=-4, armF=(50, 90), pan=('hand', 96), armB=(-110, -90)), end], [67, 83, 83, 100], 1),
        'throw': (shake + [foam(D(armF=(-6, 6), pan=('hand', 2), armB=(-46, 0), **fly), 404, 500, 246, 6, 20, 1),
                           foam(D(armF=(-2, 10), pan=('hand', 6), armB=(-46, 4), **fly), 404, 500, 242, 6, 24, 2),
                           D(x=244, lean=-6, armF=(-20, 10), pan=('hand', 10), armB=(-60, -20)), end], [50, 50, 50, 170, 170, 80, 80], 3)}


def pin_attacks():
    end = D(lean=10, armB=(-110, -90), **da.SHOULDER)
    hang = dict(armF=(-84, -62), armB=(-104, -84), pan=('off',))
    return {
        'attack-1': ([D(x=248, lean=-8, armF=(110, 140), pan=('hand', 140), armB=(70, 130)), D(x=246, lean=-12, armF=(120, 160), pan=('hand', 166), armB=(80, 150), eyes='wide'),
                      D(x=240, lean=18, armF=(-10, -10), pan=('hand', -20), smear=(140, -20, 130, 206), armB=(-50, -10), **LUNGE),
                      D(x=240, lean=24, armF=(-50, -46), pan=('hand', -52), smear=(10, -52, 140, 204), armB=(-80, -50), **LUNGE),
                      D(x=242, lean=20, armF=(-56, -50), pan=('hand', -56), armB=(-90, -60), **LUNGE), end], [83, 117, 50, 83, 100, 117], 2),
        'attack-2': ([D(x=244, lean=8, armF=(-150, 178), pan=('hand', 176, 1), armB=(-60, -20)), D(x=242, lean=4, armF=(-160, 170), pan=('hand', 170, 1), armB=(-50, -10), eyes='wide'),
                      level_smear(D(x=236, lean=16, armF=(-30, 6), pan=('hand', 0), armB=(-70, -20), **LUNGE), 40, 500, 250, 48),
                      level_smear(D(x=236, lean=18, armF=(-36, 0), pan=('hand', -8), armB=(-80, -30), **LUNGE), 260, 500, 252, 28),
                      D(x=240, lean=14, armF=(-50, -14), pan=('hand', -24), armB=(-110, -90), **LUNGE), end], [83, 117, 50, 83, 100, 117], 2),
        'attack-3': ([D(x=248, lean=-10, armF=(112, 130), pan=('hand', 130), armB=(90, 130)), D(x=244, lean=-16, armF=(120, 160), pan=('hand', 178), armB=(100, 160), eyes='wide', legB=(-100, -95), legF=(-70, -110)),
                      D(x=244, lean=-18, armF=(124, 166), pan=('hand', 184), armB=(104, 166), eyes='wide', legB=(-100, -95), legF=(-70, -110)),
                      D(x=236, lean=26, armF=(20, 10), pan=('hand', 0), smear=(150, 0, 120, 206), armB=(0, 10), **DEEP),
                      D(x=236, lean=40, armF=(-54, -44), pan=('hand', -40), smear=(60, -44, 140, 204), armB=(-70, -50), **DEEP),
                      D(x=238, lean=36, armF=(-58, -46), pan=('hand', -42), armB=(-74, -52), **DEEP), D(x=244, lean=20, armF=(-66, -30), pan=('hand', -10), armB=(-110, -80), **LUNGE), end],
                     [83, 100, 150, 50, 100, 133, 100, 84], 4),
        'attack-4': ([D(x=244, lean=24, armF=(-110, -90), pan=('hand', -110, 1), armB=(-130, -110), **LUNGE),
                      D(x=240, lean=8, armF=(-20, 30), pan=('hand', 40, 1), smear=(-96, 40, 130, 206), armB=(-40, 10), **LUNGE),
                      D(x=242, lean=-4, armF=(50, 90), pan=('hand', 100, 1), smear=(10, 96, 140, 204), armB=(10, 70), **LUNGE), end], [100, 67, 100, 133], 1),
        'throw': ([D(x=248, lean=10, armF=(-150, -150), pan=('hand', -150, 1), armB=(-60, -20)), D(x=244, lean=36, armF=(-120, -100), pan=('hand', -100, 1), armB=(-150, -140), **DEEP),
                   D(x=238, lean=42, armF=(-50, -20), pan=('off',), armB=(-170, -150), **DEEP), D(x=242, lean=24, pan=('off',), armF=(-30, 6), armB=(-140, -120), **LUNGE), D(x=248, lean=10, **hang)], [67, 67, 83, 67, 66], 2)}


# ---------------------------------------------------------------- mine
def crayfish(dy=0, dx=0, rot=0, sx=1, sy=1, legs=0.0, shield=(86, 96, 0), arm=(-70, 150), tool=70, eyes='angry', look=(0.3, 0), cut=False):
    """240 px high. shield: the broad claw (x, y, turn); arm: the working claw (x, y); tool: where the pick looks."""
    red, dark, belly = '#d2492f', '#a53623', '#f0a15e'
    p = Pen(640, (320, 590), '#451813')
    with p.at(dx, dy, rot, sx, sy):
        for i, x in enumerate((-58, -30, 30, 58)):
            k = legs * (-1) ** i
            p.put(p.tube([(x * 0.6, 52, 11), (x * 1.35 + 8 * k, 44, 10), (x * 1.55 + 14 * k, 6, 6)]), dark)
        p.put(p.tube([(-30, 60, 30), (-82, 62, 26), (-116, 40, 20)]), dark)                      # the tail
        p.put(p.hull((-126, 30, 15), (-150, 16, 12), (-116, 10, 8)), red)
        p.put(p.tube([(-26, 110, 15), ((arm[0] - 40) * 0.6, (110 + arm[1]) / 2, 14), (*arm, 15)]), red)
        with p.at(*arm, tool):                                                                  # the pick in the working claw
            p.put(p.hull((-34, 0, 7), (72, 0, 7)), '#7a5132')
            p.put(p.poly([(62, 58), (78, 22), (80, -22), (62, -58), (56, -20), (56, 20)]), '#8f8a94')
            p.put(p.hull((-4, 0, 27), (16, 10, 20)), red); p.stroke([(16, -8), (36, 0)], 3)
        b = p.put(p.hull((0, 72, 46), (4, 116, 38)), red)
        p.put(p.ell(22, 66, 32, 40), belly, clip=b)
        for y in (56, 76):
            p.stroke([(0, y), (46, y + 2)], 2, '#c9763f', clip=b)
        for x, r in ((-6, 15), (30, 17)):
            p.put(p.tube([(x, 146, 6), (x + 2, 172, 6)]), red); p.eye(x + 4, 186, r, eyes, look, red)
        p.stroke([(20, 124), (40, 120)], 3)
        with p.at(*shield):                                                                     # the broad claw, a shield
            p.put(p.tube([(-64, -6, 13), (-30, -4, 13)]), red)
            s = p.put(p.poly([(-30, -62), (16, -72), (40, -40), (44, 30), (22, 72), (-26, 60), (-38, 0)]), '#8d7f86', 6)
            p.put(p.poly([(-30, -62), (-4, -66), (0, 64), (-26, 60), (-38, 0)]), '#6d6068', clip=s)
            p.stroke([(6, -44), (14, -4), (4, 40)], 3.5, '#b3a6aa')
            for y in (-46, 46):
                p.put(p.ell(22, y, 6), '#b3a6aa', 0)
    return p.image(floor=cut)


def make_crayfish():
    def S(e, f, ms, loop=False):
        save('enemies/crayfish', 'crayfish_' + e, f, ms, loop, (320, 590))
    S('idle', [crayfish(sy=1 + 0.015 * k, shield=(86, 96 + 2 * k, 0)) for k in (0, 1, 0, -1)], [160] * 4, True)
    S('notice', [crayfish(dy=10, sy=1.08, eyes='wide', shield=(80, 120, -10)), crayfish(eyes='wide', shield=(92, 100, 0))], [120, 160])
    S('walk', [crayfish(dy=4 * (i % 2), legs=(1, 0, -1, 0)[i], rot=(1, 0, -1, 0)[i]) for i in range(4)], [110] * 4, True)
    S('windup', [crayfish(rot=5, arm=(-60, 210), tool=110, shield=(70, 84, 8)), crayfish(rot=10, sy=1.05, arm=(-50, 236), tool=130, shield=(58, 78, 14), eyes='wide')], [120, 480])
    S('strike', [crayfish(rot=-12, arm=(104, 92), tool=-40, shield=(30, 70, 20)), crayfish(rot=-14, arm=(120, 62), tool=-62, shield=(24, 66, 24), sy=0.94, cut=True)], [60, 140])
    S('stuck', [crayfish(rot=-12 + k, arm=(118, 60), tool=-64, shield=(20, 60 + 3 * k, 30), eyes='shut', cut=True) for k in (0, 2)], [160, 160], True)
    S('stunned', [crayfish(rot=-5 * k, shield=(84, 50, 30), arm=(-92, 80), tool=-20, eyes='x') for k in (-1, 1)], [160, 160], True)
    S('hurt', [crayfish(dx=-10, rot=10, eyes='shut', shield=(80, 120, -16), arm=(-100, 130), tool=110)], [100])


def eel(amp=20.0, phase=0.0, stretch=1.0, curl=0.0, eyes='open', mouth=0.0, lamp=1.0, dy=0, rot=0, about=(0, 26), drop=0):
    """340 px of wave with a lamp on a stalk; the middle of the body is 26 px above the pivot: the stripe goes through it."""
    blue, dark, belly, fin = '#3f4d86', '#2f3a68', '#a9d6c4', '#7fb4e0'
    p = Pen(768, (384, 400), '#1c2040')
    with p.at(0, dy, rot, about=about):
        pts = [(x * stretch, 26 + amp * math.sin(phase + t * 5.2) * (1 - 0.75 * t) - curl * 60 * (1 - t) ** 2, r)
               for t, x, r in zip(np.linspace(0, 1, 8), np.linspace(-190, 100, 8), (9, 15, 21, 25, 28, 30, 32, 34))]
        tx, ty, _ = pts[0]
        p.put(p.poly([(tx + 12, ty), (tx - 34, ty + 34), (tx - 26, ty), (tx - 38, ty - 30)]), fin)
        p.put(p.poly([(pts[2][0] - 20, pts[2][1] + 14), (pts[4][0] - 8, pts[4][1] + 58), (pts[5][0] + 14, pts[5][1] + 20)]), fin)
        b = p.put(p.tube(pts), blue)
        p.put(p.tube([(x, y - r * 0.75, r * 0.55) for x, y, r in pts]), belly, clip=b)
        for x, y, r in pts[1:6]:
            p.put(p.ell(x - 6, y + r * 0.45, 6, 4), dark, clip=b)
        hx, hy, _ = pts[-1]
        if mouth:
            p.put(p.hull((hx - 6, hy - 12, 24), (hx + 34, hy - 22 - 16 * mouth, 8)), belly)
            p.put(p.hull((hx + 6, hy - 10, 12), (hx + 42, hy - 12 - 8 * mouth, 9 * mouth)), '#5a2230')
        h = p.put(p.hull((hx, hy, 36), (hx + 34, hy, 22)), blue)
        p.put(p.ell(hx + 18, hy - 30, 42, 14), belly, clip=h)
        if not mouth:
            p.stroke([(hx + 14, hy - 12), (hx + 48, hy - 10)], 2.6)
        p.eye(hx + 28, hy + 24, 13, eyes, (0.4, 0), blue, bulge=True); p.eye(hx + 4, hy + 25, 16, eyes, (0.4, 0), blue, bulge=True)
        lx, ly = hx + 74, hy + 66 - drop
        p.put(p.tube([(hx - 6, hy + 34, 4), (hx + 12, hy + 92 - drop, 4), (hx + 58, hy + 98 - drop, 4), (lx, ly + 14, 4)]), dark)
        p.put(p.ell(lx, ly - 4, 15, 17), '#ffe27a' if lamp > 0.5 else '#8c8a76'); p.put(p.hull((lx - 5, ly + 14, 7), (lx + 5, ly + 14, 7)), '#c98a34')
        if lamp > 0.5:
            p.put(p.ell(lx - 4, ly + 1, 5, 6), '#fffbe0', 0)
    return p.image()


def make_eel():
    def S(e, f, ms, loop=False):
        save('enemies/eel', 'eel_' + e, f, ms, loop, (384, 400))
    wave = [eel(phase=-i * math.pi / 3) for i in range(6)]
    S('idle', wave, [130] * 6, True); S('swim', wave, [90] * 6, True)
    S('notice', [eel(dy=10, eyes='wide', mouth=0.6, rot=8), eel(eyes='wide')], [120, 160])
    S('windup', [eel(amp=8, stretch=0.82, eyes='angry', curl=0.2), eel(amp=2, stretch=1.08, eyes='angry', mouth=0.3)], [140, 460])
    S('dash', [eel(amp=3, phase=i * 2.4, stretch=1.22, eyes='angry', mouth=1.0, drop=30) for i in range(3)], [50] * 3, True)
    S('spent', [eel(amp=12, phase=i, stretch=0.9, curl=0.7, eyes='x', lamp=0, rot=-8, drop=40, mouth=0.5) for i in (0, 1.2)], [180, 180], True)
    S('hurt', [eel(amp=26, phase=2, stretch=0.86, eyes='shut', rot=14, mouth=0.8)], [100])


def angler(jaw=0.2, dy=0, dx=0, rot=0, sx=1, sy=1, fins=0.0, eyes='open', cut=False, tail=0.0, about=(0, 40)):
    """280 px: mostly mouth, with a miner's helmet. jaw 0..1; cut: what is under the floor is not seen."""
    body, dark, belly = '#5a5596', '#443f78', '#8f89c4'
    p = Pen(640, (320, 560), '#221d40')
    with p.at(dx, dy, rot, sx, sy, about):
        with p.at(-92, 78, 20 * tail):
            p.put(p.poly([(10, 0), (-58, 46), (-44, 2), (-60, -38)]), '#8fa6e6'); p.stroke([(-12, 4), (-44, 24)], 2.4); p.stroke([(-12, -2), (-46, -18)], 2.4)
        p.put(p.hull((-30, 18, 12), (-46 - 22 * fins, 6, 10)), dark); p.put(p.hull((34, 16, 12), (28 + 26 * fins, 6, 10)), dark)
        open_ = 74 * jaw
        b = p.put(np.maximum(p.hull((-40, 78, 62), (24, 92, 62)), p.hull((-20, 46, 40), (74, 44 - open_ * 0.35, 30))), body)
        p.put(p.ell(10, 14, 110, 30), belly, clip=b)
        for x, y in ((-70, 100), (-44, 122), (-62, 66)):
            p.put(p.ell(x, y, 9, 7), dark, clip=b)
        m = p.put(p.poly([(-2, 70), (30, 92 + open_ * 0.3), (84, 96 + open_ * 0.55), (108, 78 + open_ * 0.4), (112, 56 - open_ * 0.3), (84, 34 - open_ * 0.45), (28, 44 - open_ * 0.3)]), '#5c1f2c')
        p.put(p.ell(62, 40 - open_ * 0.3, 40, 12), '#c9686a', clip=m)
        for i in range(4):
            x = 24 + i * 24; up, lo = 92 + open_ * (0.3 + 0.07 * i), 42 - open_ * (0.3 + 0.05 * i); n = 14 + 14 * jaw
            p.put(p.poly([(x - 9, up + 4), (x + 9, up + 4), (x, up - n)]), '#fff8ee', 3); p.put(p.poly([(x + 3, lo - 4), (x + 21, lo - 4), (x + 12, lo + n)]), '#fff8ee', 3)
        with p.at(0, 0, 8 * jaw, about=(0, 110)):
            p.eye(60, 128 + open_ * 0.2, 17, eyes, (0.35, 0), body, bulge=True); p.eye(24, 132 + open_ * 0.2, 21, eyes, (0.35, 0), body, bulge=True)
            y = 152 + open_ * 0.2
            p.put(p.poly([(-58, y - 8), (-48, y + 22), (-14, y + 44), (24, y + 40), (48, y + 16), (52, y - 4)]), '#e8a02e')
            p.put(p.hull((-66, y - 8, 7), (66, y - 2, 7)), '#c97f22')
            p.put(p.ell(16, y + 22, 17), '#8a6a3a'); p.put(p.ell(16, y + 22, 11), '#ffe88c', 0)
        p.put(p.poly([(-34, 64), (-2 + 20 * fins, 36), (-40 + 20 * fins, 30)]), '#8fa6e6')
    return p.image(floor=cut)


def make_angler():
    def S(e, f, ms, loop=False):
        save('enemies/angler', 'angler_' + e, f, ms, loop, (320, 560))
    S('idle', [angler(sy=1 + 0.015 * k, tail=k) for k in (0, 1, 0, -1)], [150] * 4, True)
    S('notice', [angler(jaw=0.5, eyes='wide', dy=8), angler(eyes='wide')], [120, 150])
    S('crawl', [angler(fins=k, rot=4 * k, tail=-k, dy=3 * abs(k), jaw=0.25) for k in (1, 0, -1, 0)], [110] * 4, True)
    S('windup', [angler(jaw=0.1, rot=6, sy=0.94, eyes='angry'), angler(jaw=0.05, rot=12, sy=0.86, sx=1.06, eyes='angry')], [140, 460])
    S('snap', [angler(jaw=1.0, dy=-30, rot=58, eyes='angry', cut=True), angler(jaw=0.15, dy=26, rot=64, eyes='angry', cut=True), angler(jaw=0.1, dy=8, rot=24, eyes='angry')], [80, 90, 80])
    S('open', [angler(jaw=0.7, rot=3 * k, eyes='x', fins=0.3 * k, sy=0.94) for k in (-1, 1)], [170, 170], True)
    S('hurt', [angler(jaw=0.6, dx=-8, rot=12, eyes='shut')], [100])


def recoloured(kind, src, hue, sat, val, frames=lambda f: f):
    """Every sheet of an approved beast in another colour."""
    out = {}
    for e in src[1]:
        fr, m = approved_frames(f'enemies/{src[0]}/{src[0]}_{e}')
        out[e] = ([recolour(f, hue, sat, val) for f in fr], m)
    return out


def make_bog_toad():
    d = recoloured('bog-toad', ('spore-toad', ('idle', 'inflate', 'release')), 0.40, 0.95, 0.74)
    m = d['idle'][1]; pv = (m['pivot']['x_px'], m['pivot']['y_px_from_top'])

    def S(e, f, ms, loop=False, hit=None):
        save('enemies/bog-toad', 'bog-toad_' + e, f, ms, loop, pv, hit)
    idle, inf, rel = d['idle'][0], d['inflate'][0], d['release'][0]
    S('idle', idle, m['frame_ms'], True)
    S('inflate', inf, d['inflate'][1]['frame_ms'], d['inflate'][1]['loop'], d['inflate'][1]['hit_frame'])
    S('notice', [inf[1], inf[2], inf[1], idle[0]], [100, 150, 100, 100])
    S('deflate', [rel[3], idle[0]], [500, 500]); S('hurt', [idle[0]], [100])
    S('death', [rel[1], rel[2], rel[3], rel[3]], [83, 83, 83, 166])


# ---------------------------------------------------------------- frozen pantry
def rabbit(dy=0, dx=0, rot=0, sx=1, sy=1, ears=0.0, legs=(0.0, 0.0), eyes='angry', mouth='flat', head=(0, 0, 0), about=(0, 40), crouch=0.0):
    """220 px with the ears. ears 0 up, 1 pressed back; legs: swing of the hind and the front pair."""
    white, shade_, blue, horn = '#f4f6fa', '#c4d3e6', '#8db8e2', '#8f7a72'
    p = Pen(576, (288, 520), '#3a4468')
    with p.at(dx, dy - 10 * crouch, rot, sx, sy, about):
        p.put(p.hull((-92, 62, 24), (-104, 74, 18), (-84, 80, 16)), white)
        p.put(p.hull((-38, 22, 13), (-38 - 34 * legs[0], 12, 12)), shade_); p.put(p.hull((46, 24, 11), (46 - 34 * legs[1], 10, 10)), shade_)
        b = p.put(p.hull((-40, 54, 42), (26, 56, 36)), white)
        p.put(p.ell(-10, 8, 90, 22), shade_, clip=b)
        for x, y in ((-60, 74), (-22, 86), (-40, 46)):
            p.put(p.ell(x, y, 12, 8), '#b7cfec', clip=b)
        p.put(p.hull((-50, 32, 26), (-40 + 36 * legs[0], 12, 12), (-18 + 40 * legs[0], 10, 10)), white)
        p.put(p.hull((34, 28, 14), (40 + 36 * legs[1], 10, 11), (52 + 38 * legs[1], 9, 9)), white)
        with p.at(*head, about=(40, 80)):
            for x, far in ((62, True), (30, False)):                            # ears
                with p.at(x, 122, 14 + 74 * ears):
                    e = p.put(p.hull((0, 4, 13), (0, 62, 17), (0, 84, 8)), shade_ if far else white); p.put(p.ell(0, 50, 8, 30), blue, clip=e)
            h = p.put(np.maximum(p.hull((44, 92, 42), (78, 82, 24)), p.hull((26, 68, 24), (54, 58, 20))), white)
            p.put(p.ell(60, 56, 44, 12), shade_, clip=h)
            for x in (78, 50):                                                  # horns look forward
                p.put(p.poly([(x - 12, 120), (x + 12, 116), (x + 26, 152), (x + 4, 134)]), horn); p.stroke([(x - 2, 126), (x + 12, 126)], 2)
            p.eye(84, 92, 12, eyes, (0.35, 0), white); p.eye(56, 94, 15, eyes, (0.35, 0), white)
            p.put(p.ell(101, 82, 6, 5), '#b3685c', 3)
            if mouth == 'o':
                p.put(p.ell(86, 66, 7, 8), '#6b2f2a', 3)
            else:
                p.stroke([(76, 66), (94, 68)], 2.4)
    return p.image()


def make_rabbit():
    def S(e, f, ms, loop=False):
        save('enemies/rabbit', 'rabbit_' + e, f, ms, loop, (288, 520))
    S('idle', [rabbit(sy=1 + 0.02 * k, ears=0.08 * abs(k), eyes=e) for k, e in ((0, 'half'), (1, 'half'), (0, 'half'), (-1, 'shut'))], [150] * 4, True)
    S('notice', [rabbit(dy=16, sy=1.1, sx=0.95, eyes='wide', mouth='o'), rabbit(eyes='wide')], [120, 150])
    S('hop', [rabbit(crouch=0.6, sy=0.94, legs=(0.3, 0.2)), rabbit(dy=14, rot=8, legs=(-0.8, 0.6), ears=0.4), rabbit(dy=22, legs=(-0.5, 0.9), ears=0.5), rabbit(dy=8, rot=-8, legs=(0.5, 0.4), ears=0.2)], [90] * 4, True)
    S('windup', [rabbit(crouch=0.8, sy=0.9, ears=0.6, rot=-6, head=(4, -8, -10)), rabbit(crouch=1, sy=0.8, sx=1.1, ears=1, rot=-10, head=(8, -14, -16))], [130, 470])
    S('leap', [rabbit(dy=6, sx=1.18, sy=0.88, rot=4 * k, legs=(-1.2, 1.2), ears=1, head=(6, -4, -12)) for k in (0, 1)], [70, 70], True)
    S('stuck', [rabbit(rot=-26 + 3 * k, dx=-6, about=(90, 20), ears=0.2, legs=(-0.9 - 0.2 * k, 0.1), eyes='shut', mouth='o', head=(0, -10, -16)) for k in (0, 1)], [130, 130], True)
    S('hurt', [rabbit(dx=-10, dy=6, rot=14, eyes='shut', mouth='o', ears=0.6)], [100])


def shrimp(curl=0.5, dy=0, rot=0, dx=0, sx=1, sy=1, legs=0.0, eyes='open', feelers=0.0, mouth=False):
    """Pale blue, bent like a hook: 200 px. curl 0 straight, 1 rolled up."""
    ice, dark, light = '#8fcbee', '#5d9ccb', '#d8f1fb'
    p = Pen(576, (288, 500), '#2a4f78')
    with p.at(dx, dy, rot, sx, sy, (0, 70)):
        a0, seg = 62, 30
        pts, a, (x, y) = [], math.radians(a0 - 90 * (1 - curl)), (40, 108)
        ang = 178.0
        for i in range(6):
            pts.append((x, y, 31 - 3.6 * i)); ang += 8 + 42 * curl; x += math.cos(math.radians(ang)) * seg; y += math.sin(math.radians(ang)) * seg
        low = min(q[1] - q[2] for q in pts); lift = max(0.0, 14 - low)
        with p.at(0, lift):
            for i in range(4):                                                  # legs under the belly
                lx = 44 - i * 18; k = legs * (-1) ** i
                p.put(p.tube([(lx, 88, 5), (lx + 8 + 8 * k, 62, 5), (lx + 14 + 14 * k, 34, 4)]), dark)
            tx, ty, _ = pts[-1]; d = math.degrees(math.atan2(ty - pts[-2][1], tx - pts[-2][0]))
            with p.at(tx, ty, d):
                p.put(p.poly([(0, 6), (44, 26), (34, 2), (44, -24), (0, -8)]), dark)
            for q in pts[::-1]:
                s = p.put(p.ell(*q[:2], q[2]), ice); p.put(p.ell(q[0] - 4, q[1] + q[2] * 0.5, q[2] * 0.55, q[2] * 0.25), light, clip=s)
            for s in (0, 1):
                p.stroke([(70, 130), (96, 168 - 26 * feelers + 8 * s), (60 - 70 * feelers + 24 * s, 206 - 60 * feelers), (-30 - 60 * feelers + 20 * s, 214 - 96 * feelers)], 3, '#f1fbff' if s else '#bfe2f5')
            h = p.put(p.hull((48, 108, 33), (82, 104, 16)), ice); p.put(p.poly([(60, 138), (112, 122), (72, 122)]), dark)
            p.put(p.ell(60, 82, 30, 9), light, clip=h)
            p.eye(82, 128, 13, eyes, (0.35, 0), ice, bulge=True); p.eye(58, 132, 16, eyes, (0.35, 0), ice, bulge=True)
            if mouth:
                p.put(p.ell(86, 94, 7, 9), '#6b2f2a', 3)
            else:
                p.stroke([(72, 94), (92, 96)], 2.4)
    return p.image()


def shrimp_ball(ang):
    """Rolled up for the ricochet: a ring of shell segments, feelers pressed."""
    ice, dark, light = '#8fcbee', '#5d9ccb', '#d8f1fb'
    p = Pen(576, (288, 500), '#2a4f78')
    with p.at(0, 90, ang):
        p.put(p.poly([(50, 40), (92, 62), (74, 34), (98, 16), (56, 14)]), dark)
        b = p.put(p.ell(0, 0, 62), ice)
        for i in range(6):
            a = i * math.pi / 3
            p.stroke([(math.cos(a) * 20, math.sin(a) * 20), (math.cos(a + 0.35) * 62, math.sin(a + 0.35) * 62)], 3, dark, clip=b)
        p.put(p.ell(0, 0, 24), dark); p.put(p.ell(-22, 36, 20, 9, 30), light, clip=b)
        p.eye(12, 6, 13, 'angry', (0.3, 0), ice)
    return p.image()


def make_shrimp():
    def S(e, f, ms, loop=False):
        save('enemies/shrimp', 'shrimp_' + e, f, ms, loop, (288, 500))
    S('idle', [shrimp(curl=0.5 + 0.04 * k, feelers=0.06 * k) for k in (0, 1, 0, -1)], [150] * 4, True)
    S('notice', [shrimp(dy=14, curl=0.2, eyes='wide', mouth=True), shrimp(eyes='wide', curl=0.4)], [120, 150])
    S('crawl', [shrimp(legs=k, dy=4 * abs(k), curl=0.46, rot=2 * k) for k in (1, 0, -1, 0)], [90] * 4, True)
    S('windup', [shrimp(curl=0.8, eyes='angry', feelers=0.6, sy=0.94), shrimp(curl=1.0, eyes='angry', feelers=1.0, sy=0.9, rot=8)], [160, 540])
    S('spin', [shrimp_ball(-60 * i) for i in range(6)], [33] * 6, True)
    S('dizzy', [shrimp(curl=0.3, rot=10 * k, eyes='x', legs=k, feelers=0.3, mouth=True) for k in (-1, 1)], [150, 150], True)
    S('hurt', [shrimp(curl=0.15, dx=-8, rot=14, eyes='shut', mouth=True)], [100])


def moth(wing=0.0, dy=0, rot=0, sx=1, sy=1, eyes='open', mouth=False, feelers=0.0, fold=0.0):
    """Fur ball with two pairs of wings: wing -1 down .. 1 up. Hangs 30 px over the pivot: it flies."""
    fur, fur_dk, w1, w2, line = '#f0e4cf', '#cdb9a2', '#a99ad0', '#e5dcf2', '#40305a'
    p = Pen(576, (288, 400), line)
    with p.at(0, 70 + dy, rot, sx, sy):
        def wing_(x, a, s, far):
            with p.at(x, 6, a, s * (1 - 0.6 * fold), s):
                m = p.put(p.hull((-18, 4, 10), (-84, 34, 34), (-104, 8, 22), (-60, -6, 16)), '#8f80b8' if far else w1)
                p.put(p.hull((-88, 26, 16), (-70, 22, 12)), w2, clip=m); p.put(p.ell(-84, 24, 7), '#6a5596', clip=m)
                m = p.put(p.hull((-12, -8, 10), (-62, -40, 24), (-40, -50, 16)), '#8f80b8' if far else '#beb0e0'); p.put(p.ell(-54, -38, 9), w2, clip=m)
        with p.at(0, 0, 0, -1, 1):
            wing_(-14, -26 * wing - 6, 0.86, True)
        wing_(-14, -34 * wing, 1.0, False)
        for x in (-16, 4, 24):
            p.put(p.hull((x, -38, 6), (x + 4, -56, 5)), '#5a4670')
        m = p.cv.new_mask()
        for i in range(12):
            a = i * math.pi / 6; m = np.maximum(m, p.ell(math.cos(a) * 38 + 4, math.sin(a) * 34, 18))
        b = p.put(np.maximum(m, p.ell(4, 0, 46, 42)), fur)
        for x, y in ((-24, -12), (-8, -28), (14, -22), (-20, 16)):
            p.put(p.ell(x, y, 10, 5), fur_dk, clip=b)
        for x, k in ((30, 1), (6, 0)):                                          # feathery feelers
            with p.at(x, 34, (-16 if k else 14) - 40 * feelers):
                p.put(p.hull((0, 6, 5), (4, 48, 13), (8, 70, 5)), '#d9a8b8' if k else '#e9c0c8'); p.stroke([(0, 4), (7, 66)], 2)
        p.eye(40, 12, 14, eyes, (0.3, 0), fur, bulge=True); p.eye(12, 14, 18, eyes, (0.3, 0), fur, bulge=True)
        if mouth:
            p.put(p.ell(34, -12, 8, 9), '#6b2f2a', 3)
        else:
            p.stroke([(22, -10), (40, -8)], 2.4)
    return p.image()


def make_moth():
    def S(e, f, ms, loop=False):
        save('enemies/moth', 'moth_' + e, f, ms, loop, (288, 400))
    flap = [moth(wing=w, dy=6 * -w) for w in (1, 0.2, -0.8, 0)]
    S('idle', flap, [90] * 4, True); S('fly', flap, [60] * 4, True)
    S('notice', [moth(wing=1, dy=12, eyes='wide', mouth=True, feelers=-0.3), moth(eyes='wide')], [120, 150])
    S('windup', [moth(wing=1, sy=1.1, eyes='angry', feelers=0.5), moth(wing=1.3, sy=1.16, sx=0.92, eyes='angry', feelers=0.8, dy=8)], [140, 500])
    S('shake', [moth(wing=0.6, rot=14 * k, eyes='shut', feelers=0.3) for k in (1, -1)], [50, 50], True)
    S('cough', [moth(wing=-0.8, dy=-10, sy=0.9 + 0.1 * k, eyes='x', mouth=True, feelers=0.9, fold=0.4) for k in (0, 1)], [170, 170], True)
    S('hurt', [moth(wing=1.2, rot=18, eyes='shut', mouth=True)], [100])


def make_frost_slime():
    d = recoloured('frost-slime', ('truffle-slime', ('hop', 'death')), 0.56, 0.95, 1.75)
    (hop, m), (death, md) = d['hop'], d['death']; pv = (m['pivot']['x_px'], m['pivot']['y_px_from_top'])

    def S(e, f, ms, loop=False, at=pv):
        save('enemies/frost-slime', 'frost-slime_' + e, f, ms, loop, at)
    S('hop', hop, m['frame_ms'], True); S('idle', [hop[0], stretched(hop[0], pv, 1.03, 0.97)], [300, 300], True)
    S('death', death, md['frame_ms'], False, (md['pivot']['x_px'], md['pivot']['y_px_from_top']))
    S('notice', [hop[0], hop[2], hop[0]], [100, 100, 150]); S('windup', [hop[0], hop[1]], [100, 400]); S('leap', [hop[2], hop[3]], [100, 100], True)
    S('pancake', [hop[4]], [600]); S('hurt', [hop[0]], [100])


def make_snow_mole():
    """The moss mole in white, with snow instead of earth and moss."""
    old, old_save = dict(mp.MC), mp.save_anim
    mp.MC.update({k: hexc(v) for k, v in dict(body='#dfe6f0', body_sh='#b9c7dc', belly='#f7f9fc', nose='#c98a7c', paw='#b7a79c', moss='#bfe3f2', moss_dk='#7fb2d0',
                                              flower='#ffffff', flower_c='#8fc3dd', line='#3a4468', dirt='#eaf3fa', dirt_dk='#a9c4da').items()})
    mp.save_anim = lambda f, n, *a, **k: old_save(f.replace('moss-mole', 'snow-mole'), n.replace('moss-mole', 'snow-mole'), *a, **k)
    try:
        mp.make_mole()
    finally:
        mp.MC.clear(); mp.MC.update(old); mp.save_anim = old_save


def make_puffball_mouse():
    """The ash mouse in mushroom cream, a puffball on its back."""
    old, old_save, old_ell = da.MOUSE, da.save, Pen.ell
    da.MOUSE = ('#cdb48c', '#a88c66', '#eee0c2', '#b98aa0', '#d8bfa0')

    class Puffed(Pen):
        """The near ear's shade comes last before the crumb; the ball is put right after the trunk's three spots."""
        spots = 0

        def put(self, mask, col, lw=None, line=None, clip=None):
            r = super().put(mask, col, lw, line, clip)
            if col == da.MOUSE[1] and clip is not None:
                self.spots += 1
                if self.spots == 3:
                    b = Pen.put(self, self.hull((-34, 92, 26), (-30, 104, 24)), '#f3ead8'); Pen.put(self, self.ell(-38, 84, 30, 10), '#d9c6a4', clip=b)
                    for x, y in ((-46, 104), (-26, 116), (-22, 92)):
                        Pen.put(self, self.ell(x, y, 5, 4), '#b48ac0', clip=b)
            return r
    pen = da.Pen; da.Pen = Puffed
    da.save = lambda f, n, *a, **k: old_save(f.replace('ash-mouse', 'puffball-mouse'), n.replace('ash-mouse', 'puffball-mouse'), *a, **k)
    try:
        da.make_mouse()
    finally:
        da.MOUSE, da.save, da.Pen = old, old_save, pen


# ---------------------------------------------------------------- the Crab foreman: cuts of the approved sheet, bent around the pivot
def bent(im, pv, rot=0, sx=1.0, sy=1.0, dx=0, dy=0, shear=0.0):
    c, s = math.cos(math.radians(-rot)), math.sin(math.radians(-rot))
    a = np.array([[c, -s], [s, c]]) @ np.array([[sx, shear], [0, sy]])
    t = np.array(pv) - a @ np.array(pv) + (dx, -dy)
    src = np.asarray(im).astype(np.float32); src[..., :3] *= src[..., 3:] / 255
    b = cv2.warpAffine(src, np.float32(np.hstack([a, t[:, None]])), im.size, flags=cv2.INTER_LINEAR)
    b[..., :3] /= np.maximum(b[..., 3:] / 255, 1e-3)
    return Image.fromarray(np.clip(b, 0, 255).astype(np.uint8), 'RGBA')


def make_crab():
    fr, m = approved_frames('bosses/crab-foreman/crab-foreman_claw-slam')
    pad, big = 100, []                                         # bent, the crab reaches further than its approved cell
    for f in fr:
        c = Image.new('RGBA', (f.size[0] + 2 * pad,) * 2); c.paste(f, (pad, pad)); big.append(c)
    fr, pv = big, (m['pivot']['x_px'] + pad, m['pivot']['y_px_from_top'] + pad)

    def S(e, f, ms, loop=False):
        save('bosses/crab-foreman', 'crab-foreman_' + e, f, ms, loop, pv, None, 2.0)
    B = lambda i, **k: bent(fr[i], pv, **k)  # noqa: E731
    S('idle', [B(9), B(9, sy=1.015, sx=0.995), B(0), B(0, sy=0.985, sx=1.005)], [170] * 4, True)
    S('walk', [B(9, rot=2, dx=6), B(9, dy=8), B(9, rot=-2, dx=-6), B(9, dy=8)], [100] * 4, True)
    S('react', [B(8, sy=1.06, sx=0.97, dy=12), B(8, rot=4), B(9, sy=0.95, sx=1.04), B(9)], [150] * 4)
    S('guard', [B(7, sy=0.96, sx=1.03), B(7, rot=-5, sy=0.92, sx=1.06)], [150, 650])                     # behind the claw before the ram
    S('ram', [B(7, rot=-8, sx=1.1, sy=0.9, dx=14), B(7, rot=-6, sx=1.12, sy=0.88, dx=4)], [60, 60], True)
    S('stuck', [B(5), B(5, sy=0.98, sx=1.01)], [180, 180], True)
    S('dazed', [B(6, rot=5, sy=0.94), B(6, rot=-5, sy=0.94)], [190, 190], True)
    S('whistle', [B(8, sy=1.04), B(8, sy=1.07, sx=0.96), B(8, sy=1.03, sx=1.01)], [90, 90, 90], True)
    S('crouch', [B(6, sy=0.9, sx=1.05), B(6, sy=0.8, sx=1.1)], [200, 600])
    S('leap', [B(2, sy=1.08, sx=0.94), B(3, sy=1.04, sx=0.96)], [120, 120], True)
    S('claw-up', [fr[0], fr[1], fr[2], fr[3]], [83, 83, 83, 551])
    S('death', [B(6, rot=6, sy=0.92), B(6, rot=-8, sy=0.86, sx=1.05), B(6, sy=0.7, sx=1.15), B(6, sy=0.6, sx=1.2)], [160, 160, 160, 320])


# ---------------------------------------------------------------- the Icicle mammoth: 100 px = 1 unit
FUR, FUR_DK, FUR_LT, TUSK = '#8a7aa6', '#6a5c88', '#a99ac2', '#f1e3c4'
TRUNK = [(112, 190, 34), (162, 160, 27), (176, 100, 21), (196, 66, 16)]


def mammoth(ice=True, dx=0, dy=0, rot=0, sx=1, sy=1, trunk=None, legs=(0, 0, 0, 0), eyes='angry', ears=0.0, mouth=0.0, sit=0.0, head=(0, 0, 0), about=(0, 0), tears=None, cracks=0, rear=0.0, blow=0):
    """In the ice: a 400 px block with legs under it and the head outside; without it, a wet shaggy calf."""
    p = Pen(1152, (576, 1080), '#2e2748', 6, 7)
    k = 1.0 if ice else 0.82
    with p.at(dx, dy, rot, sx * k, sy * k, about):
        with p.at(0, 0, 26 * rear, about=(-110, 60)):
            def leg(x, far, q):
                y0 = 120 - 60 * sit
                f = p.put(p.hull((x, y0, 40), (x + 34 * q, 30, 36)), FUR_DK if far else FUR)
                for t in (-18, 2, 22):
                    p.put(p.ell(x + 34 * q + t, 6, 10, 9), TUSK, clip=f)
            leg(-70, True, legs[2]); leg(106, True, legs[3])
            p.put(p.tube([(-150, 170 - 60 * sit, 12), (-186, 140 - 60 * sit, 9), (-196, 104 - 50 * sit, 14)]), FUR_DK)
            with p.at(0, -52 * sit):
                b = p.put(np.maximum(p.hull((-96, 168, 84), (40, 176, 92)), p.hull((-20, 220, 70), (60, 214, 60))), FUR)
                rnd = random.Random(3)
                for i in range(9):                                              # locks of wet fur
                    x = -150 + i * 30; y = 92 + rnd.uniform(-8, 10)
                    p.put(p.poly([(x, y + 40), (x + 34, y + 40), (x + 14, y - 16)]), FUR_DK, clip=b)
                p.put(p.hull((-60, 252, 18), (40, 262, 20)), FUR_LT, clip=b)
            leg(-106, False, legs[0]); leg(70, False, legs[1])
            if ice:
                hull_ = [(-196, 76), (-214, 190), (-176, 306), (-78, 372), (36, 364), (102, 300), (112, 214), (84, 112), (20, 74)]
                g = p.poly(hull_)
                p.cv.comp(g, hexc('#a9dcf2', 150)); line = cv2.subtract(da.dilate(g, 7 * da.SS), g); p.cv.comp(line, hexc('#3f76a8'))
                for f, c in (([(-196, 76), (-214, 190), (-176, 306), (-150, 200)], '#7fbfe4'), ([(-176, 306), (-78, 372), (36, 364), (-40, 316)], '#e4f6fd'), ([(84, 112), (112, 214), (102, 300), (70, 210)], '#8fcbe8')):
                    p.cv.comp(np.minimum(p.poly(f), g), hexc(c, 170))
                p.stroke([(-120, 330), (-90, 250)], 5, '#ffffff', clip=g); p.stroke([(-96, 336), (-78, 290)], 4, '#ffffff', clip=g)
                p.put(p.hull((-128, 350, 20), (-60, 378, 24), (24, 370, 20)), '#f6fbff')
                for c in range(cracks):
                    x = -120 + c * 80
                    p.stroke([(x, 320), (x + 22, 260), (x - 8, 210), (x + 26, 150)], 4, '#f6fbff', clip=g)
            with p.at(head[0], head[1] - 52 * sit, head[2], about=(60, 220)):
                with p.at(40, 250, -24 * ears):
                    e = p.put(p.hull((0, 0, 30), (-44, -10, 44), (-30, -64, 24)), FUR_DK); p.put(p.hull((-30, -14, 22), (-24, -48, 12)), '#b79bb4', clip=e)
                if mouth:
                    p.put(p.hull((104, 160, 30), (132, 140 - 30 * mouth, 22)), FUR_DK); p.put(p.hull((110, 164, 20), (136, 150 - 24 * mouth, 16)), '#6b2f3a')
                h = p.put(p.hull((70, 236, 74), (112, 204, 52)), FUR); p.put(p.ell(84, 168, 60, 18), FUR_DK, clip=h)
                p.put(p.tube([(110, 160, 13), (168, 120, 13), (222, 140, 11), (236, 190, 6)]), TUSK)
                p.eye(138, 244, 18, eyes, (0.35, 0), FUR_LT, bulge=True)
                t = trunk or TRUNK
                tr = p.put(p.tube(t), FUR)
                for a, b_ in zip(t, t[1:]):
                    mx, my = (a[0] + b_[0]) / 2, (a[1] + b_[1]) / 2; p.stroke([(mx - 12, my - 2), (mx + 14, my + 3)], 2.6, FUR_DK, clip=tr)
                p.put(p.tube([(96, 168, 14), (150, 112, 15), (208, 122, 12), (232, 170, 6)]), TUSK)
                p.eye(98, 250, 23, eyes, (0.35, 0), FUR_LT, bulge=True)
                for i, x in enumerate((20, 44, 68, 92, 112)):                   # the fringe
                    p.put(p.hull((x, 306 - abs(i - 2) * 6, 20), (x + 10, 276 - abs(i - 2) * 3, 9)), FUR_LT)
                if tears is not None:
                    for i in range(3):
                        y = 222 - (tears + i * 24) % 72
                        p.put(p.hull((132 + 4 * i, y + 8, 4), (132 + 4 * i, y, 8)), '#a9dcf2', 4)
                if blow:
                    for i in range(3):
                        p.put(p.ell(t[-1][0] + 34 + 26 * i, t[-1][1] + 8 * i + blow * 3, 12 + 5 * i), '#f6fbff', 4)
    return p.image()


def make_mammoth():
    def S(e, f, ms, loop=False):
        save('bosses/icicle-mammoth', 'icicle-mammoth_' + e, f, ms, loop, (576, 1080), None, 2.0)
    up = [(112, 190, 34), (168, 214, 27), (206, 280, 21), (190, 346, 15)]
    back = [(112, 190, 34), (150, 250, 27), (120, 330, 21), (52, 372, 16)]
    fwd = [(112, 190, 34), (180, 196, 27), (244, 206, 21), (292, 214, 16)]
    curl = [(112, 190, 34), (158, 150, 27), (180, 108, 21), (150, 84, 15)]
    trot = [(0.8, -0.8, -0.8, 0.8), (0, 0, 0, 0), (-0.8, 0.8, 0.8, -0.8), (0, 0, 0, 0)]

    def sway(k):
        return [(x + 8 * k * i, y, r) for i, (x, y, r) in enumerate(TRUNK)]
    for out, sk in ((False, ''), (True, 'out_')):
        M = lambda **kw: mammoth(ice=not out, **kw)  # noqa: E731
        S(sk + 'idle', [M(sy=1 + 0.012 * k, trunk=sway(k), eyes=e) for k, e in ((0, 'half'), (1, 'half'), (0, 'half'), (-1, 'shut'))], [190] * 4, True)
        S(sk + 'walk', [M(legs=trot[i], dy=8 * (i % 2), rot=(1.5, 0, -1.5, 0)[i], trunk=sway((1, 0, -1, 0)[i])) for i in range(4)], [110] * 4, True)
        S(sk + 'paw', [M(rot=-3, legs=(0, 0.9, 0, 0), head=(6, -20, -14), trunk=curl), M(rot=-4, legs=(0, -0.7, 0, 0), head=(10, -30, -18), trunk=curl, blow=1)], [200, 200], True)
        S(sk + 'ram', [M(rot=-5, sx=1.08, sy=0.94, legs=tuple(1.1 * q for q in trot[i]), head=(16, -34, -20), trunk=curl, ears=-1.2) for i in (0, 2)], [70, 70], True)
        S(sk + 'dazed', [M(rot=3 * k, sit=0.6, eyes='x', trunk=sway(-2 * k), ears=0.5) for k in (-1, 1)], [190, 190], True)
        S(sk + 'react', [M(dy=20, sy=1.05, eyes='wide', trunk=up, mouth=0.8, ears=-1, cracks=0 if out else 2), M(eyes='wide', trunk=up, mouth=0.6, cracks=0 if out else 3), M(sy=0.95, sx=1.03, trunk=curl, cracks=0 if out else 3), M()], [150] * 4)
    S('trunk-back', [mammoth(trunk=curl, head=(0, 0, 4)), mammoth(trunk=back, head=(-8, 6, 12), rot=3)], [180, 620])
    S('throw', [mammoth(trunk=fwd, head=(14, -6, -10), rot=-3, mouth=0.4), mammoth(trunk=curl, head=(6, -10, -8))], [140, 500])
    S('inhale', [mammoth(sy=1.03, trunk=up, ears=-0.5), mammoth(sy=1.08, sx=1.02, trunk=up, ears=-1, head=(-10, 10, 12), eyes='shut')], [200, 700])
    S('roar', [mammoth(trunk=up, mouth=1.0, ears=-1.2, head=(10 + 4 * k, 0, -4 * k), eyes='shut') for k in (0, 1)], [70, 70], True)
    S('spent', [mammoth(sit=0.5, eyes='shut', mouth=0.5, trunk=sway(k), sy=1 + 0.02 * k) for k in (0, 1)], [200, 200], True)
    O = lambda **kw: mammoth(ice=False, **kw)  # noqa: E731
    S('out_rear', [O(rear=0.6, trunk=up, mouth=0.5, eyes='wide'), O(rear=1.0, trunk=up, mouth=0.8, eyes='wide', legs=(0, 0.6, 0, 0.8))], [160, 640])
    S('out_stomp', [O(sy=0.9, sx=1.06, trunk=curl, head=(6, -20, -10)), O(trunk=curl, rear=0.4), O(sy=0.9, sx=1.06, trunk=curl, head=(6, -20, -10)), O(rear=0.3, trunk=curl)], [212, 213, 212, 213], True)
    S('out_spent', [O(sit=0.6, eyes='shut', mouth=0.5, trunk=sway(k), sy=1 + 0.02 * k) for k in (0, 1)], [200, 200], True)
    S('out_sniff', [O(sit=0.5, eyes='half', head=(0, -10, -6), trunk=curl), O(sit=0.9, eyes='shut', head=(0, -20, -12), trunk=curl, tears=0)], [200, 600])
    S('out_sulk', [O(sit=1, eyes='shut', mouth=0.7, trunk=up, tears=18 * i, rot=2 * (-1) ** i) for i in range(4)], [90] * 4, True)
    S('death', [O(sit=0.6, eyes='wide', mouth=0.7, trunk=up), O(sit=1, eyes='shut', mouth=0.5, trunk=curl, rot=-4), O(sit=1, eyes='x', trunk=sway(0), sy=0.86, sx=1.08), O(sit=1, eyes='x', trunk=sway(0), sy=0.8, sx=1.12)], [180, 180, 180, 320])
    S('out_wipe', [O(sit=1, eyes='shut', trunk=[(112, 190, 34), (176, 196, 27), (190, 244, 21), (146 + 10 * k, 246, 15)]) for k in (0, 1)], [160, 160], True)


# ---------------------------------------------------------------- effects
def make_fx():
    def S(e, f, ms, loop=False, pivot=(128, 128)):
        save('vfx', 'vfx_' + e, f, ms, loop, pivot)

    def scatter(n, frames, seed, one, reach, fall, flat=1.0, line='#6d7fa0', pivot=(128, 128)):
        out = []
        for i in range(frames):
            p = Pen(256, pivot, line, 3, 0); t = (i + 0.6) / frames; rnd = random.Random(seed)
            for k in range(n):
                a = k / n * 2 * math.pi + rnd.uniform(-0.3, 0.3); d = (0.2 + 0.8 * t ** 0.7) * reach * rnd.uniform(0.35, 1)
                with p.at(math.cos(a) * d, math.sin(a) * d * flat - fall * t * t, math.degrees(a) + 90 * t):
                    one(p, k, 1 - 0.75 * t)
            out.append(p.image())
        return out

    def blob(p, k, s):
        p.put(p.ell(0, 0, (26, 19, 14)[k % 3] * s), ('#fffdf4', '#f1ecdc')[k % 2])

    def flake(p, k, s):
        r = (11, 8, 6)[k % 3] * (0.4 + 0.6 * s)
        for a in (0, 60, 120):
            c, q = math.cos(math.radians(a)) * r, math.sin(math.radians(a)) * r
            p.stroke([(-c, -q), (c, q)], 2.4, '#eaf7fd')

    def stone(p, k, s):
        r = (20, 14, 10)[k % 3] * (0.5 + 0.5 * s)
        p.put(p.poly([(r, 0), (r * 0.5, r * 0.8), (-r * 0.6, r * 0.8), (-r, -r * 0.1), (-r * 0.3, -r), (r * 0.7, -r * 0.7)]), ('#6f94a0', '#4f6f80', '#86a6ae')[k % 3], 4)
    fr = []
    for i in range(6):                                         # cold breath along the floor: pale tongues and flakes instead of fire
        p = Pen(256, (128, 238), '#5b83a6', 3, 0); ph = i * math.pi / 3
        for k, (x, h, w) in enumerate(((-92, 44, 24), (-48, 66, 30), (0, 52, 28), (46, 70, 30), (92, 46, 24))):
            hh = h * (1 + 0.14 * math.sin(ph + k * 1.9)); sway = 8 * math.sin(ph + k)
            b = p.put(p.poly([(x - w, -4), (x - w * 0.7 + sway * 0.4, hh * 0.55), (x + sway, hh), (x + w * 0.6 + sway * 0.4, hh * 0.5), (x + w, -4)]), '#bfe3f2')
            p.put(p.poly([(x - w * 0.5, -4), (x + sway * 0.5, hh * 0.6), (x + w * 0.5, -4)]), '#eaf7fd', clip=b)
        for k in range(4):
            y = (i * 18 + k * 34) % 110 + 30; x = -80 + k * 52 + 6 * math.sin(ph + k)
            for a in (0, 60, 120):
                c, q = math.cos(math.radians(a)) * 7, math.sin(math.radians(a)) * 7; p.stroke([(x - c, y - q), (x + c, y + q)], 2, '#eaf7fd')
        fr.append(p.image(floor=True))
    S('frost-floor', fr, [83] * 6, True, (128, 238))
    S('foam', scatter(11, 5, 5, blob, 60, -14, 0.7, '#a7a08c'), [60] * 5)
    S('frost-dust', scatter(16, 6, 8, flake, 100, 60, 0.7), [90] * 6)
    S('rock', scatter(9, 5, 2, stone, 92, 50, 0.8, '#24363f'), [80] * 5)
    fr = []
    for i in range(4):                                         # a low crest of broth runs to the right
        p = Pen(256, (128, 220), '#2f5d74', 4, 0); h = (70, 104, 112, 84)[i]; w = math.sin(i * 1.5)
        b = p.put(p.poly([(-110, 0), (-84, h * 0.24), (-34, h * 0.62), (12, h * 0.98), (58 + 6 * w, h), (86, h * 0.78), (80, h * 0.6), (56, h * 0.66), (44, h * 0.44), (62, h * 0.16), (104, 0)]), '#7fb9c6')
        p.put(p.poly([(-110, 0), (-40, h * 0.3), (30, h * 0.5), (46, h * 0.14), (104, 0)]), '#5796aa', clip=b)
        p.stroke([(-40, h * 0.6), (12, h * 0.9), (60, h * 0.92)], 5, '#eaf7f4', clip=b)
        fr.append(p.image(floor=True))
    S('wave', fr, [70] * 4, True, (128, 220))


GROUPS = {
    'siphon': lambda: make_tim('siphon', siphon, HELD, siphon_attacks), 'pin': lambda: make_tim('pin', pin, da.SHOULDER, pin_attacks),
    'crayfish': make_crayfish, 'eel': make_eel, 'angler': make_angler, 'bog-toad': make_bog_toad, 'rabbit': make_rabbit, 'shrimp': make_shrimp, 'moth': make_moth,
    'frost-slime': make_frost_slime, 'snow-mole': make_snow_mole, 'puffball-mouse': make_puffball_mouse, 'crab': make_crab, 'mammoth': make_mammoth, 'fx': make_fx}

if __name__ == '__main__':
    for g, f in GROUPS.items():
        if want(g):
            f()
    beasts = ['enemies/' + g for g in GROUPS if g not in ('siphon', 'pin', 'crab', 'mammoth', 'fx')]
    da.contact(['tim/siphon', 'tim/pin'] + beasts + ['bosses/crab-foreman', 'bosses/icicle-mammoth'], ('vfx_foam', 'vfx_frost-dust', 'vfx_frost-floor', 'vfx_rock', 'vfx_wave'), 'ea')
