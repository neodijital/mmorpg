// Bölge zemini (arazi): dik yamaçlarda ve dağların yükseklerinde kaya dokusu; ana doku + lekeler halinde ikinci doku + yol/meydan dokusu (+ bataklıkta su birikintileri).
// Dokular dünya koordinatıyla (metre) döşenir; tekrar eden desen, aynı dokunun döndürülmüş ikinci
// örneğiyle ve büyük ölçekli parlaklık farkıyla gizlenir.
// Yolun iki yanında toprak/çakıl omzu: kenar, yol dokusunun parlaklığı ve hesapla üretilen ince gürültüyle (doku
// okumadan) dağılır; çimen yola keskin bir çizgiyle değmez.
// Telefon için piksel başına doku okuması (Pil ve Dengeli): düz zeminde 6; yol, omuz ya da meydanda 7; kaya
// yamacında +2. Yol ve meydan dokusu yalnız kendi bandında okunur. Normal haritası (kaya, _nor dokusu varsa) yalnız
// Yüksek kademede ve kameraya 45 m'den yakın zeminde okunur (+1; Doga/arazi_ortak.gdshaderinc → zemin_normal).
// Işık: ortak toon stili, arazi için geniş bant geçişli (Stil/toon_ortak.gdshaderinc, TOON_YUMUSAK).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#include "res://Doga/arazi_ortak.gdshaderinc"
#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D tex_a : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_b : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_path : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_plaza : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
uniform sampler2D tex_rock : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float rock_has_n = 0.0;        // 1: tex_rock_n verildi (Nature.cs, dokunun _nor dosyası varsa)
uniform float tile_rock = 9.0;
uniform vec3 rock_tint = vec3(1.0);
uniform float rock_amount = 0.0;       // 0: kaya dokusu yok (düz harita)
uniform float rock_height = 22.0;      // bu yükseklikten sonra yamaçlar kayalaşır

uniform float tile_a = 5.0;      // ana dokunun bir karesi kaç metre
uniform float tile_b = 7.0;
uniform float tile_path = 6.0;
uniform float tile_plaza = 4.0;
uniform float b_amount : hint_range(0.0, 1.0) = 0.35;   // ikinci dokunun kapladığı oran
uniform vec3 tint = vec3(1.0);                          // bölgenin genel renk tonu
uniform float macro_strength : hint_range(0.0, 0.5) = 0.18;
uniform float plaza_bright = 0.62;
uniform float path_bright = 1.0;
uniform float saturation = 1.0;                         // 1: dokunun kendi rengi, 0: gri

// Yollar: center noktasından geçen kuzey-güney (x = center.x) ve isteğe bağlı doğu-batı (z = center.y) şeritleri.
uniform vec2 path_center = vec2(0.0);
uniform float path_width = 0.0;          // 0: yol yok
uniform float path_ns = 1.0;             // kuzey-güney yolu var mı
uniform float path_ew = 0.0;             // doğu-batı yolu var mı
uniform vec2 path_z_range = vec2(-100000.0, 100000.0);  // kuzey-güney yolunun uzandığı z aralığı
uniform float path_shoulder = 1.6;       // yolun iki yanındaki toprak/çakıl omzunun genişliği (m); 0: omuz yok
uniform vec3 shoulder_tint = vec3(0.95, 0.88, 0.78);    // omuzun toprağı: ikinci doku (b) bu tonla, yol dokusuyla karışık
// Meydan (şehir): taş döşeme daire.
uniform vec2 plaza_center = vec2(0.0);
uniform float plaza_radius = 0.0;        // 0: meydan yok
// Su birikintileri (bataklık).
uniform float water_amount : hint_range(0.0, 1.0) = 0.0;
uniform vec3 water_color : source_color = vec3(0.07, 0.10, 0.07);
// > 0 ise su değil lav: renk kendi ışığıyla parlar (Kül Dağları) ve bölgenin soluk renginden etkilenmez.
uniform float water_glow = 0.0;

