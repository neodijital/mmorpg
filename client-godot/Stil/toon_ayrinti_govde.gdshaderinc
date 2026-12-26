// toon_ayrinti.gdshader (iki yüzlü) ve toon_ayrinti_tek.gdshader'ın (tek yüzlü) ortak gövdesi.
#define TOON_RIM
#define TOON_AYRINTI
#define TOON_KAR
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D orm_tex : filter_linear_mipmap, repeat_enable, hint_default_white;   // R: temas gölgesi (AO; yoksa 1), G: pürüzlülük, B: metal (glTF)
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float vertex_renk = 0.0;      // 1: köşe/örnek rengi (MultiMesh kayalarının ton farkı) albedoya çarpılır
uniform float normal_guc = 1.0;
uniform float gok_guc = 1.0;           // metal olmayan yerin göğü yansıtması (yaratık ve çevrede 0: gölgede renk soluyordu)
uniform float metal_guc = 0.85;       // tam metal (1.0) yalnız yansıma gösterir; biraz kendi rengi kalsın
uniform float ao_guc = 0.75;         // plaka altı ve oyukların koyuluğu (haritasında AO olmayan modeli etkilemez)
uniform vec3 emission_color : source_color = vec3(0.0);
uniform vec3 gece_isik = vec3(0.0);    // geceleri bu renkte ışıldar (orman mantarları; Nature.cs)
uniform float mucevher_guc = 0.0;      // mor taşların kendi ışığı (Warie kostümü; Stil.MucevherIsigi), 0: yok
uniform vec3 ton : source_color = vec3(1.0);   // ek renk tonu (PvP'de ırk rengi)
uniform float ton_guc = 0.0;

void vertex() {
	kar_payi = canli > 0.5 ? 0.0 : kar_miktari((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz).y);
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
}

void fragment() {
	vec3 c = canli_doku(albedo_tex, UV) * albedo_color.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk);
	c = stil_renk(c);
	if (ton_guc > 0.0) {
		float L = stil_luma(c);
		c = mix(c, ton * L / max(stil_luma(ton), 0.05), ton_guc);
	}
	duz_normal = NORMAL;
	ALBEDO = canli_renk(c);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	vec3 orm = texture(orm_tex, UV).rgb;
	ALBEDO *= mix(1.0, orm.r, ao_guc);
	if (canli_ayrinti()) {
		NORMAL_MAP = texture(normal_tex, UV).rgb;
		NORMAL_MAP_DEPTH = normal_guc;
		METALLIC = orm.b * metal_guc;
		ROUGHNESS = clamp(orm.g, 0.25, 1.0);
		SPECULAR = gok_guc * 0.25 * (1.0 - smoothstep(0.55, 0.8, ROUGHNESS));   // mat kumaş göğü yansıtmasın: koyu ve doygun renk solar
	} else {
		ALBEDO *= 1.0 - 0.3 * orm.b * metal_guc;   // yansıma yokken gümüş bembeyaz görünmesin
	}
	ALBEDO = kar_ort(ALBEDO);
	METALLIC *= 1.0 - kar_payi;
	EMISSION = emission_color;
	if (gece_isik.g > 0.0) EMISSION += stil_luma(c) * gece_isik * (stil_hava.x * (0.8 + 0.2 * sin(TIME * 0.9 + UV.x * 40.0)));
	if (mucevher_guc > 0.0) {
		vec3 t = texture(albedo_tex, UV).rgb;
		float mor = smoothstep(0.06, 0.2, (min(t.r, t.b) - t.g) / max(t.b, 0.01)) * smoothstep(0.08, 0.25, t.b);
		EMISSION += t * vec3(1.2, 0.5, 1.5) * mor * mucevher_guc * (0.75 + 0.25 * sin(TIME * 2.2));   // yavaş nabız
	}
}
