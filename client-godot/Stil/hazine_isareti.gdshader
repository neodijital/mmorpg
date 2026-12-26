// Hazinenin yerdeki işareti (Scripts/Entities/HazineYeri.cs): eskitilmiş kırmızı çarpı; kazarken çevresinde dolan altın halka.
// UV: işaretin merkezine göre metre.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;

uniform float dolum = 0.0;      // 0..1 kazı
uniform float acilma = 0.0;     // 0..1 belirme
uniform bool kadim = false;

float gurultu(vec2 p) {
	return fract(sin(dot(floor(p), vec2(127.1, 311.7))) * 43758.5453);
}

void fragment() {
	vec2 p = UV;
	float r = length(p);
	vec2 d = vec2(p.x + p.y, p.x - p.y) * 0.7071;
	float kol = min(abs(d.x) + step(1.15, abs(d.y)) * 9.0, abs(d.y) + step(1.15, abs(d.x)) * 9.0);
	float puruz = gurultu(p * 14.0) * 0.05 + gurultu(p * 5.0) * 0.05;
	float carpi = smoothstep(0.25, 0.17, kol + puruz) * step(0.12, gurultu(p * 22.0));
	float cerceve = smoothstep(0.09, 0.04, abs(r - 1.62)) * step(0.35, fract(atan(p.y, p.x) * 2.5465));
	float aci = fract(atan(p.x, p.y) / 6.28318 + 1.0);
	float halka = smoothstep(0.13, 0.08, abs(r - 1.62)) * step(aci, dolum) * step(0.001, dolum);
	float nabiz = 0.75 + 0.25 * sin(TIME * 4.0);
	vec3 boya = kadim ? vec3(1.0, 0.45, 0.08) : vec3(0.85, 0.10, 0.05);
	vec3 altin = vec3(1.0, 0.78, 0.28);
	ALBEDO = mix(mix(boya, altin, cerceve * (1.0 - carpi)), altin * 0.92, halka);
	ALPHA = max(max(carpi * 0.9, cerceve * 0.7 * nabiz), halka) * acilma;
}
