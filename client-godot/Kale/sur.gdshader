// Kale (Castle.cs): Kenney modellerinin düz gri/beyaz yüzeyleri gerçek taş duvar dokusuyla kaplanır.
// Modelin kendi renk paletinden (colormap.png) hangi yüzün taş, hangisinin çatı/bayrak olduğu anlaşılır:
// gri ve beyazlar taş olur (paletteki koyuluğu korunur), maviler koyu arduvaz çatı olur, diğer renkler kalır.
// Doku dünya koordinatıyla, yüzeyin baktığı eksene göre döşenir (modellerin UV'si palet için, taş için değil).
// Telefon için: piksel başına 3 doku okuması.
// Işık: ortak toon stili (Stil/toon_ortak.gdshaderinc: 3 kademeli yumuşak bant, bölge paleti).
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

#include "res://Doga/arazi_ortak.gdshaderinc"
#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D palette : source_color, filter_nearest, repeat_disable;
uniform sampler2D stone : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D stone_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile = 3.2;
uniform vec3 stone_tint = vec3(1.05, 0.98, 0.88);
uniform vec3 roof_color : source_color = vec3(0.20, 0.27, 0.40);

varying vec3 wpos;
varying vec3 wnrm;

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 c = texture(palette, UV).rgb;
	vec3 wn = normalize(wnrm);
	if (!FRONT_FACING) wn = -wn;
	float sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b));
	float l = luma(c);
	float isStone = 1.0 - smoothstep(0.08, 0.16, sat);
	float isRoof = smoothstep(0.12, 0.25, c.b - c.r) * (1.0 - isStone);

	vec3 col = c;
	vec3 N = wn;
	float rough = 0.8;
	if (isStone > 0.01) {
		vec3 an = abs(wn);
		vec2 uv;
		vec3 n;
		if (an.y > an.x && an.y > an.z) {
			uv = wpos.xz / tile;
			n = nrm_unpack(texture(stone_n, uv));
			n = vec3(n.x, 0.0, -n.y);
		} else if (an.x > an.z) {
			uv = vec2(wpos.z * sign(wn.x), -wpos.y) / tile;
			n = nrm_unpack(texture(stone_n, uv));
			n = vec3(0.0, n.y, n.x * sign(wn.x));
		} else {
			uv = vec2(-wpos.x * sign(wn.z), -wpos.y) / tile;
			n = nrm_unpack(texture(stone_n, uv));
			n = vec3(-n.x * sign(wn.z), n.y, 0.0);
		}
		vec3 s = texture(stone, uv).rgb * stone_tint * (0.55 + 0.65 * l);
		col = mix(col, s, isStone);
		N = normalize(mix(wn, normalize(wn + n), isStone));
		rough = 0.9;
	}
	col = mix(col, roof_color * (0.7 + l * 0.6), isRoof);

	ALBEDO = stil_renk(col, 0.25);
	ROUGHNESS = rough;
	SPECULAR = 0.3;
	NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
}
