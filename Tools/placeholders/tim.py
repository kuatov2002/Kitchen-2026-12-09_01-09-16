"""Tim placeholder poses (512 cell, height 360, feet y=500, faces right, pan 108 px).
Colors: the 17 key colors of the lock sheet (wiki art/palette)."""
import math
from draw import Canvas, hexc, pol, shade

C = {k: hexc(v) for k, v in dict(
    skin='#fbb585', skin_sh='#df916e', hair='#834a3d', hair_dk='#6c3d34', band='#f7ae4e', band_sh='#e38e32',
    shirt='#fbcea8', shirt_sh='#e5b58e', apron='#a45444', apron_sh='#8b4337', line='#41241e', patch='#c28758',
    pants='#7b483c', pants_dk='#59342d', pan='#7a5b62', pan_dk='#5c3f44', pan_rim='#542123').items()}
SMEAR = hexc('#fff4e0')
SMEAR_LINE = hexc('#e5b58e')

THIGH, SHIN, TORSO, UPPER, FORE = 84, 80, 104, 60, 56
PAN_HANDLE, PAN_R = 34, 37  # 34 + 2*37 = 108 px


def default_pose():
    return dict(hip=(250, 330), lean=8, legB=(-95, -92), legF=(-85, -88), armB=(-100, -80), armF=(-80, 95),
                pan=('shoulder', 160), eyes='half', mouth='flat', smear=None, head=0, stretch=1.0)


def draw_pan(cv, hand, ang):
    L = C['line']
    tip = pol(hand, PAN_HANDLE, ang)
    ctr = pol(hand, PAN_HANDLE + PAN_R, ang)
    hm = cv.new_mask(); cv.capsule(hm, pol(hand, -10, ang), tip, 7, 8)
    cv.part(hm, C['pan_dk'], L, 4)
    dm = cv.new_mask(); cv.ellipse(dm, ctr, PAN_R, PAN_R)
    cv.part(dm, C['pan_rim'], L, 4)
    im = cv.new_mask(); cv.ellipse(im, ctr, PAN_R - 8, PAN_R - 8)
    cv.part(im, C['pan_dk'], None, 0)
    gm = cv.new_mask(); cv.ellipse(gm, (ctr[0] + 8, ctr[1] - 8), PAN_R - 22, PAN_R - 22)
    cv.part(gm, C['pan'], None, 0)


WEAPON = draw_pan   # painter(cv, hand, ang, ...) of the weapon in the frames; demo_anims.py swaps in the cleaver


