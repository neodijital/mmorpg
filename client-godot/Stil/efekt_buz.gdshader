// Buz kristali (ElementFx.Gorsel.cs): buz mızrağı, Buz Kafesi'nin dikenleri ve don kabuğu. İçi derin mavi ve yarı
// saydam, kenarları ve ucu kırağılı beyaz, içinde çatlaklar; güneşi yansıtır.
shader_type spatial;
render_mode blend_mix, cull_back, depth_draw_opaque, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform float saydam = 0.72;    // düz bakılan yüzün doluluğu
uniform float parlama = 0.1;   // gölgede de okunması için kendi ışığı

varying vec3 yer;
varying float uc;

void vertex() {
	yer = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	uc = UV.y;
}

void fragment() {
	float yuz = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float kenar = pow(1.0 - yuz, 2.5);
	float n = ef_bulut(yer * 3.5);
	float c = ef_bulut(yer * vec3(6.0, 1.7, 6.0) + 11.0);
	float catlak = 1.0 - smoothstep(0.0, 0.03, abs(c - 0.5));
	float kiragi = smoothstep(0.55, 1.0, uc + (n - 0.5) * 0.5);
	vec3 r = mix(vec3(0.07, 0.30, 0.46), vec3(0.22, 0.52, 0.68), n);
	r = mix(r, vec3(0.86, 0.96, 1.0), clamp(kenar * 0.6 + catlak * 0.3 + kiragi * 0.5, 0.0, 1.0));
	ALBEDO = r;
	EMISSION = r * parlama;
	ROUGHNESS = 0.12 + 0.35 * kiragi;
	SPECULAR = 0.7;
	ALPHA = clamp(saydam + kenar * 0.35 + catlak * 0.12 + kiragi * 0.2, 0.0, 1.0);
}
