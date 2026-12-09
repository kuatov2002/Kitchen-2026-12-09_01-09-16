#!/bin/bash
# usage: bot.sh <scenario> <record true|false> [maxSeconds]
cd /c/Users/chann/Kitchen
SC=$1; REC=${2:-false}; MAX=${3:-30}
unity command editor set_auto_tick --caller plugin --skill unity-pipeline >/dev/null 2>&1
unity command editor.playmode set_run_in_background --caller plugin --skill unity-pipeline >/dev/null 2>&1
unity command script eval --caller plugin --skill unity-pipeline -- --code "return Kitchen.EditorTools.BotRunner.Run(\"$SC\", $REC, 1234, ${MAX}f);" 2>&1 | tail -1
sleep 5
unity status --until-ready --format json >/dev/null 2>&1
for i in $(seq 1 400); do
  st=$(unity command editor status --caller plugin --skill unity-pipeline 2>/dev/null | grep '^playMode:' | awk '{print $2}')
  if [ "$st" = "stopped" ]; then break; fi
  sleep 3
done
echo "playMode=$st after ~$((i*3))s"
ls Recordings/combat/clips/$SC/ 2>/dev/null
