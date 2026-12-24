// Uçan merminin, okun ve atılan karakterin arkasındaki şerit (ElementFx.IzSeridi). NORMAL = şeridin yönü, UV.x = eni, UV.y
// baştan (0) kuyruğa (1), UV2.x = yarı en (m), UV2.y = parlaklık. ates 1: köz renkleri; 0: tek renk.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform vec3 renk = vec3(1.0);
uniform float ates = 0.0;
uniform float lif = 1.0;                           // kenarın yırtıklığı
uniform float guc = 1.0;

varying float isik;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 en = cross(mat3(MODEL_MATRIX) * NORMAL, CAMERA_POSITION_WORLD - w);
	VERTEX += normalize(en + vec3(0.0001)) * (UV.x * 2.0 - 1.0) * UV2.x;
	isik = UV2.y;
}

void fragment() {
	float x = abs(UV.x * 2.0 - 1.0);
	float n = ef_bulut(vec3(UV.x * 3.0, UV.y * 6.0 + TIME * 7.0, TIME * 1.5));
	float dolu = 1.0 - x - UV.y * 0.35 - (n - 0.35) * lif * (0.35 + UV.y);
	float a = smoothstep(0.0, 0.35, dolu) * (1.0 - UV.y);
	float oz = smoothstep(0.35, 0.8, dolu) * (1.0 - UV.y);
	vec3 duz = mix(renk, vec3(1.0) + renk * 0.6, oz);
	ALBEDO = mix(duz, ef_ates(clamp(dolu * 1.25 + 0.1, 0.0, 1.0)), ates);
	ALPHA = clamp(a * isik * guc, 0.0, 1.0);
}
