// Aurelia'nın adası (Island.cs): Meshy'nin tek büyük dokusu (8 km²'ye 2048 px, yakından bulanık) yalnız "harita"
// olarak kullanılır: hangi yerin çimen, toprak, kaya, kar ya da göl olduğunu ve büyük renk farklarını o söyler.
// Yakından görünen ayrıntı dünya koordinatıyla döşenen gerçek dokulardan (Doga/Zemin, CC0) gelir:
// çimen (iki doku karışık), toprak lekeleri, dik yamaçta kaya, dağ başında kar, göllerde parlak su.
// Telefon için: düz çimende 5 doku okuması; toprak/kaya/kar/su yalnız gereken yerde okunur (dallanma). Normal
// haritaları (çimen, toprak, kaya, kar) yalnız Orta ve Yüksek kademede ve kameraya 45 m'den yakın zeminde okunur (+1 her
// biri; Doga/arazi_ortak.gdshaderinc → zemin_normal). Düşük'te en kötü yer 10 okuma. Örnekleyici: 11 (OpenGL yedeğinde
// üstteki 12 doku birimi motorun, fazlası eklenmesin).
// Işık: ortak (Stil/toon_ortak.gdshaderinc).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"
#define TOON_BULUT
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D macro_tex : source_color, filter_linear_mipmap, repeat_disable;
#ifndef ZEMIN_SADE   // Scripts/World/ZeminSade.cs
uniform sampler2D grass_a_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D snow_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform float normal_strength = 1.5;

#define ZTEX(s, uv) texture(s, uv)
#include "res://Doga/ada_ortak.gdshaderinc"

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	gunes_payi = bulut_golgesi(wpos.xz, TIME);
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	// Harita biraz bulanık okunur: göl/toprak kenarları Meshy dokusunun pikselleri gibi basamaklı görünmesin.
	vec3 m = texture(macro_tex, UV, 0.5).rgb;
	vec3 wn = normalize(wnrm);
	if (!FRONT_FACING) wn = -wn;
	// Renk ve katmanlar Doga/ada_ortak.gdshaderinc'te; burada yalnız normaller.
	AdaOrnek a = ada_ornek(m, wpos, wn, CAMERA_POSITION_WORLD);

	// Normal haritaları yalnız Orta ve Yüksek kademede yakında (kN > 0); yoksa yüzeyin kendi normali ve hiç okunmaz.
	float kN = zemin_normal_yakin(wpos, CAMERA_POSITION_WORLD);
	vec3 N = wn;
#ifndef ZEMIN_SADE
	if (kN > 0.0) {
		vec3 nT = nrm_unpack(texture(grass_a_n, wpos.xz / tile_grass));
		if (a.w_dirt > 0.01) nT = mix(nT, nrm_unpack(texture(dirt_n, a.ud)), a.dirt_edge);
		N = nrm_top(nT, wn, normal_strength * kN);
		if (a.w_rock > 0.01) {
			vec3 rn = nrm_unpack(texture(rock_n, a.ur));
			vec3 rN = a.rock_side > 0.5 ? normalize(wn + (abs(wn.x) > abs(wn.z) ? vec3(0.0, rn.y, rn.x) : vec3(rn.x, rn.y, 0.0)) * 1.4 * kN)
			                            : nrm_top(rn, wn, 1.4 * kN);
			N = normalize(mix(N, rN, a.w_rock));
		}
		a.col *= 1.0 - 0.38 * kN * smoothstep(0.10, 0.75, length(N - wn)) * (1.0 - a.shore);   // oyuk koyuluğu (zemin.gdshader ile aynı)
		if (a.snow_mix > 0.01)
			N = normalize(mix(N, nrm_top(nrm_unpack(texture(snow_n, wpos.xz / tile_snow)), wn, normal_strength * kN), a.snow_mix));
	}
#endif
	if (a.w_water > 0.01) N = normalize(mix(N, a.water_n, a.shore));

	ALBEDO = cimen_boya(stil_renk(a.col), (1.0 - 0.8 * a.dirt_edge) * (1.0 - a.w_rock) * (1.0 - a.snow_mix) * (1.0 - a.shore),
		a.n_mid, a.n_big, distance(wpos, CAMERA_POSITION_WORLD));
	ROUGHNESS = a.rough;
	SPECULAR = a.spec;
	float birikinti = islat(ALBEDO, ROUGHNESS, SPECULAR, a.n_mid * 0.7 + a.n_big * 0.3, wn.y * (1.0 - a.shore));
	birikinti = max(birikinti, 0.8 * kar_yer(ALBEDO, ROUGHNESS, SPECULAR, a.n_mid * 0.55 + a.n_big * 0.45, 0.72 - 0.2 * a.dirt_edge, wn.y * (1.0 - a.shore)));
	NORMAL = normalize((VIEW_MATRIX * vec4(mix(N, wn, birikinti * 0.92), 0.0)).xyz);
}
