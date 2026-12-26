// Şehir ağaçlarının ve çalılarının yaprak kartları (Scripts/World/SehirAgaclari.cs, modeller tools/meshy/agac_uret.py).
// Normal köşeden gelir ve arka yüzde ÇEVRİLMEZ: taçtan dışarı bakar, ağaç tek yumuşak hacim gibi aydınlanır.
// Köşe rengi: taçın içi ve altı koyu.
shader_type spatial;
render_mode cull_disabled;

#define TOON_YAPRAK
#define TOON_BULUT
#define TOON_KAR
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform float boy = 8.0;            // modelin boyu (m): rüzgâr birim boya göre
uniform vec3 ton : source_color = vec3(1.0);

global uniform vec4 stil_oyuncu;   // kendi karakterimizin göğsü (CameraRig yazar); w = 0: kapalı

varying vec3 yon;

void vertex() {
	gunes_payi = bulut_golgesi(MODEL_MATRIX[3].xz, TIME);
	kar_payi = 0.8 * kar_miktari((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz).y);
	yon = (MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	VERTEX = ruzgar_salla(VERTEX / boy, MODEL_MATRIX[3].xyz) * boy;
}

void fragment() {
	vec4 t = texture(albedo_tex, UV);
	ALBEDO = kar_ort(stil_renk(t.rgb * COLOR.rgb * ton));
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = 0.45;
	// Kamera tacın içine girince ya da taç karakterin önüne gelince yapraklar seyrelir (0.181.0, meydanın kenarındaki ağaçlar).
	if (!IN_SHADOW_PASS) {
		float seffaf = smoothstep(5.0, 2.5, -VERTEX.z);
		if (stil_oyuncu.w > 0.0) {
			vec3 oy = (VIEW_MATRIX * vec4(stil_oyuncu.xyz, 1.0)).xyz;
			vec2 yan = VERTEX.xy - oy.xy * VERTEX.z / min(oy.z, -0.1);
			seffaf = max(seffaf, stil_oyuncu.w * smoothstep(1.8, 0.9, length(yan)) * smoothstep(0.3, 1.0, VERTEX.z - oy.z));
		}
		if (seffaf > 0.0 && fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) < seffaf * 0.92) discard;
	}
	NORMAL = normalize(yon);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;   // şart: bkz. Stil/toon_kart.gdshader
}
