"""Tim's combat-core animations with the pan, v12: blockouts (no far arm, v12 verdict) -> GPT-6.2 Astra, one figure per generation
(the v11 method and its code-only post: matting, one scale, one translation, alpha rule, measuring) -> Gemini review (judge.py).
usage: python gen.py blockouts [NAME ...]      blockouts as animations "<name>~blockout" in the workspace (review them first)
       python gen.py run NAME [FRAMES]          generate the frames to make (FRAMES like 1,3,5; default: all in TODO), up to 3 tries each
       python gen.py fix NAME FRAME "TEXT"      one more try of a frame with a review fix added to the prompt
       python gen.py pick NAME                  assemble the animation from the chosen tries -> anims/<name>/ (then anim.py build)
Raw generations, frames and prompts: <ws>/_work/."""
import glob, json, math, os, sys, threading
import numpy as np
from PIL import Image

sys.path.insert(0, "C:/Users/chann/References/v11/_work/scripts")
import gen11 as G           # noqa: E402  (v11: prompt, matting, scale/translate, QA, Astra call)
import blockouts11 as K     # noqa: E402
from blockouts10 import A, H, R, GRIP, BASE  # noqa: E402
import anim                 # noqa: E402

W = anim.WS + "_work/"
for d in ("raw", "frames", "prompts", "refs"): os.makedirs(W + d, exist_ok=True)
G.W = W; G.G10.W = W
dirv, pose = K.G6.dirv, K.G6.pose
FAR = {"far_upper", "far_fore", "far_hand"}
V11 = "C:/Users/chann/References/v11/01_tim/pan/"


# ---------------------------------------------------------------- poses
def carry(**kw):
    P = {k: A(v, float) for k, v in pose(**kw)["P"].items()}; pan, _ = K.with_carry(P); return P, dict(C=pan["C"], F=pan["F"], front=False)


def arm_ok(P, e, h, fm):
    T = []; K.poly(T, K.stadium(P["shoulder"], e, .2 * H), "shirt", "a"); K.poly(T, K.stadium(e, h, .17 * H), "skin", "a"); K.poly(T, K.circle(h, 13), "skin", "a")
    return not (K.mask(T) & fm).any()


def solve_arm(P, target, pan_ang):
    """Elbow and hand nearest to target with the arm off the face, the elbow bent the natural way (0-150 deg) and the pan inside the frame."""
    S = P["shoulder"]; fm = K.face_mask(P); best = None
    for ae in range(-180, 180, 4):
        e = S + dirv(ae, K.L1)
        for bend in range(0, 151, 6):
            h = e + dirv(ae + bend, K.L2); C = h + dirv(pan_ang, R + GRIP); d = float(np.linalg.norm(h - target))
            if best is not None and d >= best[0]: continue
            if not (R + 10 <= C[0] <= 502 - R and R + 16 <= C[1] <= BASE - R - 2) or h[1] < 12: continue
            if not arm_ok(P, e, h, fm): continue
            best = (d, e, h)
    return best[1], best[2]


def swing(front, arm, elbow, pan_ang, smear=None, **kw):
    """The near hand near arm=(angle, length in H) from the shoulder, the pan along pan_ang from the fist.
    smear=(span, width in R): the crescent runs round the shoulder from span degrees behind the pan up to the pan."""
    P = {k: A(v, float) for k, v in pose(arm=arm, elbow=elbow, pan_ang=pan_ang, **kw)["P"].items()}
    P["nelbow"], P["nhand"] = solve_arm(P, P["shoulder"] + dirv(arm[0], arm[1] * H), pan_ang)
    F = P["nhand"]; C = F + dirv(pan_ang, R + GRIP); pan = dict(C=C, F=F, front=front)
    if smear:
        S = P["shoulder"]; ac = K.angle(S, C); pan["smear"] = dict(S=S, r=float(np.linalg.norm(C - S)), a0=ac + smear[0], a1=ac, w=smear[1] * R)
    return P, pan