def draw(p):
    cv = Canvas(512, 512)
    L = C['line']
    hip = p['hip']
    sh = pol(hip, TORSO, 90 - p['lean'])
    neck = pol(sh, 10, 90 - p['lean'] * 0.5)
    head_c = pol(neck, 40, 90 - p['lean'] * 0.3 + p['head'])
    sh_b = (sh[0] - 6, sh[1] + 6)
    sh_f = (sh[0] + 4, sh[1] + 8)

    def leg(base, ang, col, front):
        knee = pol(base, THIGH, ang[0])
        foot = pol(knee, SHIN, ang[1])
        m = cv.new_mask(); cv.capsule(m, base, knee, 17, 15); cv.capsule(m, knee, foot, 15, 13)
        cv.part(m, col, L, 4)
        # boot: rounded block pointing forward
        bm = cv.new_mask()
        toe = (foot[0] + 24, foot[1] + 4)
        cv.capsule(bm, (foot[0] - 6, foot[1] + 2), toe, 14, 12)
        cv.part(bm, shade(C['hair'], 0.95 if front else 0.8), L, 4)
        sm = cv.new_mask(); cv.poly(sm, [(foot[0] - 22, foot[1] + 12), (toe[0] + 14, toe[1] + 8),
                                         (toe[0] + 14, toe[1] + 20), (foot[0] - 22, foot[1] + 20)])
        cv.part(sm, L, None, 0)
        return knee, foot

    def arm(base, ang, front):
        elbow = pol(base, UPPER, ang[0])
        hand = pol(elbow, FORE, ang[1])
        m = cv.new_mask(); cv.capsule(m, base, elbow, 14, 13)
        cv.part(m, C['shirt'] if front else C['shirt_sh'], L, 4)
        f = cv.new_mask(); cv.capsule(f, elbow, hand, 11, 10)
        cv.part(f, C['skin'] if front else C['skin_sh'], L, 4)
        hm = cv.new_mask(); cv.ellipse(hm, hand, 13, 13)
        cv.part(hm, C['skin'] if front else C['skin_sh'], L, 4)
        # rolled sleeve cuff
        cm = cv.new_mask(); cv.capsule(cm, pol(elbow, 4, ang[0] + 180), pol(elbow, 10, ang[1]), 15, 14)
        cv.part(cm, C['shirt'], L, 3)
        return hand

    pan_mode, *pan_args = p['pan']
    # back layers
    hand_b = pol(pol(sh_b, UPPER, p['armB'][0]), FORE, p['armB'][1])
    if pan_mode == 'shoulder':
        hand_f_pre = pol(pol(sh_f, UPPER, p['armF'][0]), FORE, p['armF'][1])
        WEAPON(cv, hand_f_pre, *pan_args)
    arm(sh_b, p['armB'], False)
    if pan_mode == 'back_hand':
        WEAPON(cv, hand_b, *pan_args)
    leg((hip[0] - 6, hip[1]), p['legB'], C['pants_dk'], False)
    # torso
    tm = cv.new_mask()
    tv = (sh[0] - hip[0], sh[1] - hip[1]); n = math.hypot(*tv); nx, ny = -tv[1] / n, tv[0] / n
    cv.poly(tm, [(hip[0] - nx * 22, hip[1] - ny * 22), (hip[0] + nx * 20, hip[1] + ny * 20),
                 (sh[0] + nx * 18, sh[1] + ny * 18), (sh[0] - nx * 18, sh[1] - ny * 18)])
    cv.ellipse(tm, sh, 18, 16)
    cv.part(tm, C['shirt'], L, 4)
    leg((hip[0] + 6, hip[1]), p['legF'], C['pants'], True)
    # apron (front): chest to mid-thigh, jagged hem
    am = cv.new_mask()
    top = pol(hip, TORSO * 0.72, 90 - p['lean'])
    hem_y = hip[1] + 48
    cv.poly(am, [(top[0] - 4, top[1]), (top[0] + 22, top[1] + 4), (hip[0] + 30, hip[1] + 10),
                 (hip[0] + 30, hem_y), (hip[0] + 18, hem_y - 10), (hip[0] + 8, hem_y + 2), (hip[0] - 4, hem_y - 8),
                 (hip[0] - 16, hem_y), (hip[0] - 22, hip[1] - 4)])
    cv.part(am, C['apron'], L, 4)
    pm = cv.new_mask(); cv.poly(pm, [(hip[0] - 4, hip[1] + 6), (hip[0] + 18, hip[1] + 4), (hip[0] + 20, hip[1] + 26), (hip[0] - 2, hip[1] + 28)])
    cv.part(pm, C['patch'], C['apron_sh'], 2)
    # strap
    sm = cv.new_mask(); cv.capsule(sm, (top[0] + 4, top[1]), (sh[0] + 6, sh[1] - 4), 4)
    cv.part(sm, C['apron_sh'], None, 0)
    # head
    hx, hy = head_c
    hm = cv.new_mask(); cv.ellipse(hm, (hx - 10, hy + 6), 30, 34)  # back hair mass
    cv.part(hm, C['hair_dk'], L, 4)
    fm = cv.new_mask(); cv.ellipse(fm, (hx + 4, hy + 4), 30, 38)
    cv.poly(fm, [(hx + 30, hy - 2), (hx + 44, hy + 10), (hx + 30, hy + 16)])  # nose
    cv.poly(fm, [(hx + 4, hy + 30), (hx + 26, hy + 30), (hx + 20, hy + 44), (hx + 6, hy + 44)])  # jaw/chin
    cv.part(fm, C['skin'], L, 4)
    em = cv.new_mask(); cv.ellipse(em, (hx - 8, hy + 8), 8, 10)  # ear
    cv.part(em, C['skin_sh'], L, 3)
    hf = cv.new_mask(); cv.poly(hf, [(hx - 30, hy - 10), (hx + 18, hy - 22), (hx + 10, hy - 2), (hx - 4, hy - 6), (hx - 22, hy + 22), (hx - 34, hy + 10)])
    cv.part(hf, C['hair'], L, 3)
    bm = cv.new_mask(); cv.ellipse(bm, (hx + 2, hy - 16), 36, 22)
    cv.poly(bm, [(hx - 30, hy - 14), (hx + 36, hy - 12), (hx + 34, hy - 4), (hx - 30, hy - 2)])
    cv.part(bm, C['band'], L, 4, shade_mask=cv.poly(cv.new_mask(), [(hx - 40, hy - 8), (hx + 40, hy - 8), (hx + 40, hy), (hx - 40, hy)]), shade_col=C['band_sh'])
    km = cv.new_mask()
    cv.poly(km, [(hx - 32, hy - 12), (hx - 62, hy - 30), (hx - 58, hy - 8)])
    cv.poly(km, [(hx - 32, hy - 8), (hx - 58, hy + 10), (hx - 40, hy + 14)])
    cv.part(km, C['band'], L, 4)
    # face features
    ex, ey = hx + 18, hy - 2
    eye = cv.new_mask()
    if p['eyes'] == 'wide':
        cv.ellipse(eye, (ex, ey), 7, 8)
        cv.part(eye, hexc('#fff8ee'), L, 2)
        pu = cv.new_mask(); cv.ellipse(pu, (ex + 2, ey), 3, 3); cv.part(pu, L)
    elif p['eyes'] == 'closed':
        cv.capsule(eye, (ex - 7, ey + 2), (ex + 7, ey + 2), 2); cv.part(eye, L)
    else:
        cv.ellipse(eye, (ex, ey + 1), 7, 5); cv.part(eye, hexc('#fff8ee'), L, 2)
        lid = cv.new_mask(); cv.poly(lid, [(ex - 9, ey - 7), (ex + 9, ey - 7), (ex + 9, ey + 1), (ex - 9, ey + 1)])
        cv.part(lid, C['skin_sh'], None, 0)
        lidl = cv.new_mask(); cv.capsule(lidl, (ex - 8, ey + 1), (ex + 8, ey + 1), 1.6); cv.part(lidl, L)
        pu = cv.new_mask(); cv.ellipse(pu, (ex + 3, ey + 3), 2.5, 2.5); cv.part(pu, L)
    brow = cv.new_mask(); cv.capsule(brow, (ex - 9, ey - 11), (ex + 8, ey - 9), 2); cv.part(brow, C['hair_dk'])
    mo = cv.new_mask()
    if p['mouth'] == 'o':
        cv.ellipse(mo, (hx + 22, hy + 24), 4, 5)
    elif p['mouth'] == 'chew':
        cv.ellipse(mo, (hx + 20, hy + 24), 7, 3)
    else:
        cv.capsule(mo, (hx + 16, hy + 24), (hx + 26, hy + 23), 1.6)
    cv.part(mo, L)
    # front arm + pan in hand
    hand_f = arm(sh_f, p['armF'], True) if pan_mode != 'chest' else None
    if pan_mode == 'hand':
        WEAPON(cv, hand_f, *pan_args)
        hm2 = cv.new_mask(); cv.ellipse(hm2, hand_f, 12, 12); cv.part(hm2, C['skin'], L, 3)
    if p.get('food'):
        fdm = cv.new_mask(); cv.ellipse(fdm, p['food'], 15, 11)
        cv.part(fdm, hexc('#e38e32'), L, 3, shade_mask=cv.ellipse(cv.new_mask(), (p['food'][0], p['food'][1] + 7), 15, 5), shade_col=hexc('#c28758'))
    cv.outline(L, 7)
    if p['smear']:
        a0, a1, r0, r1 = p['smear']
        sm = cv.new_mask(); cv.arc_band(sm, sh_f, r0, r1, a0, a1)
        cv.part(sm, SMEAR, SMEAR_LINE, 2)
    return cv.image()


