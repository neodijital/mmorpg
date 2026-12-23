// Büyü efektlerinin ortak parçaları: dosya dokusu istemeyen üç boyutlu gürültü ve ateş rengi.

float ef_karma(vec3 p) {
	p = fract(p * 0.1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

float ef_gurultu(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec2 e = vec2(0.0, 1.0);
	return mix(
		mix(mix(ef_karma(i), ef_karma(i + e.yxx), f.x), mix(ef_karma(i + e.xyx), ef_karma(i + e.yyx), f.x), f.y),
		mix(mix(ef_karma(i + e.xxy), ef_karma(i + e.yxy), f.x), mix(ef_karma(i + e.xyy), ef_karma(i + e.yyy), f.x), f.y), f.z);
}

float ef_bulut(vec3 p) {
	return ef_gurultu(p) * 0.65 + ef_gurultu(p * 2.3 + 7.1) * 0.35;
}

// 0: koyu kızıl, 0.5: turuncu, 1: sarı-beyaz (1'in üstü parıltıya girer).
vec3 ef_ates(float k) {
	k = clamp(k, 0.0, 1.0);
	return mix(mix(vec3(0.28, 0.02, 0.0), vec3(1.25, 0.26, 0.02), smoothstep(0.0, 0.45, k)),
	           vec3(2.2, 1.35, 0.5), smoothstep(0.45, 1.0, k));
}
