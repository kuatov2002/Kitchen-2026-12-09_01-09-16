"""Stand tests (need the dev build Builds/Playtest/Kitchen.exe):
determinism, reaction delay, plan replacement, video sync, and that the player sees no hidden state.

  python Tools/playtest/test_stand.py"""
import json
import os
import re
import shutil
import subprocess
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402
import mcp_server  # noqa: E402

OUT = os.path.join(stand.REC, "stand-tests")
results = []


def check(name, ok, info=""):
    results.append((name, ok, info))
    print(("PASS " if ok else "FAIL ") + name + (f" — {info}" if info else ""), flush=True)


def events(d, name="events.tsv"):
    with open(os.path.join(d, name), encoding="utf-8") as f:
        return [ln.rstrip("\n").split("\t") for ln in f.readlines()[1:]]


def enter(port):
    """From the title through the story pictures into the first room."""
    stand.send(port, stand.plan_to_step({"press": [{"button": "A", "at_ms": t} for t in range(0, 4600, 500)], "look_in_ms": 5000}, 0, 17, [])[0])
    return stand.send(port, stand.plan_to_step({"look_in_ms": 1500}, 0, 17, [])[0])


def new_copy(name, port, seed, extra=(), play=True):
    d = os.path.join(OUT, name)
    shutil.rmtree(d, ignore_errors=True)
    p = stand.launch_copy(d, port, seed, extra)
    stand.send(port, {"cmd": "look"}, timeout=120)
    if play:
        enter(port)
    return d, p


def step(port, plan, reaction=0, min_turn=17, held=()):
    cmd, held, _ = stand.plan_to_step(plan, reaction, min_turn, list(held))
    return stand.send(port, cmd), held


def test_plan_units():
    cmd, held, _ = stand.plan_to_step({"press": [{"button": "X", "at_ms": 0}], "look_in_ms": 50}, 350, 250, [])
    downs = [e for e in cmd["events"] if e["kind"] == "down"]
    check("plan: a press before the reaction moves to it", downs[0]["f"] == stand.ms2f(350), str(downs))
    check("plan: look_in_ms clamps to the shortest turn", cmd["frames"] == stand.ms2f(250), str(cmd["frames"]))
    cmd, held, _ = stand.plan_to_step({"press": [{"button": "A", "at_ms": 500, "hold_ms": 200}]}, 170, 100, [])
    ups = [e for e in cmd["events"] if e["kind"] == "up"]
    check("plan: hold_ms sets the release", ups[0]["f"] - stand.ms2f(500) == stand.ms2f(200))
    cmd, held, _ = stand.plan_to_step({"hold": ["RT"]}, 170, 100, [])
    check("plan: hold keeps the button", held == ["RT"])
    cmd, _, _ = stand.plan_to_step({"press": [{"button": "B", "at_ms": 0}, {"button": "B", "at_ms": 300}]}, 350, 250, [])
    downs = [e["f"] for e in cmd["events"] if e["kind"] == "down"]
    ups = [e["f"] for e in cmd["events"] if e["kind"] == "up"]
    check("plan: two presses moved onto one moment stay two presses", len(downs) == 2 and downs[1] > ups[0], f"{downs} {ups}")
    cmd, _, _ = stand.plan_to_step({"stick": {"x": -1, "y": 0}, "stick_changes": [{"at_ms": 280, "x": 0, "y": 0}]}, 350, 250, [])
    sticks = [(e["f"], e["x"]) for e in cmd["events"] if e["kind"] == "stick"]
    check("plan: early stick moves keep their order instead of overwriting each other",
          sticks == [(21, -1.0), (22, 0.0)], str(sticks))
    cmd, held, _ = stand.plan_to_step({"press": [{"button": "RT", "at_ms": 0}]}, 170, 100, ["RT"])
    kinds = [(e["kind"], e["f"]) for e in cmd["events"]]
    check("plan: pressing a held button releases it first", kinds[0][0] == "up" and kinds[1][0] == "down" and kinds[1][1] > kinds[0][1], str(kinds))


