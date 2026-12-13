"""Levels for review: builds them in the stand's copy of the game, draws maps, checks, films fly-throughs.

  python Tools/levels/run.py maps  --biome cellar --seeds 1,2,3 --out Recordings/levels/cellar/it1     # map.json, map.png, checks
  python Tools/levels/run.py check --biome cellar --seeds 1-40                                        # checks only
  python Tools/levels/run.py film  --biome cellar --seeds 1,2,3 --out …                                # maps and videos
  --visual: for the look of a biome (Tools/visual): 1920×1080, no room labels, Tim carried at --slow of his running speed.
  --first: the teaching graph of the first run.   Rooms and graphs come from Assets/Game/Data/Rooms: no new build is needed for them."""
import argparse
import json
import os
import shutil
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(HERE, '..', 'playtest'))
import stand  # noqa: E402
from draw import draw  # noqa: E402
from level import Level  # noqa: E402

ROOT = stand.ROOT
TMP = os.path.join(ROOT, 'Temp', 'levels')


class Copy:
    """One copy of the game, standing between levels."""
    def __init__(self, port, video=False, size=''):
        self.port, self.dir = port, os.path.join(TMP, str(port))
        shutil.rmtree(self.dir, ignore_errors=True)
        self.proc = stand.launch_copy(self.dir, port, 1, extra=(() if video else ('-playtestNoVideo',)) + (('-playtestSize', size) if size else ()))
        self.frame = self.step(2)

    def step(self, frames): self.frame = stand.send(self.port, {'cmd': 'step', 'frames': frames, 'events': []}, timeout=1800)['frame'] + 1; return self.frame
    def dev(self, arg):
        r = stand.send(self.port, {'cmd': 'dev', 'arg': arg}, timeout=600)
        if 'ok' not in r: raise RuntimeError(f'{arg}: {r}')
        return r['ok']

    def build(self, biome, seed, first=False, rooms=''):
        self.dev(f'rooms-from {biome} {os.path.abspath(rooms) if rooms else os.path.join(ROOT, "Assets", "Game", "Data", "Rooms", biome + ".txt")}')
        self.dev(f'level {biome} {seed}' + (' first' if first else ''))
        return os.path.join(self.dir, 'map.json')

    def close(self):
        try: stand.send(self.port, {'cmd': 'finish'}, timeout=300, tries=2)
        except (ConnectionError, OSError): pass
        try: self.proc.wait(60)
        except subprocess.TimeoutExpired: self.proc.kill()      # a copy left standing holds the build and the next one cannot be made


def name(seed, first): return ('first' if first else 'seed') + str(seed)


def maps(a, seeds, port=9300):
    c = Copy(port); out = []
    try: return maps_in(c, a, seeds, out)
    finally: c.close()


def maps_in(c, a, seeds, out):
    for s in seeds:
        f = c.build(a.biome, s, a.first, a.rooms)
        if a.out:
            d = os.path.join(a.out, name(s, a.first)); os.makedirs(d, exist_ok=True); shutil.copy(f, os.path.join(d, 'map.json')); f = os.path.join(d, 'map.json')
        l = Level(f); bad = l.check(); out.append((s, l.stats(), bad))
        if a.out: draw(l, os.path.join(d, 'map.png'))
    return out


def stamp(t): return f'{int(t // 3600)}:{int(t % 3600 // 60):02d}:{t % 60:05.2f}'


def film(a, seeds, port):
    """One copy films several seeds in a row; each flight is cut out of its recording and gets room names burnt in."""
    c = Copy(port, video=True, size='1920x1080' if a.visual else ''); cuts = []
    try: film_in(c, a, seeds, cuts)
    finally: c.close()
    cut(c, cuts, a.visual)


def film_in(c, a, seeds, cuts):
    for s in seeds:
        d = os.path.join(a.out, name(s, a.first)); os.makedirs(d, exist_ok=True)
        shutil.copy(c.build(a.biome, s, a.first), os.path.join(d, 'map.json'))
        l = Level(os.path.join(d, 'map.json')); draw(l, os.path.join(d, 'map.png'))
        keys = [(k[0] / a.slow, *k[1:]) for k in l.timed(l.route())] if a.visual else l.timed(l.route()); path = os.path.join(c.dir, f'{s}.txt')
        open(path, 'w').write('\n'.join(f'{k[0]:.3f} {k[1]:.2f} {k[2]:.2f}' for k in keys))
        if a.visual: shutil.copy(path, os.path.join(d, 'keys.txt'))
        c.dev(f'tour {path}'); c.step(20); fr = c.frame
        c.step(int(keys[-1][0] * 60) + 30); cuts.append((d, l, keys, fr / 60, c.frame / 60))
        print(a.biome, s, l.stats(), l.check(), f'{keys[-1][0]:.0f} s', flush=True)


