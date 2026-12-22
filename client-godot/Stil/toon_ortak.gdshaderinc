// Diyarlar'ın ortak görünümü (Stil/toon*.gdshader, Kale/*.gdshader, Doga/*.gdshader, Silahlar/silah.gdshader bunu içerir):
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
//   #define TOON_AYRINTI    normal + metal/pürüzlülük haritalı karakter ve zırh (toon_ayrinti.gdshader)

global uniform float stil_doygunluk;     // 1: dokunun kendi doygunluğu
global uniform float stil_kalite;        // 0: düşük grafik (ağır kısımlar kapalı), 1: açık
#ifdef TOON_RIM
uniform float rim_guc = 0.0;
uniform vec3 rim_renk : source_color = vec3(1.0);
#endif

#ifdef TOON_AYRINTI
varying vec3 duz_normal;   // normal haritası uygulanmadan önceki yüzey normali (kenar parlaklığı için)
#endif

float stil_luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

// Dokunun rengi, bölgenin doygunluğuyla (bolge_paletleri.json → doygunluk).
vec3 stil_renk(vec3 c) {
	return mix(vec3(stil_luma(c)), c, stil_doygunluk);
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float d = max(ndl, 0.0);
	if (d > 0.0) {
		DIFFUSE_LIGHT += LIGHT_COLOR * d * ATTENUATION / PI;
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
		SPECULAR_LIGHT += LIGHT_COLOR * d * ATTENUATION * D * f0 / (4.0 * lh * lh * (ROUGHNESS + 0.5));
	}
#ifdef TOON_RIM
	if (rim_guc > 0.0 && stil_kalite > 0.5 && LIGHT_IS_DIRECTIONAL) {
#ifdef TOON_AYRINTI
		float r = 1.0 - clamp(dot(duz_normal, VIEW), 0.0, 1.0);   // kabartmasız normal: yoksa saç ve dikişte beyaz benek olur
#else
		float r = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
#endif
		r = smoothstep(0.66, 0.86, r) * smoothstep(-0.3, 0.4, ndl) * (0.35 + 0.65 * ATTENUATION) * 0.7;
		SPECULAR_LIGHT += rim_renk * LIGHT_COLOR * r * rim_guc / PI;
	}
#endif
}
