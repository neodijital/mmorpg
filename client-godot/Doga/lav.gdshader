// Kül Dağları'nın lav ırmakları ve gölleri (Yontu.cs; örgüsü arazi dosyasından). Köşe: COLOR.r = derinlik / 3 m, UV = (ırmak
// boyunca yol, ortasından uzaklık) m. Görünüşü zemin.gdshader'daki eski lavla aynı (21.12.2026, Yavuz: "çok parlak ve yapay"):
// yüzeyin çoğu kara kabuk plakaları, aralarında akkor çatlak, ortada yavaş akan erimiş damar. Plakalar akıntıyla kayar.
// Işık glow eşiğinin altında kalır, yalnız çatlağın göbeği hafif parlar. Doku okumaz.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, shadows_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"

uniform vec3 renk : source_color = vec3(1.0, 0.36, 0.06);
uniform float guc = 1.35;
uniform float hiz = 0.16;      // m/sn

varying vec3 wp;

void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	float ic = smoothstep(0.02, 0.62, COLOR.r * 3.0);
	float t = TIME * hiz;
	vec2 p = vec2(UV.x - t, UV.y);
	float f1 = vnoise(vec2(p.x * 0.055, p.y * 0.12) + 3.0);
	float f2 = vnoise(p * vec2(0.22, 0.34) + 7.3);
	vec2 lp = p * vec2(0.34, 0.42);
	vec2 q = lp + (vec2(f2, vnoise(lp * 1.7 + 3.7)) - 0.5) * 0.9;
#ifdef ZEMIN_SADE
	float kenar = abs(vnoise(q * 1.1) - 0.5) * 1.6, hucre = 0.5;
#else
	vec2 qi = floor(q), qf = q - qi;
	float d1 = 8.0, d2 = 8.0, hucre = 0.0;
	for (int j = -1; j <= 1; j++)
	for (int i = -1; i <= 1; i++) {
		vec2 g = vec2(float(i), float(j));
		vec2 c = mod(qi + g, 289.0);
		vec2 o = vec2(hash12(c), hash12(c + 17.0));
		vec2 r = g + o - qf;
		float d = dot(r, r);
		if (d < d1) { d2 = d1; d1 = d; hucre = o.x; }
		else if (d < d2) d2 = d;
	}
	float kenar = sqrt(d2) - sqrt(d1);
#endif
	float erimis = smoothstep(0.50, 0.68, f1 * 0.7 + f2 * 0.25 + ic * 0.12) * smoothstep(0.35, 0.95, ic);
	float gen = 0.04 + 0.09 * ic + 0.14 * erimis;
	float catlak = (1.0 - smoothstep(gen * 0.3, gen, kenar)) * (0.30 + 0.70 * smoothstep(0.0, 0.5, ic));
	float cekirdek = 1.0 - smoothstep(0.0, gen * 0.35, kenar);
	float sicak = max(catlak, erimis);
	vec3 kizil = vec3(0.55, 0.07, 0.02);
	vec3 hot = mix(kizil, renk, clamp(sicak * 0.8 + (f2 - 0.5) * 0.4, 0.0, 1.0));
	hot = mix(hot, vec3(1.0, 0.6, 0.18), cekirdek * 0.3 + erimis * smoothstep(0.60, 0.85, f1) * 0.25);
	vec3 kabuk = vec3(0.030, 0.025, 0.024) * (0.7 + hucre * 0.6) * (0.55 + vnoise(p * 2.7 + 5.0) * 0.9);
	kabuk += kizil * 0.12 * (1.0 - smoothstep(0.0, gen * 2.5, kenar));
	float pulse = 0.9 + 0.1 * sin(TIME * 0.9 + f1 * 6.2832);
	ALBEDO = mix(kabuk, hot * 0.35, sicak);
	EMISSION = hot * (catlak * 0.55 + erimis * 0.36 + cekirdek * 0.25) * guc * pulse;
	ROUGHNESS = mix(0.92, 0.55, sicak);
	SPECULAR = 0.1;
}
