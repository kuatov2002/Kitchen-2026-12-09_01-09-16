"""Gemini judges the look of a biome: the fly-through, close frames, play frames, the three style references and the reference frame of the biome.

  python Tools/visual/review.py Recordings/visual/round-3            # reviews/r1..r3.json, reviews/summary.json, a table
  python Tools/visual/review.py Recordings/visual/round-3 --digest   # what the three reviewers ask for
  python Tools/visual/review.py --frame Recordings/visual/ref/cellar_ref_v1.png   # a candidate reference frame against the three refs

Three independent reviews per round, the median counts. Scores in halves, 1..10. The questions stay the same from round to round."""
import argparse
import glob
import json
import os
import statistics
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai  # noqa: E402

VISUAL = {
    'depth': 'Depth: 3-5 parallax layers, light and almost one-tone far, darker near, flat haze between the layers; the frame has air.',
    'light': 'Light: flat pale wedges and pools from lanterns and glowing things on walls and platforms, flat light rims; elements of the biome glow.',
    'atmosphere': 'Atmosphere: haze, floating dust, spores, drops; the place feels lived-in and damp, not a blank box.',
    'detail': 'Richness of detail: props, roots, cobwebs, jars, shelving, kitchen textile; the rooms are dressed, not empty.',
    'variety': 'Variety without repeats: tiles, props and backdrops do not visibly repeat; rooms look different from each other.',
    'technical': 'Technical cleanliness: no seams between tiles, no blurry upscaled art, no stray pixels, halos, cut-off sprites or z-fighting.',
}
RULES = '''The art direction (section 1 of the brief), with the three references as the model of finish:
- Outline: characters and objects of the play field (floors, stone edges, platforms, ladders, doors, props) have an even, thick outline. The background has no outline.
- Fill is flat, no gradients. A shadow is one flat patch.
- Background: colour patches in tonal layers; the far one light and almost one tone, the near one darker. Details simplified to silhouettes.
- Depth: 3-5 parallax layers with haze between them.
- Foreground: dark silhouettes at the edges of the frame. They never cover the fighting field, Tim or the HUD.
- Light: flat pale wedges and pools from sources on walls and platforms. Rim light is a flat light edge. Elements of the biome glow.
- Atmosphere: haze and particles: dust, spores, drops.
- Colour: 6-8 colours in a frame: the main tone of the biome and one accent.
- Texture only print-like: fine grain or halftone dots.
- Shapes: triangles, rounded rectangles, lopsided ovals. The environment is crooked and alive, playful tilts.
- Kitchen humour in moderation: textile and utensils as decor (checkered cloth on a couple of platforms, bunting, tiles). Faces only on enemies.
- Gameplay stays: magenta #F81BBA only for danger, never in the environment. The fighting field is the most contrasting place of the frame.'''
CONTEXT = '''You judge the VISUAL ART of one biome of "Dungeon Kitchen", a 2D side-view action roguelite: the Mushroom Cellar, the first biome of every run
(vaults, shelving with jars of jam, barrels, sacks, giant mushrooms, roots, burrows; jam puddles on the floor; lanterns over the way on).
You get: three STYLE REFERENCES (a mine, a garden, a king's arena: style only, not composition or content), the REFERENCE FRAME of the Cellar in
the new style (the model of finish for every asset of the biome, if given), a FLY-THROUGH video of a whole generated level (the camera of the game
follows Tim, who is carried along the main way and looks into the side branches; nobody plays), CLOSE FRAMES from it at full 1920x1080, and PLAY
FRAMES with Tim and beasts for readability.

Do NOT judge the characters (Tim, the beasts) or their animation: they are placeholders of another job. Do not judge the HUD or the level layout.
Judge the environment: tiles, platforms, places, props, backgrounds, foreground, light, atmosphere.

{rules}

Be a strict art director who knows these three references by heart. Anchors: 5 = it works but looks like a prototype; 7 = a decent indie game;
8.5 = it could stand next to the references in the same trailer; 10 = as good as the references. Use halves. Every score below 10 gets a concrete
fix and a moment of the video (mm:ss) or a frame name.'''
ASK = '''Return JSON only:
{{"visual": {{"score": 0, "subs": {{{subs}}}, "why": ""}},
 "art_direction": {{"score": 0, "why": "how close to the references and to each rule above"}},
 "readable": {{"yes": true, "why": "are Tim, the beasts and magenta seen at once, do platforms read as platforms"}},
 "fixes": [{{"area": "depth|light|atmosphere|detail|variety|technical|art_direction|readability", "where": "mm:ss or frame name", "problem": "", "fix": "a concrete change of an asset or of how it is placed", "weight": "high|medium|low"}}],
 "to_ten": ["the three changes that would bring the scores to 10, most important first"],
 "best": "what already works best"}}
"visual.score" is your overall score of the visual (not above the mean of its subs by more than 0.5). Subs are 1..10 in halves.'''
FRAME_ASK = '''These are three STYLE REFERENCES and then a CANDIDATE reference frame of the Mushroom Cellar drawn in the same style. The candidate will
become the model of finish for every asset of the Cellar. Compare it with the references rule by rule.

{rules}

Return JSON only: {{"score": 0, "rules": {{"<rule in two words>": {{"ok": true, "note": ""}}}}, "cellar": "does it read as a mushroom cellar with jam shelves, barrels, giant mushrooms; is it its own place and not a copy of a reference",
"game": "would it work as a game frame: platforms clear, a play field that is the most contrasting part, room for Tim and beasts", "fixes": ["concrete changes for the next attempt"]}}
score: 1..10 in halves, 8.5 = it could stand next to the references in the same trailer.'''


