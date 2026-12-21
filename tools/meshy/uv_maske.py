# uv_maske.py -- <parca.glb> <cikti.png> [px=1024] : parçanın UV üçgenlerini beyaz, gerisini siyah çizer (doku maskesi;
# ör. doku_gumus.py --kumas= ile iç giysinin kumaşını gümüşe çevirmemek için). Kenar 2 px genişletilir.
import bpy, sys
from PIL import Image, ImageDraw, ImageFilter
a = sys.argv[sys.argv.index('--') + 1:]
px = int(a[2]) if len(a) > 2 else 1024
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
im = Image.new('L', (px, px), 0)
d = ImageDraw.Draw(im)
for o in bpy.context.scene.objects:
    if o.type != 'MESH' or not o.data.uv_layers: continue
    uv = o.data.uv_layers.active.data
    for p in o.data.polygons:
        d.polygon([(uv[i].uv.x * px, (1 - uv[i].uv.y) * px) for i in p.loop_indices], fill=255)
im.filter(ImageFilter.MaxFilter(5)).save(a[1])
print('MASKE', a[1])
