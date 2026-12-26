// Gece, yağmur ve ıslaklık (Scripts/World/GunDongusu.cs ve HavaDurumu.cs → StilOrtam yazar).
// stil_hava: x gece (0 gündüz .. 1 gece), y yerin ıslaklığı, z yağan yağmur, w yapay ışık açık mı (Stil/yapay_isik.gdshaderinc).
global uniform vec4 stil_hava;
global uniform float stil_kar;   // mevsim karı (Hava.cs): 0 yok, en çok 0,62; ağaç ve eşyada toon_ortak → TOON_KAR

// Gökten yansıyan düz renkler (su yüzeyi gibi, ışık hesabına girmeyenler) gece kararır.
float gok_payi() {
	return mix(1.0, 0.13, stil_hava.x);
}

// Suda yansıyan göğün rengi için: gece kararır, gün batımında ve doğumunda gök gibi kızarır.
global uniform float stil_altin;
vec3 gok_yansi() {
	return mix(vec3(1.0), vec3(1.45, 0.80, 0.55), stil_altin * 0.9) * gok_payi();
}

// Islak yer: renk koyulaşır, yüzey göğü yansıtır; cukur (0..1) olan yerde su birikir ve ayna gibi olur.
// duz: yüzeyin düzlüğü (dünya normalinin y'si). Doku okumaz.
// Dönen değer su birikintisinin payıdır (0..1): çağıran orada kabartmayı düzler.
float islat(inout vec3 alb, inout float puruz, inout float parlak, float cukur, float duz) {
	float k = stil_hava.y * smoothstep(0.55, 0.9, duz);
	if (k <= 0.0) return 0.0;
	float su = smoothstep(0.42, 0.62, cukur + (k - 1.0) * 0.35);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	alb *= 1.0 - k * mix(0.15, 0.30, su);   // OpenGL'de renk burada sRGB; yansıma da daha zayıf
#else
	alb *= 1.0 - k * mix(0.30, 0.55, su);
#endif
	puruz = mix(puruz, mix(0.55, 0.12, su), k);
	parlak = mix(parlak, mix(0.4, 1.0, su), k);
	return su * k;
}

// Yerdeki kar: desen (0..1 gürültü) yüksek olan yerde örter, alçak yerde alttaki taş ya da çimen açıkta kalır; ortu ne kadar
// çok örteceği (sokakta az, çayırda çok). duz: yüzeyin düzlüğü. Dönen değer karın payıdır: çağıran orada kabartmayı düzler.
float kar_yer(inout vec3 alb, inout float puruz, inout float parlak, float desen, float ortu, float duz) {
	if (stil_kar <= 0.0) return 0.0;
	float k = stil_kar * 1.6 * smoothstep(0.62, 0.92, duz);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	desen += (0.50 - dot(alb, vec3(0.333))) * 0.35;
#else
	desen += (0.22 - dot(alb, vec3(0.333))) * 0.7;   // derzde ve oyukta önce birikir: kenarı taşların biçimini izler
#endif
	k *= smoothstep(1.0 - ortu, 1.13 - ortu, desen);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	alb = mix(alb, vec3(0.66, 0.71, 0.78) * (0.93 + 0.12 * desen), k);
#else
	alb = mix(alb, vec3(0.43, 0.49, 0.58) * (0.90 + 0.18 * desen), k);
#endif
	alb *= 1.0 - 0.22 * k * stil_hava.x;   // ay ışığında kar göz almasın, karakter ve büyü öne çıksın
	puruz = mix(puruz, 0.85, k);
	parlak = mix(parlak, 0.25, k);
	return k;
}
