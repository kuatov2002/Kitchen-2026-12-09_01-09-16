#!/bin/bash
cd /c/Users/chann/Kitchen
for sc in combo_slimes roll_toad mole_ambush plop_group bong_block mixed_hit_snack full_clear; do
  max=30; [ "$sc" = "full_clear" ] && max=75
  timeout 1500 bash AgentScripts/bot.sh $sc true $max > /dev/null 2>&1
  d=$(ffprobe -v error -show_entries format=duration -of default=nk=1:nw=1 Recordings/combat/clips/$sc/${sc}_1080.mp4 2>/dev/null)
  echo "$sc duration=$d $(grep -c 'tim: hurt' Recordings/combat/clips/$sc/timemap.md) hurts, $(grep -c 'tim: death' Recordings/combat/clips/$sc/timemap.md) deaths, $(grep -c ': pop' Recordings/combat/clips/$sc/timemap.md) pops"
done
