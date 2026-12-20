// Yükseltme ışıltısı (Scripts/Entities/CharacterWeapon.cs → WeaponAura), Knight Online tarzı yumuşak parıltı.
// Silahlar/silah.gdshader (özel modeller, kendi malzemesinin içinde: ek çizim yok) ve Silahlar/isilti.gdshader (standart
// silahın üstüne toplamalı ek geçiş) bunu içerir. Işık yalnız EMISSION'a gelir, ALBEDO'ya dokunulmaz: silahın kendi
// rengi kalır, üstünde ışık parlar.
//   - Maske: silahın ekseni boyunca kabzadan uca. Kabza ve sap sönük, ağız/namlu (asada baş) parlak, uca doğru artar.
//     Yayda tutulan yer ortada: iki kol ortadan uçlara doğru parlar.
//   - Fresnel: kenarlar (kameraya yan dönen yüzler) parlar, düz yüz sönük kalır. Kalıp gibi saran homojen ışık yok.
//   - Kademe (aura_level, artı 0..10): +0 (unique) yalnız çok hafif kenar; +1..+6 renk ve güç yavaşça artar;
//     +7 ve üstü ağız boyunca yavaş akan bir ışık bandı; +10 uçta ince bir parlama. Kıvılcımlar CharacterWeapon'da.
//   - Nefes: 2,6 sn'de bir, küçük genlik.
// Yayılmayı WorldEnvironment glow'u verir (Stil.cs → GlowUygula): kenar ve bant eşiğin hemen üstüne çıkar, gövde altında
// kalır. Glow kapalıyken (Düşük kademe) isilti_kazanc biraz büyür (GraphicsQuality.Apply), ışıltı yine seçilsin.
// Doku okuması yok; köşe başına bir nokta çarpımı, piksel başına birkaç smoothstep.

uniform vec3 aura_color : source_color = vec3(1.0, 0.4, 0.8);
uniform float aura_power = 0.0;       // 0: ışıltı yok (bütün hesap atlanır)
uniform float aura_level = 0.0;       // artı, 0..10
uniform vec3 axis_origin = vec3(0.0); // model uzayında eksen: sap ucu (ya da el), yönü ve boyu
uniform vec3 axis_dir = vec3(0.0, 1.0, 0.0);
uniform float axis_len = 1.0;
uniform float aura_from = 0.15;       // ağzın başladığı yer (eksende boyun oranı): kabza ve sap bunun altında
uniform float aura_center = -1.0;     // >= 0: yay, tutulan yer burası; iki kol ortadan uçlara doğru parlar

global uniform float isilti_kazanc;   // glow açık 1, kapalı ~1,35 (GraphicsQuality.Apply)

// İçeren gölgelendirici vertex()'te: aura_along = isilti_konum(VERTEX);  fragment()'te: isilti_emission(aura_along, ...)
varying float aura_along;

float isilti_konum(vec3 v) {
	return dot(v - axis_origin, axis_dir) / axis_len;
}

// Eksen boyunca 0 (kabza) .. 1 (uç) konum ve maske.
vec2 isilti_maske(float along) {
	float s;
	if (aura_center >= 0.0) {
		s = abs(along - aura_center) / max(max(aura_center, 1.0 - aura_center), 0.01);
		s = clamp((s - aura_from) / max(1.0 - aura_from, 0.01), 0.0, 1.0);
	} else {
		s = clamp((along - aura_from) / max(1.0 - aura_from, 0.01), 0.0, 1.0);
	}
	float on = aura_center >= 0.0 ? along - aura_center : along - aura_from;
	float m = (aura_center >= 0.0 ? smoothstep(0.0, 0.3, s) : smoothstep(-0.02, 0.12, on)) * (0.45 + 0.55 * s);
	return vec2(s, m);
}

vec3 isilti_emission(float along, vec3 normal, vec3 view, float time) {
	if (aura_power <= 0.0) return vec3(0.0);
	vec2 sm = isilti_maske(along);
	float s = sm.x;
	float m = sm.y;
	if (m <= 0.001) return vec3(0.0);
	float lv = clamp(aura_level, 0.0, 10.0);
	float k = lv / 10.0;

	float fres = 1.0 - clamp(abs(dot(normal, view)), 0.0, 1.0);
	fres *= fres;
	// +0'da yalnız kenar (çok hafif, eşiğin altında: bloom yok); artıyla kenar güçlenir ve eşiği geçer, gövdeye hafif
	// bir parıltı yayılır (gövde eşiğin altında kalır: silahın kendi rengi görünür).
	float rim = fres * (lv < 0.5 ? 0.45 : 0.7 + 1.5 * k * k + 0.3 * k);
	float body = lv < 0.5 ? 0.0 : 0.06 + 0.28 * k * k;
	// +7 ve üstü: ağız boyunca kabzadan uca yavaşça akan ışık bandı (~4,5 sn'de bir tur).
	float band = 0.0;
	if (lv >= 6.5) {
		float w = fract(s * 0.9 - time * 0.22);
		band = smoothstep(0.0, 0.18, w) * (1.0 - smoothstep(0.18, 0.5, w)) * (0.8 + 0.2 * (lv - 7.0));
	}
	// +10: uçta ince bir parlama (eski dış halenin yerine; ek çizim yok).
	float tip = lv >= 9.5 ? smoothstep(0.8, 1.0, s) * 0.6 : 0.0;
	float breathe = 0.9 + 0.1 * sin(time * 2.4166);    // 2,6 sn
	// Renk +0..+6 boyunca beyazımsıdan eşyanın ışıltı rengine doğru yavaşça doygunlaşır.
	vec3 col = mix(mix(vec3(1.0), aura_color, 0.55), aura_color, smoothstep(0.0, 6.0, lv));
	vec3 hot = mix(col, vec3(1.0), 0.2);               // bandın tepesi biraz daha beyaz
	vec3 e = col * (rim + body) + hot * (band + tip) * (0.6 + 0.4 * fres);
	return e * m * breathe * aura_power * isilti_kazanc;
}
