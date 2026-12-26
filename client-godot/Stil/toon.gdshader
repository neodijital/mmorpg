// Modellerin ortak malzemesi (Scripts/World/Stil.cs → Stil.Uygula): canavar, karakter, NPC, bina, binek, doğa.
// Yüklenirken modelin StandardMaterial3D'si bununla değiştirilir; dokusu (Meshy), düz rengi (Quaternius) veya
// palet dokusu (Kenney) aynen taşınır, ışık ve renk tonu Stil/toon_ortak.gdshaderinc'ten gelir.
// Telefon için: 1 doku okuması.
shader_type spatial;
render_mode cull_back;

#define TOON_RIM
#define TOON_BULUT
#define TOON_KAR
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float vertex_renk = 0.0;      // 1: köşe/örnek rengi (MultiMesh ağaçlarının ton farkı) albedoya çarpılır
uniform vec3 emission_color : source_color = vec3(0.0);
uniform vec3 gece_isik = vec3(0.0);    // geceleri bu renkte ışıldar (orman mantarları; Nature.cs)
uniform vec3 ton : source_color = vec3(1.0);   // ek renk tonu (PvP'de ırk rengi, aynı modelin açık/koyu türleri)
uniform float ton_guc = 0.0;          // 0: ton yok; 1: tam ton (parlaklık korunur)

void vertex() {
	gunes_payi = mix(bulut_golgesi((MODEL_MATRIX * vec4(VERTEX, 1.0)).xz, TIME), 1.0, canli);   // karakter ve yaratık kararmaz
	kar_payi = canli > 0.5 ? 0.0 : kar_miktari((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz).y);
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
}

void fragment() {
	vec4 t = vec4(canli_doku(albedo_tex, UV), 1.0) * albedo_color;
	vec3 c = t.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk);
	c = stil_renk(c);
	if (ton_guc > 0.0) {
		float L = stil_luma(c);
		c = mix(c, ton * L / max(stil_luma(ton), 0.05), ton_guc);
	}
	ALBEDO = kar_ort(canli_renk(c));
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	EMISSION = emission_color;
	if (gece_isik.g > 0.0) EMISSION += stil_luma(c) * gece_isik * (stil_hava.x * (0.8 + 0.2 * sin(TIME * 0.9 + UV.x * 40.0)));
}