def P(**kw):
    p = default_pose(); p.update(kw); return p


def anims():
    """name -> (frames, frame_ms, loop, hit_frame)"""
    A = {}
    idle = []
    for i in range(6):
        b = math.sin(i / 6 * 2 * math.pi)
        idle.append(draw(P(hip=(250, 330 + 2 * b), lean=8 + 2 * b, armF=(-80 + 3 * b, 95), head=-2 * b,
                           eyes='closed' if i == 4 else 'half')))
    A['tim_idle'] = (idle, [125] * 6, True, None)
    A['tim_jump-rise'] = ([draw(P(hip=(250, 318), lean=4, legB=(-120, -70), legF=(-30, -110), armB=(-140, -110), armF=(-40, 20))),
                           draw(P(hip=(250, 318), lean=4, legB=(-115, -75), legF=(-35, -105), armB=(-150, -120), armF=(-35, 25)))], [83, 83], True, None)
    A['tim_jump-fall'] = ([draw(P(hip=(250, 322), lean=2, legB=(-100, -70), legF=(-60, -100), armB=(-160, 170), armF=(-20, 40), eyes='wide')),
                           draw(P(hip=(250, 322), lean=2, legB=(-104, -74), legF=(-56, -96), armB=(-165, 165), armF=(-16, 44), eyes='wide'))], [83, 83], True, None)

    def atk(keys, ms, hit, name):
        # the windup holds its extreme pose a little longer and the swing passes in one smear frame
        # (Sakurai); contact time stays the same: 84 + 50 = 134 ms, 67 + 67 + 84 + 50 = 268 ms
        frame_ms = [ms] * len(keys)
        frame_ms[hit - 2], frame_ms[hit - 1] = 84, 50
        A[name] = ([draw(k) for k in keys], frame_ms, False, hit)
    lunge = dict(legB=(-120, -95), legF=(-55, -95))
    # Attack 1: overhand forward arc, contact on frame 2 (134 ms at 15 fps), 7 frames = 469 ms
    atk([P(lean=-4, armF=(110, 150), pan=('hand', 120), armB=(-120, -100)),
         P(lean=10, armF=(60, 70), pan=('hand', 70), smear=(120, 70, 120, 155), **lunge),
         P(lean=18, armF=(-10, 0), pan=('hand', 0), smear=(115, -10, 125, 180), hip=(256, 332), **lunge),
         P(lean=16, armF=(-40, -30), pan=('hand', -35), smear=(30, -45, 130, 160), hip=(256, 332), **lunge),
         P(lean=12, armF=(-50, -40), pan=('hand', -50), hip=(254, 332), **lunge),
         P(lean=10, armF=(-10, 40), pan=('hand', 60)),
         P(lean=8, armF=(-80, 95), pan=('shoulder', 160))], 67, 2, 'tim_pan-attack-1')
    # Attack 2: low-to-high backhand, contact on frame 2, 7 frames
    atk([P(lean=12, armF=(-110, -90), pan=('hand', -120), hip=(250, 336), legB=(-110, -90), legF=(-60, -100)),
         P(lean=14, armF=(-60, -40), pan=('hand', -40), smear=(-120, -40, 120, 150), hip=(254, 336), **lunge),
         P(lean=10, armF=(10, 30), pan=('hand', 25), smear=(-95, 30, 128, 175), hip=(258, 332), **lunge),
         P(lean=4, armF=(50, 70), pan=('hand', 70), smear=(-20, 75, 130, 157), hip=(258, 330), **lunge),
         P(lean=4, armF=(60, 90), pan=('hand', 95), hip=(256, 330), **lunge),
         P(lean=6, armF=(0, 60), pan=('hand', 120)),
         P(lean=8, armF=(-80, 95), pan=('shoulder', 160))], 67, 2, 'tim_pan-attack-2')
    # Attack 3: heavy overhead slam, contact on frame 4 (268 ms), 9 frames = 603 ms
    atk([P(lean=-6, armF=(120, 150), pan=('hand', 140), hip=(248, 332)),
         P(lean=-12, armF=(130, 170), pan=('hand', 165), hip=(246, 336), legB=(-100, -95), legF=(-70, -110)),
         P(lean=-14, armF=(135, 175), pan=('hand', 175), hip=(244, 338), legB=(-100, -95), legF=(-70, -110), eyes='wide'),
         P(lean=20, armF=(60, 50), pan=('hand', 40), smear=(140, 40, 140, 185), hip=(258, 340), **lunge),
         P(lean=34, armF=(-20, -50), pan=('hand', -60), smear=(130, -65, 120, 186), hip=(262, 352), legB=(-135, -95), legF=(-45, -105)),
         P(lean=34, armF=(-25, -55), pan=('hand', -65), smear=(20, -65, 150, 175), hip=(262, 354), legB=(-135, -95), legF=(-45, -105)),
         P(lean=28, armF=(-30, -60), pan=('hand', -70), hip=(260, 350), legB=(-130, -95), legF=(-50, -105)),
         P(lean=14, armF=(-10, 30), pan=('hand', 70), hip=(254, 336)),
         P(lean=8, armF=(-80, 95), pan=('shoulder', 160))], 67, 4, 'tim_pan-attack-3')
    # Plop: dive (loop) and landing
    A['tim_plop-dive'] = ([draw(P(hip=(250, 300), lean=-2, legB=(-95, -92), legF=(-88, -90), armB=(-60, -80), armF=(-60, -85), pan=('hand', -90), eyes='wide', mouth='o')),
                           draw(P(hip=(250, 300), lean=-2, legB=(-97, -94), legF=(-86, -88), armB=(-62, -82), armF=(-62, -88), pan=('hand', -92), eyes='wide', mouth='o'))], [67, 67], True, None)
    A['tim_plop-land'] = ([draw(P(hip=(250, 380), lean=40, legB=(-160, -60), legF=(-20, -110), armF=(-60, -80), pan=('hand', -10), smear=(175, 5, 80, 115))),
                           draw(P(hip=(250, 384), lean=42, legB=(-160, -60), legF=(-20, -110), armF=(-60, -80), pan=('hand', -8))),
                           draw(P(hip=(250, 370), lean=32, legB=(-150, -70), legF=(-30, -105), armF=(-50, -60), pan=('hand', 10))),
                           draw(P(hip=(250, 350), lean=18, legB=(-120, -85), legF=(-55, -100), armF=(-20, 30), pan=('hand', 80))),
                           draw(P(lean=8, armF=(-80, 95), pan=('shoulder', 160)))], [67] * 5, False, 2)
    # Bong: pan held up in front as a shield
    A['tim_bong'] = ([draw(P(lean=4, hip=(248, 334), armF=(-10, 60), pan=('hand', 88), armB=(-60, 0), legB=(-115, -90), legF=(-70, -95))),
                      draw(P(lean=5, hip=(248, 336), armF=(-12, 58), pan=('hand', 87), armB=(-62, -2), legB=(-116, -90), legF=(-70, -95)))], [125, 125], True, None)
    A['tim_bong-hit'] = ([draw(P(lean=-6, hip=(244, 336), armF=(0, 70), pan=('hand', 95), armB=(-60, 0), legB=(-120, -90), legF=(-70, -95), eyes='wide'))], [100], False, None)
    # Roll: tucked ball, 6 frames at 15 fps = 400 ms (i-frames 350 ms set in data)
    roll = []
    for i in range(6):
        a = -i * 60
        roll.append(draw_ball(a))
    A['tim_roll'] = (roll, [67] * 6, False, None)
    # Hurt (12 fps)
    A['tim_hurt'] = ([draw(P(lean=-20, hip=(246, 334), armF=(170, 160), armB=(-150, 160), eyes='wide', mouth='o', head=10)),
                      draw(P(lean=-24, hip=(242, 336), armF=(165, 150), armB=(-155, 160), eyes='wide', mouth='o', head=12)),
                      draw(P(lean=-14, hip=(246, 334), armF=(-120, -100), eyes='closed', head=6)),
                      draw(P(lean=0))], [83] * 4, False, None)
    # Snack: 9 frames at 15 fps = 600 ms
    sn = []
    for i in range(9):
        up = min(1.0, i / 2.0) if i < 7 else (8 - i) / 2.0
        hand_ang = (-60 + 160 * up, 120 * up)
        mouth = 'chew' if 2 <= i <= 6 and i % 2 == 0 else ('o' if 2 <= i <= 6 else 'flat')
        head = -4 + (2 if i % 2 else 0)
        pose = P(armF=hand_ang, eyes='closed' if 3 <= i <= 5 else 'half', mouth=mouth, head=head)
        if i < 7:
            pose['food'] = food_pos(pose)
        sn.append(draw(pose))
    A['tim_snack'] = (sn, [67] * 9, False, None)
    # Death: topple and sit, 6 frames 12 fps
    A['tim_death'] = ([draw(P(lean=-20, hip=(246, 336), eyes='wide', mouth='o', armF=(170, 160))),
                       draw(P(lean=-40, hip=(240, 360), eyes='wide', mouth='o', armF=(160, 150), legF=(-40, -90))),
                       draw(P(lean=-60, hip=(236, 400), eyes='closed', armF=(150, 120), legF=(-10, -30), legB=(-20, -40))),
                       draw(P(lean=-75, hip=(236, 440), eyes='closed', armF=(140, 110), legF=(0, -10), legB=(-10, -20), pan=('hand', 20))),
                       draw(P(lean=-80, hip=(236, 456), eyes='closed', armF=(130, 100), legF=(5, 0), legB=(-5, -10), pan=('hand', 10))),
                       draw(P(lean=-80, hip=(236, 456), eyes='closed', armF=(130, 100), legF=(5, 0), legB=(-5, -10), pan=('hand', 10)))], [83] * 6, False, None)
    return A


