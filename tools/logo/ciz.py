"""Elvoras Online logosunu ve uygulama ikonlarını çizer (seçim: Yavuz, 26.12.2026, çelik yazı + mavi taşlı kılıç).

Harfler Cinzel yazı tipinden alınır; her parçanın kenara uzaklığı pah yüksekliği sayılır, eğimden metal yansıması hesaplanır.
Kurulum: pip install skia-python scipy fonttools pillow numpy   (Linux'ta ayrıca libegl1)
Çalıştırma: python3 tools/logo/ciz.py   (~15 sn)
Çıkanlar: client-godot/Arayuz/logo.png, client-godot/icon.png, client-godot/ikon/*.png, server/internal/login/web/{simge.png,resim/logo.webp}
"""
from pathlib import Path

import numpy as np
import skia
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from PIL import Image
from scipy import ndimage as nd

KOK = Path(__file__).resolve().parents[2]


def font(agirlik, _acik={}):
    if agirlik not in _acik:
        t = instantiateVariableFont(TTFont(KOK / "tools/tanitim/font/Cinzel.ttf"), {"wght": agirlik})
        _acik[agirlik] = (t, t.getGlyphSet(), t.getBestCmap())
    return _acik[agirlik]


W,H=2600,1500
def glyph(p,ch):
    """yatay: birim em, y aşağı; döner (konturlar, ilerleme)"""
    t,gs,cm=font(p); pen=DecomposingRecordingPen(gs); g=gs[cm[ord(ch)]]; g.draw(pen)
    u=t['head'].unitsPerEm; cs=[];c=[]
    for op,a in pen.value:
        a=[np.array(q,float) if q is not None else None for q in a]
        if op=='moveTo': c=[a[0]]
        elif op=='lineTo':
            n=12; s=c[-1]; c+= [s+(a[0]-s)*i/n for i in range(1,n+1)]
        elif op=='curveTo':
            s=c[-1]
            for i in range(1,17):
                k=i/16; c.append(s*(1-k)**3+3*a[0]*k*(1-k)**2+3*a[1]*k*k*(1-k)+a[2]*k**3)
        elif op=='qCurveTo':
            pts=a
            if pts[-1] is None:
                pts=pts[:-1]; m0=(pts[-1]+pts[0])/2; c=[m0]; pts=pts+[m0]
            for j in range(len(pts)-1):
                s=c[-1]; q=pts[j]; e=pts[j+1] if j==len(pts)-2 else (pts[j]+pts[j+1])/2
                for i in range(1,11):
                    k=i/10; c.append(s*(1-k)**2+2*q*k*(1-k)+e*k*k)
        elif op in('closePath','endPath'):
            s=c[-1]; c+=[s+(c[0]-s)*i/12 for i in range(1,12)]
            cs.append(np.array(c)/u*[1,-1])
    return cs,g.width/u
def topath(cs,evenodd=False):
    p=skia.Path()
    for c in cs: p.addPoly([skia.Point(float(x),float(y)) for x,y in c],True)
    if evenodd: p.setFillType(skia.PathFillType.kEvenOdd)
    return p
def shape(d,ox=0,oy=0,k=1.,mir=False):
    """küçük SVG yol okuyucu: M L C Q Z (mutlak) -> kontur listesi"""
    import re
    T=re.findall(r'[MLCQZ]|-?[\d.]+',d); cs=[];c=[];i=0;op=None
    def P(j): return np.array([float(T[j]),float(T[j+1])])
    while i<len(T):
        if T[i] in 'MLCQZ': op=T[i]; i+=1
        if op=='Z': cs.append(np.array(c)); c=[]; continue
        if op=='M': c=[P(i)]; i+=2; op='L'
        elif op=='L': c.append(P(i)); i+=2
        elif op=='Q':
            s,q,e=c[-1],P(i),P(i+2); i+=4
            c+=[s*(1-k_)**2+2*q*k_*(1-k_)+e*k_*k_ for k_ in np.linspace(0,1,25)[1:]]
        elif op=='C':
            s,q,r,e=c[-1],P(i),P(i+2),P(i+4); i+=6
            c+=[s*(1-t)**3+3*q*t*(1-t)**2+3*r*t*t*(1-t)+e*t**3 for t in np.linspace(0,1,33)[1:]]
    if c: cs.append(np.array(c))
    return [x*[-k if mir else k,k]+[ox,oy] for x in cs]
