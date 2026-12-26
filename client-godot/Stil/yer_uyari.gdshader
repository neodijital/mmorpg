// Büyük saldırının yerdeki alanı (Scripts/Entities/YerUyari.cs). Biçim gölgelendiricide hesaplanır: tek örgü, tek çizim.
// UV: alanın merkezine göre metre (x: sağ, y: ileri).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix, fog_disabled;

uniform int bicim = 0;          // 0 daire, 1 koni, 2 çizgi, 3 halka
uniform float yaricap = 4.0;    // çizgide boy
uniform float ic = 0.0;         // halkada güvenli orta
uniform float yari_aci = 0.8;   // konide yarım açı (radyan)
uniform float yari_en = 1.0;    // çizgide yarım genişlik
uniform float dolum = 0.0;      // 0..1
uniform float patlama = 0.0;    // 0..1 (dolduktan sonra)
uniform bool dost = false;      // oyuncunun kendi ışığı: yalnız dışa yayılan ince bir halka
uniform vec4 renk : source_color = vec4(1.0, 0.25, 0.1, 1.0);

void fragment() {
	vec2 p = UV;
	float r = length(p);
	float kenar;                // içeride artı: en yakın kenara uzaklık (m)
	float yol;                  // 0..1: dolumun ilerlediği yön
	if (bicim == 1) {
		float a = abs(atan(p.x, p.y));
		kenar = min(yaricap - r, r * sin(clamp(yari_aci - a, -1.57, 1.57)));
		yol = r / yaricap;
	} else if (bicim == 2) {
		kenar = min(yari_en - abs(p.x), min(p.y, yaricap - p.y));
		yol = p.y / yaricap;
	} else if (bicim == 3) {
		kenar = min(yaricap - r, r - ic);
		yol = (r - ic) / max(yaricap - ic, 0.01);
	} else {
		kenar = yaricap - r;
		yol = r / yaricap;
	}
	float yum = max(fwidth(kenar), 0.02);
	float iceri = smoothstep(-yum, yum, kenar);
	float cizgi = smoothstep(0.20 + yum, 0.10, abs(kenar - 0.10)) * iceri;
	float dolu = smoothstep(dolum + 0.015, dolum - 0.015, yol);
	float on = smoothstep(0.09, 0.0, abs(yol - dolum)) * step(yol, dolum + 0.09);   // ilerleyen parlak kenar
	float serit = smoothstep(0.42, 0.5, abs(fract((p.x + p.y) * 0.55 - TIME * 0.5) - 0.5) + 0.12);
	float hiz = mix(5.0, 16.0, dolum);
	float nabiz = 0.85 + 0.15 * sin(TIME * hiz);
	float a = iceri * (0.30 + serit * 0.08 + dolu * 0.28) + cizgi * 0.85 * nabiz + on * iceri * 0.5;
	vec3 c = mix(renk.rgb * 0.62, mix(renk.rgb, vec3(1.0), 0.25) * 1.4, max(cizgi, on * 0.7));
	if (patlama > 0.0) {
		float s = 1.0 - patlama;
		a = iceri * (0.62 * s * s) + cizgi * s;
		c = mix(renk.rgb * 1.2, vec3(1.0, 0.85, 0.65), s * s * 0.5);
	}
	if (dost) {
		float s = 1.0 - patlama;
		a = iceri * s * (smoothstep(0.9, 0.0, abs(r - yaricap * patlama)) * 0.5 + 0.06);
		c = renk.rgb;
	}
	ALBEDO = c;
	ALPHA = clamp(a, 0.0, 0.95) * renk.a;
}
