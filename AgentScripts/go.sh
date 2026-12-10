#!/bin/bash
# a fresh dev copy standing in the first room: go.sh [drive start args]
cd /c/Users/chann/Kitchen
python Tools/playtest/drive.py stop >/dev/null 2>&1
python Tools/playtest/drive.py start "$@" >/dev/null
python Tools/playtest/drive.py play '{"press":[{"button":"A","at_ms":0}],"look_in_ms":1200}' '{"press":[{"button":"A","at_ms":0},{"button":"A","at_ms":600},{"button":"A","at_ms":1200},{"button":"A","at_ms":1800},{"button":"A","at_ms":2400}],"look_in_ms":4500}' | grep "^t="
