// Bulutlu gökyüzü (Scripts/World/Stil.cs → StilOrtam): bütün bölgeler aynı gerçek gökyüzü fotoğrafını (HDR) kullanır, bölgenin
// havası renk, doygunluk ve ufuk pusundan gelir. Doku yalnız üst yarım küredir (ufkun altı yerin yansıttığı düz renk).
// TIME okunmaz: gökyüzü haritası (ortam ışığı ve yansıma) yalnız bölge değişirken yeniden hesaplanır.
shader_type sky;

uniform sampler2D gok : filter_linear, repeat_enable;   // doğrusal HDR, üst yarım küre (üst kenar: tepe)
uniform float donus = 0.0;                // yatay kaydırma (0..1): fotoğraftaki güneş, oyundaki güneşin yönüne gelsin
uniform vec3 renk = vec3(1.0);            // bölgenin gök tonu (çarpan)
uniform float doygunluk = 1.0;            // 0: gri gök (kül, sis)
uniform float guc = 0.9;
uniform vec3 ufuk = vec3(0.5, 0.6, 0.7);
uniform float pus = 0.3;                  // ufuktaki pusun kalınlığı (0: yok, 1: tepeye kadar)
uniform vec3 alt = vec3(0.15, 0.14, 0.1); // ufkun altı: yere bakan yüzlerin ortam ışığı

const float BOY = 512.0;                  // dokunun satır sayısı

void sky() {
	vec3 d = EYEDIR;
	float u = atan(d.x, -d.z) / TAU + 0.5 + donus;
	float v = 1.0 - asin(clamp(d.y, 0.0, 1.0)) / (PI * 0.5);
	// textureLod: atan'ın birleştiği çizgide türev sıçrar, düz okumada dikey bir dikiş görünürdü.
	vec3 c = textureLod(gok, vec2(u, clamp(v, 0.5 / BOY, 1.0 - 0.5 / BOY)), 0.0).rgb;
	c = mix(vec3(dot(c, vec3(0.299, 0.587, 0.114))), c, doygunluk) * renk * guc;
	c = mix(c, ufuk, exp(-max(d.y, 0.0) / max(pus * 0.5, 0.001)) * min(pus * 3.0, 1.0));
	// Ufkun hemen altı pus renginde kalır: haritanın bittiği yerden boşluğa bakınca kahverengi bir şerit görünmesin.
	COLOR = mix(c, alt, smoothstep(0.15, 0.6, -d.y));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	// OpenGL çizici gökyüzünün rengini sRGB sayar (sahnenin kalanı doğrusal): çevrilmezse gök gece gibi karanlık kalıyordu.
	COLOR = mix(pow(COLOR, vec3(1.0 / 2.4)) * 1.055 - 0.055, COLOR * 12.92, lessThan(COLOR, vec3(0.0031308)));
#endif
}
