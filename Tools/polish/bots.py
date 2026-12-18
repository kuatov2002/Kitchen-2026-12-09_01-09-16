"""Run bots on the stand build (Assets/Game/Scripts/Playtest/RunBot.cs): many whole runs at once, no drawing, then a summary.

  python Tools/polish/bots.py balance --name base --profiles masher,reader,master,cautious --seeds 1-8
  python Tools/polish/bots.py balance --name series --profiles reader --seeds 1-4 --runs 8          # series: the meta piles up
  python Tools/polish/bots.py balance --name forced --profiles reader --seeds 1-6 --picks forced --force chili_strike
  python Tools/polish/bots.py crawl --name crawl --seeds 1-20
  python Tools/polish/bots.py summary Recordings/polish/balance/<name>
Each job is one copy of the game with its own folder: cfg.json, runs.jsonl (one line per run), player.log, deaths/ (frames)."""
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys
import time
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "playtest"))
import stand  # noqa: E402

OUT = os.path.join(stand.ROOT, "Recordings", "polish", "balance")


def seeds(s):
    out = []
    for part in s.split(","):
        a, _, b = part.partition("-")
        out += list(range(int(a), int(b or a) + 1))
    return out


def job(d, seed, cfg, minutes, exe):
    os.makedirs(d, exist_ok=True)
    with open(os.path.join(d, "cfg.json"), "w", encoding="utf-8") as f:
        json.dump(cfg, f)
    args = [exe, "-batchmode", "-playtest", "-playtestBot", os.path.join(d, "cfg.json"), "-playtestOut", d,
            "-playtestSeed", str(seed), "-logFile", os.path.join(d, "player.log")]
    args.append("-playtestNoVideo")      # frames for the reviewer are kept by the bot itself, never a whole video
    if not cfg.get("deathFrames") and not cfg.get("film") and not cfg.get("firsts"):
        args.append("-nographics")      # nothing is drawn: no video memory, many copies at once
    t0 = time.time()
    p = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        p.wait(timeout=minutes * 60)
    except subprocess.TimeoutExpired:
        p.kill()
    return d, round(time.time() - t0)


def launch(name, jobs, parallel, minutes):
    root = os.path.join(OUT, name)
    shutil.rmtree(root, ignore_errors=True)
    os.makedirs(root)
    # the bots play on their own copy of the stand build: the stand can be rebuilt while they run
    copy = os.path.join(stand.ROOT, "Builds", "Bots", name)
    shutil.rmtree(copy, ignore_errors=True)
    shutil.copytree(os.path.dirname(stand.EXE), copy)
    exe = os.path.join(copy, os.path.basename(stand.EXE))
    try:
        with ThreadPoolExecutor(parallel) as ex:
            futs = [ex.submit(job, os.path.join(root, f"{label}_s{seed}"), seed, cfg, minutes, exe) for label, seed, cfg in jobs]
            for f in futs:
                d, secs = f.result()
                print(f"{os.path.basename(d)}: {secs} s", flush=True)
    finally:
        shutil.rmtree(copy, ignore_errors=True)
    summary(root)
    return root


def load(root):
    runs = []
    for p in sorted(glob.glob(os.path.join(root, "*", "runs.jsonl"))):
        job_name = os.path.basename(os.path.dirname(p))
        text = open(p, encoding="utf-8").read()
        # one run a line; an error message with a line break in it (older builds) is glued back
        for i, chunk in enumerate(c for c in ("\n" + text).split('\n{"run":') if c.strip()):
            r = json.loads('{"run":' + chunk.replace("\n", " "), strict=False); r["job"] = job_name; r["index"] = i + 1; runs.append(r)
    return runs


def pct(a, b):
    return f"{100 * a / b:.0f}%" if b else "—"


