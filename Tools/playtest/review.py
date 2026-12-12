"""Video reviewers for an agent playtest round, through the LiteLLM proxy (based on Tools/combat-review/review.py).

  python Tools/playtest/review.py --round slice/round-1 --stage "This build is the vertical slice: …" [--personas novice,master]
  python Tools/playtest/review.py --round slice/round-1 --summary
  python Tools/playtest/review.py --root feel --round round-1 --feel     # the basics of feel: three reviews a video, the median counts

Gemini 4 Carbon (the only model on the proxy that takes video) watches the session video with sound, cut into pieces
of at most two minutes (and ~14 MB) with an overlap, and gets the player's notes and report. It says how the combat feels (the criteria of the earlier
review), whether each player complaint shows in the recording and whether it agrees, and what the player missed.
Reads LITELLM_BASE_URL and LITELLM_API_KEY; the key is never printed or written."""
import argparse
import glob
import json
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "combat-review"))
import stand  # noqa: E402
import review as old  # noqa: E402  (call, parse_json, video_part, image_part, run, duration)

MODELS = {"gemini": "gemini-4-carbon"}
CRITERIA = ["responsiveness", "control_joy", "combat_feel", "fairness", "clarity", "level_design", "cooking_and_builds", "characters_and_humor", "pacing", "wish_to_continue"]
CHUNK_S, OVERLAP_S, MAX_MB = 120.0, 6.0, 14.0
GAME = os.path.join(stand.ROOT, "Recordings", "game")

PROMPT = """You review a recorded play session of "Dungeon Kitchen", a 2D side-view action roguelite (rooms like Dead Cells, a hub and
guests like Hades): a deadpan cook, Tim, hunts pantry fauna with a frying pan, cooks what he catches into power-ups at campfires, and
returns to his tavern, where monster guests wait for supper. {stage}
The player is an AI agent playing like a specific kind of human ({persona}); its notes and final report are below (in Russian). The game
paused while the player thought, so the recording plays in real game time without pauses; now and then the player stands still because a
turn ended: that is not the game's fault. Text in the game is Russian.

PLACEHOLDERS, do not judge them: the drawing and frame-by-frame animation of Tim, the enemies and effects (flat stand-ins), and every
sound (synthesized; there is no music yet). Judge what the game does: timing, response, weight, clarity, fairness, choices, rooms, humour.

Fixed design rules, do not propose breaking them (if one hurts, say so under rule_concerns): no parry, a dodge roll with 0.35 s of
invulnerability; enemy windups at least 0.5 s (0.8 s for garnished elites); danger is shown only by flat magenta shapes plus a warning
sound; no button prompts, no text tutorials, no minimap on the screen (the map of visited rooms on View and in the pause is intended), the pan's raised block is a hold without timing and is intended, no numbers on the HUD (health is the soup in the ladle, lives of snack are the
baskets, gadgets bottom left); after death a scene in the tavern instead of statistics; no vignette, light rays or colour grading.
{extra}
Your three tasks:
1. Score what this part shows, 1 to 10, on each criterion: {criteria}. Anchors: 10 = the best moments of Dead Cells or Hades, 8 = a game
   you would gladly recommend, 7 = a solid indie game, 5 = works but flat. Use null for a criterion this part does not show (for example
   combat_feel in a part spent in the tavern). Every score below 9 needs a concrete fix in "why".
   control_joy is the pleasure of simply moving and hitting as Tim; responsiveness is whether he answers presses at once.
2. For every player complaint (notes and "disliked" items) that falls in this part: is it visible, do you agree, why. Some are the
   player's own mistake (misread the picture, pressed late, planned badly): say so.
3. Find what the player did not notice: bugs, unfair or unreadable moments, flat feedback, dead ends, things that look broken.

Return JSON only:
{{"scores": {{"<criterion>": {{"score": 0, "why": ""}}}},
 "complaints": [{{"t": "", "complaint": "", "visible": "yes|no|unclear", "agree": "yes|no|partly", "kind": "bug|feel|readability|difficulty|design|player_error", "why": ""}}],
 "missed": [{{"severity": "blocker|must|should|could", "t": "", "observation": "", "fix": ""}}],
 "best_moments": [{{"t": "", "what": ""}}],
 "rule_concerns": [""]}}"""

