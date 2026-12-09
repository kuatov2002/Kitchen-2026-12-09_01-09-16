#!/bin/bash
# run PlayMode tests asynchronously and wait; optional filter
cd /c/Users/chann/Kitchen
if [ -n "$1" ]; then F="--filter $1"; else F=""; fi
unity command test run --caller plugin --skill unity-pipeline -- --mode playmode --async-tests true $F 2>&1 | tail -2
sleep 8
for i in $(seq 1 200); do
  unity status --until-ready --format json >/dev/null 2>&1
  out=$(unity command test status --caller plugin --skill unity-pipeline 2>&1)
  if echo "$out" | grep -qiE "^(status|state): *(completed|finished|done|idle)"; then break; fi
  sleep 5
done
echo "$out" | head -80