def summary(root):
    runs = load(root)
    L = [f"# Сводка ботов: {os.path.basename(root)}", "", f"Забегов: {len(runs)}.", ""]
    if not runs:
        open(os.path.join(root, "summary.md"), "w", encoding="utf-8").write("\n".join(L + ["Нет забегов: смотри player.log в папках."]))
        return
    by = defaultdict(list)
    for r in runs:
        by[r["profile"]].append(r)
    L += ["## Итог по профилям", "", "| профиль | забегов | побед | ср. длина, мин | где кончились (топ) |", "|---|---|---|---|---|"]
    for prof, rs in by.items():
        wins = sum(r["win"] for r in rs)
        ends = Counter(("победа" if r["win"] else r["where"]) for r in rs).most_common(5)
        mins = sum(r["minutes"] for r in rs) / len(rs)
        L.append(f"| {prof} | {len(rs)} | {wins} ({pct(wins, len(rs))}) | {mins:.1f} | {', '.join(f'{k} {v}' for k, v in ends)} |")
    L += ["", "## Чем убит бот (последний удар)", ""]
    for prof, rs in by.items():
        c = Counter(r["killed_by"] for r in rs if r["killed_by"])
        L.append(f"- {prof}: " + (", ".join(f"{k} {v}" for k, v in c.most_common(8)) or "—"))
    L += ["", "## Кто снимает больше всего здоровья (сумма урона по Тиму)", ""]
    for prof, rs in by.items():
        c = Counter()
        for r in rs:
            for k, v in r["taken_by"].items():
                c[k] += v
        tot = sum(c.values()) or 1
        L.append(f"- {prof}: " + ", ".join(f"{k} {100 * v / tot:.0f}%" for k, v in c.most_common(8)))
    L += ["", "## Биомы и боссы", "", "| профиль | биом | проходов | ср. время боя, с | ср. путь, с |", "|---|---|---|---|---|"]
    for prof, rs in by.items():
        agg = defaultdict(list)
        for r in rs:
            for b in r["biomes"]:
                agg[b["biome"]].append(b)
        for b, xs in agg.items():
            L.append(f"| {prof} | {b} | {len(xs)} | {sum(x['seconds'] for x in xs) / len(xs):.0f} | {sum(x['travel'] for x in xs) / len(xs):.0f} |")
    L += ["", "| профиль | босс | боёв | побед | ср. длина, с | ср. фазы, с |", "|---|---|---|---|---|---|"]
    for prof, rs in by.items():
        agg = defaultdict(list)
        for r in rs:
            for b in r["bosses"]:
                agg[b["boss"]].append(b)
        for b, xs in agg.items():
            ph = defaultdict(list)
            for x in xs:
                for i, s in enumerate(x["phases"]):
                    ph[i].append(s)
            L.append(f"| {prof} | {b} | {len(xs)} | {sum(x['won'] for x in xs)} | {sum(x['seconds'] for x in xs) / len(xs):.0f} | "
                     + " / ".join(f"{sum(v) / len(v):.0f}" for _, v in sorted(ph.items())) + " |")
    series = defaultdict(list)
    for r in runs:
        series[r["job"]].append(r)
    if any(len(v) > 1 for v in series.values()):
        L += ["", "## Серии (мета копится)", "", "| серия | первая победа на забеге | забегов | рецептов / улучшений в конце |", "|---|---|---|---|"]
        for j, rs in series.items():
            first = next((r["index"] for r in rs if r["win"]), None)
            L.append(f"| {j} | {first or 'нет'} | {len(rs)} | {rs[-1]['meta']['recipes']} / {rs[-1]['meta']['upgrades']} |")
        L += ["", "Темп разблокировок (рецепты / улучшения / оружие после каждого забега):", ""]
        for j, rs in series.items():
            L.append(f"- {j}: " + " · ".join(f"{r['meta']['recipes']}/{r['meta']['upgrades']}/{r['meta']['weapons']}" for r in rs))
    L += ["", "## Выбор и победы по блюдам, оружию и аспектам", "", "| что | взято в забегах | доля побед с ним |", "|---|---|---|"]
    took, won = Counter(), Counter()
    for r in runs:
        items = {d.split(":")[0].replace("(forced)", "") for d in r["dishes"]} | {"оружие " + r["weapon"]} | ({"аспект " + r["weapon"] + "/" + r["aspect"]} if r["aspect"] else set())
        for it in items:
            took[it] += 1; won[it] += r["win"]
    for it, n in took.most_common():
        L.append(f"| {it} | {n} ({pct(n, len(runs))}) | {pct(won[it], n)} |")
    L += ["", "## Провизия", ""]
    for prof, rs in by.items():
        L.append(f"- {prof}: собрано в забеге {sum(r['provision_in'] for r in rs) / len(rs):.0f}, потрачено {sum(r['provision_spent'] for r in rs) / len(rs):.0f}, принесено домой {sum(r['home'] for r in rs) / len(rs):.0f} (среднее за забег)")
    bad = [r for r in runs if r["errors"] or r["stuck"] or r["notes"] or r["end"].startswith(("stuck", "timeout"))]
    L += ["", "## Поломки", "", f"Перенос к недоступному врагу (assists): в среднем {sum(r['assists'] for r in runs) / len(runs):.1f} за забег.", ""]
    for r in bad[:40]:
        L.append(f"- {r['job']} #{r['index']}: end={r['end']} stuck={r['stuck'][:5]} notes={r['notes'][:5]} errors={r['errors'][:3]}")
    if not bad:
        L.append("Нет.")
    open(os.path.join(root, "summary.md"), "w", encoding="utf-8").write("\n".join(L) + "\n")
    print(os.path.join(root, "summary.md"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("cmd", choices=["balance", "crawl", "summary"])
    ap.add_argument("dir", nargs="?")
    ap.add_argument("--name", default="run")
    ap.add_argument("--profiles", default="reader")
    ap.add_argument("--seeds", default="1")
    ap.add_argument("--runs", type=int, default=1)
    ap.add_argument("--picks", default="random")
    ap.add_argument("--force", default="")
    ap.add_argument("--weapon", default="random", help="random: a random owned weapon each run; \"\": the tavern's choice")
    ap.add_argument("--frames", action="store_true", help="keep the frames before each death")
    ap.add_argument("--film", action="store_true", help="up to 10 frames of every place (strips for the critic)")
    ap.add_argument("--firsts", action="store_true", help="3 s around the first time of each thing (the newcomer's review)")
    ap.add_argument("--parallel", type=int, default=4)
    ap.add_argument("--minutes", type=float, default=40, help="wall-clock limit per job")
    a = ap.parse_args()
    if a.cmd == "summary":
        summary(a.dir); return
    jobs = []
    for prof in a.profiles.split(","):
        for s in seeds(a.seeds):
            cfg = {"profile": prof, "picks": a.picks, "force": [x for x in a.force.split(",") if x], "runs": a.runs,
                   "crawler": a.cmd == "crawl", "deathFrames": a.frames, "film": a.film, "firsts": a.firsts, "weapon": a.weapon, "newGame": True}
            jobs.append((("crawl" if a.cmd == "crawl" else prof), s, cfg))
    launch(a.name, jobs, a.parallel, a.minutes)


if __name__ == "__main__":
    main()
