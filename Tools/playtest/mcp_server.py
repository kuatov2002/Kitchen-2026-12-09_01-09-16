"""MCP server `playtest` (stdio, JSON-RPC, no dependencies beyond stand.py): the player's only window into the game.

Tools: look(session), play(session, plan), note(session, text), finish(session, report) and, in a session that
has the bench (the feel tester's), bench(session, command): the testing ground's console.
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
    "- look_in_ms: через сколько посмотреть снова (от твоего минимального хода до 5000: в бою смотри часто, в пути и в меню можно реже).\n"
    "Кнопки геймпада Xbox: A, B, X, Y, LB, RB, LT, RT, VIEW (две полоски), MENU (три полоски), LS, RS (нажатие стиков), "
    "крестовина UP, DOWN, LEFT, RIGHT."
)

TOOLS = [
    {"name": "look", "description": "Посмотреть на экран ещё раз, не делая хода (игра стоит). Кадр приходит крупно: так читается мелкий текст.",
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}}, "required": ["session"]}},
    {"name": "play", "description": "Сделать ход: игра проиграет время до следующего взгляда с твоим вводом и покажет, что было. " + PLAN_DOC,
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}, "plan": {"type": "object"}},
                     "required": ["session", "plan"]}},
    {"name": "bench", "description": "Пульт стенда (есть не в каждой сессии). На полигоне: выдать оружие, поставить манекен или зверя, убрать зверей, перенестись к участку, сбросить полигон. "
                                     "В сессии настоящих боёв — только сменить оружие. Команда — строка; список команд даёт команда help. Игровое время при этом почти не идёт.",
     "inputSchema": {"type": "object", "properties": {"session": {"type": "string"}, "command": {"type": "string"}},
                     "required": ["session", "command"]}},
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
        return {"type": "image", "data": base64.b64encode(f.read()).decode("ascii"), "mimeType": "image/jpeg" if path.endswith(".jpg") else "image/png"}


def log_turn(s, rec):
    with open(os.path.join(s["dir"], "turns.jsonl"), "a", encoding="utf-8") as f:
        f.write(json.dumps(rec, ensure_ascii=False) + "\n")


def over_reason(s, st, obs):
    if st["turns"] >= s["max_turns"]:
        return "Ходы кончились. Сессия окончена — вызови finish с отчётом."
    return None


def respond(s, st, obs, extra=()):
    paths = stand.compose_images(obs.get("shots", []), s["dir"], obs["turn"], dense=s.get("dense", False))
    left = max(0, s["max_turns"] - st["turns"])
    extra = list(extra)
    if obs["turn"] == 0:
        extra.append(f"Твои руки успевают примерно через {s['reaction_ms']} мс после кадра, который ты видел; "
                     f"посмотреть снова можно не раньше чем через {s['min_turn_ms']} мс.")
    reason = over_reason(s, st, obs)
    if reason:
        extra.append(reason)
        st["over"] = reason
    st["obs"] = {"turn": obs["turn"], "frame": obs["frame"], "paths": paths, "text": None,
                 "full": max(obs.get("shots", []), key=lambda x: x["f"])["path"] if obs.get("shots") else None}
    t = stand.observation_text(obs, left, extra)
    st["obs"]["text"] = t
    return [text(t)] + [image(p) for p in paths]


def tool_look(args):
    s = stand.session(args["session"])
    st = stand.load_state(s)
    if st.get("obs") and st["obs"].get("text"):
        full = st["obs"].get("full")     # the last frame at the size it was recorded
        return [text(st["obs"]["text"])] + [image(p) for p in ([full] if full and os.path.exists(full) else st["obs"]["paths"]) if os.path.exists(p)]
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
    cmd, held, notes = stand.plan_to_step(plan, s["reaction_ms"], s["min_turn_ms"], st.get("held", []), dense=s.get("dense", False))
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


BENCH_HELP = (
    "Команды пульта:\n"
    "- weapon <оружие> [аспект] — взять оружие;\n"
    "- dummy <зверь> [сколько] — поставить перед собой зверя-манекен: стоит, не бьёт и не умирает;\n"
    "- beast <зверь> [сколько] [elite] — поставить перед собой живого зверя (elite — элитного);\n"
    "- clear — убрать всех зверей и всё, что они оставили;\n"
    "- zone <участок> — перенестись к участку полигона;\n"
    "- gadget <утварь> <слот 0 или 1> — положить утварь в слот (появится после reset);\n"
    "- snacks <сколько> — выдать перекусы; heal — вылечиться;\n"
    "- reset — собрать полигон заново (оружие и утварь остаются);\n"
    "- fights <биом> — уйти с полигона в настоящий уровень биома; polygon — вернуться на полигон.\n"
)


def zones():
    out = {}
    with open(stand.POLYGON, encoding="utf-8") as f:
        for ln in f:
            p = ln.split()
            if len(p) >= 5 and p[0] == "//" and p[1] == "zone":
                out[p[2]] = (p[3], p[4])
    return out


def tool_bench(args):
    s = stand.session(args["session"])
    st = stand.load_state(s)
    if not s.get("bench"):
        return [text("В этой сессии пульта нет.")]
    if st.get("finished") or st.get("over"):
        return [text(st.get("over") or "Сессия уже закончена.")]
    p = str(args.get("command", "")).split()
    dev = lambda a: stand.send(s["port"], {"cmd": "dev", "arg": a})
    c = p[0].lower() if p else "help"
    z = zones()
    only_weapon = s["bench"] == "weapon"      # a session of real fights: the bench only changes the weapon in hand
    if only_weapon and c not in ("help", "weapon"):
        return [text("В этой сессии пульт умеет только weapon <оружие> [аспект]. Список оружия — команда help.")]
    if c == "help":
        got = dev("list").get("ok", "")
        w, b, g = (x.split(" ", 1)[1] if " " in x else "" for x in (got.split(" | ") + ["", "", ""])[:3])
        if only_weapon:
            return [text(f"Команда одна: weapon <оружие> [аспект] — взять оружие.\nОружие (в скобках аспекты): {w}.")]
        return [text(BENCH_HELP + f"Участки: {', '.join(z)}.\nОружие (в скобках аспекты): {w}.\n"
                     f"Звери (^ — летает, ! — тяжёлый): {b}.\nУтварь: {g}.")]
    if c == "weapon" and len(p) > 1:
        r = dev(" ".join(["weapon"] + p[1:3]))
    elif c in ("dummy", "beast") and len(p) > 1:
        n = int(p[2]) if len(p) > 2 and p[2].isdigit() else 1
        kind = "dummy" if c == "dummy" else "elite" if "elite" in p[2:] else ""
        for i in range(max(1, min(8, n))):
            r = dev(f"spawn {p[1]} {3 + 1.5 * i} {kind}".strip())
            if "error" in r:
                break
    elif c == "zone" and len(p) > 1 and p[1] in z:
        r = dev(f"tp {z[p[1]][0]} {z[p[1]][1]}")
    elif c == "gadget" and len(p) > 2 and p[2] in ("0", "1"):
        r = dev(f"gadget {p[1]} {p[2]}")
    elif c == "snacks" and len(p) > 1 and p[1].isdigit():
        r = dev("snacks " + p[1])
    elif c == "heal":
        r = dev("hp 100")
    elif c in ("clear", "reset"):
        r = dev(c)
    elif c == "polygon":
        r = dev("polygon " + stand.POLYGON)
    elif c == "fights" and len(p) > 1:
        r = dev(f"fights {p[1]} {s['seed']}")
    else:
        return [text("Такой команды нет или ей не хватает слов. " + BENCH_HELP)]
    if "error" in r:
        return [text("Не вышло: такого здесь нет. Список — команда help.")]
    # a few frames with the hands as they were, so the picture shows what the command did
    obs = stand.send(s["port"], {"cmd": "step", "frames": 20, "effective": 20, "events": [], "shots": []})
    out = respond(s, st, obs, ["Пульт: сделано."])
    log_turn(s, {"turn": obs["turn"], "frame": obs["frame"], "bench": " ".join(p)})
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


HANDLERS = {"look": tool_look, "play": tool_play, "bench": tool_bench, "note": tool_note, "finish": tool_finish}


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
