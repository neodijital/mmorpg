# T-pozunda duran insan modelinin eklem yerlerini modelden tahmin edip iskelet_aktar.py'nin json'unu yazar
# (şehir NPC'leri böyle yapıldı; elle eklem yazmak gerekmez). Boyun yüksekliği şapka/tüy yüzünden elle verilir.
#   python eklem_tahmin.py <statik.glb> <cikti.json> <boyun_z (m)> [bas_boyu (m, şapkasız başın tepesi)] [etek_z]
import json, sys
import numpy as np
sys.path.insert(0, __file__.rsplit('/', 2)[0] + '/tripo')
import struct


def oku(f):
    b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); d = b[28 + n:]
    P = []
    M = {}
    def gez(i, U):
        x = j['nodes'][i]; T = np.eye(4)
        if 'matrix' in x: T = np.array(x['matrix']).reshape(4, 4).T
        else:
            q = x.get('rotation', [0, 0, 0, 1]); X, Y, Z, W = q
            R = np.array([[1 - 2 * (Y * Y + Z * Z), 2 * (X * Y - Z * W), 2 * (X * Z + Y * W)], [2 * (X * Y + Z * W), 1 - 2 * (X * X + Z * Z), 2 * (Y * Z - X * W)],
                          [2 * (X * Z - Y * W), 2 * (Y * Z + X * W), 1 - 2 * (X * X + Y * Y)]])
            T[:3, :3] = R * np.array(x.get('scale', [1, 1, 1])); T[:3, 3] = x.get('translation', [0, 0, 0])
        T = U @ T
        if 'mesh' in x:
            for p in j['meshes'][x['mesh']]['primitives']:
                a = j['accessors'][p['attributes']['POSITION']]; v = j['bufferViews'][a['bufferView']]
                o = v.get('byteOffset', 0) + a.get('byteOffset', 0); st = v.get('byteStride') or 12
                q = np.ndarray((a['count'], 3), np.float32, d, o, (st, 4)); P.append(q @ T[:3, :3].T + T[:3, 3])
        for c in x.get('children', []): gez(c, T)
    for r in j['scenes'][0]['nodes']: gez(r, np.eye(4))
    return np.concatenate(P)


P = oku(sys.argv[1]); boyun = float(sys.argv[3]); tepe = float(sys.argv[4]) if len(sys.argv) > 4 else P[:, 1].max()
x, z = P[:, 0], P[:, 1]
J = {'kalca_z': round(tepe * .53, 3), 'boyun_z': boyun, 'bas_z': round(boyun + .05, 3)}


def kol(s, u):     # kolun u uzaklığındaki orta yüksekliği
    m = (np.abs(x * s - u) < .025) & (z > tepe * .55); return float((z[m].min() + z[m].max()) / 2)


for ad, s in (('sol', 1), ('sag', -1)):
    uc = float((x * s).max()); omuz = tepe * .108; bilek = uc - tepe * .098; dirsek = omuz + (bilek - omuz) * .52
    b = []
    for h in (.27, .05):   # diz, ayak bileği
        m = (np.abs(z - tepe * h) < .03) & (x * s > .02); b.append(float((x[m] * s).min() * .5 + (x[m] * s).max() * .5))
    if len(sys.argv) > 5: b[0] = min(b[0], b[1])       # etekli: diz kumaşın içinde
    zo = min(kol(s, dirsek), boyun - .06)
    J[ad] = {'omuz': [s * omuz, zo], 'dirsek': [s * dirsek, kol(s, dirsek)], 'bilek': [s * bilek, kol(s, bilek)], 'parmak': [s * (uc - .01), kol(s, uc - .03)],
             'kalca': [s * tepe * .052, tepe * .5], 'diz': [s * b[0], tepe * .27], 'bilek_ayak': [s * b[1], tepe * .05]}
    J[ad] = {k: [round(a, 3) for a in v] for k, v in J[ad].items()}
if len(sys.argv) > 5: J['etek'] = [.1, float(sys.argv[5]), .1, .32]
json.dump(J, open(sys.argv[2], 'w'), indent=1); print(sys.argv[2], json.dumps(J))
