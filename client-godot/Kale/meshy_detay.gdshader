// Hazır kale (Harita/<ad>_kale.glb: Meshy kalesi, anıt, evler): Meshy'nin tek renk dokusu yakından bulanık (210 m'lik kale
// tek 4096 px dokuda). Rengi o dokudan gelir; yakında, kameraya 110 m'ye kadar, üstüne gerçek dokunun ayrıntısı (açık-koyu
// deseni ve kabartısı) biner: duvarlar taş duvar, yeşil dik yüzler yaprak, kayalar (köşe rengi, tools/meshy/kale_kaya.py) kaya. Yerlerde renk de gerçek dokudandır (çimen ya
// da taş döşeme; hangisi olduğunu Meshy söyler, sınır gürültüyle dağılır). Mavi çatılara dokunulmaz. Ağaçların ince kabuğuna arka yüz modelde eklidir (tools/meshy/kale_yaprak.py).
// Doku dünya koordinatıyla döşenir (modelin UV'si renk için; ortak kısım Kale/tas_ortak.gdshaderinc, sur.gdshader da
// kullanır). Telefon için: piksel başına 3, çimen-taş sınırında 5 doku okuması.
// Işık: ortak (Stil/toon_ortak.gdshaderinc).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_back;

#include "res://Doga/arazi_ortak.gdshaderinc"
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Kale/tas_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifdef ZEMIN_SADE   // Scripts/World/ZeminSade.cs: kabartma dokuları derlenmez
#define KABARTI(s, uv) vec4(0.5, 0.5, 1.0, 0.0)
#else
#define KABARTI(s, uv) texture(s, uv)
#endif
uniform sampler2D cobble : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D cobble_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D wall : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D wall_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D grass : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D grass_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D rock : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform float tile_floor = 2.6;
uniform float tile_rock = 4.5;
uniform float tile_wall = 3.2;
uniform float tile_grass = 2.0;
uniform float tile_yer_cimen = 4.0;                       // adanın çimeniyle aynı doku, ölçek ve renk (ada_ortak)
uniform vec3 cimen_tint = vec3(0.47, 0.63, 0.40);
uniform vec3 tas_ort = vec3(0.226, 0.188, 0.150);         // kalenin taş yerlerinin ortalama rengi
uniform float kaya_avg = 0.16;
uniform float pencere_alt = 5.5;                          // gece yanan pencereler bu yükseklikten (dünya y) yukarıda
uniform vec3 duvar_ort = vec3(0.34, 0.30, 0.26);
uniform float yer_near = 45.0;
uniform float yer_far = 110.0;
uniform float strength = 0.75;
uniform float fade_near = 40.0;
uniform float fade_far = 110.0;

// Yer hesabı doğrusal renkle yapılır; OpenGL yedeğinde dokular ve ALBEDO sRGB'dir.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 dogrusal(vec3 v) { return pow(max(v, vec3(0.0)), vec3(2.2)); }
vec3 ekrana(vec3 v) { return pow(max(v, vec3(0.0)), vec3(1.0 / 2.2)); }
#else
vec3 dogrusal(vec3 v) { return v; }
vec3 ekrana(vec3 v) { return v; }
#endif

// Gece surlarda ve kulelerde yanan pencereler: 4,4 x 5 m'lik gözlerin bir kısmında kemerli, sıcak ışık. Doku okumaz,
// yalnız gece hesaplanır.
vec3 pencere_isigi(vec3 w, vec3 gn) {
	vec2 q = vec2(abs(gn.x) > abs(gn.z) ? w.z : w.x, w.y - pencere_alt) / vec2(4.4, 5.0);
	vec2 h = floor(q);
	float r = hash12(mod(h + floor(w.xz / 23.0) * 7.0, 289.0));
	if (q.y < 0.0 || r > 0.34) return vec3(0.0);
	vec2 f = (fract(q) - vec2(0.3 + r, 0.5)) * vec2(4.4, 5.0);
	float en = 0.36;
	float kemer = f.y > 0.35 ? length(vec2(f.x, f.y - 0.35)) : max(abs(f.x), -f.y - 0.35 + (abs(f.x) > en ? 1.0 : 0.0));
	float ic = f.y > -0.75 ? 1.0 - smoothstep(en - 0.05, en + 0.02, f.y > 0.35 ? kemer : abs(f.x)) : 0.0;
	ic *= 1.0 - 0.75 * (1.0 - smoothstep(0.02, 0.05, min(abs(f.x), abs(f.y - 0.15))));   // çerçevenin çıtaları
	float hale = exp(-dot(f, f) * 0.9) * 0.16;
	return vec3(1.0, 0.56, 0.20) * (ic * (0.75 + 1.6 * r) + hale);
}

