"""Draws the pictures of a job with gpt-6.2-astra: Tools/visual/jobs/<job>.json → Recordings/visual/gen/<job>/<n>.png.

  python Tools/visual/gen.py cellar_ref            # draws job["n"] pictures in parallel, keeps the old ones (numbers go on)
  python Tools/visual/gen.py cellar_ref --n 2
A job: {"prompt": "...", "size": "3840x2160", "transparent": false, "refs": ["wiki/_attachments/refs/a_02a.png", ...], "n": 2}.
"{style}" in the prompt is replaced by the style bible text (wiki/art/style-bible.md), "{palette}" by the Cellar palette line."""
import argparse
import glob
import json
import os
import re
import sys
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai  # noqa: E402

JOBS = os.path.join(ai.ROOT, 'Tools', 'visual', 'jobs')
PALETTE = ('Cellar palette, keep to it: far haze #a59bbd #8c80a8; middle layers #6e6390 #554a77; near background and shadows #3d3459 #2a2340; '
           'stone of the play field #6a5f7e with a pale rim #9d91b3; moss #8a9446 #5b6530; wood #d19656 #99602f; the one accent is warm honey light '
           '#ffc965 with a pale core #fff0b8; outline #1d1729. No pink, no magenta anywhere in the environment.')


def style():
    s = open(os.path.join(ai.ROOT, 'wiki', 'art', 'style-bible.md'), encoding='utf-8').read()
    return re.search(r'```\n(.*?)\n```', s, re.S).group(1).strip()


def job_text(t):
    return t.replace('{style}', style()).replace('{palette}', PALETTE)


def job(name):
    j = json.load(open(os.path.join(JOBS, name + '.json'), encoding='utf-8'))
    j['prompt'] = j['prompt'].replace('{style}', style()).replace('{palette}', PALETTE)
    j['refs'] = [r if os.path.isabs(r) else os.path.join(ai.ROOT, r) for r in j.get('refs', [])]
    return j


def run(name, n=None):
    j = job(name); out = os.path.join(ai.REC, 'gen', name); os.makedirs(out, exist_ok=True)
    open(os.path.join(out, 'prompt.txt'), 'w', encoding='utf-8').write(j['prompt'])
    first = len(glob.glob(os.path.join(out, '[0-9]*.png'))) + 1

    def one(k):
        p = os.path.join(out, f'{k}.png')
        try:
            im = ai.draw(j['prompt'], j.get('size', '3840x2160'), j.get('transparent', False), j['refs'])
        except RuntimeError as e:
            print(f'  {name} {k}: {e}', flush=True); return None
        im.save(p); print(f'  {name} {k}: {im.size}', flush=True); return p
    with ThreadPoolExecutor(4) as ex: return [p for p in ex.map(one, range(first, first + (n or j.get('n', 1)))) if p]


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    ap = argparse.ArgumentParser(); ap.add_argument('job'); ap.add_argument('--n', type=int); a = ap.parse_args()
    print(run(a.job, a.n))