def scripted_fight(port):
    """A fixed mixed input sequence: walk into the room, swing, roll, jump, pause and unpause."""
    held = []
    plans = [
        {"stick": {"x": 1, "y": 0}, "look_in_ms": 1000},
        {"look_in_ms": 1000},
        {"look_in_ms": 1000},
        {"stick": {"x": 0, "y": 0}, "press": [{"button": "X", "at_ms": 0}, {"button": "X", "at_ms": 200}, {"button": "X", "at_ms": 400}], "look_in_ms": 700},
        {"stick": {"x": 1, "y": 0}, "press": [{"button": "RT", "at_ms": 100}], "look_in_ms": 500},
        {"stick": {"x": -1, "y": 0}, "press": [{"button": "A", "at_ms": 0, "hold_ms": 250}, {"button": "X", "at_ms": 300}], "look_in_ms": 800},
        {"press": [{"button": "MENU", "at_ms": 0}], "look_in_ms": 300},
        {"press": [{"button": "MENU", "at_ms": 0}], "look_in_ms": 300},
        {"stick": {"x": 1, "y": 0}, "press": [{"button": "X", "at_ms": 0}, {"button": "X", "at_ms": 150}], "look_in_ms": 1000},
        {"stick": {"x": 0, "y": 0}, "hold": ["Y"], "look_in_ms": 600},
        {"release": ["Y"], "press": [{"button": "RT", "at_ms": 0}, {"button": "X", "at_ms": 450}], "look_in_ms": 1000},
        {"look_in_ms": 1000},
    ]
    for i in range(12):   # keep fighting the first wave: swings, rolls both ways, jumps
        side = 1 if i % 2 else -1
        plans.append({"stick": {"x": side, "y": 0}, "press": [{"button": "X", "at_ms": 0}, {"button": "X", "at_ms": 180},
                      {"button": "X", "at_ms": 360}, {"button": "RT", "at_ms": 700}], "look_in_ms": 1000})
        plans.append({"stick": {"x": -side, "y": 0}, "press": [{"button": "A", "at_ms": 0, "hold_ms": 120}, {"button": "X", "at_ms": 250}], "look_in_ms": 600})
    for p in plans:
        _, held = step(port, p, reaction=170, min_turn=100, held=held)


def test_determinism():
    d, p = new_copy("det-a", 9301, 77)
    scripted_fight(9301)
    stand.send(9301, {"cmd": "finish"})
    p.wait(120)
    d2 = os.path.join(OUT, "det-b")
    shutil.rmtree(d2, ignore_errors=True)
    os.makedirs(d2)
    args = [stand.EXE, "-batchmode", "-playtest", "-playtestReplay", os.path.join(d, "input.tsv"), "-playtestOut", d2,
            "-playtestSeed", "77", "-playtestNoVideo", "-logFile", os.path.join(d2, "player.log")]
    subprocess.run(args, timeout=300, creationflags=subprocess.CREATE_NO_WINDOW)
    a, b = events(d), events(d2)
    same = [x[:1] + x[2:] for x in a] == [x[:1] + x[2:] for x in b]
    check("determinism: same seed + input log -> same event log", same and len(a) > 50,
          f"{len(a)} vs {len(b)} events; first diff: " + next((f"{x} != {y}" for x, y in zip(a, b) if x != y), "-"))
    with open(os.path.join(d, "input.tsv")) as f1, open(os.path.join(d2, "input_replay.tsv")) as f2:
        check("determinism: the replay applied the same input", f1.read() == f2.read())
    masks = [int(r.split("\t")[3]) for r in open(os.path.join(d, "input.tsv")).read().splitlines()[1:]]
    check("input log: the right trigger is its own bit (33), not d-pad down",
          any(m >> 33 & 1 for m in masks) and not any(m >> 1 & 1 for m in masks), str(sorted(set(masks))[:12]))
    return d


