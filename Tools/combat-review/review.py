"""External combat review through the LiteLLM proxy.

  python Tools/combat-review/review.py prepare --round N        # 720p copies, frame strips, materials
  python Tools/combat-review/review.py probe                     # 5 s clip: does Gemini see motion and hear sound?
  python Tools/combat-review/review.py review --round N          # 4 reviews: 2 models x (DESIGNER, TESTER)

Reads LITELLM_BASE_URL and LITELLM_API_KEY from the environment; the key is never printed or written.
Clips come from Recordings/combat/clips/<scenario>/<scenario>_1080.mp4 (+ timemap.md, metrics.json).
Answers go to Recordings/combat/reviews/round-N/.
"""
import argparse
import base64
import glob
import json
import os
import re
import subprocess
import sys
import time

import requests

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
CLIPS = os.path.join(ROOT, 'Recordings', 'combat', 'clips')
REVIEWS = os.path.join(ROOT, 'Recordings', 'combat', 'reviews')
SCENARIOS = ['combo_slimes', 'roll_toad', 'mole_ambush', 'plop_group', 'bong_block', 'mixed_hit_snack', 'full_clear']
MODELS = {'gemini': 'gemini-4-carbon', 'gpt': 'gpt-6.2-astra'}
CRITERIA = ['hit_impact', 'responsiveness', 'combo_flow', 'movement_and_roll', 'enemy_reactions_and_kills',
            'telegraph_readability_and_fairness', 'camera', 'sound', 'want_to_keep_playing']

PROMPT = """Your role: {role}

You review the combat of a 2D side-view action roguelite prototype: a deadpan cook, Tim, fights dungeon fauna with a frying pan in one locked room. You get gameplay clips with sound (or frame strips with timestamps), a time map of each clip, a table of measured timings and the design rules below.

Judge feel: how responsive, punchy and satisfying the combat is, and how readable and fair the enemies are. Part of the art is placeholder flat shapes: judge timing, motion, feedback and sound, not drawing quality.

Fixed design rules. Do not propose breaking them; if you think one hurts the feel, say so under rule_concerns.
- No parry. A dodge roll gives 0.35 s of invulnerability.
- Enemy windups last at least 0.5 s.
- Danger is shown only by flat magenta shapes plus a warning sound.
- No damage numbers, button prompts or text tutorials.
- No vignette, depth of field, chromatic aberration or colour grading.
- Weapon smears are drawn in the frames; there are no trails.
- Screen shake and flashes can be turned off.

DESIGNER: a senior combat designer who has shipped melee action games, with Dead Cells and Hades as the bar. Go frame by frame: anticipation, contact, hit-stop, reaction, recovery, cancel windows, input response, and the rhythm of telegraph, dodge and punish.
TESTER: a playtester who loves action roguelites and sees this game for the first time. Say moment by moment what you feel, where it is great, floaty, sluggish, mushy, confusing or unfair, and whether you want to keep fighting.

Score each criterion from 1 to 10. 10 is as satisfying as the best moments of Dead Cells or Hades, 7 is a solid indie game, 5 works but feels flat. Do not inflate: every score below 9 needs at least one concrete fix.
Criteria: hit_impact, responsiveness, combo_flow, movement_and_roll, enemy_reactions_and_kills, telegraph_readability_and_fairness, camera, sound, want_to_keep_playing.

Return JSON only:
{{"scores": {{"<criterion>": {{"score": 0, "why": ""}}}},
 "best_moments": [{{"clip": "", "t": "", "what": ""}}],
 "issues": [{{"severity": "must|should|could", "criterion": "", "clip": "", "t": "", "observation": "", "fix": "a concrete change, with numbers where possible"}}],
 "rule_concerns": [""]}}"""

