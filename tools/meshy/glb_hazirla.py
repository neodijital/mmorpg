# Meshy texture.fbx + renk dokusu (png) -> Meshy Rigging API için GLB. Kullanım: python glb_hazirla.py -- <texture.fbx> <texture.png> <cikti.glb>
import bpy, sys
a = sys.argv[sys.argv.index('--')+1:]
FBX, PNG, OUT = a
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
ms = [o for o in bpy.context.scene.objects if o.type=='MESH']
tris = sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in ms)
import mathutils
pts=[o.matrix_world@v.co for o in ms for v in o.data.vertices]
mn=[min(p[i] for p in pts) for i in range(3)]; mx=[max(p[i] for p in pts) for i in range(3)]
print("MESHES", len(ms), "TRIS", tris, "BBOX", [round(x,2) for x in mn], [round(x,2) for x in mx])
img = bpy.data.images.load(PNG)
img.scale(1024,1024)
for o in ms:
    mat = bpy.data.materials.new("Govde"); mat.use_nodes=True
    nt=mat.node_tree; bsdf=nt.nodes["Principled BSDF"]
    t=nt.nodes.new("ShaderNodeTexImage"); t.image=img
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value=0.8
    o.data.materials.clear(); o.data.materials.append(mat)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=85)
