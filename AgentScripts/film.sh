#!/bin/bash
# film.sh <out.png> <n> <ms> [plan-json]: plays n looks of ms each and puts their last frames on one sheet (2 columns)
cd /c/Users/chann/Kitchen; D="python Tools/playtest/drive.py"; P=${4:-'{}'}; mkdir -p Temp/v
for k in $(seq 1 $2); do J=$(python -c "import json,sys; d=json.loads(sys.argv[1]); d['look_in_ms']=$3; print(json.dumps(d))" "$P"); $D play "$J" >/dev/null; bash AgentScripts/shot.sh Temp/v/f$k.png 1; done
python - "$1" $2 <<'PY'
import sys
from PIL import Image
n=int(sys.argv[2]); o=Image.new("RGB",(1286,366*((n+1)//2)))
for i in range(n): o.paste(Image.open(f"Temp/v/f{i+1}.png").convert("RGB").resize((640,360)),((i%2)*646,(i//2)*366))
o.save(sys.argv[1])
PY