varying vec2 wpos;
varying float wy;
varying vec3 wnorm;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wpos = w.xz;
	wy = w.y;
	wnorm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 p = wpos;
	float nBig = texture(noise_tex, p * 0.0035).r;           // ~285 m'lik lekeler
	float nMid = texture(noise_tex, p * 0.013 + 0.31).r;     // ~75 m
	float nSmall = texture(noise_tex, p * 0.06 + 0.77).r;    // ~16 m

	// Ana doku: iki farklı açı/ölçekte okuyup karıştır (tekrar deseni kaybolur).
	vec3 a1 = texture(tex_a, p / tile_a).rgb;
	vec3 a2 = texture(tex_a, rot2(p, 0.9) / (tile_a * 1.37) + 0.5).rgb;
	vec3 col = mix(a1, a2, smoothstep(0.3, 0.7, nMid));

	// İkinci doku lekeleri.
	vec3 b = texture(tex_b, rot2(p, -0.5) / tile_b).rgb;
	float mb = smoothstep(1.0 - b_amount - 0.08, 1.0 - b_amount + 0.08, nBig * 0.65 + nSmall * 0.35);
	col = mix(col, b, mb);

	// Büyük ölçekli parlaklık/ton farkı.
	col *= tint * (1.0 + (nBig - 0.5) * 2.0 * macro_strength);

	float rough = 1.0;
	float spec = 0.1;
	vec3 Nv = NORMAL;   // görünüm uzayında yüzey normali; yalnız Yüksek kademede yakında normal haritasıyla değişir

	// Kaya: dik yamaç (normal yukarı bakmıyor) ve dağın yüksek yerleri. Dik yüzde dokuyu yandan yansıt.
	if (rock_amount > 0.0) {
		float steep = 1.0 - smoothstep(0.62, 0.86, wnorm.y);
		float high = smoothstep(rock_height, rock_height + 18.0, wy + (nMid - 0.5) * 10.0) * (1.0 - smoothstep(0.95, 1.0, wnorm.y) * 0.4);
		float mr = clamp(max(steep, high * 0.85) * rock_amount, 0.0, 1.0);
		mr = smoothstep(0.25, 0.75, mr + (nSmall - 0.5) * 0.3);
		if (mr > 0.001) {
			vec2 uvSide = abs(wnorm.x) > abs(wnorm.z) ? vec2(p.y, wy) : vec2(p.x, wy);
			vec3 rTop = texture(tex_rock, p / tile_rock).rgb;
			vec3 rSide = texture(tex_rock, uvSide / tile_rock).rgb;
			float sideW = smoothstep(0.35, 0.75, 1.0 - wnorm.y);
			vec3 rc = mix(rTop, rSide, sideW) * rock_tint;
			col = mix(col, rc, mr);
			float kN = zemin_normal_yakin(vec3(p.x, wy, p.y), CAMERA_POSITION_WORLD) * rock_has_n;
			if (kN > 0.0) {
				// Baskın yansıtmanın normali (düzde üstten, dikte yandan): tek okuma.
				bool side = sideW > 0.5;
				vec3 rn = nrm_unpack(texture(tex_rock_n, (side ? uvSide : p) / tile_rock));
				vec3 rN = side ? normalize(wnorm + (abs(wnorm.x) > abs(wnorm.z) ? vec3(0.0, rn.y, rn.x) : vec3(rn.x, rn.y, 0.0)) * 0.9)
				               : nrm_top(rn, wnorm, 0.9);
				vec3 rNv = normalize((VIEW_MATRIX * vec4(rN, 0.0)).xyz);
				Nv = normalize(mix(Nv, rNv, mr * kN));
			}
		}
	}

	// Su birikintileri (sadece çukurlarda ve düzlükte). water_glow > 0 ise lav gölü.
	float lava = 0.0;
	if (water_amount > 0.0) {
		float w = nBig * 0.55 + nMid * 0.45 - clamp(wy, -2.5, 3.0) * 0.12;
		float mw = smoothstep(1.0 - water_amount, 1.0 - water_amount + 0.05, w);
		float shore = smoothstep(1.0 - water_amount - 0.07, 1.0 - water_amount, w);
		col *= 1.0 - shore * 0.45;                        // ıslak, koyu kenar
		col = mix(col, water_color * (0.9 + nSmall * 0.2), mw);
		if (water_glow > 0.0) lava = mw;
		rough = mix(rough, 0.45, mw * mw);
		spec = mix(spec, 0.15, mw * mw);
	}

	// Yollar: kenarları kırpık, hafifçe kıvrılan şerit; iki yanında toprak/çakıl omzu.
	if (path_width > 0.0) {
		float wob = (nMid - 0.5) * 6.0;
		float d = 1e6;
		if (path_ns > 0.5 && p.y > path_z_range.x && p.y < path_z_range.y) d = min(d, abs(p.x - path_center.x + wob));
		if (path_ew > 0.5) d = min(d, abs(p.y - path_center.y + wob));
		// Kenarı dağıtan ince gürültü (~1,5 m ve ~0,4 m), doku okumadan.
		float fn = vnoise(p * 0.7) * 0.6 + vnoise(p * 2.6 + 17.0) * 0.4;
		float hw = path_width * 0.5;
		float dd = d - (nSmall - 0.5) * 1.6 - (fn - 0.5) * 1.4;
		// Yol dokusu yalnız yolda ve omuzda okunur (bant dışında bütün harita 1 okuma kazanır).
		if (dd < hw + path_shoulder + 0.8) {
			vec3 pt = texture(tex_path, p / tile_path).rgb;
			float pl = luma(pt);
			// Yolun kendisi: kenarda dokunun açık taşları dışarı taşar, koyu yerleri çimene/toprağa karışır.
			float mp = 1.0 - smoothstep(hw - 0.45, hw + 0.45, dd - (pl - 0.4) * 1.3);
			// Omuz: ikinci dokunun (b) koyulmuş toprağı, üstünde yol dokusundan çakıl serpintisi; dış kenarı gürültüyle dağılır.
			float ms = 0.0;
			if (path_shoulder > 0.0)
				ms = (1.0 - smoothstep(hw + path_shoulder * 0.2, hw + path_shoulder + 0.9, dd + (fn - 0.5) * 1.4)) * 0.9;
			float gravel = smoothstep(0.55, 0.8, vnoise(p * 5.5 + 3.0) * 0.6 + pl * 0.6) * (1.0 - smoothstep(hw, hw + path_shoulder, dd));
			vec3 dirt = mix(b * shoulder_tint, pt, 0.35) * tint * (0.88 + fn * 0.24);
			vec3 sc = mix(dirt, pt * tint * path_bright, gravel * 0.85);
			col = mix(col, sc, ms);
			col = mix(col, pt * tint * path_bright, mp);
			float mAll = max(mp, ms);
			lava *= 1.0 - mAll;                                // yol lavın üstünden geçer
			rough = mix(rough, 1.0, mAll);
			spec = mix(spec, 0.1, mAll);
		}
	}

	// Meydan.
	if (plaza_radius > 0.0) {
		float d = distance(p, plaza_center) + (nSmall - 0.5) * 3.0;
		float mq = 1.0 - smoothstep(plaza_radius - 1.0, plaza_radius + 0.5, d);
		if (mq > 0.0) {   // meydan dokusu yalnız meydanda okunur
			col = mix(col, texture(tex_plaza, p / tile_plaza).rgb * plaza_bright, mq);
			lava *= 1.0 - mq;
			rough = mix(rough, 0.9, mq);
		}
	}

	ALBEDO = stil_renk(mix(vec3(dot(col, vec3(0.299, 0.587, 0.114))), col, saturation), 0.12);
	ROUGHNESS = rough;
	SPECULAR = spec;
	NORMAL = Nv;
	if (lava > 0.0) {
		// Lavın üstünde soğumuş kabuk lekeleri; aralarından akkor parlar.
		float crust = smoothstep(0.55, 0.75, nSmall);
		ALBEDO = mix(ALBEDO, water_color * mix(0.7, 0.12, crust), lava);
		EMISSION = water_color * water_glow * lava * (1.0 - crust * 0.85) * (0.8 + nMid * 0.4);
		ROUGHNESS = mix(rough, 0.6, lava);
	}
}