MASTER = """
This player is the judge of the controls. Look especially at Tim's response: every press that visibly did nothing or came late, cancels
(a roll out of a swing, a jump out of a roll), the length of the freezes, how he accelerates, lands and turns."""


BASICS = ["response", "run", "jump", "roll", "guard", "strike", "hit", "specials", "hurt", "camera", "smoothness"]
FEEL_RUNS = 3

FEEL_PROMPT = """You review a recorded play session of "Dungeon Kitchen", a 2D side-view action roguelite in the vein of Dead Cells: a cook,
Tim, fights pantry fauna with kitchen tools. You judge ONE thing: the basics of game feel, i.e. what the hero does in answer to a press
and when. Not the difficulty, the levels, the build system or the story.

The recording is real game time at 60 fps (the game stood still while the player thought, so the player sometimes stands idle between
turns: not the game's fault). {where}

THE INPUT BAR under the picture shows the player's gamepad on every frame, as in fighting-game breakdowns:
- left: the stick (the square is where it is tilted);
- the lamps A B X Y LB / RB LT RT UP MENU light up while the button is held;
- the piano roll: the last two seconds of input, the right edge is NOW; the top row is the stick (teal = right, orange = left, a white
  line on its upper or lower edge = up or down), then one row per button A, X, Y, B, RT, LB, RB, LT (d-pad UP only has a lamp);
- the game clock in seconds.
Controls: left stick moves; A jump (hold = higher; down + A on a board drops through it); X attack (press again for the series;
up + X launches a light enemy; down + X in the air = dive attack); Y the weapon's special (the pan: hold = raised guard); RT or B dodge
roll (B also takes or uses what is near); LB and RB the two gadgets; LT or d-pad UP eat a snack (heal); VIEW map; MENU pause.
Use the bar to see WHEN a button went down and on which frame Tim visibly answered.
{weapons}
PLACEHOLDERS, do not judge them: the drawing and frame-by-frame animation of Tim, the enemies and the effects (flat stand-ins) and every
sound (synthesized, no music). Judge only timing, motion, response, feedback and the camera.

Fixed design rules, do not propose breaking them: no parry (the guard is a hold without timing); the dodge roll has 0.35 s of
invulnerability; enemy windups are at least 0.5 s (0.8 s for elites); danger is shown only by flat magenta shapes; the player's attacks are
flat cream-white arcs and puffs, no trails; no numbers on the HUD. Do not ask for more screen shake, flashes or particles for their own
sake: overload is a failure of feel too.

Score each BASIC that this part of the video shows, 1 to 10 in steps of 0.5. 10 = the level of the best moments of Dead Cells and Hollow
Knight; 9.5 = you would not change anything you can name; 8 = good but with a nameable flaw; 6 = works but mushy. Use null for a basic
this part does not show. EVERY score below 10 needs "fix": one concrete change (what, by how much), and "moment": the video time and
what happened there. The basics:
- response: a press is answered on the next frame; presses are not lost; the stick has no dead feel or jerks; menus answer at once;
- run: instant start, stop and turn; no sticking on edges and boards;
- jump: height by hold, an arc without floatiness, fast fall, forgiveness at an edge and before landing, ledge grab and pull-up, drop
  from a board, landing;
- roll: response, distance, invulnerability, cancel into an attack and a jump, roll in the air;
- guard: how fast it comes up, how it holds, the feedback to both sides;
- strike: SEPARATELY FOR EACH WEAPON seen in this part: windup, contact, weight, the step and follow-through, the series, cancels (a
  roll or a jump out of a swing must come out at once);
- hit: freeze by weight, the impact frame, sparks, knockback, the enemy's reaction and death;
- specials: the dive attack from above, the snack, the gadgets: response and feedback;
- hurt: it is clear what hit Tim and from where; it is fair; control returns fast;
- camera: follows and leads, does not jerk; shake only where earned and never nauseating;
- smoothness: an even frame without hitches; room transitions without pauses or lost presses.

Then: for every player complaint (the notes and the "disliked" items below, in Russian) that falls in this part: is it visible on the
video, do you agree, why (some are the player's own mistake: say so). And what the player missed.

Return JSON only:
{{"basics": {{"response": {{"score": 0, "why": "", "moment": "", "fix": ""}}, "run": {{}}, "jump": {{}}, "roll": {{}}, "guard": {{}},
  "strike": {{"<weapon id>": {{"score": 0, "why": "", "moment": "", "fix": ""}}}},
  "hit": {{}}, "specials": {{}}, "hurt": {{}}, "camera": {{}}, "smoothness": {{}}}},
 "complaints": [{{"t": "", "complaint": "", "visible": "yes|no|unclear", "agree": "yes|no|partly", "kind": "bug|feel|readability|player_error", "why": ""}}],
 "missed": [{{"basis": "", "severity": "blocker|must|should|could", "t": "", "observation": "", "fix": ""}}],
 "best_moments": [{{"t": "", "what": ""}}]}}"""


