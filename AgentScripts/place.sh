#!/bin/bash
# a dev copy standing in a biome, its rooms listed: place.sh mine [seed]
cd /c/Users/chann/Kitchen
D="timeout 60 python Tools/playtest/drive.py"
timeout 120 bash AgentScripts/go.sh --save Recordings/game/saves/demo-3-guests --seed ${2:-11} >/dev/null
$D dev run >/dev/null
$D play '{"look_in_ms":3500}' >/dev/null
$D dev "go $1" | tail -1
$D play '{"look_in_ms":3500}' | grep "^t="
$D dev rooms | tail -1
