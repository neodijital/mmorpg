// Yakın çimen, Aurelia'nın adası gibi hazır modelli haritalarda (ada.gdshader). Gövde: yakin_cimen_ortak.gdshaderinc.
// Meshy haritasının rengi (ada.gdshader'da modelin UV'siyle okunan macro_tex) burada üstten görünüşten okunur:
// Harita/<ad>_harita.jpg (1 px = 1 m, satır z, sütun x; tools/meshy/ada_kur.py), aynı doku.
shader_type spatial;
render_mode cull_disabled, world_vertex_coords;

#include "res://Doga/arazi_ortak.gdshaderinc"
#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) textureLod(s, uv, 4.0)
#include "res://Doga/ada_ortak.gdshaderinc"

uniform sampler2D harita_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec2 harita_kose = vec2(0.0);   // haritanın dünyadaki (0, 0) köşesi (x, z)
uniform float harita_boy = 1024.0;

vec4 cimen_zemin(vec3 kok, vec3 n, vec3 kamera) {
	vec3 m = textureLod(harita_tex, (kok.xz - harita_kose) / harita_boy, 1.5).rgb;
	AdaOrnek a = ada_ornek(m, kok, n, kamera);
	return vec4(a.col, max(max(a.w_water, a.w_rock), max(a.w_snow, a.dirt_edge * 0.8)));
}

#include "res://Doga/yakin_cimen_ortak.gdshaderinc"
