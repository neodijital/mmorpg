// Yanardağın dumanı (Scripts/World/Yanardag.cs): kameraya dönen tek dörtgen, hesaplanan gürültü; doku yok.
shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;

#include "res://Stil/yanardag_ortak.gdshaderinc"
#include "res://Doga/arazi_ortak.gdshaderinc"
#include "res://Stil/hava.gdshaderinc"

uniform vec3 duman : source_color = vec3(0.21, 0.18, 0.17);
uniform vec3 acik : source_color = vec3(0.44, 0.39, 0.365);
uniform vec3 lav : source_color = vec3(1.0, 0.36, 0.08);

void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	vec3 sag = normalize(cross(vec3(0.0, 1.0, 0.0), CAMERA_POSITION_WORLD - o));
	vec3 w = o + sag * VERTEX.x + vec3(0.0, VERTEX.y, 0.0);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(yakina_cek(w, CAMERA_POSITION_WORLD), 1.0)).xyz;
}

void fragment() {
	float y = 1.0 - UV.y;                               // 0: ağız, 1: tepe
	float t = TIME * 0.035;
	float orta = 0.5 + 0.17 * y * y + (vnoise(vec2(y * 3.0 - t * 2.0, 4.0)) - 0.5) * 0.16 * y;   // rüzgârla yana yatar
	float en = 0.05 + 0.26 * pow(y, 0.75);
	float x = (UV.x - orta) / en;
	vec2 q = vec2(x * 1.6, y * 5.0 / (0.5 + y) - t * 6.0);
	float n = vnoise(q * 1.1 + 5.0) * 0.5 + vnoise(q * 2.4 + 11.0) * 0.3 + vnoise(q * 5.2 + 23.0) * 0.2;
	float a = smoothstep(1.0, 0.25, abs(x) + (0.5 - n) * 1.1) * smoothstep(1.0, 0.45, y) * smoothstep(0.0, 0.05, y);
	vec3 c = mix(duman, acik, clamp(n * 1.1 + x * 0.25 - 0.1 + y * 0.25, 0.0, 1.0));
	c += lav * 0.20 * smoothstep(0.22, 0.0, y) * n;      // dibi lavdan aydınlanır
	ALBEDO = c * mix(1.0, 0.28, stil_hava.x);
	ALPHA = a * 0.92;
}