def small_video(src, dst, max_mb=18.0):
    """The judge gets the whole flight at 1280x720 under ~18 MB; the detail is in the close frames."""
    dur = float(subprocess.check_output(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', src]).decode().strip())
    kbps = int(min(4000, max_mb * 8 * 1024 / max(dur, 1) - 50))
    subprocess.run(['ffmpeg', '-y', '-v', 'error', '-i', src, '-vf', 'scale=1280:720,fps=30', '-c:v', 'libx264', '-preset', 'slow', '-b:v', f'{kbps}k',
                    '-maxrate', f'{kbps}k', '-bufsize', f'{kbps * 2}k', '-an', dst], check=True)
    return dur


def round_parts(d):
    tour = sorted(glob.glob(os.path.join(d, 'seed*', 'tour.mp4')))[0]
    small = os.path.join(d, 'tour_720.mp4')
    dur = small_video(tour, small) if not os.path.exists(small) else 0
    refs = [ai.text('STYLE REFERENCE 1, the mine:'), ai.picture(ai.STYLE[0]), ai.text('STYLE REFERENCE 2, the garden:'), ai.picture(ai.STYLE[1]),
            ai.text("STYLE REFERENCE 3, the king's arena:"), ai.picture(ai.STYLE[2])]
    ref = reference()
    if ref: refs += [ai.text('THE REFERENCE FRAME of the Cellar in the new style:'), ai.picture(ref)]
    parts = refs + [ai.text(f'THE FLY-THROUGH{f", {dur:.0f} s" if dur else ""}:'), ai.video(small)]
    for f in sorted(glob.glob(os.path.join(d, 'frames', '*.png'))): parts += [ai.text('CLOSE FRAME ' + os.path.basename(f)[:-4] + ':'), ai.picture(f)]
    for f in sorted(glob.glob(os.path.join(d, 'play', '*.png'))): parts += [ai.text('PLAY FRAME ' + os.path.basename(f)[:-4] + ':'), ai.picture(f)]
    return parts


def reference():
    """The approved reference frame of the Cellar, once there is one."""
    p = os.path.join(ai.REC, 'ref', 'approved.txt')
    return os.path.join(ai.REC, 'ref', open(p).read().strip()) if os.path.exists(p) else None


def review(d, n=3):
    out = os.path.join(d, 'reviews'); os.makedirs(out, exist_ok=True)
    parts = round_parts(d)
    q = ai.text(CONTEXT.format(rules=RULES)); ask = ai.text(ASK.format(subs=', '.join(f'"{k}": 0' for k in VISUAL)) + '\nThe subs:\n' + '\n'.join(f'- {k}: {v}' for k, v in VISUAL.items()))

    def one(k):
        p = os.path.join(out, f'r{k}.json')
        if os.path.exists(p): return json.load(open(p, encoding='utf-8'))
        r = ai.judge([q] + parts + [ask])
        json.dump(r, open(p, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        return r
    with ThreadPoolExecutor(n) as ex: rs = list(ex.map(one, range(1, n + 1)))
    med = lambda v: statistics.median(v)
    s = {'visual': med([float(r['visual']['score']) for r in rs]), 'art_direction': med([float(r['art_direction']['score']) for r in rs]),
         'readable': sum(bool(r['readable']['yes']) for r in rs) * 2 > len(rs),
         'subs': {k: med([float(r['visual']['subs'].get(k, 0)) for r in rs]) for k in VISUAL}, 'each': [[r['visual']['score'], r['art_direction']['score'], r['readable']['yes']] for r in rs]}
    s['passed'] = s['visual'] >= 8.5 and s['art_direction'] >= 8.5 and s['readable']
    json.dump(s, open(os.path.join(out, 'summary.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(f"visual {s['visual']}  art direction {s['art_direction']}  readable {'yes' if s['readable'] else 'no'}  each {s['each']}")
    print('subs: ' + '  '.join(f'{k} {v}' for k, v in s['subs'].items()))
    print('GATE PASSED (scores)' if s['passed'] else 'not yet')
    return s


def digest(d):
    for f in sorted(glob.glob(os.path.join(d, 'reviews', 'r*.json'))):
        r = json.load(open(f, encoding='utf-8'))
        print(f"== {os.path.basename(f)}: visual {r['visual']['score']} {r['visual']['subs']}, AD {r['art_direction']['score']}, readable {r['readable']['yes']}")
        print('   why: ' + r['visual']['why'] + ' | AD: ' + r['art_direction']['why'] + ' | read: ' + r['readable']['why'])
        for x in r['fixes']:
            if x.get('weight') != 'low': print(f"   [{x['weight']}/{x['area']}] {x['where']}: {x['problem']} -> {x['fix']}")
        print('   to ten: ' + ' || '.join(r.get('to_ten', [])))


def frame(path, n=3):
    """A candidate reference frame against the three refs: three judges, the median."""
    out = path[:-4] + '.review.json'
    parts = []
    for i, r in enumerate(ai.STYLE): parts += [ai.text(f'STYLE REFERENCE {i + 1}:'), ai.picture(r)]
    parts += [ai.text('THE CANDIDATE:'), ai.picture(path), ai.text(FRAME_ASK.format(rules=RULES))]
    with ThreadPoolExecutor(n) as ex: rs = list(ex.map(lambda _: ai.judge(parts), range(n)))
    sc = statistics.median(float(r['score']) for r in rs)
    json.dump({'median': sc, 'reviews': rs}, open(out, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(f'{os.path.basename(path)}: median {sc}, each {[r["score"] for r in rs]}')
    for r in rs: print('  fixes: ' + ' | '.join(r.get('fixes', [])))
    return sc


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    ap = argparse.ArgumentParser(); ap.add_argument('dir', nargs='?'); ap.add_argument('--digest', action='store_true'); ap.add_argument('--frame', default='')
    a = ap.parse_args()
    if a.frame: frame(a.frame)
    elif a.digest: digest(a.dir)
    else: review(a.dir)
