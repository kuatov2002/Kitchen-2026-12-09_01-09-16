"""Placeholder animations of the demo: Tim with the cleaver, the bakery beasts, the Oven Basilisk, effects.
Same format as make_placeholders.py. Run: python Tools/placeholders/demo_anims.py [tim|mouse|salamander|hen|toad|boss|fx|sheet ...]
Every run ends with the contact sheet Recordings/game/demo/placeholders.png."""
import colorsys
import glob
import json
import math
import os
import random
import sys
from contextlib import contextmanager

import cv2
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(__file__))
import tim  # noqa: E402
from draw import Canvas, SS, dilate, hexc, pol, shade  # noqa: E402
from make_placeholders import OUT, ROOT, approved_frames, save_anim, save_sprite  # noqa: E402

cv2.setNumThreads(2)   # playtests run on the same machine
ONLY = set(sys.argv[1:])


def want(g):
    return not ONLY or g in ONLY


def save(folder, name, frames, ms, loop, pivot, hit=None, world_scale=1.0):
    """save_anim with the self-check: timing fits the frames, nothing is cut by the cell edge, no danger magenta inside."""
    assert len(frames) == len(ms), name
    for i, f in enumerate(frames):
        a = np.asarray(f)
        edge = np.concatenate([a[:3, :, 3].ravel(), a[-3:, :, 3].ravel(), a[:, :3, 3].ravel(), a[:, -3:, 3].ravel()])
        if edge.max() > 40:
            print(f'  CLIPPED {name} frame {i}')
        s = a[::4, ::4].reshape(-1, 4).astype(int)
        s = s[s[:, 3] > 200]
        assert not ((s[:, 0] > 190) & (s[:, 1] < 90) & (s[:, 2] > 130)).any(), f'magenta in {name}'
    save_anim(folder, name, frames, ms, loop, hit, pivot, world_scale)


# ---------------------------------------------------------------- Tim with the cleaver
STEEL, EDGE, STEEL_DK = hexc('#8f8a94'), hexc('#d9d4d8'), hexc('#6f6a76')


def cleaver(cv, hand, ang, edge=-1):
    """110 px: wooden handle 42, blade 68x50. edge: side of the sharp edge, -1 is clockwise of the handle direction."""
    L = tim.C['line']

    def at(along, across):
        return pol(pol(hand, along, ang), across * edge, ang + 90)
    h = cv.new_mask(); cv.capsule(h, at(-12, 0), at(34, 0), 8, 8); cv.part(h, tim.C['patch'], L, 4)
    b = cv.new_mask(); cv.poly(b, [at(32, -14), at(98, -14), at(102, 34), at(96, 39), at(34, 36)])
    cv.part(b, STEEL, L, 4)
    e = cv.new_mask(); cv.poly(e, [at(34, 26), at(102, 28), at(102, 34), at(96, 39), at(34, 36)]); cv.part(e, EDGE)
    o = cv.new_mask(); cv.ellipse(o, at(88, -3), 5, 5); cv.part(o, L)


def no_weapon(*_):
    pass


class TimCanvas(Canvas):
    """The skeleton of tim.py stands 385 px tall with its soles cut by the cell; here it is 360 px and stands on y=500."""
    K, SOLE = 0.888, 518

    def poly(self, m, pts):
        return super().poly(m, [(256 + (x - 254) * self.K, 493 - (self.SOLE - y) * self.K) for x, y in pts])

    def ellipse(self, m, c, rx, ry, ang=0.0):
        return super().ellipse(m, (256 + (c[0] - 254) * self.K, 493 - (self.SOLE - c[1]) * self.K), rx * self.K, ry * self.K, ang)


def ik(sh, hand):
    """Arm angles that put the hand on the point, elbow below."""
    dx, dy = hand[0] - sh[0], sh[1] - hand[1]
    d = min(math.hypot(dx, dy), tim.UPPER + tim.FORE - 1)
    base = math.degrees(math.atan2(dy, dx))
    up = base - math.degrees(math.acos((tim.UPPER ** 2 + d * d - tim.FORE ** 2) / (2 * tim.UPPER * d)))
    e = pol(sh, tim.UPPER, up)
    return up, math.degrees(math.atan2(e[1] - hand[1], hand[0] - e[0]))


def pose(x=250, air=0, **kw):
    """A pose of tim.py with the hip put so that the lower foot stands on the floor."""
    p = tim.P(**kw)
    drop = max(-math.sin(math.radians(t)) * tim.THIGH - math.sin(math.radians(s)) * tim.SHIN for t, s in (p['legB'], p['legF']))
    p['hip'] = (x, 494 - drop - air)
    return p


SHOULDER = dict(armF=(-112, 52), pan=('shoulder', 163, 1))     # the blunt spine lies on the shoulder, the edge looks up
# near and far leg of the approved run (_attachments/game-ready/tim/pan/tim_run), frame by frame: (thigh, shin) ×2, height over the floor
RUN = [((-72, -68), (-105, 175), 0), ((-40, -122), (-52, -165), 0), ((-130, -125), (-12, -122), 4), ((-141, -148), (-20, -86), 26),
       ((-100, -180), (-74, -69), 0), ((-35, -165), (-46, -120), 0), ((-18, -124), (-128, -125), 4), ((-18, -86), (-145, -150), 26)]


def level_smear(im, x0, x1, y, h):
    """A flat crescent for the level slash: tim.draw only knows arcs around the shoulder."""
    cv = Canvas(512, 512)
    n = 30
    top = [(x0 + (x1 - x0) * i / n, y - h * math.sin(math.pi * i / n) ** 0.8) for i in range(n + 1)]
    low = [(x0 + (x1 - x0) * i / n, y + h * 0.35 * math.sin(math.pi * i / n)) for i in range(n, -1, -1)]
    m = cv.new_mask(); cv.poly(m, top + low); cv.part(m, tim.SMEAR, tim.SMEAR_LINE, 2)
    return Image.alpha_composite(cv.image(), im)


def run_frames(empty):
    out = []
    for i, (near, far, air) in enumerate(RUN):
        s = math.cos(i / 8 * 2 * math.pi)                      # arms go against the legs
        arm = dict(armF=(-90 - 42 * s, -22 - 30 * s), armB=(-90 + 42 * s, -22 + 30 * s)) if empty else dict(SHOULDER, armB=(-112 + 14 * s, -28))
        out.append(tim.draw(pose(x=250, air=air, lean=14, legF=near, legB=far, head=-4, **arm)))
    return out