CARRY = dict(t=16, hip_h=1.64, feet=(14, -12))
BREATH = lambda b: carry(**dict(CARRY, lift=8 * b, head_d=(0, 2 * b), tilt=-1 * b))
SLAM = dict(t=52, hip_h=.98, feet=(60, -60), hx=-26, tilt=-6)
SLAM2 = dict(SLAM, hip_h=.92, t=56)
POSES = {
    "tim_idle": [("rest", BREATH(0), "deadpan"), ("mid", BREATH(.5), "deadpan"), ("inhale", BREATH(1), "deadpan")],
    "tim_jump-rise": [   # launch: stretched up off the toes; then the tuck, held while rising (the head stays up)
        ("launch", carry(t=10, hip_h=1.72, feet=(10, -22), lifts=(4, 26), lift=6), "deadpan"),
        ("tuck", carry(t=14, hip_h=1.76, feet=(30, -4), lifts=(64, 50)), "deadpan")],
    "tim_jump-fall": [   # the apex turns over; then the legs reach down for the floor, held while falling
        ("apex", carry(t=18, hip_h=1.72, feet=(24, -2), lifts=(46, 36)), "deadpan"),
        ("reach", carry(t=12, hip_h=1.7, feet=(22, -18), lifts=(8, 22)), "deadpan")],
    "tim_hurt": [        # v12: impact snaps the chest back, pan jolts up; rebound forward into a small crouch; recovery = v11 hurt 3
        ("impact", swing(False, (40, .7), "down", -100, t=-20, hip_h=1.56, feet=(20, -18), hx=-10, head_d=(-14, -4), tilt=24), "hurt"),
        ("rebound", carry(t=30, hip_h=1.48, feet=(20, -16), hx=6, head_d=(6, 4), tilt=-10), "hurt")],
    "tim_pan-attack-1": [   # overhead: from high behind the head forward and down onto the waist line
        ("windup", swing(False, (-150, .9), "up", -125, t=-14, hip_h=1.58, feet=(30, -36), hx=-8, tilt=8), "effort"),
        ("smear", swing(True, (150, 1.05), "up", 125, smear=(60, 1.1), t=8, hip_h=1.5, feet=(40, -44), hx=-10), "effort"),
        ("hit", swing(True, (78, 1.12), "down", 92, smear=(95, 1.2), t=28, hip_h=1.36, feet=(58, -60), hx=-18), "effort"),
        ("follow", swing(True, (40, 1.05), "down", 60, t=40, hip_h=1.24, feet=(54, -58), hx=-18, tilt=-8), "deadpan"),
        ("lift", swing(True, (120, .62), "down", -172, t=20, hip_h=1.52, feet=(36, -36), hx=-10), "deadpan"),
        ("over", swing(False, (30, .5), "down", -140, t=18, hip_h=1.56, feet=(30, -30), hx=-6), "deadpan")],
    "tim_pan-attack-2": [   # uppercut: from low behind his back leg up through the front to head height
        ("windup", swing(False, (-35, 1.0), "back", -20, t=34, hip_h=1.3, feet=(40, -44), hx=-4, tilt=-4), "effort"),
        ("smear", swing(True, (20, 1.0), "down", 40, smear=(-65, 1.1), t=24, hip_h=1.38, feet=(46, -46), hx=-10), "effort"),
        ("hit", swing(True, (100, 1.05), "down", 115, smear=(-110, 1.2), t=6, hip_h=1.58, feet=(40, -40), hx=-12, tilt=6), "effort"),
        ("follow", swing(False, (170, 1.0), "fwd", -170, t=-8, hip_h=1.66, feet=(30, -30), hx=-10, tilt=10), "deadpan"),
        ("arcback", swing(False, (-165, .85), "up", -135, t=4, hip_h=1.62, feet=(30, -30), hx=-8, tilt=6), "deadpan")],
    "tim_pan-attack-3": [   # slam: the pan already high behind the head, arched back, then down onto the floor in front with the whole body
        ("arch", swing(False, (-165, 1.0), "up", -120, t=-16, hip_h=1.7, feet=(30, -38), lifts=(10, 0), hx=-10, tilt=12), "effort"),
        ("smear", swing(True, (155, 1.05), "up", 130, smear=(65, 1.1), t=14, hip_h=1.46, feet=(46, -50), hx=-12), "effort"),
        ("slam", swing(True, (10, 1.1), "down", 88, smear=(95, 1.4), **SLAM), "effort"),
        ("slamhold", swing(True, (8, 1.1), "down", 88, **SLAM2), "effort"),
        ("rise", swing(True, (115, .7), "down", 165, t=24, hip_h=1.44, feet=(44, -46), hx=-16), "deadpan"),
        ("arch2", swing(False, (-160, 1.0), "up", -112, t=-20, hip_h=1.72, feet=(30, -38), lifts=(12, 0), hx=-12, tilt=14), "effort")],
}
# frame lists (drawing per frame: own key, "idle0", or another animation's key) and game timings (the placeholders')
SEQ = {
    "tim_idle": (["rest", "mid", "inhale", "mid"], [375, 125, 375, 125], True, None),
    "tim_jump-rise": (["launch", "tuck"], [83, 83], False, None),
    "tim_jump-fall": (["apex", "reach"], [83, 83], False, None),
    "tim_hurt": (["impact", "rebound", "idle0"], [83, 83, 83], False, None),
    "tim_pan-attack-1": (["windup", "smear", "hit", "follow", "lift", "over", "idle0"], [84, 50, 67, 67, 67, 67, 67], False, 2),
    "tim_pan-attack-2": (["windup", "smear", "hit", "follow", "arcback", "tim_pan-attack-1:over", "idle0"], [84, 50, 67, 67, 67, 67, 67], False, 2),
    "tim_pan-attack-3": (["arch", "arch2", "arch2", "smear", "slam", "slamhold", "rise", "tim_pan-attack-1:over", "idle0"],
                         [67, 67, 84, 50, 67, 67, 67, 67, 67], False, 4),
}
NOTE = {
    "smear": "The swing is fast: the pan is blurred into its flat cream smear crescent exactly as the blockout shows.",
    "slam": "The pan has just slammed flat onto the floor in front of him with his whole weight: knees bent, back bent forward.",
    "slamhold": "The pan lies slammed onto the floor in front of him, he holds the pose with his whole weight on it: knees bent, back bent forward. No smear.",
    "tuck": "He is in the air going up: both knees pulled up, his boots off the ground exactly where the blockout has them; the kerchief tails and "
            "the apron hem trail down from the upward speed.",
    "launch": "He has just pushed off: on the tips of his toes, body stretched up.",
    "apex": "He is in the air at the top of a jump, knees still bent up.",
    "reach": "He is in the air falling: legs reaching down for the floor, toes pointing down; the kerchief tails and the apron hem lift from the fall.",
    "impact": "He has just been hit from the front: his upper body snaps back from the hips, chest and shoulders back, the head thrown back with "
              "the chin up, eyes shut, teeth clenched; the pan jolts up off his shoulder together with his fist.",
    "rebound": "The rebound after the hit: his body comes forward past upright into a small crouch, head forward and down, still grimacing; the "
               "pan drops back onto his shoulder.",
    "inhale": "Idle: he breathes in, chest and shoulders slightly up; deadpan, bored.",
    "rest": "Idle: standing calmly, the pan resting on his shoulder; deadpan, bored.",
    "mid": "Idle: standing calmly, half way through a breath; deadpan, bored.",
}
ROLL5 = carry(t=50, hip_h=1.0, feet=(30, -6), hx=8)    # Gemini: a forward crouch with the feet under the hips bridges the roll to the rise


