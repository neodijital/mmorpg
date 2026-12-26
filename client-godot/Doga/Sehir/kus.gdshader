// Şehrin güvercinleri (Scripts/World/Kuslar.cs): bütün kuşlar tek MultiMesh, kanat ve gagalama burada.
// UV2.x: kanadın omuzdan uzaklığı (m, sağ +, sol -), UV2.y: 0..1 başın ağırlığı, 2 bacak.
// INSTANCE_CUSTOM: x uçuş (0 yerde, 1 havada), y faz, z yem arama (0..1), w çırpma (0 süzülür, 1 çırpar).
shader_type spatial;
render_mode cull_disabled;

#define TOON_BULUT
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;

varying vec3 yon;

void vertex() {
	float ucus = INSTANCE_CUSTOM.x, faz = INSTANCE_CUSTOM.y * 6.2832;
	gunes_payi = bulut_golgesi(MODEL_MATRIX[3].xz, TIME);
	if (UV2.x != 0.0) {
		float d = abs(UV2.x), yan = sign(UV2.x);
		// Kapalı: kanat gövdenin yanına yatar, ucu kuyruğa bakar. Açık: omuzdan çırpar, ucu geriden gelir.
		vec3 kapali = vec3(yan * (0.071 - 0.12 * d), 0.158 + (VERTEX.z - 0.03) * 0.55 - d * 0.10, 0.045 - d * 0.62 + (VERTEX.z - 0.03) * 0.35);
		float a = mix(0.22, sin(TIME * 34.0 + faz - d * 3.0) * 0.95 + 0.15, INSTANCE_CUSTOM.w);
		vec3 acik = vec3(yan * (0.03 + d * cos(a)), 0.165 + d * sin(a), VERTEX.z);
		VERTEX = mix(kapali, acik, ucus);
		NORMAL = normalize(mix(vec3(yan, 0.6, 0.0), vec3(0.0, 1.0, 0.0), ucus));
	} else if (UV2.y > 1.5) {
		VERTEX.y = mix(VERTEX.y, 0.10, ucus);
	} else {
		// Yem arar: başını kısa kısa yere indirir; ararken başı ileri geri oynar.
		float ye = INSTANCE_CUSTOM.z * smoothstep(0.1, 0.8, sin(TIME * 1.1 + faz)) * (0.8 + 0.2 * sin(TIME * 13.0 + faz));
		float a = ye * 1.25 * UV2.y;
		vec2 p = VERTEX.zy - vec2(0.035, 0.13);
		p = vec2(p.x * cos(a) + p.y * sin(a), p.y * cos(a) - p.x * sin(a));
		p.x += 0.012 * UV2.y * (1.0 - ye) * (1.0 - ucus) * sin(TIME * 2.3 + faz * 3.0);
		VERTEX.zy = p + vec2(0.035, 0.13);
	}
	yon = (MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

void fragment() {
	ALBEDO = stil_renk(texture(albedo_tex, UV).rgb * COLOR.rgb);
	NORMAL = normalize(yon);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
