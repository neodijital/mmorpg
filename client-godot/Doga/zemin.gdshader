// Bölge zemini (arazi): dik yamaçlarda ve dağların yükseklerinde kaya dokusu; ana doku + lekeler halinde ikinci doku + yol/meydan dokusu (+ bataklıkta su birikintileri).
// Dokular dünya koordinatıyla (metre) döşenir; tekrar eden desen, aynı dokunun döndürülmüş ikinci
// örneğiyle ve büyük ölçekli parlaklık farkıyla gizlenir. Yolun iki yanında toprak/çakıl omzu.
// Renk ve maskeler Doga/zemin_ortak.gdshaderinc'te.
// Telefon için piksel başına doku okuması (renk): düz zeminde 4-6; yol, omuz ya da meydanda 7; kaya yamacında +1-2.
// Normal + pürüzlülük haritaları (Doga/Zemin/<ad>_nor.jpg) yalnız Orta ve Yüksek kademede ve kameraya 45 m'den
// yakın zeminde okunur (Doga/arazi_ortak.gdshaderinc → zemin_normal). Her katmanın (ana a, ikinci b, kaya, yol, meydan)
// normali, rengiyle aynı oranda karışır; ağırlığı sıfır olan katmanın _nor dokusu okunmaz. Düz çimende +1 (ana dokunun
// iki örneği karışırken +2), b lekesinde +1, yol/omuzda +1-2, meydanda +1, kayada +1. Düşük'te hiç okunmaz.
// Işık: ortak (Stil/toon_ortak.gdshaderinc).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#define TOON_BULUT
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) texture(s, uv)
#define NTEX(s, uv) texture(s, uv)
#define KTEX(s, uv) texture(s, uv)
#include "res://Doga/zemin_ortak.gdshaderinc"

// Paketli dokular: rg = OpenGL yönlü normal (x, y), b = pürüzlülük (Nature.cs verir; yoksa varsayılan düz normal,
// pürüzlülük 1). Normal haritası olarak değil, RGB olarak sıkıştırılır (normal_map=2): RG sıkıştırması b'yi atardı.
// Örnekleyici sayısı: OpenGL (Compatibility) yedeğinde üstteki 12 doku birimi motorun; bu gölgelendirici 11 kullanır.
// ZEMIN_SADE (Scripts/World/ZeminSade.cs ekler): kabartma dokuları, su yansıması ve lav plakaları derlenmez.
#ifndef ZEMIN_SADE
uniform sampler2D tex_a_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_b_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_path_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_plaza_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float normal_strength = 1.5;
// Dokunun pürüzlülüğü bu alt sınırdan 1'e sıkıştırılır: toon ışığının sert parlaması (Stil/toon_ortak, ROUGHNESS < 0,8)
// ham değerle (ör. rocky_trail 0,5-0,75) kuru çakılı ıslak gibi pırıl pırıl yapıyordu; yalnız en pürüzsüz yerler hafif parlar.
uniform float rough_min = 0.6;

// Üstten döşenen paketli dokunun okuması: xy = dünyadaki (x, z) eğimi, z = pürüzlülük. ang: uv'nin dönüş açısı
// (zemin_rot(p, ang)); eğim geri döndürülür ki kabartı dünyada doğru yöne baksın.
vec3 zn_ust(sampler2D s, vec2 uv, float ang) {
	vec4 t = texture(s, uv);
	vec2 g = zemin_rot(vec2(t.x * 2.0 - 1.0, 1.0 - t.y * 2.0), -ang);
	return vec3(g, t.b);
}

global uniform vec4 stil_adim;   // suda yürüyen karakterin halkaları (YapayIsik.cs): xy yeri, z gücü, w dalganın evresi

