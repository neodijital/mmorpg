// Skill simgesi (ElementFx.Simge): kameraya dönen, bir an parlayıp sönen işaret. sekil: 0 kalkan, 1 haç, 2 nişangâh,
// 3 yarılan kalkan, 4 kapalı ağız (çapraz çizgili halka). ilerleme 0 → 1: büyüyüp oturur, sonra söner.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform vec3 renk = vec3(1.0, 0.85, 0.4);
uniform int sekil = 0;
uniform float ilerleme = 0.0;
uniform float tohum = 0.0;
uniform float one = 0.5;

void vertex() {
	float b = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * b, INV_VIEW_MATRIX[1] * b, INV_VIEW_MATRIX[2] * b, MODEL_MATRIX[3]);
	MODELVIEW_MATRIX[3].z += one;                  // gövdenin içinde kalmasın
}

float kalkan(vec2 p) {                             // < 0 içeride
	p.x = abs(p.x);
	float yan = 0.62 - 0.62 * pow(clamp((-p.y + 0.1) / 0.95, 0.0, 1.0), 2.0);
	float ust = p.y - 0.62 + 0.12 * cos(p.x * 5.0);
	return max(p.x - yan, ust);
}

float kutu(vec2 p, vec2 b) {
	vec2 d = abs(p) - b;
	return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}

void fragment() {
	vec2 p = (UV * 2.0 - 1.0) * vec2(1.0, -1.0) * 1.15;
	float ac = 0.0;
	float d;
	float cizgi = 0.05;
	if (sekil == 1) {
		d = min(kutu(p, vec2(0.17, 0.72)), kutu(p - vec2(0.0, 0.18), vec2(0.5, 0.17)));
	} else if (sekil == 2) {
		float r = length(p);
		float halka = abs(r - mix(1.0, 0.55, smoothstep(0.0, 0.45, ilerleme))) - 0.035;
		vec2 q = abs(p);
		float kol = min(kutu(q - vec2(0.62, 0.0), vec2(0.2, 0.03)), kutu(q - vec2(0.0, 0.62), vec2(0.03, 0.2)));
		d = min(min(halka, kol), r - 0.05);
	} else if (sekil == 4) {
		float r = length(p);
		vec2 q = mat2(vec2(0.707, 0.707), vec2(-0.707, 0.707)) * p;
		d = min(abs(r - 0.68) - 0.08, kutu(q, vec2(0.68, 0.07)));
	} else {
		if (sekil == 3) {                          // zikzak çatlak boyunca iki yana ayrılır
			ac = smoothstep(0.25, 0.8, ilerleme) * 0.28;
			float zik = (abs(fract(p.y * 2.2) - 0.5) - 0.25) * 0.42;
			float yan = sign(p.x - zik);
			p.x -= yan * ac;
			p.y += ac * 0.5;
			d = max(kalkan(p), -(yan * (p.x - zik)) + 0.02);
		} else d = kalkan(p);
	}
	float kenar = smoothstep(cizgi, 0.0, abs(d + cizgi));
	float ic = smoothstep(0.02, -0.02, d);
	float dolgu = (sekil == 0 || sekil == 3) ? 0.42 + 0.25 * smoothstep(0.03, 0.0, abs(p.x)) + 0.12 * p.y : 1.0;
	float hale = exp(-max(d, 0.0) * 9.0) * 0.35;
	// Üstünden bir kez geçen parıltı.
	float par = smoothstep(0.16, 0.0, abs(p.x + p.y * 0.5 - mix(-1.6, 1.8, clamp(ilerleme * 2.2, 0.0, 1.0)))) * ic;
	float gorun = smoothstep(0.0, 0.12, ilerleme) * (1.0 - smoothstep(0.55, 1.0, ilerleme));
	ALBEDO = mix(renk, vec3(1.0) + renk * 0.7, clamp(kenar * 0.75 + par, 0.0, 1.0));
	ALPHA = clamp(max(max(kenar, ic * dolgu), hale) + par * 0.5, 0.0, 1.0) * gorun * smoothstep(1.15, 0.95, max(abs(UV.x * 2.0 - 1.0), abs(UV.y * 2.0 - 1.0)) * 1.15);
}
