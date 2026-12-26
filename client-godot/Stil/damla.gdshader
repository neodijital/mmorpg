// Yere çarpan yağmur damlası: açılıp kaybolan ince halka (Scripts/World/HavaDurumu.cs → Sicramalar).
// Örnek verisi: x halkanın yaşı (0..1), y yağışın gücü.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://Stil/hava.gdshaderinc"

varying vec2 veri;

void vertex() {
	veri = INSTANCE_CUSTOM.xy;
	VERTEX *= 0.25 + 0.75 * veri.x;
}

void fragment() {
	float u = length(UV - 0.5) * 2.0;
	float halka = smoothstep(0.62, 0.82, u) * (1.0 - smoothstep(0.84, 1.0, u));
	float damla = (1.0 - smoothstep(0.0, 0.25, u)) * (1.0 - smoothstep(0.0, 0.3, veri.x));
	ALBEDO = vec3(0.80, 0.87, 0.94) * mix(1.0, 0.42, stil_hava.x);
	ALPHA = (halka * (1.0 - veri.x) * 0.5 + damla * 0.8) * veri.y;
}
