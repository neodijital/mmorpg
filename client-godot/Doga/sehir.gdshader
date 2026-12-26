// Şehrin içi (Island.cs → SehirZemini): surların içi baştan sona taş döşeli.
//   - her yer arnavut kaldırımı (küçük kare taşlar),
//   - dört kapıya giden caddeler büyük düz taş, iki yanında koyu granit bordür,
//   - ortada daire meydan: taşlar halka halka döşeli, ortada sekiz köşeli yıldız, aralarında pirinç (altın sarısı) şeritler,
//   - surların dibinde çimen şeritleri (taş kenarlı); kapıların önü açık.
// Telefon için: yalnız o yerdeki katman okunur; Düşük'te piksel başına en çok 4 doku okuması. Normal
// haritaları (_n) yalnız Orta ve Yüksek kademede ve kameraya 45 m'den yakın zeminde okunur (en çok 6; Doga/arazi_ortak.gdshaderinc).
// Işık: ortak (Stil/toon_ortak.gdshaderinc).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Doga/arazi_ortak.gdshaderinc"
#define TOON_BULUT
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
#ifdef ZEMIN_SADE   // Scripts/World/ZeminSade.cs: kabartma dokuları derlenmez
#define KABARTI(s, uv) vec4(0.5, 0.5, 1.0, 0.0)
#else
#define KABARTI(s, uv) texture(s, uv)
#endif
uniform sampler2D cobble : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D cobble_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D slab : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D slab_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D granite : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D granite_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif
uniform sampler2D grass : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
#ifndef ZEMIN_SADE
uniform sampler2D grass_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
#endif

uniform vec2 center = vec2(0.0);
uniform float half_size = 64.0;      // merkezden surun ortasına
uniform float plaza_r = 30.0;        // meydanın yarıçapı
uniform float avenue_w = 12.0;       // caddelerin genişliği (kapı genişliği)
uniform float lawn_w = 7.0;          // surların dibindeki çimen şeridi
uniform vec3 slab_tint = vec3(0.90, 0.85, 0.77);
uniform vec3 cobble_tint = vec3(0.86, 0.82, 0.76);
uniform vec3 brass : source_color = vec3(0.80, 0.62, 0.30);

varying vec3 wpos;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	gunes_payi = bulut_golgesi(wpos.xz, TIME);
}

