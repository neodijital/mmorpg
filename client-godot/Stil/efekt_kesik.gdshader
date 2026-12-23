// Hilal kesik (ElementFx.Hilal): kameraya dönen karede uçları sivri, içi keskin dışı dağılan yay. ilerleme 0 → 1:
// yay bir uçtan ötekine açılır, arkası lif lif söner.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform vec3 renk = vec3(1.0, 0.2, 0.15);
uniform float aci = 0.0;
uniform float ilerleme = 0.0;
uniform float tohum = 0.0;

void vertex() {
	float b = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * b, INV_VIEW_MATRIX[1] * b, INV_VIEW_MATRIX[2] * b, MODEL_MATRIX[3]);
	MODELVIEW_MATRIX[3].z += 0.45;                 // gövdenin içinde kalmasın
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	p = mat2(vec2(cos(aci), sin(aci)), vec2(-sin(aci), cos(aci))) * p;
	p.y += 0.62;                                   // çemberin ortası karenin altında: yayın yalnız üstü görünür
	float r = length(p), a = atan(p.x, p.y);       // a: -1.05 .. 1.05
	float yol = a / 1.05 * 0.5 + 0.5;
	float en = 0.24 * sqrt(max(1.0 - pow(abs(yol * 2.0 - 1.0), 2.0), 0.0));
	float d = (0.95 - r) / max(en, 0.001);         // 0 dış kenar, 1 iç kenar
	float lif = ef_gurultu(vec3(d * 7.0, yol * 2.2, tohum));
	float govde = smoothstep(0.0, 0.1, d) * smoothstep(1.0, 0.25, d + (lif - 0.5) * 0.5);
	float bas = clamp(ilerleme * 2.4, 0.0, 1.0);
	float acik = smoothstep(bas + 0.02, bas - 0.08, yol);
	float son = clamp((ilerleme - 0.3) / 0.7, 0.0, 1.0);
	float sonme = smoothstep(son * 1.5 - 0.5, son * 1.5, yol * 0.6 + lif * 0.4);
	float cekirdek = smoothstep(0.42, 0.1, d);
	ALBEDO = mix(renk, renk * 0.4 + vec3(1.7), cekirdek * (1.0 - son));
	ALPHA = govde * acik * sonme * step(0.0, yol) * step(yol, 1.0) * mix(0.6, 1.0, cekirdek);
}
