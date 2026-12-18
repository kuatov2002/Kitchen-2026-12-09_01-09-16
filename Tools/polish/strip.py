"""Strips of frames with a timestamp on each, for the reviewer (a subagent that reads pictures).

  python Tools/polish/strip.py video <clip.mp4> <out.png> <t0> <t1> [--n 10]   # n frames evenly between t0 and t1 (seconds)
  python Tools/polish/strip.py dir <frames_dir> <out.png> [--n 10]             # frames named <seconds>.png (or .jpg) -> one strip
A strip is a grid of up to 12 frames, 4 per row, 480 px wide each, the time over each frame."""
import argparse
import glob
import os
import shutil
import subprocess
import tempfile

from PIL import Image, ImageDraw

W = 480


def grid(frames, out_png, title=''):
    """frames: [(label, PIL image)] -> one picture, 4 per row."""
    frames = frames[:12]
    ims = [im.convert('RGB').resize((W, int(im.height * W / im.width))) for _, im in frames]
    h = ims[0].height
    cols = min(4, len(ims)); rows = (len(ims) + cols - 1) // cols
    top = 26 if title else 0
    sheet = Image.new('RGB', (W * cols, top + rows * (h + 22)), (20, 14, 22))
    d = ImageDraw.Draw(sheet)
    if title:
        d.text((6, 6), title, fill=(255, 255, 255))
    for i, ((label, _), im) in enumerate(zip(frames, ims)):
        x, y = (i % cols) * W, top + (i // cols) * (h + 22)
        d.text((x + 6, y + 4), label, fill=(255, 240, 200))
        sheet.paste(im, (x, y + 22))
    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    sheet.save(out_png)
    return out_png


def from_video(clip, out_png, t0, t1, n=10, title=''):
    tmp = tempfile.mkdtemp()
    try:
        frames = []
        for k in range(n):
            t = t0 + (t1 - t0) * k / max(1, n - 1)
            f = os.path.join(tmp, f'{k}.png')
            subprocess.run(['ffmpeg', '-y', '-v', 'error', '-ss', f'{max(0, t):.3f}', '-i', clip, '-frames:v', '1', '-vf', f'scale={W}:-1', f], check=True)
            frames.append((f't={t:.2f}s', Image.open(f).copy()))
        return grid(frames, out_png, title)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def from_dir(d, out_png, n=10, title=''):
    files = sorted(glob.glob(os.path.join(d, '*.png')) + glob.glob(os.path.join(d, '*.jpg')),
                   key=lambda p: float(os.path.splitext(os.path.basename(p))[0]))
    if len(files) > n:
        files = [files[round(i * (len(files) - 1) / (n - 1))] for i in range(n)]
    return grid([(f't={float(os.path.splitext(os.path.basename(f))[0]):.2f}s', Image.open(f)) for f in files], out_png, title)


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('mode', choices=['video', 'dir'])
    ap.add_argument('src'); ap.add_argument('out')
    ap.add_argument('t0', nargs='?', type=float); ap.add_argument('t1', nargs='?', type=float)
    ap.add_argument('--n', type=int, default=10); ap.add_argument('--title', default='')
    a = ap.parse_args()
    print(from_video(a.src, a.out, a.t0, a.t1, a.n, a.title) if a.mode == 'video' else from_dir(a.src, a.out, a.n, a.title))
