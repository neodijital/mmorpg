// Gece, yağmur ve ıslaklık (Scripts/World/GunDongusu.cs ve HavaDurumu.cs → StilOrtam yazar).
// stil_hava: x gece (0 gündüz .. 1 gece), y yerin ıslaklığı, z yağan yağmur, w yapay ışık açık mı (Stil/yapay_isik.gdshaderinc).
global uniform vec4 stil_hava;

// Gökten yansıyan düz renkler (su yüzeyi gibi, ışık hesabına girmeyenler) gece kararır.
float gok_payi() {
	return mix(1.0, 0.13, stil_hava.x);
}

// Islak yer: renk koyulaşır, yüzey göğü yansıtır; cukur (0..1) olan yerde su birikir ve ayna gibi olur.
// duz: yüzeyin düzlüğü (dünya normalinin y'si). Doku okumaz.
// Dönen değer su birikintisinin payıdır (0..1): çağıran orada kabartmayı düzler.
float islat(inout vec3 alb, inout float puruz, inout float parlak, float cukur, float duz) {
	float k = stil_hava.y * smoothstep(0.55, 0.9, duz);
	if (k <= 0.0) return 0.0;
	float su = smoothstep(0.42, 0.62, cukur + (k - 1.0) * 0.35);
	alb *= 1.0 - k * mix(0.30, 0.55, su);
	puruz = mix(puruz, mix(0.55, 0.12, su), k);
	parlak = mix(parlak, mix(0.4, 1.0, su), k);
	return su * k;
}
