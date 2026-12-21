// Kamp ateşi alevi (JungleDekor.cs): kameraya dönen (yalnız Y ekseninde) tek kart, dokusuz; biçimi hesapla üretilir.
// CPU parçacığı yok: bütün ateşler tek MultiMesh. Işık vermez, gölge düşürmez, derinliğe yazmaz.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"

varying float faz;

void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	faz = fract(o.x * 0.37 + o.z * 0.71) * 20.0;
	float sx = length(MODEL_MATRIX[0].xyz), sy = length(MODEL_MATRIX[1].xyz);
	vec3 sag = normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz));
	vec3 w = o + sag * VERTEX.x * sx + vec3(0.0, VERTEX.y * sy, 0.0);
	MODELVIEW_MATRIX = VIEW_MATRIX;
	VERTEX = w;
}

void fragment() {
	float y = 1.0 - UV.y;                 // 0 dip, 1 uç
	float t = TIME * 1.7 + faz;
	float n = vnoise(vec2(UV.x * 4.0 + faz, y * 3.0 - t * 1.6)) * 0.65 + vnoise(vec2(UV.x * 9.0, y * 7.0 - t * 2.9)) * 0.35;
	float x = abs(UV.x - 0.5 + (n - 0.5) * 0.35 * y) * 2.0;
	float g = mix(0.72, 0.05, pow(y, 0.8));   // yukarı doğru daralır
	float a = (1.0 - smoothstep(g * 0.35, g, x)) * smoothstep(0.0, 0.08, y) * (1.0 - smoothstep(0.55, 1.0, y + (n - 0.5) * 0.5));
	vec3 c = mix(vec3(0.9, 0.16, 0.02), vec3(1.0, 0.62, 0.16), clamp(a * 1.3 - y * 0.35, 0.0, 1.0));
	ALBEDO = c * a * 1.5;
}