def make_tim():
    F = 'tim/cleaver'
    tim.Canvas, tim.WEAPON = TimCanvas, cleaver
    names = []

    def sv(end, frames, ms, loop=False, hit=None):
        names.append('tim_cleaver_' + end)
        save(F, names[-1], frames, ms, loop, (256, 500), hit)
    D = lambda **kw: tim.draw(pose(**kw))  # noqa: E731
    lunge = dict(legB=(-122, -98), legF=(-52, -96))
    deep = dict(legB=(-140, -104), legF=(-36, -100))

    def idle(**arm):
        out = []
        for i in range(6):
            b = math.sin(i / 6 * 2 * math.pi)
            out.append(D(lean=8 + 2 * b, head=-2 * b, eyes='closed' if i == 4 else 'half', **arm))
        return out
    sv('idle', idle(**SHOULDER), [125] * 6, True)
    sv('run', run_frames(False), [83] * 8, True)
    rise = dict(air=14, lean=4)
    sv('jump-rise', [D(**rise, legB=(-120, -70), legF=(-30, -110), armB=(-140, -110), **SHOULDER),
                     D(**rise, legB=(-115, -75), legF=(-35, -105), armB=(-150, -120), **SHOULDER)], [83, 83], True)
    sv('jump-fall', [D(air=14, lean=2, legB=(-100, -70), legF=(-60, -100), armB=(-160, 170), eyes='wide', **SHOULDER),
                     D(air=14, lean=2, legB=(-104, -74), legF=(-56, -96), armB=(-168, 162), eyes='wide', **SHOULDER)], [83, 83], True)

    quick = [67, 50, 50, 66, 67]
    end = D(lean=10, armB=(-110, -90), **SHOULDER)
    # 1: down, 2: up, 3: level, 4: down from behind the head
    sv('attack-1', [D(x=246, lean=-4, armF=(95, 130), pan=('hand', 118), armB=(-60, -20)),
                    D(x=240, lean=14, armF=(-40, 0), pan=('hand', -18), smear=(112, -16, 118, 190), armB=(-150, -130), **lunge),
                    D(x=240, lean=18, armF=(-62, -40), pan=('hand', -62), smear=(20, -58, 138, 186), armB=(-160, -140), **lunge),
                    D(x=242, lean=14, armF=(-66, -50), pan=('hand', -66), armB=(-140, -120), **lunge), end], quick, hit=1)
    sv('attack-2', [D(x=244, lean=18, armF=(-108, -84), pan=('hand', -96, 1), armB=(-140, -120), **lunge),
                    D(x=240, lean=8, armF=(-38, 12), pan=('hand', 26, 1), smear=(-92, 24, 118, 190), armB=(-130, -110), **lunge),
                    D(x=242, lean=0, armF=(28, 74), pan=('hand', 78, 1), smear=(-6, 72, 138, 186), armB=(-120, -100), **lunge),
                    D(x=246, lean=-2, armF=(40, 92), pan=('hand', 100, 1), armB=(-110, -90)), end], quick, hit=1)
    sv('attack-3', [D(x=246, lean=2, armF=(-160, 170), pan=('hand', 176, 1), armB=(-40, 0)),
                    level_smear(D(x=236, lean=14, armF=(-42, 16), pan=('hand', 0), armB=(-160, -170), **lunge), 60, 500, 250, 44),
                    level_smear(D(x=236, lean=16, armF=(-40, 4), pan=('hand', -8), armB=(-165, -175), **lunge), 270, 500, 250, 26),
                    D(x=240, lean=14, armF=(-56, -14), pan=('hand', -24), armB=(-140, -130), **lunge), end], quick, hit=1)
    sv('attack-4', [D(x=244, lean=-8, armF=(125, 165), pan=('hand', 160), armB=(-50, 10), eyes='wide'),
                    D(x=240, lean=20, armF=(-30, -14), pan=('hand', -34), smear=(140, -32, 112, 194), armB=(-160, -140), **lunge),
                    D(x=240, lean=24, armF=(-64, -56), pan=('hand', -76), smear=(0, -74, 138, 186), armB=(-165, -145), **lunge),
                    D(x=242, lean=18, armF=(-70, -60), pan=('hand', -78), armB=(-140, -120), **lunge), end], quick, hit=1)
    sv('attack-5', [D(x=248, lean=-8, armF=(100, 128), pan=('hand', 124), armB=(-60, 0), legF=(-60, -110)),
                    D(x=244, lean=-16, armF=(118, 150), pan=('hand', 166), armB=(-40, 20), eyes='wide', legB=(-100, -95), legF=(-30, -120)),
                    D(x=238, lean=32, armF=(-40, -34), pan=('hand', -48), smear=(140, -46, 108, 204), armB=(-185, -165), **deep),
                    D(x=238, lean=36, armF=(-56, -46), pan=('hand', -62), smear=(8, -60, 140, 194), armB=(-185, -165), **deep),
                    D(x=238, lean=36, armF=(-58, -48), pan=('hand', -64), armB=(-180, -160), **deep),
                    D(x=242, lean=24, armF=(-70, -40), pan=('hand', -50), armB=(-140, -120), **lunge), end], [100, 67, 50, 66, 67, 75, 75], hit=2)

    sv('throw', [D(x=246, lean=-8, armF=(110, 150), pan=('hand', 150), armB=(-30, 10)),
                 D(x=242, lean=-14, armF=(130, 176), pan=('hand', 178), armB=(-20, 14), legF=(-40, -116)),
                 D(x=240, lean=24, armF=(4, 2), pan=('off',), smear=(130, 4, 108, 150), armB=(-165, -150), **lunge),
                 D(x=240, lean=26, armF=(-34, -22), pan=('off',), armB=(-165, -145), **lunge),
                 D(x=246, lean=12, armF=(-74, -40), pan=('off',), armB=(-110, -80))], [50, 50, 67, 67, 66], hit=2)
    hang = dict(armF=(-84, -62), armB=(-104, -84), pan=('off',))
    sv('empty-idle', idle(**hang), [125] * 6, True)
    tim.WEAPON = no_weapon
    sv('empty-run', run_frames(True), [83] * 8, True)
    tim.WEAPON = cleaver
    sv('catch', [D(x=244, lean=-4, armF=(10, 42), pan=('hand', 60), armB=(-130, -100), eyes='wide', legF=(-64, -100)),
                 D(x=248, lean=0, armB=(-110, -90), eyes='closed', armF=(-112, 52), pan=('shoulder', 150, 1))], [60, 60])

    # the poses shared with the pan, same names and timing: the plain ones come from tim.anims() with the weapon swapped
    shared = tim.anims()
    for n in ('plop-dive', 'bong', 'bong-hit', 'roll'):
        fr, ms, loop, hit = shared['tim_' + n]
        sv(n, fr, ms, loop, hit)
    # redrawn: with the pan these leave the cell or hide the face
    squat = dict(x=244, lean=40, legB=(-160, -60), legF=(-20, -110), armB=(-190, -170))
    sv('plop-land', [level_smear(D(**squat, armF=(-60, -80), pan=('hand', -10)), 150, 500, 486, 30),
                     D(**squat, armF=(-62, -82), pan=('hand', -12)),
                     D(x=246, lean=32, legB=(-150, -70), legF=(-30, -105), armF=(-56, -64), pan=('hand', -20)),
                     D(x=248, lean=18, legB=(-120, -85), legF=(-55, -100), armF=(-70, 0), pan=('hand', 40)),
                     D(**SHOULDER)], [67] * 5, hit=2)
    sv('hurt', [D(x=262, lean=-18, armF=(150, 100), pan=('hand', 70), armB=(-150, 160), eyes='wide', mouth='o', head=8, legF=(-64, -80)),
                D(x=258, lean=-22, armF=(140, 92), pan=('hand', 60), armB=(-155, 160), eyes='wide', mouth='o', head=10, legF=(-56, -74)),
                D(x=254, lean=-12, armF=(-120, -60), pan=('hand', -50), eyes='closed', head=6),
                D(lean=0, **SHOULDER)], [83] * 4)
    sn = []
    for i in range(9):
        up = min(1.0, i / 2) if i < 7 else (8 - i) / 2
        chew = 2 <= i <= 6
        p = pose(lean=6, head=-3 + (2 if i % 2 else 0), eyes='closed' if 3 <= i <= 5 else 'half',
                 mouth=('chew' if i % 2 == 0 else 'o') if chew else 'flat', armB=(-128, -112), pan=('back_hand', -118))
        sh = pol(p['hip'], tim.TORSO, 90 - p['lean'])
        low, high = (p['hip'][0] + 34, p['hip'][1] + 4), (sh[0] + 44, sh[1] - 4)    # apron pocket -> under the mouth
        hand = tuple(a + (b - a) * up for a, b in zip(low, high))
        p['armF'] = ik((sh[0] + 4, sh[1] + 8), hand)
        if i < 7:
            p['food'] = (hand[0] + 2, hand[1] - 12)
        sn.append(tim.draw(p))
    sv('snack', sn, [67] * 9)
    lie = dict(eyes='closed', pan=('off',))
    death = [pose(x=262, lean=-18, eyes='wide', mouth='o', armF=(150, 100), pan=('hand', 80), legF=(-64, -80)),
             pose(x=270, lean=-42, eyes='wide', mouth='o', armF=(150, 120), armB=(-160, 170), pan=('hand', 96), legB=(-80, -100), legF=(-30, -80)),
             dict(tim.P(lean=-70, armF=(50, 20), armB=(170, 150), legF=(10, -40), legB=(-10, -60), **lie), hip=(266, 406)),
             dict(tim.P(lean=-90, armF=(10, -14), armB=(-10, -4), legF=(16, -36), legB=(-2, -24), **lie), hip=(262, 456)),
             dict(tim.P(lean=-95, armF=(-4, -8), armB=(-10, -4), legF=(-8, -16), legB=(-10, -14), **lie), hip=(262, 456))]
    death.append(death[-1])
    fr = []
    for i, p in enumerate(death):
        im = tim.draw(p)
        if i >= 2:                                             # the cleaver has left the hand and sticks in the floor
            cv = TimCanvas(512, 512); cleaver(cv, (52, 432) if i > 2 else (116, 330), -82 if i > 2 else 150, 1); cv.outline(tim.C['line'], 7)
            c = np.array(cv.image()); c[497:, :, 3] = 0
            im = Image.alpha_composite(Image.fromarray(c, 'RGBA'), im)
        fr.append(im)
    sv('death', fr, [83] * 6)
    tim.Canvas, tim.WEAPON = Canvas, tim.draw_pan

    cv = Canvas(256, 256); cleaver(cv, (84, 138), 0); cv.outline(tim.C['line'], 7)      # a little larger than in the hand: it spins in the air
    save_sprite('props', 'cleaver', cv.image())
    print('Tim with the cleaver:', ', '.join(names))


