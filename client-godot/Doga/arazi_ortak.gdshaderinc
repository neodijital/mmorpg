// Zemin gölgelendiricilerinin ortak parçaları (ada.gdshader, sehir.gdshader, Kale/sur.gdshader).

// Normal haritası (OpenGL yönü, Godot normal_map sıkıştırması RG'de tutabilir: z yeniden hesaplanır).
vec3 nrm_unpack(vec4 t) {
	vec2 xy = t.xy * 2.0 - 1.0;
	return vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
}

// Üstten (XZ) döşenen dokunun normalini dünya yönüne çevirir: doku u = +X, v = +Z (resimde "yukarı" = -Z).
// n: nrm_unpack sonucu, base: yüzeyin kendi (yumuşak) normali, k: kabartı gücü.
vec3 nrm_top(vec3 n, vec3 base, float k) {
	return normalize(base + vec3(n.x, 0.0, -n.y) * k);
}

vec2 rot2(vec2 p, float a) {
	float c = cos(a), s = sin(a);
	return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}

float luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}
