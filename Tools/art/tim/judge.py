"""Gemini 4 Carbon judges Tim's animations: each one as a video at game timing plus a numbered frame strip, and the state
changes as one 60 fps clip plus the transition pairs. Reads LITELLM_BASE_URL / LITELLM_API_KEY; the key is never printed.
usage: python judge.py anim NAME ...   -> <ws>/review/<name>__rN.json
       python judge.py chain           -> <ws>/review/_chain__rN.json"""
import base64, glob, json, os, re, sys, time
import requests
from anim import WS, odir, REF

MODEL = "gemini-4-carbon"
LOCK = REF + "00_approved/design-lock/tim_ingame-sheet__approved.png"
RV = WS + "review/"

RULES = """You are a strict lead 2D animator reviewing hand-drawn frame-by-frame animation for a 2D side-view action roguelite.
The hero is Tim, a deadpan young cook who fights with a cast-iron frying pan. Image 1 is his approved design-lock sheet: his
face, yellow knotted kerchief, cream shirt, patched rust apron, brown trousers, boots and the round pan with a straight handle.
Fixed rules of the project (do not ask to break them):
- strict side view, Tim faces right; the animation plays in place (the engine moves him), feet on one base line (red line in the strip);
- in all locomotion (idle, run, jump, roll) he carries the pan on his near shoulder: the disc rests behind his head and upper back, the
  handle comes forward over the shoulder into his near fist in front of his chest (the lock sheet shows the pan held up in front only
  to present it; the carry is the run's). He takes it off the shoulder only to attack;
- the pan is always the same round pan of the same size: its disc is 108 px in the 512 px frame, 30 % of his 360 px height (that is
  the canon; the lock sheet is drawn at another scale). It is never an ellipse; do not ask to resize it;
- his far arm is usually hidden behind his body; that is intended. If a far arm is visible, it must look natural;
- deadpan face except effort (attack windup/contact) and a grimace (hurt);
- swing smears are drawn into the frames as flat cream crescents with a thin dark brown outline (the project's VFX style); no trails,
  glows, shadows or backgrounds in the frames;
- Tim's response is instant: minimal anticipation in attacks (the first frame of an attack is already the extreme of the windup).
Judge the ANIMATION as a player sees it at game speed (the video) and frame by frame (the strip): readable poses, clear silhouettes,
arcs and spacing, weight, a hit that reads, the loop seam (for loops), on-model drawing in every frame (same proportions, kerchief,
clothes, pan size and shape), no boiling/jitter between frames, no pops in position or size, no anatomy errors (broken limbs,
extra or missing hands, crooked arms, hands like balls on sticks), no cut-off parts.
Score 1-10: 10 = shipped Dead Cells / Hollow Knight quality, 8 = good indie game, ready to ship; 6 = works but has visible flaws; 4 = broken.
Do not inflate. Every issue names the frame number(s) and a concrete fix a generator can act on (pose, angle, position in px of the 512 frame)."""

ANIM = RULES + """

Animation: {name}. Frames: {n}, timings (ms): {ms}, loop: {loop}{hit}.
What it must show: {intent}
Image 2 is the numbered frame strip (frames scaled to 50 %, grey background, red line = base line). The video plays it at game
timing on the cellar wall colour ({rep}).
Return JSON only:
{{"score": 0, "verdict": "pass|fail", "summary": "", "issues": [{{"frames": [1], "severity": "must|should|could", "problem": "", "fix": ""}}]}}
verdict is pass only when there is no "must" issue and the score is at least 8."""

CHAIN = RULES + """

Now judge how Tim goes from one state to another. The video is a 60 fps chain of his animations in the order the game switches
them (name of the current animation in the top-left corner); the timeline:
{log}
Image 2 shows every switch: the last frame of the outgoing animation | the first frame of the incoming one | both overlaid.
The game cuts between animations with no blending, so a switch must read as one motion: no jump of the feet, head or body, no pan
that teleports to a different place, no change of size or of the drawing. Big pose changes are fine where the action changes
(attack windup, the hit of hurt), but carry poses that should match must match.
Return JSON only:
{{"score": 0, "verdict": "pass|fail", "summary": "", "transitions": [{{"from": "", "to": "", "ok": true, "problem": "", "fix": ""}}]}}
verdict is pass only when every transition that a player sees often (idle/run/jump/roll/attack ends) is ok and the score is at least 8."""

