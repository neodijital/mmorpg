# Modeli yere oturtur: python yere_oturt.py <model.obj> <pay> : bütün köşeleri pay kadar (modelin kendi biriminde) aşağı indirir.
# Tek bir kökün ucu en alçak nokta olunca ağacın kalan kökleri havada duruyordu (söğüt 10 m'de 40 cm). Uygulanan
# paylar OKU.md'de; aynı modele ikinci kez uygulama.
import sys

yol, pay = sys.argv[1], float(sys.argv[2])
with open(yol) as f: L = f.read().split('\n')
for i, l in enumerate(L):
    if l.startswith('v '):
        t = l.split(); t[2] = '%.5f' % (float(t[2]) - pay); L[i] = ' '.join(t)
with open(yol, 'w') as f: f.write('\n'.join(L))
