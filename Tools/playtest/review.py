"""Video reviewers for an agent playtest round, through the LiteLLM proxy (based on Tools/combat-review/review.py).

  python Tools/playtest/review.py --round slice/round-1 --stage "This build is the vertical slice: …" [--personas novice,master]
  python Tools/playtest/review.py --round slice/round-1 --summary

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
    a = ap.parse_args()
    rd = os.path.join(GAME, *a.round.split("/"))
    if a.summary:
        summary(rd)
    else:
        ps = [p for p in a.personas.split(",") if p] or sorted(x for x in os.listdir(rd) if os.path.isdir(os.path.join(rd, x, "frames")))
        from concurrent.futures import ThreadPoolExecutor
        with ThreadPoolExecutor(4) as ex:
            list(ex.map(lambda p: review_session(rd, p, a.only, a.stage, a.limit), ps))
        summary(rd)