_bl, _lock = {}, threading.Lock()


def build(name):
    """[(L, P, m, key, face)] per drawing key of the animation."""
    out = {}
    if name in ("tim_run", "tim_roll"):
        src = {"tim_run": "tim_run", "tim_roll": "tim_dodge-roll"}[name]
        for i, r in enumerate(K.build_one(src)):
            L = [it for it in r["L"] if it[4] not in FAR]; out[f"f{i + 1}"] = (L, r["P"], r["m"], r["m"].get("face", "deadpan"))
        if name == "tim_run": return out
    src = list(POSES.get(name, []))
    if name == "tim_roll": src = [("f5", ROLL5, "deadpan")]
    for key, (P, pan), face in src:
        L, g = K.figure(P, pan, face, "fist"); L = [it for it in L if it[4] not in FAR]
        low = int(np.nonzero(np.array(K.render(L, size=(512, 700), only={"near_leg", "far_leg"}))[..., 3].any(1))[0].max())
        if not name.startswith("tim_jump"):             # grounded: the lowest boot on the base line
            dy = A([0.0, BASE - low]); P = {k: v + dy for k, v in P.items()}; pan = K.shift_pan(pan, dy)
            L, g = K.figure(P, pan, face, "fist"); L = [it for it in L if it[4] not in FAR]
        for _ in range(40):           # a smear that leaves the frame gets thinner and shorter (v11)
            if not pan.get("smear"): break
            T = []; K.smear(T, pan["smear"]); ys, xs = np.nonzero(K.mask(T))
            if ys.min() >= 8 and xs.min() >= 8 and xs.max() <= 503: break
            pan["smear"] = dict(pan["smear"], w=pan["smear"]["w"] * .95, a0=pan["smear"]["a0"] + 2 * np.sign(pan["smear"]["a1"] - pan["smear"]["a0"]))
        L, g = K.figure(P, pan, face, "fist"); L = [it for it in L if it[4] not in FAR]
        ys, xs = np.nonzero(np.array(K.render(L))[..., 3] > 8)
        dx = (505 - xs.max() if xs.max() > 505 else 0) + (6 - xs.min() if xs.min() < 6 else 0)
        if dx:                        # he steps back (or forward) so the pan stays inside the frame
            d = A([float(dx), 0.0]); P = {k: v + d for k, v in P.items()}; pan = K.shift_pan(pan, d)
            L, g = K.figure(P, pan, face, "fist"); L = [it for it in L if it[4] not in FAR]
        m = K.measures(L, P)
        if g: m.update(disc_center=[float(x) for x in g["C"]], fist=[float(x) for x in g["grip"]])
        out[key] = (L, P, m, face)
    return dict(sorted(out.items())) if name == "tim_roll" else out


