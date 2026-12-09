"""MCP server `playtest` (stdio, JSON-RPC, no dependencies beyond stand.py): the player's only window into the game.

Tools: look(session), play(session, plan), note(session, text), finish(session, report).
The session (started by launch.py) fixes the player's reaction time, shortest turn and turn limit; the player
only knows its session id."""
import base64
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
import stand  # noqa: E402

PLAN_DOC = (
    "План ввода на ближайшее время. Все времена — в миллисекундах от последней картинки, которую ты видел. "
    "Твои руки не успевают раньше твоего времени реакции: что запланировано раньше, сдвинется на него; "
    "до этого руки делают то, что делали. Новый план отменяет то, что осталось от старого.\n"
    "Поля (все необязательные):\n"
    "- stick: {\"x\": -1..1, \"y\": -1..1} — куда наклонить левый стик (x вправо, y вверх); держится, пока не сменишь;\n"
    "- stick_changes: [{\"at_ms\": 300, \"x\": 0, \"y\": 0}] — смены стика по времени;\n"
    "- press: [{\"button\": \"A\", \"at_ms\": 0, \"hold_ms\": 50}] — нажать кнопку в момент at_ms и держать hold_ms (по умолчанию 50);\n"
    "- hold: [\"RT\"] — зажать кнопки и держать, пока не отпустишь; release: [\"RT\"] — отпустить;\n"
    "- look_in_ms: через сколько посмотреть снова (от твоего минимального хода до 1000).\n"
    "Кнопки геймпада Xbox: A, B, X, Y, LB, RB, LT, RT, VIEW (две полоски), MENU (три полоски), LS, RS (нажатие стиков), "
    "крестовина UP, DOWN, LEFT, RIGHT."
)

TOOLS = [
    {"name": "look", "description": "Посмотреть на экран ещё раз, не делая хода (игра стоит).",
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}}, "required": ["session"]}},
    {"name": "play", "description": "Сделать ход: игра проиграет время до следующего взгляда с твоим вводом и покажет, что было. " + PLAN_DOC,
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}, "plan": {"type": "object"}},
                     "required": ["session", "plan"]}},
    {"name": "note", "description": "Записать заметку о моменте игры (время игры подставится само): что хотел сделать, что нажал, что ожидал, что случилось, как это ощущалось. Хорошее тоже.",
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}, "text": {"type": "string"}},
                     "required": ["session", "text"]}},
    {"name": "finish", "description": "Закончить сессию и отдать отчёт (JSON).",
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}, "report": {}},
                     "required": ["session", "report"]}},
]


def text(t):
    return {"type": "text", "text": t}


def image(path):
    with open(path, "rb") as f:
        return {"type": "image", "data": base64.b64encode(f.read()).decode("ascii"), "mimeType": "image/png"}


def log_turn(s, rec):
    with open(os.path.join(s["dir"], "turns.jsonl"), "a", encoding="utf-8") as f:
        f.write(json.dumps(rec, ensure_ascii=False) + "\n")


def over_reason(s, st, obs):
    if obs.get("cycle_waves", 0) >= 4:
        return "Ты прошёл все четыре волны. Сессия окончена — вызови finish с отчётом."
    if obs.get("deaths", 0) >= 2:
        return "Ты умер второй раз. Сессия окончена — вызови finish с отчётом."
    if st["turns"] >= s["max_turns"]:
        return "Ходы кончились. Сессия окончена — вызови finish с отчётом."
    if obs.get("waves_cleared", 0) >= s.get("max_waves", 99):
        return "Эта пробная сессия окончена — вызови finish с отчётом."
    return None


def respond(s, st, obs, extra=()):
    paths = stand.compose_images(obs.get("shots", []), s["dir"], obs["turn"])
    left = max(0, s["max_turns"] - st["turns"])
    extra = list(extra)
    if obs["turn"] == 0:
        extra.append(f"Твои руки успевают примерно через {s['reaction_ms']} мс после кадра, который ты видел; "
                     f"посмотреть снова можно не раньше чем через {s['min_turn_ms']} мс.")
    reason = over_reason(s, st, obs)
    if reason:
        extra.append(reason)
        st["over"] = reason
    st["obs"] = {"turn": obs["turn"], "frame": obs["frame"], "paths": paths, "text": None}
    t = stand.observation_text(obs, left, extra)
    st["obs"]["text"] = t
    return [text(t)] + [image(p) for p in paths]


