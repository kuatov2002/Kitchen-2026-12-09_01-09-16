"""A paired comparison (the ladder's step 4): the same seed filmed in two look variants, the same frames side by side, the judge picks.

  python Tools/visual/run_pair.sh … (by hand: film twice with run.py --look, frames.py on each)
  python Tools/visual/pair.py Recordings/visual/round-12/A Recordings/visual/round-12/B "what differs"
Three judges; each gives the winner and how much better it is. Reviews go to <B>/../pair.json."""
import glob
import json
import os
import sys
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai  # noqa: E402
import importlib.util  # noqa: E402
_spec = importlib.util.spec_from_file_location('visual_review', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'review.py'))
review = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(review)      # not Tools/combat-review/review.py, which ai.py puts on the path

ASK = '''You see the SAME level of the Mushroom Cellar filmed twice, in variant A and variant B; the frames are taken at the same moments.
The only difference between them: {what}.
{rules}
Which variant is closer to the references and the reference frame, and better as a game frame? Return JSON only:
{{"winner": "A|B", "margin": 0.0, "why": "", "visual_A": 0, "visual_B": 0, "art_direction_A": 0, "art_direction_B": 0}}
margin: how many points (in halves) the winner is better; the scores 1..10 in halves with the usual anchors (8.5 = could stand next to the references).'''


def frames(d):
    return sorted(glob.glob(os.path.join(d, 'frames', '*.png'))) + sorted(glob.glob(os.path.join(d, 'play', '*.png')))


def main():
    a, b, what = sys.argv[1], sys.argv[2], sys.argv[3]
    fa, fb = frames(a), frames(b)
    parts = []
    for i, r in enumerate(ai.STYLE): parts += [ai.text(f'STYLE REFERENCE {i + 1}:'), ai.picture(r)]
    ref = review.reference()
    if ref: parts += [ai.text('THE REFERENCE FRAME of the Cellar:'), ai.picture(ref)]
    for x, y in zip(fa, fb):
        n = os.path.basename(x)[:-4]
        parts += [ai.text(f'Frame {n}, variant A:'), ai.picture(x), ai.text(f'Frame {n}, variant B:'), ai.picture(y)]
    parts.append(ai.text(ASK.format(what=what, rules=review.RULES)))
    with ThreadPoolExecutor(3) as ex: rs = list(ex.map(lambda _: ai.judge(parts), range(3)))
    out = os.path.join(os.path.dirname(os.path.abspath(b)), 'pair.json')
    json.dump({'what': what, 'reviews': rs}, open(out, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    wins = [r['winner'] for r in rs]
    print(f'{what}: winners {wins}, margins {[r["margin"] for r in rs]}')
    for r in rs: print(f'  {r["winner"]} +{r["margin"]}: visual A {r["visual_A"]} B {r["visual_B"]}, AD A {r["art_direction_A"]} B {r["art_direction_B"]} — {r["why"][:300]}')


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    main()
