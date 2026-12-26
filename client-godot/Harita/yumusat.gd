@tool
extends EditorScenePostImport
# Hazır ada modelinin (Meshy) normallerini yumuşatır: model düz (yüz başına) normallerle geliyor; aynı yerdeki köşelerin
# normalleri bütün parçalar boyunca ortalanır. Eskiden oyun açılırken yapılıyordu ve yükleme ekranını tek karede ~0,35 sn
# donduruyordu; sonuç hep aynı olduğu için artık içe aktarırken bir kez hesaplanır (Island.cs hazır bulur).

func _post_import(sahne: Node) -> Object:
	var parcalar := sahne.find_children("*", "MeshInstance3D", true, false)
	var toplam := {}
	for mi: MeshInstance3D in parcalar:
		var a := mi.mesh.surface_get_arrays(0)
		var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
		var sira: PackedInt32Array = a[Mesh.ARRAY_INDEX]
		var eski: PackedVector3Array = a[Mesh.ARRAY_NORMAL]
		var xf := _yer(mi, sahne)
		for i in range(0, sira.size(), 3):
			var p := xf * v[sira[i]]
			var yuz := (xf * v[sira[i + 1]] - p).cross(xf * v[sira[i + 2]] - p)   # alanla ağırlıklı
			if yuz.dot(xf.basis * eski[sira[i]]) < 0.0:   # yüzün yönü modelin kendi normaline göre (sarımdan bağımsız)
				yuz = -yuz
			for k in 3:
				var anahtar := _anahtar(xf * v[sira[i + k]])
				toplam[anahtar] = toplam.get(anahtar, Vector3.ZERO) + yuz
	for mi: MeshInstance3D in parcalar:
		var a := mi.mesh.surface_get_arrays(0)
		var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
		var eski: PackedVector3Array = a[Mesh.ARRAY_NORMAL]
		var xf := _yer(mi, sahne)
		var ters := xf.basis.inverse()
		var yeni := PackedVector3Array()
		yeni.resize(v.size())
		for i in v.size():
			var t: Vector3 = toplam.get(_anahtar(xf * v[i]), Vector3.ZERO)
			var n := (ters * t).normalized() if t.length_squared() > 1e-12 else Vector3.UP
			yeni[i] = -n if eski[i].dot(n) < 0.0 else n
		a[Mesh.ARRAY_NORMAL] = yeni
		a[Mesh.ARRAY_TANGENT] = null
		var orgu := ArrayMesh.new()
		orgu.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a)
		orgu.surface_set_material(0, mi.mesh.surface_get_material(0))
		mi.mesh = orgu
	return sahne

func _yer(n: Node3D, kok: Node) -> Transform3D:
	var t := n.transform
	while n != kok and n.get_parent() is Node3D and n.get_parent() != kok:
		n = n.get_parent()
		t = n.transform * t
	return t

func _anahtar(v: Vector3) -> Vector3i:
	return Vector3i(roundi(v.x * 20.0), roundi(v.y * 20.0), roundi(v.z * 20.0))
