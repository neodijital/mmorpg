// Yükseltme ışıltısı, dış hale (Scripts/Entities/CharacterWeapon.cs → AuraHalo): silahın ekseni boyunca kameraya dönük
// tek bir şerit (silindirik billboard). Genişliği silahın kendi kalınlık profilini izler (prof: sapdan uca 12 ölçü),
// üstüne grow_abs kadar taşar; ışık silahın üstünde en güçlü, dışa doğru yumuşakça söner. Toplamalı, doku okuması yok.
// Model uzayında çalışır (silahın kendi uzayı): axis_origin/axis_dir eksen, t_min/t_max silahın eksendeki uzunluğu.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform vec3 aura_color : source_color = vec3(1.0, 0.4, 0.8);
uniform float power = 0.6;
uniform vec3 axis_origin = vec3(0.0);
uniform vec3 axis_dir = vec3(0.0, 1.0, 0.0);
uniform float t_min = 0.0;
uniform float t_max = 1.0;
uniform float grow_abs = 0.06;
uniform float prof[12];

varying float vx;
varying float vcore;
varying float vend;

float profile(float tn) {
	float f = clamp(tn, 0.0, 1.0) * 11.0;
	int i = int(floor(f));
	int j = min(i + 1, 11);
	return mix(prof[i], prof[j], fract(f));
}

void vertex() {
	// Şerit örgüsü: VERTEX.x -1/+1 (yan), VERTEX.y 0..1 (sapdan uca).
	float t = mix(t_min - grow_abs, t_max + grow_abs, VERTEX.y);
	float core = profile((t - t_min) / max(t_max - t_min, 1e-4));
	vec3 cam = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
	vec3 c = axis_origin + axis_dir * t;
	vec3 side = cross(axis_dir, cam - c);
	side = length(side) > 1e-5 ? normalize(side) : vec3(1.0, 0.0, 0.0);
	float w = core + grow_abs;
	vx = VERTEX.x * w;
	vcore = core;
	vend = max(t_min - t, t - t_max);
	VERTEX = c + side * vx;
}

void fragment() {
	float dist = length(vec2(max(abs(vx) - vcore * 0.4, 0.0), max(vend, 0.0)));
	float fall = 1.0 - smoothstep(0.0, vcore * 0.6 + grow_abs, dist);
	float breathe = 0.8 + 0.2 * sin(TIME * 2.2 + 1.3);
	ALBEDO = aura_color * fall * fall * power * 1.15 * breathe;
}
