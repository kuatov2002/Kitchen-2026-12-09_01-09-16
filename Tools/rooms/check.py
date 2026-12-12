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
        elif s.startswith(('//', 'graph ', 'first ')):
            if cur is None: head.append(s)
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


class Cells:
    """What Tim can do in a grid of cells: `rows` top to bottom, one character a unit (Level and one room alike)."""
    def __init__(self, rows): self.rows, self.h, self.w = rows, len(rows), len(rows[0])
    def at(self, x, y): return '#' if x < 0 or y < 0 or x >= self.w or y >= self.h else self.rows[self.h - 1 - y][x]
    def solid(self, x, y): return self.at(x, y) in '#D[]S*'
    def shelf(self, x, y): return self.at(x, y) in '-=<>_%"+'
    def water(self, x, y): return self.at(x, y) in '~{}'      # a bog (;) is waded along its stone floor
    def free(self, x, y): return not self.solid(x, y) and not self.solid(x, y + 1)
    def stand(self, x, y): return self.free(x, y) and (self.solid(x, y - 1) or self.shelf(x, y - 1) or self.water(x, y))

    def land(self, x, y):
        while y > 0 and not self.stand(x, y):
            if self.solid(x, y): return None
            y -= 1
        return (x, y) if self.stand(x, y) else None

    def moves(self, x, y):
        """Every (place to stand, the highest row on the way) one step, drop or jump away."""
        solid, shelf, free, stand = self.solid, self.shelf, self.free, self.stand
        if shelf(x, y - 1) and not solid(x, y - 2): yield self.land(x, y - 1), y
        if self.water(x, y) and y > 0 and not solid(x, y - 1): yield self.land(x, y - 1), y      # low water: he stands on the bottom
        if any(self.at(x + k, y) in '(|' for k in (-1, 0, 1)):      # a bud throws one up six, a tray rides up four and a jump goes on
            for up in range(1, 6):
                if not free(x, y + up): break
                for d in (-1, 1):
                    for far in (0, 1, 2, 3):
                        if any(not free(x + d * k, y + up) for k in range(1, far + 1)): break
                        if stand(x + d * far, y + up): yield self.land(x + d * far, y + up), y + up
        for d in (-1, 1):
            if free(x + d, y): yield self.land(x + d, y), y
            for up in (1, 2, 3):
                if any(solid(x, y + k) or solid(x, y + k + 1) for k in range(1, up + 1)): break
                for far in (0, 1, 2):
                    tx, ty = x + d * far, y + up
                    if any(not free(x + d * k, ty) for k in range(1, far + 1)): break
                    if stand(tx, ty) and (solid(tx, ty - 1) or up <= 2): yield self.land(tx, ty), ty
                    elif up == 2 and far: yield self.land(tx, ty), ty

    def reach(self, sx, sy):
        first = self.land(sx, sy); seen, q = {first} - {None}, deque([first] if first else [])
        while q:
            for to, _ in self.moves(*q.popleft()):
                if to and to not in seen: seen.add(to); q.append(to)
        return seen


