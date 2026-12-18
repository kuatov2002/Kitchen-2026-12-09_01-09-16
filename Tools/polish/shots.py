"""Game frames of every biome, the field kitchen and the tavern for the reviewer (the look against the art direction's refs):
  python Tools/polish/shots.py <out dir>     # 3 frames a biome: rooms 2, 5 and 9 of seed 21, Tim standing at the entry"""
import os
import shutil
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'playtest'))
import stand  # noqa: E402

PORT = 9191


def main(out):
    d = os.path.join(stand.ROOT, 'Temp', 'shots')
    shutil.rmtree(d, ignore_errors=True)
    stand.launch_copy(d, PORT, 21, extra=('-playtestNoVideo',))
    stand.send(PORT, {'cmd': 'look'}, timeout=180)
    os.makedirs(out, exist_ok=True)

    def dev(a): return stand.send(PORT, {'cmd': 'dev', 'arg': a})

    def shot(name, frames=40):
        obs = stand.send(PORT, {'cmd': 'step', 'frames': frames, 'effective': 0, 'events': [], 'shots': []})
        p = max(obs['shots'], key=lambda s: s['f'])['path']
        shutil.copy(p, os.path.join(out, name + '.png'))
    for b in ['cellar', 'bakery', 'mine', 'pantry', 'garden', 'king']:
        dev(f'level {b} 21')
        for r in (2, 5, 9):
            dev(f'room {r}'); shot(f'{b}_{r}')
    dev('guests'); shot('tavern', 120)
    try:
        stand.send(PORT, {'cmd': 'finish'}, timeout=30, tries=1)
    except (ConnectionError, OSError):
        pass


if __name__ == '__main__':
    main(sys.argv[1])