def drawings(name):
    if name not in _bl:
        with _lock:
            if name not in _bl: _bl[name] = build(name)
    return _bl[name]


TODO = {"tim_idle": ["rest", "mid", "inhale"], "tim_run": [1, 2, 5, 6, 7, 8], "tim_roll": [1, 2, 3, 4, 5, 6, 7], "tim_hurt": ["impact", "rebound"],
        "tim_jump-rise": ["launch", "tuck"], "tim_jump-fall": ["apex", "reach"],
        "tim_pan-attack-1": ["windup", "smear", "hit", "follow", "lift", "over"], "tim_pan-attack-2": ["windup", "smear", "hit", "follow"],
        "tim_pan-attack-3": ["arch", "smear", "slam", "slamhold", "rise"]}
KEPT = {"tim_run": {3: V11 + "tim_run/tim_run_02__candidate.png", 4: V11 + "tim_run/tim_run_03__candidate.png"},
        "tim_roll": {8: V11 + "tim_dodge-roll/tim_dodge-roll_07__candidate.png"}}
ORDER = {"tim_run": [1, 2, 3, 4, 5, 6, 7, 8], "tim_roll": [1, 2, 3, 4, 5, 6, 7, 8]}


def keys(name): return [f"f{i}" for i in ORDER[name]] if name in ORDER else [k for k, _, _ in POSES[name]]
def kid(name, key): return keys(name).index(key) + 1          # 1-based index used in file names


# ---------------------------------------------------------------- hooks into gen11
def _blockout(name, i):
    L, P, m, face = drawings(name)[keys(name)[i - 1]]; return L, P, None, m


def _neighbours(name, i):
    """Up to two finished drawings of this animation nearest in order, else the idle (the look reference)."""
    ks = keys(name); have = {}
    for k, p in KEPT.get(name, {}).items(): have[k] = p
    for j in range(1, len(ks) + 1):
        c = pick_best(name, j)
        if c: have[j] = c[0]
    near = sorted([k for k in have if k != i], key=lambda k: abs(k - i))[:2]
    return [(k, have[k]) for k in near]


EXTRA = {}   # (name, i) -> review fix text for the next try


def _prompt_full(name, i, nums):
    key = keys(name)[i - 1]; face = drawings(name)[key][3]
    G.HEAD[name] = {i: face} if face != "deadpan" else {}
    t = _orig_prompt(name, i, nums)
    t += "\n\nNO FAR ARM: Tim's far (left) arm is completely hidden behind his body in this frame: draw no second hand, no second sleeve, " \
         "no far shoulder and no arm shape behind his back or under his chin. His near (right) hand alone holds the pan's handle."
    t += "\n\nFRAME: the whole figure, the pan and any smear stay fully inside the picture with a clear margin; nothing is cut by the edge."
    if name == "tim_roll" and 2 <= i <= 5:
        t += "\n\nHe is mid-roll: the pose is acrobatic on purpose (tumbling, upside down), keep it exactly; knees tucked tight to his chest; " \
             "the whole frying pan rides on his back exactly where the blockout shows it, its handle in his near fist."
    if key in NOTE: t += "\n\nPOSE NOTE: " + NOTE[key]
    if (name, i) in EXTRA: t += "\n\nREVIEW FIX (the previous try of this frame was rejected for this; fix it): " + EXTRA[(name, i)]
    return t


_orig_prompt = G.prompt
G.blockout, G.neighbours, G.prompt = _blockout, _neighbours, _prompt_full     # gen11.generate looks these up in its module
G.NO_IDLE.update({"tim_roll": {2, 3, 4, 5}})


# ---------------------------------------------------------------- tries
def tries(name, i):
    return [json.load(open(j)) for j in sorted(glob.glob(W + f"frames/{name}/f{i:02d}__t*.json"))]


