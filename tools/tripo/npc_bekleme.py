# Şehir NPC'lerine sakin bekleme klibi yazar (kredi harcamaz, pip install bpy). NPC'ler karakterlerin savaş beklemesiyle
# duruyordu (dizler bükük, omuz üstünden bakış); bu betik Mixamo'nun gündelik duruşlarını (mixamo/npc) onların iskeletine aktarır.
#   python npc_bekleme.py <NPC klasörü> <ad>:<kaynak>[:hız][:ayna] ...      kaynak: tuccar | pazarci
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import olum_aktar as o
from glb_iskelet import Glb

o.KLIP.update({'tuccar': ('npc/tuccar.glb', 0, None, None), 'pazarci': ('npc/pazarci.fbx', 0, None, None)})
o.ESLE.clear()     # Mixamo → oyundaki insan iskeleti (Meshy adları)
o.ESLE.update({'Hips': 'Hips', 'Spine': 'Spine02', 'Spine1': 'Spine01', 'Spine2': 'Spine', 'Neck': 'neck', 'Head': 'Head'})
for m in ('Left', 'Right'):
    for k in ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot', 'ToeBase'): o.ESLE[m + k] = m + k

GOBEKLI = ('tuccar', 'pvp_tuccar', 'demirci')     # geniş gövde: el göğüse girmesin


def aynala(veri):
    """Klibi sağ-sol çevirir (aynı klibi kullanan iki NPC ikiz gibi durmasın)."""
    D, h, yer = veri; M = np.diag([-1.0, 1, 1])
    y = lambda k: k.replace('Left', '#').replace('Right', 'Left').replace('#', 'Right')
    return [{y(k): M @ v @ M for k, v in d.items()} for d in D], h * [-1, 1, 1], {y(k): M @ v for k, v in yer.items()}


def selam(veri, sure=2.2, dolgun=0.0):
    """Oyuncu yaklaşınca: sağ el göğse gider, hafif eğilir, doğrulur. Beklemenin ilk karelerinin üstüne yazılır."""
    D, h, yer = veri; n = int(sure * o.FPS) + 1; C, k = [], []
    kolY = o.arasi(np.array([-1.0, 0, 0]), np.array([-.5 - dolgun, -.8, .28 + dolgun * .5])); onY = o.arasi(np.array([-1.0, 0, 0]), np.array([.72, .38, .52 + dolgun]))
    yum = lambda a: float(np.clip(a, 0, 1) ** 2 * (3 - 2 * np.clip(a, 0, 1)))
    for f in range(n):
        t = f / o.FPS; el = yum(t / .55) * yum((sure - t) / .6); eg = yum((t - .25) / .5) * yum((sure - .25 - t) / .6)
        d = dict(D[f % len(D)])
        for ad, w in (('RightArm', kolY), ('RightForeArm', onY), ('RightHand', onY)): d[ad] = o.arasi_kuat(d[ad], w, el)
        R = {'Spine': 5, 'Spine1': 10, 'Spine2': 15, 'Neck': 21, 'Head': 27}
        for ad in d:
            a = R.get(ad, 0 if ad in ('Hips',) or 'Leg' in ad or 'Foot' in ad or 'Toe' in ad else 15)
            if a: d[ad] = o.don(x=a * eg) @ d[ad]
        C.append(d); k.append(h[f % len(h)])
    return C, np.array(k), yer


if __name__ == '__main__':
    veri = {}
    for a in sys.argv[2:]:
        ad, kay, *ek = a.split(':'); f = os.path.join(sys.argv[1], ad + '.glb'); g = Glb(f)
        hiz = next((float(x) for x in ek if x != 'ayna'), 1.0)
        if (kay, hiz) not in veri:
            o.KLIP[kay] = o.KLIP[kay][:3] + (None,); v = o.mixamo_oku(kay)
            veri[kay, hiz] = v
        v = aynala(veri[kay, hiz]) if 'ayna' in ek else veri[kay, hiz]
        g.j['animations'] = []
        o.aktar(g, v, ad, 'Idle'); o.aktar(g, selam(v, dolgun=.25 if ad in GOBEKLI else .08), ad, 'Selam'); g.kaydet(f); print(ad, kay, len(v[0]), 'kare', flush=True)
