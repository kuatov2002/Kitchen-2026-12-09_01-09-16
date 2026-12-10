"""Game copies and sessions for a playtest round. The players are Claude Code subagents
(.claude/agents/playtest-<persona>.md: only the `playtest` MCP tools, no CLAUDE.md), started by the organiser's
Claude Code session with the prompt "Твоя игровая сессия: <round>-<persona>. Начинай."

  python Tools/playtest/launch.py start --round round-2 --seed 201     # copies + sessions, then returns
  python Tools/playtest/launch.py close --round round-2                # finishes what is left, muxes the videos

`start` copies the build into the round's folder first, so the round's sessions stay replayable after rebuilds."""
import argparse
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

# reaction (ms), shortest turn (ms)
PERSONAS = {
    "novice": (350, 250),
    "master": (170, 100),
    "cautious": (250, 150),
    "masher": (220, 150),
    "breaker": (250, 100),
    "assist": (350, 250),
}


def start_session(round_name, persona, port, seed, max_turns, max_waves):
    sid = f"{round_name}-{persona}"
    d = os.path.join(stand.REC, round_name, persona)
    if os.path.exists(d):
        shutil.rmtree(d)
    os.makedirs(d)
    proc = stand.launch_copy(d, port, seed, exe=stand.round_exe(d))
    reaction, min_turn = PERSONAS[persona]
    reg = stand.registry()
    reg[sid] = {"dir": d, "port": port, "seed": seed, "persona": persona, "reaction_ms": reaction,
                "min_turn_ms": min_turn, "max_turns": max_turns, "max_waves": max_waves, "pid": proc.pid}
    stand.save_registry(reg)
    stand.send(port, {"cmd": "look"}, timeout=120)   # waits until the copy listens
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
    ap.add_argument("--personas", default=",".join(PERSONAS))
    ap.add_argument("--max-turns", type=int, default=300)
    ap.add_argument("--max-waves", type=int, default=99)
    ap.add_argument("--base-port", type=int, default=9201)
    ap.add_argument("--seed", type=int, default=100)
    a = ap.parse_args()
    personas = [p.strip() for p in a.personas.split(",") if p.strip()]
    free = shutil.disk_usage(stand.REC).free / 2**30
    if a.cmd == "start" and free < 3:
        raise SystemExit(f"на диске {free:.1f} ГБ, раунду нужно 3: при полном диске игры встают посреди хода")
    if a.cmd == "close":
        for p in personas:
            st = close_session(f"{a.round}-{p}")
            print(f"{a.round}-{p}: turns {st.get('turns')}, {st.get('over') or 'not over'}", flush=True)
        return
    bd = os.path.join(stand.REC, a.round, "build")
    if not os.path.exists(bd):
        shutil.copytree(os.path.dirname(stand.EXE), bd, ignore=shutil.ignore_patterns("*DoNotShip*"))
    for i, p in enumerate(personas):
        sid = start_session(a.round, p, a.base_port + i, a.seed + i, a.max_turns, a.max_waves)
        print("started", sid, "port", a.base_port + i, flush=True)


if __name__ == "__main__":
    main()
