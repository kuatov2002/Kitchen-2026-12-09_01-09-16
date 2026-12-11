"""Tim's animations: frames -> game-ready sheet, JSON, GIFs, MP4s, and one 60 fps clip of state changes for the review.

Workspace: References/v12/anims/<name>/f00.png ... + spec.json {frame_ms, loop, hit_frame}. Frames are 512x512, pivot (256, 500).
usage: python anim.py import            take the current candidates (v9 idle, v11 roll/hurt/attack, approved run) into the workspace
       python anim.py build [NAME ...]  sheet, JSON, GIFs, MP4 per animation -> <ws>/out/<name>/
       python anim.py chain             60 fps clip of the state changes + transition pairs -> <ws>/out/_chain/
       python anim.py ship NAME ...     copy the built files into wiki/_attachments/game-ready/tim/pan/ as __approved"""
import glob, json, os, shutil, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
REF = "C:/Users/chann/References/"
WS = REF + "v12/"
GAME_READY = os.path.join(ROOT, 'wiki', '_attachments', 'game-ready', 'tim', 'pan')
WALL = (0x4f, 0x2c, 0x4f)      # cellar wall, as the v11 transition previews
GRAY = (128, 128, 128)
PIVOT = {"x_px": 256, "y_px_from_top": 500, "x_norm": 0.5, "y_norm_from_bottom": 0.0234}
# the order a player meets the states in: every change here is a change the game makes (Player.cs)
CHAIN = [("tim_idle", 2), ("tim_run", 3), ("tim_idle", 1), ("tim_pan-attack-1", 1), ("tim_pan-attack-2", 1), ("tim_pan-attack-3", 1),
         ("tim_idle", 1), ("tim_run", 2), ("tim_roll", 1), ("tim_run", 2), ("tim_jump-rise", 3), ("tim_jump-fall", 3), ("tim_run", 2),
         ("tim_pan-attack-1", 1), ("tim_idle", 1), ("tim_hurt", 1), ("tim_idle", 2), ("tim_roll", 1), ("tim_idle", 2)]


def adir(name): return WS + f"anims/{name}/"
def odir(name): return WS + f"out/{name}/"


def load(name):
    d = adir(name); spec = json.load(open(d + "spec.json"))
    fr = [np.array(Image.open(p).convert("RGBA")) for p in sorted(glob.glob(d + "f[0-9][0-9].png"))]
    assert len(fr) == len(spec["frame_ms"]), f"{name}: {len(fr)} frames, {len(spec['frame_ms'])} timings"
    return fr, spec


def save(name, frames, frame_ms, loop, hit_frame=None):
    d = adir(name); os.makedirs(d, exist_ok=True)
    for p in glob.glob(d + "f[0-9][0-9].png"): os.remove(p)
    for i, f in enumerate(frames): Image.fromarray(f).save(d + f"f{i:02d}.png")
    json.dump(dict(frame_ms=list(frame_ms), loop=loop, hit_frame=hit_frame), open(d + "spec.json", "w"))


def cut(sheet):
    im = np.array(Image.open(sheet).convert("RGBA")); return [im[:, k:k + 512].copy() for k in range(0, im.shape[1], 512)]


def import_current():
    v9, v11 = REF + "v9/01_tim/pan/", REF + "v11/01_tim/pan/"
    save("tim_idle", cut(v9 + "tim_idle/tim_idle_sheet__candidate.png"), [125] * 8, True)
    save("tim_run", cut(GAME_READY + "/tim_run_sheet__approved.png"), [83] * 8, True)
    save("tim_roll", cut(v11 + "tim_dodge-roll/tim_dodge-roll_sheet__candidate.png"), [45] * 8, False)   # 0.36 s = FeelSettings.rollDuration
    save("tim_hurt", cut(v11 + "tim_hurt/tim_hurt_sheet__candidate.png"), [83] * 3, False)
    save("tim_pan-attack-1", cut(v11 + "tim_pan-attack/tim_pan-attack_sheet__candidate.png"), [134, 67, 134, 67, 67], False, 1)


def on(f, bg, scale=1.0):
    im = Image.fromarray(f)
    if scale != 1.0: im = im.resize((round(512 * scale), round(512 * scale)), Image.LANCZOS)
    b = Image.new("RGBA", im.size, bg + (255,)); b.alpha_composite(im); return b.convert("RGB")


def ffmpeg_mp4(frames_rgb, fps, path):
    """frames at a fixed fps -> h264 mp4 (Gemini reads mp4)."""
    tmp = path + ".d"; shutil.rmtree(tmp, ignore_errors=True); os.makedirs(tmp)
    for i, im in enumerate(frames_rgb): im.save(tmp + f"/{i:05d}.png")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-framerate", str(fps), "-i", tmp + "/%05d.png", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                    "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", path], check=True)
    shutil.rmtree(tmp)


