# GLB'yi Blender'sız okur, iskeletini çözer, klip ekler/değiştirir ve hızlı önizleme çizer (yalnız numpy + Pillow).
# Mesh, malzeme ve dokulara dokunmaz: oyundaki .glb'nin kabartma/ORM eşlemesi bozulmadan yalnız animasyon değişir.
# canavar_hareket.py ve olum_aktar.py kullanır.
import json,struct,io,numpy as np
from PIL import Image
CT={5120:np.int8,5121:np.uint8,5122:np.int16,5123:np.uint16,5125:np.uint32,5126:np.float32}
NC={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}
def q2m(q):
    q=np.asarray(q,float); x,y,z,w=np.moveaxis(q,-1,0)
    return np.stack([1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w),2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w),2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)],-1).reshape(q.shape[:-1]+(3,3))
def m2q(m):
    m=np.asarray(m,float); t=np.trace(m)
    if t>0: s=np.sqrt(t+1)*2; q=[(m[2,1]-m[1,2])/s,(m[0,2]-m[2,0])/s,(m[1,0]-m[0,1])/s,s/4]
    else:
        i=int(np.argmax(np.diag(m))); j=(i+1)%3;k=(i+2)%3
        s=np.sqrt(max(1+m[i,i]-m[j,j]-m[k,k],1e-12))*2; q=[0]*4
        q[i]=s/4;q[j]=(m[j,i]+m[i,j])/s;q[k]=(m[k,i]+m[i,k])/s;q[3]=(m[k,j]-m[j,k])/s
    q=np.array(q); return q/np.linalg.norm(q)