// Nilüfer yaprakları: hücre başına bir yaprak, bir yanı yarık yuvarlak; altıda birinin ortasında çiçek. Dönen: rgb renk, a örtü.
vec4 nilufer(vec2 p) {
	vec2 g = floor(p / 0.95), f = p / 0.95 - g;
	vec2 c = mod(g, 289.0);
	float h1 = hash12(c), h2 = hash12(c + 31.0), h3 = hash12(c + 73.0);
	float r = mix(0.20, 0.40, h3);
	vec2 d = f - mix(vec2(r), vec2(1.0 - r), vec2(h1, h2));
	float u = length(d) / r, a = atan(d.y, d.x) + h1 * 6.2832;
	a = abs(mod(a, 6.2832) - 3.14159);                      // 0: yarık
	float k = (1.0 - smoothstep(0.93, 1.0, u)) * smoothstep(0.10, 0.16, a + (1.0 - u) * 0.06);
	vec3 renk = mix(vec3(0.075, 0.135, 0.040), vec3(0.15, 0.19, 0.055), h2);
	renk *= 0.80 + 0.35 * u + 0.16 * smoothstep(0.6, 1.0, cos(a * 11.0)) * u;   // damarlar, kenara doğru açılan yeşil
	renk = mix(renk, vec3(0.16, 0.085, 0.045), 0.6 * smoothstep(0.86, 0.95, u));  // kızıl kenar
	float cic = step(0.84, h1) * (1.0 - smoothstep(0.30, 0.36, u + 0.07 * cos(a * 8.0)));
	renk = mix(renk, mix(vec3(0.75, 0.55, 0.12), vec3(0.72, 0.42, 0.52), smoothstep(0.08, 0.16, u)), cic);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	renk = pow(renk, vec3(1.0 / 2.2));   // OpenGL'de renk sRGB yazılır
#endif
	return vec4(renk, max(k, cic) * step(0.35, fract(h1 * 7.3 + h3)));
}

// Eğimden dünya normali (taban: yüzeyin kendi normali).
vec3 zn_dunya(vec2 g, vec3 base, float k) {
	return normalize(base + vec3(g.x, 0.0, g.y) * k);
}

#endif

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
	float uzak = distance(vec3(wpos.x, wy, wpos.y), CAMERA_POSITION_WORLD);
	ZeminOrnek z = zemin_ornek(wpos, wy, wnorm, uzak, COLOR.gb);
	ALBEDO = stil_renk(z.col) * mix(1.0, 0.45 + 0.55 * COLOR.r, z.m_kaya);   // oluk dibi koyu (DagBicimi.cs)
	ALBEDO = cimen_boya(ALBEDO, (1.0 - z.yanik) * (1.0 - 0.6 * z.m_b) * (1.0 - z.m_kaya) * (1.0 - z.m_su) * (1.0 - z.m_yol) * (1.0 - z.m_meydan),
		z.n_mid, z.n_small, uzak);
	ROUGHNESS = z.rough;
	SPECULAR = z.spec;
