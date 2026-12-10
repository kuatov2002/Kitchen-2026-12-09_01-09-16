#!/bin/bash
# five typical frames of the cellar stage + the critic: frames.sh
cd /c/Users/chann/Kitchen
bash AgentScripts/go.sh >/dev/null; P="python Tools/playtest/drive.py"; F=Recordings/game/slice/frames;  sh() { bash AgentScripts/shot.sh "$F/$1.png" 1; }
$P dev "room 2" "hp 62" >/dev/null; $P play '{"stick":{"x":1,"y":0},"look_in_ms":1700}' >/dev/null; sh fight; $P dev "give 30" "room 10" >/dev/null; $P play '{"look_in_ms":300}' > /dev/null; $P dev "to Campfire x" >/dev/null
$P play '{"stick":{"x":0,"y":0},"look_in_ms":600}' >/dev/null; sh camp; $P play '{"press":[{"button":"B","at_ms":0}],"look_in_ms":1000}' >/dev/null; sh cards; $P play '{"press":[{"button":"A","at_ms":0}],"look_in_ms":900}' >/dev/null
$P dev "room 14" >/dev/null; $P play '{"stick":{"x":1,"y":0},"look_in_ms":1600}' >/dev/null; sh fight2; $P dev "die">/dev/null; $P play '{"stick":{"x":0,"y":0},"look_in_ms":3800}' '{"press":[{"button":"A","at_ms":0},{"button":"A","at_ms":400},{"button":"A","at_ms":800},{"button":"A","at_ms":1200},{"button":"A","at_ms":1600},{"button":"A","at_ms":2000},{"button":"A","at_ms":2400},{"button":"A","at_ms":2800},{"button":"A","at_ms":3200}],"look_in_ms":4000}' >/dev/null; sh tavern
$P stop
python Tools/art/game_frames.py $F/critic.json $F/fight.png $F/camp.png $F/cards.png $F/fight2.png $F/tavern.png
