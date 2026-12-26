// Geçit kapısının dönen girdabı ve çevresindeki ışık halkası (GateView.cs). Girdap kapının iki yüzünde, halka yerde:
// kapıya hangi yönden gelinirse gelinsin geçit olduğu okunur. UV: 0..1, ortası (0.5, 0.5).
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, shadows_disabled, depth_draw_never;

#include "efekt_ortak.gdshaderinc"

uniform bool halka = false;
uniform vec3 koyu = vec3(0.05, 0.26, 0.85);
uniform vec3 acik = vec3(0.55, 1.05, 1.25);

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p), a = atan(p.y, p.x);
	if (halka) {
		// Taş basamakların dışında ince iki halka ve aralarında yavaş dönen ışık çizgileri.
		float ic = smoothstep(0.022, 0.0, abs(r - 0.80)), dis = smoothstep(0.03, 0.0, abs(r - 0.95));
		float cizgi = smoothstep(0.86, 0.96, cos(a * 24.0 + TIME * 0.7)) * smoothstep(0.80, 0.83, r) * smoothstep(0.94, 0.91, r);
		float pus = smoothstep(0.62, 0.86, r) * smoothstep(1.0, 0.86, r) * 0.22;
		float nabiz = 0.8 + 0.2 * sin(TIME * 1.8);
		ALBEDO = mix(koyu, acik, clamp(ic + dis, 0.0, 1.0));
		ALPHA = clamp(ic * 0.75 + dis * 0.85 + cizgi * 0.55 + pus, 0.0, 0.9) * nabiz;
	} else {
		// Sarmal kollar merkeze akar; kenarda söner, altındaki dokulu girdap görünmeye devam eder.
		float kol = 0.5 + 0.5 * sin(a * 3.0 - log(r + 0.06) * 5.0 + TIME * 2.2);
		float ince = 0.5 + 0.5 * sin(a * 7.0 - log(r + 0.06) * 9.0 + TIME * 3.1);
		float isik = pow(kol, 2.0) * 0.6 + pow(ince, 4.0) * 0.35;
		float orta = exp(-r * r * 9.0);
		ALBEDO = mix(koyu, acik, clamp(isik + orta, 0.0, 1.0));
		ALPHA = clamp(isik * 0.75 + orta * 0.8, 0.0, 0.85) * smoothstep(1.0, 0.72, r);
	}
}