void fragment() {
	vec3 c = texture(albedo_tex, UV).rgb;
	vec3 wn = normalize(wnrm);
	float d = length(wpos - CAMERA_POSITION_WORLD);
	float fade = 1.0 - smoothstep(fade_near, fade_far, d);
	float isBlue = smoothstep(0.06, 0.16, c.b - max(c.r, c.g));
	// Yaprak (ağaç, çalı): zeytin yeşili, G ≈ R ve G mavinin belirgin üstünde (sRGB'ye yaklaşık sqrt ile bakılır;
	// eşikler tools/meshy/kale_yaprak.py ile aynı). Taş beyaz-gri olduğu için G ≈ B kalır.
	vec3 cl = dogrusal(c);
	vec3 cs = sqrt(cl);
	float kaya = 1.0 - COLOR.r;   // tools/meshy/kale_kaya.py
	float isLeaf = smoothstep(0.04, 0.08, cs.g - cs.b) * smoothstep(-0.045, -0.015, cs.g - cs.r);
	float k = strength * fade * (1.0 - isBlue);
	vec3 N = wn;
	vec3 col = c;
	// Dokunun hangi yandan döşeneceğine yüzün kendi yönü karar verir: yumuşatılmış normal alçak basamak ve duvar dibinde
	// yukarı bakıyor, doku çizgi çizgi uzuyordu.
	vec3 gn = normalize(cross(dFdx(wpos), dFdy(wpos)));
	if (dot(gn, CAMERA_POSITION_WORLD - wpos) < 0.0) gn = -gn;
	if (dot(wn, gn) < 0.2) { wn = gn; N = gn; }   // modelin ters dönmüş normalleri: meydanın bir köşesi hep gölgede kalıyordu
	float yer = smoothstep(mix(0.55, 0.9, kaya), mix(0.72, 0.98, kaya), gn.y) * (1.0 - isBlue);   // kayanın üstü de kaya kalsın
	if (yer < 1.0 && k > 0.01) {
		vec3 dc;
		vec3 n;
		float avg;
		vec3 taban = c;
		if (isLeaf > 0.5 && kaya < 0.5) {
			// Yeşil dik yüz: kalenin ağaç ve çalıları (taş duvar deseni onları tuğla gibi gösteriyordu), yaprak ayrıntısı.
			vec2 uv = tas_duvar_uv(wpos, gn, tile_grass);
			n = tas_duvar_n(nrm_unpack(KABARTI(grass_n, uv)), gn);
			dc = texture(grass, uv).rgb;
			avg = 0.40;   // çimenin ortalaması ~0,25: yaprak biraz koyulur (taş desenli eski hâli kadar koyu)
		} else if (kaya > 0.5) {
			vec2 uv = tas_duvar_uv(wpos, gn, tile_rock);
			n = tas_duvar_n(nrm_unpack(KABARTI(rock_n, uv)), gn) * 1.4;
			dc = texture(rock, uv).rgb;
			avg = kaya_avg;
			taban = mix(c, ekrana(vec3(0.25, 0.235, 0.20)), 0.35);
		} else {
			vec2 uv = tas_duvar_uv(wpos, gn, tile_wall);
			n = tas_duvar_n(nrm_unpack(KABARTI(wall_n, uv)), gn);
			dc = texture(wall, uv).rgb;
			avg = 0.36;
			// Meshy'nin fırça izi gibi koyu lekeleri yakında silikleşir; renkli yerler (bayrak, kapı, kiremit) kendi renginde kalır.
			float gri = 1.0 - smoothstep(0.07, 0.16, max(cs.r, max(cs.g, cs.b)) - min(cs.r, min(cs.g, cs.b)));
			taban = mix(c, ekrana(duvar_ort), 0.55 * gri);
		}
		// Ayrıntının yalnız açık-koyu deseni: Meshy'nin rengi korunur.
		float m = clamp(luma(dogrusal(dc)) / avg, 0.35, 1.7);
		m = ekrana(vec3(m)).x;
		col = mix(c, taban, k) * mix(1.0, m, k);
		N = normalize(wn + n * 0.8 * k);
	}
	if (yer > 0.0) {
		// Yer: Meshy'nin rengi yalnız çimen mi taş mı olduğunu ve büyük renk farklarını söyler; görünen renk gerçek dokunun.
		vec2 p = wpos.xz;
		float yk = 1.0 - smoothstep(yer_near, yer_far, d);
		float dag = (vnoise(p * 1.1) - 0.5) * 0.045 + (vnoise(p * 4.3) - 0.5) * 0.025;
		float yesil = cs.g - 0.5 * (cs.r + cs.b) + dag * yk;   // taş ~0, çimen ~0,08
		vec3 tas = cl;
		vec3 cim = cl;
		vec3 nt = vec3(0.0);
		vec3 nc = vec3(0.0);
		float w = smoothstep(0.03, 0.06, yesil);
		if (yk > 0.0) {
			vec3 tc = vec3(0.2);
			if (yesil < 0.075) {
				tc = dogrusal(texture(cobble, p / tile_floor).rgb);
				nt = tas_zemin_n(nrm_unpack(KABARTI(cobble_n, p / tile_floor)));
				// Meshy'nin fırça izleri silinsin diye rengi ortalamaya çekilir (yalnız sokakta; çatı ve kule üstü kendi renginde kalır).
				tas = mix(mix(cl, tas_ort, 0.6 * (1.0 - smoothstep(2.0, 4.0, wpos.y))) * tc / vec3(0.235, 0.205, 0.148), tas, 1.0 - yk);
			}
			// Çimen önce taşların arasından (dokunun koyu yerlerinden) çıkar.
			w = mix(w, smoothstep(0.036, 0.054, yesil + (0.2 - luma(tc)) * 0.12), yk);
			if (w > 0.0) {
				vec3 gc = dogrusal(texture(grass, p / tile_yer_cimen).rgb) * cimen_tint;
				nc = tas_zemin_n(nrm_unpack(KABARTI(grass_n, p / tile_yer_cimen)));
				gc *= clamp(luma(cl) / 0.092, 0.75, 1.25) * (0.86 + 0.28 * vnoise(p * 0.11));
				cim = mix(cim, gc, yk);
			}
		}
		col = mix(col, ekrana(mix(tas, cim, w)), yer);
		vec3 nz = mix(nt, nc, w) * yk;
		N = normalize(mix(N, wn + nz * 0.9, yer));
	}
	ALBEDO = stil_renk(col);
	ROUGHNESS = 0.88;
	SPECULAR = mix(0.3, 0.08, yer);   // alçak güneşe karşı meydanın taşı beyaza yanıyordu
	float birikinti = islat(ALBEDO, ROUGHNESS, SPECULAR, vnoise(wpos.xz * 0.17) * 0.6 + vnoise(wpos.xz * 0.61) * 0.4, yer);
	if (stil_kar > 0.0) {
		float desen = vnoise(wpos.xz * 0.23) * 0.55 + vnoise(wpos.xz * 1.3) * 0.45;
		float cati = isBlue * smoothstep(0.15, 0.55, wn.y);   // mavi çatılar dik: karı onlarda da tutsun
		birikinti = max(birikinti, 0.8 * kar_yer(ALBEDO, ROUGHNESS, SPECULAR, desen, mix(0.55, 0.75, max(cati, 1.0 - yer)), max(max(wn.y, yer), cati)));
	}
	if (stil_hava.x > 0.05 && abs(gn.y) < 0.35 && isLeaf < 0.5 && kaya < 0.5)
		EMISSION = pencere_isigi(wpos, gn) * smoothstep(0.35, 0.8, stil_hava.x) * (1.0 - isBlue);
	NORMAL = normalize((VIEW_MATRIX * vec4(mix(N, wn, birikinti * 0.92), 0.0)).xyz);
}
