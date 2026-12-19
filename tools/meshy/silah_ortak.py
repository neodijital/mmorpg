# silah_fbx.py, silah_kit.py ve silah_ekle.py'nin ortak bpy yardımcıları.
import os
import bpy


def ice_aktar(path):
    """FBX ya da GLB/GLTF'yi boş sahneye aktarır (uzantıya göre)."""
    ext = os.path.splitext(path)[1].lower()
    if ext in ('.glb', '.gltf'):
        bpy.ops.import_scene.gltf(filepath=path)
    else:
        bpy.ops.import_scene.fbx(filepath=path)


def doku(albedo, obj=None):
    """512 px renk dokusu (adı '0': Godot onu <model>_0.jpg diye çıkarır). albedo '-' ya da boşsa modelin kendi
    malzemesindeki ilk renk dokusu kullanılır (Tripo/Meshy GLB'si dokusunu içinde taşır)."""
    img = None
    if albedo and albedo != '-':
        img = bpy.data.images.load(albedo)
    else:
        for im in bpy.data.images:
            if im.size[0] > 0 and im.type == 'IMAGE':
                img = im
                break
        if img is None:
            raise SystemExit('modelde doku yok: renk dokusunu (png/jpg) ayrıca ver')
        img = img.copy()
    img.scale(512, 512)
    img.name = '0'
    return img