# ---------------------------------------------------------------- pen: shapes in the beast's own space
class Pen:
    """x forward, y up from the pivot on the floor; at() nests a moved, turned, stretched space; the line keeps its width."""

    def __init__(self, size, pivot, line, lw=4, out=5):
        self.cv, self.line, self.lw, self.out, self.pivot = Canvas(size, size), hexc(line), lw, out, pivot
        self.M = [np.array([[1, 0, pivot[0]], [0, -1, pivot[1]], [0, 0, 1]], float)]

    @contextmanager
    def at(self, x=0, y=0, rot=0, sx=1, sy=1, about=(0, 0)):
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        m = np.array([[c * sx, -s * sy, x + about[0]], [s * sx, c * sy, y + about[1]], [0, 0, 1]])
        self.M.append(self.M[-1] @ m @ np.array([[1, 0, -about[0]], [0, 1, -about[1]], [0, 0, 1]], float))
        yield
        self.M.pop()

    def px(self, pts):
        return [tuple(self.M[-1][:2] @ (x, y, 1)) for x, y in pts]

    # masks
    def poly(self, pts, m=None):
        return self.cv.poly(self.cv.new_mask() if m is None else m, self.px(pts))

    def ell(self, x, y, rx, ry=None, ang=0):
        ry = rx if ry is None else ry
        a = math.radians(ang)
        return self.poly([(x + math.cos(t) * rx * math.cos(a) - math.sin(t) * ry * math.sin(a),
                           y + math.cos(t) * rx * math.sin(a) + math.sin(t) * ry * math.cos(a)) for t in np.linspace(0, 2 * math.pi, 49)[:-1]])

    def hull(self, *circles, m=None):
        """Convex body around circles (x, y, r)."""
        pts = np.array(self.px([(x + math.cos(t) * r, y + math.sin(t) * r) for x, y, r in circles for t in np.linspace(0, 2 * math.pi, 33)[:-1]]), np.float32)
        return self.cv.poly(self.cv.new_mask() if m is None else m, cv2.convexHull(pts)[:, 0])

    def tube(self, pts):
        """Smooth bent body through (x, y, r): tails, necks, long trunks."""
        p = np.array([pts[0]] + list(pts) + [pts[-1]], float)
        s = [0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
             for a, b, c, d in zip(p, p[1:], p[2:], p[3:]) for t in np.linspace(0, 1, 8, endpoint=False)] + [p[-1]]
        m = self.cv.new_mask()
        for a, b in zip(s, s[1:]):
            self.hull(a, b, m=m)
        return m

    # paint
    def put(self, mask, col, lw=None, line=None, clip=None):
        """lw=0 paints without a line; clip keeps the paint inside another mask (spots, shade)."""
        if clip is not None:
            mask, lw = np.minimum(mask, clip), 0
        self.cv.part(mask, hexc(col) if isinstance(col, str) else col, self.line if line is None else hexc(line), self.lw if lw is None else lw)
        return mask

    def stroke(self, pts, w, col=None, clip=None):
        m = self.cv.new_mask()
        for a, b in zip(pts, pts[1:]):
            self.hull((*a, w), (*b, w), m=m)
        self.put(m, self.line if col is None else col, 0, clip=clip)

    def eye(self, x, y, r, mode='open', look=(0.3, 0.0), lid='#8d868a', iris='#fff8ee', bulge=False):
        if bulge and mode in ('x', 'shut'):                    # the eye sticks out of the head: the lid is seen
            self.put(self.ell(x, y, r), lid)
        if mode == 'x':
            k = r * 0.7
            self.stroke([(x - k, y - k), (x + k, y + k)], r * 0.17); self.stroke([(x - k, y + k), (x + k, y - k)], r * 0.17)
            return
        if mode == 'shut':
            self.stroke([(x + r * math.cos(t), y + r * 0.1 - r * 0.45 * math.sin(t)) for t in np.linspace(0, math.pi, 9)], r * 0.16)
            return
        white = self.put(self.ell(x, y, r, r * 1.08), iris, self.lw * 0.75)
        pr = r * (0.26 if mode == 'wide' else 0.42)
        self.put(self.ell(x + look[0] * r, y + look[1] * r, pr, pr * 1.1), self.line, clip=white)
        if mode == 'half':
            self.put(self.poly([(x - 2 * r, y + 2 * r), (x + 2 * r, y + 2 * r), (x + 2 * r, y + r * 0.1), (x - 2 * r, y + r * 0.1)]), lid, clip=white)
            self.stroke([(x - r, y + r * 0.1), (x + r, y + r * 0.1)], self.lw * 0.4)
        if mode == 'angry':
            self.put(self.poly([(x - 2 * r, y + 2.4 * r), (x + 2 * r, y + 2 * r), (x + 2 * r, y - r * 0.1), (x - 2 * r, y + r * 1.1)]), lid, clip=white)
            self.stroke([(x - r, y + r * 0.8), (x + r, y + r * 0.2)], self.lw * 0.5)

    def flame(self, x, y, h, w, phase, rot=0):
        """A tongue of fire growing from (x, y), rot turns it from upright."""
        with self.at(x, y, rot):
            for k, (col, s) in enumerate([('#e8641f', 1.0), ('#ffb531', 0.64), ('#fff0b0', 0.32)]):
                def side(q):
                    return [(q * (0.45 + 0.55 * math.sin(math.pi * min(1, t * 1.3 + 0.12))) * (1 - t) ** 0.6 * w * s + math.sin(phase + t * 4) * w * 0.3 * t,
                             h * s * t) for t in np.linspace(0, 1, 14)]
                self.put(self.poly(side(-1) + side(1)[::-1]), col, None if k == 0 else 0, line='#7a2a14')

    def image(self, floor=False):
        if floor:                                              # what is stuck in the floor is not seen
            self.cv.rgba[int(self.pivot[1] * SS):] = 0
        self.cv.outline(self.line, self.out)
        return self.cv.image()


# ---------------------------------------------------------------- ash mouse: 150x110 px
MOUSE = ('#8f888c', '#6f686d', '#b8b0ae', '#d9a184', '#cf9478')   # body, far side and soot, belly, inner ear, tail and paws


def mouse(dy=0, dx=0, rot=0, sx=1, sy=1, legs=(0, 0), ears=0.0, eyes='open', look=(0.35, 0), mouth='smile', crumb=False, tail=None, head=(0, 0, 0), about=(0, 0)):
    """legs: swing of the hind and the front pair, ears: 0 up, 1 pressed back."""
    body, dark, belly, inner, skin = MOUSE
    p = Pen(384, (192, 350), '#3a2724')
    with p.at(dx, dy, rot, sx, sy, about):
        p.put(p.tube(tail or [(-58, 30, 6), (-88, 30, 5), (-106, 52, 5), (-98, 82, 4)]), skin)
        for x, k in ((-32, -legs[0]), (34, -legs[1])):
            p.put(p.hull((x, 22, 10), (x + 22 * k, 8, 7), (x + 22 * k + 8, 6, 6)), dark)
        with p.at(*head, about=(30, 48)):
            p.put(p.ell(34 - 34 * ears, 88 - 16 * ears, 20, 22 - 11 * ears, 60 * ears), dark)
        b = p.put(p.hull((-30, 40, 34), (20, 38, 28)), body)
        p.put(p.ell(0, 10, 60, 18), belly, clip=b)
        for x, y in ((-40, 58), (-18, 64), (-30, 36)):
            p.put(p.ell(x, y, 8, 6), dark, clip=b)
        for x, k in ((-40, legs[0]), (24, legs[1])):
            p.put(p.hull((x, 24, 13 if x < 0 else 9), (x + 24 * k, 9, 8), (x + 24 * k + 10, 7, 7)), body)
        with p.at(*head, about=(30, 48)):
            p.eye(66, 66, 12, eyes, look, body)
            if mouth == 'teeth':
                p.put(p.hull((50, 30, 10), (78, 24, 7)), body)
                p.put(p.hull((56, 36, 10), (84, 32, 7)), '#6b2f2a')
            h = p.put(p.hull((36, 52, 30), (84, 46, 10)), body)
            p.put(p.ell(62, 34, 26, 9), belly, clip=h)
            if mouth == 'teeth':
                p.put(p.poly([(74, 40), (92, 38), (87, 16), (80, 30), (76, 16)]), '#fff8ee', 3)
            elif mouth == 'o':
                p.put(p.ell(72, 33, 7, 8), '#6b2f2a', 3)
            else:
                p.stroke([(58, 34), (68, 31), (78, 35)], 2)
            p.put(p.ell(93, 49, 8, 7), '#a8573a', 3)
            p.eye(47, 64, 15, eyes, look, body)
            p.put(p.ell(16 - 34 * ears, 88 - 16 * ears, 23, 25 - 13 * ears, 50 * ears), body)
            p.put(p.ell(17 - 34 * ears, 87 - 16 * ears, 14, 16 - 8 * ears, 50 * ears), inner, 0)
            if crumb:
                c = p.put(p.poly([(76, 46), (98, 54), (122, 44), (126, 22), (106, 8), (82, 14), (72, 30)]), '#e3a552')
                p.put(p.poly([(70, 60), (98, 64), (130, 60), (128, 36), (98, 44), (74, 36)]), '#b5702e', clip=c)
                p.put(p.ell(100, 24, 6, 4), '#f6d79a', 0); p.put(p.ell(112, 30, 4, 3), '#f6d79a', 0)
    return p.image()


def mouse_up(k):
    """Frozen upright with round eyes, paws at the chest."""
    body, dark, belly, inner, skin = MOUSE
    p = Pen(384, (192, 350), '#3a2724')
    with p.at(2 * k, 0, 0, 1 - 0.02 * k, 1 + 0.03 * k):
        p.put(p.tube([(-26, 12, 6), (-56, 8, 5), (-84, 14, 4)]), skin)
        p.put(p.ell(34, 138, 19, 22), dark)
        p.put(p.hull((-14, 8, 8), (4, 7, 7)), body); p.put(p.hull((14, 8, 8), (32, 7, 7)), body)
        b = p.put(p.hull((0, 40, 34), (2, 84, 24)), body)
        p.put(p.ell(18, 44, 20, 36), belly, clip=b)
        p.eye(42, 112, 15, 'wide', (0.2, 0))
        p.put(p.hull((8, 100, 30), (50, 92, 9)), body)
        p.put(p.ell(40, 80, 6, 8), '#6b2f2a', 3)
        p.put(p.ell(58, 94, 8, 7), '#a8573a', 3)
        p.eye(18, 112, 18, 'wide', (0.3, 0))
        p.put(p.ell(-12, 138, 22, 25), body); p.put(p.ell(-11, 137, 13, 16), inner, 0)
        for x in (12, 30):
            p.put(p.hull((x - 8, 62, 7), (x + 4, 70 + 2 * k, 7)), skin)
    return p.image()


def make_mouse():
    def S(e, f, ms, loop=False):
        save('enemies/ash-mouse', 'ash-mouse_' + e, f, ms, loop, (192, 350))

    def t(k):
        return [(-58, 34, 6), (-88, 40 + 8 * k, 5), (-112, 50 - 8 * k, 5), (-134, 64 + 8 * k, 4)]
    trot = [(0.9, -0.9), (0.1, -0.2), (-0.9, 0.9), (-0.1, 0.2)]
    S('idle', [mouse(sy=1 + 0.02 * k, head=(0, 2 * k, 3 * k), ears=e) for k, e in ((0, 0), (1, 0), (0, 0.15), (-1, 0))], [125] * 4, True)
    S('carry', [mouse(dy=4 * (i % 2), legs=trot[i], crumb=True, head=(0, 4, 8), tail=t((-1) ** i)) for i in range(4)], [100] * 4, True)
    gallop = [(-1.2, 1.2), (0.2, 0.2), (0.9, -0.9), (0.0, 0.4)]      # stretched, landing, gathered, push
    S('run', [mouse(dy=(12, 2, 8, 0)[i], rot=(2, -6, 0, 6)[i], sx=(1.12, 1, 0.92, 1)[i], sy=(0.92, 1, 1.05, 1)[i], legs=gallop[i],
                    ears=0.45, eyes='wide', mouth='o', tail=t((-1) ** i)) for i in range(4)], [70] * 4, True)
    S('notice', [mouse(dy=14, sy=1.12, sx=0.94, eyes='wide', mouth='o', tail=[(-58, 30, 6), (-84, 44, 5), (-92, 76, 5), (-84, 106, 4)]),
                 mouse(sy=1.05, eyes='wide', mouth='o', head=(0, 4, 8))], [100, 150])
    up = [(-56, 34, 6), (-78, 58, 5), (-84, 88, 5), (-70, 112, 4)]
    S('windup', [mouse(rot=-8, ears=0.6, eyes='angry', legs=(-0.2, 0.4), about=(50, 0), tail=up),
                 mouse(rot=-23, sx=0.95, sy=0.92, ears=1, eyes='angry', legs=(-0.3, 0.6), mouth='teeth', about=(50, 0), tail=up, head=(-6, 4, 18))], [100, 400])
    S('leap', [mouse(dy=12 + 2 * i, sx=1.28, sy=0.8, rot=4, ears=1, eyes='wide', legs=(-1.7, 1.6), mouth='teeth', head=(4, 2, -2),
                     tail=[(-54, 38, 6), (-78, 44 + 6 * i, 5), (-96, 40 - 6 * i, 5), (-112, 46, 4)]) for i in (0, 1)], [80, 80], True)
    S('skid', [mouse(rot=-24 - 3 * i, dx=-16, dy=-24, ears=0.3, eyes='shut', legs=(-0.8, 1.2), about=(92, 30), mouth='o',
                     tail=[(-58, 30, 6), (-84, 50, 5), (-96, 80 + 8 * i, 5), (-82, 106 + 6 * i, 4)]) for i in (0, 1)], [150, 150])
    S('cower', [mouse_up(-1), mouse_up(1)], [120, 120], True)
    S('hurt', [mouse(dx=-8, dy=8, rot=14, sx=0.92, sy=1.06, ears=0.5, eyes='shut', mouth='o', legs=(0.8, 1.2))], [100])


