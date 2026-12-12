"""Shared code of the agent playtest stand: talking to a game copy, sessions, turning a plan into frames,
the observation a human would get (pictures, sounds and rumble in words), the sound track and the final mux.

Nothing here gives the player numbers or hidden state: the observation is pictures, words for sounds and rumble,
the turn number and the game time."""
import json
import os
import socket
import subprocess
import time
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
REC = os.path.join(ROOT, "Recordings", "playtest")
REGISTRY = os.path.join(REC, "sessions.json")
EXE = os.path.join(ROOT, "Builds", "Playtest", "Kitchen.exe")
SYNTH = os.path.join(ROOT, "Assets", "Game", "Audio", "Synth")
POLYGON = os.path.join(ROOT, "Tools", "playtest", "polygon.txt")
FPS = 60

BUTTONS = ["A", "B", "X", "Y", "LB", "RB", "LT", "RT", "VIEW", "MENU", "LS", "RS", "UP", "DOWN", "LEFT", "RIGHT"]

# What each synthesized sound sounds like to a person (no game meaning, no numbers).
SOUNDS = {
    "pan_bong": "звонкий удар по чугунной сковороде с гулом",
    "pan_bong_heavy": "тяжёлый низкий удар по чугунной сковороде, долгий гул",
    "body_thud": "глухой шлепок по мягкому телу",
    "body_thud_heavy": "тяжёлый глухой шлепок по большому телу",
    "swing": "короткий свист взмаха",
    "swing_heavy": "длинный низкий свист тяжёлого взмаха",
    "miss": "свист в пустоту с тонким звяканьем",
    "pop": "мультяшный хлопок, как лопнул пузырь",
    "pickup": "весёлое двойное «дзынь» вверх",
    "provision_bounce": "лёгкий стук отскока",
    "roll": "шуршащий «вжух» кувырка",
    "step": "тихий шаг",
    "jump": "короткий «хоп» с подъёмом",
    "land": "мягкий стук приземления",
    "plop_land": "тяжёлый удар о пол с металлическим гулом",
    "block_clang": "высокий звон металла о металл",
    "bong_up": "короткий шорох, будто что-то подняли",
    "reflect": "звон с восходящим «вжиу», что-то отлетело",
    "tim_hurt": "короткий сдавленный вскрик героя",
    "hurt_crunch": "хрусткий удар с звяканьем",
    "armor_clank": "глухой металлический стук",
    "roll_ready": "тихий высокий щелчок",
    "sub_thud": "низкий удар, ощущается больше телом, чем ушами",
    "tim_death": "долгий падающий вскрик героя",
    "snack_munch": "хруст: три быстрых откуса",
    "snack_done": "две мягкие ноты вверх, приятный звон",
    "warn_slime": "писк, затем дрожащий звук, растущий вверх",
    "warn_toad": "писк, затем долгий нарастающий квакающий гул с шипением",
    "warn_mole": "три быстрых писка и нарастающий подземный рокот",
    "slime_land": "мокрый шлепок о пол",
    "slime_leap": "упругое «бульп» вверх",
    "slime_notice": "короткий удивлённый писк вверх",
    "slime_hop": "тихий мокрый шлепок",
    "slime_sniff": "тихое двойное шмыганье",
    "toad_croak": "низкое кваканье",
    "toad_exhale": "долгий шипящий выдох с низким гулом",
    "toad_deflate": "сдувающийся звук вниз",
    "toad_lick": "короткое влажное «чмок» вверх",
    "toad_hop": "тяжёлое «хоп»",
    "toad_land": "тяжёлый мягкий стук",
    "mole_dig": "скребущий шорох земли",
    "mole_notice": "двойной писк",
    "mole_emerge": "земля разлетается с писком",
    "stun": "три звонких «динь» подряд, как звёздочки",
    "spawn": "шорох, что-то появилось",
    "gate_close": "тяжёлый металлический грохот решётки",
    "wave_start": "низкий удар барабана",
    "wave_clear": "три щипка струн вверх, мажорный аккорд",
    "restart": "нарастающий шорох",
    "counter_ready": "яркий чистый «дзинь», как по тонкому металлу",
    "fed_up": "сердитое фырканье",
    "elite_in": "три важные ноты, последняя низкая и долгая",
    "ui_move": "тихий щелчок меню",
    "ui_click": "щелчок меню",
    "ui_open": "звук открытия меню",
    "ui_close": "звук закрытия меню",
    "burn": "«фух», что-то занялось огнём",
    "bubble": "бульканье пузырьков",
    "ferment_pop": "пенный хлопок с бульканьем, как пробка из бутылки кваса",
    "freeze": "хрустальный звон, что-то замёрзло",
    "shatter": "лёд рассыпался со звоном",
    "fire_breath": "гудящий выдох пламени",
    "trap_snap": "резкий щелчок капкана",
    "cooker_whistle": "нарастающий свист скороварки",
    "cooker_boom": "взрыв с металлическим гулом",
    "toaster": "«дзынь» тостера",
    "spit": "смачный плевок",
    "jar_break": "банка разбилась, что-то липкое шлёпнулось",
    "wall_crack": "треск камня",
    "wall_fall": "грохот осыпающейся кладки",
    "chest_open": "скрип крышки и радостный аккорд",
    "curse": "нехорошее урчание в животе",
    "goods_get": "четыре звонкие ноты вверх, находка",
    "gadget_get": "металлический звяк и две ноты вверх",
    "gadget_ready": "тихое короткое «динь»",
    "spice_shake": "потрясли баночку специй",
    "fire_open": "треск костра и две тёплые ноты",
    "sizzle": "аппетитное шкварчание и мажорный аккорд",
    "coin_pay": "звякнули монетки",
    "ui_refuse": "глухое «не-а»",
    "map_open": "шорох разворачиваемой бумаги",
    "lift": "скрип и стук лифта",
    "lift_spit": "лифт загудел и выплюнул что-то с хлопком",
    "upgrade": "пять нот вверх, торжественно",
    "voice_mimic": "хриплая скороговорка",
    "cleaver_swing": "короткий резкий свист лезвия",
    "cleaver_hit": "чёткий рубящий стук с металлическим призвуком",
    "cleaver_heavy": "тяжёлый рубящий удар со звоном",
    "cleaver_throw": "жужжание: что-то железное вертится в воздухе",
    "cleaver_catch": "хлоп: рукоять легла в ладонь",
    "whisk": "быстрое металлическое жужжание венчика",
    "gong": "долгий низкий звон гонга",
    "flour_poof": "мягкое «пуф», сыплется порошок",
    "glaze_on": "три хрустальные ноты вверх",
    "glaze_hit": "стеклянный стук по корке",
    "glaze_break": "хруст и звон осколков сахара",
    "notice_ash-mouse": "два тонких удивлённых писка",
    "mouse_squeak": "испуганный писк",
    "warn_mouse": "нарастающий стрекочущий писк",
    "mouse_bite": "писк и щелчок зубами",
    "notice_oven-salamander": "шипение",
    "warn_salamander": "шипение всё громче и низкий рокот",
    "salamander_dash": "шорох по полу с треском огня",
    "notice_fire-hen": "ко-ко-КО!",
    "hen_flap": "хлопок крыльев",
    "warn_hen": "нарастающее кудахтанье вверх",
    "hen_dive": "свист падения сверху",
    "hen_land": "глухой стук клювом в пол",
    "hen_eggs": "довольное «кудах» три раза",
    "egg_crack": "треснула скорлупа, пшик огня",
    "notice_dough-toad": "чпок и сонное ворчание",
    "warn_dough": "низкое бульканье, растёт",
    "dough_leap": "тянучее «ю-уп» вверх",
    "dough_slap": "тяжёлый мокрый шлепок",
    "warn_oven": "печь гудит всё ниже и громче",
    "alarm": "частый звонкий колокол тревоги",
    "cart_roll": "грохот тяжёлых колёс и лязг",
    "fire_land": "хлопок пламени о пол",
    "boss_roar": "низкий раскатистый рёв",
    "warn_spit": "бульканье в большом горле, растёт",
    "warn_tail": "тяжёлый шорох по камню",
    "warn_heat": "гул разгорающейся печи, свист нарастает",
    "warn_gaze": "дрожащий звон, всё быстрее и выше",
    "basilisk_spit": "плевок с рёвом огня",
    "basilisk_tail": "свист тяжёлого хвоста",
    "basilisk_breath": "долгий рёв пламени",
    "basilisk_gaze": "ровный режущий звон",
    "basilisk_pant": "тяжёлая одышка",
    "oven_shut": "лязг железной заслонки",
    "voice_skeleton": "костяное щёлканье, весёлая скороговорка",
    "voice_goblin": "тоненькая испуганная скороговорка",
    "warn_flop": "предупреждение: жаба присела, сейчас прыгнет на Тима",
    "splash": "всплеск воды",
    "cap_pop": "хлопок пробки из сифона",
    "cap_hit": "пробка стукнула по врагу",
    "siphon_jet": "шипящая струя из сифона",
    "pin_hit": "тяжёлый деревянный удар скалкой",
    "pin_roll": "скалка катится по полу",
    "frost_breath": "дует ледяным воздухом",
    "ice_slide": "что-то скользит по льду",
    "snow_poof": "снежок рассыпался",
    "claw_slam": "удар клешнёй в пол",
    "eel_zap": "электрический треск",
    "angler_snap": "лязг большой пасти",
    "rabbit_land": "мягкий топот прыжка",
    "shrimp_go": "свист сорвавшейся с места креветки",
    "shrimp_bounce": "звонкий отскок",
    "moth_dust": "шорох крыльев, сыплется иней",
    "crab_whistle": "пронзительный свисток",
    "crab_ram": "тяжёлый разбег",
    "mammoth_sob": "обиженный рёв сквозь слёзы",
    "notice_puffball-mouse": "мышь заметила: писк и пыхтение",
    "notice_crayfish": "рак стучит клешнёй по щиту",
    "notice_eel": "угорь зажёг фонарь",
    "notice_angler": "глухое ворчание из-под пола",
    "notice_bog-toad": "булькающее кваканье",
    "notice_rabbit": "кролик барабанит лапой",
    "notice_shrimp": "щелчки хвостом",
    "notice_moth": "трепет крыльев",
    "notice_frost-slime": "чавкнуло и звякнуло льдом",
    "notice_snow-mole": "фырканье в снегу",
    "warn_puff": "предупреждение: гриб наливается",
    "warn_crayfish": "предупреждение: нарастающий звон, рак замахнулся",
    "warn_eel": "предупреждение: нарастающий электрический гул",
    "warn_angler": "предупреждение: пол дрожит и гудит",
    "warn_bog": "предупреждение: жаба раздувается, бульканье",
    "warn_rabbit": "предупреждение: учащающаяся дробь лапой",
    "warn_shrimp": "предупреждение: раскручивающийся визг",
    "warn_moth": "предупреждение: нарастающий шорох сверху",
    "warn_moth_dive": "предупреждение: снижающийся свист",
    "warn_frost": "предупреждение: слизень сжался, звякает лёд",
    "warn_slide": "предупреждение: скрежет по льду",
    "warn_snowball": "предупреждение: лепят снежок",
    "warn_icicle": "предупреждение: трещит лёд над головой",
    "warn_freezer": "предупреждение: морозильная камера набирает холод",
    "warn_ram": "предупреждение: боссу звенит панцирь, сейчас побежит",
    "warn_slam": "предупреждение: клешня поднимается",
    "warn_roof": "предупреждение: своды трещат",
    "warn_leap": "предупреждение: бурлит вода, босс присел",
    "warn_slide_big": "предупреждение: роет лёд ногой",
    "warn_trunk": "предупреждение: хобот набирает лёд",
    "warn_roar": "предупреждение: глубокий вдох",
    "warn_stomp": "предупреждение: трубит, поднимаясь на дыбы",
    "warn_sulk": "предупреждение: шмыгает носом",
    "voice_frog": "скороговорка лягушки",
    "voice_troll": "низкое ворчание тролля",
    "voice_ghost": "тихий голос призрака",
}


