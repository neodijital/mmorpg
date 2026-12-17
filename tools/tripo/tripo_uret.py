# Tripo3D API ile canavar modeli üretir: yazıdan dokulu model, biped olanlara iskelet ve animasyon.
# Anahtar yalnız ortam değişkeninden okunur, hiçbir dosyaya yazılmaz:  export TRIPO_API_KEY=tsk_...
# Kullanım:
#   python3 -I tools/tripo/tripo_uret.py bakiye
#   python3 -I tools/tripo/tripo_uret.py uret <canavarlar.json> <durum.json> <cikti_klasoru> [--oncelik N] [--sadece kod1,kod2] [--rigsiz]
# Durum dosyası kaldığı yerden devam etmeyi sağlar (görev kimlikleri yazılır, tekrar kredi harcanmaz).
# Çıktı: <klasor>/<kod>.glb (animasyonluysa iskeletli ve animasyonlu), <kod>.png (önizleme). Sonra hazirla.sh.
import json, os, sys, time, urllib.request, urllib.error

API = os.environ.get('TRIPO_API', 'https://openapi.tripo3d.ai')
MODEL = 'v3.1-20260211'          # text-to-model sürümü
RIG_MODEL = 'v2.5-20260210'      # iskelet sürümü
# Oyundaki rollerin karşılığı (MonsterView.AnimAdlari bu adları tanır: idle, walk, run, slash→saldiri, hurt→darbe)
ANIMS = ['preset:idle', 'preset:walk', 'preset:run', 'preset:slash', 'preset:hurt']
FACE_LIMIT = 8000                # telefon sınırı (diğer canavarlar gibi ~8 bin üçgen)


def key():
    k = os.environ.get('TRIPO_API_KEY')
    if not k:
        sys.exit('TRIPO_API_KEY yok: anahtarı ortam ayarlarına ekle (sohbete yazma).')
    return k


def call(method, path, body=None):
    req = urllib.request.Request(API + path, method=method,
                                 data=json.dumps(body).encode() if body is not None else None,
                                 headers={'Authorization': 'Bearer ' + key(), 'Content-Type': 'application/json'})
    try:
        d = json.load(urllib.request.urlopen(req, timeout=60))
    except urllib.error.HTTPError as e:
        raise RuntimeError(f'{method} {path}: HTTP {e.code} {e.read()[:400]!r}')
    if isinstance(d, dict) and d.get('code') not in (None, 0):
        raise RuntimeError(f'{method} {path}: {d}')
    return d.get('data', d) if isinstance(d, dict) else d


def model_url(out):
    for k in ('model_url', 'pbr_model_url', 'pbr_model', 'model'):
        if out.get(k):
            return out[k]


def task(tid):
    return call('GET', f'/v3/tasks/{tid}')


