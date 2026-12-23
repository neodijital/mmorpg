// Kale Savaşı'nda başka klanın giremediği yerin sınırı (KaleSahnesi.cs): iç avlunun ağzında ve kampların çevresinde
// yerden yükselen, yukarı doğru sönen ince ışık perdesi; yer tutanın renginde. yaklasinca belirginleşir.
// Mesh: UV.y 0 dip, 1 tepe; UV.x metre.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"

uniform vec3 renk : source_color = vec3(1.0);
uniform float guc = 1.0;
uniform float yakin = 0.0;   // > 0: yalnız kameraya bu uzaklıktan (m) sonra görünür

varying vec3 dw;

void vertex() { dw = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	float y = UV.y;
	float n = vnoise(vec2(UV.x * 0.8, y * 2.2 - TIME * 0.5)) * 0.6 + vnoise(vec2(UV.x * 2.6 + 9.0, y * 5.0 - TIME * 0.9)) * 0.4;
	float tel = smoothstep(0.10, 0.0, abs(n - 0.5)) * 0.5;
	float a = (0.16 + tel) * pow(1.0 - y, 1.6) + smoothstep(0.06, 0.0, y) * 0.55;
	if (yakin > 0.0) a *= 1.0 - smoothstep(yakin * 0.6, yakin, distance(dw, CAMERA_POSITION_WORLD));
	ALBEDO = renk * 0.9;
	ALPHA = clamp(a * guc, 0.0, 0.8);
}
