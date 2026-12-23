// Sınır Savaşı bayrağı (FlagView.cs): direğe bağlı, rüzgârda dalgalanan keten bez. Şerit, kenar ve çatal uç hesapla çizilir.
// Mesh: PlaneMesh/QuadMesh, UV.x direkten uca, UV.y yukarıdan aşağı.
shader_type spatial;
render_mode cull_disabled;

#include "res://Stil/toon_ortak.gdshaderinc"

uniform vec4 renk : source_color = vec4(0.9, 0.9, 0.86, 1.0);
uniform vec4 serit : source_color = vec4(0.72, 0.58, 0.3, 1.0);

varying float egim;

float dalga(float u, float v, float t) {
	return (sin(u * 6.5 - t * 4.2 + v * 1.3) * 0.17 + sin(u * 13.0 - t * 6.7 + v * 2.7) * 0.05) * smoothstep(0.0, 0.5, u);
}

void vertex() {
	float t = TIME;
	float d = dalga(UV.x, UV.y, t);
	float e = 0.02;
	egim = (dalga(UV.x + e, UV.y, t) - d) / e;
	VERTEX.z += d;
	VERTEX.y -= UV.x * UV.x * 0.22;   // uç kendi ağırlığıyla sarkar
	NORMAL = normalize(vec3(-egim * 0.45, 0.0, 1.0));
}

void fragment() {
	vec2 p = UV;
	if (p.x > 0.8 + abs(p.y - 0.5) * 0.4) discard;   // kırlangıç kuyruğu
	float kenar = step(p.y, 0.07) + step(0.93, p.y) + step(0.74 + abs(p.y - 0.5) * 0.4, p.x);
	vec2 m = (p - vec2(0.36, 0.5)) * vec2(1.6, 1.0);
	float halka = smoothstep(0.012, 0.0, abs(length(m) - 0.27) - 0.025);
	float hac = step(max(abs(m.x), abs(m.y)), 0.22) * (step(abs(m.x), 0.035) + step(abs(m.y), 0.035));
	float desen = clamp(kenar + halka + hac, 0.0, 1.0);
	// Keten dokuma ve solma: yakında ince iplik, uzakta kaybolur.
	vec2 ip = p * vec2(260.0, 170.0);
	float yakin = clamp(1.0 - fwidth(ip.x) * 0.9, 0.0, 1.0);
	float iplik = mix(1.0, 0.9 + 0.1 * sin(ip.x * 6.2832) * sin(ip.y * 6.2832), yakin);
	float leke = 0.88 + 0.12 * sin(p.x * 9.0 + sin(p.y * 7.0) * 1.7);
	ALBEDO = stil_renk(mix(renk.rgb, serit.rgb, desen) * iplik * leke * (0.86 + 0.14 * cos(egim * 1.6)));
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