def test_reaction():
    d, p = new_copy("reaction", 9302, 5)
    obs, _ = step(9302, {"stick": {"x": 1, "y": 0}, "look_in_ms": 1000})          # walk a little (no enemies yet)
    start = obs["frame"]
    obs, held = step(9302, {"stick": {"x": 0, "y": 0}, "press": [{"button": "X", "at_ms": 0}], "look_in_ms": 1000}, reaction=350, min_turn=250)
    # plan replacement: a press planned late in a turn is dropped when the next plan takes effect before it
    obs, held = step(9302, {"press": [{"button": "X", "at_ms": 900}], "look_in_ms": 250}, reaction=350, min_turn=250)
    t2 = obs["frame"]
    obs, held = step(9302, {"look_in_ms": 1000}, reaction=350, min_turn=250)
    stand.send(9302, {"cmd": "finish"})
    p.wait(120)
    ev = events(d)
    presses = [int(e[0]) for e in ev if e[2] == "tim" and e[3].startswith("press_attack")]
    check("reaction: the press lands exactly at the reaction time, not earlier",
          len(presses) >= 1 and presses[0] - (start + 1) == stand.ms2f(350), f"turn starts {start + 1}, press at {presses[:3]}")
    check("reaction: a newer plan cancels the older plan's later press",
          len(presses) == 1, f"presses {presses} (the 900 ms press would be at {t2 + 1 - stand.ms2f(250) + stand.ms2f(900)})")


def frame_brightness(video, frames):
    out = []
    for f in frames:
        r = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", video, "-vf", f"select=eq(n\\,{f})", "-vframes", "1",
                            "-f", "rawvideo", "-pix_fmt", "gray", "-"], capture_output=True, check=True)
        out.append(float(np.frombuffer(r.stdout, dtype=np.uint8).mean()))
    return out


def test_sync():
    d, p = new_copy("sync", 9303, 9)
    obs, _ = step(9303, {"look_in_ms": 500})
    obs, _ = step(9303, {"press": [{"button": "MENU", "at_ms": 0}], "look_in_ms": 500}, reaction=170, min_turn=100)
    stand.send(9303, {"cmd": "finish"})
    p.wait(120)
    with open(os.path.join(d, "sounds.tsv"), encoding="utf-8") as f:
        opened = [int(ln.split("\t")[0]) for ln in f if "\tui_open\t" in ln][0]
    br = frame_brightness(os.path.join(d, "video_only.mp4"), range(opened - 3, opened + 4))
    drops = [i for i in range(1, len(br)) if br[i] < br[i - 1] - 5]
    change = opened - 3 + drops[0] if drops else None
    check("sync: the pause opening (logged at frame t) shows in the video at frame t ± 1",
          change is not None and abs(change - opened) <= 1, f"logged {opened}, video changes at {change}, brightness {[round(b) for b in br]}")
    with open(os.path.join(d, "end_frame.txt")) as f:
        n = int(f.read())
    r = subprocess.run(["ffprobe", "-v", "error", "-count_frames", "-select_streams", "v:0", "-show_entries",
                        "stream=nb_read_frames,r_frame_rate,width,height", "-of", "json", os.path.join(d, "video_only.mp4")],
                       capture_output=True, text=True)
    s = json.loads(r.stdout)["streams"][0]
    check("sync: one video frame per game frame, 60 fps, 1280x720",
          int(s["nb_read_frames"]) == n and s["r_frame_rate"] == "60/1" and s["width"] == 1280, json.dumps(s))


def test_slice():
    """A session may start from an ordinary save; the copy works on its own files and leaves the slice alone."""
    src = os.path.join(stand.ROOT, "Recordings", "game", "saves", "tavern-after-4")
    before = {f: open(os.path.join(src, f), encoding="utf-8").read() for f in os.listdir(src)}
    d, p = new_copy("slice", 9305, 3, ("-playtestSave", src), play=False)
    stand.send(9305, stand.plan_to_step({"press": [{"button": "A", "at_ms": 300}], "look_in_ms": 3000}, 0, 17, [])[0])
    obs = stand.send(9305, stand.plan_to_step({"look_in_ms": 500}, 0, 17, [])[0])
    stand.send(9305, {"cmd": "finish"})
    p.wait(120)
    check("slice: \"continue\" opens the tavern of the save", obs.get("place") == "tavern" and obs.get("runs") == 4, f"{obs.get('place')} {obs.get('runs')}")
    after = {f: open(os.path.join(src, f), encoding="utf-8").read() for f in os.listdir(src)}
    check("slice: the source files are untouched, the copy has its own", before == after and os.path.exists(os.path.join(d, "save", "tavern.json")))


