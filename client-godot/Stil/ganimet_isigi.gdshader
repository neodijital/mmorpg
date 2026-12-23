// Kendi ganimet sandığının üstündeki ince ışık huzmesi (ChestView.cs): kameraya dönen tek dörtgen, kenarları ve tepesi
// yumuşak, içinde yavaşça yükselen birkaç kıvılcım. Toplamalı karışım: arkasındaki karakteri örtmez.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;

uniform vec4 renk : source_color = vec4(1.0, 0.8, 0.4, 1.0);
uniform float guc = 0.55;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
		vec4(0.0, 1.0, 0.0, 0.0),
		vec4(normalize(cross(INV_VIEW_MATRIX[0].xyz, vec3(0.0, 1.0, 0.0))), 0.0),
		MODEL_MATRIX[3]);
}

void fragment() {
	float x = abs(UV.x - 0.5) * 2.0, y = 1.0 - UV.y;
	float govde = exp(-x * x * 9.0) * pow(1.0 - y, 1.6) * smoothstep(0.0, 0.05, y);
	float oz = exp(-x * x * 90.0) * pow(1.0 - y, 2.2) * 0.7;
	// Kıvılcımlar: sütun başına bir tane, kendi hızında yükselir.
	float s = floor(UV.x * 7.0);
	float r = fract(sin(s * 12.9898) * 43758.5453);
	vec2 k = vec2((fract(UV.x * 7.0) - 0.5) * 0.12, y - fract(TIME * (0.12 + 0.13 * r) + r));
	float kiv = smoothstep(0.018, 0.0, length(k)) * (1.0 - y) * step(x, 0.85);
	float a = (govde * (0.85 + 0.15 * sin(TIME * 2.0)) + oz + kiv * 1.6) * guc;
	ALBEDO = renk.rgb * a;
}
