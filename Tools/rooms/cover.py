"""How much of a room the way through it shows: for every combat room, the share of beast places within reach of the way from its
door in to its door on (the way Tim really takes). A low share means a wing nobody walks through. python Tools/rooms/cover.py cellar"""
import heapq
import sys

from check import Cells, load

FOES = set('estmyrdfokgnqxiwuc') - set('c')


def way(c, a, goals):
    best, q, frm = {a: 0}, [(0, a)], {}
    while q:
        t, p = heapq.heappop(q)
        if p in goals:
            out = [p]
            while p in frm: p = frm[p]; out.append(p)
            return out
        if t > best[p]: continue
        for to, top in c.moves(*p):
            if not to: continue
            n = t + abs(to[0] - p[0]) + (top - p[1]) * 1.5 + max(0, top - to[1]) * 0.4
            if n < best.get(to, 1e9): best[to] = n; frm[to] = p; heapq.heappush(q, (n, to))
    return None


def cover(head, rows):
    c = Cells(rows); h, w = c.h, c.w
    doors = {}
    for y in range(h):
        for x in range(w):
            ch = c.at(x, y)
            if ch in '[]': doors.setdefault(ch, []).append((x, y))
    if '[' not in doors or ']' not in doors: return None
    def inside(p): x, y = p; return (min(max(x, 1), w - 2), min(max(y, 1), h - 2) if y > 0 else 2)
    a = c.land(*inside(min(doors['['])))
    goals = {g for g in c.reach(*a) if any(abs(g[0] - min(max(dx, 1), w - 2)) <= 1 and abs(g[1] - dy) <= 2 for dx, dy in doors[']'])}
    if not a or not goals: return None
    path = way(c, a, goals)
    if not path: return None
    foes = [(x, y) for y in range(h) for x in range(w) if c.at(x, y) in FOES]
    if not foes: return None
    seen = sum(1 for fx, fy in foes if any(abs(fx - px) <= 5 and abs(fy - py) <= 3 for px, py in path))
    return seen / len(foes), len(foes), len(path)


if __name__ == '__main__':
    for b in sys.argv[1:]:
        res = []
        for head, rows in load(f'Assets/Game/Data/Rooms/{b}.txt'):
            if ' Combat' not in head and ' Climb' not in head: continue
            r = cover(head, rows); mirrored = cover(head, [row[::-1].translate(str.maketrans('[]', '][')) for row in rows]) if 'oneway' not in head else None
            for tag, v in (('', r), ('~', mirrored)):
                if v: res.append((v[0], head.split()[1] + tag, v[1], v[2]))
        for share, name, n, length in sorted(res)[:15]: print(f'{share:.0%} of {n} beasts by the way ({length} steps): {name}')
