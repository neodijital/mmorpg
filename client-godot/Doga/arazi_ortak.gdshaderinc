// Zemin gölgelendiricilerinin ortak parçaları (zemin.gdshader, ada.gdshader, sehir.gdshader, Kale/sur.gdshader).

// Normal haritası (OpenGL yönü, Godot normal_map sıkıştırması RG'de tutabilir: z yeniden hesaplanır).
vec3 nrm_unpack(vec4 t) {
	vec2 xy = t.xy * 2.0 - 1.0;
	return vec3(xy, sqrt(max(0.0, 1.0 - dot(xy, xy))));
}

// Üstten (XZ) döşenen dokunun normalini dünya yönüne çevirir: doku u = +X, v = +Z (resimde "yukarı" = -Z).
// n: nrm_unpack sonucu, base: yüzeyin kendi (yumuşak) normali, k: kabartı gücü.
vec3 nrm_top(vec3 n, vec3 base, float k) {
	return normalize(base + vec3(n.x, 0.0, -n.y) * k);
}

vec2 rot2(vec2 p, float a) {
	float c = cos(a), s = sin(a);
	return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}

float luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

// Doku okumadan, hesapla üretilen değer gürültüsü (0..1). İnce kenar dağıtma gibi küçük ölçekli işler için:
// gürültü dokusu (Nature.Noise) yerine kullanılır, piksel başına doku okuması artmaz. Hücre indisi 289'da sarılır
// (büyük dünya koordinatında hassasiyet kaybı olmasın; desen 289 hücrede bir tekrar eder, göze çarpmaz).
float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	vec2 i0 = mod(i, 289.0), i1 = mod(i + 1.0, 289.0);
	return mix(mix(hash12(i0), hash12(vec2(i1.x, i0.y)), u.x),
	           mix(hash12(vec2(i0.x, i1.y)), hash12(i1), u.x), u.y);
}

// Zemin normal haritaları yalnız Orta ve Yüksek kademede (Düşük'te kapalı) ve kameraya yakın zeminde okunur (GraphicsQuality.Apply → zemin_normal).
// Dönen değer 0..1: 30 m'ye kadar tam, 45 m'de sıfır. 0 ise _n dokusu hiç okunmaz (Düşük'te hep 0).
global uniform float zemin_normal;

float zemin_normal_yakin(vec3 w, vec3 cam) {
	return zemin_normal * (1.0 - smoothstep(30.0, 45.0, distance(w, cam)));
}

// Çimenin zemine verdiği renk (Scripts/World/Cimen.cs bölge değişince yazar; w = 0: çimen yok). 3B çimen yalnız karakterin
// çevresinde çizilir: bittiği yerde zemin çimenin kendi rengine boyanır ki uzakta çıplak zemin ve kesik çizgi görünmesin.
global uniform vec4 stil_cimen;        // rgb: çimenin rengi (doğrusal), w: bölgede ne kadar gür
global uniform vec4 stil_cimen_kuru;   // rgb: kurusu, w: 3B çimenin bittiği uzaklık (m)

// alb: zeminin son rengi; pay: burada çimen biter mi (0..1); n1, n2: elde okunmuş gürültüler; uzak: kameraya uzaklık.
vec3 cimen_boya(vec3 alb, float pay, float n1, float n2, float uzak) {
	float k = stil_cimen.w * pay * mix(0.30, 0.78, smoothstep(stil_cimen_kuru.w * 0.35, stil_cimen_kuru.w * 1.05, uzak));
	if (k <= 0.0) return alb;
	vec3 c = mix(stil_cimen.rgb, stil_cimen_kuru.rgb, clamp(n1 * 0.7 - 0.08, 0.0, 1.0)) * (0.54 + 0.26 * n2);
	float l = luma(alb);   // zemin dokusunun açığı koyusu kalır: düz boya gibi durmasın
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	l = pow(l, 2.2);       // OpenGL çizicide renkler sRGB gelir ve öyle yazılır
#endif
	c *= clamp(0.55 + l * 5.0, 0.6, 1.5);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	c = pow(c, vec3(1.0 / 2.2));
#endif
	return mix(alb, c, k);
}
