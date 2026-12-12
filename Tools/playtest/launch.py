"""Game copies and sessions for a playtest round. The players are Claude Code subagents
(.claude/agents/playtest-<persona>.md: only the `playtest` MCP tools, no CLAUDE.md), started by the organiser's
Claude Code session with the player's task and the session id.

  python Tools/playtest/launch.py start --round slice/round-1 --plan Recordings/game/slice/round-1.json
  python Tools/playtest/launch.py close --round slice/round-1        # finishes what is left, muxes the videos

  python Tools/playtest/launch.py start --root feel --round round-1      # a feel round: Recordings/feel/round-1, ids "feel-round-1-<name>"

The plan: {"novice": {"turns": 900, "save": ""}, "career": {"turns": 1200, "save": "Recordings/game/saves/after-3-runs"}, …}.
`save` is a folder with an ordinary save of the game (a slice); empty means a new game. The session id is
"<round with a dash>-<persona>". A feel round adds per player: "persona" (when the key is not a persona's name: one persona
may have two sessions), "polygon": true (starts on the testing ground, Tools/playtest/polygon.txt, with the `bench` tool),
"dense": true (the observation is a strip of every second frame of the turn), "bench": "weapon" (real fights where the
player may change the weapon in hand), "weapon" (what the save holds: told to the video reviewer). `start` copies the build into the round's folder first, `close` of the whole round removes that copy."""
import argparse
import json
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

GAME = os.path.join(stand.ROOT, "Recordings", "game")
# reaction (ms), shortest turn (ms)
PERSONAS = {
    "novice": (350, 250), "master": (170, 100), "cautious": (250, 150), "masher": (220, 150), "breaker": (250, 100),
    "career": (250, 150), "explorer": (300, 200), "host": (350, 250), "theorist": (250, 150), "feel": (150, 100),
}
ROOT_NAME = "game"


def sid_of(round_name, persona):
    return ("" if ROOT_NAME == "game" else ROOT_NAME + "-") + round_name.replace("/", "-") + "-" + persona


def start_session(round_name, key, port, seed, o):
    turns, save, persona = o.get("turns", 600), o.get("save", ""), o.get("persona", key)
    sid = sid_of(round_name, key)
    d = os.path.join(GAME, *round_name.split("/"), key)
    if os.path.exists(d):
        shutil.rmtree(d)
    os.makedirs(d)
    extra = ("-playtestSave", os.path.abspath(os.path.join(stand.ROOT, save))) if save else ()
    proc = stand.launch_copy(d, port, seed, extra=extra, exe=stand.round_exe(d))
    reaction, min_turn = PERSONAS[persona]
    reg = stand.registry()
    reg[sid] = {"dir": d, "port": port, "seed": seed, "persona": persona, "reaction_ms": reaction,
                "min_turn_ms": min_turn, "max_turns": turns, "save": save, "pid": proc.pid,
                "dense": bool(o.get("dense", o.get("polygon"))), "bench": o.get("bench", bool(o.get("polygon")))}
    stand.save_registry(reg)
    stand.send(port, {"cmd": "look"}, timeout=180)   # waits until the copy listens
    if o.get("polygon"):
        r = stand.send(port, {"cmd": "dev", "arg": " ".join(["polygon", stand.POLYGON, o.get("weapon", "pan")])})
        if "error" in r:
            raise SystemExit(f"{sid}: полигон не собран: {r['error']}")
        stand.send(port, {"cmd": "step", "frames": 30, "effective": 30, "events": [], "shots": []})
    return sid


def close_session(sid):
    s = stand.session(sid)
    st = stand.load_state(s)
    if not st.get("finished"):
        try:
            stand.send(s["port"], {"cmd": "finish"}, timeout=300)
        except (ConnectionError, OSError):
            pass
        st["finished"] = True
        stand.save_state(s, st)
    if not os.path.exists(os.path.join(s["dir"], "session.mp4")):
        try:
            stand.mux(s["dir"])
        except Exception as e:
            print(sid, "mux failed:", e)
    return st


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["start", "close"])
    ap.add_argument("--round", required=True)
    ap.add_argument("--plan")
    ap.add_argument("--only", default="")
    ap.add_argument("--base-port", type=int, default=9201)
    ap.add_argument("--seed", type=int, default=100)
    ap.add_argument("--root", default="game", help="folder in Recordings the round lives in (game, feel)")
    a = ap.parse_args()
    global GAME, ROOT_NAME
    ROOT_NAME = a.root
    GAME = os.path.join(stand.ROOT, "Recordings", a.root)
    rd = os.path.join(GAME, *a.round.split("/"))
    plan_path = a.plan or os.path.join(rd, "plan.json")
    with open(plan_path, encoding="utf-8") as f:
        plan = json.load(f)
    only = [p for p in a.only.split(",") if p]
    if a.cmd == "close":
        for p in plan:
            if only and p not in only:
                continue
            st = close_session(sid_of(a.round, p))
            print(f"{sid_of(a.round, p)}: turns {st.get('turns')}, {st.get('over') or 'not over'}", flush=True)
        if not only:      # four gigabytes a round filled the disk; the commit says what was built
            shutil.rmtree(os.path.join(rd, "build"), ignore_errors=True)
        return
    free = shutil.disk_usage(stand.ROOT).free / 2**30
    if free < 8:
        raise SystemExit(f"на диске {free:.1f} ГБ, раунду нужно 8: при полном диске игры встают посреди хода")
    os.makedirs(rd, exist_ok=True)
    if os.path.abspath(plan_path) != os.path.abspath(os.path.join(rd, "plan.json")):
        shutil.copy(plan_path, os.path.join(rd, "plan.json"))
    bd = os.path.join(rd, "build")
    if not os.path.exists(bd):
        # hard links: the round keeps the build it was played with (a rebuild replaces the files, the links keep the old ones)
        # without another 4-5 GB on the disk
        shutil.copytree(os.path.dirname(stand.EXE), bd, ignore=shutil.ignore_patterns("*DoNotShip*"), copy_function=os.link)
    for i, (p, o) in enumerate(plan.items()):
        if only and p not in only:
            continue
        sid = start_session(a.round, p, a.base_port + i, a.seed + i, o)
        print("started", sid, "port", a.base_port + i, flush=True)


if __name__ == "__main__":
    main()
