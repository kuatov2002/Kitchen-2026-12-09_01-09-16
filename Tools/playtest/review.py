"""Video reviewers for an agent playtest round, through the LiteLLM proxy (based on Tools/combat-review/review.py).

  python Tools/playtest/review.py --round round-1 [--only gemini|gpt] [--personas novice,master]
  python Tools/playtest/review.py --round round-1 --summary

Gemini 4 Carbon watches the session video with sound, cut into pieces of at most two minutes (and ~15 MB) with an
overlap. GPT-6.2 Astra takes no video or sound: it gets contact sheets of frames every 0.2 s for +-2 s around each
player note, frames once a second over the whole session, and the session's sounds in words; sound is judged by
Gemini only. Both get the player's notes and report. Each says how the combat feels (the criteria of the earlier
review), whether each player complaint shows in the recording and whether it agrees, and what the player missed.
Reads LITELLM_BASE_URL and LITELLM_API_KEY; the key is never printed or written."""
import argparse
import glob
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "combat-review"))
import stand  # noqa: E402
import review as old  # noqa: E402  (call, parse_json, video_part, image_part, run, duration)

MODELS = {"gemini": "gemini-4-carbon", "gpt": "gpt-6.2-astra"}
CRITERIA = old.CRITERIA
CHUNK_S, OVERLAP_S, MAX_MB = 120.0, 10.0, 14.0

PROMPT = """You review a recorded play session of a 2D side-view action roguelite combat prototype: a deadpan cook,
Tim, fights dungeon fauna with a frying pan in one locked room (four waves of slimes, a spore toad, moles). The player
is an AI agent playing like a specific kind of human ({persona}); its notes and final report are below. The game
paused while the player thought, so the recording plays in real game time without pauses. Part of the art is
placeholder flat shapes and all sounds are synthesized placeholders: judge timing, motion, feedback, readability
and fairness, not drawing quality.

Fixed design rules. Do not propose breaking them; if you think one hurts the feel, say so under rule_concerns.
- No parry. A dodge roll gives 0.35 s of invulnerability.
- Enemy windups last at least 0.5 s.
- Danger is shown only by flat magenta shapes (outline of the attacking part, a stripe along the platform edge, a
  vertical column) plus a warning sound.
- No damage numbers, button prompts or text tutorials; the HUD is only a soup ladle (health) and snack baskets.
- No vignette, depth of field, chromatic aberration or colour grading.
- Screen shake and flashes can be turned off.

Your three tasks:
1. Score the feel of the combat you see (and hear, if you get sound) from 1 to 10 on each criterion: {criteria}.
   10 is as satisfying as the best moments of Dead Cells or Hades, 7 a solid indie game, 5 works but feels flat.
   Do not inflate: every score below 9 needs a concrete fix.{sound_rule}
2. For every player complaint (each note and each "disliked" item of the report that falls in your material): is it
   visible in the recording, do you agree, and why. Some complaints are the player's own mistake (misread the
   picture, pressed late): say so.
3. Find what the player did not notice: bugs, unfair or unreadable moments, flat feedback, things that look broken.

Return JSON only:
{{"scores": {{"<criterion>": {{"score": 0, "why": ""}}}},
 "complaints": [{{"t": "", "complaint": "", "visible": "yes|no|unclear", "agree": "yes|no|partly", "kind": "bug|feel|readability|difficulty|design|player_error", "why": ""}}],
 "missed": [{{"severity": "blocker|must|should|could", "t": "", "observation": "", "fix": ""}}],
 "best_moments": [{{"t": "", "what": ""}}],
 "rule_concerns": [""]}}"""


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


def grab(video, times, size=(320, 180)):
    """Frames at the given seconds (one ffmpeg pass per frame)."""
    from PIL import Image
    import io
    ims = []
    for t in times:
        r = subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{max(0.0, t):.3f}", "-i", video, "-frames:v", "1",
                            "-vf", f"scale={size[0]}:{size[1]}", "-f", "image2pipe", "-vcodec", "png", "-"], capture_output=True)
        ims.append(Image.open(io.BytesIO(r.stdout)).convert("RGB") if r.stdout else Image.new("RGB", size))
    return ims


