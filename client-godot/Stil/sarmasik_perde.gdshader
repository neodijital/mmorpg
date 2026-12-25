// Jungle'da kapalı aşama kapısının büyüsü (JungleGateView.cs): kazıkların arasından yükselen yeşil ışık telleri.
// Yerde güçlü, yukarıda söner; düz bir cam gibi durmaz, geçilmez olduğu uzaktan okunur. UV: metre (x boyunca, y yukarı).
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled, depth_draw_never;

#include "efekt_ortak.gdshaderinc"

uniform float boy = 5.0;
uniform vec3 koyu = vec3(0.12, 0.62, 0.20);   // zindan kapısında mavi (ZindanKapiView.cs)
uniform vec3 acik = vec3(0.85, 1.5, 0.75);

void fragment() {
	float y = UV.y / boy;
	float dalga = ef_gurultu(vec3(UV.x * 0.8, UV.y * 0.35 - TIME * 0.5, TIME * 0.15));
	float tel = ef_gurultu(vec3(UV.x * 5.0 + dalga * 1.6, UV.y * 0.4 - TIME * 0.9, 3.0));
	tel = smoothstep(0.52, 0.86, tel);
	float dip = exp(-max(y, 0.0) * 5.0);
	float sol = pow(clamp(1.0 - y, 0.0, 1.0), 1.4);
	float nabiz = 0.85 + 0.15 * sin(TIME * 2.5);
	ALBEDO = mix(koyu, acik, tel * 0.8);
	ALPHA = clamp((tel * 0.55 * (0.4 + dalga) + dalga * 0.16) * sol + dip * 0.35 * (0.5 + dalga), 0.0, 0.85) * nabiz;
}
