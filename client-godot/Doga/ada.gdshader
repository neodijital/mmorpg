// Aurelia'nın adası (Island.cs): Meshy'nin tek büyük dokusu (8 km²'ye 4096 px, yakından bulanık) yalnız "harita"
// olarak kullanılır: hangi yerin çimen, toprak, kaya, kar ya da göl olduğunu ve büyük renk farklarını o söyler.
// Yakından görünen ayrıntı dünya koordinatıyla döşenen gerçek dokulardan (Doga/Zemin, CC0) gelir:
// çimen (iki doku karışık), toprak lekeleri, dik yamaçta kaya, dağ başında kar, göllerde parlak su.
// Telefon için: düz çimende 5 doku okuması; toprak/kaya/kar/su yalnız gereken yerde okunur (dallanma). Normal
// haritaları (çimen, toprak, kaya) yalnız Yüksek kademede ve kameraya 45 m'den yakın zeminde okunur (+1 her biri;
// Doga/arazi_ortak.gdshaderinc → zemin_normal). Pil ve Dengeli'de en kötü yer 10 okuma.
// Işık: ortak toon stili, arazi için geniş bant geçişli (Stil/toon_ortak.gdshaderinc, TOON_YUMUSAK).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"
#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D macro_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_a : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_a_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_b : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D snow : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

