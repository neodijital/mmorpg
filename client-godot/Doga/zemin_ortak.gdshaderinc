// Bölge zemininin (zemin.gdshader) rengi ve maskeleri (piksel başına). Bir maske ya da renk değişecekse burada değiştir.
//
// İçeren dosya önce ZTEX(s, uv) (renk dokusu) ve NTEX(s, uv) (gürültü) makrolarını tanımlar: zemin.gdshader ikisinde de
// texture(s, uv), zemin_uzak.gdshader renkte dokunun en küçük kademesi. KTEX: yamaç kayası (ikisinde de texture).
// Normal haritası gibi yalnız pikselde anlamlı okumalar buraya girmez (vertex'te okunmaz).
//
// Piksel başına doku okuması (zemin, renk dokuları; normaller zemin.gdshader'da): düz zeminde 4-6; yol, omuz ya da meydanda 7; kaya yamacında +1-2.
// Yol ve meydan dokusu yalnız kendi bandında okunur.

#include "res://Doga/arazi_ortak.gdshaderinc"

uniform sampler2D tex_a : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_b : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_path : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_plaza : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
#ifndef KAYA_SUZGEC
#define KAYA_SUZGEC filter_linear_mipmap_anisotropic
#endif
uniform sampler2D tex_rock : source_color, KAYA_SUZGEC, repeat_enable;
uniform float tile_rock = 9.0;
uniform vec3 rock_tint = vec3(1.0);
uniform float rock_amount = 0.0;       // 0: kaya dokusu yok (düz harita)
uniform float rock_height = 22.0;      // bu yükseklikten sonra yamaçlar kayalaşır

uniform float tile_a = 5.0;      // ana dokunun bir karesi kaç metre
uniform float tile_b = 7.0;
uniform float tile_path = 6.0;
uniform float tile_plaza = 4.0;
uniform float b_amount : hint_range(0.0, 1.0) = 0.35;   // ikinci dokunun kapladığı oran
uniform vec3 b_tint = vec3(1.0);                        // ikinci dokunun kendi tonu
uniform vec3 tint = vec3(1.0);                          // bölgenin genel renk tonu
uniform float macro_strength : hint_range(0.0, 0.5) = 0.18;
uniform float plaza_bright = 0.62;
uniform float path_bright = 1.0;
uniform vec3 path_tint = vec3(1.0);                     // yolun kendi ton çarpanı (Nature.Theme.YolTonu)
// Rüzgârın yığdığı ince örtü (Nature.Theme.Ortu): kanyonda açık kum, Kül'de boz kül. Var olan gürültü okumalarından; doku okumaz.
uniform float ortu_guc : hint_range(0.0, 1.0) = 0.0;     // 0: örtü yok
uniform vec3 ortu_ton : source_color = vec3(0.7);
uniform float saturation = 1.0;                         // 1: dokunun kendi rengi, 0: gri

