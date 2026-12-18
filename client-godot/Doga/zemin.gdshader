// Bölge zemini (arazi): dik yamaçlarda ve dağların yükseklerinde kaya dokusu; ana doku + lekeler halinde ikinci doku + yol/meydan dokusu (+ bataklıkta su birikintileri).
// Dokular dünya koordinatıyla (metre) döşenir; tekrar eden desen, aynı dokunun döndürülmüş ikinci
// örneğiyle ve büyük ölçekli parlaklık farkıyla gizlenir. Telefon için: piksel başına 6 doku okuması, normal harita yok.
// Renk ve maskeler Doga/zemin_ortak.gdshaderinc'te (yakın çimen de aynısını kullanır).
// Işık: ortak toon stili, arazi için geniş bant geçişli (Stil/toon_ortak.gdshaderinc, TOON_YUMUSAK).
shader_type spatial;
render_mode diffuse_lambert, specular_schlick_ggx;

#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) texture(s, uv)
#include "res://Doga/zemin_ortak.gdshaderinc"

varying vec2 wpos;
varying float wy;
varying vec3 wnorm;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wpos = w.xz;
	wy = w.y;
	wnorm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	ZeminOrnek z = zemin_ornek(wpos, wy, wnorm);
	ALBEDO = stil_renk(z.col, 0.12);
	ROUGHNESS = z.rough;
	SPECULAR = z.spec;
	if (z.lava > 0.0) {
		// Lavın üstünde soğumuş kabuk lekeleri; aralarından akkor parlar.
		float crust = smoothstep(0.55, 0.75, z.n_small);
		ALBEDO = mix(ALBEDO, water_color * mix(0.7, 0.12, crust), z.lava);
		EMISSION = water_color * water_glow * z.lava * (1.0 - crust * 0.85) * (0.8 + z.n_mid * 0.4);
		ROUGHNESS = mix(z.rough, 0.6, z.lava);
	}
}
