// Yıldırım kolu (ElementFx.Simsek): kameraya dönen ince şerit. NORMAL = kolun yönü, UV.x = şeridin eni, UV2.x = yarı
// en (m), UV2.y = parlaklık. Ortada beyaz çekirdek, çevresinde yumuşak mor hale.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec4 renk : source_color = vec4(0.706, 0.549, 1.0, 1.0);
uniform float guc = 1.0;

varying float isik;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 yon = mat3(MODEL_MATRIX) * NORMAL;
	vec3 en = cross(yon, CAMERA_POSITION_WORLD - w);
	VERTEX += normalize(en + vec3(0.0001)) * (UV.x * 2.0 - 1.0) * UV2.x;
	isik = UV2.y;
}

void fragment() {
	float x = abs(UV.x * 2.0 - 1.0);
	float oz = smoothstep(0.16, 0.05, x);
	float hale = exp(-x * x * 9.0) * (1.0 - smoothstep(0.7, 1.0, x));
	ALBEDO = mix(renk.rgb * vec3(0.75, 0.6, 1.25), vec3(2.6, 2.5, 3.0), oz);
	ALPHA = clamp(max(oz, hale * 0.62) * isik * guc, 0.0, 1.0);
}