CONTEXT = """Context (not part of the rules): the player is controlled by a scripted bot through a virtual gamepad, the
same input path as a human. Clips run at a fixed 60 fps step with a fixed seed. Tim's attack, roll, jump and hurt
frames, the mole and all puffs/dust/stars are placeholder flat shapes; the run cycle, toad idle/inflate/release,
slime hop/death and the impact sparks are approved final art. Sounds are synthesized placeholders. The bot is not a
human: judge the game's responses, not the bot's decisions. Enemies: truffle slime (light, leaps onto Tim's spot),
spore toad (heavy, 0.8 s inflate then a spore exhale that hurts for 0.3 s), moss mole (burrows, a stripe burns
0.5 s under Tim, then it jumps up). Fixed by other design pages (not up for change here): run speed is locked to the
approved run cycle's stride (2.3 Tim heights/s), and the locked-room camera shows the whole arena at a fixed size."""


def env():
    base = os.environ.get('LITELLM_BASE_URL', '').rstrip('/')
    key = os.environ.get('LITELLM_API_KEY', '')
    if not base or not key:
        sys.exit('LITELLM_BASE_URL / LITELLM_API_KEY are not set')
    return base, key


def ffmpeg():
    return 'ffmpeg'


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        raise RuntimeError(' '.join(cmd[:4]) + ' failed: ' + r.stderr[-800:])
    return r


def duration(path):
    r = run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'default=nk=1:nw=1', path])
    return float(r.stdout.strip())


def make_720(src, dst, max_mb=14.0):
    dur = duration(src)
    kbps = int(min(2600, (max_mb * 8 * 1024) / max(dur, 1) - 140))
    run([ffmpeg(), '-y', '-v', 'error', '-i', src, '-vf', 'scale=1280:720', '-c:v', 'libx264', '-preset', 'medium',
         '-b:v', f'{kbps}k', '-maxrate', f'{kbps}k', '-bufsize', f'{kbps * 2}k', '-r', '60', '-c:a', 'aac', '-b:a', '128k', dst])
    return os.path.getsize(dst) / 1e6


KEY = re.compile(r'\| ([\d,\.]+) \| (\d+) \| (.+?) \|')


def key_moments(timemap, limit=6):
    """Contacts, kills, rolls, telegraph starts, blocks, hurts: spaced at least 0.9 s apart."""
    pri = [('hit:', 'contact'), ('tim: plop_land', 'plop landing'), ('tim: block', 'bong block'),
           ('tim: hurt', 'Tim hit'), ('windup_start', 'telegraph'), ('tim: roll', 'roll'), ('tim: snack_done', 'snack')]
    out = []
    for line in open(timemap, encoding='utf-8'):
        m = KEY.match(line.strip())
        if not m:
            continue
        t = float(m.group(1).replace(',', '.'))
        what = m.group(3)
        for k, label in pri:
            if k in what:
                out.append((t, label, what))
                break
    picked = []
    for p in sorted(out, key=lambda x: [k for k, _ in pri].index(next(k for k, l in pri if l == x[1]))):
        if all(abs(p[0] - q[0]) >= 0.9 for q in picked):
            picked.append(p)
        if len(picked) >= limit:
            break
    return sorted(picked)


def strip(clip, t, label, out_png, offsets=(-3, 0, 2, 4, 6, 8)):
    """One row of frames around time t (offsets in 60 fps frames) with timestamps."""
    from PIL import Image, ImageDraw
    tmp = out_png + '.d'
    os.makedirs(tmp, exist_ok=True)
    frames = []
    for k in offsets:
        tt = max(0.0, t + k / 60.0)
        f = os.path.join(tmp, f'{k}.png')
        run([ffmpeg(), '-y', '-v', 'error', '-ss', f'{tt:.4f}', '-i', clip, '-frames:v', '1', '-vf', 'scale=480:-1', f])
        frames.append((k, tt, Image.open(f).convert('RGB')))
    w, h = frames[0][2].size
    sheet = Image.new('RGB', (w * len(frames), h + 26), (20, 14, 22))
    d = ImageDraw.Draw(sheet)
    for i, (k, tt, im) in enumerate(frames):
        sheet.paste(im, (i * w, 26))
        d.text((i * w + 6, 6), f't={tt:.3f}s  ({k:+d}f)', fill=(255, 240, 200))
    d.text((6, h + 10), '', fill=(255, 255, 255))
    sheet.save(out_png)
    for f in os.listdir(tmp):
        os.remove(os.path.join(tmp, f))
    os.rmdir(tmp)
    return f'{os.path.basename(clip)} @ {t:.2f}s: {label}'


