"""Replays a recorded session from its seed and input log with the current build (no video) and writes the event
log, with positions at every swing, miss and hit on Tim, into <session>/replay/. Used to check complaints.

  python Tools/playtest/replay.py Recordings/playtest/round-1/master [--legacy]

--legacy: input logs written before the 64-bit button mask, where RT/LT shared bits 1/0 with d-pad down/up.
The trigger state is rebuilt from the session's own plans (turns.jsonl), applying the game's plan-replacement rule."""
import argparse
import json
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

UP, DOWN, LT, RT = 0, 1, 32, 33


def planned_triggers(d):
    """Per-frame down state of LT and RT from the plans, with the game's rule: a new plan drops the old plan's
    pending events from its effective frame on, except releases of buttons that are down or pressed before it."""
    pending = []
    state = {"LT": False, "RT": False}
    timeline = {}
    frame = 1
    with open(os.path.join(d, "turns.jsonl"), encoding="utf-8") as f:
        turns = [json.loads(x) for x in f if x.strip()]
    last_end = turns[-1]["frame"] + 1 if turns else 1
    events_by_turn = []
    start = 1
    for t in turns:
        events_by_turn.append((start, t["step"]))
        start = t["frame"] + 1
    for k, (start, step) in enumerate(events_by_turn):
        eff = start + step["effective"]
        # apply pending events before this turn starts
        pending = [e for e in pending if not (e["f"] >= eff and not (e["kind"] == "up" and (
            state.get(e.get("btn"), False) or any(p["kind"] == "down" and p.get("btn") == e.get("btn") and p["f"] < eff for p in pending))))]
        for e in step["events"]:
            pending.append(dict(e, f=e["f"] + start))
        pending.sort(key=lambda e: e["f"])
        end = start + step["frames"]
        for f in range(start, end):
            for e in [e for e in pending if e["f"] <= f]:
                if e.get("btn") in state:
                    state[e["btn"]] = e["kind"] == "down"
                pending.remove(e)
            timeline[f] = dict(state)
    return timeline, last_end


def fix_legacy(d, out):
    tl, _ = planned_triggers(d)
    lines = open(os.path.join(d, "input.tsv"), encoding="utf-8").read().splitlines()
    res = [lines[0]]
    for ln in lines[1:]:
        p = ln.split("\t")
        f, m = int(p[0]), int(p[3])
        s = tl.get(f, {"LT": False, "RT": False})
        b0, b1 = m & 1, (m >> 1) & 1
        m &= ~3
        if b1:
            m |= (1 << RT) if s["RT"] else (1 << DOWN)
        if b0:
            m |= (1 << LT) if s["LT"] else (1 << UP)
        res.append("\t".join(p[:3] + [str(m)]))
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(res) + "\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("session")
    ap.add_argument("--legacy", action="store_true")
    a = ap.parse_args()
    d = os.path.abspath(a.session)
    out = os.path.join(d, "replay")
    os.makedirs(out, exist_ok=True)
    src = os.path.join(out, "input.tsv")
    if a.legacy:
        fix_legacy(d, src)
    else:
        with open(os.path.join(d, "input.tsv"), encoding="utf-8") as f, open(src, "w", encoding="utf-8") as g:
            g.write(f.read())
    with open(os.path.join(d, "end_frame.txt")) as f, open(os.path.join(out, "end_frame.txt"), "w") as g:
        g.write(f.read())
    with open(os.path.join(stand.REC, "sessions.json"), encoding="utf-8") as f:
        seed = next(s["seed"] for s in json.load(f).values() if os.path.abspath(s["dir"]) == d)
    subprocess.run([stand.round_exe(d), "-batchmode", "-playtest", "-playtestReplay", src, "-playtestOut", out, "-playtestSeed", str(seed),
                    "-playtestNoVideo", "-logFile", os.path.join(out, "player.log")], timeout=900,
                   creationflags=subprocess.CREATE_NO_WINDOW)
    a_ev = [ln.split("\t") for ln in open(os.path.join(d, "events.tsv"), encoding="utf-8").read().splitlines()[1:]]
    b_ev = [ln.split("\t") for ln in open(os.path.join(out, "events.tsv"), encoding="utf-8").read().splitlines()[1:] if "\tpos\t" not in ln]
    same = [x[:1] + x[2:] for x in a_ev] == [x[:1] + x[2:] for x in b_ev]
    diff = next((f"{x} != {y}" for x, y in zip(a_ev, b_ev) if x[:1] + x[2:] != y[:1] + y[2:]), "")
    print(f"replay {'matches' if same else 'DIFFERS'}: {len(a_ev)} vs {len(b_ev)} events {diff}")


if __name__ == "__main__":
    main()
