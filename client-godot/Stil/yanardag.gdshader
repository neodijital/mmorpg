// Kül Dağları'nın yanardağı (Scripts/World/Yanardag.cs). Işık elle: uzaktaki tek dağ için gölge ve ortam hesabı gerekmez.
// Köşe rengi: r oluk (0 dip, 1 sırt), g ağzın içi, b tepeye yakınlık. Lav yalnız birkaç olukta ince ince akar; parlaklığı
// glow eşiğinin altında (Yavuz 21.12.2026: lav çok parlak ve yapay durmasın).
shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, shadows_disabled;

#include "res://Stil/yanardag_ortak.gdshaderinc"
#include "res://Doga/arazi_ortak.gdshaderinc"
#include "res://Stil/hava.gdshaderinc"

global uniform vec3 stil_gunes_yon;
uniform vec3 kaya : source_color = vec3(0.30, 0.25, 0.23);
uniform vec3 pus : source_color = vec3(0.46, 0.41, 0.385);   // ufkun rengi: eteğe doğru dağ pusa karışır
uniform vec3 lav : source_color = vec3(1.0, 0.36, 0.08);

varying vec3 yer;
varying vec3 nrm;

void vertex() {
	yer = VERTEX;
	nrm = NORMAL;
	VERTEX = (inverse(MODEL_MATRIX) * vec4(yakina_cek((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, CAMERA_POSITION_WORLD), 1.0)).xyz;
}

void fragment() {
	float aci = atan(yer.z, yer.x);
	float ince = vnoise(vec2(aci * 22.0 + 80.0, yer.y * 0.035)) * 0.6 + vnoise(vec2(aci * 60.0 + 190.0, yer.y * 0.09)) * 0.4;
	float isik = max(dot(normalize(nrm), normalize(stil_gunes_yon)), 0.0);
	vec3 c = kaya * (0.42 + 0.75 * isik) * (0.55 + 0.45 * COLOR.r) * (0.75 + 0.5 * ince) * mix(1.0, 0.25, stil_hava.x);
	// Akıntı: seçilmiş birkaç yönde, ağızdan aşağı daralan, kıvrılan damar; aşağıda soğuyup kararır.
	float kol = 0.0;
	for (int i = 0; i < 5; i++) {
		float y0 = float(i) * 1.2566 + 0.35 * sin(float(i) * 7.3);
		float kiv = (vnoise(vec2(yer.y * 0.018 + float(i) * 9.0, 3.0)) - 0.5) * 0.42 + (vnoise(vec2(yer.y * 0.06 + float(i) * 5.0, 8.0)) - 0.5) * 0.12;
		float d = abs(mod(aci - y0 - kiv + PI, TAU) - PI);
		float boy = 0.35 + 0.45 * fract(float(i) * 0.618 + 0.2);       // akıntının aşağı ne kadar indiği
		float s = smoothstep(1.0 - boy, 1.0 - boy + 0.35, COLOR.b);
		kol = max(kol, (1.0 - smoothstep(0.010, 0.045, d)) * s);
	}
	float ak = vnoise(vec2(aci * 40.0, yer.y * 0.05 + TIME * 0.25));
	float sicak = clamp(kol * (0.45 + 0.75 * ak), 0.0, 1.0);
	c = mix(c, vec3(0.05, 0.035, 0.03), kol * 0.6);
	c += lav * sicak * sicak * 0.85;
	// Ağzın içi ve kenarı aşağıdaki lavdan kızarır.
	c += lav * (COLOR.g * 0.7 + smoothstep(0.93, 1.0, COLOR.b) * 0.10) * (0.85 + 0.15 * sin(TIME * 0.7));
	// Pus: etek tamamen ufka karışır, tepe daha net.
	float p = mix(0.92, 0.50, smoothstep(10.0, 260.0, yer.y));
	c = mix(c, pus * mix(1.0, 0.16, stil_hava.x), p * (1.0 - 0.55 * sicak));
	ALBEDO = c;
}