def test_no_hidden_state():
    d, p = new_copy("hidden", 9304, 11)
    reg = stand.registry()
    reg["test-hidden"] = {"dir": d, "port": 9304, "seed": 11, "persona": "novice", "reaction_ms": 350, "min_turn_ms": 250,
                          "max_turns": 300, "max_waves": 99}
    stand.save_registry(reg)
    contents = mcp_server.tool_look({"session": "test-hidden"})
    import base64
    import io
    from PIL import Image as PI
    full = [PI.open(io.BytesIO(base64.b64decode(c["data"]))).size for c in mcp_server.tool_look({"session": "test-hidden"}) if c["type"] == "image"]
    check("look: the last frame comes at the size it was recorded", full == [(1280, 720)], str(full))
    for _ in range(6):
        contents += mcp_server.tool_play({"session": "test-hidden", "plan": {"stick": {"x": 1, "y": 0}, "press": [{"button": "X", "at_ms": 0}], "look_in_ms": 1000}})
    contents += mcp_server.tool_play({"session": "test-hidden", "plan": {"stick": {"x": 0, "y": 0}, "press": [{"button": "X", "at_ms": 0}, {"button": "RT", "at_ms": 300}], "look_in_ms": 1000}})
    mcp_server.tool_finish({"session": "test-hidden", "report": {"want_to_keep_playing": 5}})
    p.wait(120)
    reg = stand.registry()
    reg.pop("test-hidden", None)
    stand.save_registry(reg)
    kinds = {c["type"] for c in contents}
    check("no hidden state: the observation is only text and pictures", kinds <= {"text", "image"}, str(kinds))
    texts = "\n".join(c["text"] for c in contents if c["type"] == "text")
    allowed = [r"через \d+ мс", r"около \d+ мс", r"Ход \d+", r"\d+,\d\d с", r"×\d+", r"Осталось ходов: \d+", r"\(\d+,\d\d с\)"]
    stripped = texts
    for a in allowed:
        stripped = re.sub(a, "", stripped)
    digits = re.findall(r"\d+", stripped)
    check("no hidden state: no numbers besides the turn, game time, repeats and turns left", not digits, str(digits[:10]))
    banned = ["hp", "здоров", "урон", "state", "windup", "замах", "hitstop", "punish", "slime", "toad", "mole", "слизень",
              "жаба", "крот", "волн", "wave"]
    found = [b for b in banned if b in texts.lower()]
    check("no hidden state: no state words, enemy names or waves in the text", not found, str(found))
    check("no hidden state: sounds are described in words", "Звуки за ход:" in texts and "\t" not in texts)
    from PIL import Image
    last = sorted(x for x in os.listdir(os.path.join(d, "obs")) if x.endswith("_last.png"))[-1]
    w, h = Image.open(os.path.join(d, "obs", last)).size
    check("observation: last frame size", w >= 960 and h >= 540, f"{w}x{h}")
    check("session: video with sound muxed", os.path.exists(os.path.join(d, "session.mp4")))


