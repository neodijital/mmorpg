// Zindanın duvarı ve zemini (ZindanSahnesi.cs). Mangal ve meşalelerin ışığı köşe rengine işlenir (gerçek ışık kaynağı
// yok, telefonda ek yük getirmez); üstüne yukarıdan gelen soğuk ışık ve karakterlerin gölgesi biner.
shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"

uniform sampler2D doku : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D doku_n : hint_normal, filter_linear_mipmap, repeat_enable;
uniform vec3 ton : source_color = vec3(1.0);
uniform float isik_guc = 3.0;     // köşe rengi 0..1: işlenen ışığın üst sınırı
uniform float kabarti = 1.0;
uniform float canlilik = 1.0;     // dokunun renk doygunluğu
uniform float gun = 0.4;          // yukarıdan gelen soğuk ışığın payı (karakterler tam alır, taş az)

varying vec3 dunya;

void vertex() {
	dunya = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 a = texture(doku, UV).rgb;
	a = mix(vec3(luma(a)), a, canlilik) * ton;
	// Büyük ölçekte hafif açık koyu: doku tekrarı göze çarpmasın.
	a *= 0.84 + 0.32 * vnoise(dunya.xz * 0.17 + dunya.y * 0.13);
	float k = zemin_normal_yakin(dunya, CAMERA_POSITION_WORLD) * kabarti;
	float derz = 1.0;
	if (k > 0.0) {
		vec4 n = texture(doku_n, UV);
		NORMAL_MAP = n.rgb;
		NORMAL_MAP_DEPTH = k;
		vec3 u = nrm_unpack(n);
		derz = 1.0 + (u.x * 0.35 + u.y * 0.55) * k;   // işlenmiş ışıkta da taşın derzi okunsun
	}
	float titre = 1.0 + 0.05 * sin(TIME * 7.3 + dunya.x * 0.6) * sin(TIME * 4.1 + dunya.z * 0.5);
	ALBEDO = a * gun;
	ROUGHNESS = 0.95;
	EMISSION = a * COLOR.rgb * isik_guc * titre * derz;
}
