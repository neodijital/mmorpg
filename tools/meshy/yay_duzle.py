"""Yay modelinin düzlemini yer tutucu yayınkine getirir (silah_ekle.py yay için silah_hazirla.py sonrasında çağırır).

Kullanım: python yay_duzle.py <yer_tutucu.glb> <yay.glb> [<yay.glb> ...]   (dosyalar yerinde değişir)
silah_hazirla.py PCA ile uzun ekseni Y yapar ama yayda ikinci eksen (kavis/ip düzlemi) modele göre çapraz çıkabiliyor:
elde bazı yaylar yandan, bazıları önden görünüyordu (22.12.2026). Burada yay dikey eksen çevresinde döndürülür, en ince
yön Z, kavis (karın) X olur; karın yönü yer tutucununkiyle aynı tarafa çevrilir (tutuş WeaponFit varsayılanıyla uyuşsun).
"""
import json, struct, sys, numpy as np
def oku(f):
    b=open(f,'rb').read(); L=struct.unpack('<I',b[12:16])[0]; j=json.loads(b[20:20+L])
    binoff=20+L+8; binlen=struct.unpack('<I',b[20+L:24+L])[0]; data=bytearray(b[binoff:binoff+binlen]); return j,data
def acc(j,i):
    a=j['accessors'][i]; v=j['bufferViews'][a['bufferView']]; return a, v.get('byteOffset',0)+a.get('byteOffset',0)
def karin(Q):
    mid=np.abs(Q[:,1]-0.5)<0.08; tip=(Q[:,1]<0.06)|(Q[:,1]>0.94)
    return Q[mid,0].mean()-Q[tip,0].mean()
ref=sys.argv[1]
j,d=oku(ref); pa,po=acc(j,j['meshes'][0]['primitives'][0]['attributes']['POSITION'])
R0=np.frombuffer(bytes(d[po:po+pa['count']*12]),dtype='<f4').reshape(-1,3).astype(float)
sref=np.sign(karin(R0)); print('yer tutucu karın', sref)
for f in sys.argv[2:]:
    j,data=oku(f); prim=j['meshes'][0]['primitives'][0]
    pa,po=acc(j,prim['attributes']['POSITION']); n=pa['count']
    P=np.frombuffer(bytes(data[po:po+n*12]),dtype='<f4').reshape(n,3).astype(float)
    na,no=acc(j,prim['attributes']['NORMAL']); N=np.frombuffer(bytes(data[no:no+n*12]),dtype='<f4').reshape(n,3).astype(float)
    best=None
    for t in np.radians(np.arange(0,180,1.0)):
        c,s=np.cos(t),np.sin(t); z=-s*P[:,0]+c*P[:,2]
        e=np.ptp(z)
        if best is None or e<best[0]: best=(e,t)
    t=best[1]; c,s=np.cos(t),np.sin(t)
    R=np.array([[c,0,s],[0,1,0],[-s,0,c]])  # Y çevresinde
    Q=P@R.T; NN=N@R.T
    if np.sign(karin(Q))!=sref: F=np.diag([-1,1,-1]); Q=Q@F; NN=NN@F
    Q[:,0]-=(Q[:,0].max()+Q[:,0].min())/2; Q[:,2]-=(Q[:,2].max()+Q[:,2].min())/2
    data[po:po+n*12]=Q.astype('<f4').tobytes(); data[no:no+n*12]=NN.astype('<f4').tobytes()
    pa['min']=Q.min(0).tolist(); pa['max']=Q.max(0).tolist()
    js=json.dumps(j).encode(); js+=b' '*((4-len(js)%4)%4)
    out=struct.pack('<III',0x46546C67,2,12+8+len(js)+8+len(data))+struct.pack('<II',len(js),0x4E4F534A)+js+struct.pack('<II',len(data),0x004E4942)+bytes(data)
    open(f,'wb').write(out); print(f, 'dönüş', round(np.degrees(t)), 'genişlik', np.round(np.ptp(Q,0),3))