// Yollar: center noktasından geçen kuzey-güney (x = center.x) ve isteğe bağlı doğu-batı (z = center.y) şeritleri.
uniform vec2 path_center = vec2(0.0);
uniform float path_width = 0.0;          // 0: yol yok
uniform float path_ns = 1.0;             // kuzey-güney yolu var mı
uniform float path_ew = 0.0;             // doğu-batı yolu var mı
uniform vec2 path_z_range = vec2(-100000.0, 100000.0);  // kuzey-güney yolunun uzandığı z aralığı
// Yolu enine kesen iki toprak şerit (dünya z'si; yarı eni 3 m). Jungle'ın komşu aşamaları kapıların altındaki bu şeritte
// birleşir (JungleDekor.cs). Yoksa uzakta kalır.
uniform vec2 esik_z = vec2(-100000.0, 100000.0);
// Taht Vadisi (Kale Savaşı, KaleSahnesi.cs): xy kalenin ortası, z kampların ve kulelerin uzaklığı (0: kale yok), w kapı yönü
// (radyan). Üç kapıdan kamplara giden yollar, kampları kulelere bağlayan halka yol, çiğnenmiş kamp ve kule meydanları;
// meydan (plaza) da surların içini dolduran altıgen olur. Kale üç kere kendini tekrarladığı için tek dilim hesaplanır.
uniform vec4 kale = vec4(0.0);
// Elle yontulan arazi (Kızıl Kanyon, Kül Dağları; Yontu.cs): yollar kıvrıldığı için düz çizgiden değil köşe renginden okunur
// (COLOR.g: en yakın yolun ekseni / 32 m, COLOR.b: zemin tonu; ikisi de arazi dosyasından).
uniform float yol_kose = 0.0;            // 1: yol uzaklığı köşeden
uniform vec3 ton_renk : source_color = vec3(0.3, 0.4, 0.2);   // tonun rengi (kanyonda nehir kıyısının otu, külde yanık toprak)
uniform float ton_guc = 0.0;
// Kaya yüzünde kat kat tortul şeritler (Kızıl Kanyon): kızıl, turuncu, krem ve koyu bantlar.
uniform float katman_guc : hint_range(0.0, 1.0) = 0.0;
uniform float path_shoulder = 1.6;       // yolun iki yanındaki toprak/çakıl omzunun genişliği (m); 0: omuz yok
uniform vec3 shoulder_tint = vec3(0.95, 0.88, 0.78);    // omuzun toprağı: ikinci doku (b) bu tonla, yol dokusuyla karışık
// Meydan (şehir): taş döşeme daire.
uniform vec2 plaza_center = vec2(0.0);
uniform float plaza_radius = 0.0;        // 0: meydan yok
// Su birikintileri (bataklık).
uniform float water_amount : hint_range(0.0, 1.0) = 0.0;
// Bataklıkta sığ su: derin gölcüklerin çevresine yayılan, tümseklerin arasında parça parça duran su (0: yok). Yalnız görüntü:
// yürünür, sunucu bilmez. Nature.cs → SigSu aynısını hesaplar (çimen suda bitmez, kıyısında uzar).
uniform float su_sig : hint_range(0.0, 0.5) = 0.0;
uniform vec3 water_color : source_color = vec3(0.07, 0.10, 0.07);
uniform vec3 water_sky : source_color = vec3(0.50, 0.55, 0.52);     // suda yansıyan göğün rengi
uniform vec3 water_algae : source_color = vec3(0.27, 0.31, 0.14);   // su mercimeği
// > 0 ise su değil lav: renk kendi ışığıyla parlar (Kül Dağları) ve bölgenin soluk renginden etkilenmez.
uniform float water_glow = 0.0;
uniform float water_rough = 0.45;   // suyun pürüzlülüğü (0,8 üstünde güneşin sert parlaması görünmez)

struct ZeminOrnek {
	vec3 col;        // doygunluk uygulanmış renk (stil_renk'ten önce)
	float rough;
	float spec;
	float lava;      // lav gölü (water_glow > 0)
	float lava_ic;   // 0..1: lav gölünün kenarından (0) ortasına (1); ortası akkor, kenarı kabuk
	float lava_kiyi; // 0..1: lav gölünün hemen dışındaki ısınmış kıyı (hafif kızıl parıltı)
	float n_small;
	float n_mid;
	float m_kaya;    // 0..1: kaya dokusu
	float m_su;      // 0..1: su ya da lav
	float su_ic;     // 0..1: suyun kenarından (0) ortasına (1)
	float m_yol;     // 0..1: yol şeridi ve iki yanındaki toprak/çakıl omzu (omuz en çok 0,9)
	float m_meydan;  // 0..1: meydan
	// Katman ağırlıkları, renkte karıştıkları sırayla (zemin.gdshader normalleri de aynı oranda karıştırır):
	float w_a2;      // ana dokunun döndürülmüş ikinci örneği (ilki 1 - w_a2)
	float m_b;       // ikinci doku lekesi
	float m_ortu;    // 0..1: rüzgârın yığdığı kum/kül örtüsü (yol, kaya ve suyun altında kalan pay düşülmüş)
	float m_omuz;    // yol omzu (toprak: b ile yol dokusu karışık, üstünde çakıl)
	float m_yolic;   // yolun kendisi
	float islak;     // 0..1: su kıyısındaki ıslak şerit (lavda 0)
	float yanik;     // 0..1: kara kül ve yanık toprak (yontulan külde); üstüne ot rengi sürülmez
	float cakil;     // omuzdaki çakıl serpintisi (yol dokusunun payı)
};

