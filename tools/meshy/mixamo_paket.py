"""Yavuz'un Mixamo paketini (Animasyon.rar, 19.12.2026) depodaki mixamo/<sinif>/<klip>.fbx düzenine çevirir.

Kullanım (depo kökünden; Python 3.13 + `pip install bpy`):
  unrar x Animasyon.rar /tmp/paket/        (7z bu RAR5'i eksik açıyor, unrar kullan)
  python tools/meshy/mixamo_paket.py /tmp/paket

- Klip adları Mixamo'nun özgün adlarından oyunun adlarına çevrilir (ESLEME tablosu; plan Yavuz onayıyla).
- Without Skin dosyalar olduğu gibi kopyalanır. With Skin dosyaların (büyücü, ~20 MB) mesh'i tek üçgene iner (bind
  pozu FBX'te kalsın diye), doku atılır, iskelet ve klip FBX olarak yazılır (~0,4 MB).
- İki parçalı klipler <klip>.fbx + <klip>.2.fbx olarak yazılır; mixamo_klip.py ikisini arka arkaya ekler.
Sonra: python tools/meshy/mixamo_klip.py
"""
import os, shutil, sys, zipfile, tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
HEDEF = os.path.join(ROOT, 'mixamo')

# (sınıf klasörü, oyundaki klip adı) → paketteki dosya(lar). "longbow/" Çevik/Pro Longbow Pack.zip'in içi.
ESLEME = {
    ('savasci', 'guclu_darbe'): ['savaşçı/Stable Sword Outward Slash.fbx'],
    ('savasci', 'kahraman_vurusu'): ['savaşçı/Two Hand Sword Combo.fbx'],
    ('savasci', 'yarma'): ['savaşçı/Great Sword Slash (1).fbx'],
    ('savasci', 'yer_sarsintisi'): ['savaşçı/Great Sword Jump Attack.fbx'],
    ('savasci', 'sersemletme'): ['savaşçı/Stable Sword Inward Slash.fbx'],
    ('savasci', 'atilim'): ['savaşçı/Great Sword Slash (3).fbx'],
    ('savasci', 'nara'): ['savaşçı/Spell Cast.fbx'],
    ('savasci', 'guclenme'): ['savaşçı/Atack %10 animation.fbx'],
    ('cevik', 'bicak'): ['Çevik/Stabbing.fbx'],
    ('cevik', 'kesik'): ['Çevik/slash.fbx'],
    ('cevik', 'donus'): ['Çevik/spin Attack 360 Low.fbx'],
    ('cevik', 'olum'): ['Çevik/combo.fbx'],
    ('cevik', 'comelme'): ['Çevik/crouch.fbx'],
    ('cevik', 'geri_sicrama'): ['Çevik/Dodging Back.fbx'],
    ('cevik', 'firlatma'): ['Çevik/Throw.fbx'],
    ('cevik', 'yay_atis'): ['longbow/standing draw arrow.fbx', 'longbow/standing aim recoil.fbx'],
    ('cevik', 'nisan'): ['longbow/standing aim overdraw.fbx', 'longbow/standing aim recoil.fbx'],
    # Yay tutarken duruş, yürüme, koşma, ölüm, darbe (animasyon yol haritası 3. aşama, 0.119.0).
    ('cevik', 'yay_dur'): ['longbow/standing idle 01.fbx'],
    ('cevik', 'yay_yuru'): ['longbow/standing walk forward.fbx'],
    ('cevik', 'yay_olum'): ['longbow/standing death backward 01.fbx'],
    ('cevik', 'yay_darbe'): ['longbow/standing react small from front.fbx'],
    ('buyucu', 'tek_el'): ['büyücü/Standing 1H Magic Attack 01.fbx'],
    ('buyucu', 'iki_el'): ['büyücü/Standing 2H Magic Attack 04.fbx'],
    ('buyucu', 'alan'): ['büyücü/Standing 2H Magic Area Attack 02.fbx'],
    ('buyucu', 'meteor'): ['büyücü/Standing 2H Cast Spell 01.fbx'],
    ('buyucu', 'kalkan'): ['büyücü/power up.fbx'],
    ('saglikci', 'sifa'): ['sağlıkçı/Standing 1H Cast Spell 01.fbx'],
    ('saglikci', 'toplu'): ['sağlıkçı/Standing 2H Magic Area Attack 02.fbx'],
    ('saglikci', 'dua'): ['sağlıkçı/Praying.fbx'],
    ('saglikci', 'saldiri_buyu'): ['sağlıkçı/Standing 1H Magic Attack 02.fbx'],
    ('saglikci', 'darbe'): ['sağlıkçı/Standing Melee Attack Downward.fbx'],
}

# Paketin dışında sonradan gelenler (animasyon yol haritası 6. aşama, 0.122.0): Yavuz'un 21.12.2026'da ayrıca indirdiği
# Mixamo "Without Skin" klipleri doğrudan mixamo/'ya kopyalandı; main() bunlara dokunmaz.
#   mixamo/savasci/blok.fbx       ← Great Sword Blocking            (Kalkan Duruşu)
#   mixamo/saglikci/savurma.fbx   ← Standing Melee Attack Horizontal (Arındıran Vuruş)
#   mixamo/buyucu/isinlanma.fbx   ← Standing 1H Magic Attack 03      (Işınlanma)
#   mixamo/cevik/yay_kacis.fbx    ← longbow/standing dodge backward  (Kaçış Atışı; paketteydi)
#   mixamo/cevik/yay_kos.fbx      ← Running (Yavuz, 23.12.2026; longbow/standing run forward yerine)


def deriyi_at(src, dst):
    """With Skin FBX: mesh'i tek üçgene indirip (deriye bağlı kalsın ki FBX'e dinlenme/bind pozu yazılsın; mesh'siz
    yazılınca Blender ilk kareyi dinlenme pozu sanıyor) iskelet + klibi FBX olarak yazar."""
    import bpy, bmesh
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in meshes[1:]:
        bpy.data.objects.remove(o)
    if meshes:
        me = meshes[0].data
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.delete(bm, geom=bm.faces[1:], context='FACES')
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
        bm.to_mesh(me); bm.free()
        me.materials.clear()
    for im in list(bpy.data.images):
        bpy.data.images.remove(im)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    f0, f1 = arm.animation_data.action.frame_range  # sahne 1-250'de kalırsa klip 250 kareye uzar
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = int(round(f0)), int(round(f1))
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=False, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                             bake_anim_simplify_factor=0.0, path_mode='STRIP', embed_textures=False)


def main(paket):
    tmp = tempfile.mkdtemp()
    lb = os.path.join(paket, 'Çevik', 'Pro Longbow Pack.zip')
    if os.path.exists(lb):
        zipfile.ZipFile(lb).extractall(os.path.join(tmp, 'longbow'))
    for (sinif, ad), parcalar in ESLEME.items():
        os.makedirs(os.path.join(HEDEF, sinif), exist_ok=True)
        for k, p in enumerate(parcalar):
            src = os.path.join(tmp, p) if p.startswith('longbow/') else os.path.join(paket, p)
            dst = os.path.join(HEDEF, sinif, ad + ('' if k == 0 else f'.{k + 1}') + '.fbx')
            if os.path.getsize(src) > 5_000_000:
                deriyi_at(src, dst)
                print(f'{p} → {os.path.relpath(dst, ROOT)} (deri atıldı, {os.path.getsize(dst) // 1024} KB)')
            else:
                shutil.copyfile(src, dst)
                print(f'{p} → {os.path.relpath(dst, ROOT)}')
    shutil.rmtree(tmp)


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else '/tmp/paket')
