#!/bin/bash
# PlayMode tests through TestBridge: pm.sh [full.test.Name,…]; prints failures and the summary
cd /c/Users/chann/Kitchen
rm -f Temp/kitchen_tests.txt
bash AgentScripts/rc.sh | grep -q "failed: true" && { echo "does not compile"; bash AgentScripts/rc.sh | tail -5; exit 1; }
unity command editor set_auto_tick >/dev/null 2>&1
for t in 1 2 3; do unity command script eval --timeout 60 -- --code "return Kitchen.EditorTools.TestBridge.RunPlayMode(${1:+\"$1\"});" 2>&1 | grep -q started && break; sleep 6; done      # right after a reload the editor may not hear
for i in $(seq 1 ${2:-280}); do [ -f Temp/kitchen_tests.txt ] && break; sleep 2; done
head -1 Temp/kitchen_tests.txt
grep -v "^Passed\|^Skipped\|^RESULT" Temp/kitchen_tests.txt | cut -c1-600 | head -8