INTENT = {
    "tim_idle": "standing idle with the pan on his shoulder: calm breathing, a deadpan blink or small nod; loops seamlessly with no jitter.",
    "tim_run": "a run cycle (two steps), pan on the shoulder; flight phase with both feet off the ground, alternating legs, head bob once a step.",
    "tim_roll": "a quick dodge roll forward along the ground (0.36 s): he tucks into a ball with the pan on his back, rolls over and comes up "
                "into the carry pose with the pan on the shoulder.",
    "tim_hurt": "hit from the front: the body snaps back, grimace, then rebounds and recovers into the carry pose with the pan on the shoulder.",
    "tim_jump-rise": "going up in a jump, pan on the shoulder: frame 1 the push-off (stretched, toes), frame 2 the tuck (knees up). Played once; "
                     "the game holds frame 2 while he rises, so the two frames do not loop.",
    "tim_jump-fall": "falling after the peak, pan on the shoulder: frame 1 the apex (knees still up), frame 2 the legs reaching down for the "
                     "landing. Played once; the game holds frame 2 while he falls, then cuts to idle or run on landing.",
    "tim_pan-attack-1": "combo hit 1, a swing from above and behind forward and down: frame 1 is the extreme of the windup, then the swing with a "
                        "smear, the contact frame (the HIT frame) with the pan in front at waist height, follow-through, back to the pan on the shoulder.",
    "tim_pan-attack-2": "combo hit 2, an upward swing from below forward and up: frame 1 the low extreme of the windup (pan low behind), a smeared "
                        "pass, the HIT frame with the pan in front at chest/head height, follow-through high, back to the pan on the shoulder.",
    "tim_pan-attack-3": "combo finisher, a heavy overhead slam: the pan raised high over his head, extreme windup, a smeared pass, the HIT frame "
                        "with the pan slammed down in front onto the floor with weight, a held recovery, back to the pan on the shoulder.",
}


def b64(p): return base64.b64encode(open(p, "rb").read()).decode()
def img(p): return {"type": "image_url", "image_url": {"url": "data:image/png;base64," + b64(p)}}
def vid(p): return {"type": "file", "file": {"file_data": "data:video/mp4;base64," + b64(p), "format": "video/mp4"}}


def call(content, tries=4):
    base, key = os.environ["LITELLM_BASE_URL"].rstrip("/"), os.environ["LITELLM_API_KEY"]
    for k in range(tries):
        try:
            r = requests.post(base + "/v1/chat/completions", headers={"Authorization": "Bearer " + key},
                              json={"model": MODEL, "messages": [{"role": "user", "content": content}], "max_tokens": 16000,
                                    "response_format": {"type": "json_object"}}, timeout=600)
            r.raise_for_status(); txt = r.json()["choices"][0]["message"]["content"]
            return json.loads(re.search(r"\{.*\}", txt, re.S).group(0))
        except Exception as e:
            print("  retry", k + 1, type(e).__name__, str(e)[:200]); time.sleep(10 * (k + 1))
    raise RuntimeError("Gemini did not answer")


def next_path(tag):
    os.makedirs(RV, exist_ok=True); n = len(glob.glob(RV + f"{tag}__r*.json")) + 1; return RV + f"{tag}__r{n}.json"


def judge_anim(name):
    o = odir(name); spec = json.load(open(o + f"{name}.json"))
    hit = f", hit (contact) frame: {spec['hit_frame'] + 1}" if spec.get("hit_frame") is not None else ""
    base = name.split("~")[0]; intent = INTENT[base]
    if name.endswith("~blockout"):
        intent += (" THESE ARE FLAT-COLOUR BLOCKOUTS (pose guides for the painter), not final art: judge only the poses, the arcs of the "
                   "pan, spacing, timing, silhouettes, weight and whether the action reads; ignore the crude drawing. The carry frames "
                   "drawn in final art are the idle the animation ends in.")
    q = ANIM.format(name=name, n=len(spec["frame_ms"]), ms=spec["frame_ms"], loop=spec["loop"], hit=hit, intent=intent,
                    rep="looped 4 times" if spec["loop"] else "once, then the last frame held 0.5 s")
    ans = call([{"type": "text", "text": q}, img(LOCK), img(o + f"{name}_strip.png"), {"type": "text", "text": "The video:"}, vid(o + f"{name}.mp4")])
    p = next_path(name); json.dump(ans, open(p, "w"), indent=1, ensure_ascii=False); return p, ans


def judge_chain():
    o = WS + "out/_chain/"
    q = CHAIN.format(log=open(o + "chain.txt").read())
    ans = call([{"type": "text", "text": q}, img(LOCK), img(o + "pairs.png"), {"type": "text", "text": "The video:"}, vid(o + "chain.mp4")])
    p = next_path("_chain"); json.dump(ans, open(p, "w"), indent=1, ensure_ascii=False); return p, ans


def show(name, ans):
    print(f"== {name}: {ans.get('verdict')} score {ans.get('score')} - {ans.get('summary', '')}")
    for i in ans.get("issues", []): print(f"  [{i.get('severity')}] frames {i.get('frames')}: {i.get('problem')}  -> {i.get('fix')}")
    for t in ans.get("transitions", []):
        if not t.get("ok"): print(f"  {t.get('from')} -> {t.get('to')}: {t.get('problem')}  -> {t.get('fix')}")


if __name__ == "__main__":
    from concurrent.futures import ThreadPoolExecutor
    if sys.argv[1] == "chain":
        p, a = judge_chain(); show("chain", a)
    else:
        with ThreadPoolExecutor(6) as ex:
            for n, (p, a) in zip(sys.argv[2:], ex.map(judge_anim, sys.argv[2:])): show(n, a)
