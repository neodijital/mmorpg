// Fener iplerindeki kumaş fenerler ve flamalar (Scripts/World/SehirSusleri.cs). Renk MultiMesh örneğinden (COLOR × INSTANCE
// rengi; COLOR köşede 1: kumaş, 0: demir başlık). Asılı oldukları noktadan (y = 0) hafifçe sallanırlar.
shader_type spatial;
render_mode cull_disabled;

#include "res://Stil/toon_ortak.gdshaderinc"

uniform float isik = 0.0;   // içeriden ışık: glow eşiğinin (1,0) altında kalmalı

varying float kumas;
varying vec3 renk;

void vertex() {
	kumas = UV2.x;
	renk = mix(vec3(0.05, 0.04, 0.035), COLOR.rgb, kumas);
	vec3 yer = MODEL_MATRIX[3].xyz;
	float f = yer.x * 0.9 + yer.z * 0.7;
	float g = sin(TIME * 1.3 + f) * 0.10 + sin(TIME * 2.3 + f * 1.7) * 0.05;
	VERTEX.xz += vec2(g, g * 0.5) * -VERTEX.y;
}

void fragment() {
	// Kumaş çıtaları (UV.x çevre) ve ortaya doğru artan sıcak ışık (UV.y boy).
	float cita = smoothstep(0.0, 0.14, abs(fract(UV.x * 8.0) - 0.5));
	float orta = sin(UV.y * PI);
	vec3 c = renk * mix(1.0, mix(0.62, 1.0, cita), step(0.001, isik) * kumas);
	ALBEDO = stil_renk(c);
	EMISSION = c * vec3(1.0, 0.82, 0.6) * isik * kumas * (0.35 + 0.65 * orta);
	ROUGHNESS = 0.85;
	SPECULAR = 0.0;
}
