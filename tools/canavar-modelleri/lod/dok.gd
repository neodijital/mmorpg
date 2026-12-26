extends SceneTree
# yap.sh kullanır. -- dok KLASOR: yaratık yüzeylerini KLASOR/<model>.<yüzey>.ham olarak yazar.
#                  -- topla KLASOR: sade'nin çıktılarını (.lod) Canavarlar/Lod/<model>.lod dosyalarında toplar.
func _init() -> void:
	var arg := OS.get_cmdline_user_args()
	var klasor := arg[1]
	for f in DirAccess.get_files_at("res://Canavarlar"):
		if not f.ends_with(".glb"):
			continue
		var ad := f.get_basename()
		var kok: Node = load("res://Canavarlar/" + f).instantiate()
		var kayitlar := []
		for m: MeshInstance3D in kok.find_children("*", "MeshInstance3D", true, false):
			for y in m.mesh.get_surface_count():
				var a: Array = m.mesh.surface_get_arrays(y)
				var yol := "%s/%s.%d" % [klasor, ad, kayitlar.size()]
				if arg[0] == "dok":
					var d := FileAccess.open(yol + ".ham", FileAccess.WRITE)
					d.store_32(a[Mesh.ARRAY_VERTEX].size())
					d.store_32(a[Mesh.ARRAY_INDEX].size())
					for k in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_INDEX]:
						d.store_buffer(a[k].to_byte_array())
					kayitlar.append(0)
					continue
				var o := FileAccess.open(yol + ".lod", FileAccess.READ)
				var lod := {}
				for i in o.get_32():
					var hata := o.get_float()
					lod[hata] = o.get_buffer(o.get_32() * 4).to_int32_array()
				kayitlar.append({kose = a[Mesh.ARRAY_VERTEX].size(), ozet = hash(a[Mesh.ARRAY_INDEX]), lod = lod})
		if arg[0] == "topla":
			FileAccess.open_compressed("res://Canavarlar/Lod/%s.lod" % ad, FileAccess.WRITE, FileAccess.COMPRESSION_ZSTD).store_var(kayitlar)
		kok.free()
	quit()
