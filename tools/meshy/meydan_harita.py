# Mini haritayı (vadi_harita.jpg) kalenin yeni ortasıyla günceller: kale_meydan.py'nin açtığı meydanın üstten görünüşü
# (zemin + kale, ışıksız doku rengi; kale_kur.py'deki mini haritayla aynı çizim) yalnız meydanın olduğu yere yapıştırılır.
#
#   python meydan_harita.py -- vadi.json <harita klasörü: vadi.glb, vadi_kale.glb (yeni), vadi_harita.jpg> <vadi_kale.glb.maske.npy>
import bpy, sys, json, os
import numpy as np
from scipy import ndimage
from PIL import Image

a = sys.argv[sys.argv.index('--') + 1:]
cfg = json.load(open(a[0])); hd = a[1]; mk = np.load(a[2])
name = cfg['ad']; CX, CZ = cfg['kale_oyun']
TAS = tuple((c / 255) ** 2.2 for c in (140, 128, 110))   # meydanın mini haritadaki rengi (eski Agora'nın taşı; doğrusal)

bpy.ops.wm.read_factory_settings(use_empty=True)
for f in (f'{name}.glb', f'{name}_kale.glb'):
    bpy.ops.import_scene.gltf(filepath=os.path.join(hd, f))
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
for m in bpy.data.materials:
    if not m.use_nodes: continue
    nt = m.node_tree; out = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]
    em = nt.nodes.new('ShaderNodeEmission')
    imgs = [n for n in nt.nodes if n.type == 'TEX_IMAGE']
    if imgs: nt.links.new(imgs[0].outputs['Color'], em.inputs['Color'])
    else: em.inputs['Color'].default_value = TAS + (1,)
    nt.links.new(em.outputs[0], out.inputs[0])
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.05, 0.07, 0.10, 1)
GX, GY, M = mk
x0, x1 = int(np.floor(CX + GX.min())), int(np.ceil(CX + GX.max()))
z0, z1 = int(np.floor(CZ - GY.max())), int(np.ceil(CZ - GY.min()))
Wd = max(x1 - x0, z1 - z0)
sc.render.resolution_x = sc.render.resolution_y = Wd
cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = Wd; cam.clip_end = 20000
co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
co.location = (x0 + Wd / 2, -(z0 + Wd / 2), 3000)
sc.render.image_settings.file_format = 'PNG'
tmp = '/tmp/_meydan_harita.png'
sc.render.filepath = tmp
bpy.ops.render.render(write_still=True)

crop = np.array(Image.open(tmp).convert('RGB')).astype(float)
mini = np.array(Image.open(os.path.join(hd, f'{name}_harita.jpg')).convert('RGB')).astype(float)
# Maske (plan, 0,5 m) → mini harita pikseli (1 m): pikselin ortası maskede mi; kenar 2 px yumuşak.
S = GX[0, 1] - GX[0, 0]
pm = np.zeros((Wd, Wd))
for j in range(Wd):
    for i in range(Wd):
        px, py = x0 + i + 0.5 - CX, CZ - (z0 + j + 0.5)
        ii = int(round((px - GX[0, 0]) / S)); jj = int(round((py - GY[0, 0]) / S))
        if 0 <= jj < M.shape[0] and 0 <= ii < M.shape[1]: pm[j, i] = M[jj, ii]
pm = ndimage.gaussian_filter(ndimage.binary_dilation(pm > 0.5, iterations=2).astype(float), 1.0)[..., None]
reg = mini[z0:z0 + Wd, x0:x0 + Wd]
mini[z0:z0 + Wd, x0:x0 + Wd] = reg * (1 - pm) + crop[:reg.shape[0], :reg.shape[1]] * pm
Image.fromarray(np.clip(mini, 0, 255).astype(np.uint8)).save(os.path.join(hd, f'{name}_harita.jpg'), quality=90)
print('mini harita güncellendi', x0, z0, Wd)
