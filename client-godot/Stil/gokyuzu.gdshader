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

uniform float gece = 0.0;                 // 0 gündüz .. 1 gece: yıldızlar, ay, koyu mavi gök
uniform float altin = 0.0;                // gün batımı ve doğumu: güneşin çevresinden yayılan kızıllık
uniform float gokkusagi = 0.0;            // yağmur dindikten sonra
uniform vec3 gunes_yon = vec3(0.0, 0.5, 1.0);   // güneşe doğru
uniform vec3 ay_yon = vec3(0.4, 0.25, -0.8);    // aya doğru
uniform float kapali = 0.0;               // bulutla kapalı gök (yağmur): yıldız ve ay görünmez

const float BOY = 512.0;                  // dokunun satır sayısı

float h13(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

float yildiz(vec3 d, float olcek, float esik) {
	vec3 p = d * olcek;
	vec3 h = floor(p);
	float r = h13(h);
	if (r < esik) return 0.0;
	vec3 o = vec3(h13(h + 7.1), h13(h + 13.7), h13(h + 29.3)) * 0.5 + 0.25;
	return smoothstep(0.17, 0.0, length(p - h - o)) * (0.35 + 0.65 * fract(r * 173.0));
}

float g2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(h13(vec3(i, 1.0)), h13(vec3(i + vec2(1.0, 0.0), 1.0)), f.x),
	           mix(h13(vec3(i + vec2(0.0, 1.0), 1.0)), h13(vec3(i + 1.0, 1.0)), f.x), f.y);
}

void sky() {
	vec3 d = EYEDIR;
	float u = atan(d.x, -d.z) / TAU + 0.5 + donus;
	float v = 1.0 - asin(clamp(d.y, 0.0, 1.0)) / (PI * 0.5);
	// textureLod: atan'ın birleştiği çizgide türev sıçrar, düz okumada dikey bir dikiş görünürdü.
	vec3 c = textureLod(gok, vec2(u, clamp(v, 0.5 / BOY, 1.0 - 0.5 / BOY)), 0.0).rgb;
	vec3 ham = c;
	c = mix(vec3(dot(c, vec3(0.299, 0.587, 0.114))), c, doygunluk) * renk * guc;
	vec3 gy = normalize(gunes_yon);
	if (altin > 0.0) {
		// Alçak güneş: ufka yakın bulutlar alttan kızarır, güneşin tarafı en sıcak.
		float yan = pow(max(dot(normalize(vec3(d.x, 0.0, d.z) + 0.0001), normalize(vec3(gy.x, 0.0, gy.z))) * 0.5 + 0.5, 0.0), 1.6);
		float al = exp(-max(d.y, 0.0) * 3.2);
		vec3 sicak = mix(vec3(0.95, 0.42, 0.42), vec3(1.6, 0.62, 0.20), yan);
		c = mix(c, (dot(c, vec3(0.3333)) * 0.85 + 0.16) * sicak, altin * al * (0.35 + 0.6 * yan));
		c = mix(c, c * vec3(0.62, 0.55, 0.85), altin * (1.0 - al) * 0.7);   // tepe mora döner
	}
	if (gece > 0.0) {
		float l = dot(ham, vec3(0.299, 0.587, 0.114));
		float bulut = 1.0 - smoothstep(0.12, 0.42, (ham.b - ham.r) / max(ham.b, 0.001));
		vec3 n = mix(vec3(0.020, 0.036, 0.088), vec3(0.006, 0.012, 0.040), smoothstep(0.0, 0.7, d.y));
		n = mix(n, vec3(0.050, 0.068, 0.120) * (0.35 + min(l, 1.6) * 0.75), bulut * 0.85);
		if (!AT_CUBEMAP_PASS && kapali < 1.0) {
			float acik = (1.0 - bulut) * (1.0 - kapali) * smoothstep(0.02, 0.16, d.y);
			// Samanyolu: göğü bir uçtan öbürüne geçen soluk kuşak.
			float ku = dot(d, normalize(vec3(0.62, -0.48, 0.42)));
			float ky = exp(-ku * ku * 16.0);
			float toz = g2(vec2(atan(d.x, -d.z) * 5.0, d.y * 9.0)) * 0.6 + g2(vec2(atan(d.x, -d.z) * 14.0, d.y * 23.0)) * 0.4;
			n += vec3(0.055, 0.060, 0.105) * ky * toz * acik;
			n += vec3(0.85, 0.92, 1.10) * (yildiz(d, 95.0, 0.985) + yildiz(d, 170.0, 0.985 - 0.018 * ky) * 0.55) * acik;
			// Ay: yarıçapı 3 derece, lekeli yüzü ve yumuşak hâlesi.
			vec3 a = normalize(ay_yon);
			float m = dot(d, a);
			if (m > 0.80) {
				vec3 sag = normalize(cross(vec3(0.0, 1.0, 0.0), a));
				vec2 q = vec2(dot(d, sag), dot(d, cross(a, sag))) / 0.052;
				float u = length(q);
				float disk = 1.0 - smoothstep(0.96, 1.0, u);
				float leke = g2(q * 1.7 + 4.0) * 0.6 + g2(q * 4.1 + 9.0) * 0.4;
				vec3 yuz = vec3(1.02, 1.0, 0.92) * (0.62 + 0.42 * smoothstep(0.25, 0.7, leke)) * (1.0 - 0.25 * u * u);
				float gorun = 1.0 - bulut * 0.55;
				n = mix(n, yuz * gorun, disk * (1.0 - kapali));
				n += vec3(0.30, 0.38, 0.58) * (exp(-max(u - 1.0, 0.0) * 1.1) * 0.42 + exp(-max(u - 1.0, 0.0) * 0.28) * 0.16) * (1.0 - disk) * (1.0 - kapali);
			}
		}
		c = mix(c, n, gece);
	}
	if (gokkusagi > 0.0) {
		float aci = degrees(acos(clamp(dot(d, -normalize(vec3(gy.x, min(gy.y, 0.35), gy.z))), -1.0, 1.0)));
		float s = (aci - 39.0) / 4.0;
		if (s > 0.0 && s < 1.0 && d.y > 0.0) {
			vec3 r = clamp(abs(fract(0.78 - s * 0.78 + vec3(0.0, 0.6667, 0.3333)) * 6.0 - 3.0) - 1.0, 0.0, 1.0);
			c += r * smoothstep(0.0, 0.2, s) * smoothstep(1.0, 0.8, s) * 0.30 * gokkusagi * smoothstep(0.0, 0.05, d.y);
		}
	}
	c = mix(c, ufuk, exp(-max(d.y, 0.0) / max(pus * 0.5, 0.001)) * min(pus * 3.0, 1.0));
	// Ufkun hemen altı pus renginde kalır: haritanın bittiği yerden boşluğa bakınca kahverengi bir şerit görünmesin.
	COLOR = mix(c, alt, smoothstep(0.15, 0.6, -d.y));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	// OpenGL çizici gökyüzünün rengini sRGB sayar (sahnenin kalanı doğrusal): çevrilmezse gök gece gibi karanlık kalıyordu.
	COLOR = mix(pow(COLOR, vec3(1.0 / 2.4)) * 1.055 - 0.055, COLOR * 12.92, lessThan(COLOR, vec3(0.0031308)));
#endif
}