# ---------------------------------------------------------------- oven salamander: 380x140 px
def salamander(h=44, legs=(0, 0, 0, 0), flat=False, crest=0.15, fire=0.0, phase=0.0, eyes='open', mouth='smile', tongue=0.0, head=(0, 0, 0), tail=0.0, wave=0.0,
               dx=0, dy=0, rot=0, sx=1, sy=1, about=(0, 0), trail=False, look=(0.35, 0)):
    """h: height of the trunk, crest 0..1 raised, fire 0..1 on the tail, tail: how high its tip is, trail: the fire lies back."""
    body, dark, belly, spot = '#d98a35', '#b36a28', '#f2c46c', '#8c4320'
    p = Pen(704, (352, 650), '#4a2314')
    with p.at(dx, dy, rot, sx, sy, about):
        tx, ty = -196 + 34 * tail, 20 + 96 * tail + 8 * wave
        trunk_tail = [(-70, h, 34), (-118, h * 0.75, 25), (-166, 18 + 22 * tail, 18), (tx, ty, 13)]
        if fire:
            for a, s, k in (((70, 0.8, 1), (104, 0.7, 2), (86, 1.15, 0)) if trail else ((38, 0.75, 1), (-30, 0.7, 2), (4, 1.0, 0))):
                p.flame(tx - 2, ty, 118 * fire * s * (1 + 0.08 * math.sin(phase + k * 2)), 30 * (0.55 + 0.45 * fire) * s, phase + k * 2, a)

        def leg(x, k, col, far):
            if flat:
                p.put(p.hull((x, h - 16, 14), (x - 34, 12, 9), (x - 44, 10, 8)), col)
                return
            f = x + 30 * k
            p.put(p.hull((x, h - 8, 18), (f, 16, 12)), col)
            m = p.hull((f - 4, 9, 9), (f + 22, 8, 8))
            for q in (6, 17, 28):
                p.hull((f + 2, 9, 7), (f + q, 6, 6), m=m)
            p.put(m, '#7e3d1f' if far else '#8f4824')
        leg(-52, legs[2], dark, True); leg(92, legs[3], dark, True)
        for i in range(7):                                     # crest along the spine, behind the trunk
            x, w = -62 + i * 27, 15
            c = crest * (1 - 0.09 * abs(i - 4))
            p.put(p.poly([(x - w, h + 22), (x - 11 - 14 * (1 - c), h + 48 + 52 * c), (x - 5 - 14 * (1 - c), h + 48 + 52 * c), (x + w, h + 22)]), '#c2562a' if i % 2 else '#e07a2c')
        b = p.put(np.maximum(p.tube(trunk_tail), p.tube([(-70, h, 34), (-20, h + 2, 40), (50, h, 38), (108, h + 8, 30)])), body)
        p.put(p.tube([(-150, 2, 12), (-70, h - 34, 18), (20, h - 38, 22), (110, h - 24, 20)]), belly, clip=b)
        for x, y, r in ((-168, 16 + 24 * tail, 9), (-124, h * 0.75 + 14, 12), (-80, h + 18, 15), (-34, h + 24, 18), (14, h + 24, 15), (58, h + 22, 17), (-56, h - 4, 8), (34, h + 2, 9)):
            p.put(p.ell(x, y, r, r * 0.7), spot, clip=b)
        p.put(p.ell(tx - 4, ty, 26), '#e8641f', clip=b)        # the warm tip of the tail
        leg(-70, legs[0], body, False); leg(74, legs[1], body, False)
        with p.at(*head, about=(110, h + 10)):
            y = h + 24
            p.eye(150, y + 30, 16, eyes, look, body, bulge=True)
            gape = dict(smile=0, shut=0, hiss=15, pant=13, o=11)[mouth]
            if gape:
                p.put(p.hull((122, y - 14, 20), (172, y - 22 - gape, 9)), belly)
                p.put(p.hull((138, y - 12, 8), (178, y - 14, 6 + gape * 0.5)), '#6b2419')
            if tongue:
                p.put(p.tube([(160, y - 18, 8), (190, y - 21 - 6 * tongue, 9), (190 + 30 * tongue, y - 24 - 8 * tongue, 10)]), '#de7f55')
            hd = p.put(p.hull((120, y, 32), (182, y - 4, 17)), body)
            p.put(p.hull((130, y - 34, 16), (190, y - 28, 14)), belly, clip=hd)
            p.put(p.ell(112, y + 18, 13, 9), spot, clip=hd)
            p.put(p.ell(190, y + 4, 3, 2.5), p.line, 0)
            if not gape:
                p.stroke([(140, y - 14), (166, y - 16), (194, y - 10)], 2.4)
            p.eye(126, y + 30, 20, eyes, look, body, bulge=True)
    return p.image()


def make_salamander():
    def S(e, f, ms, loop=False):
        save('enemies/oven-salamander', 'oven-salamander_' + e, f, ms, loop, (352, 650))
    walk = [(1, -1, -1, 1), (0.2, -0.1, 0.1, 0), (-1, 1, 1, -1), (-0.1, 0.2, 0, 0.1)]
    ph = [i * math.pi / 2 for i in range(4)]
    S('idle', [salamander(h=36 + k, flat=True, eyes=e, tongue=t, mouth='pant' if t else 'smile', head=(0, -14 + k, -4), wave=k, sy=1 + 0.012 * k)
               for k, e, t in ((0, 'half', 0), (1.5, 'half', 0), (0, 'shut', 0.2), (-1.5, 'half', 0))], [150] * 4, True)
    S('walk', [salamander(legs=walk[i], h=46 + 3 * (i % 2), wave=math.sin(ph[i]), head=(0, 2 * (i % 2), 2 * math.sin(ph[i])), tail=0.1) for i in range(4)], [90] * 4, True)
    S('back', [salamander(legs=walk[3 - i], h=46 + 3 * (i % 2), rot=3, wave=math.sin(ph[i]), head=(-10, 2, 6), tail=0.3, crest=0.8, eyes='angry', mouth='hiss',
                          about=(-60, 0)) for i in range(4)], [90] * 4, True)
    S('notice', [salamander(h=54, crest=0.7, eyes='wide', mouth='o', head=(0, 10, 12), tail=0.5, legs=(0.2, -0.2, 0, 0)),
                 salamander(h=50, crest=1, eyes='angry', mouth='hiss', head=(0, 6, 8), tail=0.6, legs=(-0.2, 0.3, 0, 0.2))], [120, 180])
    S('windup', [salamander(h=40, crest=1, eyes='angry', mouth='shut', head=(-6, -12, 0), tail=0.75, fire=0.35, phase=0, legs=(-0.4, 0.5, -0.4, 0.5)),
                 salamander(h=34, crest=0.8, eyes='angry', mouth='shut', head=(-12, -20, -2), tail=0.95, fire=0.75, phase=1.5, legs=(-0.6, 0.7, -0.6, 0.7), dx=-6),
                 salamander(h=31, crest=0.7, eyes='angry', mouth='hiss', head=(-16, -22, -2), tail=1.05, fire=1.1, phase=3, legs=(-0.7, 0.8, -0.7, 0.8), dx=-12, sx=0.97)],
      [120, 180, 400])
    S('dash', [salamander(h=31, flat=True, crest=0, eyes='angry', mouth='shut', head=(8, -20, -2), tail=0.25, fire=0.95, phase=ph[i], trail=True, wave=math.sin(ph[i]),
                          sx=1.06, sy=0.95, dx=26) for i in range(4)], [60] * 4, True)
    S('spent', [salamander(h=30 + 2 * i, flat=True, crest=0, eyes='half', mouth='pant', tongue=1, head=(0, -10, -4), look=(0.2, -0.4)) for i in (0, 1)], [250, 250], True)
    S('hurt', [salamander(h=48, crest=0.4, eyes='shut', mouth='o', head=(-16, 12, 22), tail=0.5, sx=0.95, sy=1.05, legs=(0.6, 1, 0.4, 0.8))], [100])
    S('bonk', [salamander(h=32, flat=True, crest=0.1, eyes='x', mouth='pant', tongue=0.8, head=(0, -12 + 4 * i, -6 + 12 * i), wave=i) for i in (0, 1)], [120, 120], True)


