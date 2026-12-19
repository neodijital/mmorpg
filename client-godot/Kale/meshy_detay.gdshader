// Hazır kale (Harita/<ad>_kale.glb: Meshy kalesi, anıt, evler): Meshy'nin tek renk dokusu yakından bulanık (210 m'lik kale
// tek 4096 px dokuda). Rengi o dokudan gelir; yakında, kameraya 60 m'ye kadar, üstüne gerçek dokunun ayrıntısı (açık-koyu
// deseni ve kabartısı) biner: yerler yeşilse çimen, değilse taş döşeme; duvarlar taş duvar, yeşil dik yüzler (ağaçlar)
// yaprak. Mavi çatılara dokunulmaz. Ağaçların ince kabuğuna arka yüz modelde eklidir (tools/meshy/kale_yaprak.py).
// Doku dünya koordinatıyla döşenir (modelin UV'si renk için; ortak kısım Kale/tas_ortak.gdshaderinc, sur.gdshader da
// kullanır). Telefon için: piksel başına 3 doku okuması.
// Işık: ortak toon stili (Stil/toon_ortak.gdshaderinc: 3 kademeli yumuşak bant, bölge paleti).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_back;

#include "res://Doga/arazi_ortak.gdshaderinc"
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Kale/tas_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cobble : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D cobble_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D wall : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D wall_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile_floor = 2.6;
uniform float tile_wall = 3.2;
uniform float tile_grass = 2.0;
uniform float strength = 0.75;
uniform float fade_near = 22.0;
uniform float fade_far = 60.0;

void fragment() {
	vec3 c = texture(albedo_tex, UV).rgb;
	vec3 wn = normalize(wnrm);
	float d = length(wpos - CAMERA_POSITION_WORLD);
	float fade = 1.0 - smoothstep(fade_near, fade_far, d);
	float isBlue = smoothstep(0.06, 0.16, c.b - max(c.r, c.g));
	float isGreen = smoothstep(0.015, 0.07, c.g - max(c.r, c.b));
	// Yaprak (ağaç, çalı): zeytin yeşili, G ≈ R ve G mavinin belirgin üstünde (sRGB'ye yaklaşık sqrt ile bakılır;
	// eşikler tools/meshy/kale_yaprak.py ile aynı). Taş beyaz-gri olduğu için G ≈ B kalır.
	vec3 cs = sqrt(c);
	float isLeaf = smoothstep(0.04, 0.08, cs.g - cs.b) * smoothstep(-0.045, -0.015, cs.g - cs.r);
	float k = strength * fade * (1.0 - isBlue);
	vec3 N = wn;
	vec3 col = c;
	if (k > 0.01) {
		vec3 dc;
		vec3 n;
		float avg;
		if (wn.y > 0.65) {
			vec2 uvf = wpos.xz;
			if (isGreen > 0.5) {
				dc = texture(grass, uvf / tile_grass).rgb;
				n = nrm_unpack(texture(grass_n, uvf / tile_grass));
				avg = 0.30;
			} else {
				dc = texture(cobble, uvf / tile_floor).rgb;
				n = nrm_unpack(texture(cobble_n, uvf / tile_floor));
				avg = 0.42;
			}
			n = tas_zemin_n(n);
		} else if (isLeaf > 0.5) {
			// Yeşil dik yüz: kalenin ağaç ve çalıları (taş duvar deseni onları tuğla gibi gösteriyordu), yaprak ayrıntısı.
			vec2 uv = tas_duvar_uv(wpos, wn, tile_grass);
			n = tas_duvar_n(nrm_unpack(texture(grass_n, uv)), wn);
			dc = texture(grass, uv).rgb;
			avg = 0.40;   // çimenin ortalaması ~0,25: yaprak biraz koyulur (taş desenli eski hâli kadar koyu)
		} else {
			vec2 uv = tas_duvar_uv(wpos, wn, tile_wall);
			n = tas_duvar_n(nrm_unpack(texture(wall_n, uv)), wn);
			dc = texture(wall, uv).rgb;
			avg = 0.45;
		}
		// Ayrıntının yalnız açık-koyu deseni: Meshy'nin rengi korunur.
		float m = clamp(luma(dc) / avg, 0.45, 1.6);
		col = c * mix(1.0, m, k);
		N = normalize(wn + n * 0.8 * k);
	}
	ALBEDO = stil_renk(col, 0.25);
	ROUGHNESS = 0.88;
	SPECULAR = 0.3;
	NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
}