def cut(c, cuts, visual=False):
    for d, l, keys, t0, t1 in cuts:
        if visual:      # the look itself: full size, nothing written over it
            subprocess.run(['ffmpeg', '-y', '-v', 'error', '-ss', f'{t0 - 0.33:.3f}', '-t', f'{t1 - t0:.3f}', '-i', os.path.join(c.dir, 'video_only.mp4'),
                            '-vf', 'fps=30', '-c:v', 'libx264', '-preset', 'medium', '-crf', '20', '-pix_fmt', 'yuv420p', '-an', os.path.abspath(os.path.join(d, 'tour.mp4'))], check=True, cwd=c.dir)
            continue
        # the label: the room the frame is in, and what is being done there
        rows, last = [], None
        for t, x, y, room, kind in keys:
            r = next((r for r in l.rooms if r['rect'][0] <= x < r['rect'][0] + r['rect'][2] and r['rect'][1] <= y < r['rect'][1] + r['rect'][3]), l.by[room])
            lab = f"#{r['id']} {r['type']} {r['name'].rstrip('~')}" + ('' if r['main'] else ' (side branch)') + (' >> hurrying back' if kind == 'back' else '')
            if lab != last: rows.append([t, lab]); last = lab
        ass = os.path.join(c.dir, 'label.ass')
        with open(ass, 'w', encoding='utf-8') as f:
            f.write('[Script Info]\nPlayResX: 1280\nPlayResY: 720\n[V4+ Styles]\nFormat: Name,Fontname,Fontsize,PrimaryColour,BackColour,Bold,BorderStyle,Outline,Shadow,Alignment,MarginL,MarginR,MarginV\n'
                    'Style: L,Arial,26,&H00FFFFFF,&H00000000,1,3,2,0,7,12,12,10\n[Events]\nFormat: Start,End,Style,Text\n')
            for (t, lab), nxt in zip(rows, rows[1:] + [[t1 - t0, '']]): f.write(f'Dialogue: {stamp(t + 0.33 if t else 0)},{stamp(nxt[0] + 0.33)},L,{lab}\n')
        subprocess.run(['ffmpeg', '-y', '-v', 'error', '-ss', f'{t0 - 0.33:.3f}', '-t', f'{t1 - t0:.3f}', '-i', os.path.join(c.dir, 'video_only.mp4'),
                        '-vf', "fps=30,scale=960:540,ass=label.ass", '-c:v', 'libx264', '-preset', 'medium', '-crf', '27', '-an', os.path.abspath(os.path.join(d, 'tour.mp4'))], check=True, cwd=c.dir)
    os.remove(os.path.join(c.dir, 'video_only.mp4'))


def seeds(s):
    out = []
    for p in s.split(','):
        a, _, b = p.partition('-'); out += range(int(a), int(b or a) + 1)
    return out


if __name__ == '__main__':
    ap = argparse.ArgumentParser(); ap.add_argument('cmd', choices=['maps', 'check', 'film']); ap.add_argument('--biome', required=True)
    ap.add_argument('--seeds', required=True); ap.add_argument('--out', default=''); ap.add_argument('--first', action='store_true'); ap.add_argument('--copies', type=int, default=2); ap.add_argument('--port', type=int, default=9300); ap.add_argument('--rooms', default='', help='another room file, for maps of an older state'); ap.add_argument('--visual', action='store_true'); ap.add_argument('--slow', type=float, default=0.6); ap.add_argument('--look', default='', help='letters of a look variant (KITCHEN_LOOK) for paired comparisons')
    a = ap.parse_args(); ss = seeds(a.seeds)
    if a.look: os.environ['KITCHEN_LOOK'] = a.look      # the copies inherit it
    if a.cmd == 'film':
        n = min(a.copies, len(ss))
        with ThreadPoolExecutor(n) as ex: list(ex.map(lambda i: film(a, ss[i::n], a.port + i), range(n)))
    else:
        bad = 0
        for s, st, b in maps(a, ss, a.port):
            bad += bool(b)
            if b or a.cmd == 'maps': print(s, st, '; '.join(b))
        print(f'{a.biome}: {len(ss) - bad} of {len(ss)} seeds pass')