class Glb:
    def __init__(s,f):
        b=open(f,'rb').read();n=struct.unpack('<I',b[12:16])[0]
        s.j=json.loads(b[20:20+n]);s.bin=bytearray(b[20+n+8:]);s.f=f
        j=s.j;s.N=j['nodes'];s.par={c:i for i,x in enumerate(s.N) for c in x.get('children',[])}
        s.order=[]
        def w(i):
            s.order.append(i)
            for c in s.N[i].get('children',[]): w(c)
        for r in j['scenes'][0]['nodes']: w(r)
        s.T=np.array([x.get('translation',[0,0,0]) for x in s.N],float)
        s.R=np.array([x.get('rotation',[0,0,0,1]) for x in s.N],float)
        s.S=np.array([x.get('scale',[1,1,1]) for x in s.N],float)
        s.names=[x.get('name','') for x in s.N]; s.ix={n:i for i,n in enumerate(s.names)}
        sk=j['skins'][0]; s.joints=sk['joints']; s.ibm=s.acc(sk['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1)
        pr=[p for m in j['meshes'] for p in m['primitives']][0]; A=pr['attributes']
        s.P=s.acc(A['POSITION']).astype(float); s.UV=s.acc(A['TEXCOORD_0']) if 'TEXCOORD_0' in A else np.zeros((len(s.P),2)); s.J=s.acc(A['JOINTS_0']).astype(int); s.W=s.acc(A['WEIGHTS_0']).astype(float)
        if s.W.max()>1.5: s.W/=s.W.max()
        s.W/=s.W.sum(1,keepdims=True)
        s.F=s.acc(pr['indices']).reshape(-1,3).astype(int)
        s.W0=s.fk(s.T,s.R)
    def acc(s,i):
        a=s.j['accessors'][i];v=s.j['bufferViews'][a['bufferView']];d=CT[a['componentType']];k=NC[a['type']]
        o=v.get('byteOffset',0)+a.get('byteOffset',0);st=v.get('byteStride') or k*np.dtype(d).itemsize
        return np.ndarray((a['count'],k),d,bytes(s.bin),o,(st,np.dtype(d).itemsize)).copy()
    def fk(s,T,R):
        L=np.zeros((len(s.N),4,4));L[:,:3,:3]=q2m(R)*s.S[:,None,:];L[:,:3,3]=T;L[:,3,3]=1
        M=np.zeros_like(L)
        for i in s.order: M[i]=M[s.par[i]]@L[i] if i in s.par else L[i]
        return M
    def skin(s,M,P=None,J=None,W=None):
        P=s.P if P is None else P;J=s.J if J is None else J;W=s.W if W is None else W
        B=M[s.joints]@s.ibm
        return np.einsum('nk,nkij,nj->ni',W,B[J],np.c_[P,np.ones(len(P))])[:,:3]
    def clip(s,name):
        a=next(a for a in s.j['animations'] if a['name']==name)
        ch=[];d=0
        for c in a['channels']:
            sm=a['samplers'][c['sampler']];t=s.acc(sm['input'])[:,0];v=s.acc(sm['output']).astype(float);d=max(d,t[-1]);ch.append((c['target']['node'],c['target']['path'],t,v,sm.get('interpolation')))
        return ch,d
    def pose(s,ch,t):
        T=s.T.copy();R=s.R.copy()
        for n,p,tt,v,ip in ch:
            i=np.clip(np.searchsorted(tt,t,'right')-1,0,len(tt)-1);k=min(i+1,len(tt)-1)
            u=0 if k==i else np.clip((t-tt[i])/(tt[k]-tt[i]),0,1)
            if p=='rotation':
                b=v[k]*(1 if v[i]@v[k]>=0 else -1);q=v[i]*(1-u)+b*u;R[n]=q/np.linalg.norm(q)
            elif p=='translation':T[n]=v[i]*(1-u)+v[k]*u
        return T,R
    def samples(s,n=60000):
        """yüzeyden renkli noktalar (önizleme)"""
        r=np.random.default_rng(1);a=s.P[s.F]
        ar=np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1);f=r.choice(len(s.F),n,p=ar/ar.sum())
        u=r.random((n,2));u[u.sum(1)>1]=1-u[u.sum(1)>1];b=np.c_[1-u.sum(1),u]
        s.sf=s.F[f];s.sb=b;uv=np.einsum('nk,nkj->nj',b,s.UV[s.sf])
        if 'baseColorTexture' not in s.j['materials'][0]['pbrMetallicRoughness']: s.sc=np.full((n,3),150,np.uint8); return
        m=s.j['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index'];im=s.j['images'][s.j['textures'][m]['source']]
        v=s.j['bufferViews'][im['bufferView']];im=np.array(Image.open(io.BytesIO(bytes(s.bin[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]))).convert('RGB'))
        h,w=im.shape[:2];s.sc=im[(uv[:,1]%1*h).astype(int)%h,(uv[:,0]%1*w).astype(int)%w]
    def draw(s,M,yaw=60,sz=200,span=None,skel=None,cy=None,pitch=12):
        if not hasattr(s,'sf'): s.samples()
        V=s.skin(M);p=np.einsum('nk,nkj->nj',s.sb,V[s.sf]);t=V[s.sf];nn=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]);nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-9
        lit=0.55+0.45*np.clip(nn@np.array([.4,.8,.45]),0,1)
        a=np.radians(yaw);e=np.radians(pitch);r=np.array([np.cos(a),0,-np.sin(a)]);fw=np.array([np.sin(a)*np.cos(e),np.sin(e),np.cos(a)*np.cos(e)]);up=np.cross(fw,r)
        sp=span or s.H*1.7;cy=s.H*.45 if cy is None else cy
        def pr(q): return ((q@r)/sp+.5)*sz,(.5-((q-[0,cy,0])@up)/sp)*sz
        im=np.full((sz,sz,3),200,np.uint8)
        gx=np.random.default_rng(0).uniform(-sp/2,sp/2,(6000,3));gx[:,1]=0;x,y=pr(gx);ok=(x>=0)&(x<sz)&(y>=0)&(y<sz);im[y[ok].astype(int),x[ok].astype(int)]=(150,175,140)
        o=np.argsort(p@fw);x,y=pr(p[o]);c=np.clip(s.sc[o]*lit[o,None]*1.25,0,255).astype(np.uint8);x=x.astype(int);y=y.astype(int)
        for dx in (0,1):
            for dy in (0,1):
                X=x+dx;Y=y+dy;ok=(X>=0)&(X<sz)&(Y>=0)&(Y<sz);im[Y[ok],X[ok]]=c[ok]
        return Image.fromarray(im)
    @property
    def H(s):
        if not hasattr(s,'_H'): v=s.skin(s.W0);s._H=v[:,1].max()-v[:,1].min()
        return s._H

    def ekle(s, ad, zaman, donus, konum=None, olcek=None):
        """Klip yazar (aynı adlısı varsa yerine geçer). donus: {düğüm: (n,4)}, konum/olcek: {düğüm: (n,3)}."""
        s.j['animations'] = [a for a in s.j.get('animations', []) if a['name'] != ad]
        def yaz(v, tur, sinir=False):
            v = np.asarray(v, np.float32)
            while len(s.bin) % 4: s.bin += b'\0'
            s.j['bufferViews'].append({'buffer': 0, 'byteOffset': len(s.bin), 'byteLength': v.nbytes})
            s.bin += v.tobytes()
            a = {'bufferView': len(s.j['bufferViews']) - 1, 'componentType': 5126, 'count': len(v), 'type': tur}
            if sinir: a['min'] = [float(v.min())]; a['max'] = [float(v.max())]
            s.j['accessors'].append(a)
            return len(s.j['accessors']) - 1
        ti = yaz(zaman, 'SCALAR', True)
        an = {'name': ad, 'channels': [], 'samplers': []}
        for yol, d in (('rotation', donus), ('translation', konum or {}), ('scale', olcek or {})):
            for n, v in d.items():
                an['samplers'].append({'input': ti, 'interpolation': 'LINEAR', 'output': yaz(v, 'VEC4' if yol == 'rotation' else 'VEC3')})
                an['channels'].append({'sampler': len(an['samplers']) - 1, 'target': {'node': n, 'path': yol}})
        s.j['animations'].append(an)

    def kaydet(s, yol):
        """Kullanılmayan (silinen kliplerden kalan) verileri atıp yazar."""
        j = s.j
        kul = set()
        for m in j.get('meshes', []):
            for p in m['primitives']:
                kul.update(p['attributes'].values())
                if 'indices' in p: kul.add(p['indices'])
                for t in p.get('targets', []): kul.update(t.values())
        iskelet = [k for k in j.get('skins', []) if 'inverseBindMatrices' in k]   # yalnız iskelet dosyasında (Animasyonlar) yok
        for k in iskelet: kul.add(k['inverseBindMatrices'])
        for a in j['animations']:
            for x in a['samplers']: kul.update((x['input'], x['output']))
        ys = {e: y for y, e in enumerate(sorted(kul))}
        j['accessors'] = [j['accessors'][e] for e in sorted(kul)]
        for m in j.get('meshes', []):
            for p in m['primitives']:
                p['attributes'] = {k: ys[v] for k, v in p['attributes'].items()}
                if 'indices' in p: p['indices'] = ys[p['indices']]
                if 'targets' in p: p['targets'] = [{k: ys[v] for k, v in t.items()} for t in p['targets']]
        for k in iskelet: k['inverseBindMatrices'] = ys[k['inverseBindMatrices']]
        for a in j['animations']:
            for x in a['samplers']: x['input'] = ys[x['input']]; x['output'] = ys[x['output']]
        kv = sorted({a['bufferView'] for a in j['accessors']} | {i['bufferView'] for i in j.get('images', []) if 'bufferView' in i})
        yeni, bv = bytearray(), []
        for v in kv:
            b = dict(j['bufferViews'][v]); o = b.get('byteOffset', 0)
            while len(yeni) % 4: yeni += b'\0'
            b['byteOffset'] = len(yeni); yeni += s.bin[o:o + b['byteLength']]; bv.append(b)
        yv = {e: y for y, e in enumerate(kv)}
        for a in j['accessors']: a['bufferView'] = yv[a['bufferView']]
        for i in j.get('images', []):
            if 'bufferView' in i: i['bufferView'] = yv[i['bufferView']]
        j['bufferViews'] = bv
        while len(yeni) % 4: yeni += b'\0'
        j['buffers'] = [{'byteLength': len(yeni)}]
        js = json.dumps(j, separators=(',', ':'), ensure_ascii=False).encode()
        js += b' ' * (-len(js) % 4)
        with open(yol, 'wb') as f:
            f.write(struct.pack('<4sIIII', b'glTF', 2, 28 + len(js) + len(yeni), len(js), 0x4E4F534A) + js + struct.pack('<II', len(yeni), 0x004E4942) + yeni)
        s.bin = yeni
