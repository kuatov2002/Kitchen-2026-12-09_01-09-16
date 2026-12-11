"""Checks hand-made rooms (Assets/Game/Data/Rooms/*.txt) the way LevelTests does, in a second: equal rows, doors, and that every
door reaches every other door and everything in the room. python Tools/rooms/check.py [file ...]   --fix pads short rows,
--mend hangs three-cell shelves where a room cannot be crossed: the one that helps most, up to six."""
import glob
import sys
from collections import deque

ROOT = 'Assets/Game/Data/Rooms/'


def load(path, fix=False):
    rooms, cur, head = [], None, []
    for line in open(path, encoding='utf-8').read().split('\n'):
        s = line.rstrip()
        if s.startswith('=='):
            cur = [s, []]; rooms.append(cur)
        elif s.startswith('//'):
            (head if cur is None else cur[1]).append(s) if cur is None else None
        elif s and cur: cur[1].append(s)
    for r in rooms:
        ws = [len(x) for x in r[1]]
        w = max(set(ws), key=ws.count)
        for i, x in enumerate(r[1]):
            if len(x) == w: continue
            print(f'{path}: {r[0]} row {i}: {len(x)} instead of {w}')
            if fix: r[1][i] = (x[:w - 1] + x[-1]) if len(x) > w else x[:-1] + '.' * (w - len(x)) + x[-1]
    if fix:
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            f.write('\n'.join(head) + '\n' + '\n\n'.join('\n'.join([r[0]] + r[1]) for r in rooms) + '\n')
    return rooms


def check(name, rows):
    h, w = len(rows), len(rows[0])
    at = lambda x, y: '#' if x < 0 or y < 0 or x >= w or y >= h else rows[h - 1 - y][x]   # `rows` is replaced below
    solid = lambda x, y: at(x, y) in '#DS*'
    shelf = lambda x, y: at(x, y) in '-=<>_%"+'
    water = lambda x, y: at(x, y) in '~{}'      # a bog (;) is waded along its stone floor
    free = lambda x, y: not solid(x, y) and not solid(x, y + 1)
    stand = lambda x, y: free(x, y) and (solid(x, y - 1) or shelf(x, y - 1) or water(x, y))

    def ladder(at0):
        out, y = [], h - 2
        while y > 1 and solid(at0 + 1, y): y -= 1
        while y > 1:
            out.append(y); s = y - 1
            while s > 0 and not solid(at0 + 1, s) and not shelf(at0 + 1, s): s -= 1
            if y - s <= 2: break
            y -= 2
        return out

    def reach(sx, sy):
        seen, q = set(), deque()

        def land(x, y):
            while y > 0 and not stand(x, y):
                if solid(x, y): return
                y -= 1
            if stand(x, y) and (x, y) not in seen: seen.add((x, y)); q.append((x, y))
        land(sx, sy)
        while q:
            x, y = q.popleft()
            if shelf(x, y - 1) and not solid(x, y - 2): land(x, y - 1)
            if any(at(x + k, y) in '(|' for k in (-1, 0, 1)):      # a bud throws one up six, a tray rides up four and a jump goes on
                for up in range(1, 6):
                    if not free(x, y + up): break
                    for d in (-1, 1):
                        for far in (0, 1, 2, 3):
                            if any(not free(x + d * k, y + up) for k in range(1, far + 1)): break
                            if stand(x + d * far, y + up): land(x + d * far, y + up)
            for d in (-1, 1):
                if free(x + d, y): land(x + d, y)
                for up in (1, 2, 3):
                    if any(solid(x, y + k) or solid(x, y + k + 1) for k in range(1, up + 1)): break
                    for far in (0, 1, 2):
                        tx, ty = x + d * far, y + up
                        if any(not free(x + d * k, ty) for k in range(1, far + 1)): break
                        if stand(tx, ty) and (solid(tx, ty - 1) or up <= 2): land(tx, ty)
                        elif up == 2 and far: land(tx, ty)
        return seen
    doors = []
    for y in range(h - 2):
        for side, x in (('L', 0), ('R', w - 1)):
            if all(at(x, y + k) == 'D' for k in range(3)) and at(x, y - 1) != 'D': doors.append((side, y))
    for x in range(1, w - 2):
        for side, y in (('T', h - 1), ('B', 0)):
            if all(at(x + k, y) == 'D' for k in range(3)) and at(x - 1, y) != 'D': doors.append((side, x))
    bad = []
    g = [list(r) for r in rows]                       # ladders of the top doors hang there when the door is used
    for s, p in doors:
        if s != 'T': continue
        for y in ladder(p):
            for k in range(3):
                if g[h - 1 - y][p + k] == '.': g[h - 1 - y][p + k] = '-'
        y = h - 1
        while y > 1 and g[h - 1 - y][p] in '#D':      # the hole through a thick ceiling
            for k in range(3): g[h - 1 - y][p + k] = '.'
            y -= 1
    rows = [''.join(r) for r in g]
    if not doors: bad.append('no doors')
    starts = [(f'{s}{p}', (1 if s == 'L' else w - 2, p) if s in 'LR' else (p + 1, h - 2), s, p) for s, p in doors if s != 'B']
    things = [(at(x, y), x, y) for x in range(w) for y in range(h) if at(x, y).isalpha() and at(x, y) not in 'DSlafvgw']
    for n, st, _, _ in starts:
        r = reach(*st)
        for m, to, s, p in starts:
            if m == n: continue
            ok = to in r if s in 'LR' else any(p <= cx <= p + 2 and cy >= h - 3 for cx, cy in r)
            if not ok: bad.append(f'{n} -> {m}')
        for c, x, y in things:
            if not any(abs(cx - x) <= 1 and abs(cy - y) <= 1 for cx, cy in r): bad.append(f"{n} -> '{c}' at {x},{y}")
    return doors, bad


def mend(head, rows):
    for _ in range(6):
        _, bad = check(head, rows)
        if not bad: break
        best = (len(bad), None)
        for y in range(1, len(rows) - 3):
            for x in range(1, len(rows[0]) - 4):
                if rows[y][x:x + 3] != '...' or rows[y - 1][x:x + 3].strip('.') or rows[y + 1][x:x + 3].strip('.'): continue
                r = list(rows); r[y] = r[y][:x] + '---' + r[y][x + 3:]
                n = len(check(head, r)[1])
                if n < best[0]: best = (n, r)
        if best[1] is None: break
        rows = best[1]
    return rows


if __name__ == '__main__':
    files = [a for a in sys.argv[1:] if not a.startswith('--')] or sorted(glob.glob(ROOT + '*.txt'))
    total = 0
    for f in files:
        rooms = load(f, '--fix' in sys.argv)
        for head, rows in rooms:
            if 'FieldKitchen' in head or ' Boss' in head or ' tiles' in head: continue
            if len({len(r) for r in rows}) > 1: continue
            if '--mend' in sys.argv:
                new = mend(head, rows)
                if new != rows:
                    text = open(f, encoding='utf-8').read(); assert text.count('\n'.join([head] + rows)) == 1
                    open(f, 'w', encoding='utf-8', newline='\n').write(text.replace('\n'.join([head] + rows), '\n'.join([head] + new))); rows = new
            doors, bad = check(head, rows)
            total += len(bad)
            print(('BAD ' if bad else 'ok  ') + head[3:], f'{len(rows[0])}x{len(rows)}', ''.join(s for s, _ in doors), '; '.join(bad[:6]))
    print(total, 'problems')
