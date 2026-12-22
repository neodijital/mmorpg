#!/usr/bin/env python3
"""OBJ modellerinde boş (0,0,0) yazılmış yüzey normallerini hesaplayıp yerine koyar.

Boş normalli model oyunda güneşe göre rastgele açık/koyu üçgenlerle çizilir (çökmüş kule, taş kemer, 0.142.0).
Normal, köşeyi paylaşan yüzeylerin alan ağırlıklı ortalamasıdır; dolu normallere, köşelere ve UV'ye dokunulmaz.

Kullanım: python3 tools/meshy/normal_onar.py client-godot/Doga/Bitki/Kit_*.obj
"""
import sys
import numpy as np


def onar(yol):
    satirlar = open(yol, encoding='utf-8').read().split('\n')
    v = np.array([s.split()[1:4] for s in satirlar if s.startswith('v ')], float)
    vn = np.array([s.split()[1:4] for s in satirlar if s.startswith('vn ')], float)
    if not len(vn):
        return 0
    bos = np.linalg.norm(vn, axis=1) < 0.5
    if not bos.any():
        return 0
    yuz = [(i, [k.split('/') for k in s.split()[1:]]) for i, s in enumerate(satirlar) if s.startswith('f ')]
    top = np.zeros_like(v)
    for _, k in yuz:
        n = [int(a[0]) - 1 for a in k]
        for j in range(1, len(n) - 1):
            top[[n[0], n[j], n[j + 1]]] += np.cross(v[n[j]] - v[n[0]], v[n[j + 1]] - v[n[0]])
    boy = np.linalg.norm(top, axis=1, keepdims=True)
    top = np.where(boy > 1e-12, top / np.maximum(boy, 1e-12), (0.0, 1.0, 0.0))
    # Yeni normaller köşe sırasıyla eskilerin ardına eklenir; yalnız boş normali gösteren köşeler oraya bağlanır.
    for i, k in yuz:
        satirlar[i] = 'f ' + ' '.join(
            f'{a[0]}/{a[1]}/{len(vn) + int(a[0])}' if bos[int(a[2]) - 1] else '/'.join(a) for a in k)
    son = max(i for i, s in enumerate(satirlar) if s.startswith('vn '))
    satirlar[son + 1:son + 1] = [f'vn {x:.4f} {y:.4f} {z:.4f}' for x, y, z in top]
    if bos.all():   # hepsi boşsa eskileri at: dosya küçülür
        satirlar = [s for i, s in enumerate(satirlar) if not (s.startswith('vn ') and i <= son)]
        satirlar = ['f ' + ' '.join(f'{a[0]}/{a[1]}/{a[0]}' for a in (k.split('/') for k in s.split()[1:]))
                    if s.startswith('f ') else s for s in satirlar]
    open(yol, 'w', encoding='utf-8').write('\n'.join(satirlar))
    return int(bos.sum())


if __name__ == '__main__':
    for yol in sys.argv[1:]:
        if n := onar(yol):
            print(f'{yol}: {n} boş normal dolduruldu')