#ifndef ZEMIN_SADE
	// Normal + pürüzlülük: yalnız Orta/Yüksek'te yakında (kN > 0). Katmanlar renkteki sırayla ve aynı ağırlıkla karışır
	// (zemin_ortak: a1/a2 → b → kaya → su → yol omzu → yol → meydan). Sonradan tamamen örtülen katman okunmaz.
	float kN = zemin_normal_yakin(vec3(wpos.x, wy, wpos.y), CAMERA_POSITION_WORLD);
	if (kN > 0.0) {
		float k = normal_strength * kN;
		// Her katmanın üstünde kalan pay (sonraki katmanlar örtmeden).
		float ustYol = (1.0 - z.m_yolic) * (1.0 - z.m_meydan);
		float ustSu = (1.0 - z.m_su) * (1.0 - z.m_omuz) * ustYol;
		float ustKaya = (1.0 - z.m_kaya) * ustSu;
		vec3 N = wnorm;
		float r = 1.0;
		if ((1.0 - z.m_b) * ustKaya > 0.01) {
			vec3 g = vec3(0.0, 0.0, 1.0);
			if (z.w_a2 < 0.99) g = zn_ust(tex_a_n, wpos / tile_a, 0.0);
			if (z.w_a2 > 0.01) g = mix(g, zn_ust(tex_a_n, zemin_rot(wpos, 0.9) / (tile_a * 1.37) + 0.5, 0.9), z.w_a2);
			N = zn_dunya(g.xy, wnorm, k);
			r = g.z;
		}
		// b: lekelerde ve yol omzunun toprağında.
		vec3 gb = vec3(0.0, 0.0, 1.0);
		if (z.m_b * ustKaya > 0.01 || z.m_omuz * ustYol > 0.01)
			gb = zn_ust(tex_b_n, zemin_rot(wpos, -0.5) / tile_b, -0.5);
		N = mix(N, zn_dunya(gb.xy, wnorm, k), z.m_b);
		r = mix(r, gb.z, z.m_b);
		if (z.m_kaya * ustSu > 0.01) {
			// Kaya: baskın yansıtmanın normali (düzde üstten, dikte yandan; zemin_ortak'taki kaya rengiyle aynı uv).
			vec2 uvSide = abs(wnorm.x) > abs(wnorm.z) ? vec2(wpos.y, wy) : vec2(wpos.x, wy);
			bool side = kaya_yan(wnorm) > 0.5;
			vec4 rt = texture(tex_rock_n, ((side ? uvSide : wpos) + kaya_buk(z.n_mid, z.n_small)) / tile_rock);
			vec3 rn = nrm_unpack(rt);
			vec3 rN = side ? normalize(wnorm + (abs(wnorm.x) > abs(wnorm.z) ? vec3(0.0, rn.y, rn.x) : vec3(rn.x, rn.y, 0.0)) * k)
			               : nrm_top(rn, wnorm, k);
			N = mix(N, rN, z.m_kaya);
			r = mix(r, rt.b, z.m_kaya);
		}
		// Kum/kül örtüsü: alttaki kabartı yumuşar, üstünde rüzgârın bıraktığı ince dalgalar (~45 cm, hesapla).
		if (z.m_ortu > 0.02) {
			float d = cos(dot(wpos, vec2(11.2, 8.4)) + z.n_small * 11.0) * 0.20 * kN;
			N = mix(N, normalize(mix(wnorm, N, 0.45) + vec3(0.80 * d, 0.0, 0.60 * d)), z.m_ortu);
		}
		// Oyuk koyuluğu: kabartının güneşe değil göğe de kapalı kalan dik kenarları biraz koyulaşır (doku okumadan).
		ALBEDO *= 1.0 - 0.38 * kN * smoothstep(0.10, 0.75, length(N - wnorm)) * (1.0 - z.m_su);
		// Su ve lav düz (kendi pürüzlülüğü zemin_ortak'ta).
		N = mix(N, wnorm, z.m_su);
		r = mix(r, z.rough, z.m_su);
		if ((z.m_omuz + z.m_yolic) * (1.0 - z.m_meydan) > 0.01) {
			vec3 gp = zn_ust(tex_path_n, wpos / tile_path, 0.0);
			// Omuz: b toprağı yol dokusuyla karışık (0,35), üstünde çakıl; renkteki karışımın aynısı.
			vec3 gs = mix(mix(gb, gp, 0.35), gp, z.cakil);
			N = mix(N, zn_dunya(gs.xy, wnorm, k), z.m_omuz);
			r = mix(r, gs.z, z.m_omuz);
			N = mix(N, zn_dunya(gp.xy, wnorm, k), z.m_yolic);
			r = mix(r, gp.z, z.m_yolic);
		}
		if (z.m_meydan > 0.01) {
			vec3 gq = zn_ust(tex_plaza_n, wpos / tile_plaza, 0.0);
			N = mix(N, zn_dunya(gq.xy, wnorm, k), z.m_meydan);
			r = mix(r, gq.z, z.m_meydan);
		}
		NORMAL = normalize((VIEW_MATRIX * vec4(normalize(N), 0.0)).xyz);
		r = mix(r, mix(rough_min, 1.0, r), 1.0 - z.m_su);   // su/lavın kendi pürüzlülüğü sıkıştırılmaz
		ROUGHNESS = mix(z.rough, r, kN);
	} else
