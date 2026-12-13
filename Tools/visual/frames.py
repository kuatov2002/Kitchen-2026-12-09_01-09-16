"""Frames of a visual fly-through: close frames spread along the main way and play frames where Tim stands among the most beasts.

  python Tools/visual/frames.py Recordings/visual/round-1/seed31 [--close 8 --play 3]   # → ../frames/*.png, ../play/*.png
Times come from keys.txt (the flight as filmed, seconds from the start of tour.mp4) and map.json (beasts as built)."""
import argparse
import json
import os
import subprocess

VIEW = (13.0, 7.3)      # half the frame of the follow camera in units, near enough


def keys(d):
    return [tuple(map(float, l.split())) for l in open(os.path.join(d, 'keys.txt')) if l.strip()]


def at(ks, t):
    for a, b in zip(ks, ks[1:]):
        if a[0] <= t <= b[0]:
            k = (t - a[0]) / max(b[0] - a[0], 1e-6)
            return a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k
    return ks[-1][1:]


def grab(video, t, out):
    subprocess.run(['ffmpeg', '-y', '-v', 'error', '-ss', f'{t:.2f}', '-i', video, '-frames:v', '1', out], check=True)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('dir'); ap.add_argument('--close', type=int, default=8); ap.add_argument('--play', type=int, default=3)
    a = ap.parse_args(); d = a.dir; up = os.path.dirname(os.path.abspath(d))
    ks = keys(d); m = json.load(open(os.path.join(d, 'map.json'))); beasts = [(s['x'], s['y']) for r in m['rooms'] for s in r['spawns']]
    video = os.path.join(d, 'tour.mp4'); end = ks[-1][0]
    for sub in ('frames', 'play'): os.makedirs(os.path.join(up, sub), exist_ok=True)
    # close frames: evenly along the flight, a little away from both ends (the first second is the fade-in)
    for i in range(a.close):
        t = 2.0 + (end - 4.0) * (i + 0.5) / a.close
        grab(video, t, os.path.join(up, 'frames', f'c{i + 1}_{t:05.1f}s.png'))
    # play frames: the moments with the most beasts in the camera's frame, at least 12 s apart
    score = []
    t = 1.0
    while t < end - 1:
        x, y = at(ks, t)
        score.append((sum(abs(bx - x) < VIEW[0] and abs(by - y) < VIEW[1] for bx, by in beasts), t)); t += 0.5
    picked = []
    for n, t in sorted(score, reverse=True):
        if len(picked) >= a.play: break
        if all(abs(t - p) > 12 for p in picked): picked.append(t)
    for i, t in enumerate(sorted(picked)): grab(video, t, os.path.join(up, 'play', f'p{i + 1}_{t:05.1f}s.png'))
    print(f'{a.close} close, {len(picked)} play frames in {up}')


if __name__ == '__main__':
    main()
