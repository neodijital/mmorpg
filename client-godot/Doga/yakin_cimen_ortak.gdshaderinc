// Yakın çimenin gövdesi (YakinCimen.cs). İçeren dosya (yakin_cimen.gdshader: bölge zemini, yakin_cimen_ada.gdshader:
// Aurelia'nın adası) önce zemini örnekleyen işlevi tanımlar:
//   vec4 cimen_zemin(vec3 kok, vec3 n, vec3 kamera)  → rgb: zeminin o noktadaki rengi (stil_renk'ten önce),
//                                                      a: çimen bitmeyecek yer maskesi (yol, meydan, su, kaya, kar)
// ve noise_tex'i (zeminin gürültü dokusu) tanımlamış olur.
//
// Demet: 2-3 çapraz düzlem (YakinCimen.Mesh); UV.x 0..1 soldan sağa, UV.y 0 uç .. 1 dip. Her örnek (MultiMesh):
//   dönüşüm (konum, Y'de dönüş, boy), INSTANCE_CUSTOM = (zemin normali x, z, seyrelme sırası 0..1, rastgele 0..1).
// Oyuncudan uzaklaştıkça demetler sırayla söner (tam_oran'dan sonra), maskede küçülüp kaybolur: sönen demetin bütün
// köşeleri köke çöker, hiç piksel çizilmez. Rüzgâr: dalga + gürültü, uca doğru karesel artar (ruzgar = 0: kapalı).

global uniform vec3 cimen_merkez;     // yakın çimenin merkezi (oyuncu / kamera hedefi)
global uniform float cimen_yaricap;   // 0: yakın çimen yok

uniform sampler2D cimen_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform float hucre_h = 0.254;        // atlastaki bir hücrenin yüksekliği (UV); 4 hücre, 2x2
uniform float kirp_alt = 0.06;        // hücrenin altından kırpılan pay (Meshy görüntüsündeki toprak şeridi)
uniform float kirp_ust = 0.08;        // üstten (boş)
uniform vec3 uc_renk : source_color = vec3(1.0);   // dokunun rengiyle çarpılır
uniform float uc_acik = 1.15;         // uç, dip renginin bu kadar açığına doğru gider
uniform float doku_pay = 0.4;         // uçta dokunun kendi renginin payı
uniform float tam_oran = 0.6;         // yarıçapın bu oranına kadar tam sıklık
uniform float ruzgar = 1.0;           // 0: rüzgâr kapalı (Pil Tasarrufu)
uniform vec2 ruzgar_yon = vec2(0.8, 0.6);
uniform float ruzgar_guc = 0.13;      // uçtaki salınım (metre)
uniform float ruzgar_hiz = 1.7;

varying vec3 dip;
varying vec3 isik_n;      // ışık normali (dünya): zeminin normali, yaprağın yönünden biraz
varying vec2 atlas_uv;

void vertex() {
	vec3 kok = MODEL_MATRIX[3].xyz;
	vec4 ic = INSTANCE_CUSTOM;
	float d = distance(kok.xz, cimen_merkez.xz);
	float keep = 1.0 - smoothstep(cimen_yaricap * tam_oran, cimen_yaricap, d);
	float s = clamp((keep - ic.z * 0.88) / 0.12, 0.0, 1.0);
	vec3 gc = vec3(0.0);
	vec3 n = vec3(ic.x, sqrt(max(0.0, 1.0 - ic.x * ic.x - ic.y * ic.y)), ic.y);
	if (s > 0.0) {
		vec4 z = cimen_zemin(kok, n, CAMERA_POSITION_WORLD);
		gc = z.rgb;
		s *= 1.0 - smoothstep(0.35, 0.65, z.a);
	}
	dip = gc;
	float h = 1.0 - UV.y;
	vec3 off = (VERTEX - kok) * vec3(mix(0.6, 1.0, s), s, mix(0.6, 1.0, s));
	if (s <= 0.0) off = vec3(0.0);
	if (ruzgar > 0.0 && s > 0.0) {
		float g = textureLod(noise_tex, kok.xz * 0.025 - ruzgar_yon * TIME * 0.05, 0.0).r;
		float ph = dot(kok.xz, ruzgar_yon) * 0.45 - TIME * ruzgar_hiz;
		float sway = (0.55 + 0.45 * sin(ph)) * (0.3 + g * 1.4);
		float flut = sin(TIME * 4.3 + ic.w * 40.0) * 0.2;
		float k = ruzgar * ruzgar_guc * h * h * s;
		off.xz += (ruzgar_yon * sway + vec2(-ruzgar_yon.y, ruzgar_yon.x) * flut) * k;
		off.y -= k * sway * 0.3;
	}
	VERTEX = kok + off;
	// Işık: yaprak düzleminin değil, aşağı yukarı zeminin normali (arka yüzler kararmasın, zeminle aynı aydınlansın).
	isik_n = normalize(n + NORMAL * 0.25);

	// Atlas hücresi (2x2) ve yatay ayna: her demet farklı görünsün.
	float cell = floor(ic.w * 3.999);
	float ux = fract(ic.w * 7.31) > 0.5 ? 1.0 - UV.x : UV.x;
	vec2 o = vec2(mod(cell, 2.0) * 0.5 + 0.004, cell < 2.0 ? 0.496 - hucre_h : 0.996 - hucre_h);
	atlas_uv = o + vec2(ux * 0.492, mix(kirp_ust, 1.0 - kirp_alt, UV.y) * hucre_h);
}

void fragment() {
	vec4 t = texture(cimen_tex, atlas_uv);
	float h = 1.0 - UV.y;
	float lt = clamp(stil_luma(t.rgb) * 2.6, 0.6, 1.4);
	vec3 alt = dip * mix(1.0, lt, 0.5);
	vec3 uc = mix(dip * uc_acik, t.rgb * uc_renk, doku_pay);
	ALBEDO = stil_renk(mix(alt, uc, smoothstep(0.05, 0.85, h)), 0.12);
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	// Pikselde yazılır: iki yüzlü çizimde arka yüzün normali ters çevrilmesin.
	NORMAL = normalize((VIEW_MATRIX * vec4(isik_n, 0.0)).xyz);
}