def tool_look(args):
    s = stand.session(args["session"])
    st = stand.load_state(s)
    if st.get("obs") and st["obs"].get("text"):
        return [text(st["obs"]["text"])] + [image(p) for p in st["obs"]["paths"] if os.path.exists(p)]
    obs = stand.send(s["port"], {"cmd": "look"})
    out = respond(s, st, obs)
    stand.save_state(s, st)
    return out


def tool_play(args):
    s = stand.session(args["session"])
    st = stand.load_state(s)
    if st.get("finished"):
        return [text("Сессия уже закончена.")]
    if st.get("over"):
        return [text(st["over"])]
    plan = args.get("plan") or {}
    if isinstance(plan, str):
        try:
            plan = json.loads(plan)
        except json.JSONDecodeError:
            return [text("План не разобран: нужен объект JSON.")]
    cmd, held, notes = stand.plan_to_step(plan, s["reaction_ms"], s["min_turn_ms"], st.get("held", []))
    t0 = time.time()
    think = t0 - st.get("last_reply", t0)
    obs = stand.send(s["port"], cmd)
    st["turns"] += 1
    st["held"] = held
    out = respond(s, st, obs, notes)
    st["last_reply"] = time.time()
    log_turn(s, {"turn": obs["turn"], "frame": obs["frame"], "plan": plan, "step": cmd, "think_s": round(think, 1),
                 "play_s": round(st["last_reply"] - t0, 2)})
    stand.save_state(s, st)
    return out


def tool_note(args):
    s = stand.session(args["session"])
    st = stand.load_state(s)
    frame = (st.get("obs") or {}).get("frame", 0)
    rec = {"turn": (st.get("obs") or {}).get("turn", 0), "frame": frame, "time": stand.tsec(frame), "text": args.get("text", "")}
    with open(os.path.join(s["dir"], "notes.jsonl"), "a", encoding="utf-8") as f:
        f.write(json.dumps(rec, ensure_ascii=False) + "\n")
    return [text(f"Заметка записана ({rec['time']}).")]


def tool_finish(args):
    s = stand.session(args["session"])
    st = stand.load_state(s)
    rep = args.get("report")
    if isinstance(rep, str):
        try:
            rep = json.loads(rep)
        except json.JSONDecodeError:
            rep = {"text": rep}
    with open(os.path.join(s["dir"], "report.json"), "w", encoding="utf-8") as f:
        json.dump(rep, f, ensure_ascii=False, indent=1)
    if not st.get("finished"):
        try:
            stand.send(s["port"], {"cmd": "finish"})
        except (ConnectionError, OSError):
            pass
        st["finished"] = True
        stand.save_state(s, st)
        try:
            stand.mux(s["dir"])
        except Exception as e:  # the report is saved either way; the organiser can mux later
            return [text(f"Отчёт сохранён. Спасибо! (видео не собрано: {e})")]
    return [text("Отчёт сохранён. Спасибо за игру!")]


HANDLERS = {"look": tool_look, "play": tool_play, "note": tool_note, "finish": tool_finish}


def handle(msg):
    m = msg.get("method")
    if m == "initialize":
        return {"protocolVersion": msg.get("params", {}).get("protocolVersion", "2024-11-05"),
                "capabilities": {"tools": {}}, "serverInfo": {"name": "playtest", "version": "1.0"}}
    if m == "tools/list":
        return {"tools": TOOLS}
    if m == "ping":
        return {}
    if m == "tools/call":
        p = msg.get("params", {})
        h = HANDLERS.get(p.get("name"))
        if not h:
            return {"content": [text("нет такого инструмента")], "isError": True}
        try:
            return {"content": h(p.get("arguments") or {})}
        except Exception as e:
            return {"content": [text(f"ошибка: {e}")], "isError": True}
    raise KeyError(m)


def main():
    inp = sys.stdin.buffer
    out = sys.stdout.buffer
    for raw in inp:
        raw = raw.strip()
        if not raw:
            continue
        try:
            msg = json.loads(raw)
        except json.JSONDecodeError:
            continue
        if "id" not in msg:
            continue  # notifications
        try:
            res = {"jsonrpc": "2.0", "id": msg["id"], "result": handle(msg)}
        except KeyError:
            res = {"jsonrpc": "2.0", "id": msg["id"], "error": {"code": -32601, "message": "method not found"}}
        out.write((json.dumps(res, ensure_ascii=False) + "\n").encode("utf-8"))
        out.flush()


if __name__ == "__main__":
    main()
