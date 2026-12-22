# Meshy silah modelini oyuna hazırlar: uzun eksen +Y, sap ucu y=0, baş/uç y=1 (boy 1 birim), bıçağın geniş yüzü X.
# python silah_hazirla.py <girdi.glb> <cikti.glb> <1|-1> [profil]   (önce glb_doku_kucult.py ile 512 px doku)
# 1/-1: PCA ekseninin yönü; "profil" verilirse boy boyunca genişlik yazılır: baş (balçak, kristal) y=1 tarafında olmalı.
import json, struct, sys, numpy as np
DIK = '--dik' in sys.argv   # silah kaynakta zaten dik duruyor (+Y): eksen PCA'dan değil Y'den alınır (iri başlı gürzde PCA eğiliyor)
sys.argv = [x for x in sys.argv if x != '--dik']
src, dst, flip = sys.argv[1], sys.argv[2], float(sys.argv[3])
b = open(src,'rb').read()
L = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20+L])
binoff = 20+L+8; binlen = struct.unpack('<I', b[20+L:24+L])[0]; data = bytearray(b[binoff:binoff+binlen])
prim = j['meshes'][0]['primitives'][0]
def view(acc_i):
    a = j['accessors'][acc_i]; v = j['bufferViews'][a['bufferView']]
    off = v.get('byteOffset',0)+a.get('byteOffset',0)
    return a, off
pa, poff = view(prim['attributes']['POSITION']); n = pa['count']
P = np.frombuffer(bytes(data[poff:poff+n*12]), dtype='<f4').reshape(n,3).astype(np.float64)
na, noff = view(prim['attributes']['NORMAL'])
N = np.frombuffer(bytes(data[noff:noff+n*12]), dtype='<f4').reshape(n,3).astype(np.float64)
c = P.mean(0); C = np.cov((P-c).T); w, V = np.linalg.eigh(C)
ax = V[:,2]*flip; wx = V[:,1]
if DIK:
    ax = np.array([0., flip, 0.]); w2, V2 = np.linalg.eigh(C[::2, ::2]); wx = np.array([V2[0,1], 0., V2[1,1]])
wz = np.cross(wx, ax); wx = np.cross(ax, wz)
R = np.stack([wx, ax, wz])  # satırlar: yeni X, Y, Z
Q = (P-c) @ R.T; NN = N @ R.T
y0, y1 = Q[:,1].min(), Q[:,1].max(); Ln = y1-y0
Q[:,1] -= y0; Q /= Ln
xc = (Q[:,0].max()+Q[:,0].min())/2; zc=(Q[:,2].max()+Q[:,2].min())/2; Q[:,0]-=xc; Q[:,2]-=zc
if len(sys.argv) > 4:
    for k in range(20):
        m = (Q[:,1]>=k/20)&(Q[:,1]<(k+1)/20)
        print(f'{k/20:.2f} genislik {np.ptp(Q[m,0]) if m.any() else 0:.3f} kalinlik {np.ptp(Q[m,2]) if m.any() else 0:.3f}')
if np.linalg.det(R) < 0: print('UYARI ayna')
data[poff:poff+n*12] = Q.astype('<f4').tobytes(); data[noff:noff+n*12] = NN.astype('<f4').tobytes()
pa['min'] = Q.min(0).tolist(); pa['max'] = Q.max(0).tolist()
js = json.dumps(j).encode(); js += b' '*((4-len(js)%4)%4)
out = struct.pack('<III',0x46546C67,2,12+8+len(js)+8+len(data)) + struct.pack('<II',len(js),0x4E4F534A)+js+struct.pack('<II',len(data),0x004E4942)+bytes(data)
open(dst,'wb').write(out); print('boy', Ln, 'ucgen', j['accessors'][prim['indices']]['count']//3)
