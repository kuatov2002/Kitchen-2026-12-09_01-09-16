"""The organiser's own hands on a game copy (checks during development, never a playtest): no reaction time, 17 ms turns.
  python Tools/playtest/drive.py start [--save dir] [--seed 7]
  python Tools/playtest/drive.py play '{"stick":{"x":1,"y":0},"look_in_ms":1000}' ['{...}' ...]   # prints sounds and the picture's path
  python Tools/playtest/drive.py dev rooms 'room 3' 'give 30'     # shortcuts: PlaytestHost.Dev
  python Tools/playtest/drive.py stop"""
import json
import io
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

D = os.path.join(stand.ROOT, "Recordings", "game", "dev")
PORT = 9190
ST = os.path.join(D, "drive.json")


def show(obs):
    shots = sorted(obs.get("shots", []), key=lambda s: s["f"])
    last = shots[-1]["path"] if shots else "-"
    print(f"t={stand.tsec(obs['frame'])} place={obs.get('place')} runs={obs.get('runs')} dead={obs.get('tim_dead')}")
    print("  " + "; ".join(stand.describe_sounds(obs.get("sounds", [])))[:700])
    print("  " + last)


sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8")


def main():
    cmd = sys.argv[1]
    if cmd == "start":
        save = sys.argv[sys.argv.index("--save") + 1] if "--save" in sys.argv else ""
        seed = int(sys.argv[sys.argv.index("--seed") + 1]) if "--seed" in sys.argv else 7
        if os.path.exists(D):
            shutil.rmtree(D, ignore_errors=True)
        extra = ("-playtestSave", os.path.abspath(save)) if save else ()
        stand.launch_copy(D, PORT, seed, extra=extra)
        show(stand.send(PORT, {"cmd": "look"}, timeout=180))
        json.dump([], open(ST, "w"))
    elif cmd == "play":
        held = json.load(open(ST))
        for p in sys.argv[2:]:
            step, held, notes = stand.plan_to_step(json.loads(p), 0, 17, held)
            show(stand.send(PORT, step))
        json.dump(held, open(ST, "w"))
    elif cmd == "dev":
        for a in sys.argv[2:]:
            print(a, "->", stand.send(PORT, {"cmd": "dev", "arg": a}).get("ok"))
    elif cmd == "stop":
        try:
            stand.send(PORT, {"cmd": "finish"}, timeout=120, tries=2)
        except (ConnectionError, OSError) as e:
            print(e)


main()
