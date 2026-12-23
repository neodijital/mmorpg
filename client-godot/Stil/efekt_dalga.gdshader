// Yerde açılan toz dalgası (ElementFx.Sok, YerSarsintisi): düzgün halka yerine kenarı yırtık, dışa savrulan toz.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform vec3 renk = vec3(0.82, 0.74, 0.55);
uniform float ilerleme = 0.0;
uniform float tohum = 0.0;

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	vec2 yon = p / max(r, 0.001);
	float n = ef_bulut(vec3(p * 5.0 - yon * ilerleme * 1.5, ilerleme * 1.5 + tohum));
	float ince = ef_bulut(vec3(p * 12.0 - yon * ilerleme * 4.0, tohum));
	float on = mix(0.15, 0.95, sqrt(ilerleme)) - (n - 0.35) * 0.3;
	float d = on - r;                              // öncü kenarın gerisinde kalan uzaklık
	float toz = smoothstep(0.0, 0.1, d) * smoothstep(0.45, 0.06, d);
	toz *= smoothstep(0.3, 0.75, n * 0.55 + ince * 0.55);
	ALBEDO = renk * mix(0.75, 1.1, ince);
	ALPHA = toz * 0.7 * (1.0 - ilerleme * ilerleme) * smoothstep(1.0, 0.9, r);
}
