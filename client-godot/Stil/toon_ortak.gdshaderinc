// Diyarlar'ın ortak görünümü (Stil/toon.gdshader, Kale/*.gdshader, Doga/*.gdshader, Silahlar/silah.gdshader bunu içerir).
// Meshy (dokulu), Quaternius (düz renkli) ve Kenney (palet dokulu) modeller aynı ışıkla ve aynı renk ailesiyle çizilsin diye:
//   - Işık üç kademeli yumuşak bant: gölge, ara ton, aydınlık. Bantların arası yumuşak geçer (sert çizgi yok).
//     Gölge bandı bölgenin "gölge rengi"ne (stil_golge) bürünür: Kül Dağları'nda kızıl-kahve, bataklıkta yeşil-gri.
//   - İnce kenar parlaklığı (rim): ışığa bakan kenarda ince bir çizgi; karakterler uzaktan seçilsin. TOON_RIM tanımlıysa.
//   - Renk tonu (stil_renk): dokunun açık-koyu deseni korunur, rengi bölgenin 6 renklik paletine doğru çekilir.
// Değerler global uniform'dur (project.godot → shader_globals); Scripts/World/Stil.cs bölge değişince 2 sn'de geçirir.
// Compatibility (GLES3) çizicide çalışır: custom light(), global uniform, döngü 6 adım. Düşük grafikte (stil_kalite = 0)
// rim ve palet çekme atlanır.
//
// İçeren gölgelendirici isteğe bağlı olarak önce şunları tanımlar:
//   #define TOON_RIM        kenar parlaklığı (rim_guc, rim_renk uniform'larıyla)
//   #define TOON_AYRINTI    normal + metal/pürüzlülük haritalı karakter ve zırh (toon_ayrinti.gdshader)
//   #define TOON_YUMUSAK    arazi için daha geniş bant geçişi (tepeler basamaklı görünmesin)

global uniform vec3 stil_palet_0;
global uniform vec3 stil_palet_1;
global uniform vec3 stil_palet_2;
global uniform vec3 stil_palet_3;
global uniform vec3 stil_palet_4;
global uniform vec3 stil_palet_5;
global uniform float stil_palet_guc;     // bölgenin genel çekme gücü (malzemenin palet_guc'u ile çarpılır)
global uniform float stil_doygunluk;     // 1: dokunun kendi doygunluğu
global uniform vec3 stil_golge;          // gölge bandının rengi (ışığın çarpanı)
global uniform float stil_rim;           // kenar parlaklığının genel gücü
global uniform float stil_kalite;        // 0: düşük grafik (ağır kısımlar kapalı), 1: açık
global uniform float stil_yumusak;       // 0: eski sert ışık; 1: bulutlu gök gibi dağınık (gölge açık, bant geçişi geniş)

#ifdef TOON_RIM
uniform float rim_guc = 1.0;
uniform vec3 rim_renk : source_color = vec3(1.0);
#endif

#ifdef TOON_AYRINTI
varying vec3 duz_normal;   // normal haritası uygulanmadan önceki yüzey normali (kenar parlaklığı için)
#endif

float stil_luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