#endif
	if (z.m_ortu > 0.02) {
		// Düşük kademe (kabartma yok) ve uzak: kumun dalgası renkte hafif bir gölge olarak görünür.
		float u = 1.0 - smoothstep(10.0, 34.0, distance(vec3(wpos.x, wy, wpos.y), CAMERA_POSITION_WORLD));
		ALBEDO *= 1.0 + 0.09 * u * z.m_ortu * cos(dot(wpos, vec2(11.2, 8.4)) + z.n_small * 11.0);
	}
	// Islak yer (su kıyısı) ve su: gök yansır (motorun kendi yansıması, pürüzlülükten). Islaklık kabartıyı biraz düzler.
	if (z.islak > 0.0) {
		ROUGHNESS = mix(ROUGHNESS, 0.60, z.islak);
		SPECULAR = mix(SPECULAR, 0.05, z.islak);   // 0,5 ve 0,15 alçak güneşe karşı bakınca çamuru bembeyaz yakıyordu
	}
	if (z.m_su > 0.0 && water_glow <= 0.0) {
#ifdef ZEMIN_SADE
		// Sade su: alçak bakışta göğün rengi ve iri bulut lekeleri, kıyıda su mercimeği; nilüfer ve kıpırtı yok.
		vec3 bak = normalize(vec3(wpos.x, wy, wpos.y) - CAMERA_POSITION_WORLD);
		float fres = 0.12 + 0.70 * pow(1.0 - clamp(-bak.y, 0.0, 1.0), 3.0);
		float tane = vnoise(wpos * 24.0) * 0.6 + vnoise(wpos * 11.0) * 0.4;
		float mer = smoothstep(0.60, 0.625, vnoise(wpos * 0.28 + 4.0) * 0.62 + vnoise(wpos * 1.1 + 9.0) * 0.26 + tane * 0.12 + (1.0 - z.su_ic) * 0.12) * z.m_su;
		float ayna = z.m_su * (1.0 - mer);
		ALBEDO = mix(ALBEDO, stil_renk(water_algae) * (0.55 + 0.75 * tane), mer * 0.92);
		ALBEDO *= 1.0 - fres * ayna;
		EMISSION += water_sky * (0.62 + 0.6 * vnoise(wpos * vec2(0.16, 0.10) + TIME * 0.05)) * fres * ayna * gok_yansi();
		ROUGHNESS = mix(ROUGHNESS, 0.5, z.m_su);
		SPECULAR = mix(SPECULAR, 0.13, z.m_su);
#else
		// Durgun bataklık suyu (hesapla; doku okuması artmaz): hafif kıpırtı, göğün rengi ve bulutları yüzeyde yansır
		// (alçak bakışta çok, tepeden az), kıyıya yakın yerlerde yeşil su mercimeği yüzer.
		float t = TIME * 0.35;
		vec2 q1 = wpos * 0.9 + vec2(t, t * 0.6), q2 = wpos * 2.3 - vec2(t * 0.8, -t);
		float o = vnoise(q1) + vnoise(q2) * 0.5;
		vec2 e = vec2(vnoise(q1 + vec2(0.15, 0.0)) + vnoise(q2 + vec2(0.35, 0.0)) * 0.5 - o,
		              vnoise(q1 + vec2(0.0, 0.15)) + vnoise(q2 + vec2(0.0, 0.35)) * 0.5 - o);
		float halka = 0.0;
		if (stil_adim.z > 0.0) {
			vec2 ay = wpos - stil_adim.xy;
			float u = length(ay);
			if (u < 4.5) {
				halka = cos(u * 8.5 - stil_adim.w) * stil_adim.z * smoothstep(0.05, 0.35, u) * (1.0 - smoothstep(0.6, 4.5, u));
				e += ay / max(u, 0.01) * halka * 0.9;
			}
		}
		vec3 sW = normalize(vec3(-e.x * 0.22, 1.0, -e.y * 0.22));
		vec3 bak = normalize(vec3(wpos.x, wy, wpos.y) - CAMERA_POSITION_WORLD);
		vec3 yan = reflect(bak, sW);
		float bulut = smoothstep(0.35, 0.75, vnoise(yan.xz / max(yan.y, 0.12) * 1.3 + 7.0) * 0.7 + vnoise(yan.xz / max(yan.y, 0.12) * 3.7) * 0.3);
		float fres = 0.10 + 0.75 * pow(1.0 - clamp(-dot(bak, sW), 0.0, 1.0), 3.0);
		// Su mercimeği: iri adacıklar, kenarı ince taneli; kıyıda sık, ortada seyrek.
		float tane = vnoise(wpos * 24.0) * 0.6 + vnoise(wpos * 11.0) * 0.4;
		float ada = vnoise(wpos * 0.28 + 4.0) * 0.62 + vnoise(wpos * 1.1 + 9.0) * 0.26 + tane * 0.12;
		float mer = smoothstep(0.60, 0.625, ada + (1.0 - z.su_ic) * 0.12) * z.m_su;
		float ayna = z.m_su * (1.0 - mer);
		ALBEDO = mix(ALBEDO, stil_renk(water_algae) * (0.55 + 0.75 * tane), mer * 0.92);
		ALBEDO *= 1.0 - fres * ayna;
		// Nilüferler: suyun öbek öbek yerlerinde, yalnız yakında (uzakta bir pikselden küçük).
		if (su_sig > 0.0 && uzak < 34.0) {
			float ob = smoothstep(0.52, 0.60, vnoise(wpos * 0.16 + 21.0)) * smoothstep(0.8, 1.0, z.m_su) * (1.0 - smoothstep(24.0, 34.0, uzak));
			if (ob > 0.0) {
				vec4 nl = nilufer(wpos + sW.xz * 0.15);
				ALBEDO = mix(ALBEDO, stil_renk(nl.rgb), nl.a * ob);
				ayna *= 1.0 - nl.a * ob * 0.92;
			}
		}
		EMISSION += water_sky * ((0.72 + 0.42 * bulut) * fres + 0.28 * max(halka, 0.0) * max(halka, 0.0)) * ayna * gok_yansi();
		vec3 sN = normalize((VIEW_MATRIX * vec4(sW, 0.0)).xyz);
		NORMAL = normalize(mix(NORMAL, sN, z.m_su));
		ROUGHNESS = mix(ROUGHNESS, mix(0.42, 0.9, mer), z.m_su);
		SPECULAR = mix(SPECULAR, 0.13, z.m_su);   // daha parlağı alçak güneşte gölü bembeyaz yakıyor
#endif
	}
	float birikinti = islat(ALBEDO, ROUGHNESS, SPECULAR, z.n_mid * 0.6 + z.n_small * 0.4 + 0.10 * (z.m_yol + z.m_meydan), wnorm.y * (1.0 - z.m_su) * (1.0 - z.lava));
	birikinti = max(birikinti, 0.8 * kar_yer(ALBEDO, ROUGHNESS, SPECULAR, z.n_mid * 0.55 + z.n_small * 0.45, 0.72 - 0.22 * (z.m_yol + z.m_meydan), wnorm.y * (1.0 - z.m_su) * (1.0 - z.lava)));
	if (birikinti > 0.0) NORMAL = normalize(mix(NORMAL, (VIEW_MATRIX * vec4(wnorm, 0.0)).xyz, birikinti * 0.92));
	if (z.lava > 0.0) {
		// Lav (21.12.2026, Yavuz: "çok parlak ve yapay"): yüzeyin çoğu soğumuş kara bazalt kabuk. Kabuk plakalara
		// bölünmüş (hücre gürültüsü, ~2 m), plakaların arasındaki çatlaklardan kızıl-turuncu akkor sızar; gölün ortasında
		// kabuğun açıldığı yerlerde yavaş akan erimiş lav görünür. Işık çoğunlukla glow eşiğinin (1,0) altında kalır, yalnız
		// çatlakların ince göbeği hafif parlar: eskisi gibi beyaza patlayan sarı daire yok. Hepsi hesapla: doku okuması artmaz.
		vec2 lp = wpos * 0.42;
		float t = TIME * 0.03;
		// Akış: iki katman gürültü yavaşça kayar; erimiş damarların yeri ve çatlakların kıvrımı ondan.
		float f1 = vnoise(wpos * 0.09 + vec2(t, t * 0.6));
		float f2 = vnoise(wpos * 0.31 + vec2(-t * 1.7, t) + 7.3);
		float ic = z.lava_ic;
		// Plakalar: hücre gürültüsü (F2 - F1: çatlak uzaklığı); koordinat gürültüyle bükülür, çatlaklar düz çizgi olmaz.
		vec2 q = lp + (vec2(f2, vnoise(lp * 1.7 + 3.7)) - 0.5) * 0.9;
#ifdef ZEMIN_SADE
		float kenar = abs(vnoise(q * 1.1) - 0.5) * 1.6, hucre = 0.5;   // plaka döngüsü yerine tek gürültünün damarları
#else
		vec2 qi = floor(q), qf = q - qi;
		float d1 = 8.0, d2 = 8.0, hucre = 0.0;
		for (int j = -1; j <= 1; j++)
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 c = mod(qi + g, 289.0);
			vec2 o = vec2(hash12(c), hash12(c + 17.0));
			vec2 r = g + o - qf;
			float d = dot(r, r);
			if (d < d1) { d2 = d1; d1 = d; hucre = o.x; }
			else if (d < d2) d2 = d;
		}
		float kenar = sqrt(d2) - sqrt(d1);   // 0: iki plakanın sınırı