def pick_best(name, i):
    """(png, qa) of the chosen try: a try marked in <ws>/_work/frames/<name>/chosen.json wins, else auto QA first, then the smallest drift."""
    ch = W + f"frames/{name}/chosen.json"
    if os.path.exists(ch):
        tag = json.load(open(ch)).get(str(i))
        if tag: return W + f"frames/{name}/f{i:02d}__{tag}.png", None
    c = [d for d in tries(name, i) if "auto_ok" in d]
    if not c: return None
    b = min(c, key=lambda d: (not d["auto_ok"], d["drift_max"])); return W + f"frames/{name}/f{i:02d}__{b['tag']}.png", b


def make(name, i, maxtry=3, extra=None):
    if extra: EXTRA[(name, i)] = extra
    n0 = len(tries(name, i)); best = None
    for t in range(n0 + 1, n0 + maxtry + 1):
        d = G.generate(name, i, f"t{t}")
        print(name, keys(name)[i - 1], f"t{t}", {k: d.get(k) for k in ("auto_ok", "drift_max", "error")}, flush=True)
        if "error" in d: continue
        if d["auto_ok"]: break
        if extra: break          # a review fix gets one try per call
    EXTRA.pop((name, i), None)


def run_anim(name, only=None):
    ks = keys(name); todo = [kid(name, k if isinstance(k, str) else f"f{k}") for k in TODO[name]]
    if only: todo = [t for t in todo if t in only]
    for i in todo:
        if any(d.get("auto_ok") for d in tries(name, i)): continue
        make(name, i)


def assemble(name):
    """anims/<name>/ from the chosen drawings, in the game's frame order and timings."""
    if name in ORDER:
        fr = []
        for i in ORDER[name]:
            if i in KEPT.get(name, {}):
                f = G.alpha_rule(np.array(Image.open(KEPT[name][i]).convert("RGBA")))
                blk = np.array(K.render(drawings(name)[f"f{i}"][0])); ys, xs = np.nonzero(f[..., 3] > 128)
                f, _ = G.scale_translate(f, np.nonzero(blk[..., 3] > 128)[0].max(), (xs.min() + xs.max()) / 2, False); fr.append(f)
            else: fr.append(np.array(Image.open(pick_best(name, i)[0]).convert("RGBA")))
        ms = [83] * 8 if name == "tim_run" else [45] * 8
        anim.save(name, fr, ms, name == "tim_run"); return
    seq, ms, loop, hit = SEQ[name]; fr = []
    for k in seq:
        if k == "idle0": p = pick_best("tim_idle", 1)[0]
        elif k == "v11:hurt3": p = V11 + "tim_hurt/tim_hurt_02__candidate.png"
        elif ":" in k: n2, k2 = k.split(":"); p = pick_best(n2, kid(n2, k2))[0]
        else: p = pick_best(name, kid(name, k))[0]
        fr.append(np.array(Image.open(p).convert("RGBA")))
    anim.save(name, fr, ms, loop, hit)


def blockouts(names):
    for name in names:
        if name in ORDER:
            fr = [np.array(K.render(drawings(name)[f"f{i}"][0])) for i in ORDER[name]]; ms = [83] * 8 if name == "tim_run" else [45] * 8
            anim.save(name + "~blockout", fr, ms, name == "tim_run"); continue
        seq, ms, loop, hit = SEQ[name]; fr = []
        for k in seq:
            if k == "idle0": fr.append(np.array(K.render(drawings("tim_idle")["rest"][0]))); continue
            if k == "v11:hurt3": fr.append(np.array(Image.open(V11 + "tim_hurt/tim_hurt_02__candidate.png").convert("RGBA"))); continue
            n2, k2 = k.split(":") if ":" in k else (name, k)
            fr.append(np.array(K.render(drawings(n2)[k2][0])))
        anim.save(name + "~blockout", fr, ms, loop, hit)


def reset(name, key):
    """A changed pose: its old tries go to frames/<name>/_old/."""
    i = kid(name, key); d = W + f"frames/{name}/"; os.makedirs(d + "_old", exist_ok=True)
    for p in glob.glob(d + f"f{i:02d}__*"): os.replace(p, d + "_old/" + os.path.basename(p))


if __name__ == "__main__":
    cmd, a = sys.argv[1], sys.argv[2:]
    if cmd == "blockouts": blockouts(a or list(TODO))
    elif cmd == "run":
        from concurrent.futures import ThreadPoolExecutor
        names = [x for x in a if x in TODO] or list(TODO)
        with ThreadPoolExecutor(len(names)) as ex: list(ex.map(run_anim, names))
    elif cmd == "fix": make(a[0], kid(a[0], a[1]) if not a[1].isdigit() else int(a[1]), 1, a[2])
    elif cmd == "reset":
        for k in a[1:]: reset(a[0], k)
    elif cmd == "pick":
        for n in a: assemble(n); print("assembled", n)
