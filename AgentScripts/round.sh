#!/bin/bash
# how the players of a round are doing: round.sh slice/round-1
cd /c/Users/chann/Kitchen/Recordings/game/$1
for d in */; do p=${d%/}; [ -f $p/turns.jsonl ] || continue
 n=$(wc -l < $p/turns.jsonl); age=$(( $(date +%s) - $(stat -c %Y $p/turns.jsonl) )); f=$(tail -1 $p/turns.jsonl | grep -o '"frame": [0-9]*' | head -1 | grep -o '[0-9]*')
 echo "$p: ходов $n, игра $((f/60)) c, молчит $age c, заметок $(cat $p/notes.jsonl 2>/dev/null | wc -l), отчёт $([ -f $p/report.json ] && echo да || echo нет), ошибок $(grep -c Exception $p/player.log)"; done
