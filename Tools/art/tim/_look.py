import sys, gen
from PIL import Image
names=sys.argv[1:]
for n in names:
    for k,(L,P,m,face) in gen.drawings(n).items(): print(n,k,m["bbox"],m["inside_margin"],"arm_face",m["arm_over_face_px"],"handle_face",m["handle_over_face_px"])
gen.blockouts(names)
import anim
rows=[]
for n in names:
    anim.build(n+"~blockout"); rows.append(Image.open(anim.odir(n+"~blockout")+n+"~blockout_strip.png"))
w=max(i.width for i in rows); M=Image.new("RGB",(w,sum(i.height for i in rows)),(30,30,30)); y=0
for i in rows: M.paste(i,(0,y)); y+=i.height
M=M.resize((M.width*3//5,M.height*3//5)); M.save("C:/Users/chann/Kitchen/Recordings/tim_gemini/look/bo.png")
