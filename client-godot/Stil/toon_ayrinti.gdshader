// Stil/toon.gdshader'ın ayrıntılı sürümü: normal (kabartma) ve metal/pürüzlülük haritası olan karakter ve zırh modelleri.
// Stil.Cevir, malzemenin normal dokusu varsa bunu seçer (haritaları .glb'ye tools/meshy/doku_ayrinti.py koyar).
//   - Normal haritası: kıvrım, dikiş, perçin ve plaka kenarları ışıkta kabarır (üçgen sayısı artmaz).
//   - Metal haritası: metal yerler güneşte parlar, gökyüzünü yansıtır (Godot'nun gökyüzü yansıması; ek çizim yok);
//     kumaş, deri ve ten mat kalır.
// Orta ve Yüksek grafikte 3 doku okuması; Düşük'te (stil_kalite = 0) 2: kabartma ve yansıma yok, metal yalnız koyulaşır.
// Tripo modelleri iki yüzlü çizilir (toon_iki_yuz.gdshader ile aynı): açık etek ve yaka içleri görünsün.
shader_type spatial;
render_mode cull_disabled;

#define TOON_RIM
#define TOON_AYRINTI
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_tex : filter_linear_mipmap, repeat_enable, hint_default_white;   // R: temas gölgesi (AO; yoksa 1), G: pürüzlülük, B: metal (glTF)
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float palet_guc = 0.15;
uniform float normal_guc = 1.0;
uniform float metal_guc = 0.85;       // tam metal (1.0) yalnız yansıma gösterir; biraz kendi rengi kalsın
uniform float ao_guc = 0.75;         // plaka altı ve oyukların koyuluğu (haritasında AO olmayan modeli etkilemez)
uniform vec3 emission_color : source_color = vec3(0.0);
uniform vec3 ton : source_color = vec3(1.0);   // ek renk tonu (PvP'de ırk rengi)
uniform float ton_guc = 0.0;

void fragment() {
	vec3 c = (texture(albedo_tex, UV) * albedo_color).rgb;
	c = stil_renk(c, palet_guc);
	if (ton_guc > 0.0) {
		float L = stil_luma(c);
		c = mix(c, ton * L / max(stil_luma(ton), 0.05), ton_guc);
	}
	duz_normal = NORMAL;
	ALBEDO = c;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	vec3 orm = texture(orm_tex, UV).rgb;
	ALBEDO *= mix(1.0, orm.r, ao_guc);
	if (stil_kalite > 0.5) {
		NORMAL_MAP = texture(normal_tex, UV).rgb;
		NORMAL_MAP_DEPTH = normal_guc;
		METALLIC = orm.b * metal_guc;
		ROUGHNESS = clamp(orm.g, 0.25, 1.0);
		SPECULAR = 0.25 * (1.0 - smoothstep(0.55, 0.8, ROUGHNESS));   // mat kumaş göğü yansıtmasın: koyu ve doygun renk solar
	} else {
		ALBEDO *= 1.0 - 0.3 * orm.b * metal_guc;   // yansıma yokken gümüş bembeyaz görünmesin
	}
	EMISSION = emission_color;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	if (!FRONT_FACING) NORMAL = -NORMAL;
#endif
}