# ---------------------------------------------------------------- fire hen: 200x200 px without wings
def hen(dx=0, dy=0, rot=0, sx=1, sy=1, about=(0, 0), wings=None, legs='stand', head=(0, 0, 0), eyes='open', beak=0.0, comb=1.0, phase=0.0, look=(0.3, 0), kick=0.0, floor=False, swept=False):
    """wings: None is folded, otherwise degrees, 80 is straight up, -40 is down; the near wing goes back, the far one forward unless swept."""
    body, dark, cream, wing, leg = '#e2873a', '#c06a28', '#f7dba4', '#cc6f2b', '#e7a52f'
    p = Pen(576, (288, 520), '#4a2314')

    def ray(l, t):
        return l * math.cos(math.radians(t)), l * math.sin(math.radians(t))

    def a_wing(x, y, ang, far):
        back = not far or swept
        with p.at(x, y, -ang if back else ang, -1 if back else 1):
            m = p.cv.new_mask()
            for l, t in ((118, 14), (112, -6), (94, -26), (70, -44)):
                p.hull((8, 0, 20), (*ray(l, t), 14), m=m)
            p.put(m, dark if far else wing)
            if not far:
                for l, t in ((92, 5), (84, -16), (66, -36)):
                    p.stroke([ray(34, t), ray(l, t)], 2.2)

    def a_leg(x, far, k):
        col = '#c78a24' if far else leg
        if legs == 'tuck':
            p.put(p.hull((x, 48, 9), (x - 16, 34, 7)), col); p.put(p.hull((x - 16, 34, 6), (x - 34, 30, 6)), col)
            return
        fx, fy = {'stand': (x + 4, 7), 'hang': (x - 6 - 8 * k, 6 + 4 * k), 'kick': (x + 34 * k, 10 + 10 * k)}[legs]
        p.put(p.hull((x, 52, 8), (fx, fy, 6)), col)
        m = p.cv.new_mask()
        for tx, ty in ((24, -2), (16, -2 if legs == 'stand' else -7), (-14, -2)):
            p.hull((fx, fy, 6), (fx + tx, fy + ty, 5), m=m)
        p.put(m, col)

    with p.at(dx, dy, rot, sx, sy, about):
        if wings is not None:
            a_wing(*((-4, 120, wings + 26) if swept else (30, 112, wings)), True)
        for a, l in ((152, 62), (128, 70), (106, 56)):         # tail feathers
            x, y = ray(l, a)
            p.put(p.hull((-52, 104, 18), (-52 + x, 104 + y, 15)), '#f0a94c')
        a_leg(22, True, -kick); a_leg(-12, False, kick)
        b = p.put(p.hull((-18, 92, 50), (22, 88, 46), (36, 120, 26)), body)
        p.put(p.ell(38, 72, 34, 36), cream, clip=b)
        for x, y in ((16, 60), (34, 52), (50, 64)):
            p.stroke([(x - 7, y + 4), (x, y - 2), (x + 7, y + 4)], 2, '#d9ab62')
        with p.at(*head, about=(30, 120)):
            for x, hh, w, a in ((20, 46, 13, 26), (62, 40, 12, -18), (40, 66, 17, 4)):        # the comb burns
                p.flame(x, 168, hh * comb * (1 + 0.1 * math.sin(phase + x)), w, phase + x, a)
            p.eye(70, 160, 13, eyes, look, body)
            p.put(p.hull((82, 138, 9), (96, 132 - 18 * beak, 4)), '#d98a22')
            p.put(p.hull((26, 118, 28), (44, 150, 29)), body)
            p.put(p.ell(78, 128, 8, 11), '#c2562a')            # wattle
            p.put(p.poly([(68, 158), (114, 142 + 6 * beak), (70, 136)]), '#f5b936')
            p.eye(48, 158, 17, eyes, look, body)
        if wings is None:
            p.put(p.hull((4, 100, 24), (-34, 84, 26), (-66, 78, 12)), wing)
            p.stroke([(-16, 84), (-42, 74)], 2.2); p.stroke([(-22, 100), (-54, 88)], 2.2)
        else:
            a_wing(-6, 108, wings, False)
    return p.image(floor)


def make_hen():
    def S(e, f, ms, loop=False):
        save('enemies/fire-hen', 'fire-hen_' + e, f, ms, loop, (288, 520))
    ph = [i * math.pi / 2 for i in range(4)]
    S('idle', [hen(phase=ph[0]), hen(phase=ph[1], head=(-8, -18, -42), eyes='half'), hen(phase=ph[2], head=(-2, -34, -62), eyes='half', beak=0.5),
               hen(phase=ph[3], head=(-8, -18, -42), eyes='half')], [150] * 4, True)
    S('notice', [hen(dy=10, sy=1.08, wings=30, eyes='wide', beak=1, comb=1.3, head=(0, 6, 8)),
                 hen(wings=58, eyes='wide', beak=1, comb=1.4, head=(0, 4, 10), sy=1.03)], [100, 160])
    S('fly', [hen(dy=d, wings=w, legs='hang', kick=0.4 * (-1) ** i, phase=ph[i], look=(0.3, -0.4)) for i, (w, d) in enumerate(((66, 0), (12, 6), (-42, 14), (8, 8)))], [70] * 4, True)
    S('windup', [hen(wings=62, legs='tuck', eyes='angry', comb=1.2, head=(0, 0, -8), phase=0, sy=1.03),
                 hen(wings=78, legs='tuck', eyes='angry', comb=1.5, head=(-4, -6, -22), phase=1.5, sx=0.95, sy=1.08, dy=6)], [120, 400])
    nose = (112, 143)                                          # the tip of the beak comes to the pivot
    S('dive', [hen(dx=-nose[0] + 34, dy=-nose[1] + 4, rot=-84, about=nose, sx=1.08, sy=0.9, wings=2 + 10 * i, swept=True, legs='tuck', eyes='angry', comb=1.2, phase=2.5 * i, head=(0, 0, 4))
               for i in (0, 1)], [60, 60], True)
    S('stuck', [hen(dx=-nose[0] + 24, dy=-nose[1] - 14, rot=-88 + 5 * i, about=nose, swept=True, wings=-46 + 40 * i, legs='kick', kick=1 - 2 * i, eyes='x' if i else 'shut', comb=0.7,
                    phase=2 * i, floor=True) for i in (0, 1)], [160, 160], True)
    S('fall', [hen(dy=38, rot=r, about=(0, 95), wings=w, legs='kick', kick=k, eyes='wide', beak=1, comb=0.8, phase=k) for r, w, k in ((150, 40, 1), (-40, -30, -1))], [80, 80], True)
    S('hurt', [hen(dx=-6, rot=12, sx=1.05, sy=0.94, wings=20, eyes='shut', beak=1, comb=0.8, head=(-8, 0, 16))], [100])


# ---------------------------------------------------------------- dough toad: the approved spore toad in the colour of raw dough
def dough(im):
    """Yellow body -> cream, mushrooms and spots -> lighter lumps, mouth -> brown; the light and dark of the frame stay."""
    a = np.asarray(im).astype(np.float32) / 255
    rgb, al = a[..., :3], a[..., 3:]
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
    h, s = hsv[..., 0], hsv[..., 1]
    lum = rgb @ np.array([0.3, 0.59, 0.11], np.float32)
    line = np.array(hexc('#4b3222')[:3], np.float32) / 255

    def tone(col, ref):
        k = np.clip((lum - 0.12) / (ref - 0.12), 0, 1.12)[..., None]
        return np.clip(line + (np.array(hexc(col)[:3], np.float32) / 255 - line) * k, 0, 1)
    v, red = hsv[..., 2], (h >= 338) | (h < 22)
    out = np.where((s > 0.24)[..., None], tone('#e8cfa2', 0.8), rgb)                     # body; whites of the eyes stay
    lump = ((h > 265) & (h < 338) & (s > 0.14)) | (red & (s > 0.2) & (s <= 0.45) & (v > 0.6))
    out = np.where(lump[..., None], tone('#f5e6c6', 0.36) * np.where(lum < 0.47, 0.92, 1)[..., None].clip(0, 1), out)     # caps and spots
    out = np.where((red & (s > 0.45) & (v > 0.6))[..., None], tone('#d08a5a', 0.6), out)            # tongue
    out = np.where(((h >= 325) & (s > 0.5) & (v < 0.62) & (lum > 0.17))[..., None], tone('#8a5236', 0.26), out)           # mouth
    out = np.where((lum < 0.15)[..., None], line, out)
    return Image.fromarray((np.concatenate([out, al], -1) * 255).astype(np.uint8), 'RGBA')


def stretched(im, pivot, sx, sy):
    """The frame scaled around its pivot on the floor."""
    m = np.float32([[sx, 0, pivot[0] * (1 - sx)], [0, sy, pivot[1] * (1 - sy)]])
    a = np.asarray(im).astype(np.float32); a[..., :3] *= a[..., 3:] / 255
    b = cv2.warpAffine(a, m, im.size, flags=cv2.INTER_LINEAR)
    b[..., :3] /= np.maximum(b[..., 3:] / 255, 1e-3)
    return Image.fromarray(np.clip(b, 0, 255).astype(np.uint8), 'RGBA')


def make_toad():
    src = {e: approved_frames(f'enemies/spore-toad/spore-toad_{e}') for e in ('idle', 'inflate', 'release')}
    m = src['idle'][1]
    pv = (m['pivot']['x_px'], m['pivot']['y_px_from_top'])
    d = {e: [dough(f) for f in fr] for e, (fr, _) in src.items()}

    def S(e, f, ms, loop=False, hit=None):
        save('enemies/dough-toad', 'dough-toad_' + e, f, ms, loop, pv, hit)
    for e, (_, meta) in src.items():
        S(e, d[e], meta['frame_ms'], meta['loop'], meta['hit_frame'])
    idle, inf, rel = d['idle'], d['inflate'], d['release']
    # the same cuts and timing as the spore toad in make_placeholders.make_slime_toad
    S('notice', [inf[1], inf[2], inf[1], idle[0]], [100, 150, 100, 100])
    S('deflate', [rel[3], idle[0]], [500, 500])
    S('hurt', [idle[0]], [100])
    S('death', [rel[1], rel[2], rel[3], rel[3]], [83, 83, 83, 166])
    S('leap', [stretched(rel[2], pv, 0.84, 1.22), stretched(rel[2], pv, 0.88, 1.16)], [100, 100], True)
    S('pancake', [stretched(rel[1], pv, 1.28, 0.72)], [600])


# ---------------------------------------------------------------- Oven Basilisk: 100 px = 1 unit, 650 px long, 500 px high
BRICK, BRICK_LT, BRICK_DK, MORTAR, IRON, IRON_LT = '#94493a', '#aa5a45', '#743529', '#5a2a24', '#5b464e', '#7b636b'
TAIL_UP = [(-150, 130, 62), (-230, 118, 46), (-296, 170, 32), (-300, 240, 20), (-268, 286, 9)]
STAND = ((0, 0), (0, 0), (0, 0), (0, 0))


