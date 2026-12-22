# Bütün sınıf gövdeleri, zırh parçaları ve silahlara kabartma: zirh_yont.py + doku_ayrinti.py'yi sırayla çalıştırır.
# python3 kabartma_toplu.py <esle.json> <gecici_klasor> [--sadece=ad1,ad2] [--klasor=Canavarlar,NPC] [--is=2]
#   esle.json: {"zirh_valor_buyucu_elf.glb": ["<kaynak.fbx>", "<renk.jpg>"], ...}. Listede olmayan modelde kaynak, oyun
#   modelinin kendisidir. İskeletli zırh/gövdenin kaynağı varsa T-pozlu kopyası tripo_karakter.py ile yeniden üretilir.
#   Haritası olan model atlanır (yeniden yapmak için önce git'teki eski .glb'ye dön).
import glob, json, os, struct, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
opt = dict((a[2:] + '=').split('=')[:2] for a in sys.argv[1:] if a.startswith('--'))
ESLE, GEC = [a for a in sys.argv[1:] if not a.startswith('--')][:2]
B = os.path.dirname(os.path.abspath(__file__)); G = os.path.join(B, '../../client-godot')
esle = json.load(open(ESLE)); sadece = [x for x in opt.get('sadece', '').split(',') if x]
os.makedirs(GEC, exist_ok=True)
json.dump({'don_z': -90, 'kopuk_esik': 0}, open(f'{GEC}/ayar.json', 'w'))

KLASOR = opt.get('klasor', 'Karakterler,Giyim,Silahlar,Canavarlar,Binekler,NPC,Gecit,Doga/Sehir,Doga/Yayla').split(',')
# Harita/ (ada ve kale) burada yok: gölgelendiricileri zaten yakında döşenen taş/çimen kabartması kullanıyor.

def bilgi(p):
    d = open(p, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; J = json.loads(d[20:20 + n])
    q = max((q for m in J['meshes'] for q in m['primitives']), key=lambda q: J['accessors'][q['indices']]['count'])
    return J['accessors'][q['indices']]['count'] // 3, 'normalTexture' in J['materials'][q['material']]

# boyasız metali çok olan yaratıklar; kalanlarda gri renk post, taş ya da kemiktir, metal sayılmaz
METALLI = ('kor_sovalyesi', 'demir_tulpar', 'ork_savascisi', 'jungle_fat_warrior')

# deri ve kürk eldiven/çizme: gri post metal sayılmasın
DERI = ('ork_deri', 'semender', 'alev_oku', 'kertenkele', 'kurbaga', 'solucan', 'kul_postu', 'tavsan', 'kask_alev_tuyu', 'kask_kul_cadisi')

def ayar(klasor, ad):
    """(zirh_yont ayarları, normal boyutu, orm boyutu)"""
    kumas = 'buyucu' in ad or 'saglikci' in ad or any(d in ad for d in DERI)
    if klasor not in ('Karakterler', 'Giyim', 'Silahlar'):   # yaratık, binek, NPC, yapı
        return ['--notr=' + ('0.7' if ad[:-4] in METALLI else '0'), '--cekic=0', '--olcekle'], 512, 256
    if klasor == 'Silahlar': return ['--notr=0', '--cekic=0'], 512, 256
    if klasor == 'Karakterler':   # kendi giysisi: deri ve kumaş ağırlıklı
        return ['--notr=0', '--altin=1', '--bas=0'], 1024, 512
    if ad.startswith('zirh_') and ('_insan' in ad or '_elf' in ad or ad.endswith('_savasci.glb')):
        return (['--notr=0', '--altin=1', '--bas=0'] if kumas else
                ['--notr=0.7', '--altin=1', '--bas=0'] if 'cevik' in ad else ['--notr=1', '--altin=1']), 1024, 512
    return ['--notr=' + ('0' if kumas else '1'), '--altin=1'], 512, 256

def yap(p):
    klasor, ad = os.path.dirname(os.path.relpath(p, G)), os.path.basename(p)
    ucgen, var = bilgi(p)
    if var: return f'ATLA {ad}'
    a, nor, orm = ayar(klasor, ad); cik = f'{GEC}/{ad[:-4]}'
    kay, renk, low = '-', '-', p
    if ad in esle:
        kay, renk = esle[ad][:2]
        if not os.path.isfile(renk): renk = '-'
        if klasor == 'Karakterler' or ayar(klasor, ad)[1] == 1024:
            low = cik + '_t.glb'
            subprocess.run([sys.executable, f'{B}/tripo_karakter.py', '--', kay, renk, low, str(ucgen), '1.85', f'{GEC}/ayar.json'], capture_output=True)
    def kos(kay, low, renk):
        a2 = ['--taban=0.35'] if kay == '-' and '--olcekle' in a else []
        return subprocess.run([sys.executable, f'{B}/zirh_yont.py', '--', kay, low, renk, cik, f'--boyut={max(nor * 2, 2048 if klasor not in ("Giyim", "Silahlar") else 0)}', *a, *a2], capture_output=True, text=True)
    r = kos(kay, low, '-'); not_ = 'kaynak' if kay != '-' else 'kendisi'
    if r.returncode and kay != '-': r = kos('-', p, '-'); not_ = 'kendisi (kaynak tutmadı)'
    if r.returncode: return f'HATA {ad} {r.stderr[-400:]}'
    renkli = '--renk=0' if klasor == 'Silahlar' else f'--renk={1024 if klasor in ("Karakterler", "Giyim") else 0}'
    q = subprocess.run([sys.executable, f'{B}/doku_ayrinti.py', p, cik, renkli, f'--harita={nor}', f'--orm={orm}'], capture_output=True, text=True)
    if q.returncode: return f'HATA {ad} {q.stderr[-400:]}'
    return f'OLDU {ad} {not_} ' + ' '.join(l.split(']')[1].strip() for l in r.stdout.splitlines() if 'HIZALA' in l or 'metal' in l)

ps = [p for k in KLASOR for p in sorted(glob.glob(f'{G}/{k}/*.glb'))
      if 'yer_tutucu' not in p and (not sadece or os.path.basename(p)[:-4] in sadece)]
with ThreadPoolExecutor(int(opt.get('is', 2))) as h:
    for s in h.map(yap, ps): print(s, flush=True)
