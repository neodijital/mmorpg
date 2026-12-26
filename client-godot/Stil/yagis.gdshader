// Yağan damla, savrulan kum ve kül (Scripts/World/HavaDurumu.cs): hepsi tek örgü. Damlanın yeri zamanla burada ilerler ve
// kameranın çevresindeki 22 m'lik kutuda döner; işlemci hiçbir damlaya dokunmaz. Doku yok.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://Stil/hava.gdshaderinc"

uniform vec3 hiz = vec3(1.6, -17.0, 0.8);
uniform float boy = 0.7;
uniform float en = 0.013;
uniform vec4 renk = vec4(0.8, 0.85, 0.92, 0.36);
uniform float siddet = 1.0;

varying float solma;

const vec3 KUTU = vec3(22.0, 14.0, 22.0);

void vertex() {
	vec3 orta = MODEL_MATRIX[3].xyz;
	float t = mod(TIME, 1800.0) * (0.85 + 0.3 * UV2.x);
	vec3 p = VERTEX * KUTU + hiz * t;
	p.xz += sin(TIME * 0.9 + UV2.y * 6.283) * 0.25 * step(-6.0, hiz.y);   // kum ve kül dalgalanır
	p = mod(p - orta + KUTU * 0.5, KUTU) - KUTU * 0.5 + orta;
	vec3 yon = normalize(hiz);
	vec3 bak = p - CAMERA_POSITION_WORLD;
	float u = length(bak);
	vec3 yan = normalize(cross(yon, bak));
	float gen = en * max(1.0, u * 0.14);      // uzakta bir pikselden ince kalıp titremesin
	vec3 w = p + yan * (UV.x - 0.5) * gen + yon * (UV.y - 0.5) * boy * (0.7 + 0.6 * UV2.y);
	solma = smoothstep(1.2, 3.0, u) * (1.0 - smoothstep(9.0, 13.5, u)) * step(UV2.y, siddet);
	if (solma <= 0.0) w = orta;
	MODELVIEW_MATRIX = VIEW_MATRIX;
	VERTEX = w;
}

void fragment() {
	float x = 1.0 - abs(UV.x - 0.5) * 2.0;
	float y = 1.0 - abs(UV.y - 0.5) * 2.0;
	ALBEDO = renk.rgb * mix(1.0, 0.42, stil_hava.x);
	ALPHA = renk.a * x * smoothstep(0.0, 0.6, y) * solma;
}