def bricks(p, rnd, n, x0, x1, top):
    """A heap: boxes lie in rows, the higher the row the shorter."""
    for k in range(n):
        t = (k / n) ** 0.8
        c = (x0 + x1) / 2
        x = c + (rnd.uniform(x0, x1) - c) * (1 - 0.55 * t)
        with p.at(x, 16 + top * t, rnd.uniform(-35, 35)):
            p.put(p.poly([(-40, -20), (40, -20), (40, 20), (-40, 20)]), rnd.choice((BRICK, BRICK_LT, BRICK_DK)))


def oven(p, door='grate', heat=0.0, phase=0.0, crack=0, chimney=0.0):
    """Origin is the middle of the iron base. door: grate, shut, open; heat 0..1 in the mouth; crack 0..2; chimney: degrees it has tipped."""
    with p.at(-118, 130, chimney):
        ch = p.put(p.poly([(-38, -30), (38, -30), (34, 118), (-34, 118)]), BRICK_DK)
        for y in (18, 50, 82):
            p.stroke([(-60, y), (60, y)], 2, MORTAR, clip=ch)
        p.put(p.poly([(-48, 108), (48, 108), (46, 140), (-46, 140)]), BRICK)
    dome = p.put(p.poly([(-196, 10)] + [(-5 + 190 * math.cos(t), 24 + 182 * math.sin(t) ** 0.9) for t in np.linspace(math.pi, 0, 41)] + [(186, 10)]), BRICK)
    p.put(p.ell(-70, 170, 120, 46, 24), BRICK_LT, clip=dome)
    for j, y in enumerate((52, 92, 132, 170)):                 # big simple masonry
        p.stroke([(-200 + i * 20, y + 8 * math.sin(i / 20 * math.pi)) for i in range(21)], 2.2, MORTAR, clip=dome)
        for i in range(6):
            x = -170 + i * 70 + (j % 2) * 35
            p.stroke([(x, y - 34), (x * 0.95, y + 4)], 2.2, MORTAR, clip=dome)
    if chimney == 0:                                           # the loaves on the shoulder of the oven
        with p.at(78, 190, -14):
            p.put(p.poly([(-66, -10), (74, -10), (74, 6), (-66, 6)]), '#a8693a')
            lo = p.put(p.hull((-30, 22, 20), (38, 22, 20)), '#e09a45')
            p.put(p.ell(0, 6, 70, 10), '#b5702e', clip=lo)
            for x in (-24, 2, 28):
                p.stroke([(x - 6, 24), (x + 8, 38)], 3.5, '#f7d79a', clip=lo)

    def arch(r, h):
        return p.poly([(62 - r, 18)] + [(62 + r * math.cos(t), 18 + h + r * math.sin(t)) for t in np.linspace(math.pi, 0, 25)] + [(62 + r, 18)])
    p.put(arch(98, 36), BRICK_DK)
    for a in range(20, 180, 28):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        p.stroke([(62 + 76 * c, 54 + 76 * s), (62 + 97 * c, 54 + 97 * s)], 2.2, MORTAR)
    hole = p.put(arch(74, 34), '#3a1a18')
    if door == 'shut':
        p.put(arch(70, 32), IRON)
        for y in (38, 84):
            p.put(p.poly([(-16, y), (140, y), (140, y + 12), (-16, y + 12)]), IRON_LT, clip=hole)
            for x in (4, 120):
                p.put(p.ell(x, y + 6, 4), p.line, 0)
        p.put(p.hull((100, 66, 7), (124, 66, 7)), '#c9953f')
    elif heat > 0:
        for col, r, h in (('#d9541c', 70, 32), ('#f28a24', 60, 24), ('#ffc23f', 46, 14), ('#fff0b0', 30, 2)):
            k = min(1, heat * (1 + 0.06 * math.sin(phase + r)))
            p.put(arch(r * k, h * k), col, clip=hole, lw=0)
    if door == 'grate':
        for x in (14, 38, 62, 86, 110):
            p.stroke([(x, 18), (x, 130)], 4.5, IRON, clip=hole)
    if door == 'open':                                         # the shutter hangs on its hinge
        p.put(p.poly([(136, 20), (176, 8), (176, 92), (162, 112), (136, 104)]), IRON)
        p.put(p.hull((164, 46, 5), (164, 66, 5)), '#c9953f')
    if crack:
        p.stroke([(-150, 60), (-120, 92), (-128, 124), (-88, 150), (-92, 190)], 4.5, '#2c1512', clip=dome)
        p.stroke([(-120, 92), (-92, 98)], 4, '#2c1512')
    if crack > 1:
        p.stroke([(20, 214), (6, 180), (34, 160), (22, 138)], 5, '#2c1512', clip=dome)
        p.stroke([(186, 60), (160, 90), (172, 120), (146, 146)], 5, '#2c1512', clip=dome)
        for x, y in ((-60, 60), (-30, 168)):
            p.put(p.poly([(x - 30, y - 15), (x + 30, y - 15), (x + 30, y + 15), (x - 30, y + 15)]), '#2c1512', 0)
    b = p.put(p.poly([(-214, -22), (206, -22), (206, 24), (-214, 24)]), IRON)
    p.put(p.poly([(-214, 8), (206, 8), (206, 24), (-214, 24)]), IRON_LT, clip=b)
    for x in (-190, -96, 0, 90, 182):
        p.put(p.ell(x, 1, 9), IRON_LT, 3)


def basilisk(dx=0, dy=0, rot=0, flip=1, head=(225, 178, 0), jaw=4.0, throat=0.0, eyes='angry', glow=0.0, tongue=0.0, tail=TAIL_UP, legs=STAND, trunk=True, lift=212,
             door='grate', heat=0.45, phase=0.0, crack=0, chimney=0.0, ruin=0, hiding=False, from_mouth=False, breath=0.0, smear=None, paws=False, dust=()):
    """head: (x, y, turn) of the skull; lift: height of the oven's base; dy lowers the trunk, the paws stay on the floor; legs: far back, far front, back, front (shift, raise)."""
    body, dark, belly, spot, claw = '#cf6a2c', '#a44f22', '#f2bd63', '#97401d', '#f6e6c4'
    p = Pen(1408, (704, 1360), '#3d1c16', 5, 5)

    def leg(x, far, shift, up):
        col = dark if far else body
        y = 120 + dy
        fx = x + 12 + shift
        p.put(p.hull((x, y, 50), (fx - 12, 48 + up, 32), (fx, 26 + up, 24)), col)
        f = p.hull((fx - 8, 20 + up, 19), (fx + 42, 15 + up, 14))
        p.put(f, col)
        for c in (2, 26, 50):
            p.put(p.hull((fx + c, 14 + up, 11), (fx + c + 18, 7 + up, 5)), claw, 4)

    def skull():
        x, y, r = head
        if not from_mouth:
            n = p.put(p.tube([(110, 124 + dy, 70), ((110 + x) / 2 + 12, (124 + dy + y) / 2 - 8, 58), (x - 14, y - 4, 50)]), body)
            p.put(p.tube([(120, 70 + dy, 40), ((110 + x) / 2 + 22, (124 + dy + y) / 2 - 52, 30), (x - 4, y - 50, 24)]), belly, clip=n)
        else:
            n = p.put(p.tube([(62, lift + 66, 50), ((62 + x) / 2, (lift + 66 + y) / 2 + 16, 52), (x - 14, y - 2, 48)]), body)
        if throat:
            t = p.put(p.ell((110 + x) / 2 + 34, (124 + dy + y) / 2 - 34, 52 + 44 * throat, 48 + 40 * throat), belly)
            p.put(p.ell((110 + x) / 2 + 44, (124 + dy + y) / 2 - 40, 30 * throat + 14, 26 * throat + 12), '#f28a24', clip=t)
        with p.at(x, y, r):
            for a, l in ((148, 108), (172, 112), (196, 92)):   # a crown of spikes at the back of the head
                c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
                p.put(p.poly([(-12 - 22 * s, 4 + 22 * c), (l * c, l * s + 14), (-12 + 22 * s, 4 - 22 * c)]), spot)
            with p.at(-6, -16, -jaw):
                p.put(p.hull((0, -4, 32), (92, -6, 16)), belly)
            if jaw > 8:
                with p.at(-6, -16, -jaw / 2):
                    p.put(p.hull((6, 0, 20), (84, 0, 8 + jaw * 0.75)), '#6b2419')
            if tongue:
                with p.at(-6, -16, -jaw * 0.6):
                    p.put(p.tube([(40, 0, 15), (96, -4, 15), (126, -16 - 22 * tongue, 15), (134, -26 - 62 * tongue, 13)]), '#de7f55')
            for tx in (44, 68, 92):                            # sharp: only what bites
                if jaw > 8:
                    p.put(p.poly([(tx - 9, -16), (tx + 9, -16), (tx + 1, -50)]), claw, 3)
            h = p.put(p.hull((0, 2, 50), (56, 2, 34), (104, -2, 23)), body)
            p.put(p.ell(56, -34, 66, 17), belly, clip=h)
            for sx, sy, sr in ((-24, 26, 12), (-30, -4, 9), (2, 42, 9)):
                p.put(p.ell(sx, sy, sr, sr * 0.75), spot, clip=h)
            p.put(p.ell(112, 8, 5, 4), p.line, 0)
            if jaw <= 8:
                p.stroke([(30, -22), (72, -20), (122, -12)], 3)
            if glow:                                           # flat rays, the shine itself is the shader's job
                for a in range(0, 360, 45):
                    q = math.radians(a + 22 * (phase % 2))
                    c, s = math.cos(q), math.sin(q)
                    i, o = 34, 34 + 30 * glow
                    p.put(p.poly([(34 + i * c - 7 * s, 26 + i * s + 7 * c), (34 + o * c, 26 + o * s), (34 + i * c + 7 * s, 26 + i * s - 7 * c)]), '#ffd84a', 3)
                p.put(p.ell(34, 26, 24 + 8 * glow, 24 + 8 * glow), '#ffe27a')
                p.put(p.ell(34, 26, 13 + 8 * glow, 13 + 8 * glow), '#fffbe6', 0)
            else:
                p.eye(34, 26, 25, eyes, (0.3, 0), body, '#ffcf3f', bulge=True)

    with p.at(dx, 0, 0, flip, 1):
        with p.at(0, 0, rot):
            if smear:                                          # flat cream sweep along the floor
                x0, x1, h = smear
                n = 24
                arc = [(x0 + (x1 - x0) * i / n, math.sin(math.pi * (i / n) ** 0.8)) for i in range(n + 1)]
                p.put(p.poly([(x, 10 + h * k) for x, k in arc] + [(x, 10 + 0.3 * h * k) for x, k in arc[::-1]]), tim.SMEAR, 3, '#e5b58e')
            if tail:
                tt = [(x, y + (dy if i == 0 else 0), r) for i, (x, y, r) in enumerate(tail)]
                m = p.put(p.tube(tt), body)
                for (x, y, r), (x2, y2, _) in zip(tt[1:], tt[2:]):
                    a = math.degrees(math.atan2(y2 - y, x2 - x))
                    p.put(p.ell(x, y, r * 0.34, r * 1.3, a), spot, clip=m)
            if trunk:
                leg(-96, True, *legs[0]); leg(146, True, *legs[1])
                b = p.put(p.hull((-130, 138 + dy, 82), (0, 130 + dy, 92), (120, 132 + dy, 78)), body)
                p.put(p.ell(0, 52 + dy, 190, 46), belly, clip=b)
            if paws:                                           # everything but the paws is inside
                for x, far in ((-118, True), (150, True), (-164, False), (96, False)):
                    p.put(p.hull((x, 34, 26), (x + 8, 24, 22)), dark if far else body)
                    p.put(p.hull((x, 18, 18), (x + 44, 14, 13)), dark if far else body)
                    for c in (6, 28, 50):
                        p.put(p.hull((x + c, 13, 10), (x + c + 16, 7, 5)), claw, 4)
            if hiding:
                skull()
            if ruin < 2:
                with p.at(0, lift):
                    oven(p, door, heat, phase, crack, chimney)
                    if breath:
                        for k, (a, s) in enumerate(((-78, 0.8), (-108, 0.75), (-94, 1.05))):
                            p.flame(62, 70, 190 * breath * s * (1 + 0.08 * math.sin(phase + 2 * k)), 46 * s, phase + 2 * k, a)
            else:
                rnd = random.Random(5)
                p.put(p.poly([(-196, lift - 26), (196, lift - 14), (196, lift + 24), (-196, lift + 14)]), IRON)
                with p.at(0, lift + 8):
                    bricks(p, rnd, 30, -165, 165, 96)
                with p.at(20, lift + 142, 8):
                    p.put(p.hull((-30, 0, 22), (34, 0, 22)), '#e09a45')
                    for x in (-22, 4, 30):
                        p.stroke([(x - 6, 2), (x + 8, 16)], 3.5, '#f7d79a')
            if trunk:
                leg(-150, False, *legs[2]); leg(92, False, *legs[3])
            if not hiding and not paws or from_mouth:
                skull()
            for x, y, a in dust:                               # flying bricks
                with p.at(x, y, a):
                    p.put(p.poly([(-32, -16), (32, -16), (32, 16), (-32, 16)]), BRICK_LT)
    return p.image()


