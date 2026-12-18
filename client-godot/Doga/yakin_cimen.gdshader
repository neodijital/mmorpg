// Yakın çimen, bölge zemini (zemin.gdshader) olan haritalarda. Gövde: yakin_cimen_ortak.gdshaderinc, yerleşim: YakinCimen.cs.
// Zemin rengi ve maskeler zeminle aynı hesaptan (zemin_ortak.gdshaderinc), demet başına vertex'te, bulanık mip'ten okunur.
shader_type spatial;
render_mode cull_disabled, world_vertex_coords;

#define TOON_YUMUSAK
#include "res://Stil/toon_ortak.gdshaderinc"

#define ZTEX(s, uv) textureLod(s, uv, 4.0)
#include "res://Doga/zemin_ortak.gdshaderinc"

vec4 cimen_zemin(vec3 kok, vec3 n, vec3 kamera) {
	ZeminOrnek z = zemin_ornek(kok.xz, kok.y, n);
	return vec4(z.col, max(max(z.m_kaya, z.m_su), max(z.m_yol, z.m_meydan)));
}

#include "res://Doga/yakin_cimen_ortak.gdshaderinc"
