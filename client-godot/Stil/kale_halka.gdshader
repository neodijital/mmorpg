// Kale Savaşı'nda taht ve kule dairelerinin yerdeki halkası (KaleSahnesi.cs). İnce çizgi yeri tutan klanın renginde;
// ele geçirilirken kuzeyden saat yönünde alanın rengiyle dolar, iki klan birden içerideyse yanıp söner.
// Mesh: halka biçimli düz örgü; UV.x 0 iç, 1 dış kenar, UV.y 0..1 tur.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec3 sahip : source_color = vec3(0.8, 0.78, 0.7);
uniform vec3 alan : source_color = vec3(1.0);
uniform float pay = 0.0;
uniform float cekisme = 0.0;
uniform float yaricap = 12.0;

void fragment() {
	float x = UV.x * 1.1;                 // m
	float px = fwidth(x) + 0.004;
	float cizgi = smoothstep(px, -px, abs(x - 0.86) - 0.05);
	float tur = UV.y;
	// Kısa çentikler: yere işlenmiş taş işareti gibi.
	float c = abs(fract(tur * 48.0) - 0.5) / 48.0 * 6.2832 * yaricap;
	float centik = smoothstep(0.05 + px, 0.05 - px, c) * step(abs(x - 0.66), 0.12);
	float ic = smoothstep(0.0, 0.8, x) * smoothstep(0.86, 0.8, x) * 0.16;   // içeri doğru sönen renk
	float a = max(max(cizgi * 0.9, centik * 0.7), ic);
	vec3 r = sahip;
	if (pay > 0.0) {
		float dolu = step(tur, pay);
		float bant = smoothstep(px, -px, abs(x - 0.50) - 0.30);
		float nab = mix(0.86 + 0.14 * sin(TIME * 6.0 - tur * 40.0), 0.35 + 0.65 * step(0.5, fract(TIME * 2.2)), cekisme);
		r = mix(r, alan, dolu * bant);
		a = max(a, bant * mix(0.16, 0.85 * nab, dolu));
	} else if (cekisme > 0.0) a *= 0.5 + 0.5 * step(0.5, fract(TIME * 2.2));
	ALBEDO = min(r * 0.85, vec3(0.95));
	ALPHA = a;
}
