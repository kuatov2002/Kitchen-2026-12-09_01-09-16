"""Re-runs the rest of a python heredoc of mine that stopped on an assert: replay.py <marker in the command> <start line text> [old=>new ...]"""
import json,sys,glob,os
J=max(glob.glob("C:/Users/chann/.claude/projects/C--Users-chann-Kitchen/*.jsonl"),key=os.path.getmtime)
cmd=None
for l in open(J,encoding="utf-8"):
    if sys.argv[1] not in l: continue
    try: m=json.loads(l)["message"]["content"]
    except Exception: continue
    if isinstance(m,list):
        for b in m:
            if b.get("type")=="tool_use" and b["name"]=="Bash" and sys.argv[1] in b["input"].get("command","") and "replay.py" not in b["input"]["command"]: cmd=b["input"]["command"]
py=cmd.split("python - <<'EOF'\n")[1].split("\nEOF")[0]
i=py.index(sys.argv[2]); head=py[:py.index("\ns=rd(")+1]
body=py[i:]
for r in sys.argv[3:]:
    a,b=r.split("=>"); assert a in body,a; body=body.replace(a,b)
exec(compile(head+body,"replay","exec"))