def test_feel():
    """The feel tester's session: the testing ground, the dense strip, the bench and the reviewer's video with the input bar."""
    cmd, _, _ = stand.plan_to_step({"look_in_ms": 400}, 150, 100, [], dense=True)
    check("feel: a short turn is shot every second frame", cmd["shots"] == list(range(0, 23, 2)), str(cmd["shots"]))
    cmd, _, _ = stand.plan_to_step({"look_in_ms": 5000}, 150, 100, [], dense=True)
    check("feel: a long turn stays within the strip's size", len(cmd["shots"]) <= stand.DENSE_MAX, str(len(cmd["shots"])))
    d, p = new_copy("feel", 9306, 13, play=False)
    reg = stand.registry()
    reg["test-feel"] = {"dir": d, "port": 9306, "seed": 13, "persona": "feel", "reaction_ms": 150, "min_turn_ms": 100, "max_turns": 50,
                        "dense": True, "bench": True}
    reg["test-plain"] = dict(reg["test-feel"], bench=False)
    stand.save_registry(reg)
    r = stand.send(9306, {"cmd": "dev", "arg": "polygon " + stand.POLYGON})
    check("feel: the testing ground builds", r.get("ok") == "ok", str(r))
    stand.send(9306, {"cmd": "step", "frames": 30, "effective": 30, "events": [], "shots": []})
    no = mcp_server.tool_bench({"session": "test-plain", "command": "zone arena"})
    check("feel: no bench in a session that was not given one", "нет" in no[0]["text"] and len(no) == 1, no[0]["text"])
    got = mcp_server.tool_play({"session": "test-feel", "plan": {"stick": {"x": 1, "y": 0}, "press": [{"button": "A", "at_ms": 200, "hold_ms": 100}], "look_in_ms": 500}})
    got += mcp_server.tool_bench({"session": "test-feel", "command": "zone arena"})
    got += mcp_server.tool_bench({"session": "test-feel", "command": "dummy truffle-slime 2"})
    bad = mcp_server.tool_bench({"session": "test-feel", "command": "beast no-such-beast"})
    got += mcp_server.tool_bench({"session": "test-feel", "command": "help"})[:0] + bad
    check("feel: a wrong bench command is refused in words", len(bad) == 1 and "Не вышло" in bad[0]["text"], bad[0]["text"])
    imgs = [c["mimeType"] for c in got[:3] if c["type"] == "image"]
    check("feel: the observation is the strip and the last frame", imgs == ["image/jpeg", "image/png"], str(imgs))
    check("feel: the strip's frames are not kept", len(os.listdir(os.path.join(d, "frames"))) == 1, str(len(os.listdir(os.path.join(d, "frames")))))
    texts = "\n".join(c["text"] for c in got if c["type"] == "text")
    stripped = texts
    for a in [r"через \d+ мс", r"около \d+ мс", r"Ход \d+", r"\d+,\d\d с", r"×\d+", r"Осталось ходов: \d+", r"каждый \d+-й кадр", r"шаг \d+ мс"]:
        stripped = re.sub(a, "", stripped)
    check("feel: no numbers besides the turn, game time and the strip's step", not re.findall(r"\d+", stripped), str(re.findall(r"\d+", stripped)[:10]))
    mcp_server.tool_finish({"session": "test-feel", "report": {}})
    p.wait(120)
    reg = stand.registry()
    reg.pop("test-feel", None), reg.pop("test-plain", None)
    stand.save_registry(reg)
    with open(os.path.join(d, "end_frame.txt")) as f:
        frames = int(f.read())
    sx, sy, mask = stand.input_frames(d, frames)
    a_down = [i for i in range(frames) if int(mask[i]) >> stand.PAD_BITS["A"] & 1]
    check("feel: the input bar reads the press from the input log", len(a_down) == stand.ms2f(100) and sx[a_down[0]] == 1.0, f"{a_down[:3]} {len(a_down)}")
    v = stand.review_video(d)
    out = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-count_packets", "-show_entries", "stream=width,height,nb_read_packets",
                          "-of", "csv=p=0", v], capture_output=True, text=True).stdout.strip()
    check("feel: the review video is the picture plus the bar, a frame per game frame", out == f"1280,{720 + stand.BAR_H},{frames}", f"{out} vs {frames}")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    test_plan_units()
    test_feel()
    test_reaction()
    test_sync()
    test_no_hidden_state()
    test_slice()
    test_determinism()
    bad = [r for r in results if not r[1]]
    with open(os.path.join(OUT, "results.txt"), "w", encoding="utf-8") as f:
        for n, ok, info in results:
            f.write(("PASS " if ok else "FAIL ") + n + (f" — {info}" if info else "") + "\n")
    print(f"{len(results) - len(bad)}/{len(results)} passed")
    sys.exit(1 if bad else 0)