def make_boss():
    def S(e, f, ms, loop=False):
        save('bosses/oven-basilisk', 'oven-basilisk_' + e, f, ms, loop, (704, 1360), None, 2.0)

    def swing(b):
        return [(x + 10 * b * i, y + 7 * b * i, r) for i, (x, y, r) in enumerate(TAIL_UP)]
    sn = [math.sin(i / 6 * 2 * math.pi) for i in range(6)]
    S('idle', [basilisk(dy=4 * b, lift=212 + 5 * b, head=(225, 178 + 7 * b, 2 * b), tail=swing(b * 0.6), heat=0.45 + 0.08 * b, eyes='half' if i == 4 else 'open') for i, b in enumerate(sn)], [140] * 6, True)

    def step(i):
        out = []
        for off in (0, 3, 3, 0):                               # diagonal pairs
            t = ((i + off) % 6) / 6
            out.append((44 * math.cos(t * 2 * math.pi), max(0, -38 * math.sin(t * 2 * math.pi))))
        return out
    S('walk', [basilisk(dy=5 * abs(sn[i]), lift=210 + 9 * abs(sn[i]), rot=1.4 * sn[i], head=(232, 176 - 8 * abs(sn[i]), -2 + 3 * sn[i]), tail=swing(sn[i]), legs=step(i), eyes='open') for i in range(6)], [120] * 6, True)
    roar = dict(head=(214, 222, 22), jaw=46, eyes='angry', tail=swing(1.2))
    S('react', [basilisk(dx=-18, dy=-16, rot=3, lift=198, head=(196, 206, 16), eyes='wide', jaw=10, tail=swing(-1.4)),
                basilisk(dy=8, lift=222, heat=0.9, phase=0, **roar), basilisk(dx=5, dy=10, lift=226, heat=1.0, phase=2, **dict(roar, jaw=54, head=(220, 228, 26))),
                basilisk(head=(225, 184, 2), eyes='angry')], [150, 250, 250, 150])
    S('spit-windup', [basilisk(head=(204, 204, 12), throat=0.35, eyes='angry', heat=0.6), basilisk(dx=-12, dy=-6, lift=206, head=(176, 232, 26), throat=0.75, eyes='angry', heat=0.8),
                      basilisk(dx=-20, dy=-10, lift=202, head=(156, 248, 36), throat=1.15, eyes='wide', heat=1.0, tail=swing(1))], [150, 250, 400])
    S('spit', [basilisk(dx=14, head=(246, 190, 6), jaw=38, eyes='shut', heat=0.8, tail=swing(-1)), basilisk(dx=10, head=(242, 182, 0), jaw=30, eyes='angry', heat=0.6),
               basilisk(head=(230, 178, 0), jaw=10, eyes='open')], [80, 100, 160])
    # the tail: wound up behind, then the beast spins and it sweeps the floor 6 units in front
    S('tail-windup', [basilisk(dx=20, head=(214, 190, 8), eyes='angry', tail=[(-150, 130, 62), (-240, 120, 46), (-330, 130, 33), (-400, 170, 22), (-450, 210, 10)]),
                      basilisk(dx=60, dy=-16, rot=-1.5, lift=200, head=(206, 160, 4), eyes='angry', tail=[(-150, 120, 64), (-256, 110, 48), (-370, 150, 35), (-450, 220, 24), (-490, 300, 11)]),
                      basilisk(dx=90, dy=-26, rot=-2.5, lift=192, head=(196, 146, 0), eyes='angry', jaw=12, tail=[(-150, 112, 66), (-266, 104, 50), (-390, 166, 37), (-470, 258, 26), (-492, 356, 12)])],
      [150, 250, 400])
    turned = dict(flip=-1, eyes='angry', head=(206, 160, 2))
    S('tail', [basilisk(dx=-30, dy=-20, lift=196, tail=[(-150, 110, 66), (-260, 64, 50), (-380, 44, 38), (-480, 60, 28), (-560, 120, 13)], smear=(40, -660, 225), **turned),
               basilisk(dx=-30, dy=-24, lift=194, tail=[(-150, 106, 66), (-270, 56, 50), (-410, 38, 37), (-540, 32, 26), (-640, 26, 13)], smear=(-120, -665, 150), **turned),
               basilisk(dx=-30, dy=-22, lift=196, tail=[(-150, 108, 66), (-268, 58, 50), (-400, 40, 37), (-520, 40, 26), (-606, 66, 13)], **turned),
               basilisk(dx=-16, dy=-10, lift=204, tail=[(-150, 118, 64), (-250, 80, 48), (-340, 70, 34), (-400, 120, 23), (-400, 186, 10)], **turned)], [60, 60, 100, 180])
    lying = [(-150, 120, 62), (-250, 46, 44), (-340, 32, 30), (-420, 26, 20), (-480, 22, 10)]
    flop = ((-46, 0), (50, 0), (-52, 0), (46, 0))
    S('spent', [basilisk(dx=30, dy=-42 + 5 * i, lift=168 + 8 * i, head=(262, 88 + 5 * i, 0), jaw=20 + 5 * i, tongue=0.1, eyes='half', tail=lying, legs=flop, heat=0.2) for i in (0, 1)], [250, 250], True)
    S('hide', [basilisk(dy=-30, lift=160, head=(170, 130, -4), eyes='shut', hiding=True, tail=[(-150, 130, 60), (-220, 90, 42), (-270, 110, 28), (-276, 150, 16), (-262, 176, 8)], door='open', heat=0.5),
               basilisk(dy=-42, lift=118, head=(116, 96, -6), eyes='shut', hiding=True, tail=[(-150, 120, 54), (-206, 60, 34), (-240, 70, 20), (-240, 92, 9)], door='open', heat=0.5),
               basilisk(trunk=False, paws=True, lift=72, tail=[(-170, 60, 30), (-214, 40, 22), (-244, 44, 10)], door='shut')], [120] * 3)
    S('closed', [basilisk(trunk=False, paws=True, tail=None, lift=58 + 4 * i, door='shut') for i in (0, 1)], [200, 200], True)
    S('breath', [basilisk(trunk=False, paws=True, tail=None, lift=58 + 3 * (i % 2), door='open', heat=1.0, breath=(0.9, 1.1, 1.0)[i], phase=i * 2 * math.pi / 3) for i in range(3)], [100] * 3, True)
    S('peek', [basilisk(trunk=False, paws=True, from_mouth=True, tail=None, lift=58, door='open', heat=0.35, head=(216, 112 + 6 * i, -4), jaw=22 + 5 * i, tongue=0.2, eyes='half') for i in (0, 1)], [250, 250], True)
    S('gaze-windup', [basilisk(head=(214, 190, 4), eyes='wide', heat=0.6), basilisk(dy=-6, lift=206, head=(196, 206, 8), glow=0.25, jaw=10, heat=0.8), basilisk(dy=-10, lift=202, head=(184, 216, 10), glow=0.6, phase=1, jaw=14, heat=1.0)],
      [200, 300, 500])
    S('gaze', [basilisk(head=(236, 190, 0), glow=1.0 + 0.15 * i, phase=i, jaw=30, heat=1.0, tail=swing(0.8)) for i in (0, 1)], [100, 100], True)
    S('hurt', [basilisk(dx=-16, dy=-8, rot=2, lift=204, head=(196, 196, 14), eyes='shut', jaw=16, tail=swing(-1))], [120])
    S('death', [basilisk(dx=-10, dy=-14, rot=3, lift=198, head=(200, 206, 18), jaw=26, eyes='wide', crack=1),
                basilisk(dy=-40, lift=172, head=(230, 130, -6), jaw=14, eyes='shut', crack=2, chimney=16, tail=lying, legs=flop, heat=0.2, dust=((-210, 390, 30), (150, 420, -20))),
                basilisk(dy=-42, lift=166, head=(252, 96, -4), jaw=12, eyes='shut', crack=2, chimney=64, tail=lying, legs=flop, heat=0.1, dust=((-290, 250, 50), (210, 300, -40), (40, 420, 15))),
                basilisk(dy=-44, lift=160, head=(262, 84, 0), jaw=18, tongue=0.05, eyes='x', ruin=2, tail=lying, legs=flop, dust=((-260, 110, 30), (230, 190, -50), (-60, 330, 20))),
                basilisk(dy=-44, lift=156, head=(264, 82, 0), jaw=18, tongue=0.05, eyes='x', ruin=2, tail=lying, legs=flop, dust=((-262, 72, 8), (-330, 18, 0), (200, 18, -4)))], [150, 200, 250, 300, 600])


