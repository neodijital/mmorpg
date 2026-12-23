// Pazar meydanının taş döşemesi (Bazaar.cs): eski StandardMaterial3D'nin aynısı (renk dokusu × ton, pürüzlülük 0,95),
// üstüne normal + pürüzlülük paketi (Doga/Zemin/<ad>_nor.jpg: rg normal, b pürüzlülük). Paket yalnız Orta ve Yüksek
// kademede ve kameraya 45 m'den yakın zeminde okunur (Doga/arazi_ortak.gdshaderinc → zemin_normal); Düşük'te 1 okuma.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Doga/arazi_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D nor_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 tint : source_color = vec4(1.0);
uniform vec2 uv_scale = vec2(1.0);
uniform float rough_base = 0.95;
uniform float normal_strength = 0.9;

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	UV *= uv_scale;
}

void fragment() {
	ALBEDO = texture(albedo_tex, UV).rgb * tint.rgb;
	ROUGHNESS = rough_base;
	float kN = zemin_normal_yakin(wpos, CAMERA_POSITION_WORLD);
	if (kN > 0.0) {
		vec4 t = texture(nor_tex, UV);
		NORMAL_MAP = vec3(t.rg, 1.0);
		NORMAL_MAP_DEPTH = normal_strength * kN;
		ROUGHNESS = mix(rough_base, max(t.b, 0.8), kN);
	}
	SPECULAR = 0.08;   // alçak güneşe karşı meydan bembeyaz yanıyordu
}
