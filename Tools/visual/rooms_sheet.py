"""A sheet with every room template of a biome as the game draws it: levels of many seeds are built in a copy of the stand, Tim is put at
the entry of each room not shot yet, a frame is taken there.

  python Tools/visual/rooms_sheet.py Recordings/visual/round-22/rooms [--biome cellar --seeds 1-60]
→ <dir>/<template>.png and <dir>/sheet_<n>.png (contact sheets of 20)."""
import argparse
import glob
import json
import os
import re
import shutil
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'levels')); sys.path.insert(0, os.path.join(HERE, '..', 'playtest'))
import run  # noqa: E402
import stand  # noqa: E402


def templates(biome):
    text = open(os.path.join(stand.ROOT, 'Assets', 'Game', 'Data', 'Rooms', biome + '.txt'), encoding='utf-8').read()
    return re.findall(r'^== (\S+)', text, re.M)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('out'); ap.add_argument('--biome', default='cellar'); ap.add_argument('--seeds', default='1-80'); ap.add_argument('--port', type=int, default=9320)
    a = ap.parse_args(); os.makedirs(a.out, exist_ok=True)
    want = set(templates(a.biome)); done = {os.path.basename(p)[:-4] for p in glob.glob(os.path.join(a.out, '*.png')) if not os.path.basename(p).startswith('sheet_')}
    c = run.Copy(a.port, video=True, size='1920x1080')
    try:
        for s in run.seeds(a.seeds):
            if want <= done: break
            c.build(a.biome, s)
            m = json.load(open(os.path.join(c.dir, 'map.json')))
            for i, r in enumerate(m['rooms']):
                name = r['name'].rstrip('~')
                if name in done or name not in want: continue
                c.dev(f'room {i}')
                rep = stand.send(c.port, {'cmd': 'step', 'frames': 45, 'events': [], 'shots': [44]}, timeout=600)
                c.frame = rep['frame'] + 1
                shots = rep.get('shots', [])
                if shots: shutil.copy(shots[-1]['path'], os.path.join(a.out, name + '.png')); done.add(name)
            print(f'seed {s}: {len(done)} of {len(want)}', flush=True)
    finally:
        c.close()
    names = sorted(done)
    for k in range(0, len(names), 20):
        sheet = Image.new('RGB', (480 * 5, 290 * 4), (20, 16, 30)); d = ImageDraw.Draw(sheet)
        for j, n in enumerate(names[k:k + 20]):
            im = Image.open(os.path.join(a.out, n + '.png')).convert('RGB').resize((480, 270))
            sheet.paste(im, ((j % 5) * 480, (j // 5) * 290)); d.text(((j % 5) * 480 + 4, (j // 5) * 290 + 272), n, fill=(230, 220, 250))
        sheet.save(os.path.join(a.out, f'sheet_{k // 20 + 1}.png'))
    print(f'{len(done)} of {len(want)} templates; missing: {sorted(want - done)}')


if __name__ == '__main__':
    main()
