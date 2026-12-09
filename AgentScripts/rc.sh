#!/bin/bash
# recompile and wait; print errors
cd /c/Users/chann/Kitchen
unity command script recompile --caller plugin --skill unity-pipeline >/dev/null 2>&1
sleep 2
for i in $(seq 1 60); do
  out=$(unity command script recompile_status --caller plugin --skill unity-pipeline 2>/dev/null)
  st=$(echo "$out" | grep '^status:' | awk '{print $2}')
  if [ "$st" = "completed" ] || [ "$st" = "up_to_date" ]; then break; fi
  sleep 3
done
echo "$out" | head -3
echo "$out" | grep '^errors:' | python -c "import sys,json; l=sys.stdin.read().strip(); l=l[len('errors: '):] if l else '[]'; [print(e) for e in json.loads(l)[:40]]"
