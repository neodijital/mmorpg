// Işık sütunu (ElementFx.Sutun): açık uçlu silindirde aşağıdan yukarı akan ışık telleri, tepesi saydamlaşır. ilerleme
// 0 → 1: sütun yerden yükselir, incelerek söner.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform vec3 renk = vec3(0.4, 1.0, 0.5);
uniform float ilerleme = 0.0;
uniform float yon = 1.0;                           // 1: yukarı akar, -1: gökten iner
uniform float tohum = 0.0;

varying vec3 yer;

void vertex() {
	yer = VERTEX;
	VERTEX.xz *= 1.0 - 0.35 * ilerleme * ilerleme;
}

void fragment() {
	float y = 1.0 - UV.y;                          // 0 yer, 1 tepe
	float a = atan(yer.x, yer.z);
	vec2 c = vec2(cos(a), sin(a));
	float tel = ef_gurultu(vec3(c * 4.0 + tohum, y * 1.3 - ilerleme * 3.2 * yon));
	tel = smoothstep(0.42, 0.85, tel) + smoothstep(0.62, 0.9, ef_gurultu(vec3(c * 9.0 - tohum, y * 2.0 - ilerleme * 5.0 * yon))) * 0.6;
	float acik = yon > 0.0 ? smoothstep(ilerleme * 5.0, ilerleme * 5.0 - 0.35, y) : smoothstep(1.0 - ilerleme * 6.0, 1.35 - ilerleme * 6.0, y);
	float kenar = 1.0 - abs(dot(normalize(NORMAL), VIEW));
	float dip = smoothstep(1.0, 0.0, y);
	ALBEDO = renk * (0.55 + tel) + vec3(0.35) * tel * dip;
	ALPHA = clamp((tel * 0.85 + 0.12) * dip * mix(1.0, 0.45, kenar) * acik * (1.0 - smoothstep(0.45, 1.0, ilerleme)), 0.0, 1.0);
}