def measurements():
    rows = []
    for sc in SCENARIOS:
        p = os.path.join(CLIPS, sc, 'metrics.json')
        if not os.path.exists(p):
            continue
        m = json.load(open(p, encoding='utf-8'))
        rows.append(f'- {sc}: input->first attack frame (frames) {m.get("input_to_attack_frame_frames")}; '
                    f'attack-1 start->contact ms {m.get("attack1_start_to_contact_ms")}; hit-stop frames {m.get("hitstop_frames")}; '
                    f'windups s {m.get("windup_s")}; punish windows s {m.get("punish_s")}')
    tests = os.path.join(ROOT, 'Recordings', 'combat', 'measurements.md')
    extra = open(tests, encoding='utf-8').read() if os.path.exists(tests) else ''
    return 'Measured timings (from the game\'s own log at a fixed 60 fps step):\n' + '\n'.join(rows) + '\n\n' + extra


def prepare(rnd):
    out = os.path.join(REVIEWS, f'round-{rnd}')
    os.makedirs(os.path.join(out, 'strips'), exist_ok=True)
    manifest = {'clips': [], 'strips': []}
    for sc in SCENARIOS:
        src = os.path.join(CLIPS, sc, f'{sc}_1080.mp4')
        if not os.path.exists(src):
            print('missing clip', sc)
            continue
        dst = os.path.join(CLIPS, sc, f'{sc}_720.mp4')
        mb = make_720(src, dst)
        manifest['clips'].append({'scenario': sc, 'path': dst, 'mb': round(mb, 2), 'seconds': round(duration(dst), 2)})
        tm = os.path.join(CLIPS, sc, 'timemap.md')
        for i, (t, label, what) in enumerate(key_moments(tm)):
            png = os.path.join(out, 'strips', f'{sc}_{i}.png')
            manifest['strips'].append({'scenario': sc, 'png': png, 'caption': strip(dst, t, f'{label} ({what})', png)})
        print(sc, f'{mb:.1f} MB', len([s for s in manifest['strips'] if s['scenario'] == sc]), 'strips')
    json.dump(manifest, open(os.path.join(out, 'manifest.json'), 'w', encoding='utf-8'), indent=1)


def b64(path):
    return base64.b64encode(open(path, 'rb').read()).decode('ascii')


def call(model, content, max_tokens=32000, retries=3, json_mode=False):
    base, key = env()
    body = {'model': model, 'messages': [{'role': 'user', 'content': content}], 'max_tokens': max_tokens, 'temperature': 0.4}
    if json_mode:
        body['response_format'] = {'type': 'json_object'}
    for a in range(retries):
        try:
            r = requests.post(base + '/v1/chat/completions', headers={'Authorization': 'Bearer ' + key}, json=body, timeout=900)
            if r.status_code == 200:
                ch = r.json()['choices'][0]
                if ch.get('finish_reason') == 'length':
                    print('  warning: answer cut by the token limit')
                return ch['message']['content']
            err = f'HTTP {r.status_code}: {r.text[:600]}'
        except requests.RequestException as e:
            err = str(e)[:600]
        print(f'  {model} attempt {a + 1} failed: {err}')
        time.sleep(10 * (a + 1))
    raise RuntimeError(f'{model}: {err}')


def video_part(path):
    return {'type': 'file', 'file': {'file_data': 'data:video/mp4;base64,' + b64(path), 'format': 'video/mp4'}}


def image_part(path):
    return {'type': 'image_url', 'image_url': {'url': 'data:image/png;base64,' + b64(path)}}


def probe():
    src = os.path.join(CLIPS, 'combo_slimes', 'combo_slimes_720.mp4')
    dst = os.path.join(REVIEWS, 'probe_5s.mp4')
    os.makedirs(REVIEWS, exist_ok=True)
    run([ffmpeg(), '-y', '-v', 'error', '-ss', '1.5', '-t', '5', '-i', src, '-c:v', 'libx264', '-crf', '24', '-c:a', 'aac', dst])
    q = ('This is a 5 second gameplay clip with sound. 1) Describe the motion you see second by second '
         '(who moves where, what attacks). 2) Describe every sound you hear and at which second. '
         'If you cannot hear audio, say exactly "NO AUDIO". Answer in plain text.')
    ans = call(MODELS['gemini'], [{'type': 'text', 'text': q}, video_part(dst)], 2000)
    open(os.path.join(REVIEWS, 'probe_answer.txt'), 'w', encoding='utf-8').write(ans)
    print(ans)