def at60(frames, ms, repeat=1):
    """Each frame held for its ms at 60 fps."""
    out = []
    for _ in range(repeat):
        for f, m in zip(frames, ms): out += [f] * max(1, round(m * 60 / 1000))
    return out


def labelled(f, text, bg, scale=.75):
    im = on(f, bg, scale); ImageDraw.Draw(im).text((6, 4), text, fill=(255, 255, 255)); return im


def build(name):
    fr, spec = load(name); o = odir(name); os.makedirs(o, exist_ok=True); ms = spec["frame_ms"]
    sheet = Image.new("RGBA", (512 * len(fr), 512))
    for i, f in enumerate(fr): sheet.paste(Image.fromarray(f), (512 * i, 0))
    sheet.save(o + f"{name}_sheet.png")
    js = dict(name=name, weapon="pan", frame_ms=ms, fps=round(1000 / (sum(ms) / len(ms))), loop=spec["loop"], hit_frame=spec.get("hit_frame"),
              cell_size=[512, 512], sheet=f"{name}_sheet__approved.png", sheet_layout="1 row, Grid by Cell Size", pivot=PIVOT, world_scale=1.0)
    json.dump(js, open(o + f"{name}.json", "w"), indent=1)
    ims = [on(f, GRAY) for f in fr]
    ims[0].save(o + f"{name}.gif", save_all=True, append_images=ims[1:], duration=ms, loop=0, disposal=2)
    # review strip: numbered frames with timing, the pivot line drawn
    st = Image.new("RGB", (256 * len(fr), 256 + 18), (40, 40, 40)); d = ImageDraw.Draw(st)
    for i, f in enumerate(fr):
        st.paste(on(f, GRAY, .5), (256 * i, 18)); d.line([(256 * i, 18 + 250), (256 * i + 255, 18 + 250)], fill=(255, 80, 80))
        d.text((256 * i + 4, 3), f"frame {i + 1}  {ms[i]} ms" + ("  HIT" if spec.get("hit_frame") == i else ""), fill=(255, 255, 255))
    st.save(o + f"{name}_strip.png")
    rep = 4 if spec["loop"] else 1
    seq = at60(fr, ms, rep) if spec["loop"] else at60(fr, ms) + [fr[-1]] * 30   # one-shots hold the last frame 0.5 s
    ffmpeg_mp4([on(f, WALL) for f in seq], 60, o + f"{name}.mp4")


def chain():
    o = WS + "out/_chain/"; os.makedirs(o, exist_ok=True); have = {}
    for n, _ in CHAIN:
        if n not in have and os.path.exists(adir(n) + "spec.json"): have[n] = load(n)
    seq, pairs, prev, log, t = [], [], None, [], 0.0
    for n, rep in CHAIN:
        if n not in have: continue
        fr, spec = have[n]
        if prev is not None and prev[0] != n: pairs.append((prev[0], prev[1], n, fr[0]))
        ms = spec["frame_ms"]
        log.append(f"{t:5.2f} s  {n}")
        for f, m in zip(fr * rep, ms * rep):
            k = max(1, round(m * 60 / 1000)); seq += [labelled(f, n, WALL)] * k; t += k / 60
        prev = (n, fr[-1])
    ffmpeg_mp4(seq, 60, o + "chain.mp4"); open(o + "chain.txt", "w").write("\n".join(log))
    # transition pairs: last frame of A | first frame of B | both over each other (B on top, half transparent)
    row = 200; img = Image.new("RGB", (row * 3 + 260, row * len(pairs)), (40, 40, 40)); d = ImageDraw.Draw(img)
    for k, (a, fa, b, fb) in enumerate(pairs):
        A, Bm = on(fa, GRAY, row / 512), on(fb, GRAY, row / 512)
        img.paste(A, (0, k * row)); img.paste(Bm, (row, k * row)); img.paste(Image.blend(A, Bm, .5), (2 * row, k * row))
        d.text((3 * row + 8, k * row + 80), f"{k + 1}. {a} (last)\n-> {b} (first)", fill=(255, 255, 255))
    img.save(o + "pairs.png"); return pairs


def ship(name):
    o = odir(name); os.makedirs(GAME_READY, exist_ok=True)
    for src, dst in ((f"{name}_sheet.png", f"{name}_sheet__approved.png"), (f"{name}.json", f"{name}__approved.json"), (f"{name}.gif", f"{name}__approved.gif")):
        shutil.copyfile(o + src, os.path.join(GAME_READY, dst))


if __name__ == "__main__":
    cmd, args = sys.argv[1], sys.argv[2:]
    if cmd == "import": import_current()
    elif cmd == "build":
        for n in args or sorted(os.listdir(WS + "anims")): build(n); print("built", n)
    elif cmd == "chain": print(len(chain()), "transitions")
    elif cmd == "ship":
        for n in args: ship(n); print("shipped", n)
