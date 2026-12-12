"""Gemini looks at the levels of a biome: the map and the fly-through of every seed, then all the maps together.

  python Tools/levels/review.py Recordings/levels/cellar/it1 [--first] [--samples 2]     # reviews/<seed>.json, reviews/summary.json, a table
Every criterion is 1..10 (5 works but is flat, 8 Dead Cells, 10 better). A seed's score is the mean of its samples; the bar: the mean of
the seeds 8, the worst seed 7. The questions and the anchors stay the same from round to round, or the rounds cannot be compared."""
import argparse
import glob
import json
import os
import sys
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE); sys.path.insert(0, os.path.join(HERE, '..', 'combat-review'))
import review as old  # noqa: E402  (call, parse_json, video_part, image_part, duration)
from level import Level  # noqa: E402

MODEL = 'gemini-4-carbon'
CRITERIA = {
    'identity': 'Face of the biome. A frame tells which biome it is, and it plays in its own way: shape of rooms, verticality, obstacles, cast of beasts.',
    'fresh': 'Recognisable yet fresh. The skeleton of the biome is known from seed to seed, while the way, the rooms and the placement differ: one learns the biome, not the map.',
    'pacing': 'Pace. Fight, breath, reward, fight again. No long empty runs, no meat grinder without a breath.',
    'density': 'Density. Beasts wait almost everywhere on the main way, not only in arenas. An empty place is a deliberate breath.',
    'placement': 'Placement. Space works for the fight: shooters on shelves, melee on the floor, ambushes round the corner, mixed groups. And it is fair: nobody strikes from beyond the screen, nobody stands right at the entrance.',
    'movement': "Movement. The geometry uses what Tim can do: jumps, dropping through shelves, the plunge from above, the roll. The way flows without needless stops.",
    'curiosity': 'Curiosity is rewarded. Branches lead to rewards, secrets can be found by hints (a draught from a cracked wall). There is a choice: speed (the timed door) or exploring.',
    'readability': 'Readability of the way. It is clear where to go: exits and landmarks are seen, no senseless wandering.',
    'no_backtrack': 'No empty way back. Dead ends only with a reward. Short ways, drops, lifts and loops return to the main way.',
    'spaces': 'Different fighting spaces. Corridors, halls, rooms of several tiers, narrow places: fights do not look alike.',
}
BIOME = {
    'cellar': 'the Mushroom Cellar, the first biome of every run: vaults, shelving with jars of jam, barrels, hanging boards, burrows under the floor; jam puddles hold everyone. Beasts: truffle slimes (melee hop), spore toads (zone), moss moles (burrow and burst from below), honey slimes (arc spit), puffball mice (pairs).',
    'mine': 'the Flooded Fish Mine: shafts and galleries, water that rises and falls by the clock, chutes with a current, mine carts that roll over beasts when hit, rotten boards that fall. Beasts: crayfish (shielded), lantern eels (fly, dash), anglerfish (ambush), bog toads (bubbles).',
    'bakery': 'the Abandoned Bakeries: conveyor belts that carry everyone, ovens that breathe fire along the floor by the clock, flour sacks (a cloud that blinds), alarm bells. Beasts: ash mice in packs, salamanders (ram), fire hens (dive from above), dough toads (heavy anchor).',
    'pantry': 'the Ice Pantry: slippery floors and shelves, icicles that fall when one passes under, freezers that breathe cold by the clock. Beasts: horned rabbits (hops), ricochet shrimps, fur moths (fly, chill), frost slimes, snow moles.',
    'garden': 'the Garden of Carnivorous Plants: swinging vines, bud trampolines (throw six units up), bog, sticky dew drops. Beasts: flytraps (rooted traps), pepper wasps (fly in pairs), pumpkin spiders (drop from above), nectar toads (make others stronger), thorn moles.',
    'king': "the Glutton King's Kitchen, the last biome: boilers, roasts on spits that turn, trays on chains that ride up, belts of plates. Beasts: fattened heavy versions of old beasts, tin mice, soup slimes that split, garnished elites.",
}
CONTEXT = '''You judge the PROCEDURAL LEVEL DESIGN of "Dungeon Kitchen", a 2D side-view action roguelite built like Dead Cells: hand-made rooms,
a concept graph per biome, a generator that lays the rooms out from a seed. The hero, Tim, is a cook 1.8 units tall: he runs 4.7 units/s, jumps 3
units high (2 onto a shelf), grabs ledges, drops through shelves (thin boards), plunges down with a shock wave, rolls with invulnerability, climbs
ladders. Falls never hurt. This biome is {biome}

What you get: the MAP of the whole level (legend at its foot) and a FLY-THROUGH video: the camera of the game follows Tim, who is carried along the
shortest main way at running speed and looks into the side branches; the label in the corner names the room as on the map. In this recording the
beasts live their idle lives and do not attack, locked arenas do not lock (three waves come in play, then a chest appears), nothing is fought or picked up: imagine the fights from
where the beasts stand. In real play a level takes 5 to 8 minutes.
{first}
Do not judge the drawing, the animation of the beasts or the absence of sound and HUD. Fixed rules, do not propose breaking them: no bottomless
pits or instant death, no obligatory precision jumps, falls without damage, magenta only for danger, no text hints, no minimap on the screen.

Be a strict, experienced level designer. Anchors for every score: 5 = it works but is flat; 6-7 = decent indie; 8 = the level of Dead Cells;
10 = better than Dead Cells. Use halves if needed. Do not be polite: a score of 8 means you would not be ashamed to put this level next to Dead Cells.
'''
ONE = '''Score this level on each criterion (leave out "fresh", it is judged elsewhere):
{criteria}

Return JSON only: {{"scores": {{"<criterion>": {{"score": 0, "why": "one or two sentences with room numbers"}}}},
"fixes": [{{"criterion": "", "room": "#n name", "t": "mm:ss of the video", "problem": "", "fix": "a concrete change of geometry, placement or graph", "weight": "high|medium|low"}}],
"best": [{{"room": "", "t": "", "what": ""}}], "main_weakness": "the one thing that keeps this level from the next point"}}'''
SET = '''Now you see only MAPS: {n} levels of the same biome from different seeds, a player would see them in {n} different runs. Judge one criterion, "fresh": {fresh}
Look at which rooms repeat between the seeds, how different the silhouettes and the orders are, and whether a common character is still felt.
Return JSON only: {{"seeds": {{"<seed number>": 0}}, "score": 0, "why": "", "repeats": ["what looks the same too often"], "fixes": ["concrete changes"], "weakest_rooms": ["names of rooms that are dull or alike"]}}
"seeds": how well each seed stands apart from the others while being the same biome, 1..10 with the same anchors.'''