uniform float tile_grass = 4.0;
uniform float tile_dirt = 5.0;
uniform float tile_rock = 10.0;
uniform float tile_snow = 8.0;
uniform float snow_amount = 1.0;         // 0: haritada kar yok, açık gri yerler kaya olur (Harita/<ad>_zemin.json → kar)
uniform float normal_strength = 0.9;
uniform float macro_tint = 0.55;          // Meshy haritasının renk farklarını (orman koyuluğu vb.) ne kadar taşısın
uniform float dirt_patches = 0.55;        // haritada olmayan yerlerde de doğal toprak lekeleri
uniform vec3 grass_tint = vec3(0.80, 0.88, 0.66);
uniform vec3 water_deep : source_color = vec3(0.08, 0.22, 0.26);
uniform vec3 water_sky : source_color = vec3(0.40, 0.55, 0.66);

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	// Harita biraz bulanık okunur: göl/toprak kenarları Meshy dokusunun pikselleri gibi basamaklı görünmesin.
	vec3 m = texture(macro_tex, UV, 1.5).rgb;
	vec2 p = wpos.xz;
	vec3 wn = normalize(wnrm);
	if (!FRONT_FACING) wn = -wn;
	float nBig = texture(noise_tex, p * 0.0045).r;
	float nMid = texture(noise_tex, p * 0.021 + 0.37).r;

	float lum = luma(m);
	float sat = max(m.r, max(m.g, m.b)) - min(m.r, min(m.g, m.b));
	float up = wn.y;

	// Haritadan katmanlar.
	float wWater = smoothstep(0.10, 0.20, m.b - m.r) * smoothstep(0.80, 0.95, up);
	float wSnow = smoothstep(0.50, 0.68, lum) * (1.0 - smoothstep(0.10, 0.22, sat)) * snow_amount;
	float steep = 1.0 - smoothstep(0.58, 0.82, up);
	float wRock = max(steep, (1.0 - smoothstep(0.08, 0.18, sat)) * (1.0 - wSnow) * smoothstep(0.30, 0.45, lum) * 0.8);
	wRock = smoothstep(0.3, 0.7, wRock + (nMid - 0.5) * 0.25);
	float wDirt = smoothstep(-0.03, 0.07, m.r - m.g);
	wDirt = max(wDirt, smoothstep(1.0 - dirt_patches * 0.5, 1.07 - dirt_patches * 0.5, nBig * 0.55 + nMid * 0.45) * 0.9);
	wDirt *= 1.0 - wSnow;

	// Çimen: iki doku, farklı açı ve ölçek; gürültüyle karışır (tekrar deseni görünmesin).
	vec2 ug = p / tile_grass;
	vec3 g1 = texture(grass_a, ug).rgb;
	vec3 g2 = texture(grass_b, rot2(p, 0.8) / (tile_grass * 1.7)).rgb;
	vec3 col = mix(g1, g2 * vec3(1.0, 0.97, 0.85), smoothstep(0.35, 0.7, nMid) * 0.6) * grass_tint;
	// Normal haritaları yalnız Yüksek kademede yakında (kN > 0); yoksa düz (0, 0, 1) ve hiç okunmaz.
	float kN = zemin_normal_yakin(wpos, CAMERA_POSITION_WORLD);
	vec3 nT = vec3(0.0, 0.0, 1.0);
	if (kN > 0.0) nT = nrm_unpack(texture(grass_a_n, ug));
	float rough = 0.95;
	float spec = 0.25;

	if (wDirt > 0.01) {
		vec2 ud = rot2(p, -0.4) / tile_dirt;
		vec3 dc = texture(dirt, ud).rgb * vec3(0.74, 0.70, 0.58);
		// Kenar: toprak çimenin arasından kırpık çıksın (dokunun parlaklığına göre).
		float edge = smoothstep(0.25, 0.75, wDirt + (luma(dc) - 0.35) * 0.9);
		col = mix(col, dc, edge);
		if (kN > 0.0) nT = mix(nT, nrm_unpack(texture(dirt_n, ud)), edge);
	}

	// Büyük ölçekli renk farkları haritadan (koyu ormanlık yerler, sararmış çayırlar).
	vec3 ref = vec3(0.36, 0.52, 0.20);
	vec3 macroMul = clamp(m / ref, vec3(0.45), vec3(1.6));
	col *= mix(vec3(1.0), macroMul, macro_tint * (1.0 - wDirt * 0.6));
	col *= 0.82 + nBig * 0.16 + nMid * 0.2;

	vec3 N = nrm_top(nT, wn, normal_strength * kN);

	if (wRock > 0.01) {
		// Kaya: dik yüzde yandan (baskın eksen), düzde üstten yansıt.
		vec2 uvSide = abs(wn.x) > abs(wn.z) ? vec2(wpos.z, -wpos.y) : vec2(wpos.x, -wpos.y);
		float side = smoothstep(0.45, 0.75, 1.0 - up);
		vec2 ur = mix(p, uvSide, step(0.5, side)) / tile_rock;
		vec3 rc = texture(rock, ur).rgb * vec3(0.92, 0.92, 0.90);
		rc *= mix(1.0, clamp(luma(m) / 0.45, 0.6, 1.4), 0.4);
		vec3 rN = wn;
		if (kN > 0.0) {
			vec3 rn = nrm_unpack(texture(rock_n, ur));
			rN = side > 0.5 ? normalize(wn + (abs(wn.x) > abs(wn.z) ? vec3(0.0, rn.y, rn.x) : vec3(rn.x, rn.y, 0.0)) * 0.9 * kN)
			                : nrm_top(rn, wn, 0.9 * kN);
		}
		col = mix(col, rc, wRock);
		N = normalize(mix(N, rN, wRock));
		spec = mix(spec, 0.35, wRock);
	}

	if (wSnow > 0.01) {
		vec3 sc = texture(snow, p / tile_snow).rgb * vec3(0.96, 0.98, 1.02);
		float ws = wSnow * smoothstep(0.35, 0.65, up + (nMid - 0.5) * 0.3);
		col = mix(col, sc, ws);
		rough = mix(rough, 0.6, ws);
		spec = mix(spec, 0.5, ws);
	}

	if (wWater > 0.01) {
		// Göl: hafif dalgalı, gökyüzünü yansıtan koyu su; kıyıda ıslak koyuluk.
		vec2 q = p * 0.05;
		float w1 = texture(noise_tex, q + vec2(TIME * 0.010, TIME * 0.006)).r;
		float w2 = texture(noise_tex, q * 1.7 - vec2(TIME * 0.008, -TIME * 0.011)).r;
		vec3 wN = normalize(vec3((w1 - 0.5) * 0.35, 1.0, (w2 - 0.5) * 0.35));
		vec3 V = normalize(CAMERA_POSITION_WORLD - wpos);
		float fres = pow(1.0 - clamp(dot(V, wN), 0.0, 1.0), 3.0);
		vec3 wc = mix(water_deep, water_sky, 0.05 + fres * 0.6);
		float shore = smoothstep(0.0, 0.4, wWater);
		col *= 1.0 - (1.0 - shore) * 0.35;
		col = mix(col, wc, shore);
		N = normalize(mix(N, wN, shore));
		rough = mix(rough, 0.12, shore);
		spec = mix(spec, 0.6, shore);
	}

	// Uzakta ayrıntı yerine haritanın kendi rengi (desen titremesin, dağlar seçilsin).
	float far = smoothstep(140.0, 420.0, length(CAMERA_POSITION_WORLD - wpos));
	col = mix(col, m * 0.92, far * 0.55);

	ALBEDO = stil_renk(col, 0.12);
	ROUGHNESS = rough;
	SPECULAR = spec;
	NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
}