def indir(url, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with urllib.request.urlopen(url, timeout=300) as r, open(path, 'wb') as f:
        f.write(r.read())


def bakiye():
    print(json.dumps(call('GET', '/v3/account/balance'), indent=1))


def uret(liste_f, durum_f, out, oncelik=9, sadece=None, rigsiz=False):
    items = {k: v for k, v in json.load(open(liste_f)).items() if not k.startswith('_')}
    items = {k: v for k, v in items.items() if v['oncelik'] <= oncelik and (not sadece or k in sadece)}
    st = json.load(open(durum_f)) if os.path.exists(durum_f) else {}
    kaydet = lambda: json.dump(st, open(durum_f, 'w'), indent=1, ensure_ascii=False)
    for kod, it in items.items():
        s = st.setdefault(kod, {})
        if 'model' not in s:
            s['model'] = call('POST', '/v3/generation/text-to-model', {
                'prompt': it['istem'], 'model': MODEL, 'face_limit': FACE_LIMIT, 'texture': True, 'pbr': False,
                'negative_prompt': 'base, pedestal, ground plane, multiple characters, text'})['task_id']
            print(kod, 'model görevi', s['model'], flush=True)
            kaydet()
    while True:
        bekleyen = 0
        for kod, it in items.items():
            s = st[kod]
            if s.get('bitti') or s.get('hata'):
                continue
            bekleyen += 1
            rig = it.get('rig') and not rigsiz
            # 1) model
            if 'model_glb' not in s:
                t = task(s['model'])
                if t['status'] == 'success':
                    o = t.get('output', {})
                    indir(model_url(o), f'{out}/ham/{kod}.glb'); s['model_glb'] = True
                    if o.get('rendered_image') or o.get('rendered_image_url'):
                        indir(o.get('rendered_image') or o.get('rendered_image_url'), f'{out}/{kod}.png')
                    s['kredi'] = s.get('kredi', 0) + (t.get('credits_consumed') or 0)
                    print(kod, 'model hazır', flush=True)
                    if not rig:
                        os.replace(f'{out}/ham/{kod}.glb', f'{out}/{kod}.glb'); s['bitti'] = True
                elif t['status'] in ('failed', 'cancelled', 'banned', 'expired'):
                    s['hata'] = f"model {t['status']} {t.get('error_msg')}"; print(kod, s['hata'], flush=True)
            # 2) iskelet
            elif rig and 'rig' not in s:
                s['rig'] = call('POST', '/v3/animations/rig', {'input': s['model'], 'model': RIG_MODEL,
                                                                'rig_type': it['rig'], 'spec': 'tripo'})['task_id']
                print(kod, 'iskelet görevi', s['rig'], flush=True)
            elif rig and 'anim' not in s:
                t = task(s['rig'])
                if t['status'] == 'success':
                    s['kredi'] = s.get('kredi', 0) + (t.get('credits_consumed') or 0)
                    s['anim'] = call('POST', '/v3/animations/retarget', {'input': s['rig'], 'animations': ANIMS,
                                                                          'animate_in_place': True})['task_id']
                    print(kod, 'animasyon görevi', s['anim'], flush=True)
                elif t['status'] in ('failed', 'cancelled', 'banned', 'expired'):
                    # iskelet olmadıysa iskeletsiz modelle devam: hareketi kod verir
                    print(kod, 'iskelet olmadı, iskeletsiz kalıyor:', t.get('error_msg'), flush=True)
                    os.replace(f'{out}/ham/{kod}.glb', f'{out}/{kod}.glb'); s['bitti'] = True; s['rigsiz'] = True
            # 3) animasyon
            elif rig:
                t = task(s['anim'])
                if t['status'] == 'success':
                    s['kredi'] = s.get('kredi', 0) + (t.get('credits_consumed') or 0)
                    indir(model_url(t.get('output', {})), f'{out}/{kod}.glb'); s['bitti'] = True
                    print(kod, 'animasyonlu model hazır', flush=True)
                elif t['status'] in ('failed', 'cancelled', 'banned', 'expired'):
                    print(kod, 'animasyon olmadı, iskeletsiz kalıyor:', t.get('error_msg'), flush=True)
                    os.replace(f'{out}/ham/{kod}.glb', f'{out}/{kod}.glb'); s['bitti'] = True; s['rigsiz'] = True
            kaydet()
        if not bekleyen:
            break
        time.sleep(10)
    top = sum(s.get('kredi', 0) for s in st.values())
    print('bitti:', sum(1 for s in st.values() if s.get('bitti')), 'hata:',
          [k for k, s in st.items() if s.get('hata')], 'harcanan kredi:', top, flush=True)


if __name__ == '__main__':
    a = sys.argv[1:]
    if not a or a[0] == 'bakiye':
        bakiye()
    elif a[0] == 'uret':
        opt = lambda n, d=None: a[a.index(n) + 1] if n in a else d
        uret(a[1], a[2], a[3], int(opt('--oncelik', 9)),
             set(opt('--sadece').split(',')) if opt('--sadece') else None, '--rigsiz' in a)
