# Poly Haven ağacından kart (impostor) atlası: Blender'da (ya da bpy modülüyle) dört görünüş çizer, yan yana dizer.
#   python kart_ciz.py <ağaç.blend> <çıktı.png> nesne:açı:yükseklik_m ×4
# Düz ışıkta saydam zemin üstüne 4 × 512×1024 çizim → 2048×1024 atlas. Oyunda Stil/toon_kart.gdshader (atlas = 4) her ağaca
# yerinden bir çeşit seçer. Kart_Cam: Poly Haven "Fir Tree 01" (CC0, https://polyhaven.com/a/fir_tree_01).
import bpy,sys,math,os
blend,out,*gor=sys.argv[1:]
bpy.ops.wm.open_mainfile(filepath=blend,load_ui=False)
sc=bpy.context.scene
for o in list(bpy.data.objects): o.hide_render=True
sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=24; sc.cycles.use_denoising=False
sc.cycles.transparent_max_bounces=32; sc.cycles.max_bounces=3
sc.render.film_transparent=True; sc.render.resolution_x=512; sc.render.resolution_y=1024; sc.render.image_settings.color_mode='RGBA'
sc.view_settings.view_transform='Standard'; sc.view_settings.look='None'
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[1].default_value=2.6
sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sun.data.energy=3.4; sun.data.angle=0.5; sun.rotation_euler=(math.radians(35),0,math.radians(25)); sc.collection.objects.link(sun)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); cam.data.type='ORTHO'; sc.collection.objects.link(cam); sc.camera=cam
for i,g in enumerate(gor):
    ad,aci,sc2=g.split(':'); o=bpy.data.objects[ad]
    o.hide_render=False
    for c in o.users_collection: c.hide_render=False
    o.location=(0,0,0); o.rotation_mode='XYZ'; o.rotation_euler=(0,0,math.radians(float(aci)))
    H=float(sc2); cam.data.ortho_scale=H; cam.location=(0,-60,H/2); cam.rotation_euler=(math.pi/2,0,0); cam.data.clip_end=200
    sc.render.filepath=f'{out}_{i}.png'; bpy.ops.render.render(write_still=True); o.hide_render=True

# Atlas: dört çizim yan yana; koyu iğne yapraklar oyunun ışığında siyah kalmasın diye orta tonlar açılır.
import numpy as np
from PIL import Image
at = np.concatenate([np.asarray(Image.open(f'{out}_{i}.png').convert('RGBA')) for i in range(len(gor))], axis=1).astype(np.float32)
at[..., :3] = np.clip(255 * (at[..., :3] / 255) ** 0.62 * 0.98 * np.array([1.22, 1.22, 1.18]), 0, 255)
Image.fromarray(at.astype(np.uint8)).save(out)
for i in range(len(gor)): os.remove(f'{out}_{i}.png')
