#!/bin/bash
# the last N frames of the dev copy on one sheet: shot.sh out.png [n]
cd /c/Users/chann/Kitchen
python - "$1" "${2:-4}" <<'PY'
import sys,glob
from PIL import Image
fs=sorted(glob.glob("Recordings/game/dev/frames/*.png"))[-int(sys.argv[2]):]
ims=[Image.open(f).convert("RGB") for f in fs]
if len(ims)==1: ims[0].save(sys.argv[1])
else:
    o=Image.new("RGB",(1606,456*((len(ims)+1)//2)))
    for i,f in enumerate(ims): o.paste(f.resize((800,450)),((i%2)*806,(i//2)*456))
    o.save(sys.argv[1])
PY
