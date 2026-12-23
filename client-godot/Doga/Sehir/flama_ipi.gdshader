// İpe asılı kumaş flamalar (Scripts/World/SehirSusleri.cs). Renk MultiMesh örneğinden; asıldıkları noktadan (y = 0) hafifçe sallanır.
shader_type spatial;
render_mode cull_disabled;

#include "res://Stil/toon_ortak.gdshaderinc"

void vertex() {
	vec3 yer = MODEL_MATRIX[3].xyz;
	float f = yer.x * 0.9 + yer.z * 0.7;
	float g = sin(TIME * 1.3 + f) * 0.10 + sin(TIME * 2.3 + f * 1.7) * 0.05;
	VERTEX.xz += vec2(g * 0.5, g) * -VERTEX.y;
}

void fragment() {
	vec3 c = COLOR.rgb;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	c = pow(c, vec3(1.0 / 2.2));   // örnek rengi doğrusal; OpenGL'de ALBEDO sRGB sayılır
#endif
	ALBEDO = stil_renk(c);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