def weapon_timeline(d, first):
    """Which weapon was in hand when: the session's first one and every `bench weapon` after."""
    out = [(0.0, first or "pan")]
    for t in read_jsonl(os.path.join(d, "turns.jsonl")):
        b = (t.get("bench") or "").split()
        if len(b) > 1 and b[0] == "weapon":
            out.append((t["frame"] / stand.FPS, " ".join(b[1:])))
    return out


def feel_chunks(video):
    """Pieces of the review video (the one with the input bar) of at most CHUNK_S seconds, re-encoded to fit MAX_MB."""
    dur = old.duration(video)
    out, start, i = [], 0.0, 0
    while start < dur - 0.5:
        length = min(CHUNK_S, dur - start)
        dst = os.path.join(os.path.dirname(video), f"feel_chunk{i}.mp4")
        if not os.path.exists(dst):
            kbps = int(min(2600, (MAX_MB * 8 * 1024) / max(length, 1) - 140))
            old.run(["ffmpeg", "-y", "-v", "error", "-ss", f"{start:.3f}", "-t", f"{length:.3f}", "-i", video, "-c:v", "libx264",
                     "-preset", "medium", "-b:v", f"{kbps}k", "-maxrate", f"{kbps}k", "-bufsize", f"{kbps * 2}k",
                     "-c:a", "aac", "-b:a", "128k", dst])
        out.append((start, start + length, dst))
        if start + length >= dur - 0.01:
            break
        start += CHUNK_S - OVERLAP_S
        i += 1
    return out


def flat(basics):
    """{"response": {...}, "strike": {"pan": {...}}} -> {"response": {...}, "strike:pan": {...}}"""
    out = {}
    for k, v in (basics or {}).items():
        if k == "strike" and isinstance(v, dict) and "score" not in v:
            out.update({f"strike:{w}": x for w, x in v.items() if isinstance(x, dict)})
        elif isinstance(v, dict):
            out[k] = v
    return out


def num(v):
    try:
        return float(str(v).replace(",", "."))
    except (TypeError, ValueError):
        return None


