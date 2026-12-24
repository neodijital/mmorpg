// Bulut gölgeleri: açık arazide yavaşça gezen geniş, yumuşak kararma. Köşe başına hesaplanır (lekeler 60-100 m), doku
// okuması ve piksel yükü yok. Dönen değer güneş ışığının çarpanı: 1 açık, 1 - stil_bulut bulutun altı.
// stil_bulut: bölgenin payı (bolge_paletleri.json → bulut; Scripts/World/Stil.cs yazar).
global uniform float stil_bulut;

// Sinüs yerine aynı biçimde yumuşak dalga (-1..1, bir dönem = 1): köşe başına ucuz.
vec2 bulut_dalga(vec2 x) {
	vec2 f = abs(fract(x) * 2.0 - 1.0);
	return f * f * (6.0 - 4.0 * f) - 1.0;
}

float bulut_golgesi(vec2 xz, float zaman) {
	vec2 q = xz * 0.0062 + vec2(0.016, 0.008) * zaman;                // lekeler ~80 m, rüzgâr saniyede ~3 m
	vec2 a = bulut_dalga(q + 0.13 * bulut_dalga(q.yx * 1.31 + vec2(0.27, 0.65)));   // düzenli kareler değil, bükülmüş lekeler
	return 1.0 - stil_bulut * smoothstep(0.0, 0.3, a.x * a.y);
}
