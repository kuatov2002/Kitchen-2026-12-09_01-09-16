"""The synergy theorist's arena: one game copy of the stand build, any build against any beasts or boss, a bot fights,
numbers and one strip of frames come back. Used by the `playtest` MCP server (sandbox_* tools) and from the shell:

  python Tools/polish/sandbox.py catalog
  python Tools/polish/sandbox.py exp '{"dishes":["chili_strike"],"enemies":["truffle-slime","spore-toad"],"profile":"reader","seconds":30}'
  python Tools/polish/sandbox.py table '{"enemies":["spore-toad","spore-toad"]}' '[{"dishes":["a"]},{"dishes":["b"]}]'
  python Tools/polish/sandbox.py stop
Experiment fields: weapon, aspect, dishes ["id" or "id:rarity"], utensils [two ids], enemies ["id" or "id@elite"],
boss (crab, basilisk, mammoth, sundew, throne), profile (masher, reader, master, cautious, none), seconds, seed, hp."""
import json
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "playtest"))
sys.path.insert(0, HERE)
import stand  # noqa: E402
import strip  # noqa: E402
from PIL import Image  # noqa: E402

DIR = os.path.join(stand.ROOT, "Recordings", "polish", "sandbox")
PORT = 9180
CHUNK = 120          # frames between checks (2 s of game time)


def _alive():
    try:
        stand.send(PORT, {"cmd": "dev", "arg": "state"}, timeout=5, tries=1)
        return True
    except (ConnectionError, OSError):
        return False


def start(fresh=False):
    if not fresh and _alive():
        return
    stop()
    out = os.path.join(DIR, "copy")
    shutil.rmtree(out, ignore_errors=True)
    stand.launch_copy(out, PORT, 1, extra=("-playtestNoVideo",))
    stand.send(PORT, {"cmd": "look"}, timeout=180)


def stop():
    try:
        stand.send(PORT, {"cmd": "finish"}, timeout=30, tries=1)
    except (ConnectionError, OSError):
        pass


def dev(arg):
    r = stand.send(PORT, {"cmd": "dev", "arg": arg})
    if "error" in r:
        raise RuntimeError(r["error"])
    return r["ok"]


def catalog():
    start()
    dev("exp " + json.dumps({"profile": "none", "seconds": 1}))
    return json.loads(dev("catalog"))


def run(exp, strip_png=None, label="", per_phase=False):
    """One experiment; returns the numbers (dict) and the strip's path (or None)."""
    start()
    exp = dict(exp)
    exp.setdefault("seconds", 30)
    got = dev("exp " + json.dumps(exp))
    if not got.startswith("ok"):
        raise RuntimeError(got)
    shots, frames, f0 = {}, 0, None
    limit = int(exp["seconds"] * 60) + CHUNK
    while frames < limit:
        obs = stand.send(PORT, {"cmd": "step", "frames": CHUNK, "effective": 0, "events": [],
                                "shots": [0, 60] if strip_png else []})
        if f0 is None:
            f0 = obs["frame"] + 1 - CHUNK
        frames += CHUNK
        for s in obs.get("shots", []):
            if strip_png:
                img = Image.open(s["path"]); img.thumbnail((480, 270)); shots[s["f"]] = img.copy(); img.close()
            try:
                os.remove(s["path"])      # frames are not kept: only the strip is
            except OSError:
                pass
        if dev("exp-done") == "yes":
            break
    res = json.loads(dev("exp-result"))
    path = None
    if strip_png and shots:
        fs = sorted(shots)
        cuts = [0.0] + list(res.get("boss_phases_at", [])) + [1e9]
        if per_phase and len(cuts) > 2:
            # a boss: one strip a phase, the frames of that phase only
            paths = []
            for k in range(len(cuts) - 1):
                part = [f for f in fs if cuts[k] <= (f - f0) / 60 < cuts[k + 1]]
                if len(part) > 10:
                    part = [part[round(i * (len(part) - 1) / 9)] for i in range(10)]
                if part:
                    paths.append(strip.grid([(f"t={(f - f0) / 60:.1f}s", shots[f]) for f in part], strip_png.replace(".png", f"_phase{k + 1}.png"), f"{label} phase {k + 1}"))
            return res, paths
        if len(fs) > 10:
            fs = [fs[round(i * (len(fs) - 1) / 9)] for i in range(10)]
        path = strip.grid([(f"t={(f - f0) / 60:.1f}s", shots[f]) for f in fs], strip_png, label)
    return res, path


def table(base, rows, strips=False):
    out = []
    for i, r in enumerate(rows):
        exp = dict(base); exp.update(r)
        png = os.path.join(DIR, "strips", f"{int(time.time())}_{i}.png") if strips else None
        res, path = run(exp, png, json.dumps(r, ensure_ascii=False))
        out.append({"row": r, "result": res, "strip": path})
    return out


if __name__ == "__main__":
    cmd = sys.argv[1]
    if cmd == "catalog":
        print(json.dumps(catalog(), ensure_ascii=False, indent=1))
    elif cmd == "exp":
        res, path = run(json.loads(sys.argv[2]), os.path.join(DIR, "strips", f"{int(time.time())}.png"), per_phase="--phases" in sys.argv)
        print(json.dumps(res, ensure_ascii=False, indent=1)); print(path)
    elif cmd == "table":
        print(json.dumps(table(json.loads(sys.argv[2]), json.loads(sys.argv[3])), ensure_ascii=False, indent=1))
    elif cmd == "stop":
        stop()
