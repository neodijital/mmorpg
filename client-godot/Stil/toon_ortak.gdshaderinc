// Elvoras'ın ortak görünümü (Stil/toon*.gdshader, Kale/*.gdshader, Doga/*.gdshader, Silahlar/silah.gdshader bunu içerir):
// Meshy (dokulu), Quaternius (düz renkli) ve Kenney (palet dokulu) modeller aynı ışıkla çizilsin diye. Gerçekçi ışık
// (0.142.0, Yavuz 22.12.2026; dosya adındaki "toon" önceki üç bantlı çizgi film ışığından kaldı):
//   - Işığın yüzeye geliş açısına göre yumuşak azalan aydınlık (Lambert), gölgede kalan yer yalnız gökten gelen ortam ışığını alır.
//   - Parlama pürüzlülüğe göre (GGX): kumaş ve toprak mat, metal ve ıslak yer kendi renginde parlar.
//   - Kenar parlaklığı (TOON_RIM) yalnız PvP'de rakip ve dost ayrımı için (Okunurluk.cs → Stil.Ton); normalde 0.
// Global uniform'lar project.godot → shader_globals'ta; Scripts/World/Stil.cs bölge değişince 2 sn'de geçirir.
// Compatibility (GLES3) çizicide de çalışır.
//
// İçeren gölgelendirici isteğe bağlı olarak önce şunları tanımlar:
//   #define TOON_RIM        kenar parlaklığı (rim_guc, rim_renk uniform'larıyla)
//   #define TOON_CANLI      1.0: hep canlı sayılan (silah); yoksa TOON_RIM'li malzemede canli uniform'u (Stil.Cevir verir)
//   #define TOON_YAPRAK     yaprak: parlama yok (güneşe karşı beyazlıyordu), ışık yaprağın arkasına da biraz geçer
//   #define TOON_BULUT      güneş bulut gölgesinden geçer; vertex() `gunes_payi` değişkenini bulut_golgesi() ile doldurur
//   #define TOON_KAR        mevsim karı: vertex() `kar_payi`yı kar_miktari() ile doldurur, fragment() rengi kar_ort()'ten geçirir
//   #define TOON_AYRINTI    normal + metal/pürüzlülük haritalı karakter ve zırh (toon_ayrinti.gdshader)

#include "res://Stil/hava.gdshaderinc"
#include "res://Stil/yapay_isik.gdshaderinc"

global uniform float stil_doygunluk;     // 1: dokunun kendi doygunluğu
global uniform float stil_kalite;        // 1: açık; 0,4: Düşük kademe (kabartma ve metal yalnız karakter, yaratık ve silahta, çevrede kapalı); 0: hepsi kapalı
#ifdef TOON_RIM
uniform float rim_guc = 0.0;
uniform vec3 rim_renk : source_color = vec3(1.0);
#ifndef TOON_CANLI
uniform float canli = 0.0;       // 1: karakter, NPC, yaratık, binek (parlaklık sınırı)
#define TOON_CANLI canli
#endif
#endif

#ifdef TOON_AYRINTI
varying vec3 duz_normal;   // normal haritası uygulanmadan önceki yüzey normali (kenar parlaklığı için)
#endif

#ifdef TOON_BULUT
#include "res://Stil/bulut.gdshaderinc"
varying float gunes_payi;
#endif

#ifdef TOON_KAR
varying float kar_payi;

// yer: dünya konumu, yukari: dünya normalinin y'si. Köşede hesaplanır: üste bakan yüzler, öbek öbek.
float kar_miktari(vec3 yer, float yukari) {
	if (stil_kar <= 0.0) return 0.0;
	float obek = sin(yer.x * 0.83 + 1.3 * sin(yer.z * 0.47)) * sin(yer.z * 0.71 + 1.7 * sin(yer.x * 0.39));
	return stil_kar * smoothstep(0.25, 0.80, yukari) * (0.82 + 0.18 * obek);
}

vec3 kar_ort(vec3 c) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return mix(c, vec3(0.88, 0.91, 0.95), kar_payi);   // OpenGL'de renk burada sRGB
#else
	return mix(c, vec3(0.74, 0.80, 0.89), kar_payi);
#endif
}
#endif

float stil_luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

// Dokunun rengi, bölgenin doygunluğuyla (bolge_paletleri.json → doygunluk).
vec3 stil_renk(vec3 c) {
	return mix(vec3(stil_luma(c)), c, stil_doygunluk);
}

#ifdef TOON_CANLI
// Karakter dokuları çevreden çok daha açık (beyaz cübbe, gümüş plaka): güneşte 1,0'ı aşıp beyaza patlıyor ve glow
// eşiğini geçip hâle yapıyordu (0.144.0). Açık renkler yumuşak bir omuzla koyulaşır, koyular aynı kalır; sıra bozulmaz.
vec3 canli_renk(vec3 c) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	float k = 1.0 / (1.0 + max(pow(stil_luma(c), 2.2) - 0.12, 0.0) * 2.0);   // OpenGL'de renk burada sRGB
	k = pow(k, 1.0 / 2.2);
#else
	float k = 1.0 / (1.0 + max(stil_luma(c) - 0.12, 0.0) * 2.0);
#endif
	return c * mix(1.0, k, TOON_CANLI);
}

// Kabartma ve metal bu yüzeyde açık mı.
bool canli_ayrinti() {
	return stil_kalite > 0.5 || (stil_kalite > 0.2 && TOON_CANLI > 0.5);
}

