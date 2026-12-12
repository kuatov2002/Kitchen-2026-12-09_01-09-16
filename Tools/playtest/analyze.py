"""The organiser's digest of a playtest round from the hidden logs: turns, game time, deaths and what killed Tim,
hits taken by source, swings and hits landed, rolls, presses that produced nothing (eaten), pauses, waves.

  python Tools/playtest/analyze.py --round round-1   -> Recordings/playtest/<round>/digest.md + digest.json"""
import argparse
import collections
import json
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

def rows(p):
    if not os.path.exists(p):
        return []
    with open(p, encoding="utf-8") as f:
        return [ln.rstrip("\n").split("\t") for ln in f.readlines()[1:]]


def press_frames(d):
    """Frames where a button goes down, from input.tsv (bit masks of the Input System's GamepadButton)."""
    # GamepadButton: DpadUp0 Down1 Left2 Right3 North4(Y) East5(B) South6(A) West7(X) LS8 RS9 LB10 RB11 Start12 Select13 ... LT32 RT33
    bits = {"UP": 0, "Y": 4, "B": 5, "A": 6, "X": 7, "LB": 10, "RB": 11, "MENU": 12, "LT": 32, "RT": 33}
    prev = 0
    out = collections.defaultdict(list)
    src = os.path.join(d, "input.tsv")
    fixed = os.path.join(d, "replay", "input.tsv")   # logs from before the 64-bit mask, triggers rebuilt by replay.py --legacy
    if os.path.exists(fixed) and not any(int(r[3]) >> 32 for r in rows(src)):
        src = fixed
    for r in rows(src):
        f, mask = int(r[0]), int(r[3])
        for name, b in bits.items():
            if (mask >> b) & 1 and not (prev >> b) & 1:
                out[name].append(f)
        prev = mask
    return out


