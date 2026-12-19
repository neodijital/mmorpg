// Modellerin ortak malzemesi (Scripts/World/Stil.cs → Stil.Uygula): canavar, karakter, NPC, bina, binek, doğa.
// Yüklenirken modelin StandardMaterial3D'si bununla değiştirilir; dokusu (Meshy), düz rengi (Quaternius) veya
// palet dokusu (Kenney) aynen taşınır, ışık ve renk tonu Stil/toon_ortak.gdshaderinc'ten gelir.
// Telefon için: 1 doku okuması; palet çekme 6 adımlık döngü (düşük grafikte kapalı).
shader_type spatial;
render_mode cull_back;

#define TOON_RIM
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float vertex_renk = 0.0;      // 1: köşe/örnek rengi (MultiMesh ağaçlarının ton farkı) albedoya çarpılır
uniform float palet_guc = 0.3;        // dokunun rengi bölge paletine ne kadar çekilsin
uniform vec3 emission_color : source_color = vec3(0.0);
uniform vec3 ton : source_color = vec3(1.0);   // ek renk tonu (PvP'de ırk rengi, aynı modelin açık/koyu türleri)
uniform float ton_guc = 0.0;          // 0: ton yok; 1: tam ton (parlaklık korunur)

void fragment() {
	vec4 t = texture(albedo_tex, UV) * albedo_color;
	vec3 c = t.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk);
	c = stil_renk(c, palet_guc);
	if (ton_guc > 0.0) {
		float L = stil_luma(c);
		c = mix(c, ton * L / max(stil_luma(ton), 0.05), ton_guc);
	}
	ALBEDO = c;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	EMISSION = emission_color;
}