// Karakterin renk dokusu. Düşük kademede 3B görüntü küçük çizilir ve tam ekran keskinleştirme yoktur: zırhın işlemesi, dikişi
// ve yüzü silikleşiyordu (Yavuz, 24.12.2026). Orada yalnız canlıların dokusu bulanık haliyle farkı kadar keskinleşir
// (karakterin piksellerinde bir okuma fazla).
vec3 canli_doku(sampler2D tex, vec2 uv) {
	if (stil_kalite > 0.5 || stil_kalite < 0.2 || TOON_CANLI < 0.5) return texture(tex, uv).rgb;
	vec3 c = texture(tex, uv, -0.5).rgb;
	vec3 b = texture(tex, uv, 2.0).rgb;
	return clamp(c + (c - b) * 0.45, c * 0.6, c * 1.5 + 0.02);
}
#endif

#ifdef TOON_CANLI
// Vurulan canlı bir an parlar (YapayIsik.VurusParla): xyz gövdenin ortası, w yarıçapı; rengin w'si gücü (0: kapalı). Örnek
// başına uniform değil tek küre: haritadaki binlerce nesne aynı gölgelendiriciyi kullanır, hepsine yuva ayrılırdı.
global uniform vec4 stil_vurus;
global uniform vec4 stil_vurus_renk;
global uniform vec4 stil_vurus_yon;   // vuruşun yönü; w: bu yönde buradan gerisi (vuranın kendisi) parlamaz
#endif

void light() {
	if (stil_hava.w > 0.0 && LIGHT_IS_DIRECTIONAL) {
		// Yüzeyin yeri: bakış yönü ve derinlikten (köşeden ek veri taşımadan).
		vec3 yer = (INV_VIEW_MATRIX * vec4(-VIEW / max(FRAGCOORD.w * VIEW.z, 0.00001), 1.0)).xyz;
		DIFFUSE_LIGHT += yapay_isik(yer, mat3(INV_VIEW_MATRIX) * NORMAL);
	}
#ifdef TOON_CANLI
	if (stil_vurus_renk.w > 0.0 && TOON_CANLI > 0.5 && LIGHT_IS_DIRECTIONAL) {
		vec3 vy = (INV_VIEW_MATRIX * vec4(-VIEW / max(FRAGCOORD.w * VIEW.z, 0.00001), 1.0)).xyz;
		float kenar = 1.0 - max(dot(NORMAL, VIEW), 0.0);
		SPECULAR_LIGHT += stil_vurus_renk.rgb * (stil_vurus_renk.w * (0.12 + 0.9 * kenar * kenar * kenar)
			* (1.0 - smoothstep(0.7, 1.0, distance(vy, stil_vurus.xyz) / stil_vurus.w)) * smoothstep(0.0, 0.25, dot(vy, stil_vurus_yon.xyz) - stil_vurus_yon.w));
	}
	// Gece karakter, yaratık ve silah koyu zeminde siluete dönmesin: bakan yüze soluk, soğuk bir dolgu ışığı.
	if (stil_hava.x > 0.0 && LIGHT_IS_DIRECTIONAL)
		DIFFUSE_LIGHT += vec3(0.50, 0.57, 0.78) * (0.95 * stil_hava.x * TOON_CANLI) * (0.35 + 0.65 * max(dot(NORMAL, VIEW), 0.0));
#endif
	vec3 isik = LIGHT_COLOR;
#ifdef TOON_BULUT
	if (LIGHT_IS_DIRECTIONAL) isik *= gunes_payi;
#endif
	float ndl = dot(NORMAL, LIGHT);
#ifdef TOON_YAPRAK
	DIFFUSE_LIGHT += isik * max((ndl + 0.4) / 1.4, 0.0) * ATTENUATION / PI;
#else
	float d = max(ndl, 0.0);
	if (d > 0.0) {
		DIFFUSE_LIGHT += isik * d * ATTENUATION / PI;
		// GGX, mobil için sadeleştirilmiş (Karis 2015: D / (4 · (L·H)² · (pürüzlülük + 0,5))). Tepe değeri sınırlı:
		// kabartmalı metalde tek piksellik beyaz noktalar titremesin.
		vec3 H = normalize(LIGHT + VIEW);
		float a = max(ROUGHNESS * ROUGHNESS, 0.03);
		float a2 = a * a;
		float nh = max(dot(NORMAL, H), 0.0);
		float q = nh * nh * (a2 - 1.0) + 1.0;
		float lh = max(dot(LIGHT, H), 0.05);
		float D = min(a2 / (PI * q * q), 40.0);
		vec3 f0 = mix(vec3(0.04), ALBEDO, METALLIC);
		vec3 s = isik * d * ATTENUATION * D * f0 / (4.0 * lh * lh * (ROUGHNESS + 0.5));
#ifdef TOON_CANLI
		s /= 1.0 + stil_luma(s) * 2.5 * TOON_CANLI;   // zırhın parlaması beyaz lekeye dönmesin
#endif
		SPECULAR_LIGHT += s;
	}
#endif
#ifdef TOON_RIM
	if (rim_guc > 0.0 && stil_kalite > 0.5 && LIGHT_IS_DIRECTIONAL) {
#ifdef TOON_AYRINTI
		float r = 1.0 - clamp(dot(duz_normal, VIEW), 0.0, 1.0);   // kabartmasız normal: yoksa saç ve dikişte beyaz benek olur
#else
		float r = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
#endif
		// En uçtaki pikseller (0,93 üstü) dışarıda: MSAA orada normali taşırıyor, kenar boyunca altın noktalar çıkıyordu.
		r = smoothstep(0.55, 0.85, r) * (1.0 - smoothstep(0.88, 0.96, r)) * smoothstep(-0.3, 0.4, ndl) * (0.35 + 0.65 * ATTENUATION) * 0.7;
		SPECULAR_LIGHT += rim_renk * isik * r * rim_guc / PI;
	}
#endif
}
