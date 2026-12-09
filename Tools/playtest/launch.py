"""Starts game copies and agent players for a playtest round, waits for them, closes the copies and muxes the videos.

  python Tools/playtest/launch.py --round round-1 --personas novice,master,cautious,masher,breaker,assist
  python Tools/playtest/launch.py --round trial --personas novice --max-waves 1 --max-turns 120

Each player is a fresh agent process (player.py: Claude through the LiteLLM proxy) with the persona from
.claude/agents/playtest-<persona>.md as its system prompt and only the four stand tools (no files, shell, web or
CLAUDE.md). It knows only its session id."""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import threading
import time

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


def persona_prompt(name):
    p = os.path.join(stand.ROOT, ".claude", "agents", f"playtest-{name}.md")
    with open(p, encoding="utf-8") as f:
        body = f.read()
    meta = {}
    m = re.match(r"^---\n(.*?)\n---\n", body, re.S)
    if m:
        for ln in m.group(1).splitlines():
            if ":" in ln:
                k, v = ln.split(":", 1)
                meta[k.strip()] = v.strip()
        body = body[m.end():]
    return body.strip(), meta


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
    return sid, d, proc


def run_player(sid, d, persona, effort):
    """A fresh player process (Tools/playtest/player.py): Claude with only the four stand tools."""
    t0 = time.time()
    with open(os.path.join(d, "player_stdout.txt"), "w", encoding="utf-8") as out:
        p = subprocess.Popen([sys.executable, os.path.join(os.path.dirname(__file__), "player.py"), "--session", sid,
                              "--persona", persona, "--effort", effort],
                             stdout=out, stderr=subprocess.STDOUT, creationflags=subprocess.CREATE_NO_WINDOW)
        p.wait()
    with open(os.path.join(d, "player_time.txt"), "w") as f:
        f.write(f"{time.time() - t0:.0f}")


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
        time.sleep(2)
        try:
            stand.mux(s["dir"])
        except Exception as e:
            print(sid, "mux failed:", e)


def usage(d):
    p = os.path.join(d, "player_usage.json")
    if not os.path.exists(p):
        return {}
    with open(p) as f:
        return json.load(f)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--round", required=True)
    ap.add_argument("--personas", default=",".join(PERSONAS))
    ap.add_argument("--max-turns", type=int, default=300)
    ap.add_argument("--max-waves", type=int, default=99)
    ap.add_argument("--base-port", type=int, default=9201)
    ap.add_argument("--seed", type=int, default=100)
    ap.add_argument("--effort", default="low")
    ap.add_argument("--no-players", action="store_true", help="only start the copies and sessions")
    a = ap.parse_args()
    personas = [p.strip() for p in a.personas.split(",") if p.strip()]
    sessions = []
    # the round keeps its own copy of the build, so its sessions can be replayed after later rebuilds
    bd = os.path.join(stand.REC, a.round, "build")
    if not os.path.exists(bd):
        shutil.copytree(os.path.dirname(stand.EXE), bd, ignore=shutil.ignore_patterns("*DoNotShip*"))
    for i, p in enumerate(personas):
        sid, d, proc = start_session(a.round, p, a.base_port + i, a.seed + i, a.max_turns, a.max_waves)
        sessions.append((sid, d, p, proc))
        print("started", sid, "port", a.base_port + i, flush=True)
    if a.no_players:
        return
    threads = [threading.Thread(target=run_player, args=(sid, d, p, a.effort)) for sid, d, p, _ in sessions]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    summary = {}
    for sid, d, p, proc in sessions:
        close_session(sid)
        try:
            proc.wait(timeout=120)
        except subprocess.TimeoutExpired:
            proc.kill()
        summary[sid] = usage(d)
        print(sid, json.dumps(summary[sid]), flush=True)
    with open(os.path.join(stand.REC, a.round, "usage.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=1)


if __name__ == "__main__":
    main()
