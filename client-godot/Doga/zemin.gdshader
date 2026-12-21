// Bölge zemini (arazi): dik yamaçlarda ve dağların yükseklerinde kaya dokusu; ana doku + lekeler halinde ikinci doku + yol/meydan dokusu (+ bataklıkta su birikintileri).
// Dokular dünya koordinatıyla (metre) döşenir; tekrar eden desen, aynı dokunun döndürülmüş ikinci
// örneğiyle ve büyük ölçekli parlaklık farkıyla gizlenir. Yolun iki yanında toprak/çakıl omzu.
// Renk ve maskeler Doga/zemin_ortak.gdshaderinc'te.
// Telefon için piksel başına doku okuması (renk): düz zeminde 6; yol, omuz ya da meydanda 7; kaya yamacında +2.
// Normal + pürüzlülük haritaları (Doga/Zemin/<ad>_nor.jpg) yalnız Orta ve Yüksek kademede ve kameraya 45 m'den
// yakın zeminde okunur (Doga/arazi_ortak.gdshaderinc → zemin_normal). Her katmanın (ana a, ikinci b, kaya, yol, meydan)
// normali, rengiyle aynı oranda karışır; ağırlığı sıfır olan katmanın _nor dokusu okunmaz. Düz çimende +1 (ana dokunun
// iki örneği karışırken +2), b lekesinde +1, yol/omuzda +1-2, meydanda +1, kayada +1. Düşük'te hiç okunmaz.
// Işık: ortak toon stili, arazi için geniş bant geçişli (Stil/toon_ortak.gdshaderinc, TOON_YUMUSAK).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) texture(s, uv)
#include "res://Doga/zemin_ortak.gdshaderinc"

// Paketli dokular: rg = OpenGL yönlü normal (x, y), b = pürüzlülük (Nature.cs verir; yoksa varsayılan düz normal,
// pürüzlülük 1). Normal haritası olarak değil, RGB olarak sıkıştırılır (normal_map=2): RG sıkıştırması b'yi atardı.
// Örnekleyici sayısı: OpenGL (Compatibility) yedeğinde üstteki 12 doku birimi motorun; bu gölgelendirici 11 kullanır.
uniform sampler2D tex_a_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_b_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_path_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_plaza_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tex_rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float normal_strength = 0.9;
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

// Eğimden dünya normali (taban: yüzeyin kendi normali).
vec3 zn_dunya(vec2 g, vec3 base, float k) {
	return normalize(base + vec3(g.x, 0.0, g.y) * k);
}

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
	ZeminOrnek z = zemin_ornek(wpos, wy, wnorm);
	ALBEDO = stil_renk(z.col, 0.12);
	ROUGHNESS = z.rough;
	SPECULAR = z.spec;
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
			bool side = smoothstep(0.35, 0.75, 1.0 - wnorm.y) > 0.5;
			vec4 rt = texture(tex_rock_n, (side ? uvSide : wpos) / tile_rock);
			vec3 rn = nrm_unpack(rt);
			vec3 rN = side ? normalize(wnorm + (abs(wnorm.x) > abs(wnorm.z) ? vec3(0.0, rn.y, rn.x) : vec3(rn.x, rn.y, 0.0)) * k)
			               : nrm_top(rn, wnorm, k);
			N = mix(N, rN, z.m_kaya);
			r = mix(r, rt.b, z.m_kaya);
		}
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
	}
	if (z.lava > 0.0) {
		// Lav: kenarı soğumuş kara kabuk, ortası akkor. Kabuk plakaları yavaşça akar, aralarındaki çatlaklar
		// parlar, ışık hafifçe nabız gibi atar. Hepsi hesapla (vnoise): doku okuması artmaz.
		vec2 lp = wpos * 0.32;
		float t = TIME * 0.045;
		float f1 = vnoise(lp + vec2(t, t * 0.55));
		float f2 = vnoise(lp * 2.4 + vec2(-t * 1.6, t * 0.9) + 7.3);
		float f = f1 * 0.65 + f2 * 0.35;
		float ic = z.lava_ic;
		// Kabuk kenarda kalın, ortaya doğru seyrek plakalar.
		float crust = clamp(smoothstep(0.42, 0.56, f) * (1.0 - ic * 0.25) + (1.0 - ic) * 0.35, 0.0, 1.0);
		// Plaka kenarlarındaki ince akkor çatlak.
		float crack = (1.0 - smoothstep(0.0, 0.06, abs(f - 0.5))) * (1.0 - ic * 0.5);
		vec3 hot = mix(water_color, vec3(1.0, 0.7, 0.25), clamp(ic * 0.6 + (f2 - 0.5) * 0.5, 0.0, 1.0));   // ortası sarıya döner
		vec3 kabuk = vec3(0.13, 0.08, 0.06) + water_color * 0.06;
		float pulse = 0.85 + 0.15 * sin(TIME * 1.1 + f1 * 6.2832);
		ALBEDO = mix(ALBEDO, mix(hot * 0.55, kabuk, crust), z.lava);
		// Kabuk da tam kara değil: altından sızan sönük kızıllık.
		EMISSION = (hot * (1.0 - crust) + water_color * (crack * 1.4 + crust * 0.06)) * water_glow * pulse * z.lava;
		ROUGHNESS = mix(ROUGHNESS, mix(0.5, 0.95, crust), z.lava);
	}
	// Lavın çevresindeki toprak hafif kızıl yanar (sıcaklık).
	if (z.lava_kiyi > 0.0)
		EMISSION += water_color * water_glow * 0.12 * z.lava_kiyi;
}
