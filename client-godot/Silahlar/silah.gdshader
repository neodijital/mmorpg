// Özel silah malzemesi (Scripts/Entities/CharacterWeapon.cs). Meshy silahlarındaki mavi kristaller/runlar
// eşyanın rengine (tint) döner ve yavaşça nabız gibi parlar; metal kısımlar o renge hafifçe bürünür,
// kenarlarda aynı renkte ince bir hale olur. Haritası olan modelde kabartma ve temas gölgesi de çizilir (Orta ve Yüksek:
// 3 doku okuması); Düşük'te ve haritasız modelde tek doku okuması kalır.
shader_type spatial;
render_mode cull_disabled;

// Işık: ortak (karakterle aynı, Stil/toon_ortak.gdshaderinc). Bölge doygunluğu uygulanmaz (nadirlik rengi).
#define TOON_CANLI 1.0
#include "res://Stil/toon_ortak.gdshaderinc"
// Yükseltme ışıltısı (aura_power > 0 ise): kenar ve ağız boyunca EMISSION (Silahlar/isilti_ortak.gdshaderinc).
#include "res://Silahlar/isilti_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_disable;
uniform sampler2D orm_tex : filter_linear_mipmap, repeat_disable, hint_default_white;   // R: temas gölgesi, G: pürüzlülük
uniform float ayrinti = 0.0;          // 1: kabartma haritaları var (tools/meshy/kabartma_toplu.py)
uniform vec3 tint : source_color = vec3(1.0);
uniform float glow = 1.0;
// 1: eski "ozel_*" modeller, mavi kristaller eşyanın rengine döner. 0: model kendi renkleriyle (kızıl, buz, pembe...)
// görünür; parlak ve doygun kısımları (kristal, run, alev) kendi renginde ışır, eşyanın rengi yalnız nadir/unique'te
// kenar halesinde belirir.
uniform float tint_mix = 1.0;

void vertex() {
	aura_along = isilti_konum(VERTEX);
}

void fragment() {
	vec3 c = texture(albedo_tex, UV).rgb;
	float mx = max(c.r, max(c.g, c.b));
	float mn = min(c.r, min(c.g, c.b));
	float sat = mx > 0.001 ? (mx - mn) / mx : 0.0;
	// Kristal maskesi: doygun ve mavinin baskın olduğu pikseller.
	float blue = clamp((c.b - max(c.r, c.g)) * 5.0, 0.0, 1.0);
	float m = smoothstep(0.2, 0.55, sat) * blue;
	float lum = dot(c, vec3(0.299, 0.587, 0.114));
	vec3 gem = tint * (0.45 + lum * 1.2);
	vec3 metal = c * mix(vec3(1.0), tint, 0.45);
	float pulse = 0.75 + 0.25 * sin(TIME * 2.4);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	// Kendi renkli modelde ışıyan yerler: doygun ve parlak pikseller.
	float own = smoothstep(0.4, 0.75, sat) * smoothstep(0.35, 0.8, mx);
	vec3 albedo_t = mix(metal, gem, m);
	vec3 emis_t = tint * (m * 1.4 * pulse + rim * 0.6) * glow;
	vec3 emis_o = c * own * 0.9 * pulse * glow + tint * rim * 0.9 * max(glow - 1.0, 0.0);
	ALBEDO = canli_renk(mix(c, albedo_t, tint_mix));
	METALLIC = mix(0.45 * (1.0 - own), 0.55 * (1.0 - m), tint_mix);
	ROUGHNESS = mix(mix(0.5, 0.25, own), mix(0.38, 0.18, m), tint_mix);
	if (ayrinti > 0.5 && stil_kalite > 0.5) {
		vec2 orm = texture(orm_tex, UV).rg;
		NORMAL_MAP = texture(normal_tex, UV).rgb;
		ALBEDO *= mix(1.0, orm.r, 0.75);
		ROUGHNESS = clamp(ROUGHNESS + (orm.g - 0.85) * 0.6, 0.12, 0.75);   // 0,85: düz yer; oyuk mat, çıkıntı parlak
	}
	EMISSION = mix(emis_o, emis_t, tint_mix) + isilti_emission(aura_along, NORMAL, VIEW, TIME);
}