def sheet(ims, times, cols, path):
    from PIL import Image, ImageDraw
    w, h = ims[0].size
    rows = (len(ims) + cols - 1) // cols
    s = Image.new("RGB", (w * cols, rows * (h + 18)), (20, 14, 22))
    d = ImageDraw.Draw(s)
    for i, (im, t) in enumerate(zip(ims, times)):
        x, y = (i % cols) * w, (i // cols) * (h + 18)
        s.paste(im, (x, y + 18))
        d.text((x + 4, y + 3), f"t={t:.2f}s", fill=(255, 240, 200))
    s.save(path)
    return path


def gpt_material(d, video, notes):
    """Contact sheets: +-2 s at 0.2 s around each note, then the whole session at 1 fps; and sounds in words."""
    os.makedirs(os.path.join(d, "review_sheets"), exist_ok=True)
    parts = []
    dur = old.duration(video)
    for k, n in enumerate(notes[:24]):
        t0 = n["frame"] / stand.FPS
        ts = [round(t0 + i * 0.2, 2) for i in range(-10, 11) if 0 <= t0 + i * 0.2 <= dur]
        p = sheet(grab(video, ts), ts, 7, os.path.join(d, "review_sheets", f"note{k:02d}.png"))
        parts.append((f"Frames every 0.2 s around the note at {n['time']}: {n['text']}", p))
    ts = [float(t) for t in range(0, int(dur) + 1)]
    for k in range(0, len(ts), 30):
        part = ts[k:k + 30]
        p = sheet(grab(video, part, (288, 162)), part, 6, os.path.join(d, "review_sheets", f"secs{k:04d}.png"))
        parts.append((f"The whole session, one frame per second ({part[0]:.0f}-{part[-1]:.0f} s)", p))
    with open(os.path.join(d, "sounds.tsv"), encoding="utf-8") as f:
        lines = f.read().splitlines()[1:]
    sounds = "\n".join(stand.describe_sounds(lines))
    return parts, sounds


def review_session(rnd_dir, persona, only=None):
    d = os.path.join(rnd_dir, persona)
    video = os.path.join(d, "session.mp4")
    if not os.path.exists(video):
        print("no video", persona)
        return
    notes, ptxt = player_material(d)
    out = os.path.join(rnd_dir, "reviews")
    os.makedirs(out, exist_ok=True)
    for mk, model in MODELS.items():
        if only and mk != only:
            continue
        path = os.path.join(out, f"{persona}_{mk}.json")
        if os.path.exists(path):
            print("exists", path)
            continue
        base = PROMPT.format(persona=persona, criteria=", ".join(CRITERIA),
                             sound_rule="" if mk == "gemini" else " You get no sound: give sound the score null.")
        results = []
        if mk == "gemini":
            for i, (a, b, clip) in enumerate(chunks(video)):
                content = [{"type": "text", "text": base},
                           {"type": "text", "text": ptxt},
                           {"type": "text", "text": f"This video is the part of the session from {a:.1f} s to {b:.1f} s of game time "
                                                    f"(video time 0 = game time {a:.1f} s). Only judge complaints in this range."},
                           old.video_part(clip)]
                print("asking", model, persona, f"chunk {i}", flush=True)
                results.append(ask(model, content, path.replace(".json", f".chunk{i}.raw.txt")))
        else:
            parts, sounds = gpt_material(d, video, notes)
            content = [{"type": "text", "text": base}, {"type": "text", "text": ptxt},
                       {"type": "text", "text": "Sounds of the session in words (game time: what, loudness, side):\n" + sounds}]
            for cap, p in parts:
                content.append({"type": "text", "text": cap})
                content.append(old.image_part(p))
            print("asking", model, persona, flush=True)
            results.append(ask(model, content, path.replace(".json", ".raw.txt")))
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
        vals = [r.get("scores", {}).get(k, {}).get("score") for r in results]
        vals = [v for v in vals if isinstance(v, (int, float))]
        why = " | ".join(r.get("scores", {}).get(k, {}).get("why", "") for r in results)
        scores[k] = {"score": round(sum(vals) / len(vals), 1) if vals else None, "why": why}
    m = {"scores": scores}
    for key in ("complaints", "missed", "best_moments", "rule_concerns"):
        m[key] = [x for r in results for x in r.get(key, [])]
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
        vals = [v for n, r in rows.items() if n.endswith("_" + mk) for k, v in r.items() if isinstance(v, (int, float))]
        means[mk] = round(sum(vals) / len(vals), 2) if vals else None
    print("mean per model:", means)
    with open(os.path.join(rnd_dir, "reviews", "summary.json"), "w", encoding="utf-8") as f:
        json.dump({"rows": rows, "means": means}, f, indent=1)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--round", required=True)
    ap.add_argument("--only", choices=list(MODELS))
    ap.add_argument("--personas", default="")
    ap.add_argument("--summary", action="store_true")
    a = ap.parse_args()
    rd = os.path.join(stand.REC, a.round)
    if a.summary:
        summary(rd)
    else:
        ps = [p for p in a.personas.split(",") if p] or sorted(x for x in os.listdir(rd) if os.path.isdir(os.path.join(rd, x, "frames")))
        for p in ps:
            review_session(rd, p, a.only)
        summary(rd)
