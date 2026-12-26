// Fırtınada ufukta çakan şimşek (Scripts/World/HavaDurumu.cs → Cak): kırık çizgi, iki dal ve çevresindeki parıltı. Doku yok.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform float tohum = 1.0;
uniform float guc = 0.0;

float h(float n) { return fract(sin(n * 91.345 + tohum) * 47453.5453); }

float kirik(float y, float s, float k) {
	float a = y * k, i = floor(a);
	return mix(h(i + s), h(i + 1.0 + s), fract(a)) - 0.5;
}

float cizgi(float x, float y, float s) {
	return x - kirik(y, s, 7.0) * 0.34 - kirik(y, s + 40.0, 23.0) * 0.07;
}

void fragment() {
	float y = 1.0 - UV.y;
	float x = UV.x - 0.5;
	float d = abs(cizgi(x, y, 0.0));
	float p = 0.0028 / (d + 0.0012);
	for (int i = 1; i < 3; i++) {
		float kok = 0.35 + 0.35 * h(float(i) * 3.0);
		float asagi = max(kok - y, 0.0);
		float e = abs(cizgi(x + (h(float(i)) - 0.5) * 1.3 * asagi, y, 0.0) );
		p += step(y, kok) * step(kok - 0.3, y) * 0.0012 / (e + 0.0015) * (1.0 - asagi / 0.3);
	}
	float kenar = smoothstep(0.5, 0.2, abs(x)) * smoothstep(1.0, 0.85, y) * smoothstep(0.0, 0.08, y);
	ALBEDO = vec3(0.72, 0.80, 1.0) * (min(p, 2.0) + 0.10 * exp(-x * x * 18.0) * y) * kenar * guc;
}