def check(name, rows):
    c = Cells(rows); h, w, at, solid, shelf = c.h, c.w, c.at, c.solid, c.shelf

    def ladder(at0):
        out, y = [], h - 2
        while y > 1 and solid(at0 + 1, y): y -= 1
        while y > 1:
            out.append(y); s = y - 1
            while s > 0 and not solid(at0 + 1, s) and not shelf(at0 + 1, s): s -= 1
            if y - s <= 2: break
            y -= 2
        return out
    doors = []
    for y in range(h - 2):
        for side, x in (('L', 0), ('R', w - 1)):
            if at(x, y) in 'D[]' and all(at(x, y + k) == at(x, y) for k in range(3)) and at(x, y - 1) != at(x, y): doors.append((side, y))
    for x in range(1, w - 2):
        for side, y in (('T', h - 1), ('B', 0)):
            if at(x, y) in 'D[]' and all(at(x + k, y) == at(x, y) for k in range(3)) and at(x - 1, y) != at(x, y): doors.append((side, x))
    bad = []

    def grid(tops):
        """the room with the ladders of these top doors hung: only a door in use has one"""
        g = [list(r) for r in rows]
        for s, p in doors:
            if s != 'T' or p not in tops: continue
            for y in ladder(p):
                for k in range(3):
                    if g[h - 1 - y][p + k] == '.': g[h - 1 - y][p + k] = '-'
            y = h - 1
            while y > 1 and g[h - 1 - y][p] in '#D[]':      # the hole through a thick ceiling
                for k in range(3): g[h - 1 - y][p + k] = '.'
                y -= 1
        return Cells([''.join(r) for r in g])
    if not doors: bad.append('no doors')
    for side, p in doors:                     # a door through a floor or a ceiling is cut at most 9 cells deep (Level.Deep)
        if side in 'TB':
            ys = range(h - 1, -1, -1) if side == 'T' else range(h)
            thick = next((i for i, y in enumerate(ys) if not all(solid(p + k, y) for k in range(3))), h)
            if thick > 9: bad.append(f'{side}{p}: {thick} cells of stone to cut')
    def ceil(p):                              # under a door in the ceiling the ladder ends where the stone it is cut through begins
        y = h - 1
        while y > 1 and all(solid(p + k, y) for k in range(3)): y -= 1
        return y + 1

    def floor(p):                             # above a door in the floor Tim stands on its hatch, on top of the stone it is cut through
        y = 0
        while y < h - 1 and all(solid(p + k, y) for k in range(3)): y += 1
        return y
    starts = [(f'{s}{p}', (1 if s == 'L' else w - 2, p) if s in 'LR' else (p + 1, h - 2) if s == 'T' else (p + 1, floor(p)), s, p) for s, p in doors]
    things = [(at(x, y), x, y) for x in range(w) for y in range(h) if at(x, y).isalpha() and at(x, y) not in 'DSlafvgw']
    for n, st, s0, p0 in starts:
        own = {p0} if s0 == 'T' else set()
        for m, to, s, p in starts:
            if m == n: continue
            r = grid(own | ({p} if s == 'T' else set())).reach(*st)
            ok = to in r if s in 'LR' else any(p <= cx <= p + 2 and cy >= ceil(p) - 2 for cx, cy in r) if s == 'T' else any(p <= cx <= p + 2 and cy == to[1] for cx, cy in r)
            if not ok: bad.append(f'{n} -> {m}')
        r = grid(own).reach(*st)
        for c, x, y in things:
            if not any(abs(cx - x) <= 1 and abs(cy - y) <= 1 for cx, cy in r): bad.append(f"{n} -> '{c}' at {x},{y}")
    # a pit one can drop into and never leave: from every place reached there is a way back to some door
    if starts and not bad:
        c = grid({p for s, p in doors if s == 'T'})
        seen = set().union(*(c.reach(*st) for _, st, _, _ in starts))
        back = {}
        for p in seen:
            for to, _ in c.moves(*p):
                if to: back.setdefault(to, []).append(p)
        # a door in a floor or a ceiling that is not used is stone: the way out of a pit must be a side door, if the room has one
        goal = {to for _, to, s, p in starts if s in 'LR'}
        if not goal: goal = {cl for cl in seen for _, _, s, p in starts if s == 'T' and p <= cl[0] <= p + 2 and cl[1] >= ceil(p) - 2} \
            | {cl for cl in seen for _, to, s, p in starts if s == 'B' and p <= cl[0] <= p + 2 and cl[1] == to[1]}
        ok, q = set(goal & seen), list(goal & seen)
        while q:
            for p in back.get(q.pop(), []):
                if p not in ok: ok.add(p); q.append(p)
        stuck = sorted(seen - ok)
        if stuck: bad.append(f'stuck at {len(stuck)} cells, e.g. {stuck[0]}')
    return doors, bad


def mend(head, rows, times=6):
    """hang three-cell shelves where they help most; only where Tim already gets to can a new step be of use"""
    for _ in range(times):
        _, bad = check(head, rows)
        if not bad: break
        h, w = len(rows), len(rows[0])
        c = Cells(rows); seen = set()
        for y in range(h):
            for x in range(w):
                if rows[h - 1 - y][x] in 'D[]' and (x in (0, w - 1) or y in (0, h - 1)):
                    sx, sy = min(max(x, 1), w - 2), min(max(y, 1), h - 2)
                    seen |= c.reach(sx, sy if y != 0 else 2)
        best = (len(bad), None)
        for y in range(1, h - 3):
            row = h - 1 - y
            for x in range(1, w - 4):
                if rows[y][x:x + 3] != '...' or rows[y - 1][x:x + 3].strip('.') or rows[y + 1][x:x + 3].strip('.'): continue
                # a step one can jump onto from somewhere Tim already stands, or drop onto
                if seen and not any((cx, cy) in seen for cx in range(x - 2, x + 5) for cy in range(row - 1, row + 6)): continue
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
