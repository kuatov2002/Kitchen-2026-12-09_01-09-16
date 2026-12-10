#!/bin/bash
# errors and warnings of the console since the last clear
cd /c/Users/chann/Kitchen
unity command console get --format json 2>/dev/null | python -c "
import sys,json
t=sys.stdin.read()
try: d=json.loads(t)
except Exception: print(t[-1500:]); sys.exit()
e=d.get('entries') or d.get('data',{}).get('entries') or d.get('result',{}).get('entries') or []
if isinstance(e,str): e=json.loads(e)
bad=[x for x in e if x.get('level') in ('error','exception','assert','warn')]
for x in bad[-${1:-15}:]: print(x['level'], x['message'][:400].replace('\n',' / '), '|', (x.get('stackTrace') or '')[:300].replace('\n',' / '))
print(len(bad),'bad of',len(e))"
