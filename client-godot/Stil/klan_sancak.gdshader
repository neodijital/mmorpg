// Kale Savaşı sancağı (KaleSahnesi.cs): yukarıdaki kola asılı, rüzgârda salınan uzun bez. Rengi ve arması yeri tutan klanın
// (Kale.cs); arma renge ek işarettir: 1 kule, 2 hilal, 3 meşe, 4 güneş, 0 boş (sahipsiz, solmuş bez).
// Mesh: PlaneMesh (Z'ye bakan), UV.y yukarıdan aşağı. boy: bezin en ve boyu (m).
shader_type spatial;
render_mode cull_disabled;

#include "res://Stil/toon_ortak.gdshaderinc"

uniform vec3 renk : source_color = vec3(0.42, 0.40, 0.37);
uniform vec3 eski : source_color = vec3(0.42, 0.40, 0.37);   // el değiştirirken önceki renk
uniform int arma = 0;
uniform int eski_arma = 0;
uniform float gecis = 1.0;                                   // 0 → 1: yeni renk yukarıdan aşağı iner
uniform vec2 boy = vec2(2.2, 5.0);
uniform float salinim = 1.0;

varying float egim;
varying float faz;

float dalga(vec2 u, float t) {
	float k = u.y * u.y;   // üstü kola bağlı
	return (sin(u.y * 5.0 - t * 1.9 + faz) * 0.20 + sin(u.y * 11.0 - t * 3.3 + u.x * 2.0 + faz) * 0.06 + sin(u.x * 7.0 + t * 1.3 + faz) * 0.05) * k * salinim;
}

void vertex() {
	faz = fract(MODEL_MATRIX[3].x * 0.137 + MODEL_MATRIX[3].z * 0.291) * 6.2832;
	float t = TIME, d = dalga(UV, t), e = 0.03;
	float ey = (dalga(UV + vec2(0.0, e), t) - d) / e / boy.y;
	float ex = (dalga(UV + vec2(e, 0.0), t) - d) / e / boy.x;
	egim = ey * boy.y;
	VERTEX.z += d;
	VERTEX.x += sin(t * 0.8 + faz) * 0.05 * UV.y * UV.y * boy.x * salinim;
	NORMAL = normalize(vec3(-ex, ey, 1.0));
}

float kutu(vec2 p, vec2 b) { vec2 d = abs(p) - b; return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0); }

// Armalar: işaretli uzaklık (içi eksi), yaklaşık ±1 birimlik alan.
float arma_sekli(int a, vec2 p) {
	if (a == 1) {   // kule: gövde, üç diş, kemerli kapı
		float g = min(kutu(p - vec2(0.0, 0.12), vec2(0.42, 0.62)), kutu(p - vec2(0.0, -0.44), vec2(0.6, 0.16)));
		g = min(g, kutu(p - vec2(0.0, 0.80), vec2(0.6, 0.1)));
		vec2 q = vec2(abs(p.x), p.y);
		g = min(g, min(kutu(q - vec2(0.48, -0.72), vec2(0.12, 0.16)), kutu(p - vec2(0.0, -0.72), vec2(0.14, 0.16))));
		float kapi = min(kutu(p - vec2(0.0, 0.55), vec2(0.17, 0.2)), length(p - vec2(0.0, 0.35)) - 0.17);
		return max(max(g, -kapi), -kutu(p - vec2(0.0, -0.12), vec2(0.06, 0.15)));
	}
	if (a == 2) {   // hilal ve yıldız
		float h = max(length(p - vec2(-0.08, 0.0)) - 0.86, -(length(p - vec2(0.26, 0.0)) - 0.70));
		vec2 q = p - vec2(0.42, 0.0);
		float ac = atan(q.y, q.x), n = cos(floor(0.5 + ac / 1.2566) * 1.2566 - ac) * length(q);
		float y = n + abs(sin(floor(0.5 + ac / 1.2566) * 1.2566 - ac)) * length(q) * 0.75 - 0.27;
		return min(h, y);
	}
	if (a == 3) {   // meşe: üç yuvarlak taç, gövde, kökler
		vec2 q = vec2(abs(p.x), p.y);
		float t = min(length(p - vec2(0.0, -0.48)) - 0.42, length(q - vec2(0.44, -0.08)) - 0.38);
		t = min(t, length(p - vec2(0.0, 0.0)) - 0.34);
		t = min(t, kutu(p - vec2(0.0, 0.5), vec2(0.10, 0.42)));
		return min(t, kutu(q - vec2(0.24, 0.86), vec2(0.26, 0.06)));
	}
	// güneş: göbek ve on iki ışın
	float r = length(p), ac = atan(p.y, p.x), s = 6.2832 / 12.0;
	float k = abs(mod(ac + s * 0.5, s) - s * 0.5) * r;
	float uz = mod(floor((ac + s * 0.5) / s), 2.0) < 0.5 ? 0.96 : 0.76;
	float isin = max(k - (uz - r) * 0.24, 0.50 - r);
	return min(r - 0.42, isin);
}

