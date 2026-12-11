#!/bin/bash
# one picture of each listed room of the running dev copy: tour.sh out.png 1 2 3
cd /c/Users/chann/Kitchen; out=$1; shift; D="timeout 60 python Tools/playtest/drive.py"; rm -rf Temp/tour; mkdir -p Temp/tour
for r in "$@"; do $D dev "hp 100" "room $r" >/dev/null; $D play '{"look_in_ms":1600}' >/dev/null; bash AgentScripts/shot.sh Temp/tour/$(printf %02d $r).png 1; done
python - "$out" <<'PY'
import sys,glob
from PIL import Image
fs=sorted(glob.glob("Temp/tour/*.png")); o=Image.new("RGB",(1606,456*((len(fs)+1)//2)))
for i,f in enumerate(fs): o.paste(Image.open(f).convert("RGB").resize((800,450)),((i%2)*806,(i//2)*456))
o.save(sys.argv[1])
PY
