// Pazar meydanının taş döşemesi (Bazaar.cs): eski StandardMaterial3D'nin aynısı (renk dokusu × ton, pürüzlülük 0,95),
// üstüne normal + pürüzlülük paketi (Doga/Zemin/<ad>_nor.jpg: rg normal, b pürüzlülük). Paket yalnız Orta ve Yüksek
// kademede ve kameraya 45 m'den yakın zeminde okunur (Doga/arazi_ortak.gdshaderinc → zemin_normal); Düşük'te 1 okuma.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Doga/arazi_ortak.gdshaderinc"
#include "res://Stil/bulut.gdshaderinc"
#include "res://Stil/toon_ortak.gdshaderinc"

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
	vec3 col = texture(albedo_tex, UV).rgb * tint.rgb;
	// Tek düze durmasın: gelip geçilen yer aşınmış (sıcak, açık), kuytular nemli (soğuk, koyu), nemlinin derzlerinde yosun.
	// Hesaplanan gürültü (doku okuması yok).
	float g1 = vnoise(wpos.xz * 0.075), g2 = vnoise(wpos.xz * 0.31 + 17.0);
	float leke = smoothstep(0.28, 0.68, g1 * 0.68 + g2 * 0.32);
	float ara = 1.0 - smoothstep(0.03, 0.13, dot(col, vec3(0.333)));
	col *= mix(vec3(0.76, 0.79, 0.82), vec3(1.14, 1.08, 1.00), leke);
	col = mix(col, vec3(0.07, 0.10, 0.035), ara * (1.0 - leke) * 0.4);
	ALBEDO = col * mix(1.0, bulut_golgesi(wpos.xz, TIME), 0.7);   // düzlem dört köşeli: burada piksel başına
	ROUGHNESS = rough_base;
	NORMAL_MAP_DEPTH = 0.0;
	float kN = zemin_normal_yakin(wpos, CAMERA_POSITION_WORLD);
	if (kN > 0.0) {
		vec4 t = texture(nor_tex, UV);
		NORMAL_MAP = vec3(t.rg, 1.0);
		NORMAL_MAP_DEPTH = normal_strength * kN;
		ROUGHNESS = mix(rough_base, max(t.b, 0.8), kN);
	}
	SPECULAR = 0.08;   // alçak güneşe karşı meydan bembeyaz yanıyordu
	float birikinti = islat(ALBEDO, ROUGHNESS, SPECULAR, g1 * 0.65 + g2 * 0.35 + 0.06, 1.0);
	if (stil_kar > 0.0) {   // kar deseni çevredeki kaldırımla (Kale/meshy_detay.gdshader) aynı: döşemenin kenarı belli olmasın
		float desen = vnoise(wpos.xz * 0.23) * 0.55 + vnoise(wpos.xz * 1.3) * 0.45;
		birikinti = max(birikinti, 0.8 * kar_yer(ALBEDO, ROUGHNESS, SPECULAR, desen, 0.55, 1.0));
	}
	NORMAL_MAP_DEPTH *= 1.0 - birikinti * 0.92;
}
