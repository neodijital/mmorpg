// Mana Kalkanı (ElementFx.Buyu.cs): karakteri saran büyü kabuğu. Yüzü boş, kenarı ışıklı; üstünde akan enerji telleri
// ve vurulunca (acilis) alttan yukarı kurulan parlak bir çizgi.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, shadows_disabled, depth_draw_never;

#include "efekt_ortak.gdshaderinc"

uniform vec4 renk : source_color = vec4(0.4, 0.65, 1.0, 1.0);
uniform float guc = 1.0;
uniform float acilis = 1.0;   // 0 → 1: kabuk aşağıdan yukarı kurulur

varying vec3 yer;

void vertex() {
	yer = normalize(VERTEX);
}

void fragment() {
	float yuz = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float kenar = pow(1.0 - yuz, 3.0);
	float n = ef_gurultu(yer * 3.0 + vec3(0.0, -TIME * 0.7, TIME * 0.3));
	float tel = 1.0 - smoothstep(0.0, 0.06, abs(n - 0.5));
	float y = yer.y * 0.5 + 0.5;
	float kur = smoothstep(acilis * 1.2, acilis * 1.2 - 0.1, y);
	float cizgi = smoothstep(0.08, 0.0, abs(y - acilis * 1.15)) * step(acilis, 0.999);
	float a = (kenar * 0.75 + tel * (0.22 + 0.4 * kenar) + 0.05) * kur + cizgi;
	ALBEDO = mix(renk.rgb, vec3(1.15, 1.3, 1.6), clamp(kenar * 0.5 + tel * 0.4 + cizgi, 0.0, 1.0));
	ALPHA = clamp(a, 0.0, 0.95) * guc * (1.0 - smoothstep(0.93, 1.0, 1.0 - yuz));
}
