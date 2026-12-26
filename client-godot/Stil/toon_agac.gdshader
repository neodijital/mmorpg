// Stil/toon.gdshader'ın 3B ağaç sürümü (Doga/Bitki/Kit_* ağaçları, Nature.Ruzgarli): kamera ile karakterimizin arasına giren
// dal ve yapraklar seyrelir, dövüş ağacın arkasında kalmaz. Kart ağaçlarda aynı iş: Stil/toon_kart.gdshader.
// Yalnız ağaçlarda: parça atma (discard) telefonda erken derinlik elemesini kapatır.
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
uniform vec3 ton : source_color = vec3(1.0);   // ek renk tonu (PvP'de ırk rengi, aynı modelin açık/koyu türleri)
uniform float ton_guc = 0.0;          // 0: ton yok; 1: tam ton (parlaklık korunur)

global uniform vec4 stil_oyuncu;   // kendi karakterimizin göğsü (CameraRig yazar); w = 0: kapalı
varying flat vec3 oy;   // karakterin göğsü, görüş uzayında

void vertex() {
	gunes_payi = mix(bulut_golgesi((MODEL_MATRIX * vec4(VERTEX, 1.0)).xz, TIME), 1.0, canli);   // karakter ve yaratık kararmaz
	kar_payi = canli > 0.5 ? 0.0 : kar_miktari((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz).y);
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
	oy = (VIEW_MATRIX * vec4(stil_oyuncu.xyz, 1.0)).xyz;
}

void fragment() {
	if (!IN_SHADOW_PASS && stil_oyuncu.w > 0.0) {
		// Kamera → karakter çizgisine uzaklık; karakterin arkasındaki dallar etkilenmez.
		vec2 yan = VERTEX.xy - oy.xy * VERTEX.z / min(oy.z, -0.1);
		float seffaf = smoothstep(2.6, 1.4, length(yan)) * smoothstep(0.3, 1.0, VERTEX.z - oy.z);
		seffaf = max(seffaf, smoothstep(4.0, 2.0, -VERTEX.z));   // kamera dalların içine girince
		if (seffaf > 0.0 && fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) < seffaf * 0.92) discard;
	}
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
}
