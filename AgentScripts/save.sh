#!/bin/bash
# a save standing at the door of a biome or a boss, with what a run usually has by then:
# save.sh <name> <biome> "<dish[:rarity] ...>" "<gadget ...>" [weapon[/style]] [base save] [seed]
cd /c/Users/chann/Kitchen
D="timeout 60 python Tools/playtest/drive.py"
timeout 120 bash AgentScripts/go.sh --save Recordings/game/saves/${6:-demo-3-guests} --seed ${7:-21} >/dev/null
$D dev run >/dev/null; $D play '{"look_in_ms":3500}' >/dev/null
W=${5:-pan}; $D dev "weapon ${W/\// }" "give 25" >/dev/null
for d in $3; do $D dev "dish ${d/:/ }" >/dev/null; done
i=0; for g in $4; do $D dev "gadget $g $i" >/dev/null; i=$((i+1)); done
$D dev "go $2" >/dev/null; $D play '{"look_in_ms":3500}' | grep "^t="; $D dev state | tail -1 | cut -c1-160
timeout 20 python Tools/playtest/drive.py stop >/dev/null 2>&1; sleep 2
rm -rf Recordings/game/saves/$1; cp -r Recordings/game/dev/save Recordings/game/saves/$1
python - "$1" <<'PY'
import json,sys
d=json.load(open(f"Recordings/game/saves/{sys.argv[1]}/run.json",encoding="utf-8"))
print(sys.argv[1], d["biome"], d["place"], d["weapon"], [x["id"] for x in d["dishes"]], d["utensils"], "hp",d["hp"], "snacks",d["snacks"])
PY
