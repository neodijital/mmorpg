# Warie seti renk düzeltmesi (zirh_yont.py çıktısı d_basecolor için 0, kaskın ham renk dokusu için önce 1): warie_renk.py <giris basecolor> <cikis> <kask:0|1>: kask: mavi/mor çeliği griye; ikisi: gümüş parlat, taş doygun
import sys,numpy as np
from PIL import Image
a=np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(np.float32)/255
r,g,b=a[...,0],a[...,1],a[...,2]
if sys.argv[3]=='1':
    gem=np.clip((r-g-.22)/.15,0,1)*np.clip((b-.5)/.15,0,1)
    if len(sys.argv)>4: gem=np.clip((np.minimum(r,b)-g-.05)/.05,0,1)   # taşı soluk olan kask (elf sağlıkçı)
    L=.35*r+.4*g+.25*b
    a=np.stack([L*.93,L*.97,L*1.06],-1)*(1-gem[...,None])+a*gem[...,None]
    a=np.clip(a,0,1)
    Image.fromarray((a*255).astype('uint8')).save(sys.argv[2],quality=95);sys.exit()
W=np.array([.3,.5,.2]);L=a@W
mor=np.clip((np.minimum(r,b)-g-.06)/.12,0,1)*np.clip((b-.25)/.2,0,1)
ten=np.clip((r-b-.08)/.08,0,1)
t=np.clip((L-.22)/.35,0,1);t=t*t*(3-2*t)
KAZ=float(sys.argv[4]) if len(sys.argv)>4 else .75   # parlatma; zaten parlak gümüş dokuda (elf) 0.1
c=a*(1+KAZ*t)[...,None]
c=c*(1-.35*t[...,None])+(c@W)[...,None]*np.array([.98,1,1.06])*.35*t[...,None]
c=c*(1-mor[...,None])+np.clip(a*np.array([1.35,.85,1.5]),0,1)*mor[...,None]
c=c*(1-ten[...,None])+a*ten[...,None]
Image.fromarray((np.clip(c,0,1)*255).astype('uint8')).save(sys.argv[2])
print('mor',mor.mean(),'gumus',t.mean())
