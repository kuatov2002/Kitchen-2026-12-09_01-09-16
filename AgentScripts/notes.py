"""Only the notes of players that complain: notes.py slice/round-1 host career …"""
import json,sys
K=("не поня","непоня","баг","странн","не вид","потерял","раздраж","скучн","зря","не работ","не сработ","жаль","обид","проблем","застр","впуст","не хвата","зачем","за кра","не открыв","пустов","одинаков","надоел","ошиб","не реаг")
for p in sys.argv[2:]:
    print("=====",p)
    for l in open(f"Recordings/game/{sys.argv[1]}/{p}/notes.jsonl",encoding="utf-8"):
        n=json.loads(l); x=n["text"]
        if any(k in x.lower() for k in K): print(n["time"], x[:330])
