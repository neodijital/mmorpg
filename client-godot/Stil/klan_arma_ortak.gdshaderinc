// Klan armaları (Kale Savaşı): sancakta (klan_sancak) ve arayüzde (klan_arma) aynı çizim.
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
