# Meshy texture.fbx → telefona uygun, iskeletsiz .glb: N üçgene indirir, H m boya getirir (ayak yerde, ortada), 1024 px renk dokusu.
# Kullanım: python karakter_kucult.py -- <texture.fbx> <texture.png> <cikti.glb> <ucgen> <boy_m> [birlestirme_esigi]
import bpy, sys, math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]
FBX,PNG,OUT,TRIS,H=a[0],a[1],a[2],int(a[3]),float(a[4])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
ms=[o for o in bpy.context.scene.objects if o.type=='MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active=ms[0]
if len(ms)>1: bpy.ops.object.join()
o=bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
t=sum(len(p.vertices)-2 for p in o.data.polygons)
pts=[v.co for v in o.data.vertices]
mn=[min(p[i] for p in pts) for i in range(3)]; mx=[max(p[i] for p in pts) for i in range(3)]
print("SRC TRIS",t,"BBOX",[round(x,3) for x in mn],[round(x,3) for x in mx])
# merge by distance then decimate
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=float(a[5]) if len(a)>5 else 1e-4); bpy.ops.object.mode_set(mode='OBJECT')
t=sum(len(p.vertices)-2 for p in o.data.polygons)
if t>TRIS:
    m=o.modifiers.new('d','DECIMATE'); m.ratio=TRIS/t; m.use_collapse_triangulate=True
    bpy.ops.object.modifier_apply(modifier='d')
# up axis: blender Z. scale to H
pts=[v.co for v in o.data.vertices]
mn=Vector([min(p[i] for p in pts) for i in range(3)]); mx=Vector([max(p[i] for p in pts) for i in range(3)])
k=H/(mx.z-mn.z)
for v in o.data.vertices:
    v.co=Vector(((v.co.x-(mn.x+mx.x)/2)*k,(v.co.y-(mn.y+mx.y)/2)*k,(v.co.z-mn.z)*k))
pts=[v.co for v in o.data.vertices]
mn=[min(p[i] for p in pts) for i in range(3)]; mx=[max(p[i] for p in pts) for i in range(3)]
print("OUT TRIS",sum(len(p.vertices)-2 for p in o.data.polygons),"BBOX",[round(x,3) for x in mn],[round(x,3) for x in mx])
img=bpy.data.images.load(PNG); img.scale(1024,1024)
mat=bpy.data.materials.new("Govde"); mat.use_nodes=True
nt=mat.node_tree; b=nt.nodes["Principled BSDF"]; tx=nt.nodes.new("ShaderNodeTexImage"); tx.image=img
nt.links.new(tx.outputs["Color"],b.inputs["Base Color"]); b.inputs["Roughness"].default_value=0.8
b.inputs["Metallic"].default_value=0.0
o.data.materials.clear(); o.data.materials.append(mat); o.name="Govde"
bpy.ops.export_scene.gltf(filepath=OUT,export_format='GLB',export_image_format='JPEG',export_jpeg_quality=85)