def median(v):
    v = sorted(v)
    return None if not v else v[len(v) // 2] if len(v) % 2 else round((v[len(v) // 2 - 1] + v[len(v) // 2]) / 2, 2)


def feel_session(rnd_dir, name, limit=20):
    """FEEL_RUNS independent reviews of one session's video; within a review a basic's score is the mean over the parts that show it,
    across the reviews the median counts."""
    d = os.path.join(rnd_dir, name)
    video = os.path.join(d, "review.mp4")
    if not os.path.exists(video):
        if not os.path.exists(os.path.join(d, "video_only.mp4")):
            print("no video", name)
            return
        stand.review_video(d)
    with open(os.path.join(rnd_dir, "plan.json"), encoding="utf-8") as f:
        o = json.load(f).get(name, {})
    tl = weapon_timeline(d, o.get("weapon"))
    _, ptxt = player_material(d)
    out = os.path.join(rnd_dir, "reviews")
    os.makedirs(out, exist_ok=True)
    where = ("The player is on a testing ground (a long room with a running track, ledges, gaps, boards, a low ceiling and an arena with "
             "dummies; numbers on the wall are distances and heights in units) and tries the basics one at a time; beasts and dummies "
             "appear at the player's request." if o.get("polygon") else "The player fights through real levels.")
    parts = pick(feel_chunks(video), d, limit)

    def one(job):
        run, i, (a0, b0, clip) = job
        raw = os.path.join(out, f"{name}_feel{run}.chunk{i}.raw.txt")
        js = raw.replace(".raw.txt", ".json")
        if os.path.exists(js):
            with open(js, encoding="utf-8") as f:
                return run, json.load(f)
        inhand = [w for t, w in tl if t <= a0][-1:] + [f"{w} from {t - a0:.0f} s of this video" for t, w in tl if a0 < t < b0]
        weapons = "Weapon in Tim's hands in this part: " + "; ".join(inhand) + ". Name the strike scores by these weapon ids."
        content = [{"type": "text", "text": FEEL_PROMPT.format(where=where, weapons=weapons)},
                   {"type": "text", "text": ptxt},
                   {"type": "text", "text": f"This video is the part of the session from {a0:.1f} s to {b0:.1f} s of game time "
                                            f"(the clock in the bar shows game time). Only judge complaints in this range."},
                   old.video_part(clip)]
        print("asking", name, f"review {run} part {i}", flush=True)
        r = ask(MODELS["gemini"], content, raw)
        if r:
            with open(js, "w", encoding="utf-8") as f:
                json.dump(r, f, ensure_ascii=False, indent=1)
        return run, r

    from concurrent.futures import ThreadPoolExecutor
    with ThreadPoolExecutor(4) as ex:
        got = list(ex.map(one, [(run, i, part) for run in range(FEEL_RUNS) for i, part in enumerate(parts)]))
    runs = []
    for run in range(FEEL_RUNS):
        res = [flat(r.get("basics")) for n, r in got if n == run and r]
        keys = sorted({k for r in res for k in r})
        sc = {}
        for k in keys:
            v = [x for x in (num(r.get(k, {}).get("score")) for r in res) if x is not None]
            if v:
                sc[k] = round(sum(v) / len(v), 2)
        if sc:
            runs.append(sc)
    keys = sorted({k for r in runs for k in r})
    med = {k: {"median": median([r[k] for r in runs if k in r]), "reviews": [r.get(k) for r in runs]} for k in keys}
    lists = {key: [dict(x, review=n) for n, r in got if r for x in (r.get(key) or []) if isinstance(x, dict)] for key in ("complaints", "missed", "best_moments")}
    low = [{"basis": k, "review": n, **{f: x.get(f) for f in ("score", "why", "moment", "fix")}}
           for n, r in got if r for k, x in flat(r.get("basics")).items() if (num(x.get("score")) or 10) < 10]
    with open(os.path.join(out, f"{name}_feel.json"), "w", encoding="utf-8") as f:
        json.dump({"scores": med, "below_ten": low, **lists}, f, ensure_ascii=False, indent=1)
    print("  ", name, {k: v["median"] for k, v in med.items()}, flush=True)


def feel_summary(rnd_dir):
    """The gate's table: every basic by hand (the players' own reports) and by eye (Gemini's median per video)."""
    cols, rows = [], {}
    for name in sorted(x for x in os.listdir(rnd_dir) if os.path.isdir(os.path.join(rnd_dir, x)) and x not in ("reviews", "build")):
        rp = os.path.join(rnd_dir, name, "report.json")
        if os.path.exists(rp):
            with open(rp, encoding="utf-8") as f:
                hand = flat((json.load(f) or {}).get("basics"))
            cols.append(name)
            for k, v in hand.items():
                rows.setdefault(k, {})[name] = num(v.get("score"))
        gp = os.path.join(rnd_dir, "reviews", f"{name}_feel.json")
        if os.path.exists(gp):
            with open(gp, encoding="utf-8") as f:
                g = json.load(f)["scores"]
            cols.append(name + " gemini")
            for k, v in g.items():
                rows.setdefault(k, {})[name + " gemini"] = v["median"]
    order = sorted(rows, key=lambda k: (BASICS.index(k.split(":")[0]) if k.split(":")[0] in BASICS else 99, k))
    print("| basis | " + " | ".join(cols) + " | min |")
    print("|---|" + "---|" * (len(cols) + 1))
    worst = {}
    for k in order:
        v = [rows[k].get(c) for c in cols]
        have = [x for x in v if x is not None]
        worst[k] = min(have) if have else None
        print(f"| {k} | " + " | ".join("-" if x is None else f"{x:g}" for x in v) + f" | {worst[k] if worst[k] is not None else '-'} |")
    fail = [k for k in order if worst[k] is None or worst[k] < 9.5]
    print("below 9.5:", ", ".join(fail) if fail else "none")
    with open(os.path.join(rnd_dir, "reviews", "feel_summary.json"), "w", encoding="utf-8") as f:
        json.dump({"rows": rows, "below": fail}, f, ensure_ascii=False, indent=1)


def read_jsonl(p):
    if not os.path.exists(p):
        return []
    with open(p, encoding="utf-8") as f:
        return [json.loads(ln) for ln in f if ln.strip()]


def player_material(d):
    notes = read_jsonl(os.path.join(d, "notes.jsonl"))
    rep = {}
    if os.path.exists(os.path.join(d, "report.json")):
        with open(os.path.join(d, "report.json"), encoding="utf-8") as f:
            rep = json.load(f)
    txt = "Player notes (game time: text):\n" + "\n".join(f"- {n['time']}: {n['text']}" for n in notes)
    txt += "\n\nPlayer final report:\n" + json.dumps(rep, ensure_ascii=False, indent=1)
    return notes, txt


def chunks(video):
    """Pieces of at most CHUNK_S seconds with OVERLAP_S overlap, re-encoded to fit MAX_MB."""
    dur = old.duration(video)
    out = []
    start = 0.0
    i = 0
    while start < dur - 0.5:
        length = min(CHUNK_S, dur - start)
        dst = video.replace("session.mp4", f"review_chunk{i}.mp4")
        if not os.path.exists(dst):
            kbps = int(min(2600, (MAX_MB * 8 * 1024) / max(length, 1) - 140))
            old.run(["ffmpeg", "-y", "-v", "error", "-ss", f"{start:.3f}", "-t", f"{length:.3f}", "-i", video, "-c:v", "libx264",
                     "-preset", "medium", "-b:v", f"{kbps}k", "-maxrate", f"{kbps}k", "-bufsize", f"{kbps * 2}k",
                     "-c:a", "aac", "-b:a", "128k", dst])
        out.append((start, start + length, dst))
        if start + length >= dur - 0.01:
            break
        start += CHUNK_S - OVERLAP_S
        i += 1
    return out


def pick(parts, d, limit):
    """Long sessions: the first part, the last one and those where the player wrote most; the master is watched whole."""
    if len(parts) <= limit:
        return parts
    notes = [stand_time(n["time"]) for n in read_jsonl(os.path.join(d, "notes.jsonl"))]
    score = [sum(a <= t < b for t in notes) for a, b, _ in parts]
    best = {0, len(parts) - 1} | set(sorted(range(len(parts)), key=lambda i: -score[i])[:limit - 2])
    for i in range(len(parts)):
        if len(best) >= limit:
            break
        best.add(i)
    return [parts[i] for i in sorted(best)]


def stand_time(t):
    return float(str(t).split()[0].replace(",", "."))


def review_session(rnd_dir, persona, only=None, stage="", limit=6):
    d = os.path.join(rnd_dir, persona)
    video = os.path.join(d, "session.mp4")
    if not os.path.exists(video):
        print("no video", persona)
        return
    _, ptxt = player_material(d)
    out = os.path.join(rnd_dir, "reviews")
    os.makedirs(out, exist_ok=True)
    for mk, model in MODELS.items():
        if only and mk != only:
            continue
        path = os.path.join(out, f"{persona}_{mk}.json")
        if os.path.exists(path):
            print("exists", path)
            continue
        base = PROMPT.format(persona=persona, criteria=", ".join(CRITERIA), stage=stage, extra=MASTER if persona == "master" else "")
        results = []
        for i, (a0, b0, clip) in enumerate(pick(chunks(video), d, 14 if persona == "master" else limit)):
            content = [{"type": "text", "text": base},
                       {"type": "text", "text": ptxt},
                       {"type": "text", "text": f"This video is the part of the session from {a0:.1f} s to {b0:.1f} s of game time "
                                                f"(video time 0 = game time {a0:.1f} s). Only judge complaints in this range."},
                       old.video_part(clip)]
            print("asking", model, persona, f"chunk {i}", flush=True)
            results.append(ask(model, content, path.replace(".json", f".chunk{i}.raw.txt")))
        results = [r for r in results if r]
        if not results:
            continue
        merged = merge(results)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(merged, f, ensure_ascii=False, indent=1)
        print("  ", persona, mk, {k: v.get("score") for k, v in merged["scores"].items()}, flush=True)


def ask(model, content, raw_path):
    for _ in range(2):
        raw = old.call(model, content, json_mode=True)
        with open(raw_path, "w", encoding="utf-8") as f:
            f.write(raw)
        try:
            return old.parse_json(raw)
        except Exception as e:
            print("  JSON parse failed:", e)
    return None


def merge(results):
    """Chunks of one session: scores averaged, lists joined."""
    scores = {}
    for k in CRITERIA:
        vals = [(r.get("scores", {}).get(k) or {}).get("score") for r in results]
        vals = [v for v in vals if isinstance(v, (int, float))]
        why = " | ".join((r.get("scores", {}).get(k) or {}).get("why") or "" for r in results)
        scores[k] = {"score": round(sum(vals) / len(vals), 1) if vals else None, "why": why}
    m = {"scores": scores}
    for key in ("complaints", "missed", "best_moments", "rule_concerns"):
        m[key] = [x for r in results for x in (r.get(key) or [])]
    return m


def summary(rnd_dir):
    rows = {}
    for f in sorted(glob.glob(os.path.join(rnd_dir, "reviews", "*_*.json"))):
        name = os.path.basename(f)[:-5]
        if ".chunk" in name or name.endswith(".raw"):
            continue
        with open(f, encoding="utf-8") as fh:
            d = json.load(fh)
        rows[name] = {k: d["scores"].get(k, {}).get("score") for k in CRITERIA}
    print("| reviewer | " + " | ".join(CRITERIA) + " |")
    print("|---|" + "---|" * len(CRITERIA))
    for n, r in rows.items():
        print(f"| {n} | " + " | ".join(str(r[k]) for k in CRITERIA) + " |")
    means = {}
    for mk in MODELS:
        per = []
        for n, r in rows.items():                      # every video weighs the same, however long
            v = [x for x in r.values() if isinstance(x, (int, float))]
            if n.endswith("_" + mk) and v:
                per.append(sum(v) / len(v))
        means[mk] = round(sum(per) / len(per), 2) if per else None
    print("mean of all videos:", means)
    m = rows.get("master_gemini", {})
    print("master: responsiveness", m.get("responsiveness"), "control_joy", m.get("control_joy"))
    for k in CRITERIA:
        v = [r[k] for r in rows.values() if isinstance(r[k], (int, float))]
        print(f"  {k}: {sum(v) / len(v):.1f}" if v else f"  {k}: -")
    with open(os.path.join(rnd_dir, "reviews", "summary.json"), "w", encoding="utf-8") as f:
        json.dump({"rows": rows, "means": means}, f, indent=1)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--round", required=True)
    ap.add_argument("--only", choices=list(MODELS))
    ap.add_argument("--personas", default="")
    ap.add_argument("--stage", default="")
    ap.add_argument("--limit", type=int, default=6)
    ap.add_argument("--summary", action="store_true")
    ap.add_argument("--feel", action="store_true", help="score the basics of feel: three reviews a video, the median counts")
    ap.add_argument("--root", default="game")
    a = ap.parse_args()
    rd = os.path.join(stand.ROOT, "Recordings", a.root, *a.round.split("/"))
    if a.feel:
        os.makedirs(os.path.join(rd, "reviews"), exist_ok=True)
        if not a.summary:
            for p in [p for p in a.personas.split(",") if p] or sorted(x for x in os.listdir(rd) if os.path.exists(os.path.join(rd, x, "video_only.mp4"))):
                feel_session(rd, p, max(a.limit, 20))
        feel_summary(rd)
    elif a.summary:
        summary(rd)
    else:
        ps = [p for p in a.personas.split(",") if p] or sorted(x for x in os.listdir(rd) if os.path.isdir(os.path.join(rd, x, "frames")))
        from concurrent.futures import ThreadPoolExecutor
        with ThreadPoolExecutor(4) as ex:
            list(ex.map(lambda p: review_session(rd, p, a.only, a.stage, a.limit), ps))
        summary(rd)