def food_pos(p):
    sh = pol(p['hip'], TORSO, 90 - p['lean'])
    sh_f = (sh[0] + 4, sh[1] + 8)
    e = pol(sh_f, UPPER, p['armF'][0])
    h = pol(e, FORE, p['armF'][1])
    return (h[0] + 10, h[1] - 8)


def draw_ball(angle):
    """Roll frame: curled body as a ball with bandana, pan on the back."""
    cv = Canvas(512, 512)
    L = C['line']
    c = (256, 440)
    R = 58

    def rot(dx, dy):
        a = math.radians(angle)
        return (c[0] + dx * math.cos(a) - dy * math.sin(a), c[1] + dx * math.sin(a) + dy * math.cos(a))
    if WEAPON is draw_pan:
        pm = cv.new_mask(); cv.ellipse(pm, rot(-46, -30), 36, 36); cv.part(pm, C['pan_rim'], L, 4)
        pi = cv.new_mask(); cv.ellipse(pi, rot(-46, -30), 28, 28); cv.part(pi, C['pan_dk'])
    b = cv.new_mask(); cv.ellipse(b, c, R, R); cv.part(b, C['apron'], L, 4)
    lg = cv.new_mask(); cv.capsule(lg, rot(-10, 30), rot(34, 26), 18); cv.part(lg, C['pants'], L, 4)
    bt = cv.new_mask(); cv.ellipse(bt, rot(40, 18), 16, 14); cv.part(bt, shade(C['hair'], 0.95), L, 4)
    sh = cv.new_mask(); cv.ellipse(sh, rot(-6, -24), 30, 22); cv.part(sh, C['shirt'], L, 4)
    hd = cv.new_mask(); cv.ellipse(hd, rot(24, -32), 26, 26); cv.part(hd, C['skin'], L, 4)
    bd = cv.new_mask(); cv.ellipse(bd, rot(18, -44), 26, 16); cv.part(bd, C['band'], L, 4)
    if WEAPON is not draw_pan:
        WEAPON(cv, rot(40, 6), 170 - angle)   # hugged: a long blade on the back would dig into the floor
    ar = cv.new_mask(); cv.capsule(ar, rot(0, -6), rot(30, 4), 11); cv.part(ar, C['skin'], L, 3)
    cv.outline(L, 7)
    return cv.image()