def mask(paths,w=W,h=H,stroke=None):
    s=skia.Surface(w,h); c=s.getCanvas(); c.clear(skia.ColorBLACK)
    pt=skia.Paint(AntiAlias=True,Color=skia.ColorWHITE)
    if stroke: pt.setStyle(skia.Paint.kStroke_Style); pt.setStrokeWidth(stroke); pt.setStrokeCap(skia.Paint.kRound_Cap)
    for p in (paths if isinstance(paths,list) else [paths]): c.drawPath(p,pt)
    return s.toarray()[...,0].astype(np.float32)/255
def grow(m,r):
    sl=bb(m,int(r)+4); q=np.zeros_like(m); d=nd.distance_transform_edt(m[sl]<.5); q[sl]=np.clip(r+.5-d,0,1); return q
def ramp(x,stops):
    xs=[s[0] for s in stops]; return np.stack([np.interp(x,xs,[s[1][i] for s in stops]) for i in range(3)],-1).astype(np.float32)
def hx(s): return tuple((int(s[i:i+2],16)/255) for i in(0,2,4))
R=np.random.default_rng(7)
_n=[nd.zoom(R.normal(size=(H//k+2,W//k+2)),k,order=1)[:H,:W].astype(np.float32) for k in(4,16)]
_br=nd.gaussian_filter1d(R.normal(size=(H,W)).astype(np.float32),14,axis=1)*4
# çevre yansıması: ny (-1 üstten bakan, 1 alttan) -> renk
STEEL=[(-1,hx('ffffff')),(-.62,hx('dfeafc')),(-.35,hx('9fb3d0')),(-.1,hx('7587a6')),(.1,hx('93a5c2')),(.32,hx('566582')),(.62,hx('232c42')),(.85,hx('3a465f')),(1,hx('7387a8'))]
GOLD=[(-1,hx('fffbe0')),(-.6,hx('ffe79a')),(-.3,hx('efb948')),(-.1,hx('d0922f')),(.1,hx('d99f3c')),(.32,hx('a0621a')),(.65,hx('4c2608')),(.85,hx('6f3a10')),(1,hx('c98836'))]
def metal(m,w,env,flat=0.,soft=1.6,tex=.05,grad=(1.12,.78),slope=1.,off=(0,0)):
    """w: pah genişliği (piksel); None ise ortada sırt yapan keski kesim. flat: üst düzlüğün eğimi"""
    ys=np.where(m.max(1)>.01)[0]; xs=np.where(m.max(0)>.01)[0]
    if len(ys)==0: return np.zeros(m.shape+(4,),np.float32)
    P=12;y0,y1=max(ys.min()-P,0),min(ys.max()+P,m.shape[0]);x0,x1=max(xs.min()-P,0),min(xs.max()+P,m.shape[1])
    mm=m[y0:y1,x0:x1]; hh,ww=mm.shape
    d=nd.distance_transform_edt(mm>.5)
    t=d if w is None else np.minimum(d,w)
    z=nd.gaussian_filter(t.astype(np.float32),soft)*slope
    gy,gx=np.gradient(z)
    n1=_n[0][y0:y1,x0:x1]; n2=_n[1][y0:y1,x0:x1]; br=_br[y0:y1,x0:x1]
    tex=tex*.55; gy=gy+tex*(.5*n1+.8*n2+.6*br); gx=gx+tex*(.5*n2+.4*n1)
    L=np.sqrt(gx*gx+gy*gy+1); nx,ny=-gx/L,-gy/L; nz=1/L
    # yansıma yönü; ışık sol üstten
    v=2*nz*ny; u=2*nz*nx
    yy=np.linspace(0,1,hh)[:,None]
    k=np.clip(v*.86+u*.38+flat*(yy-.5)*(nz**6),-1,1)
    c=ramp(k,env)
    c*= (grad[0]+(grad[1]-grad[0])*yy)[...,None]
    sp=np.clip(-nx*.45-ny*.62+nz*.64,0,1)**26
    c+=sp[...,None]*.55*np.array(env[0][1])
    ed=np.clip(d/3.5,0,1)*.45+.55; c*=ed[...,None]
    o=np.zeros(m.shape+(4,),np.float32); o[y0:y1,x0:x1,:3]=np.clip(c,0,1); o[...,3]=m
    return o
def bb(m,P=0):
    r=np.where(m.max(1)>.002)[0]; c=np.where(m.max(0)>.002)[0]
    if len(r)==0: return slice(0,1),slice(0,1)
    return slice(max(r[0]-P,0),r[-1]+1+P),slice(max(c[0]-P,0),c[-1]+1+P)
def over(b,o,a=1.):
    sl=bb(o[...,3]); b=b[sl]; o=o[sl]
    al=o[...,3:]*a; A=al+b[...,3:]*(1-al)
    b[...,:3]=np.where(A>1e-4,(o[...,:3]*al+b[...,:3]*b[...,3:]*(1-al))/np.maximum(A,1e-4),0); b[...,3:]=A
def solid(m,c):
    o=np.empty(m.shape+(4,),np.float32); o[...,:3]=c; o[...,3]=m; return o
def blur(m,s):
    q=m[::4,::4]; q=nd.gaussian_filter(q,s/4); return np.clip(nd.zoom(q,4,order=1)[:m.shape[0],:m.shape[1]],0,1)
def shadow(b,m,s=10,dy=10,a=.8,c=(0,0,0)):
    over(b,solid(blur(np.roll(m,dy,0),s)*a,c))
def new(): return np.zeros((H,W,4),np.float32)
def gem(b,p,c1,c2,c3,facets):
    """kesme taş: yüzler (çokgen, parlaklık)"""
    m=mask(p); over(b,solid(m,c1))
    for q,l in facets:
        col=np.array(c1)*(1-l)+np.array(c2)*l if l<=1 else np.array(c2)*(2-l)+np.array(c3)*(l-1)
        over(b,solid(mask(topath([np.array(q,float)])),tuple(col)))
def text(s,p,size,x=None,cx=None,base=0,track=0,xs=1.,warp=None,sizes=None,drops=None,kern=None):
    pos=0;pl=[]
    for i,ch in enumerate(s):
        k=size*(sizes[i] if sizes else 1); g,a=glyph(p,ch); cs=[c*[k*xs,k]+[pos,(drops[i] if drops else 0)] for c in g]
        x0=min(c[:,0].min() for c in cs);x1=max(c[:,0].max() for c in cs)
        sh=pos-x0+(kern[i]*size if kern else 0); cs=[c+[sh,0] for c in cs]; pl.append(cs); pos=x1+sh+track
        tot=pos-track; o=(cx-tot/2) if cx is not None else x
    res=[]
    for cs in pl:
        cs=[c+[o,base] for c in cs]
        if warp: cs=[warp(c) for c in cs]
        res.append(cs)
    return res

def word(b,L,env,rim,r=9,rb=None,flat=.0,tex=.05,sh=1.,core=None,slope=1.):
    """harf harf: gölge, koyu dış çizgi, metal kenar, keski yüz"""
    ms=[mask(topath(c)) for c in L]; al=np.max(ms,0); g=grow(al,r); o=grow(al,r+7)
    shadow(b,o,16,14,.85*sh); over(b,solid(o,(.03,.03,.05)))
    over(b,metal(g,r*.8,rim,slope=1.1,tex=.03))
    over(b,solid(grow(al,1.5),(.05,.04,.06)))
    for m in ms: over(b,metal(m,None,env,flat=flat,tex=tex,slope=slope))
    return al,g
def part(b,cs,w,env,line=5,**k):
    m=mask(topath(cs)); o=grow(m,line); shadow(b,o,9,8,.6); over(b,solid(o,(.03,.03,.05))); over(b,metal(m,w,env,**k)); return m
def diamond(b,x,y,rx,ry,c1,c2,c3,rim=GOLD,rw=9):
    q=lambda f:np.array([[x,y-ry*f],[x+rx*f,y],[x,y+ry*f],[x-rx*f,y]])
    part(b,[q(1+rw*1.7/rx)],None,rim); T,Rr,B,Lf=q(1); t,r_,bb,l=q(.5)
    gem(b,topath([q(1)]),c1,c2,c3,[([T,Lf,l,t],1.35),([T,Rr,r_,t],.95),([B,Lf,l,bb],.6),([B,Rr,r_,bb],.2),([t,r_,bb,l],.85),([t,l,[x,y]],1.6),([t,r_,[x,y]],1.1)])
def star(b,x,y,s,c=(1,1,1),a=1.):
    yy,xx=np.mgrid[max(0,y-4*s):min(H,y+4*s),max(0,x-4*s):min(W,x+4*s)]; dx=(xx-x)/s; dy=(yy-y)/s
    v=np.exp(-(dx*dx+dy*dy)*9)+np.exp(-np.abs(dx)*1.7-np.abs(dy)*26)+np.exp(-np.abs(dy)*1.7-np.abs(dx)*26)
    sl=(slice(yy[0,0],yy[-1,0]+1),slice(xx[0,0],xx[0,-1]+1)); q=b[sl].copy(); over(q,solid(np.clip(v*a,0,1).astype(np.float32),c)); b[sl]=q
def side(b,y,x0,x1,env,h=9):
    """iki yana incelen süs çizgisi + küçük baklava"""
    for s in(-1,1):
        a,z=1300+s*x0,1300+s*x1
        part(b,[np.array([[a,y],[a+s*40,y-h],[z,y],[a+s*40,y+h]])],None,env,line=4)

def dim(e,f): return [(p,tuple(np.clip(np.array(c)*f,0,1))) for p,c in e]

CB,C7=900,700
def sword(b,cx,top,guard,tip,bw,k=1.,sc=1.):
    hi=np.array([[cx-bw,guard],[cx-bw*.86,tip-150*sc],[cx,tip],[cx+bw*.86,tip-150*sc],[cx+bw,guard]])
    part(b,[hi],None,STEEL,tex=.03,slope=1.0)
    # kan oluğu
    part(b,[np.array([[cx-9*sc,guard],[cx-3*sc,tip-330*sc],[cx,tip-300*sc],[cx+3*sc,tip-330*sc],[cx+9*sc,guard]])],None,[(p,tuple(np.array(c)*.55)) for p,c in STEEL],line=1)
    # kabza
    g=[[cx-19*sc,top+50*sc],[cx+19*sc,top+50*sc],[cx+24*sc,guard-40*sc],[cx-24*sc,guard-40*sc]]
    part(b,[np.array(g,float)],16*sc,[(p,tuple(np.array(c)*[.42,.5,.8])) for p,c in STEEL])
    n=7
    for i in range(n):
        y=top+70*sc+(guard-top-130*sc)*i/(n-1)
        part(b,[np.array([[cx-25*sc,y+7*sc],[cx+25*sc,y-9*sc],[cx+25*sc,y+1*sc],[cx-25*sc,y+17*sc]])],None,GOLD,line=2)
    for s in(False,True):
        d="M0 -52 C60 -60 110 -34 170 -52 C230 -70 280 -120 300 -190 C330 -110 300 -30 230 6 C190 26 150 12 110 22 C70 32 40 60 0 74 Z"
        part(b,shape(d,cx,guard,sc,s),20*sc,GOLD)
        part(b,shape("M150 14 C190 30 215 60 214 104 C190 74 150 60 112 34 Z",cx,guard,sc,s),None,GOLD)
    diamond(b,cx,guard+8*sc,34*sc,50*sc,hx('0a2a78'),hx('2f8cff'),hx('d8f4ff'),rw=8*sc)
    diamond(b,cx,top+8*sc,24*sc,36*sc,hx('0a2a78'),hx('2f8cff'),hx('d8f4ff'),rw=9*sc)
def logo():
    b=new(); S=445
    L=text('ELVORAS',CB,S,x=0,base=960,track=12,xs=1.0,kern=[0,.01,-.035,-.005,-.005,-.03,-.03],sizes=[1.22,1,1,1,1,1,1.22],drops=[50,0,0,0,0,0,50])
    ox=(L[3][0][:,0].min()+L[3][0][:,0].max())/2
    L=[[c+[1300-ox,0] for c in g] for g in L]
    xs=[c[:,0] for g in L for c in g]
    m=mask([topath(g) for g in L]); 
    over(b,solid(blur(m,70)*.55,hx('2a6cff')))
    sword(b,1300,110,470,1150,50)
    word(b,L,STEEL,GOLD,r=10)
    o=text('ONLINE',C7,150,cx=1300,base=1290,track=52)
    word(b,o,GOLD,[(p,tuple(np.array(c)*.5)) for p,c in GOLD],r=4)
    side(b,1240,560,1010,GOLD)
    star(b,1262,640,46,(1,1,1),.9); star(b,int(min(map(min,xs)))+30,628,44,(1,1,1),.9)
    return b

def amblem():
    """ikon: E harfi ve arkasında kılıç, saydam zemin"""
    b=new(); g,_=glyph(CB,'E'); c=[q*1130 for q in g]; al=np.concatenate(c); o=(al.max(0)+al.min(0))/2; c=[q-o+[1300,930] for q in c]
    over(b,solid(blur(mask(topath(c)),60)*.6,hx('2a6cff')))
    sword(b,1300,140,425,1390,64,sc=1.12); word(b,[c],STEEL,GOLD,r=15); star(b,1010,560,64)
    return b[50:1450,600:2000]

def tek_renk():
    """Android temalı ikonu: beyaz siluet, E ile kılıcın arası boş"""
    g,_=glyph(CB,'E'); c=[q*1130 for q in g]; al=np.concatenate(c); o=(al.max(0)+al.min(0))/2; e=mask(topath([q-o+[1300,930] for q in c]))
    b=new(); sword(b,1300,140,425,1390,64,sc=1.12); k=(b[...,3]>.9)&(b[...,:3].max(-1)>.1)   # koyu gölge ve çizgi sayılmasın
    k=nd.gaussian_filter(nd.binary_closing(k,iterations=6).astype(np.float32),2)*(1-grow(e,22))
    return solid(np.maximum(e,k),(1,1,1))[50:1450,600:2000]

def zemin(n):
    """ikon zemini: ortası aydınlık koyu mavi"""
    yy,xx=np.mgrid[0:n,0:n].astype(np.float32)/n; r=np.sqrt((xx-.5)**2+(yy-.443)**2)/.62
    k=np.clip(1-r,0,1)[...,None]**1.3; z=np.ones((n,n,4),np.float32); z[...,:3]=np.array(hx('050914'))*(1-k)+np.array(hx('1b4796'))*k
    return z

def resim(b): return Image.fromarray((np.clip(b,0,1)*255).astype(np.uint8))

def main():
    b=logo(); e=np.minimum(np.arange(W),np.arange(W)[::-1]); b[...,3]*=np.clip(e/70,0,1)[None]   # ışıltı kenarda kesilmesin
    L=resim(b); L.resize((1300,750),Image.LANCZOS).save(KOK/'client-godot/Arayuz/logo.png')
    web=KOK/'server/internal/login/web'; L.resize((1040,600),Image.LANCZOS).save(web/'resim/logo.webp',quality=88,method=6)
    a=amblem(); z=zemin(1400)
    q=lambda d:np.array([[d,d],[1400-d,d],[1400-d,1400-d],[d,1400-d]],float)
    f=mask(topath([q(0),q(46)[::-1]]),1400,1400); over(z,metal(f,None,GOLD)); over(z,solid(mask(topath([q(46),q(54)[::-1]]),1400,1400),(.02,.02,.03)))
    over(z,a); k=resim(z).convert('RGB')
    k.resize((512,512),Image.LANCZOS).save(KOK/'client-godot/icon.png'); k.resize((128,128),Image.LANCZOS).save(web/'simge.png')
    # Android uyarlanır ikon: telefon kenarları kırpar, amblem ortadaki güvenli dairede kalır
    (KOK/'client-godot/ikon').mkdir(exist_ok=True)
    k.resize((192,192),Image.LANCZOS).save(KOK/'client-godot/ikon/ana.png')
    on=Image.new('RGBA',(432,432)); n=266; m=resim(a).resize((n,n),Image.LANCZOS); on.paste(m,((432-n)//2,(432-n)//2)); on.save(KOK/'client-godot/ikon/on.png')
    tek=Image.new('RGBA',(432,432)); m=resim(tek_renk()).resize((n,n),Image.LANCZOS); tek.paste(m,((432-n)//2,(432-n)//2)); tek.save(KOK/'client-godot/ikon/tek_renk.png')
    resim(zemin(432)).convert('RGB').save(KOK/'client-godot/ikon/zemin.png')

if __name__=='__main__': main()