#endif
		// Erimiş: gölün içinde, akış gürültüsünün yüksek olduğu damarlar. Kenara yakın kabuk hep kapalı.
		float erimis = smoothstep(0.58, 0.72, f1 * 0.75 + f2 * 0.25 + ic * 0.12) * smoothstep(0.15, 0.6, ic);
		// Çatlak: plaka sınırı; gölün içinde ve erimişe yakın yerlerde genişler, kıyıda incelir ve söner.
		float gen = 0.03 + 0.09 * ic + 0.12 * erimis;
		float catlak = (1.0 - smoothstep(gen * 0.3, gen, kenar)) * (0.25 + 0.75 * smoothstep(0.0, 0.35, ic));
		float cekirdek = 1.0 - smoothstep(0.0, gen * 0.35, kenar);   // çatlağın en sıcak ince göbeği
		float sicak = max(catlak, erimis);
		// Renk: koyu kızıl → turuncu; yalnız göbekte ve erimişin ortasında sarıya yaklaşır.
		vec3 kizil = vec3(0.55, 0.07, 0.02);
		vec3 hot = mix(kizil, water_color, clamp(sicak * 0.8 + (f2 - 0.5) * 0.4, 0.0, 1.0));
		hot = mix(hot, vec3(1.0, 0.6, 0.18), cekirdek * 0.3 + erimis * smoothstep(0.72, 0.88, f1) * 0.25);
		// Kabuk: kara bazalt, plakadan plakaya ton farkı, küçük gürültüyle pürüz; çatlak kenarında ısıdan kızarır.
		vec3 kabuk = vec3(0.026, 0.022, 0.021) * (0.7 + hucre * 0.5) * (0.75 + z.n_small * 0.5)
		            * (0.55 + vnoise(wpos * 2.7 + 5.0) * 0.6 + vnoise(wpos * 9.0) * 0.3);   // gözenekli, pürüzlü bazalt
		kabuk += kizil * 0.1 * (1.0 - smoothstep(0.0, gen * 2.5, kenar)) * smoothstep(0.1, 0.5, ic);
		float pulse = 0.9 + 0.1 * sin(TIME * 0.9 + f1 * 6.2832);
		ALBEDO = mix(ALBEDO, mix(kabuk, hot * 0.35, sicak), z.lava);
		EMISSION = hot * (catlak * 0.55 + erimis * 0.32 + cekirdek * 0.25) * water_glow * pulse * z.lava;
		ROUGHNESS = mix(ROUGHNESS, mix(0.92, 0.55, sicak), z.lava);
	}
	// Yontulan külde lav kıyısının toprağı çatlak çatlak kızarır (Yontu.cs; doku okumaz).
	if (yol_kose > 0.5 && z.lava_kiyi > 0.02) {
		vec2 cp = wpos * 0.55 + (vec2(vnoise(wpos * 0.9), vnoise(wpos * 0.9 + 31.0)) - 0.5) * 1.3;
		float c1 = abs(vnoise(cp) - 0.5), c2 = abs(vnoise(cp * 2.1 + 9.0) - 0.5);
		float cat = max(smoothstep(0.026, 0.0, c1), smoothstep(0.022, 0.0, c2) * 0.6) * z.lava_kiyi * (1.0 - z.m_yol);
		EMISSION += mix(vec3(0.55, 0.07, 0.02), water_color, cat) * cat * (0.55 + 0.15 * sin(TIME * 0.8 + wpos.x * 0.2));
	}
	// Lavın hemen çevresindeki toprak çok hafif kızıl (sıcaklık); geniş hale yapmasın diye zayıf.
	if (z.lava_kiyi > 0.0)
		EMISSION += water_color * water_glow * 0.03 * z.lava_kiyi * z.lava_kiyi;
}