void fragment() {
	vec2 p = wpos.xz;
	vec2 d = p - center;
	float ax = abs(d.x), az = abs(d.y);
	float r = length(d);
	float nBig = texture(noise_tex, p * 0.02).r;
	float nSm = texture(noise_tex, p * 0.11 + 0.5).r;

	vec3 col;
	vec3 nT = vec3(0.0, 0.0, 1.0);
	// Normal haritaları yalnız Orta ve Yüksek kademede yakında (kN > 0); yoksa düz ve hiç okunmaz.
	float kN = zemin_normal_yakin(wpos, CAMERA_POSITION_WORLD);
	float rough = 0.85;
	float spec = 0.35;
	float metal = 0.0;
	float ntile = 1.0;

	float edgeIn = half_size - max(ax, az);          // sura uzaklık
	float axis = min(ax, az);                        // en yakın caddenin ortasına uzaklık
	float hw = avenue_w * 0.5;

	if (r < plaza_r) {
		// Meydan: halka halka döşeme (kutupsal koordinatla), açı dikişinde mip hatası olmasın diye türevler elle.
		float ang = atan(d.y, d.x);
		float ringW = 3.2;
		vec2 uv = vec2(ang * max(r, 1.0) / 3.6, r / ringW);
		vec2 dx = dFdx(uv), dy = dFdy(uv);
		float k = max(r, 1.0) / 3.6;
		float ax2 = dFdx(ang), ay2 = dFdy(ang);
		ax2 -= sign(ax2) * step(3.14159, abs(ax2)) * 6.28318;
		ay2 -= sign(ay2) * step(3.14159, abs(ay2)) * 6.28318;
		dx.x = ax2 * k; dy.x = ay2 * k;
		// Her halka biraz kaydırılır ki taş ekleri alt alta gelmesin.
		float ring = floor(r / ringW);
		uv.x += ring * 0.37;
		col = textureGrad(slab, uv, dx, dy).rgb * slab_tint;
#ifndef ZEMIN_SADE
		if (kN > 0.0) nT = nrm_unpack(textureGrad(slab_n, uv, dx, dy));
#endif
		col *= 0.93 + 0.1 * mod(ring, 2.0);
		// Halka normallerini döndür (dokunun u'su teğet, v'si yarıçap yönünde).
		vec2 tdir = vec2(-sin(ang), cos(ang)), rdir = vec2(cos(ang), sin(ang));
		vec2 nxz = tdir * nT.x - rdir * nT.y;
		nT = vec3(nxz.x, -nxz.y, nT.z);   // nrm_top'un beklediği (x, -z) düzenine çevir

		// Ortadaki yıldız: 45° dönük iki karenin birleşimi (sekiz köşeli), içi açık mermer, çevresi koyu granit.
		if (r < 7.0) {
			vec2 q1 = abs(d);
			vec2 q2 = abs(rot2(d, 0.785398));
			float sd = min(max(q1.x, q1.y), max(q2.x, q2.y)) - 3.6;   // < 0: yıldızın içi
			vec3 g = texture(granite, p / 4.0).rgb;
			vec3 gn = vec3(0.0, 0.0, 1.0);
			if (kN > 0.0) gn = nrm_unpack(KABARTI(granite_n, p / 4.0));
			vec3 marble = g * vec3(1.25, 1.18, 1.05);
			vec3 dark = g * vec3(0.42, 0.42, 0.47);
			col = mix(marble, dark, smoothstep(-0.04, 0.04, sd));
			nT = gn;
			rough = 0.45;
			float sEdge = 1.0 - smoothstep(0.05, 0.12, abs(sd));
			col = mix(col, brass, sEdge);
			metal = sEdge * 0.85;
		}
		// Pirinç halkalar: yıldızın çevresinde, meydanın ortasında ve kenarında.
		float b = 0.0;
		b = max(b, 1.0 - smoothstep(0.10, 0.18, abs(r - 7.0)));
		b = max(b, 1.0 - smoothstep(0.08, 0.15, abs(r - plaza_r * 0.58)));
		b = max(b, 1.0 - smoothstep(0.12, 0.20, abs(r - (plaza_r - 1.6))));
		col = mix(col, brass * (0.9 + nSm * 0.2), b);
		metal = max(metal, b * 0.85);
		rough = mix(rough, 0.32, b);
		// Kenar bandı: koyu granit.
		float band = smoothstep(plaza_r - 1.4, plaza_r - 1.3, r);
		if (band > 0.0) {
			vec3 g = texture(granite, p / 3.0).rgb * vec3(0.62, 0.62, 0.66);
			col = mix(col, g, band);
		}
	} else if (axis < hw + 0.9 && edgeIn > -4.0) {
		// Cadde: büyük taşlar, kenarında granit bordür.
		vec2 uv = (ax < az ? p.yx : p) / 3.6;
		col = texture(slab, uv).rgb * slab_tint * 0.95;
		if (kN > 0.0) nT = nrm_unpack(KABARTI(slab_n, uv));
		if (ax < az) nT = vec3(-nT.y, -nT.x, nT.z);
		float curb = smoothstep(hw - 0.1, hw, axis);
		if (curb > 0.0) {
			vec3 g = texture(granite, p / 2.0).rgb * vec3(0.6, 0.6, 0.64);
			col = mix(col, g, curb);
		}
	} else if (edgeIn < lawn_w + 0.6 && edgeIn > -2.0) {
		// Surların dibinde çimen, kenarında taş bordür.
		vec2 ug = p / 3.0;
		col = texture(grass, ug).rgb * vec3(0.62, 0.76, 0.46);
		col *= 0.85 + nBig * 0.3;
		if (kN > 0.0) nT = nrm_unpack(KABARTI(grass_n, ug));
		rough = 0.95;
		spec = 0.2;
		float curb = smoothstep(lawn_w - 0.05, lawn_w + 0.05, edgeIn);
		if (curb > 0.0) {
			vec3 g = texture(granite, p / 2.0).rgb * vec3(0.75, 0.73, 0.72);
			col = mix(col, g, curb);
			nT = mix(nT, vec3(0.0, 0.0, 1.0), curb);
			rough = mix(rough, 0.7, curb);
		}
	} else {
		// Her yer: arnavut kaldırımı.
		vec2 uv = p / 2.6;
		col = texture(cobble, uv).rgb * cobble_tint;
		if (kN > 0.0) nT = nrm_unpack(KABARTI(cobble_n, uv));
		rough = 0.9;
		// Tek düze durmasın: geniş aşınmış (sıcak, açık) ve nemli (soğuk, koyu) alanlar, nemlinin içinde taş aralarında yosun.
		// Yeni okuma yok: yukarıdaki iki gürültü.
		float leke = smoothstep(0.36, 0.64, nBig * 0.7 + nSm * 0.3);
		float ara = 1.0 - smoothstep(0.04, 0.16, dot(col, vec3(0.333)));   // koyu derz
		col *= mix(vec3(0.80, 0.84, 0.88), vec3(1.10, 1.05, 0.97), leke);
		col = mix(col, vec3(0.10, 0.13, 0.05), ara * (1.0 - leke) * smoothstep(0.40, 0.62, nSm) * 0.4);
	}

	// Kir ve eskime: büyük lekeler, surların ve meydan kenarının dibi biraz koyu.
	col *= 0.88 + nBig * 0.22;
	col *= mix(0.78, 1.0, smoothstep(0.0, 4.0, edgeIn));

	vec3 N = nrm_top(nT, vec3(0.0, 1.0, 0.0), kN);
	ALBEDO = stil_renk(col);
	ROUGHNESS = rough;
	SPECULAR = spec;
	float birikinti = islat(ALBEDO, ROUGHNESS, SPECULAR, nBig * 0.65 + nSm * 0.35 + 0.06, 1.0);
	// Sokakta ayak basan yer açık kalır, surların dibinde ve meydanın kenarında kar birikir.
	// Desen çevredeki kaldırım ve pazar döşemesiyle aynı (Kale/meshy_detay.gdshader): aralarındaki sınır karda belli olmasın.
	if (stil_kar > 0.0) {
		float desen = vnoise(p * 0.23) * 0.55 + vnoise(p * 1.3) * 0.45;
		birikinti = max(birikinti, 0.8 * kar_yer(ALBEDO, ROUGHNESS, SPECULAR, desen, 0.55 + 0.22 * (1.0 - smoothstep(4.0, 12.0, edgeIn)), 1.0));
	}
	METALLIC = metal * (1.0 - birikinti);
	NORMAL = normalize((VIEW_MATRIX * vec4(mix(N, vec3(0.0, 1.0, 0.0), birikinti * 0.92), 0.0)).xyz);
}
