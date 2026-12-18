"""More places for beasts in a biome's rooms (the level takes only as many as the way asks for):
  python Tools/rooms/densify.py mine [--gap 6] [--dry]
A free standing cell gets an 'e' when no other beast's place or thing is within --gap cells, it is 4+ cells from any door,
not in water or on a ladder, and the room check (check.py) still passes with it."""
import argparse
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import check  # noqa: E402

ROOMS = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Game', 'Data', 'Rooms')
SPECIES = set('ekmntqrsuwxyzdfghiopE')


def densify(rows, gap):
    c = check.Cells(rows); h, w = c.h, c.w
    g = [list(r) for r in rows]
    def at(x, y): return g[h - 1 - y][x]
    marks = [(x, y) for x in range(w) for y in range(h) if at(x, y).isalpha() and at(x, y) not in 'DSL']
    doors = [(x, y) for x in range(w) for y in range(h) if at(x, y) in 'D[]']
    added = 0
    for y in range(2, h - 2):
        for x in range(2, w - 2):
            if at(x, y) != '.' or at(x, y + 1) != '.' or not c.stand(x, y) or c.water(x, y) or c.water(x, y - 1): continue
            if any(abs(mx - x) + abs(my - y) < gap for mx, my in marks): continue
            if any(abs(dx - x) < 5 and abs(dy - y) < 5 for dx, dy in doors): continue
            if sum(1 for k in range(-2, 3) if c.shelf(x, y - 1 - 2 * abs(k)) and abs(k) <= 1) >= 3: continue      # a ladder
            g[h - 1 - y][x] = 'e'; marks.append((x, y)); added += 1
    return [''.join(r) for r in g], added


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('biome'); ap.add_argument('--gap', type=int, default=6); ap.add_argument('--dry', action='store_true')
    a = ap.parse_args()
    path = os.path.join(ROOMS, a.biome + '.txt')
    lines = open(path, encoding='utf-8').read().split('\n')
    out, i, total = [], 0, 0
    while i < len(lines):
        l = lines[i]
        if not l.startswith('== ') or ' Boss' in l:
            out.append(l); i += 1; continue
        head = l; i += 1; rows = []
        while i < len(lines) and lines[i] and not lines[i].startswith('=='): rows.append(lines[i]); i += 1
        name = head.split()[1]
        if any(t in head for t in (' Start', ' Exit', ' Campfire', ' Shop', ' Event', ' Treasure', ' Secret', ' Timed', ' Cursed', ' Key', ' Intro')):
            out += [head] + rows; continue
        new, n = densify(rows, a.gap)
        if n and not check.check(name, new)[1]:
            rows = new; total += n
        out += [head] + rows
    print(f'{a.biome}: +{total} places')
    if not a.dry:
        open(path, 'w', encoding='utf-8', newline='\n').write('\n'.join(out))


if __name__ == '__main__':
    main()