# ---------------------------------------------------------------- effects
CREAM, CREAM_LINE = '#fff4e0', '#b08a68'


def make_fx():
    def S(e, f, ms, loop=False, pivot=(128, 128)):
        save('vfx', 'vfx_' + e, f, ms, loop, pivot)
    fr = []
    for i in range(4):                                         # the trail leans back, its maker runs to the right
        p = Pen(256, (128, 236), '#7a2a14', 4, 0); ph = i * math.pi / 2
        for k, (x, h, w) in enumerate(((-86, 62, 19), (-46, 96, 24), (64, 70, 20), (10, 118, 27), (88, 52, 16))):
            p.flame(x, -8, h * (1 + 0.16 * math.sin(ph + k * 2.1)), w, ph + k * 2, 26)
        fr.append(p.image(floor=True))
    S('fire-dash', fr, [80] * 4, True, (128, 236))

    fr = []
    for i in range(4):                                         # a shell of sugar over Tim: thin line, almost clear
        cv = Canvas(512, 512); b = 5 * math.sin(i * math.pi / 2); pts = []
        for a in np.linspace(0, 2 * math.pi, 73)[:-1]:
            c, s = math.cos(a), math.sin(a)
            r = 1 + 0.018 * math.sin(5 * a + i * math.pi / 2)
            pts.append((262 + math.copysign(abs(c) ** 0.8, c) * (112 + b) * r, 304 - math.copysign(abs(s) ** 0.8, s) * (188 - b * 0.6) * r))
        m = cv.poly(cv.new_mask(), pts)
        ring = cv2.subtract(dilate(m, 4 * SS), m)
        cv.comp(m, hexc('#ffe9c4', 34)); cv.comp(ring, hexc('#f6d9a6', 215))
        drip = [(x, 168 + b + 20 * math.sin(x / 15 + 1) + 12 * math.sin(x / 37)) for x in range(130, 400, 6)]      # glaze runs down from the top
        cv.comp(np.minimum(cv.poly(cv.new_mask(), [(130, 90)] + drip + [(400, 90)]), m), hexc('#fff4dc', 70))
        cv.comp(cv.capsule(cv.new_mask(), (176, 250 + b), (184, 196 + b), 6, 7), hexc('#ffffff', 190))
        cv.comp(cv.ellipse(cv.new_mask(), (176, 278 + b), 6, 7), hexc('#ffffff', 190))
        fr.append(cv.image())
    S('glaze', fr, [120] * 4, True, (256, 500))

    def scatter(n, frames, seed, draw_one, reach, fall, spread):
        out = []
        for i in range(frames):
            p = Pen(256, (128, 128), '#8a6238', 4, 0); t = (i + 0.6) / frames; rnd = random.Random(seed)
            for k in range(n):
                a = k / n * 2 * math.pi + rnd.uniform(-0.25, 0.25)
                d = (0.25 + 0.75 * t ** 0.7) * reach * rnd.uniform(spread, 1)
                with p.at(math.cos(a) * d, math.sin(a) * d - fall * t * t, math.degrees(a) + 160 * t * (-1) ** k):
                    draw_one(p, k, 1 - 0.6 * t)
            out.append(p.image())
        return out

    def shard(p, k, s):
        p.put(p.poly([(22 * s, 0), (-8 * s, 13 * s), (-16 * s, -4 * s), (2 * s, -12 * s)]), ('#fff4dc', '#f9dfae')[k % 2], 3)
        p.stroke([(-6 * s, 4 * s), (8 * s, 1 * s)], 1.6 * s, '#ffffff')

    def crumb(p, k, s):
        r = (13, 9, 6)[k % 3] * (0.5 + 0.5 * s)
        p.put(p.poly([(r, 0), (r * 0.4, r * 0.9), (-r * 0.8, r * 0.6), (-r, -r * 0.4), (r * 0.2, -r)]), ('#e3a552', '#f1cd8b', '#b5702e')[k % 3], 3)
    S('glaze-break', scatter(13, 5, 4, shard, 98, 20, 0.55), [50] * 5)
    S('crumbs', scatter(14, 5, 9, crumb, 88, 30, 0.35), [60] * 5)

    fr = []
    for i in range(4):                                         # ringing: flat arcs run off to both sides
        p = Pen(256, (128, 128), CREAM_LINE, 3, 0)
        for q in (-1, 1):
            for k in range(3):
                r = 26 + 20 * i + 24 * k - (12 if i == 3 else 0)
                th = 9 - 2 * i - k
                if r > 112 or th < 2 or k > i + 1:
                    continue
                pts = [(q * (r + th * math.sin(math.pi * j / 16)) * math.cos(math.radians(-42 + 84 * j / 16)), (r + th * math.sin(math.pi * j / 16)) * math.sin(math.radians(-42 + 84 * j / 16))) for j in range(17)]
                low = [(q * (r - th * 0.6 * math.sin(math.pi * j / 16)) * math.cos(math.radians(-42 + 84 * j / 16)), (r - th * 0.6 * math.sin(math.pi * j / 16)) * math.sin(math.radians(-42 + 84 * j / 16))) for j in range(17)]
                p.put(p.poly(pts + low[::-1]), CREAM)
        fr.append(p.image())
    S('gong', fr, [60] * 4)

    fr = []
    for i in range(3):                                         # the score on the body: three slanted cuts, then they close
        p = Pen(256, (128, 128), CREAM_LINE, 3, 0)
        for k, (x, y) in enumerate(((-34, 12), (0, 0), (34, -12))):
            l, w = ((54, 8), (70, 6.5), (74, 3))[i]
            with p.at(x, y, 58):
                o = -20 if i == 0 else 0
                p.put(p.poly([(-l + o, 0), (-l * 0.2 + o, w), (l + o, 0), (-l * 0.2 + o, -w)]), CREAM)
        fr.append(p.image())
    S('cut', fr, [50] * 3)


# ---------------------------------------------------------------- contact sheet
def contact(groups, fx, stage):
    """All animations of a stage, one row each, every frame on the pivot line; big cells are scaled to the same world size."""
    files = []
    for g in groups:
        files += sorted(glob.glob(os.path.join(OUT, g, '*__placeholder.json')))
    files += [os.path.join(OUT, 'vfx', f'{n}__placeholder.json') for n in fx if os.path.exists(os.path.join(OUT, 'vfx', f'{n}__placeholder.json'))]
    H, COLS, W = 190, 3, 1730
    rows = math.ceil(len(files) / COLS)
    img = Image.new('RGBA', (W * COLS, (H + 20) * rows), (122, 92, 88, 255)); d = ImageDraw.Draw(img)
    for i, f in enumerate(files):
        m = json.load(open(f, encoding='utf-8'))
        s = Image.open(os.path.join(os.path.dirname(f), m['sheet'])).convert('RGBA')
        k = H / s.size[1]
        x, y = (i // rows) * W, (i % rows) * (H + 20)
        d.text((x + 4, y + 2), f"{m['name']}  {m['frame_ms']}{' loop' if m['loop'] else ''}{' hit ' + str(m['hit_frame']) if m['hit_frame'] is not None else ''}", fill='white')
        py = y + 18 + m['pivot']['y_px_from_top'] * k
        d.line((x, py, x + s.size[0] * k, py), fill=(70, 50, 50, 255))
        img.alpha_composite(s.resize((round(s.size[0] * k), H), Image.LANCZOS), (x, y + 18))
    path = os.path.join(ROOT, 'Recordings', 'game', stage, 'placeholders.png')
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.convert('RGB').save(path)
    print('contact sheet', path, len(files))


FX = ('vfx_fire-dash', 'vfx_glaze', 'vfx_glaze-break', 'vfx_gong', 'vfx_crumbs', 'vfx_cut')

if __name__ == '__main__':
    if want('tim'): make_tim()
    if want('mouse'): make_mouse()
    if want('salamander'): make_salamander()
    if want('hen'): make_hen()
    if want('toad'): make_toad()
    if want('boss'): make_boss()
    if want('fx'): make_fx()
    contact(('tim/cleaver', 'enemies/ash-mouse', 'enemies/oven-salamander', 'enemies/fire-hen', 'enemies/dough-toad', 'bosses/oven-basilisk'), FX, 'demo')
