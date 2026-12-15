# Meshy metinden 3B model (önizleme + doku): python metinden_model.py <liste.json> <durum.json>
# Anahtar yalnız ortam değişkeninden: export MESHY_API_KEY=... (dosyaya yazma). Model başına ~30 kredi.
# liste.json: {"ad": ["istem", hedef_ucgen]}; çıktı /tmp/meshy/out/<ad>.glb. Sonra glb_doku_kucult.py ile 1024 px.
import json, os, sys, time, urllib.request
K = os.environ['MESHY_API_KEY']; API = 'https://api.meshy.ai/openapi/v2/text-to-3d'
def call(method, url, body=None):
    req = urllib.request.Request(url, method=method, data=json.dumps(body).encode() if body else None,
        headers={'Authorization': 'Bearer ' + K, 'Content-Type': 'application/json'})
    return json.load(urllib.request.urlopen(req))
items = json.load(open(sys.argv[1])); state_f = sys.argv[2]
st = json.load(open(state_f)) if os.path.exists(state_f) else {}
for name, (prompt, poly) in items.items():
    if name not in st:
        r = call('POST', API, {'mode': 'preview', 'prompt': prompt, 'art_style': 'realistic', 'ai_model': 'latest',
                                'should_remesh': True, 'topology': 'triangle', 'target_polycount': poly})
        st[name] = {'preview': r['result']}; print(name, 'preview', r['result'], flush=True)
json.dump(st, open(state_f, 'w'), indent=1)
while True:
    pending = 0
    for name, s in st.items():
        if 'refine' not in s:
            r = call('GET', API + '/' + s['preview'])
            if r['status'] == 'SUCCEEDED':
                rr = call('POST', API, {'mode': 'refine', 'preview_task_id': s['preview'], 'enable_pbr': False})
                s['refine'] = rr['result']; print(name, 'refine', rr['result'], flush=True)
            elif r['status'] in ('FAILED', 'CANCELED'):
                print(name, 'preview FAILED', r.get('task_error'), flush=True); s['refine'] = None; continue
            pending += 1
        elif s['refine'] and 'glb' not in s:
            r = call('GET', API + '/' + s['refine'])
            if r['status'] == 'SUCCEEDED':
                s['glb'] = r['model_urls']['glb']; s['thumb'] = r.get('thumbnail_url')
                os.makedirs('/tmp/meshy/out', exist_ok=True)
                urllib.request.urlretrieve(s['glb'], f'/tmp/meshy/out/{name}.glb')
                if s['thumb']: urllib.request.urlretrieve(s['thumb'], f'/tmp/meshy/out/{name}.png')
                print(name, 'done', flush=True)
            elif r['status'] in ('FAILED', 'CANCELED'):
                print(name, 'refine FAILED', r.get('task_error'), flush=True); s['glb'] = None
            else: pending += 1
    json.dump(st, open(state_f, 'w'), indent=1)
    if not pending: break
    time.sleep(15)
print('bitti')
