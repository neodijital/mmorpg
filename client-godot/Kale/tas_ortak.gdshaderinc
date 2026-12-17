// Kale shader'larının ortak taş ayrıntısı (Kale/sur.gdshader: Kenney kalesi, Kale/meshy_detay.gdshader: Meshy kalesi).
// Doku dünya koordinatıyla, yüzeyin baktığı eksene göre döşenir (modellerin UV'si renk için, taş için değil):
// yatay yüzde XZ, duvarda baktığı yana göre ZY ya da XY. Normal haritası da o eksene çevrilir.
// İkisi de aynı vertex()'i kullanır: dünya konumu ve normali.

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

// Duvarın (dikey yüzün) doku koordinatı: X'e bakıyorsa ZY, Z'ye bakıyorsa XY.
vec2 tas_duvar_uv(vec3 p, vec3 wn, float tile) {
	vec3 an = abs(wn);
	if (an.x > an.z) return vec2(p.z * sign(wn.x), -p.y) / tile;
	return vec2(-p.x * sign(wn.z), -p.y) / tile;
}

// Normal haritasından okunan sapmayı (nrm_unpack) duvarın dünya eksenine çevirir.
vec3 tas_duvar_n(vec3 n, vec3 wn) {
	vec3 an = abs(wn);
	if (an.x > an.z) return vec3(0.0, n.y, n.x * sign(wn.x));
	return vec3(-n.x * sign(wn.z), n.y, 0.0);
}

// Yatay yüzün (zemin, sur üstü) sapması.
vec3 tas_zemin_n(vec3 n) {
	return vec3(n.x, 0.0, -n.y);
}