def parse_json(text):
    t = text.strip()
    t = re.sub(r'^```(?:json)?\s*', '', t)
    t = re.sub(r'\s*```$', '', t)
    i, j = t.find('{'), t.rfind('}')
    return json.loads(t[i:j + 1])


def review(rnd, only=None, video=True):
    out = os.path.join(REVIEWS, f'round-{rnd}')
    man = json.load(open(os.path.join(out, 'manifest.json'), encoding='utf-8'))
    maps = []
    for c in man['clips']:
        tm = os.path.join(CLIPS, c['scenario'], 'timemap.md')
        maps.append(f"### clip {c['scenario']} ({c['seconds']} s)\n" + open(tm, encoding='utf-8').read())
    common = CONTEXT + '\n\n' + measurements() + '\n\nTime maps of the clips:\n\n' + '\n\n'.join(maps)
    for mk, model in MODELS.items():
        if only and mk != only:
            continue
        for role in ('DESIGNER', 'TESTER'):
            path = os.path.join(out, f'{mk}_{role.lower()}.json')
            if os.path.exists(path):
                print('exists', path)
                continue
            content = [{'type': 'text', 'text': PROMPT.format(role=role)}, {'type': 'text', 'text': common}]
            if mk == 'gemini' and video:
                for c in man['clips']:
                    content.append({'type': 'text', 'text': f"Clip {c['scenario']} (video with sound):"})
                    content.append(video_part(c['path']))
            else:
                content.append({'type': 'text', 'text': 'Frame strips of key moments (each row: frames around one moment, timestamps on top):'})
                for s in man['strips']:
                    content.append({'type': 'text', 'text': s['caption']})
                    content.append(image_part(s['png']))
            print('asking', model, role)
            data = None
            for attempt in range(2):
                raw = call(model, content, json_mode=True)
                open(path.replace('.json', '.raw.txt'), 'w', encoding='utf-8').write(raw)
                try:
                    data = parse_json(raw)
                    break
                except Exception as e:  # keep the raw answer and ask again once
                    print('  JSON parse failed:', e)
                    data = {'parse_error': str(e)}
            if 'parse_error' in data:
                continue
            json.dump(data, open(path, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
            if 'scores' in data:
                print('  ', {k: v.get('score') for k, v in data['scores'].items()})


def summary(rnd):
    out = os.path.join(REVIEWS, f'round-{rnd}')
    table = {}
    issues = []
    for f in sorted(glob.glob(os.path.join(out, '*_*.json'))):
        if f.endswith('manifest.json'):
            continue
        d = json.load(open(f, encoding='utf-8'))
        name = os.path.basename(f)[:-5]
        table[name] = {k: d.get('scores', {}).get(k, {}).get('score') for k in CRITERIA}
        for i in d.get('issues', []):
            issues.append((name, i))
    print('| criterion | ' + ' | '.join(table) + ' |')
    print('|---|' + '---|' * len(table))
    for k in CRITERIA:
        print(f'| {k} | ' + ' | '.join(str(table[n][k]) for n in table) + ' |')
    print()
    for n, i in issues:
        print(f"[{n}] {i.get('severity')} {i.get('criterion')} {i.get('clip')} {i.get('t')}: {i.get('observation')} -> {i.get('fix')}")


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('cmd', choices=['prepare', 'probe', 'review', 'summary'])
    ap.add_argument('--round', type=int, default=1)
    ap.add_argument('--only', choices=['gemini', 'gpt'])
    ap.add_argument('--strips-only', action='store_true', help='send Gemini frame strips instead of video')
    a = ap.parse_args()
    if a.cmd == 'prepare':
        prepare(a.round)
    elif a.cmd == 'probe':
        probe()
    elif a.cmd == 'review':
        review(a.round, a.only, video=not a.strips_only)
    else:
        summary(a.round)
