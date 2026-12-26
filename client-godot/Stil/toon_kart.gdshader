// Kameraya dönen fotoğraf kartı (yalnız Y ekseninde): Meshy huş ve koru ağaçları, tek dörtgen.
// Düz kart hacimliymiş gibi ışık alsın diye normal, kartın ortasından kenarlarına doğru yuvarlanır. Kart gölge geçişinde
// güneşe döndüğü için kendi gölgesi kendini ortadan kesiyordu (yarısı aydınlık, yarısı kara ağaç); bu yüzden gölge
// almaz (shadows_disabled), yere düşürdüğü gölge durur.
shader_type spatial;
render_mode cull_disabled, shadows_disabled;

#define TOON_BULUT
#define TOON_KAR
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float vertex_renk = 0.0;
uniform float alpha_scissor = 0.5;
uniform float atlas = 0.0;       // > 0: dokuda yan yana bu kadar ağaç var, her örnek yerine göre birini alır (tek çizimde çeşit)

uniform float cesit = 0.0;       // 1: dokunun hangi parçası, örneğin kendi verisinde (INSTANCE_CUSTOM.xy; Nature.Scatter)

global uniform vec4 stil_oyuncu;   // kendi karakterimizin göğsü (CameraRig yazar); w = 0: kapalı

varying vec3 kart_normal;   // görüş uzayında
varying flat float seffaf;  // ağaç kamera ile karakterin arasındaysa 1'e yaklaşır

void vertex() {
	gunes_payi = bulut_golgesi(MODEL_MATRIX[3].xz, TIME);
	kar_payi = stil_kar * 0.75 * smoothstep(0.15, 0.9, VERTEX.y);
	vec3 yuvarlak = vec3(VERTEX.x * 2.4, 0.25 + VERTEX.y * 0.5, 0.75);   // kart 1 birim eninde ve boyunda, kökü 0'da
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
	// StandardMaterial3D'nin "Y-Billboard + ölçeği koru" kodunun aynısı (MultiMesh örnekleriyle de çalışır).
	if (atlas > 0.5) {
		// Çeşit ve ayna görüntüsü ağacın yerinden: aynı parçadaki ağaçlar birbirinin kopyası durmasın.
		float r = fract(dot(floor(MODEL_MATRIX[3].xz * 4.0), vec2(0.37, 0.7123)));
		float x = fract(r * 7.3) < 0.5 ? UV.x : 1.0 - UV.x;
		UV.x = (floor(r * atlas) + x) / atlas;
	}
	UV += INSTANCE_CUSTOM.xy * cesit;
	mat4 don = VIEW_MATRIX * mat4(
		vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
		vec4(0.0, 1.0, 0.0, 0.0),
		vec4(normalize(cross(INV_VIEW_MATRIX[0].xyz, vec3(0.0, 1.0, 0.0))), 0.0),
		MODEL_MATRIX[3]);
	kart_normal = mat3(don) * yuvarlak;
	// Gövde karakterin önüne girince ağaç seyrelir: dövüş ağacın arkasında kalmasın. Bütün kart için tek karar (köşede).
	vec3 kok = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz;
	vec3 oy = (VIEW_MATRIX * vec4(stil_oyuncu.xyz, 1.0)).xyz;
	float yan = abs(kok.x - oy.x * kok.z / min(oy.z, -0.1));
	seffaf = stil_oyuncu.w * smoothstep(2.2, 1.2, yan) * smoothstep(0.3, 1.0, kok.z - oy.z) * step(kok.z, 0.5);
	MODELVIEW_MATRIX = don * mat4(
		vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
		vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
		vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
		vec4(0.0, 0.0, 0.0, 1.0));
}

void fragment() {
	vec4 t = texture(albedo_tex, UV) * albedo_color;
	ALBEDO = kar_ort(stil_renk(t.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk)));
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_scissor;
	if (!IN_SHADOW_PASS && seffaf > 0.0 && fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) < seffaf * 0.8) discard;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;   // şart: varsayılan 0,5 ile Mobile çizicide gök ışığı bozuluyor, güneşe karşı bakınca ağaç simsiyah kalıyordu (0.148.0)
	NORMAL = normalize(kart_normal);
}
