#!/bin/bash
# compile, (optionally) rebuild the scene, build the playtest copy: pb.sh [scene]
cd /c/Users/chann/Kitchen
python Tools/playtest/drive.py stop >/dev/null 2>&1; python Tools/polish/sandbox.py stop >/dev/null 2>&1; sleep 1
bash AgentScripts/rc.sh | tail -n +2 | grep -v "^errors: \[\]"
[ "$1" = "scene" ] && bash AgentScripts/ev.sh 'return Kitchen.EditorTools.GameSceneBuilder.Build();' 2
timeout 600 unity command script run --timeout 590 -- --file AgentScripts/BuildPlaytest.cs 2>&1 | grep -E "result|error" | head -5
