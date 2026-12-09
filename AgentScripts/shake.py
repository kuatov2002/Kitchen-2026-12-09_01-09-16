import subprocess,sys
import numpy as np
from PIL import Image
clip=sys.argv[1]; P=int(sys.argv[2])
def fr(f):
    o='Recordings/combat/shots/_s.png'
    subprocess.run(['ffmpeg','-y','-v','error','-ss',f'{f/60+0.001:.4f}','-i',clip,'-frames:v','1','-vf','scale=960:540',o],check=True)
    return np.asarray(Image.open(o).convert('L'),dtype=np.float32)
ref=fr(P-3)[40:350,150:800]
out=[]
for k in range(0,16):
    a=fr(P+k)[40:350,150:800]; bd=(1e18,0,0)
    for dy in range(-14,15):
        for dx in range(-14,15):
            d=np.abs(np.roll(np.roll(a,dy,0),dx,1)[16:-16,16:-16]-ref[16:-16,16:-16]).mean()
            if d<bd[0]: bd=(d,dx,dy)
    out.append(round(2*(bd[1]**2+bd[2]**2)**0.5))
print('displacement px@1080 per frame:', out, 'peak', max(out))
