@tool
extends EditorScenePostImport
# Yaratık modellerinin uzaktan bakınca kullanılan sade kademeleri (LOD). Godot'un kendi sadeleştiricisi Tripo ve Meshy
# modellerinde takılıyor (normal ve doku dikişleri çok): 92 modelin 83'ü 12 m'de bile tam üçgenle çiziliyordu.
# Kademeler önceden hesaplanır (tools/canavar-modelleri/lod/yap.sh → Lod/<model>.lod); içe aktarırken yalnız modele eklenir.
# Köşeler ve yakındaki görünüş aynı kalır. Dosya yoksa ya da model değişmişse Godot'un kademeleri kalır (uyarı yazar).
# Bu betik her .glb.import'ta import_script/path olarak yazılı (yap.sh yazar).

func _post_import(sahne: Node) -> Object:
	var ad := get_source_file().get_file().get_basename()
	var yol := "res://Canavarlar/Lod/%s.lod" % ad
	if not FileAccess.file_exists(yol):
		push_warning("[LOD] %s yok: tools/canavar-modelleri/lod/yap.sh çalıştır" % yol)
		return sahne
	var dosya := FileAccess.open_compressed(yol, FileAccess.READ, FileAccess.COMPRESSION_ZSTD)
	var yuzeyler: Array = dosya.get_var()
	var n := 0
	for mi: MeshInstance3D in sahne.find_children("*", "MeshInstance3D", true, false):
		var eski := mi.mesh as ArrayMesh
		var yeni := ArrayMesh.new()
		var golge := ArrayMesh.new()
		for y in eski.get_surface_count():
			var a := eski.surface_get_arrays(y)
			var kayit: Dictionary = yuzeyler[n] if n < yuzeyler.size() else {}
			n += 1
			if kayit.is_empty() or kayit.kose != a[Mesh.ARRAY_VERTEX].size() or kayit.ozet != hash(a[Mesh.ARRAY_INDEX]):
				push_warning("[LOD] %s değişmiş: tools/canavar-modelleri/lod/yap.sh çalıştır" % ad)
				return sahne
			var bayrak := eski.surface_get_format(y) & (Mesh.ARRAY_FLAG_USE_8_BONE_WEIGHTS | Mesh.ARRAY_FLAG_COMPRESS_ATTRIBUTES)
			yeni.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a, [], kayit.lod, bayrak)
			yeni.surface_set_name(y, eski.surface_get_name(y))
			yeni.surface_set_material(y, eski.surface_get_material(y))
			_golge_ekle(golge, a, kayit.lod, bayrak)
		yeni.resource_name = eski.resource_name
		yeni.custom_aabb = eski.custom_aabb
		if eski.shadow_mesh:
			yeni.shadow_mesh = golge
		mi.mesh = yeni
	return sahne

# Gölge ve derinlik için yalnız konum ve kemik taşıyan, dikişleri kaynaşmış kopya (Godot'un create_shadow_meshes'i gibi).
func _golge_ekle(golge: ArrayMesh, a: Array, lodlar: Dictionary, bayrak: int) -> void:
	var kose: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
	var kemikli := a[Mesh.ARRAY_BONES] != null
	var pay := 8 if bayrak & Mesh.ARRAY_FLAG_USE_8_BONE_WEIGHTS else 4
	var yer := {}
	var esle := PackedInt32Array()
	esle.resize(kose.size())
	var v := PackedVector3Array()
	var kemik := PackedInt32Array()
	var agirlik := PackedFloat32Array()
	for i in kose.size():
		var anahtar: Array = [kose[i]]
		if kemikli:
			anahtar.append(a[Mesh.ARRAY_BONES].slice(i * pay, i * pay + pay))
			anahtar.append(a[Mesh.ARRAY_WEIGHTS].slice(i * pay, i * pay + pay))
		if not yer.has(anahtar):
			yer[anahtar] = v.size()
			v.append(kose[i])
			if kemikli:
				kemik.append_array(anahtar[1])
				agirlik.append_array(anahtar[2])
		esle[i] = yer[anahtar]
	var cevir := func(sira: PackedInt32Array) -> PackedInt32Array:
		var s := PackedInt32Array()
		s.resize(sira.size())
		for i in sira.size():
			s[i] = esle[sira[i]]
		return s
	var g := []
	g.resize(Mesh.ARRAY_MAX)
	g[Mesh.ARRAY_VERTEX] = v
	if kemikli:
		g[Mesh.ARRAY_BONES] = kemik
		g[Mesh.ARRAY_WEIGHTS] = agirlik
	g[Mesh.ARRAY_INDEX] = cevir.call(a[Mesh.ARRAY_INDEX])
	var l := {}
	for e in lodlar:
		l[e] = cevir.call(lodlar[e])
	golge.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, g, [], l, bayrak)
