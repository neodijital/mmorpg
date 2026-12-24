// Uzak süs (Yanardag.cs): köşeyi kamera ile kendi arasındaki çizgide yakına çeker. Ekrandaki yeri değişmez, kameranın uzak
// sınırına takılmaz; uzaktaki yine arkada kalır.
vec3 yakina_cek(vec3 w, vec3 cam) {
	vec3 v = w - cam;
	float l = length(v);
	return cam + v * min(1.0, (1080.0 + l * 0.04) / l);
}