vec2 zemin_rot(vec2 p, float a) {
	float c = cos(a), s = sin(a);
	return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}

// p'nin kalenin tek dilimindeki yeri: x kapı yönünde, y yana (kapı ekseninden ±60 derece).
vec2 kale_dilim(vec2 p) {
	vec2 q = p - kale.xy;
	float a = mod(atan(q.y, q.x) - kale.w + 1.0471976, 2.0943951) - 1.0471976;
	return length(q) * vec2(cos(a), abs(sin(a)));
}

// En yakın kale yolunun ekseni (m). wob: yolun kıvrımı; kapıda ve kampta yol düz gelir. hw: yolun yarı eni.
float kale_yolu(vec2 p, float wob, float hw) {
	vec2 k = kale_dilim(p);
	float R = kale.z;
	wob *= smoothstep(62.0, 95.0, k.x) * (1.0 - smoothstep(R - 50.0, R - 22.0, k.x));
	float d = k.x < R ? abs(k.y + wob) : length(k - vec2(R, 0.0));
	vec2 yon = vec2(-0.5, 0.8660254);                       // kamptan yanındaki kuleye
	vec2 h = k - vec2(R, 0.0);
	float t = clamp(dot(h, yon), 0.0, R);
	d = min(d, length(h - yon * t) + 1.2);
	d = min(d, length(h) - 15.0 + hw);                      // kamp
	d = min(d, length(k - vec2(R * 0.5, R * 0.8660254)) - 10.5 + hw);   // savaş kulesi
	// Kapının önü: gelip gidenin çiğnediği yer yelpaze gibi açılır.
	return min(d, length((k - vec2(63.0, 0.0)) * vec2(1.0, 0.8)) - 9.0 + hw);
}

// Kaya dokusunun yandan yansıtılan payı (0: üstten, 1: yandan) ve yandakinin x yüzü payı. zemin.gdshader normali de bunlarla.
// KAYA_DAR (zemin_uzak): yönler dar bantta karışır, piksellerin çoğu tek okuma yapar; pusun içindeki dağda geçiş seçilmez.
#ifdef KAYA_DAR
const float KAYA_BANT = 0.2;
#else
const float KAYA_BANT = 1.0;
#endif

float kaya_yan(vec3 n) {
	return smoothstep(0.33 - 0.15 * KAYA_BANT, 0.33 + 0.15 * KAYA_BANT, 1.0 - n.y);
}

float kaya_x(vec3 n) {
	return smoothstep(-0.18 * KAYA_BANT, 0.18 * KAYA_BANT, abs(n.x) - abs(n.z));
}

// Kayanın kaydırması (m): aynı karo yamaçta yan yana dizilmiş gibi durmasın diye doku yavaşça bükülür. Okunmuş gürültüden;
// yalnız geniş olanından: küçük gürültü (n_small, ~5 m) kayayı mermer damarı gibi kıvırıyordu.
vec2 kaya_buk(float n_mid, float n_small) {
	return vec2(n_mid - 0.5) * vec2(6.0, -4.0);
}

// Yamaç kayasının bir ölçekteki rengi. yan: kaya_yan. Ağırlığı sıfır olan yön okunmaz (çoğu piksel 1 okuma).
vec3 kaya_renk(vec2 p, float wy, vec3 n, float yan, vec2 buk, float tile) {
	vec3 rc = vec3(0.0);
	if (yan < 0.99) rc = KTEX(tex_rock, (p + buk) / tile).rgb;
	if (yan > 0.01) {
		float wx = kaya_x(n);
		vec3 rs = vec3(0.0);
		if (wx > 0.01) rs += KTEX(tex_rock, (vec2(p.y, wy) + buk) / tile).rgb * wx;
		if (wx < 0.99) rs += KTEX(tex_rock, (vec2(p.x, wy) + buk) / tile).rgb * (1.0 - wx);
		rc = mix(rc, rs, yan);
	}
	return rc;
}

