"""Rooms from a few shapes instead of drawing every cell: python Tools/rooms/build.py <spec.py> prints the rooms as text.
A spec is Python: ROOMS = [dict(name, type, w, h, doors=[('L'|'R', y, '['|']'|'D') or ('T'|'B', x)], plats=[(x0, x1, y, ch)],
stone=[(x0, y0, x1, y1)], air=[(x0, y0, x1, y1)], marks=[(x, y, ch)], tags='')]. y counts from the bottom; rows 0-1 are the floor."""
import sys


def room(r):
    w, h = r['w'], r['h']
    g = [['.' for _ in range(w)] for _ in range(h)]
    for x in range(w):
        g[0][x] = g[1][x] = g[h - 1][x] = '#'
    for y in range(h):
        g[y][0] = g[y][w - 1] = '#'
    for x0, y0, x1, y1 in r.get('stone', []):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1): g[y][x] = '#'
    for x0, y0, x1, y1 in r.get('air', []):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1): g[y][x] = '.'
    for x0, x1, y, ch in r.get('plats', []):
        for x in range(x0, x1 + 1): g[y][x] = ch
    for d in r.get('doors', []):
        if d[0] in 'LR':
            x = 0 if d[0] == 'L' else w - 1
            for k in range(3): g[d[1] + k][x] = d[2] if len(d) > 2 else 'D'
        else:
            y = h - 1 if d[0] == 'T' else 0
            for k in range(3): g[y][d[1] + k] = 'D'
    for x, y, ch in r.get('marks', []): g[y][x] = ch
    head = f"== {r['name']} {r['type']}" + (' ' + r['tags'] if r.get('tags') else '')
    return head + '\n' + '\n'.join(''.join(g[y]) for y in range(h - 1, -1, -1)) + '\n'


if __name__ == '__main__':
    ns = {}
    exec(open(sys.argv[1], encoding='utf-8').read(), ns)
    sys.stdout.reconfigure(encoding='utf-8')
    print('\n'.join(room(r) for r in ns['ROOMS']))