// Dokunun parlaklığını koruyarak rengini paletteki en yakın tona doğru çeker. guc: malzemeye özel (0..1).
vec3 stil_renk(vec3 c, float guc) {
	float L = stil_luma(c);
	c = mix(vec3(L), c, stil_doygunluk);
	float k = guc * stil_palet_guc;
	if (stil_kalite < 0.5 || k <= 0.001) return c;
	vec3 cn = c / max(L, 0.03);              // renk (parlaklıktan bağımsız)
	vec3 best = c;
	float bd = 1e6;
	vec3 pal[6] = vec3[6](stil_palet_0, stil_palet_1, stil_palet_2, stil_palet_3, stil_palet_4, stil_palet_5);
	for (int i = 0; i < 6; i++) {
		float lp = max(stil_luma(pal[i]), 0.03);
		vec3 pn = pal[i] / lp;
		vec3 dv = cn - pn;
		float d = dot(dv, dv);
		if (d < bd) { bd = d; best = pn; }
	}
	vec3 target = min(best * L, vec3(1.2));
	return mix(c, target, k);
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float hl = ndl * 0.5 + 0.5;                      // yarım Lambert: gölgeli yüz de biçimini korur
	float sh = LIGHT_IS_DIRECTIONAL ? ATTENUATION : 1.0;
	// Yumuşak ışık (stil_yumusak, bölge paletindeki "yumusak"): düşen gölge daha az karartır, bantlar geniş geçer,
	// gölge bandının tabanı kalkar. Bulutlu gökten gelen dağınık ışık gibi; 0'da eski görünüm aynen kalır.
	float yu = stil_yumusak;
	float x = hl * (0.45 + 0.55 * mix(sh, 1.0, 0.45 * yu));   // gölgede kalan yüz bir bant aşağı iner
#ifdef TOON_YUMUSAK
	float s = 0.16 + 0.08 * yu;
#else
	float s = 0.06 + 0.12 * yu;
#endif
	float b = 0.5 * smoothstep(0.55 - s, 0.55 + s, x) + 0.5 * smoothstep(0.80 - s, 0.80 + s, x);
	vec3 band = mix(stil_golge * (0.15 + 0.3 * yu), vec3(0.85), b);   // gölge / ara ton / aydınlık (stil_golge: gölge bandının ışığı)
	float att = LIGHT_IS_DIRECTIONAL ? 1.0 : ATTENUATION * clamp(ndl * 2.0 + 0.5, 0.0, 1.0);
	DIFFUSE_LIGHT += band * LIGHT_COLOR * att / PI;

#ifdef TOON_AYRINTI
	// Haritalı karakter/zırh: metalde güçlü ve kendi renginde, deri ve kumaşta hafif ve yine kendi renginde
	// (beyaz parlama koyu ve doygun rengi soldurur). Pürüzsüz yer dar ve parlak, pürüzlü yer geniş ve soluk.
	float puruzsuz = 1.0 - ROUGHNESS;
	if (puruzsuz > 0.02) {
		float nh = max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0);
		float par = pow(nh, mix(6.0, 90.0, puruzsuz * puruzsuz)) * puruzsuz * smoothstep(0.0, 0.25, ndl) * sh * att;
		SPECULAR_LIGHT += LIGHT_COLOR * par * mix(ALBEDO * 0.35, ALBEDO * 1.6, METALLIC);
	}
#else
	// Küçük, sert parlama (metal silah, ıslak taş): ROUGHNESS düşük, SPECULAR_AMOUNT yüksekse.
	// Pürüzlü yüzeyde (ROUGHNESS 0,8 ve üstü: çimen, toprak, kale taşı, sur) hiç yok: geniş düz zeminde bu parlama
	// kameraya dönük, oyuncuyla birlikte kayan soluk beyaz bir ışık lekesi yapıyordu (en çok gölgesiz Pil Tasarrufu'nda).
	float spec = (1.0 - ROUGHNESS) * SPECULAR_AMOUNT * (1.0 - smoothstep(0.6, 0.8, ROUGHNESS));
	if (spec > 0.01) {
		vec3 H = normalize(LIGHT + VIEW);
		float hs = smoothstep(0.955, 0.975, dot(NORMAL, H)) * sh * att;
		SPECULAR_LIGHT += LIGHT_COLOR * hs * spec * mix(vec3(1.0), ALBEDO, METALLIC) * 0.6;
	}
#endif
#ifdef TOON_RIM
	if (stil_kalite > 0.5 && LIGHT_IS_DIRECTIONAL) {
#ifdef TOON_AYRINTI
		float r = 1.0 - clamp(dot(duz_normal, VIEW), 0.0, 1.0);   // kabartmasız normal: yoksa saç ve dikişte beyaz benek olur
#else
		float r = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
#endif
		r = smoothstep(0.66, 0.86, r) * smoothstep(0.35, 0.70, hl) * (0.35 + 0.65 * sh) * 0.7;
		SPECULAR_LIGHT += rim_renk * LIGHT_COLOR * r * rim_guc * stil_rim / PI;
	}
#endif
}
