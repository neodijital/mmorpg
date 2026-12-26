// Kulenin altındaki bulut denizi (KuleSahnesi.cs): üst üste iki düzlem, hesapla üretilen gürültü. Uzakta ufkun rengine karışır.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;

uniform vec3 acik : source_color = vec3(1.0, 0.95, 0.9);
uniform vec3 koyu : source_color = vec3(0.5, 0.5, 0.65);
uniform vec3 ufuk : source_color = vec3(0.7, 0.75, 0.85);
uniform float olcek = 0.018;
uniform float hiz = 0.35;
uniform float kapali = 0.42;   // küçüldükçe daha dolu
uniform float yaricap = 700.0;

varying vec2 yer;

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float gur(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

float bulut(vec2 p) {
	return gur(p) * 0.52 + gur(p * 2.13 + 7.1) * 0.27 + gur(p * 4.37 + 3.7) * 0.14 + gur(p * 9.1) * 0.07;
}

void vertex() {
	yer = VERTEX.xz;
}

void fragment() {
	float r = length(yer);
	vec2 p = yer * olcek + vec2(TIME * hiz * 0.02, TIME * hiz * 0.013);
	p += (gur(p * 0.7 + 11.0) - 0.5) * 0.9;
	float n = bulut(p);
	float isikli = bulut(p + vec2(0.09, 0.13));             // güneşe bakan yamaç
	float dolu = smoothstep(kapali - 0.12, kapali + 0.20, n);
	vec3 c = mix(koyu, acik, clamp(0.45 + (n - isikli) * 3.2 + (n - 0.5) * 0.9, 0.0, 1.0));
	float uzak = smoothstep(yaricap * 0.16, yaricap * 0.72, r);
	ALBEDO = mix(c, ufuk, uzak);
	ALPHA = mix(dolu, 1.0, uzak) * smoothstep(yaricap, yaricap * 0.92, r);
}
