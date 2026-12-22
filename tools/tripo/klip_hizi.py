# Yürüme ve koşu kliplerinin yerdeki hızını ölçer (modelin dosyadaki boyunda, m/sn). MonsterView.KlipHizi tablosu buradan gelir:
# oyun klibi canavarın gerçek hızına göre hızlandırır, ayaklar yerde kaymaz; hızlı kovalarken koşu klibine geçer.
#   python klip_hizi.py <Canavarlar klasörü> [ad ...]      (kredi harcamaz, Blender istemez; C# satırlarını yazar)
import glob, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glb_iskelet import Glb

UCAN = ('akbaba', 'harpya', 'ejder_yavrusu', 'yarasa', 'alev_kartali', 'dev_esekarisi')   # yürüme klibi uçuş: hız yok


def hiz(g, ad):
    """Klip kökü ileri taşıyorsa o kayma; yerinde yürüyorsa yere basan köşelerin geriye hızı."""
    ch, d = g.clip(ad); n = 48; ts = np.linspace(0, d, n + 1)
    r = np.random.default_rng(0); k = r.choice(len(g.P), min(5000, len(g.P)), replace=False)
    V = np.array([g.skin(g.fk(*g.pose(ch, t)), g.P[k], g.J[k], g.W[k]) for t in ts])
    kay = float(np.median(V[-1, :, 2] - V[0, :, 2]))
    V[:, :, 2] -= kay * (ts / d)[:, None]                       # döngü yerinde kalsın
    if abs(kay) > .25 * g.H: return abs(kay) / d
    yer = np.quantile(V[:, :, 1].min(1), .5); dt = d / n; v = []
    for i in range(n):
        bas = (V[i, :, 1] < yer + .035 * g.H) & (V[i + 1, :, 1] < yer + .035 * g.H)
        if bas.sum() > 3: v += list((V[i, bas, 2] - V[i + 1, bas, 2]) / dt)
    v = np.array(v)
    return float(np.median(v[v > np.quantile(v, .25)])) if len(v) else 0.0


if __name__ == '__main__':
    kok = sys.argv[1]
    for f in [os.path.join(kok, a + '.glb') for a in sys.argv[2:]] or sorted(glob.glob(os.path.join(kok, '*.glb'))):
        ad = os.path.basename(f)[:-4]
        try: g = Glb(f)
        except KeyError: continue                                # iskeletsiz
        kl = {a['name'] for a in g.j.get('animations', [])}
        if ad in UCAN or 'walk' not in kl: print(f'        // {ad}: {"uçuyor" if ad in UCAN else "yürüme klibi yok"}'); continue
        print(f'        ["{ad}"] = ({hiz(g, "walk"):.2f}f, {hiz(g, "run") if "run" in kl else 0:.2f}f),   // boy {g.H:.2f} m', flush=True)
