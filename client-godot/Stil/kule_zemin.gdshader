// Nöbet Kulesi'nin tepesi (Scripts/World/KuleSahnesi.cs): taş döşeme halkalar, aralarında altın kakma ve ortada Güneş Mührü.
// Kakmanın ışığı kuşağın renginde yanar; bekçi katında güçlenir. Desen hesapla çizilir, taş dokusu iki okumadır.
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#include "res://Doga/arazi_ortak.gdshaderinc"

uniform sampler2D tas : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tas_n : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D levha : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 ton : source_color = vec3(0.80, 0.76, 0.72);
uniform vec3 isik : source_color = vec3(1.0, 0.7, 0.25);
uniform float guc = 0.7;       // kakmanın ışığı
uniform float dalga = -1.0;    // 0..1: kat bitince ortadan dışa yayılan parlaklık

varying vec2 yer;

void vertex() {
	yer = VERTEX.xz;
}

float cizgi(float d, float en, float yum) {
	return smoothstep(en + yum, en - yum, abs(d));
}

void fragment() {
	float r = length(yer);
	float a = atan(yer.x, yer.y);
	float yum = max(fwidth(r), 0.004);
	// Dış halka kutupsal döşenir: taşlar kulenin yuvarlağını izler. İçerisi düz döşeme.
	float dis = step(13.6, r);
	vec2 kutup = vec2(a / TAU * 16.0, r / 5.2);
	vec2 duz = yer / 5.0;
	vec2 uv = mix(duz, kutup, dis);
	vec2 dx = mix(dFdx(duz), dFdx(yer) / 5.2, dis), dy = mix(dFdy(duz), dFdy(yer) / 5.2, dis);
	vec3 c = mix(textureGrad(tas, uv, dx, dy).rgb, textureGrad(levha, uv, dx, dy).rgb, dis);
	c = mix(vec3(luma(c)), c, 0.55) * ton;
	c *= 0.86 + 0.28 * vnoise(yer * 0.35);
	// Ortadaki mühür levhası daha koyu, dış kenar gölgeli.
	c *= mix(0.62, 1.0, smoothstep(4.6, 6.4, r));
	c *= 1.0 - 0.35 * smoothstep(18.6, 20.6, r);

	// Kakma: halkalar, sekiz parçanın sekiz ışını, aralarda ince ışınlar, ortada güneş.
	float k = 0.0;
	k = max(k, cizgi(r - 13.6, 0.10, yum));
	k = max(k, cizgi(r - 19.4, 0.07, yum));
	k = max(k, cizgi(r - 6.4, 0.11, yum));
	k = max(k, cizgi(r - 5.9, 0.04, yum));
	k = max(k, cizgi(r - 2.0, 0.09, yum));
	float d8 = (fract(a / TAU * 8.0) - 0.5) / 8.0 * TAU * r;             // ışına yandan uzaklık (m)
	float en8 = mix(0.42, 0.02, smoothstep(6.4, 13.4, r));
	float isin = cizgi(d8, en8, yum) - cizgi(d8, max(en8 - 0.09, 0.0), yum) * 0.75;
	k = max(k, isin * step(6.4, r) * step(r, 13.5));
	float d8b = (fract(a / TAU * 8.0 + 0.5) - 0.5) / 8.0 * TAU * r;
	k = max(k, cizgi(d8b, 0.035, yum) * step(6.4, r) * step(r, 11.0));
	k = max(k, cizgi(length(vec2(d8b, r - 11.35)), 0.30, yum) * step(6.4, r) * step(r, 13.0));  // sekiz mühür yuvası
	float gun = 2.0 + 3.3 * pow(abs(cos(a * 8.0)), 2.2);                 // güneşin dişleri
	float gf = r - gun;                                                  // eğik giden çizginin gerçek uzaklığı: eğime bölünür
	gf *= yum / max(length(vec2(dFdx(gf), dFdy(gf))), yum);
	k = max(k, cizgi(gf, 0.075, yum) * step(2.0, r) * step(r, 5.7) * smoothstep(0.22, 0.08, yum));
	k = max(k, smoothstep(2.0, 1.2, r) * 0.45);
	k = clamp(k, 0.0, 1.0);

	float nabiz = 0.88 + 0.12 * sin(TIME * 1.7 - r * 0.35);
	float d = dalga >= 0.0 ? smoothstep(2.6, 0.0, abs(r - dalga * 24.0)) * (1.0 - dalga) : 0.0;
	ALBEDO = mix(c, vec3(0.78, 0.55, 0.22), k * 0.85);
	METALLIC = k * 0.55;
	ROUGHNESS = mix(0.92, 0.38, k);
	SPECULAR = 0.35;
	float yk = zemin_normal_yakin((MODEL_MATRIX * vec4(yer.x, 0.0, yer.y, 1.0)).xyz, CAMERA_POSITION_WORLD) * (1.0 - k) * (1.0 - dis);
	if (yk > 0.0) {
		vec3 n = nrm_unpack(texture(tas_n, uv));
		NORMAL = normalize((VIEW_MATRIX * vec4(nrm_top(n, vec3(0.0, 1.0, 0.0), 0.9 * yk), 0.0)).xyz);
	}
	EMISSION = isik * (k * guc * nabiz + d * (0.35 + k * 1.8));
}