def session_digest(d):
    ev = rows(os.path.join(d, "events.tsv"))
    st = {}
    if os.path.exists(os.path.join(d, "state.json")):
        with open(os.path.join(d, "state.json"), encoding="utf-8") as f:
            st = json.load(f)
    end = 0
    if os.path.exists(os.path.join(d, "end_frame.txt")):
        with open(os.path.join(d, "end_frame.txt")) as f:
            end = int(f.read().strip() or 0)
    hits_taken = collections.Counter()
    deaths = []
    last_hit_by = None
    swings = landed = rolls = blocks = snacks = pauses = 0
    waves = []
    menu = []
    rooms = 0
    tim_states = []
    for r in ev:
        if len(r) < 4:
            continue
        f, typ, det = int(r[0]), r[2], r[3]
        if det.startswith(("hit_tim Hit", "hit_tim Killed")):
            hits_taken[typ] += 1
            last_hit_by = typ
        if typ == "tim":
            if det.startswith("attack"):
                swings += 1
            elif det == "roll" or det == "hurt_roll":
                rolls += 1
            elif det == "block":
                blocks += 1
            elif det == "snack_done":
                snacks += 1
            elif det == "death":
                deaths.append((round(f / 60, 2), last_hit_by))
        if typ == "hit" and det.startswith("pan-"):
            landed += 1
        if typ == "run" and not det.startswith(("room ", "offer ", "utensil ")):
            waves.append(f"{f / 60:.0f}s {det.strip()}")
        if typ == "run" and det.startswith("room "):
            rooms += 1
        if typ == "ui":
            menu.append((f, det.startswith("open")))
        if typ == "tim_state":
            tim_states.append((f, det))
    # eaten presses: an attack/roll press with no attack/roll starting within the buffer (0.25 s), Tim not hurt/dead/paused
    presses = press_frames(d)
    starts = {"X": [int(r[0]) for r in ev if len(r) > 3 and r[2] == "tim" and (r[3].startswith("attack") or r[3] == "plop")],
              "RT": [int(r[0]) for r in ev if len(r) > 3 and r[2] == "tim" and r[3] in ("roll", "hurt_roll")]}
    blocked_states = {"Hurt", "Dead"}

    def state_at(f):
        s = "Move"
        for ff, det in tim_states:
            if ff > f:
                break
            s = det
        return s
    def in_menu(f):
        on = True                       # the title opens the session
        for ff, det in menu:
            if ff > f:
                break
            on = det
        return on
    eaten = {}
    for b in ("X", "RT"):
        n = 0
        lst = []
        fs = presses.get(b, [])
        for k, f in enumerate(fs):
            if state_at(f) in blocked_states or in_menu(f):
                continue
            nxt = fs[k + 1] if k + 1 < len(fs) else 10 ** 9
            # eaten: nothing started within the buffer (0.25 s; 0.36 s covers the slowest assist speed) and no later
            # press of the same button took its place in the buffer
            if not any(f <= s <= f + 22 for s in starts[b]) and nxt > f + 22:
                n += 1
                lst.append(round(f / 60, 2))
        eaten[b] = {"count": n, "of": len(presses.get(b, [])), "at_s": lst[:30]}
    # the other buttons, loosely: a press after which Tim did nothing at all for a quarter of a second (no event of his, no change of
    # state). Some are by design (a jump pressed in mid-air, a snack at full health, a gadget still cooling): each is checked by hand.
    acts = sorted(int(r[0]) for r in ev if len(r) > 3 and r[2] in ("tim", "tim_state", "ui", "run"))
    air = []                                     # (frame, airborne) by the jump and landing events
    for r in ev:
        if len(r) > 3 and r[2] == "tim" and r[3] in ("jump", "drop", "plop", "bounce", "land", "plop_land", "ledge_grab", "pull_up"):
            air.append((int(r[0]), r[3] in ("jump", "drop", "plop", "bounce")))
    silent = {}
    for b in ("A", "B", "Y", "LT", "UP", "LB", "RB"):
        lst = []
        for f in presses.get(b, []):
            if state_at(f) in blocked_states or in_menu(f) or any(f <= x <= f + 15 for x in acts):
                continue
            if b == "A" and ([on for ff, on in air if ff < f] or [False])[-1]:
                continue
            lst.append(round(f / 60, 2))
        silent[b] = {"count": len(lst), "of": len(presses.get(b, [])), "at_s": lst[:30]}
    pauses = len(presses.get("MENU", []))
    notes = []
    if os.path.exists(os.path.join(d, "notes.jsonl")):
        with open(os.path.join(d, "notes.jsonl"), encoding="utf-8") as f:
            notes = [json.loads(x) for x in f if x.strip()]
    rep = {}
    if os.path.exists(os.path.join(d, "report.json")):
        with open(os.path.join(d, "report.json"), encoding="utf-8") as f:
            rep = json.load(f)
    use = {}
    if os.path.exists(os.path.join(d, "player_usage.json")):
        with open(os.path.join(d, "player_usage.json")) as f:
            use = json.load(f)
    return {"turns": st.get("turns"), "game_s": round(end / 60, 1), "deaths": deaths, "hits_taken": dict(hits_taken),
            "swings": swings, "hits_landed": landed, "rolls": rolls, "blocks": blocks, "snacks": snacks, "pauses": pauses,
            "eaten_presses": eaten, "silent_presses": silent, "rooms": rooms, "story": waves, "notes": len(notes), "want": rep.get("want_to_keep_playing"), "controls": rep.get("controls"),
            "over": st.get("over"), "usage": use}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--round", required=True)
    ap.add_argument("--root", default="game")
    a = ap.parse_args()
    rd = os.path.join(stand.ROOT, "Recordings", a.root, *a.round.split("/"))
    out = {}
    for p in sorted(os.listdir(rd)):
        d = os.path.join(rd, p)
        if os.path.isdir(os.path.join(d, "frames")):
            out[p] = session_digest(d)
    with open(os.path.join(rd, "digest.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    lines = ["| персона | ходов | игра, с | смерти | урон по Тиму | взмахов/попаданий | перекатов | блоков | перекусов | комнат | съедено X | съедено RT | хочу дальше | управление |",
             "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|"]
    for p, s in out.items():
        lines.append(f"| {p} | {s['turns']} | {s['game_s']} | {len(s['deaths'])} {s['deaths']} | {s['hits_taken']} | {s['swings']}/{s['hits_landed']} | "
                     f"{s['rolls']} | {s['blocks']} | {s['snacks']} | {s['rooms']} | {s['eaten_presses']['X']['count']}/{s['eaten_presses']['X']['of']} | "
                     f"{s['eaten_presses']['RT']['count']}/{s['eaten_presses']['RT']['of']} | {s['want']} | {s['controls'] or ''} |")
    with open(os.path.join(rd, "digest.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines))
    for p, s in out.items():
        print(f"\n{p}: " + "; ".join(s["story"])[:1800])
        print("  съедено X:", s["eaten_presses"]["X"]["at_s"], "RT:", s["eaten_presses"]["RT"]["at_s"])
        print("  без ответа (проверить):", {b: v["at_s"] for b, v in s["silent_presses"].items() if v["count"]})
    v = [s["want"] for s in out.values() if isinstance(s["want"], (int, float))]
    print("\nхочу играть дальше, среднее:", round(sum(v) / len(v), 2) if v else None)


if __name__ == "__main__":
    main()
