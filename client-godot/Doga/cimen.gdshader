// Rüzgârda sallanan 3B çimen (Scripts/World/Cimen.cs). Her örnek 7-10 yapraklı bir tutam; doku yok, saydamlık yok.
// UV.y: yaprağın dibi 0, ucu 1. Örnek rengi: rgb yaprağın rengi, a tutamın sırası (0..1): sırası büyük olan yakında
// kaybolur, böylece çimen uzağa doğru seyrelir ve kenarda küçülerek biter.
// Yaprağın yüzeyi neredeyse yukarı bakar sayılır: tutamlar tek tek değil, zeminin devamı gibi ışık alır.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;

#include "res://Stil/bulut.gdshaderinc"
#include "res://Stil/hava.gdshaderinc"
#include "res://Stil/yapay_isik.gdshaderinc"

uniform vec3 oyuncu = vec3(0.0, -1000.0, 0.0);   // karakterin yeri: seyrelme buraya göre, bastığı yerde çimen yana yatar
uniform float mesafe = 22.0;                     // çimenin bittiği uzaklık (m)

varying vec3 renk;
varying float boy;
varying vec3 yapay;

void vertex() {
	boy = UV.y;
	vec3 taban = MODEL_MATRIX[3].xyz;
	float d = distance(taban.xz, oyuncu.xz) / mesafe;
	// Cimen.cs → Gorunen aynı payı hesaplar (görünmeyecek örnekler hiç çizilmez).
	float olcek = smoothstep(0.0, 0.15, 1.0 - 0.65 * COLOR.a - d);
	olcek *= smoothstep(1.0, 3.0, distance(taban, CAMERA_POSITION_WORLD));   // merceğin önünü kapatmasın
	VERTEX *= vec3(olcek * (1.0 + 0.7 * d), olcek, olcek * (1.0 + 0.7 * d));   // uzakta az ama geniş yaprak
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float e = boy * boy * olcek;
	float g = sin(w.x * 0.35 + TIME * 1.7) * 0.6 + sin(w.z * 0.9 + w.x * 0.6 + TIME * 2.9) * 0.4;
	vec3 it = vec3(g * 0.10, 0.0, g * 0.05) * e;
	vec2 kac = w.xz - oyuncu.xz;
	float u = length(kac);
	float bas = (1.0 - smoothstep(0.15, 0.75, u)) * (1.0 - smoothstep(0.5, 1.5, abs(w.y - oyuncu.y)));
	it.xz += kac / max(u, 0.05) * bas * 0.28 * boy;
	it.y -= bas * 0.18 * boy;
	VERTEX += it * mat3(MODEL_MATRIX) / max(dot(MODEL_MATRIX[1].xyz, MODEL_MATRIX[1].xyz), 0.0001);   // dünya → örnek
	yapay = stil_hava.w > 0.0 ? yapay_isik(w, vec3(0.0, 1.0, 0.0)) : vec3(0.0);
	NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.75));
	renk = COLOR.rgb * mix(1.0, bulut_golgesi(taban.xz, TIME), 0.7);   // gökten gelen ışık kalır
}

void fragment() {
	vec3 c = renk * mix(0.30, 1.0, boy);
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	// OpenGL çizici ALBEDO'yu sRGB sayar (dokular orada çevrilmeden okunur); renk ise doğrusal geliyor.
	c = pow(c, vec3(1.0 / 2.2)) * 0.86;
#endif
	ALBEDO = c;
	EMISSION = renk * mix(0.30, 1.0, boy) * yapay;
	AO = mix(0.35, 1.0, boy);
	ROUGHNESS = 0.9;
	BACKLIGHT = renk * mix(0.30, 1.0, boy) * 0.28 * boy;     // güneş yaprağın içinden geçer
	// Çizici cull_disabled'da arka yüzün normalini kendisi çevirir; çimende iki yüz de yukarı baksın.
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