# ---------------------------------------------------------------- sessions
def registry():
    if not os.path.exists(REGISTRY):
        return {}
    with open(REGISTRY, encoding="utf-8") as f:
        return json.load(f)


def save_registry(r):
    os.makedirs(REC, exist_ok=True)
    tmp = REGISTRY + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(r, f, ensure_ascii=False, indent=1)
    os.replace(tmp, REGISTRY)


def session(sid):
    s = registry().get(sid)
    if not s:
        raise KeyError(f"нет сессии {sid}")
    return s


def state_path(s):
    return os.path.join(s["dir"], "state.json")


def load_state(s):
    p = state_path(s)
    if os.path.exists(p):
        with open(p, encoding="utf-8") as f:
            return json.load(f)
    return {"turns": 0, "finished": False, "obs": None, "held": [], "stick": [0, 0]}


def save_state(s, st):
    with open(state_path(s), "w", encoding="utf-8") as f:
        json.dump(st, f, ensure_ascii=False)


# ---------------------------------------------------------------- the game copy
def send(port, cmd, timeout=600, tries=300):
    """One command to a game copy: a line of JSON in, a line of JSON out."""
    last = None
    for _ in range(tries):
        try:
            c = socket.create_connection(("127.0.0.1", port), timeout=timeout)
            break
        except OSError as e:
            last = e
            time.sleep(0.2)
    else:
        raise ConnectionError(f"игра на порту {port} не отвечает: {last}")
    with c:
        c.sendall((json.dumps(cmd) + "\n").encode("utf-8"))
        line = c.makefile("r", encoding="utf-8").readline()
    if not line:
        raise ConnectionError("игра закрыла соединение")
    return json.loads(line)


