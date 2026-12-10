"""strip2.py out.png f1 f2 ... : frames of Recordings/game/dev side by side (2 columns)"""
import sys
from PIL import Image
D = "Recordings/game/dev/frames/"
fs = [Image.open(f if "/" in f or "\\" in f else D + f"f{int(f):06d}.png").convert("RGB").resize((800, 450)) for f in sys.argv[2:]]
o = Image.new("RGB", (1606, 456 * ((len(fs) + 1) // 2)))
for i, f in enumerate(fs):
    o.paste(f, ((i % 2) * 806, (i // 2) * 456))
o.save(sys.argv[1])
