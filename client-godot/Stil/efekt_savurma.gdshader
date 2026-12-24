// Yatay savuruş yayı (ElementFx.Savurma): yere paralel karede savaşçının çevresini dolanan çelik iz. ilerleme 0 → 1:
// yayın başı bir tur döner, arkası lif lif söner.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform vec3 renk = vec3(0.9, 0.93, 1.0);
uniform float ilerleme = 0.0;
uniform float bas = 0.0;                           // başlangıç açısı (tur)
uniform float tohum = 0.0;

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float a = fract(atan(p.y, p.x) / 6.28318 - bas);
	float geri = min(ilerleme * 1.7, 1.02) - a;    // yayın başının gerisinde kalan pay
	float iz = step(0.0, geri) * smoothstep(0.75, 0.0, geri);
	float en = 0.5 * smoothstep(0.0, 0.05, geri) * (1.0 - 0.6 * clamp(geri / 0.75, 0.0, 1.0));
	float d = (0.97 - r) / max(en, 0.001);         // 0 dış kenar, 1 iç kenar
	float lif = ef_gurultu(vec3(d * 6.0, a * 14.0, tohum));
	float govde = smoothstep(0.0, 0.08, d) * smoothstep(1.0, 0.15, d + (lif - 0.5) * 0.6);
	float son = smoothstep(0.55, 1.0, ilerleme);
	float cekirdek = smoothstep(0.3, 0.05, d) * iz;
	ALBEDO = mix(renk, renk * 0.4 + vec3(1.6), cekirdek);
	ALPHA = govde * iz * mix(0.7, 1.0, cekirdek) * (1.0 - son) * smoothstep(son, son + 0.25, lif + 0.25);
}
