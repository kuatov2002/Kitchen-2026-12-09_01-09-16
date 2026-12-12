"""One built level (map.json written by the stand's "level" command): the way through it, and what must hold on every seed."""
import heapq
import json
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'rooms'))
from check import Cells  # noqa: E402

RUN, SCREEN, SCREEN_H = 4.7, 26.0, 14.6
REWARDS = {'Chest': 'chest', 'GadgetStand': 'gadget', 'Merchant': 'shop', 'VipNote': 'order', 'Morsel': 'food', 'Campfire': 'campfire', 'WayOut': 'exit'}
PEACE = ('Start', 'Campfire', 'Shop', 'Event', 'Exit', 'Timed', 'Cursed', 'Secret', 'Treasure', 'Key')


class Level:
    def __init__(self, path):
        d = json.load(open(path, encoding='utf-8'))
        self.d, self.biome, self.seed, self.x, self.y = d, d['biome'], d['seed'], d['x'], d['y']
        self.rooms, self.things = d['rooms'], d['things']
        self.c = Cells(d['rows'])
        # a shaft between two rooms is one ladder from its foot to the floor above (Level.Ladder); a hole in a floor is hopped over or has a hatch
        for r in self.rooms:
            for o in r['doors']:
                if o['side'] != 'Bottom': continue
                x, low = int(o['rect'][0]) - self.x, int(o['rect'][1]) - self.y; y = low
                while self.c.at(x - 1, y + 1) == '#' and self.c.at(x + 3, y + 1) == '#' and self.c.at(x + 1, y + 1) in '.-': y += 1
                # and down through the ceiling of the room below, as far as the shaft goes
                while self.c.at(x - 1, low - 1) == '#' and self.c.at(x + 3, low - 1) == '#' and self.c.at(x + 1, low - 1) == '.': low -= 1
                for k in range(y, low - 1, -2): self.lay(x, k)
        self.by = {r['id']: r for r in self.rooms}
        self.main = [r for r in self.rooms if r['main']]
        self.branches = [r for r in self.rooms if not r['main']]

    def lay(self, x, y):
        i = self.c.h - 1 - y; r = self.c.rows[i]; self.c.rows[i] = r[:x] + ''.join('-' if c == '.' else c for c in r[x:x + 3]) + r[x + 3:]

    def cell(self, x, y): return int(math.floor(x)) - self.x, int(math.floor(y + 0.01)) - self.y

    def way(self, a, goals):
        """Cheapest way from cell a to any of the goals by time: [(cell, highest row of the step)]."""
        a = self.c.land(*a); goals = set(goals)
        if a is None: return None
        best, frm, q = {a: 0.0}, {}, [(0.0, a)]
        while q:
            t, p = heapq.heappop(q)
            if p in goals:
                out = []
                while p != a: out.append((p, frm[p][1])); p = frm[p][0]
                return [(a, a[1])] + out[::-1]
            if t > best[p]: continue
            for to, top in self.c.moves(*p):
                if not to: continue
                n = t + abs(to[0] - p[0]) / RUN + (top - p[1]) / 5.0 + max(0, top - to[1]) / 11.0 + (0.12 if top > p[1] else 0)
                if n < best.get(to, 1e9): best[to] = n; frm[to] = (p, top); heapq.heappush(q, (n, to))
        return None

    def near(self, x, y, dx=1, dy=2):
        cx, cy = self.cell(x, y)
        return [(cx + i, cy + j) for i in range(-dx, dx + 1) for j in range(-dy, dy + 1) if self.c.stand(cx + i, cy + j)]

    def prize(self, room):
        """What waits at the end of a branch, the best of it first."""
        order = ['Chest', 'Merchant', 'VipNote', 'GadgetStand', 'Campfire', 'WayOut', 'Morsel']
        t = sorted((t for t in self.things if t['room'] == room['id'] and t['kind'] in order), key=lambda t: order.index(t['kind']))
        return t

    def kids(self, r): return [k for k in self.branches if k['parent'] == r['id']]

    def route(self, branches=True):
        """The whole walk: legs (room id, kind main|branch|back|lift, [(cell, top)]). Branches are looked into on the way;
        the dumbwaiter at the end of a long branch takes Tim back onto the way, a room ahead."""
        legs, at = [], self.c.land(*self.cell(*self.main[0]['entry']))

        def go(goals, kind, room):
            nonlocal at
            w = self.way(at, goals)
            if w is None: legs.append((room['id'], 'lost', [])); return False
            legs.append((room['id'], kind, w)); at = w[-1][0]; return True

        def look(r):
            """True if a lift took Tim away from this branch"""
            nonlocal at
            for k in self.kids(r):
                home = at
                if 'tile' in k['name']: continue                       # the way of the plunger is not walked
                p = self.prize(k)
                goal = self.near(p[0]['x'], p[0]['y']) if p else self.near(*k['entry'])
                if not go(goal, 'branch', k): continue
                if look(k): return True
                lift = [t for t in self.things if t['room'] == k['id'] and t['kind'] == 'ShortCut']
                if lift and go(self.near(lift[0]['x'], lift[0]['y']), 'branch', k):
                    to = self.c.land(*self.cell(*lift[0]['to'])); legs.append((k['id'], 'lift', [(at, at[1]), (to, to[1])])); at = to; return True
                go([home], 'back', k)
            return False
        for i, r in enumerate(self.main):
            if i:
                if not go(self.near(*r['entry'], 2, 3), 'main', r): break
            nxt = self.main[i + 1] if i + 1 < len(self.main) else None
            own = [t for t in self.things if t['room'] == r['id'] and t['kind'] in ('Chest', 'GadgetStand', 'Campfire', 'WayOut')]
            for t in sorted(own, key=lambda t: t['x'])[:1]: go(self.near(t['x'], t['y']), 'main', r)
            kids = self.kids(r)
            if kids and branches:
                way = self.way(at, self.near(*nxt['entry'], 2, 3)) if nxt else None
                door = [d for d in r['doors'] if d['to'] == kids[0]['id']][0]['rect']
                if way:                                                   # walk on until the side door is nearest, then look in
                    inside = [k for k, (p, _) in enumerate(way) if r['rect'][0] <= p[0] + self.x < r['rect'][0] + r['rect'][2]]
                    best = min(inside or [0], key=lambda k: abs(way[k][0][0] + self.x - door[0] - 1) + abs(way[k][0][1] + self.y - door[1]))
                    go([way[best][0]], 'main', r)
                look(r)
        return legs

    def timed(self, legs, back=2.6):
        """Keyframes (seconds, x, y, room id, kind) of the walk at Tim's running speed; ways back are hurried."""
        t, out = 0.0, []
        for room, kind, w in legs:
            k = back if kind == 'back' else 1.0
            for i, (p, top) in enumerate(w):
                x, y = p[0] + self.x + 0.5, p[1] + self.y
                if i == 0:
                    if not out: out.append((t, x, y, room, kind))
                    continue
                if kind == 'lift': t += 0.8; out.append((t, *out[-1][1:3], room, kind)); out.append((t, x, y, room, kind)); t += 0.4; out.append((t, x, y, room, kind)); continue
                q = w[i - 1][0]; qx, qy = q[0] + self.x + 0.5, q[1] + self.y
                if top + self.y > qy: t += (top + self.y - qy) / 8.0 / k; out.append((t, qx + (x - qx) * 0.35, top + self.y, room, kind))
                if x != qx: t += abs(x - qx) * (0.65 if top + self.y > qy else 1.0) / RUN / k; out.append((t, x, max(top + self.y, y), room, kind))
                if max(top + self.y, qy) > y: t += (max(top + self.y, qy) - y) / 14.0 / k; out.append((t, x, y, room, kind))
            if kind == 'branch': t += 0.7; out.append((t, *out[-1][1:]))
        return out

    # ------------------------------------------------------------------ what must hold
    def screens(self, legs=None):
        """The main way cut into screens of walking; for each: rooms it crosses and the beasts in its frame."""
        pts = [p for p in self.timed([l for l in (legs or self.route(False)) if l[1] == 'main'])]
        out, walked, cur = [], 0.0, []
        for a, b in zip(pts, pts[1:]):
            walked += math.hypot(b[1] - a[1], b[2] - a[2]); cur.append(b)
            if walked >= SCREEN: out.append(cur); cur, walked = [], 0.0
        if walked > SCREEN * 0.4: out.append(cur)
        res = []
        for pts in out:
            rooms = {p[3] for p in pts}; beasts = 0
            for r in self.rooms:
                if r['id'] not in rooms and not any(inside(r, p) for p in pts): continue
                for s in r['spawns']:
                    if any(abs(s['x'] - p[1]) < SCREEN / 2 and abs(s['y'] - p[2]) < SCREEN_H * 0.6 for p in pts): beasts += 1
            res.append((sorted(i for i in {next((r['id'] for r in self.rooms if inside(r, p)), -1) for p in pts}), beasts))
        return res

    def check(self):
        bad, legs = [], self.route()
        for room, kind, _ in legs:
            if kind == 'lost': bad.append(f"no way to room {room} {self.by[room]['name']}")
        start = self.c.land(*self.cell(*self.main[0]['entry'])); seen = self.c.reach(*start)
        for t in self.things:
            if t['kind'] not in REWARDS or t['room'] < 0 or 'tile' in self.by[t['room']]['name']: continue
            if not any(p in seen for p in self.near(t['x'], t['y'])): bad.append(f"{t['kind']} out of reach in {t['room']} {self.by[t['room']]['name']}")
        # stuck: a place one can get to but not leave for the exit
        back = {}
        for p in seen:
            for to, _ in self.c.moves(*p):
                if to: back.setdefault(to, []).append(p)
        ends = [t for t in self.things if t['kind'] == 'WayOut' and not self.by[t['room']]['type'] == 'Key']
        ok = {p for t in ends for p in self.near(t['x'], t['y']) if p in seen}; q = list(ok)
        while q:
            for p in back.get(q.pop(), []):
                if p not in ok: ok.add(p); q.append(p)
        stuck = seen - ok
        if stuck:
            rooms = {next((f"{r['id']} {r['name']}" for r in self.rooms if inside(r, (0, x + self.x, y + self.y))), '?') for x, y in stuck}
            bad.append(f"stuck at {len(stuck)} cells in {sorted(rooms)[:4]}")
        for r in self.branches:
            if r['type'] != 'Arena' and not self.kids(r) and not self.prize(r): bad.append(f"dead end without a prize: {r['id']} {r['name']}")
        tops = [r for r in self.branches if self.by[r['parent']]['main']]
        if not 2 <= len(tops) <= 4: bad.append(f'{len(tops)} branches')
        names = [r['name'].rstrip('~') for r in self.rooms]
        for n in {n for n in names if names.count(n) > 1}: bad.append(f'{n} twice')
        sc = self.screens(); full = sum(1 for _, b in sc if b)
        if sc and full / len(sc) < 0.75: bad.append(f'beasts on {full} of {len(sc)} screens')
        run = worst = 0
        for rooms, b in sc:
            run = 0 if b else run + 1; worst = max(worst, run)
        if worst > 2: bad.append(f'{worst} empty screens in a row')
        return bad

    def stats(self):
        legs = self.route(False); sc = self.screens(legs); walk = sum(math.hypot(b[1] - a[1], b[2] - a[2]) for a, b in pairs(self.timed(legs)))
        n = sum(1 for r in self.rooms for s in r['spawns'])
        return dict(rooms=len(self.rooms), main=len(self.main), branches=len(self.branches), walk=round(walk), beasts=n, per=round(walk / max(1, n), 1),
                    kinds=len({s['id'] for r in self.rooms for s in r['spawns']}), screens=f"{sum(1 for _, b in sc if b)}/{len(sc)}", size=f"{self.c.w - 24}x{self.c.h - 24}")


def pairs(a): return zip(a, a[1:])


def inside(r, p): x, y, w, h = r['rect']; return x <= p[1] < x + w and y <= p[2] < y + h


if __name__ == '__main__':
    for f in sys.argv[1:]:
        l = Level(f); print(f, l.stats(), l.check())