vec4 desen(vec2 u, vec3 bez, int a, float px) {   // rgb, a: altın payı
	vec2 m = (u - 0.5) * boy;
	float kenar = min(boy.x * 0.5 - abs(m.x), 0.0 + m.y + boy.y * 0.5);
	float alt = boy.y * (0.86 + 0.13 * (1.0 - abs(u.x - 0.5) * 2.0)) - u.y * boy.y;   // sivri uç
	kenar = min(kenar, alt * 0.85);
	float serit = smoothstep(px, -px, abs(kenar - 0.17) - 0.045) + smoothstep(px, -px, abs(kenar - 0.27) - 0.015);
	vec3 c = mix(bez, bez * 0.55, smoothstep(0.13 + px, 0.13 - px, kenar));
	float altin = serit;
	if (a > 0) {
		float o = boy.x * 0.33;
		vec2 p = (m - vec2(0.0, -boy.y * 0.08)) / o;
		float s = arma_sekli(a, p) * o;
		altin = max(altin, smoothstep(px, -px, s));
		c *= 1.0 - 0.35 * smoothstep(0.10, 0.0, abs(s)) * step(0.0, s);              // işlemenin gölgesi
		// Armanın altında ve üstünde ince baklava dizisi.
		vec2 b = vec2(mod(m.x + 0.14, 0.28) - 0.14, abs(m.y + boy.y * 0.08) - o * 1.5);
		altin = max(altin, smoothstep(px, -px, abs(b.x) + abs(b.y) - 0.07) * step(abs(m.x), boy.x * 0.32));
	}
	return vec4(c, altin);
}

void fragment() {
	vec2 u = UV;
	float uc = 0.86 + 0.13 * (1.0 - abs(u.x - 0.5) * 2.0);
	// Savaş görmüş bez: ucu yer yer saçaklı.
	float sacak = sin(u.x * 61.0) * sin(u.x * 23.0 + 1.0) * 0.008;
	if (u.y > uc + sacak) discard;
	float px = max(fwidth(u.x * boy.x), fwidth(u.y * boy.y)) * 0.75;
	float in_ = gecis * 1.25 - 0.12 + sin(u.x * 9.0) * 0.03;
	bool yeni = u.y < in_;
	vec4 d = yeni ? desen(u, renk, arma, px) : desen(u, eski, eski_arma, px);
	// Dokuma yakında görünür; kir ve solma büyük lekeler hâlinde.
	vec2 ip = u * boy * 95.0;
	float yakin = clamp(1.0 - fwidth(ip.x) * 0.9, 0.0, 1.0);
	float iplik = mix(1.0, 0.86 + 0.14 * sin(ip.x * 6.2832) * sin(ip.y * 6.2832), yakin);
	float leke = 0.86 + 0.14 * sin(u.x * 5.0 + sin(u.y * 9.0 + faz) * 1.9 + faz);
	leke *= mix(1.0, 0.68, smoothstep(0.72, 1.0, u.y));
	float altin = clamp(d.a, 0.0, 1.0);
	vec3 sirma = vec3(0.52, 0.33, 0.09) * (0.8 + 0.35 * abs(sin((u.x * boy.x + u.y * boy.y) * 70.0)) * yakin);
	ALBEDO = stil_renk(mix(d.rgb * iplik, sirma, altin) * leke * (0.84 + 0.16 * cos(egim * 2.2)));
	ROUGHNESS = mix(0.92, 0.45, altin);
	METALLIC = altin * 0.55;
	SPECULAR = mix(0.15, 0.5, altin);
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