def ask(content, path):
    for _ in range(3):
        raw = old.call(MODEL, content, json_mode=True)
        try: d = old.parse_json(raw)
        except Exception as e: print('  bad JSON', e); continue
        json.dump(d, open(path, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
        return d


def text(s): return {'type': 'text', 'text': s}


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('dir'); ap.add_argument('--first', action='store_true'); ap.add_argument('--samples', type=int, default=2)
    a = ap.parse_args(); ds = sorted(d for d in glob.glob(os.path.join(a.dir, '*')) if os.path.exists(os.path.join(d, 'map.json')))
    biome = Level(os.path.join(ds[0], 'map.json')).biome; out = os.path.join(a.dir, 'reviews'); os.makedirs(out, exist_ok=True)
    first = 'This is the fixed TEACHING level of the very first run: simpler fights are right here, each new thing is shown alone and safely before it is mixed.\n' if a.first else ''
    ctx = CONTEXT.format(biome=BIOME[biome], first=first)

    def one(job):
        d, k = job; n = os.path.basename(d); p = os.path.join(out, f'{n}_{k}.json')
        if os.path.exists(p): return n, json.load(open(p, encoding='utf-8'))
        v = os.path.join(d, 'tour.mp4')
        q = ONE.format(criteria='\n'.join(f'- {c}: {t}' for c, t in CRITERIA.items() if c != 'fresh'))
        return n, ask([text(ctx), text(f'The map of this level (seed {n[4:] if n.startswith("seed") else n}):'), old.image_part(os.path.join(d, 'map.png')),
                       text(f'The fly-through, {old.duration(v):.0f} s:'), old.video_part(v), text(q)], p)

    def whole(k):
        p = os.path.join(out, f'set_{k}.json')
        if os.path.exists(p): return json.load(open(p, encoding='utf-8'))
        c = [text(ctx)]
        for d in ds: c += [text('Seed ' + ''.join(ch for ch in os.path.basename(d) if ch.isdigit())), old.image_part(os.path.join(d, 'map.png'))]
        return ask(c + [text(SET.format(n=len(ds), fresh=CRITERIA['fresh']))], p)
    with ThreadPoolExecutor(6) as ex:
        ones = list(ex.map(one, [(d, k) for d in ds for k in range(a.samples)])); sets = list(ex.map(whole, range(a.samples)))
    mean = lambda v: sum(v) / len(v)
    rows = {}
    for d in ds:
        n = os.path.basename(d); num = ''.join(ch for ch in n if ch.isdigit()); got = [r for m, r in ones if m == n and r]
        rows[n] = {c: mean([float(r['scores'][c]['score']) for r in got if c in r['scores']]) for c in CRITERIA if c != 'fresh'}
        rows[n]['fresh'] = mean([float(s['seeds'].get(num, s['score'])) for s in sets if s])
    avg = {c: round(mean([r[c] for r in rows.values()]), 2) for c in CRITERIA}; low = {c: min(r[c] for r in rows.values()) for c in CRITERIA}
    passed = all(v >= 8 for v in avg.values()) and all(v >= 7 for v in low.values())
    json.dump({'rows': rows, 'mean': avg, 'worst': low, 'passed': passed}, open(os.path.join(out, 'summary.json'), 'w'), indent=1)
    print('| seed | ' + ' | '.join(CRITERIA) + ' |'); print('|' + '---|' * (len(CRITERIA) + 1))
    for n, r in [*rows.items(), ('mean', avg), ('worst', low)]: print(f'| {n} | ' + ' | '.join(f'{r[c]:.1f}' for c in CRITERIA) + ' |')
    print('PASSED' if passed else 'not yet')


def digest(a_dir):
    """What the reviewers ask for, by weight, without the rest."""
    for f in sorted(glob.glob(os.path.join(a_dir, 'reviews', '*.json'))):
        d = json.load(open(f, encoding='utf-8')); n = os.path.basename(f)[:-5]
        if 'fixes' not in d: continue
        if n.startswith('set'): print(f"== {n} {d['score']}: {d['why']}\n   repeats: {d['repeats']}\n   fixes: {d['fixes']}\n   dull: {d['weakest_rooms']}"); continue
        print(f"== {n}: {d['main_weakness']}")
        for x in d['fixes']:
            if x.get('weight') == 'high': print(f"   [{x['criterion']}] {x['room']} {x['t']}: {x['problem']} -> {x['fix']}")


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    if '--digest' in sys.argv: digest(sys.argv[1])
    else: main()