// uzak: kameraya uzaklık (m). Kaya 80-120 m'den ötede dört kat iri döşenir: karo tekrarı kaybolur, dağ iri kütleli görünür.
// kose: köşe renginin g ve b'si (yalnız yol_kose = 1 iken okunur).
ZeminOrnek zemin_ornek(vec2 p, float wy, vec3 wnorm, float uzak, vec2 kose) {
	ZeminOrnek z;
	float nBig = NTEX(noise_tex, p * 0.0035).r;           // ~285 m'lik lekeler
	float nMid = NTEX(noise_tex, p * 0.013 + 0.31).r;     // ~75 m
	float nSmall = NTEX(noise_tex, p * 0.06 + 0.77).r;    // ~16 m
	z.n_small = nSmall;
	z.n_mid = nMid;
	z.m_kaya = 0.0;
	z.m_su = 0.0;
	z.su_ic = 0.0;
	z.m_yol = 0.0;
	z.m_meydan = 0.0;
	z.lava_ic = 0.0;
	z.lava_kiyi = 0.0;
	z.m_b = 0.0;
	z.m_omuz = 0.0;
	z.m_ortu = 0.0;
	z.m_yolic = 0.0;
	z.cakil = 0.0;
	z.yanik = 0.0;
	z.islak = 0.0;

	// Kayanın payı önce: yamacı tamamen örttüğü yerde alttaki çimen/toprak dokuları hiç okunmaz.
	float mr = 0.0;
	if (rock_amount > 0.0) {
		float steep = 1.0 - smoothstep(0.62, 0.86, wnorm.y);
		float high = smoothstep(rock_height, rock_height + 18.0, wy + (nMid - 0.5) * 10.0) * (1.0 - smoothstep(0.95, 1.0, wnorm.y) * 0.4);
		mr = clamp(max(steep, high * 0.85) * rock_amount, 0.0, 1.0);
		mr = smoothstep(0.25, 0.75, mr + (nSmall - 0.5) * 0.3);
	}
	bool ustu = mr < 0.999;   // kayanın altı görünüyor

	// Ana doku: iki farklı açı/ölçekte okuyup karıştır (tekrar deseni kaybolur).
	// Ağırlığı sıfır olan örnek okunmaz (0,3'ün altında ve 0,7'nin üstünde tek okuma).
	z.w_a2 = smoothstep(0.3, 0.7, nMid);
	vec3 col = vec3(0.0);
	if (ustu && z.w_a2 < 0.999) col = ZTEX(tex_a, p / tile_a).rgb * (1.0 - z.w_a2);
	if (ustu && z.w_a2 > 0.001) col += ZTEX(tex_a, zemin_rot(p, 0.9) / (tile_a * 1.37) + 0.5).rgb * z.w_a2;

	// İkinci doku lekeleri.
	// Lekeye uzak yerde (parlaklık farkı 0,16'yı aşamaz) ve yolun omzu dışında ikinci doku hiç okunmaz.
	float leke = nBig * 0.65 + nSmall * 0.35;
	vec3 b = vec3(0.0);
	bool bOku = ustu && leke > 1.0 - b_amount - 0.21;
	if (bOku) b = ZTEX(tex_b, zemin_rot(p, -0.5) / tile_b).rgb * b_tint;
	// Kenar dokuların parlaklığına göre kırpılır: b'nin taşı/yaprağı çimenin arasından çıkar, bulanık geçiş kalmaz.
	float mb = bOku ? smoothstep(1.0 - b_amount - 0.05, 1.0 - b_amount + 0.05, leke + (luma(b) - luma(col)) * 0.16) : 0.0;
	col = mix(col, b, mb);
	z.m_b = mb;

	// Büyük ölçekli parlaklık/ton farkı.
	col *= tint * (1.0 + (nBig - 0.5) * 2.0 * macro_strength);

	// Zemin tonu: lekenin kenarı dokunun parlaklığına göre kırpılır (ot taşların arasından çıkar).
	float ton = 0.0;
	if (ton_guc > 0.0 && ustu) {
		float tl = luma(col);
		ton = smoothstep(0.30, 0.62, kose.y + (nSmall - 0.5) * 0.45 + (vnoise(p * 0.8) - 0.5) * 0.35 - (tl - 0.2) * 0.4);
		col = mix(col, ton_renk * (0.45 + tl * 2.2) * (0.85 + 0.3 * nMid), ton * ton_guc);
		if (water_glow > 0.0) z.yanik = ton;
	}

	// Örtü: ~75 m'lik yığınlar, kenarı dokunun çukurlarına dolarak biter (taşların tepesi açıkta kalır).
	if (ustu && ortu_guc > 0.0) {
		float l = luma(col);
		float o = nMid * 0.55 + (1.0 - nBig) * 0.27 + nSmall * 0.18;
		float mo = smoothstep(0.51, 0.63, o - (l - luma(ortu_ton) * 0.6) * 0.35) * ortu_guc * (1.0 - ton);
		vec3 ton = ortu_ton * (0.80 + 0.30 * nSmall);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		ton *= 0.86;   // OpenGL çizicide renk sRGB karışır, örtü soluk kalıyordu
#endif
		col = mix(col, ton * (0.72 + 0.28 * clamp(l / max(luma(ortu_ton) * 0.6, 0.02), 0.4, 1.6)), mo);
		z.m_ortu = mo;
	}

	float rough = 1.0;
	float spec = 0.1;

	// Kaya: dik yamaç (normal yukarı bakmıyor) ve dağın yüksek yerleri. Dik yüzde dokuyu yandan yansıt.
	if (rock_amount > 0.0) {
		z.m_kaya = mr;
		if (mr > 0.001) {
			// Dik yüzde yandan yansıtma. 45 dereceye bakan yüzde iki yan (x ve z) karışır: tek yandan yansıtınca doku
			// çizgi çizgi uzuyor, yan değişince dikiş görünüyordu. Ağırlığı sıfır olan yön okunmaz (çoğu piksel 1 okuma).
			float yan = kaya_yan(wnorm);
			vec2 buk = kaya_buk(nMid, nSmall);
			float iri = smoothstep(80.0, 120.0, uzak);   // iki ölçek yalnız bu geçişte birlikte okunur
			vec3 rc = vec3(0.0);
			if (iri < 0.99) rc = kaya_renk(p, wy, wnorm, yan, buk, tile_rock) * (1.0 - iri);
			if (iri > 0.01) rc += kaya_renk(p, wy, wnorm, yan, buk * 2.0, tile_rock * 4.3) * iri;
			// Katman ve leke: yamaç boyunca yatay şeritler ve oluklarda koyulaşan kaya (doku okumadan).
			float serit = vnoise(vec2(wy * 0.22 + nMid * 5.0, (p.x + p.y) * 0.012));
			rc *= rock_tint * (0.72 + 0.34 * serit + 0.24 * nSmall);
			if (katman_guc > 0.0) {
				// Tortul katlar: kot boyunca değişen kalınlıkta bantlar, harita boyunca hafifçe dalgalanır.
				float ky = wy + (nMid - 0.5) * 5.0 + (nBig - 0.5) * 6.0 + (nSmall - 0.5) * 0.9;
				float k1 = vnoise(vec2(ky * 0.42, 3.5)), k2 = vnoise(vec2(ky * 1.35, 11.5));
				vec3 kat = mix(vec3(1.18, 0.70, 0.52), vec3(1.30, 1.02, 0.74), smoothstep(0.42, 0.62, k1));
				kat = mix(kat, vec3(1.50, 1.32, 1.08), smoothstep(0.66, 0.80, k2) * 0.75);
				kat = mix(kat, vec3(0.72, 0.44, 0.38), smoothstep(0.70, 0.86, 1.0 - k2) * 0.8);
				rc *= mix(vec3(1.0), kat, katman_guc);
			}
			col = mix(col, rc, mr);
		}
	}

	// Dağ yüzü: su, yol ve meydan 3 m'den yukarıdaki çıplak kayaya çıkmaz, hesaplanmaz (lav çıkar: yanardağ).
	if (!ustu && (wy > 3.0 || yol_kose > 0.5) && water_glow <= 0.0 && distance(p, plaza_center) > plaza_radius * 1.2 + 3.0) {
		z.col = mix(vec3(luma(col)), col, saturation);
		z.rough = rough;
		z.spec = spec;
		z.lava = 0.0;
		return z;
	}

	// Su birikintileri (sadece çukurlarda ve düzlükte). water_glow > 0 ise lav gölü.
	float lava = 0.0;
	if (water_amount > 0.0) {
		float w = nBig * 0.55 + nMid * 0.45 - clamp(wy, -2.5, 3.0) * 0.12;
		// Suyun kıyısı girintili (~1,5 ve ~0,4 m): bulanık leke gibi durmasın. Sunucunun payı (suEsik) bu farkı karşılar.
		if (water_glow <= 0.0) w += (vnoise(p * 0.7 + 2.0) * 0.65 + vnoise(p * 2.7) * 0.35 - 0.5) * 0.024;
		// Lav (Kül Dağları): gürültü dokusu yerine hesapla üretilen pürüzsüz gürültü (vnoise; ~80, ~33 ve ~9 m). Doku 8 bit
		// olduğu için lavın keskin kenarında basamaklar kare kare görünüyordu; bu alan kayan noktalı, basamaksız. Çukura
		// az bağlı: göller vadiye/yola dizilmez. Nature.cs LavAlani aynısını hesaplar (lavın içine süs konmasın).
		// İlk katman eşiğe (kıyı şeridiyle) yetişemiyorsa öbür ikisi hesaplanmaz: Kül zemininin çoğunda tek vnoise.
		if (water_glow > 0.0) {
			w = vnoise(p * 0.012) * 0.6 - clamp(wy, -2.5, 3.0) * 0.04;
			if (w + 0.4 > 1.0 - water_amount - 0.03) {
				w += vnoise(p * 0.03 + 3.1) * 0.28 + vnoise(p * 0.11 + 5.3) * 0.12;
				// Kıyıyı girintili çıkıntılı yapan ince katman (~2 m, ±0,015): göller yuvarlak leke gibi durmasın.
				// Sunucu (lav.go) ve Nature.cs bunu hesaplamaz; payları (lavEsik 0,04, süs 0,08) bu farkı karşılar.
				w += (vnoise(p * 0.45 + 11.0) - 0.5) * 0.03;
			}
		}
		// Lav yolun dibine dizilmesin: yol vadide kaldığı için gölcükler yol boyunca sıralanıyordu. Yola yaklaştıkça
		// eşik yükselir, gölcük kendi kenarıyla küçülüp kaybolur (kesik görünmez). Yol mesafesi aşağıdaki yol bloğuyla aynı.
		if (water_glow > 0.0 && path_width > 0.0) {
			float wob = (nMid - 0.5) * 6.0;
			float d = 1e6;
			if (path_ns > 0.5 && p.y > path_z_range.x && p.y < path_z_range.y) d = min(d, abs(p.x - path_center.x + wob));
			if (path_ew > 0.5) d = min(d, abs(p.y - path_center.y + wob));
			w -= (1.0 - smoothstep(path_width * 0.5 + 3.0, path_width * 0.5 + 12.0, d)) * 0.2;
		}
		// Lavın kenarı dar ve net (soğumuş kabuk çizgisi); su kenarı eskisi gibi yumuşak.
		// Lavda bant ekrandaki değişime göre (fwidth): küçük gölde gürültü tepesi yassı olduğundan sabit bant bütün gölü
		// yarı saydam, bulanık bir lekeye çeviriyordu (21.12.2026). Böyle kenar her gölde 1-2 piksel net.
		float bant = water_glow > 0.0 ? max(fwidth(w) * 1.5, 0.0015) : 0.014;
		float mw = smoothstep(1.0 - water_amount, 1.0 - water_amount + bant, w);
		float sig = 0.0, sigKiyi = 0.0;
		if (su_sig > 0.0) {
			float s = w + (vnoise(p * 0.13 + 9.0) * 0.6 + vnoise(p * 0.41 + 4.0) * 0.4 - 0.5) * 0.45 - (1.0 - water_amount - su_sig);
			s -= (1.0 - smoothstep(0.86, 0.97, wnorm.y)) * 0.5;   // yamaçta durmaz
			sig = smoothstep(0.0, 0.03, s);
			sigKiyi = smoothstep(-0.10, 0.0, s);
			mw = max(mw, sig);
		}
		float shore = smoothstep(1.0 - water_amount - (water_glow > 0.0 ? 0.03 : 0.07), 1.0 - water_amount, w);
		z.m_su = mw;
		if (water_glow <= 0.0) {
			z.su_ic = smoothstep(1.0 - water_amount, 1.0 - water_amount + 0.10, w);
			// Islak kıyı: suyun dışında geniş, dalgalı bir şerit; çukur (koyu) yerler daha ıslak.
			float isl = smoothstep(1.0 - water_amount - 0.11, 1.0 - water_amount - 0.01, w - (luma(col) - 0.25) * 0.05);
			isl = max(isl, sigKiyi);
			z.islak = isl * (1.0 - z.m_kaya);
			shore = max(shore, isl * 0.8);
		}
		col *= 1.0 - shore * 0.45;                        // ıslak, koyu kenar
		// Lavın kendi rengi (kabuk, akkor) zemin.gdshader'da; burada kıyıdaki ara piksel turuncu çizgi olmasın diye kara kabuk.
		col = mix(col, water_glow > 0.0 ? vec3(0.03, 0.026, 0.024) : water_color * (0.9 + nSmall * 0.2), mw);
		if (water_glow > 0.0) {
			lava = mw;
			z.lava_ic = smoothstep(1.0 - water_amount, 1.0 - water_amount + 0.07, w);
			z.lava_kiyi = shore * (1.0 - mw);
		}
		rough = mix(rough, water_rough, mw * mw);
		spec = mix(spec, 0.15, mw * mw);
	}

	// Yontulan külde lavın çevresi: kızıl parıltı ve ısınmış toprak (lavın kendisi ayrı örgü, Doga/lav.gdshader).
	if (yol_kose > 0.5 && water_glow > 0.0) z.lava_kiyi = smoothstep(0.55, 1.0, kose.y) * (0.6 + 0.4 * nSmall) * (1.0 - 0.75 * z.m_kaya);

	// Yollar: kenarları kırpık, hafifçe kıvrılan şerit; iki yanında toprak/çakıl omzu. Kenar, yol dokusunun
	// parlaklığı ve hesapla üretilen ince gürültüyle (vnoise, doku okumadan) dağılır: çimen yola çizgiyle değmez.
	if (path_width > 0.0) {
		float wob = (nMid - 0.5) * 6.0;
		float d = 1e6;
		if (path_ns > 0.5 && p.y > path_z_range.x && p.y < path_z_range.y) d = min(d, abs(p.x - path_center.x + wob));
		if (path_ew > 0.5) d = min(d, abs(p.y - path_center.y + wob));
		if (yol_kose > 0.5) d = max(kose.x * 32.0 - 0.6, 0.0) + (nSmall - 0.5) * 0.8 + z.m_kaya * 9.0;
		if (kale.z > 0.0) d = min(d, kale_yolu(p, wob, path_width * 0.5));
		// Kayaya tırmanmaz: dik yamaçta şerit biter.
		d = min(d, min(abs(p.y - esik_z.x), abs(p.y - esik_z.y)) - 3.0 + path_width * 0.5 + z.m_kaya * 8.0);
		// Kenarı dağıtan ince gürültü (~1,5 m ve ~0,4 m).
		float fn = vnoise(p * 0.7) * 0.6 + vnoise(p * 2.6 + 17.0) * 0.4;
		float hw = path_width * 0.5;
		float dd = d - (nSmall - 0.5) * 1.6 - (fn - 0.5) * 1.4;
		// Yol dokusu yalnız yolda ve omuzda okunur (bant dışında bütün harita 1 okuma kazanır).
		if (dd < hw + path_shoulder + 0.8) {
			if (!bOku) b = ZTEX(tex_b, zemin_rot(p, -0.5) / tile_b).rgb * b_tint;   // omuzun toprağı
			vec3 pt = ZTEX(tex_path, p / tile_path).rgb;
			float pl = luma(pt);
			// Yolun kendisi: kenarda dokunun açık taşları dışarı taşar, koyu yerleri çimene/toprağa karışır.
			float mp = 1.0 - smoothstep(hw - 0.45, hw + 0.45, dd - (pl - 0.4) * 1.3);
			// Omuz: ikinci dokunun (b) toprağı yol dokusuyla karışık, üstünde çakıl serpintisi; dış kenarı gürültüyle dağılır.
			float ms = 0.0;
			if (path_shoulder > 0.0)
				ms = (1.0 - smoothstep(hw + path_shoulder * 0.2, hw + path_shoulder + 0.9, dd + (fn - 0.5) * 1.4)) * 0.9;
			float gravel = smoothstep(0.55, 0.8, vnoise(p * 5.5 + 3.0) * 0.6 + pl * 0.6) * (1.0 - smoothstep(hw, hw + path_shoulder, dd));
			vec3 dirt = mix(b * shoulder_tint, pt, 0.35) * tint * (0.88 + fn * 0.24);
			vec3 sc = mix(dirt, pt * tint * path_bright, gravel * 0.85);
			col = mix(col, sc, ms);
			col = mix(col, pt * tint * path_bright * path_tint, mp);
			float mAll = max(mp, ms);
			z.m_yol = mAll;
			z.m_omuz = ms;
			z.m_yolic = mp;
			z.cakil = gravel * 0.85;
			lava *= 1.0 - mAll;                                // yol lavın üstünden geçer
			z.lava_kiyi *= 1.0 - mAll;
			z.islak *= 1.0 - mAll * 0.7;
			rough = mix(rough, 1.0, mAll);
			spec = mix(spec, 0.1, mAll);
		}
	}

	// Meydan.
	if (plaza_radius > 0.0) {
		float d = distance(p, plaza_center);
		if (kale.z > 0.0) {   // altıgen avlu
			vec2 k = kale_dilim(p);
			d = max(k.x, k.x * 0.5 + k.y * 0.8660254);
		}
		d += (nSmall - 0.5) * 3.0;
		float mq = 1.0 - smoothstep(plaza_radius - 1.0, plaza_radius + 0.5, d);
		z.m_meydan = mq;
		if (mq > 0.0) {   // meydan dokusu yalnız meydanda okunur
			col = mix(col, ZTEX(tex_plaza, p / tile_plaza).rgb * plaza_bright, mq);
			lava *= 1.0 - mq;
			z.lava_kiyi *= 1.0 - mq;
			z.islak *= 1.0 - mq;
			rough = mix(rough, 0.9, mq);
		}
	}

	z.col = mix(vec3(dot(col, vec3(0.299, 0.587, 0.114))), col, saturation);
	z.m_ortu *= (1.0 - z.m_kaya) * (1.0 - z.m_su) * (1.0 - z.m_yol) * (1.0 - z.m_meydan);
	z.rough = rough;
	z.spec = spec;
	z.lava = lava;
	return z;
}
