#!/bin/bash
# evaluate C# in the editor: ev.sh 'return 1;'
cd /c/Users/chann/Kitchen
unity command script eval --timeout 400 -- --code "$1" 2>&1 | grep -v "^$" | tail -${2:-12}