def round_exe(session_dir):
    """The build a session was played with: each round keeps its own copy (sessions stay replayable after a rebuild)."""
    exe = os.path.join(os.path.dirname(session_dir), "build", "Kitchen.exe")
    return exe if os.path.exists(exe) else EXE


def launch_copy(out_dir, port, seed, extra=(), exe=None):
    os.makedirs(out_dir, exist_ok=True)
    args = [exe or EXE, "-batchmode", "-playtest", "-playtestPort", str(port), "-playtestOut", out_dir,
            "-playtestSeed", str(seed), "-logFile", os.path.join(out_dir, "player.log"), *extra]
    # detached: a copy outlives the command that started it (the organiser's shell call returns at once)
    flags = subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP
    try:
        return subprocess.Popen(args, creationflags=flags | subprocess.CREATE_BREAKAWAY_FROM_JOB,
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, stdin=subprocess.DEVNULL)
    except OSError:   # the parent's job does not allow breakaway
        return subprocess.Popen(args, creationflags=flags, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                stdin=subprocess.DEVNULL)


# ---------------------------------------------------------------- plan -> frames
def ms2f(ms):
    return int(round(ms * FPS / 1000.0))


def _num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return 0.0


def plan_to_step(plan, reaction_ms, min_turn_ms, held, dense=False):
    """Turns a player's plan into a game step. All times in the plan count from the last picture the player saw;
    nothing can happen before the reaction time (earlier presses move to it). Returns (cmd, new_held, notes)."""
    notes = []
    eff = ms2f(reaction_ms)
    look = plan.get("look_in_ms", min_turn_ms)
    try:
        look = float(look)
    except (TypeError, ValueError):
        look = min_turn_ms
    look = max(min_turn_ms, min(5000.0, look))
    frames = max(1, ms2f(look))
    ev = []
    held = set(held)

    def at(ms):
        try:
            ms = float(ms)
        except (TypeError, ValueError):
            ms = 0.0
        return max(eff, ms2f(ms))

    def btn(b):
        b = str(b).upper().strip()
        if b in ("START", "MENU", "☰"):
            b = "MENU"
        if b in ("BACK", "SELECT", "VIEW"):
            b = "VIEW"
        if b not in BUTTONS:
            notes.append(f"кнопки «{b}» на геймпаде нет")
            return None
        return b

    st = plan.get("stick")
    if isinstance(st, dict):
        ev.append({"f": eff, "kind": "stick", "x": float(st.get("x", 0)), "y": float(st.get("y", 0))})
    elif isinstance(st, (list, tuple)) and len(st) == 2:
        ev.append({"f": eff, "kind": "stick", "x": float(st[0]), "y": float(st[1])})
    changes = []
    for c in plan.get("stick_changes", []) or []:
        try:
            ms = float(c.get("at_ms", 0))
        except (TypeError, ValueError):
            ms = 0.0
        changes.append((ms, float(c.get("x", 0)), float(c.get("y", 0))))
    last = eff if st is not None else eff - 1
    for ms, x, y in sorted(changes):
        # stick moves planned sooner than the reaction keep their order, a frame apart, instead of overwriting each other
        f = max(at(ms), last + 1)
        ev.append({"f": f, "kind": "stick", "x": x, "y": y})
        last = f
    for b in plan.get("release", []) or []:
        b = btn(b)
        if b:
            ev.append({"f": eff, "kind": "up", "btn": b})
            held.discard(b)
    for b in plan.get("hold", []) or []:
        b = btn(b)
        if b:
            ev.append({"f": eff, "kind": "down", "btn": b})
            held.add(b)
    last_up = {}
    presses = []
    for p in plan.get("press", []) or []:
        b = btn(p.get("button", ""))
        if b:
            presses.append((at(p.get("at_ms", 0)), b, p))
    for f, b, p in sorted(presses, key=lambda x: x[0]):
        # two presses of one button moved onto the same moment by the reaction time stay two presses
        if f <= last_up.get(b, -1):
            f = last_up[b] + 1
        hold = p.get("hold_ms", 50)
        try:
            hold = float(hold)
        except (TypeError, ValueError):
            hold = 50.0
        dur = max(1, ms2f(max(17.0, hold)))
        if b in held:   # a held button must come up before it can be pressed again
            ev.append({"f": max(eff, f - 1), "kind": "up", "btn": b})
            held.discard(b)
            f = max(f, eff + 1)
        ev.append({"f": f, "kind": "down", "btn": b})
        ev.append({"f": f + dur, "kind": "up", "btn": b})
        last_up[b] = f + dur
    early = [p for p in (plan.get("press") or []) if _num(p.get("at_ms", 0)) < reaction_ms - 1] +             [c for c in (plan.get("stick_changes") or []) if _num(c.get("at_ms", 0)) < reaction_ms - 1]
    if len(early) > 1:
        notes.append(f"Часть плана была раньше, чем успевают руки (около {int(reaction_ms)} мс): она сработала в этот момент, по порядку.")
    ev.sort(key=lambda e: (e["f"], 0 if e["kind"] == "up" else 1))
    if dense:      # the feel tester sees every second frame of the turn (a longer turn: evenly, DENSE_MAX of them)
        every = max(2, -(-frames // DENSE_MAX))
        shots = [f for f in range(0, frames - 1, every)]
    else:
        shots = sorted({max(0, int(frames * k / 4)) for k in (1, 2, 3)} - {frames - 1})
    return {"cmd": "step", "frames": frames, "effective": eff, "events": ev, "shots": shots}, sorted(held), notes


# ---------------------------------------------------------------- what the player perceives
def _font(size):
    for f in ("C:/Windows/Fonts/arialbd.ttf", "C:/Windows/Fonts/arial.ttf"):
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default()


def _stamp(img, text, size):
    d = ImageDraw.Draw(img)
    f = _font(size)
    x0, y0, x1, y1 = d.textbbox((0, 0), text, font=f)
    w, h = x1 - x0 + 10, y1 - y0 + 8
    d.rectangle([img.width - w - 4, img.height - h - 4, img.width - 4, img.height - 4], fill=(0, 0, 0))
    d.text((img.width - w + 1, img.height - h - 4 - y0 + 4), text, font=f, fill=(255, 255, 255))


def tsec(frame):
    return f"{frame / FPS:.2f}".replace(".", ",") + " с"


DENSE_MAX = 20      # strip images are the costliest part of a feel session: 20 small frames at most
DENSE_SHOWN = 4      # more shots than the usual strip has: the turn was shot densely


def compose_dense(shots, out_dir, turn, cell=(256, 144), cols=5):
    """The feel tester's strip: every frame that was shot, small, in reading order, each with its time. The frames themselves are
    deleted by compose_images once the strip is made (a session would otherwise take gigabytes); the last one stays for `look`."""
    earlier = shots[:-1]
    # one window for the whole turn, around where the hero was during it (the eye follows him): at least half the screen
    # wide, wider when he travelled further, so his motion is read against a still frame
    w0, h0 = Image.open(shots[0]["path"]).size
    xs = [s.get("x", 0.5) * w0 for s in shots]; ys = [(1 - s.get("y", 0.5)) * h0 for s in shots]
    cw = min(w0, max(w0 // 2, max(xs) - min(xs) + w0 // 4, (max(ys) - min(ys) + h0 // 4) * w0 / h0))
    ch = cw * h0 / w0
    cx = min(max((max(xs) + min(xs)) / 2, cw / 2), w0 - cw / 2); cy = min(max((max(ys) + min(ys)) / 2, ch / 2), h0 - ch / 2)
    box = (int(cx - cw / 2), int(cy - ch / 2), int(cx + cw / 2), int(cy + ch / 2))
    rows = -(-len(earlier) // cols)
    strip = Image.new("RGB", (cell[0] * cols + 4 * (cols - 1), cell[1] * rows + 4 * (rows - 1)), (0, 0, 0))
    for i, s in enumerate(earlier):
        im = Image.open(s["path"]).convert("RGB").crop(box).resize(cell, Image.LANCZOS)
        _stamp(im, tsec(s["f"]), 15)
        strip.paste(im, ((i % cols) * (cell[0] + 4), (i // cols) * (cell[1] + 4)))
    p = os.path.join(out_dir, "obs", f"t{turn:04d}_strip.jpg")
    strip.save(p, quality=85)
    return p


def compose_images(shots, out_dir, turn, big=(960, 540), small=(320, 180), dense=False):
    """Last frame big (telegraphs must read), the three earlier frames of the turn small in one strip; each with its time."""
    shots = sorted(shots, key=lambda s: s["f"])
    if not shots:
        return []
    if dense:
        os.makedirs(os.path.join(out_dir, "obs"), exist_ok=True)
        strip = [compose_dense(shots, out_dir, turn)] if len(shots) > 1 else []
        img = Image.open(shots[-1]["path"]).convert("RGB").resize(big, Image.LANCZOS)
        _stamp(img, tsec(shots[-1]["f"]), 22)
        p = os.path.join(out_dir, "obs", f"t{turn:04d}_last.png")
        img.save(p)
        # nothing of the earlier turns is kept: the video has every frame, and a long session would take gigabytes
        keep = {shots[-1]["path"], p, *strip}
        for fd in (os.path.dirname(shots[-1]["path"]), os.path.join(out_dir, "obs")):
            for f in os.listdir(fd):
                if os.path.join(fd, f) not in keep:
                    os.remove(os.path.join(fd, f))
        return strip + [p]
    last = shots[-1]
    img = Image.open(last["path"]).convert("RGB").resize(big, Image.LANCZOS)
    _stamp(img, tsec(last["f"]), 22)
    os.makedirs(os.path.join(out_dir, "obs"), exist_ok=True)
    paths = []
    earlier = shots[:-1][-3:]
    if earlier:
        strip = Image.new("RGB", (small[0] * len(earlier) + 6 * (len(earlier) - 1), small[1]), (0, 0, 0))
        for i, s in enumerate(earlier):
            im = Image.open(s["path"]).convert("RGB").resize(small, Image.LANCZOS)
            _stamp(im, tsec(s["f"]), 16)
            strip.paste(im, (i * (small[0] + 6), 0))
        p = os.path.join(out_dir, "obs", f"t{turn:04d}_strip.png")
        strip.save(p)
        paths.append(p)
    p = os.path.join(out_dir, "obs", f"t{turn:04d}_last.png")
    img.save(p)
    paths.append(p)
    return paths


def describe_sounds(lines):
    """sounds.tsv lines -> words: what it sounds like, from where, how loud; repeats grouped."""
    out = []
    groups = []
    for ln in lines:
        p = ln.split("\t")
        if len(p) < 5:
            continue
        f, sid, vol, pan = int(p[0]), p[1], float(p[2]), float(p[4])
        desc = SOUNDS.get(sid, "непонятный звук")
        loud = "тихо" if vol < 0.2 else ("громко" if vol >= 0.45 else "")
        side = "слева" if pan < -0.15 else ("справа" if pan > 0.15 else "")
        key = (desc, loud, side)
        if groups and groups[-1][0] == key and f - groups[-1][2] < 40:
            groups[-1][2] = f
            groups[-1][3] += 1
        else:
            groups.append([key, f, f, 1])
    for (desc, loud, side), f0, f1, n in groups:
        extra = ", ".join(x for x in (loud, side) if x)
        s = f"{tsec(f0)}: {desc}" + (f" ({extra})" if extra else "")
        if n > 1:
            s += f" ×{n}"
        out.append(s)
    return out


def describe_rumble(lines):
    out = []
    for ln in lines:
        p = ln.split("\t")
        if len(p) < 4:
            continue
        f, low, high, dur = int(p[0]), float(p[1]), float(p[2]), float(p[3])
        power = max(low, high)
        strength = "слабая" if power < 0.35 else ("сильная" if power >= 0.7 else "заметная")
        length = "короткий толчок" if dur < 0.15 else "дрожь"
        feel = "глухая" if low > high else "резкая"
        out.append(f"{tsec(f)}: {strength} {feel} вибрация, {length}")
    return out


def observation_text(obs, turns_left, extra=()):
    lines = [f"Ход {obs['turn']}. Время игры {tsec(obs['frame'])}."]
    shots = sorted(obs.get("shots", []), key=lambda s: s["f"])
    if len(shots) > DENSE_SHOWN:
        step = shots[1]["f"] - shots[0]["f"]
        lines.append(f"Картинки: сначала полоса кадров этого хода по порядку, слева направо и сверху вниз: каждый {step}-й кадр игры "
                     f"(шаг {step * 1000 // FPS} мс, с {tsec(shots[0]['f'])}), на каждом его время, кадры приближены к герою; затем последний кадр крупно ("
                     + tsec(shots[-1]["f"]) + ").")
    elif len(shots) > 1:
        lines.append("Картинки: сначала полоска из более ранних кадров этого хода ("
                     + ", ".join(tsec(s["f"]) for s in shots[:-1][-3:]) + "), затем последний кадр крупно ("
                     + tsec(shots[-1]["f"]) + ").")
    elif shots:
        lines.append("Картинка: последний кадр (" + tsec(shots[-1]["f"]) + ").")
    snd = describe_sounds(obs.get("sounds", []))
    lines.append("Звуки за ход: " + ("; ".join(snd) if snd else "тишина, только фоновый гул") + ".")
    rum = describe_rumble(obs.get("rumble", []))
    lines.append("Вибрация геймпада: " + ("; ".join(rum) if rum else "нет") + ".")
    lines.extend(extra)
    lines.append(f"Осталось ходов: {turns_left}.")
    return "\n".join(lines)


# ---------------------------------------------------------------- sound track and video
_clip_cache = {}


def _clip(sid):
    if sid not in _clip_cache:
        p = os.path.join(SYNTH, sid + ".wav")
        if not os.path.exists(p):
            _clip_cache[sid] = None
        else:
            with wave.open(p, "rb") as w:
                n, ch, sr, sw = w.getnframes(), w.getnchannels(), w.getframerate(), w.getsampwidth()
                a = np.frombuffer(w.readframes(n), dtype=np.int16).astype(np.float32) / 32768.0
                if ch > 1:
                    a = a.reshape(-1, ch).mean(axis=1)
                _clip_cache[sid] = (a, sr)
    return _clip_cache[sid]


def build_audio(session_dir, frames, out_wav, sr=48000, ambient=0.55):
    """The game's sound rebuilt from its own log: each logged play at its frame, with its final volume, pitch and
    pan (Unity's stereo pan of a mono source), plus the cellar ambience loop. -batchmode has no audio output."""
    n = int(frames / FPS * sr) + sr
    mix = np.zeros((n, 2), dtype=np.float32)
    amb = _clip("ambient_cellar")
    if amb:
        a, asr = amb
        a = np.interp(np.arange(0, len(a), asr / sr), np.arange(len(a)), a)
        reps = np.tile(a, n // len(a) + 1)[:n] * ambient
        mix[:, 0] += reps
        mix[:, 1] += reps
    with open(os.path.join(session_dir, "sounds.tsv"), encoding="utf-8") as f:
        next(f)
        for ln in f:
            p = ln.rstrip("\n").split("\t")
            if len(p) < 5:
                continue
            f0, sid, vol, pitch, pan = int(p[0]), p[1], float(p[2]), float(p[3]), float(p[4])
            c = _clip(sid)
            if not c:
                continue
            a, csr = c
            step = csr / sr * pitch
            y = np.interp(np.arange(0, len(a) - 1, step), np.arange(len(a)), a) * vol
            start = int(f0 / FPS * sr)
            end = min(n, start + len(y))
            if end <= start:
                continue
            y = y[: end - start]
            mix[start:end, 0] += y * min(1.0, 1.0 - pan)
            mix[start:end, 1] += y * min(1.0, 1.0 + pan)
    mix = np.clip(mix, -1.0, 1.0)
    with wave.open(out_wav, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes((mix * 32767).astype(np.int16).tobytes())


# GamepadButton bits in input.tsv
PAD_BITS = {"UP": 0, "DOWN": 1, "LEFT": 2, "RIGHT": 3, "Y": 4, "B": 5, "A": 6, "X": 7, "LB": 10, "RB": 11, "MENU": 12, "VIEW": 13, "LT": 32, "RT": 33}
LAMPS = [("A", (70, 190, 90)), ("B", (220, 70, 60)), ("X", (70, 130, 230)), ("Y", (235, 200, 60)), ("LB", (200, 200, 200)), ("RB", (200, 200, 200)),
         ("LT", (200, 200, 200)), ("RT", (200, 200, 200)), ("UP", (200, 200, 200)), ("MENU", (200, 200, 200))]
ROLL = [("stick", None), ("A", (70, 190, 90)), ("X", (70, 130, 230)), ("Y", (235, 200, 60)), ("B", (220, 70, 60)), ("RT", (220, 70, 60)), ("LB", (200, 200, 200)), ("RB", (200, 200, 200)), ("LT", (200, 200, 200))]
BAR_H, ROLL_FRAMES, ROLL_PX = 120, 120, 4


def input_frames(session_dir, frames):
    """input.tsv (changes only) -> per frame: stick x, y and the button mask."""
    sx = np.zeros(frames, np.float32); sy = np.zeros(frames, np.float32); mask = np.zeros(frames, np.uint64)
    with open(os.path.join(session_dir, "input.tsv"), encoding="utf-8") as f:
        next(f)
        rows = [ln.split("\t") for ln in f if ln.strip()]
    for i, r in enumerate(rows):
        a = int(r[0]); b = int(rows[i + 1][0]) if i + 1 < len(rows) else frames
        if a >= frames:
            break
        sx[a:b] = float(r[1]); sy[a:b] = float(r[2]); mask[a:b] = np.uint64(int(r[3]))
    return sx, sy, mask


def input_bar(session_dir, frames, write, width=1280):
    """The reviewer's strip under the picture, as in fighting-game breakdowns: the stick, a lamp per button, the last two seconds
    of input as a piano roll (now is its right edge) and the game clock. Only the review video has it; the player never sees it.
    Calls write(bytes) with one RGBA frame of width x BAR_H per game frame."""
    sx, sy, mask = input_frames(session_dir, frames)
    bg = Image.new("RGBA", (width, BAR_H), (16, 14, 20, 255))
    d = ImageDraw.Draw(bg); f = _font(15); small = _font(11)
    cx, cy, R = 52, 60, 40
    d.ellipse([cx - R, cy - R, cx + R, cy + R], outline=(150, 150, 160), width=2)
    d.line([cx - R, cy, cx + R, cy], fill=(60, 60, 70)); d.line([cx, cy - R, cx, cy + R], fill=(60, 60, 70))
    lamp_at = {}
    for i, (name, col) in enumerate(LAMPS):
        x = 110 + (i % 5) * 62; y = 16 + (i // 5) * 50
        d.rounded_rectangle([x, y, x + 54, y + 36], 8, outline=(110, 110, 120), width=2)
        tw = d.textlength(name, font=f)
        d.text((x + 27 - tw / 2, y + 9), name, font=f, fill=(150, 150, 160))
        lamp_at[name] = (x, y, col)
    rx, rw, rh = 470, ROLL_FRAMES * ROLL_PX, 11
    for i, (name, _) in enumerate(ROLL):
        d.text((rx - 40, 5 + i * (rh + 1) - 1), name, font=small, fill=(150, 150, 160))
    d.rectangle([rx - 1, 4, rx + rw, 5 + len(ROLL) * (rh + 1)], outline=(70, 70, 80))
    d.text((rx + rw + 8, 4), "now", font=small, fill=(150, 150, 160))
    base = np.array(bg)
    digits = {}
    big = _font(30)
    for ch in "0123456789,":
        im = Image.new("RGBA", (20, 36), (16, 14, 20, 255)); ImageDraw.Draw(im).text((1, 0), ch, font=big, fill=(240, 235, 220)); digits[ch] = np.array(im)
    held = {n: ((mask >> np.uint64(b)) & np.uint64(1)).astype(bool) for n, b in PAD_BITS.items()}
    # the roll, one column per frame: the stick's row is blue-green for right, orange for left, brighter with up or down
    roll = np.zeros((len(ROLL) * (rh + 1), frames + ROLL_FRAMES, 4), np.uint8); roll[..., 3] = 255; roll[..., :3] = (16, 14, 20)
    for i, (name, col) in enumerate(ROLL):
        y0 = i * (rh + 1)
        if name == "stick":
            roll[y0:y0 + rh, ROLL_FRAMES:][:, sx > 0.3, :3] = (60, 200, 190)
            roll[y0:y0 + rh, ROLL_FRAMES:][:, sx < -0.3, :3] = (240, 150, 50)
            roll[y0:y0 + 3, ROLL_FRAMES:][:, sy > 0.5, :3] = (255, 255, 255)
            roll[y0 + rh - 3:y0 + rh, ROLL_FRAMES:][:, sy < -0.5, :3] = (255, 255, 255)
        else:
            roll[y0:y0 + rh, ROLL_FRAMES:][:, held[name], :3] = col
    for n in range(frames):
        img = base.copy()
        for name, (x, y, col) in lamp_at.items():
            if held[name][n]:
                img[y + 2:y + 35, x + 2:x + 53, :3] = col
        px, py = int(cx + sx[n] * (R - 6)), int(cy - sy[n] * (R - 6))
        img[py - 6:py + 7, px - 6:px + 7, :3] = (255, 240, 200) if abs(sx[n]) + abs(sy[n]) > 0.3 else (120, 120, 130)
        img[5:5 + roll.shape[0], rx:rx + rw] = np.repeat(roll[:, n + 1:n + 1 + ROLL_FRAMES], ROLL_PX, axis=1)
        for i, ch in enumerate(f"{n / FPS:7.2f}".replace(".", ",")):
            if ch != " ":
                img[60:96, rx + rw + 8 + i * 20:rx + rw + 28 + i * 20] = digits[ch]
        write(img.tobytes())


def review_video(session_dir):
    """session.mp4 with the input bar under the picture -> review.mp4 (1280x816). What the video reviewer watches."""
    v = os.path.join(session_dir, "video_only.mp4")
    a = os.path.join(session_dir, "audio.wav")
    with open(os.path.join(session_dir, "end_frame.txt")) as f:
        frames = int(f.read().strip())
    o = os.path.join(session_dir, "review.mp4")
    p = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-i", v, "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"1280x{BAR_H}", "-r", str(FPS),
                          "-i", "-", "-i", a, "-filter_complex", "[1:v]format=yuv420p[b];[0:v][b]vstack=inputs=2[v]", "-map", "[v]", "-map", "2:a",
                          "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "160k", "-shortest", o],
                         stdin=subprocess.PIPE)
    input_bar(session_dir, frames, p.stdin.write)
    p.stdin.close()
    if p.wait() != 0:
        raise RuntimeError("ffmpeg failed on the review video")
    return o


def mux(session_dir):
    """video_only.mp4 + the rebuilt track -> session.mp4 (real game time, 60 fps, 1280x720, with sound)."""
    v = os.path.join(session_dir, "video_only.mp4")
    if not os.path.exists(v):
        return None
    with open(os.path.join(session_dir, "end_frame.txt")) as f:
        frames = int(f.read().strip())
    a = os.path.join(session_dir, "audio.wav")
    build_audio(session_dir, frames, a)
    o = os.path.join(session_dir, "session.mp4")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", v, "-i", a, "-c:v", "copy", "-c:a", "aac", "-b:a", "160k",
                    "-shortest", o], check=True)
    return o
