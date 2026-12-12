"""How many frames pass from a press to the first VISIBLE answer, verb by verb, in the stand's build (the release code).

  python Tools/playtest/measure.py [--out Recordings/feel/measure]

Two copies of the game with one seed get the same commands; in one of them a press is added. The game is deterministic by
frame, so the first frame whose picture differs between the copies is the first one that shows the answer. 0 = the very frame
the press arrived in (what the player calls "the next frame"). A line "same" must read "none": two copies without a press
stay identical, otherwise the measure is noise."""
import argparse
import os
import shutil
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

PORTS = (9194, 9195)
WEAPONS = ["pan", "cleaver", "siphon", "rolling_pin", "pepper_mill", "pizza_peel"]
K = 14          # frames watched after the press


def dev(arg):
    for p in PORTS:
        r = stand.send(p, {"cmd": "dev", "arg": arg})
        if "error" in r:
            raise SystemExit(f"{arg}: {r['error']}")


def step(port, frames, events=(), shots=()):
    return stand.send(port, {"cmd": "step", "frames": frames, "effective": 0, "events": list(events), "shots": list(shots)})


def both(frames, events=()):
    for p in PORTS:
        step(p, frames, events)


def down(b, f=0):
    return {"f": f, "kind": "down", "btn": b}


def up(b, f=0):
    return {"f": f, "kind": "up", "btn": b}


def stick(x, y, f=0):
    return {"f": f, "kind": "stick", "x": x, "y": y}


def first_diff(press, control=()):
    """Plays K frames in both copies (the second with the press) and returns the first frame that differs, or None."""
    a = step(PORTS[0], K, control, range(K - 1))
    b = step(PORTS[1], K, list(control) + list(press), range(K - 1))
    sa = sorted(a["shots"], key=lambda s: s["f"])
    sb = sorted(b["shots"], key=lambda s: s["f"])
    for i, (x, y) in enumerate(zip(sa, sb)):
        if np.any(np.asarray(Image.open(x["path"]).convert("RGB")) != np.asarray(Image.open(y["path"]).convert("RGB"))):
            return i
    return None


def fresh(weapon="pan", zone="284.5 2", setup=()):
    """Both copies to one known state: the ground rebuilt, Tim at the place, hands empty, then the shared setup."""
    release = [stick(0, 0)] + [up(b) for b in ("A", "B", "X", "Y", "LB", "RB", "LT", "RT", "UP", "MENU")]
    both(2, release)
    dev("reset")
    dev("weapon " + weapon)
    dev("tp " + zone)
    both(40)
    for frames, ev in setup:
        both(frames, ev)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(stand.ROOT, "Recordings", "feel", "measure"))
    a = ap.parse_args()
    shutil.rmtree(a.out, ignore_errors=True)
    for i, p in enumerate(PORTS):
        stand.launch_copy(os.path.join(a.out, "ab"[i]), p, 5, extra=("-playtestNoVideo",))
    for p in PORTS:
        stand.send(p, {"cmd": "look"}, timeout=180)
    dev("polygon " + stand.POLYGON)
    both(30)
    running = [(30, [stick(1, 0)])]
    air = [(10, [down("A")])]                       # ten frames into a held jump
    cases = [("same (no press: must be none)", "pan", "284.5 2", (), []),
             ("run: start", "pan", "284.5 2", (), [stick(1, 0)]),
             ("run: stop", "pan", "284.5 2", running, [stick(0, 0)]),
             ("run: turn", "pan", "284.5 2", running, [stick(-1, 0)]),
             ("jump", "pan", "284.5 2", (), [down("A")]),
             ("jump: release cuts the rise", "pan", "284.5 2", air, [up("A")]),
             ("jump: fast fall", "pan", "284.5 2", air, [stick(0, -1)]),
             ("drop through a board", "pan", "195 4", (), [stick(0, -1), down("A")]),
             ("roll (RT)", "pan", "284.5 2", (), [down("RT")]),
             ("roll (B)", "pan", "284.5 2", (), [down("B")]),
             ("roll in the air", "pan", "284.5 2", air, [down("RT")]),
             ("dive attack (down + X in the air)", "pan", "284.5 2", air, [stick(0, -1), down("X")]),
             ("snack (LT), wounded", "pan", "284.5 2", "hp", [down("LT")]),
             ("gadget (LB)", "pan", "284.5 2", "gadget", [down("LB")]),
             ("pause (MENU)", "pan", "284.5 2", (), [down("MENU")])]
    for w in WEAPONS:
        cases += [(f"strike X: {w}", w, "284.5 2", (), [down("X")]),
                  (f"special Y: {w}", w, "284.5 2", (), [down("Y")]),
                  (f"launcher up + X: {w}", w, "284.5 2", (), [stick(0, 1), down("X")])]
    rows = []
    for name, weapon, zone, setup, press in cases:
        if setup == "gadget":
            dev("gadget mousetrap 0")
            setup = ()
        fresh(weapon, zone, () if setup == "hp" else setup)
        if setup == "hp":
            dev("hp 40")
            both(2)
        d = first_diff(press)   # what the setup holds (the stick, A) stays held in both copies
        rows.append((name, d))
        print(f"{name}: {'none' if d is None else d}", flush=True)
    for p in PORTS:
        try:
            stand.send(p, {"cmd": "finish"}, timeout=60, tries=2)
        except (ConnectionError, OSError):
            pass
    with open(os.path.join(a.out, "response.md"), "w", encoding="utf-8") as f:
        f.write("| verb | first frame that shows the answer (0 = the frame the press arrived in) |\n|---|---|\n")
        f.writelines(f"| {n} | {'none' if d is None else d} |\n" for n, d in rows)
    for sub in "ab":
        shutil.rmtree(os.path.join(a.out, sub, "frames"), ignore_errors=True)
    bad = [n for n, d in rows[1:] if d != 0] + ([rows[0][0]] if rows[0][1] is not None else [])
    print("not on the next frame:", bad or "none")


if __name__ == "__main__":
    main()
