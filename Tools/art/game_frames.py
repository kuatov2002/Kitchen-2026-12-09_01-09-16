"""The critic looks at real game frames: python Tools/art/game_frames.py out.json frame.png [frame.png ...]
Gemini 4 Carbon gets the approved game frames and the style rules and says whether the still art holds in the game."""
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "Tools", "combat-review"))
import review as old  # noqa: E402

REF = os.path.join(ROOT, "wiki", "_attachments", "refs")
PROMPT = """You are the art critic of "Dungeon Kitchen", a hand-drawn 2D side-view action roguelite. First come approved reference frames,
then frames from the running game. Judge ONLY the still art (stone, shelves, props, background, icons, cards, screens); the characters'
and effects' drawings are temporary stand-ins.
Rules: bold ink outline in a dark shade of the object's own colour on the play layer; background objects darker, about 40% less saturated, without
outlines; nothing in front of the play layer; strict side view, the top plane of the floor is never seen; no vignette, light rays, depth of field;
#F81BBA magenta and near pinks only on danger marks. The HUD ladle has its bowl on the right by design; a cream outline marks an object that can be used; dimming behind cards is allowed. Tim must read at once; he is about 1/8 of the screen height (1/6 in the tavern).
For every game frame: does it pass? Check: style and palette against the references; do characters and danger marks read in greyscale; any magenta in
the art; seams; scale against Tim; clutter. Return JSON only:
{"frames": [{"n": 1, "pass": true, "score": 0, "problems": [{"what": "", "where": "", "severity": "must|should|could", "fix": ""}]}], "overall": ""}"""


def main():
    out, frames = sys.argv[1], sys.argv[2:]
    c = [{"type": "text", "text": PROMPT}, {"type": "text", "text": "Approved references:"}]
    for r in ("gameplay_cellar__approved.png", "gameplay_campfire__approved.png", "gameplay_tavern-hub__approved.png", "gameplay_bakeries__approved.png"):
        c.append(old.image_part(os.path.join(REF, r)))
    for i, f in enumerate(frames):
        c += [{"type": "text", "text": f"Game frame {i + 1}:"}, old.image_part(f)]
    d = old.parse_json(old.call("gemini-4-carbon", c, json_mode=True))
    with open(out, "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, indent=1)
    for fr in d["frames"]:
        print(fr["n"], "pass" if fr["pass"] else "FAIL", fr.get("score"))
        for p in fr["problems"]:
            print("   ", p["severity"], p["what"], "|", p["where"], "|", p["fix"])
    print(d["overall"])


main()
