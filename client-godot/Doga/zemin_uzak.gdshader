// Bölge zemininin uzak parçaları (Terrain.cs → ZeminUzak, 300 m'den ötesi): zemin.gdshader ile aynı maskeler ve renkler, ama
// dokuların yalnız en küçük kademesi (tek ortalama renk) okunur (yamaç kayası iri ölçekte ve gerçek dokusuyla: dağlar düz boya gibi durmasın); kabartma, su kıpırtısı ve lav ayrıntısı yok. O uzaklıkta
// doku deseni zaten bir pikselin altında: görüntü aynı kalır, telefon uzak dağlar için çok daha az iş yapar.
shader_type spatial;
render_mode diffuse_lambert, specular_disabled;

#define TOON_BULUT
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) textureLod(s, uv, 7.0)
#define NTEX(s, uv) texture(s, uv)
#define KTEX(s, uv) texture(s, uv)
#define KAYA_SUZGEC filter_linear_mipmap   // yamaç kameraya dönük: eğik süzgeç burada yalnız yük
#define KAYA_DAR
#include "res://Doga/zemin_ortak.gdshaderinc"

varying vec2 wpos;
varying float wy;
varying vec3 wnorm;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wpos = w.xz;
	wy = w.y;
	gunes_payi = bulut_golgesi(wpos, TIME);
	wnorm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	ZeminOrnek z = zemin_ornek(wpos, wy, wnorm, 1000.0, COLOR.gb);
	ALBEDO = stil_renk(z.col) * mix(1.0, 0.45 + 0.55 * COLOR.r, z.m_kaya);
	ALBEDO = cimen_boya(ALBEDO, (1.0 - z.yanik) * (1.0 - 0.6 * z.m_b) * (1.0 - z.m_kaya) * (1.0 - z.m_su) * (1.0 - z.m_yol) * (1.0 - z.m_meydan), z.n_mid, z.n_small, 1000.0);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	kar_yer(ALBEDO, ROUGHNESS, SPECULAR, z.n_mid * 0.55 + z.n_small * 0.45, 0.72, wnorm.y * (1.0 - z.m_su) * (1.0 - z.lava));
	EMISSION = vec3(1.0, 0.26, 0.04) * z.lava * z.lava_ic * 0.35;
	if (water_glow <= 0.0) EMISSION += water_sky * 0.45 * z.m_su * gok_yansi();   // alçak bakışta su göğü yansıtır
}
