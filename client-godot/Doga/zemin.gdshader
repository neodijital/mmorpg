// Bölge zemini (arazi): dik yamaçlarda ve dağların yükseklerinde kaya dokusu; ana doku + lekeler halinde ikinci doku + yol/meydan dokusu (+ bataklıkta su birikintileri).
// Dokular dünya koordinatıyla (metre) döşenir; tekrar eden desen, aynı dokunun döndürülmüş ikinci
// örneğiyle ve büyük ölçekli parlaklık farkıyla gizlenir. Yolun iki yanında toprak/çakıl omzu.
// Renk ve maskeler Doga/zemin_ortak.gdshaderinc'te.
// Telefon için piksel başına doku okuması (Pil ve Dengeli): düz zeminde 6; yol, omuz ya da meydanda 7; kaya
// yamacında +2. Kayanın normal haritası (_nor dokusu varsa) yalnız Yüksek kademede ve kameraya 45 m'den yakın
// zeminde okunur (+1; Doga/arazi_ortak.gdshaderinc → zemin_normal).
// Işık: ortak toon stili, arazi için geniş bant geçişli (Stil/toon_ortak.gdshaderinc, TOON_YUMUSAK).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) texture(s, uv)
#include "res://Doga/zemin_ortak.gdshaderinc"

uniform sampler2D tex_rock_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float rock_has_n = 0.0;        // 1: tex_rock_n verildi (Nature.cs, dokunun _nor dosyası varsa)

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
	// Kayanın normal haritası: yalnız Yüksek kademede yakında (kN > 0). Baskın yansıtmanın normali (düzde üstten,
	// dikte yandan; zemin_ortak'taki kaya rengiyle aynı uv), tek okuma.
	float kN = zemin_normal_yakin(vec3(wpos.x, wy, wpos.y), CAMERA_POSITION_WORLD) * rock_has_n * step(0.001, z.m_kaya);
	if (kN > 0.0) {
		vec2 uvSide = abs(wnorm.x) > abs(wnorm.z) ? vec2(wpos.y, wy) : vec2(wpos.x, wy);
		bool side = smoothstep(0.35, 0.75, 1.0 - wnorm.y) > 0.5;
		vec3 rn = nrm_unpack(texture(tex_rock_n, (side ? uvSide : wpos) / tile_rock));
		vec3 rN = side ? normalize(wnorm + (abs(wnorm.x) > abs(wnorm.z) ? vec3(0.0, rn.y, rn.x) : vec3(rn.x, rn.y, 0.0)) * 0.9)
		               : nrm_top(rn, wnorm, 0.9);
		NORMAL = normalize(mix(NORMAL, normalize((VIEW_MATRIX * vec4(rN, 0.0)).xyz), z.m_kaya * kN));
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
		ROUGHNESS = mix(z.rough, mix(0.5, 0.95, crust), z.lava);
	}
	// Lavın çevresindeki toprak hafif kızıl yanar (sıcaklık).
	if (z.lava_kiyi > 0.0)
		EMISSION += water_color * water_glow * 0.12 * z.lava_kiyi;
}
