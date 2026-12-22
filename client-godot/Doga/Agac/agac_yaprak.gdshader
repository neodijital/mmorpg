// Şehir ağaçlarının ve çalılarının yaprak kartları (Scripts/World/SehirAgaclari.cs, modeller tools/meshy/agac_uret.py).
// Normal köşeden gelir ve arka yüzde ÇEVRİLMEZ: taçtan dışarı bakar, ağaç tek yumuşak hacim gibi aydınlanır.
// Köşe rengi: taçın içi ve altı koyu.
shader_type spatial;
render_mode cull_disabled;

#define TOON_YAPRAK
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform float boy = 8.0;            // modelin boyu (m): rüzgâr birim boya göre
uniform vec3 ton : source_color = vec3(1.0);

varying vec3 yon;

void vertex() {
	yon = (MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	VERTEX = ruzgar_salla(VERTEX / boy, MODEL_MATRIX[3].xyz) * boy;
}

void fragment() {
	vec4 t = texture(albedo_tex, UV);
	ALBEDO = stil_renk(t.rgb * COLOR.rgb * ton);
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = 0.45;
	NORMAL = normalize(yon);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;   // şart: bkz. Stil/toon_kart.gdshader
}
