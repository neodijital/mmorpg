# Çevre kitine (client-godot/Doga/Bitki/Kit_*.obj: kaya, harabe, kuyu, sunak...) kabartma.
# python3 kit_kabartma.py <gecici_klasor> [--sadece=Kit_Kaya,Kit_Kuyu]
#   Aynı dokuyu paylaşan .obj'ler tek modelde yan yana dizilir, zirh_yont.py ile yontulur; sonuç dokunun yanına
#   <ad>_normal.jpg olarak yazılır (oyunda Nature.KitMat bulur). Temas gölgesi renk dokusuna işlenir: çevre çok yer
#   kapladığı için oyunda ek doku okuması yalnız kabartma olsun. Kabartması olan kit atlanır (gölge iki kez işlenmesin).
#   Yapraklı ağaçlar yapılmaz: yaprakta kabartma seçilmez, yalnız telefonu yorar.
import glob, os, subprocess, sys
import bpy
import numpy as np
from PIL import Image
from scipy import ndimage

opt = dict((a[2:] + '=').split('=')[:2] for a in sys.argv[1:] if a.startswith('--'))
GEC = [a for a in sys.argv[1:] if not a.startswith('--')][0]
B = os.path.dirname(os.path.abspath(__file__)); D = os.path.join(B, '../../client-godot/Doga/Bitki')
YAPRAKLI = ('Kit_KadimAgac', 'Kit_Banyan', 'Kit_DevMese', 'Kit_Bataklik')
ORTUSEN = ('Kit_Fici',)      # aynı texel birden çok yüzde: kabartma ve gölge yanlış yere düşer
# aynı modelin uzatılmış/basık türleri: yalnız ilki yontulur, gölge işlenmez (her türde başka yere düşer)
TUREV = {'Kit_KizilSutun': 'Kit_KizilKule', 'Kit_KizilCevher': 'Kit_KizilKaya', 'Kit_KizilKayrak': 'Kit_KizilKayrak'}
AO_GUC = 0.6
sadece = [x for x in opt.get('sadece', '').split(',') if x]
os.makedirs(GEC, exist_ok=True)

gruplar = {}
for o in sorted(glob.glob(f'{D}/Kit_*.obj')):
    ad = next(l.split()[1] for l in open(o) if l.startswith('mtllib'))[:-4]
    gruplar.setdefault(ad, []).append(o)
for ad, objler in gruplar.items():
    renk, nor = f'{D}/{ad}.jpg', f'{D}/{ad}_normal.jpg'
    if ad in YAPRAKLI + ORTUSEN or (sadece and ad not in sadece): continue
    if os.path.exists(nor): print('ATLA', ad); continue
    if ad in TUREV: objler = [f'{D}/{TUREV[ad]}.obj']
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for i, o in enumerate(objler):
        bpy.ops.wm.obj_import(filepath=o)
        n = bpy.context.selected_objects[0]
        n.scale = (1.85,) * 3; n.location = (i * 3.0, 0, 0)      # kit parçalarının en büyük boyu 1
    bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(objler) > 1: bpy.ops.object.join()
    cik = f'{GEC}/{ad}'; os.makedirs(cik, exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=f'{cik}.glb', export_format='GLB')
    r = subprocess.run([sys.executable, f'{B}/zirh_yont.py', '--', '-', f'{cik}.glb', renk, cik, '--boyut=2048', '--notr=0',
                        '--cekic=0', '--taban=0.35'], capture_output=True, text=True)
    if r.returncode: print('HATA', ad, r.stderr[-400:]); continue
    im = Image.open(renk).convert('RGB')
    guc = 0 if ad in TUREV else AO_GUC
    ao = np.asarray(Image.open(f'{cik}/d_ao.png').convert('L'))
    k = ndimage.distance_transform_edt(ao == 0, return_distances=False, return_indices=True)     # UV dışı siyah kalmasın
    ao = np.asarray(Image.fromarray(ndimage.gaussian_filter(ao[k[0], k[1]].astype(np.float32), 1.5)).resize(im.size, Image.LANCZOS), np.float32)[..., None] / 255
    if guc: Image.fromarray((np.asarray(im, np.float32) * (1 - guc + guc * ao) + 0.5).astype(np.uint8)).save(renk, quality=90, subsampling=0)
    Image.open(f'{cik}/d_normal.png').convert('RGB').resize((im.width // 2,) * 2, Image.LANCZOS).save(nor, quality=92, subsampling=0)
    print('OLDU', ad, len(objler), 'model', *(l.split(']')[1].strip() for l in r.stdout.splitlines() if 'metal' in l), flush=True)
