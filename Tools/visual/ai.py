"""Requests of the visual work: drawing (gpt-6.2-astra) and judging (gemini-4-carbon) through LiteLLM, counted in Recordings/visual/calls.txt.
Reuses Tools/art/make.py (draw, post) and Tools/combat-review/review.py (call, video and picture parts). The key is never printed."""
import base64
import io
import os
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(ROOT, 'Tools', 'art')); sys.path.insert(0, os.path.join(ROOT, 'Tools', 'combat-review'))
import make  # noqa: E402
import review as cr  # noqa: E402

REC = os.path.join(ROOT, 'Recordings', 'visual')
REFS = os.path.join(ROOT, 'wiki', '_attachments', 'refs')
STYLE = [os.path.join(REFS, n) for n in ('a_02a.png', 'a_02e.png', 'a_04d.png')]
make.WORK = REC                          # make.count() writes its line per request here
os.makedirs(REC, exist_ok=True)


def ready():
    return bool(os.environ.get('LITELLM_BASE_URL') and os.environ.get('LITELLM_API_KEY'))


def draw(prompt, size, transparent, refs, mask=None):
    """One picture. refs: absolute paths, sent in order (the first is what the prompt calls 'image 1').
    mask: an edit of refs[0] where the mask is transparent; everything opaque in the mask stays as it was."""
    content = [{'type': 'input_text', 'text': 'Call the image_generation tool once. Pass it the prompt below word for word: do not shorten it, '
                'do not rephrase it, keep every constraint.\n\n' + prompt}]
    for r in refs:
        im = Image.open(r).convert('RGBA' if mask is not None and r == refs[0] else 'RGB')
        if mask is None: im.thumbnail((1536, 1536))
        content.append({'type': 'input_image', 'image_url': make.png64(im)})
    tool = {'type': 'image_generation', 'quality': 'high', 'size': size, 'output_format': 'png', 'background': 'transparent' if transparent else 'opaque'}
    if mask is not None: tool['input_image_mask'] = {'image_url': make.png64(mask)}
    d = make.post('/v1/responses', make.DRAW, {'input': [{'role': 'user', 'content': content}], 'tools': [tool], 'tool_choice': {'type': 'image_generation'}})
    for o in d['output']:
        if o['type'] == 'image_generation_call' and o.get('result'):
            return Image.open(io.BytesIO(base64.b64decode(o['result']))).convert('RGBA')
    raise RuntimeError('no image in the answer')


def judge(content, json_mode=True):
    """content: chat parts (text(), picture(), video()). Returns the parsed JSON (or text)."""
    for _ in range(3):
        raw = cr.call(make.JUDGE, content, json_mode=json_mode)
        make.count(make.JUDGE, True)
        if not json_mode: return raw
        try: return cr.parse_json(raw)
        except ValueError: print('  judge: unreadable answer, asking again', flush=True)
    raise RuntimeError('the judge gave no JSON three times')


def text(s): return {'type': 'text', 'text': s}
def picture(path): return cr.image_part(path)
def video(path): return cr.video_part(path)


def spent():
    """Requests so far, by model and outcome."""
    p = os.path.join(REC, 'calls.txt')
    if not os.path.exists(p): return {}
    out = {}
    for line in open(p):
        out[line.strip()] = out.get(line.strip(), 0) + 1
    return out
