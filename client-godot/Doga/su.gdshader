// Kızıl Kanyon'un sığ nehri (Yontu.cs; örgüsü arazi dosyasından, tools/meshy/arazi_yontu.py). Köşe: COLOR.r = derinlik / 3 m,
// UV = (ırmak boyunca yol, ortasından uzaklık) m. Turkuaz, dibi görünen su; akıntıyla kayan kıpırtı, kıyıda ve sığda köpük.
// Kıyı çizgisini zemin keser. Piksel başına iki gürültü okuması; ekran ya da derinlik dokusu okunmaz (telefon).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx, depth_draw_never, shadows_disabled;

#include "res://Stil/hava.gdshaderinc"

uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
uniform vec3 sig : source_color = vec3(0.24, 0.52, 0.47);
uniform vec3 derin : source_color = vec3(0.04, 0.27, 0.31);
uniform vec3 gok : source_color = vec3(0.62, 0.76, 0.86);
uniform float hiz = 1.4;

varying vec3 wp;

void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	float d = COLOR.r * 3.0;
	float t = TIME * hiz;
	// Akıntı ortada hızlı, kıyıda yavaş görünsün diye iki katman ayrı hızda kayar.
	float a = texture(noise_tex, vec2((UV.x - t) * 0.055, UV.y * 0.11)).r;
	float b = texture(noise_tex, vec2((UV.x - t * 1.7) * 0.17, UV.y * 0.24 + a * 0.12)).r;
	vec3 n = normalize(vec3((b - 0.5) * 0.5, 1.0, (a - 0.5) * 0.6));
	vec3 bak = normalize(wp - CAMERA_POSITION_WORLD);
	float fres = 0.05 + 0.60 * pow(1.0 - clamp(-dot(bak, n), 0.0, 1.0), 4.0);
	float der = smoothstep(0.05, 0.85, d);
	vec3 su = mix(sig, derin, der) * (0.85 + 0.35 * b);
	// Köpük: kıyıda ince, kıpırdayan şerit; akıntı boyunca seyrek çizgiler.
	float kopuk = smoothstep(0.24, 0.02, d - (b - 0.45) * 0.34) * smoothstep(0.30, 0.62, b * 0.65 + a * 0.35);
	kopuk = max(kopuk * 0.85, smoothstep(0.70, 0.80, b) * smoothstep(0.42, 0.62, a) * 0.5);
	ALBEDO = mix(su, vec3(0.90, 0.95, 0.93), kopuk);
	EMISSION = gok * fres * 0.32 * (1.0 - kopuk) * gok_yansi();
	ALPHA = clamp(mix(0.42, 0.88, der) + fres * 0.4 + kopuk * 0.6, 0.0, 0.95) * smoothstep(-0.02, 0.07, d);
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	ROUGHNESS = 0.22;
	SPECULAR = 0.35;
}
