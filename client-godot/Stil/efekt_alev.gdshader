// Alev kılıfı (ElementFx.Gorsel.cs): ateş topunun, meteorun ve patlamanın çevresindeki kıvrılan alev. Küre ağına
// uygulanır; kuyruk > 0 ise küre +Z'ye (gidişin tersine) uzar ve uçta dilimlenerek biter. sonme 0 → 1: alev erir.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

uniform float kuyruk = 0.0;
uniform float sonme = 0.0;
uniform float olcek = 2.2;
uniform float hiz = 3.0;
uniform float tohum = 0.0;

varying vec3 yer;
varying float arka;

void vertex() {
	yer = normalize(VERTEX);
	arka = max(yer.z, 0.0);
	float n = ef_gurultu(yer * 2.4 + vec3(tohum, TIME * 2.0, tohum));
	VERTEX *= 0.82 + 0.36 * n;
	VERTEX.xy *= 1.0 - 0.55 * arka * arka * step(0.001, kuyruk);
	VERTEX.z += arka * arka * kuyruk;
}

void fragment() {
	float yuz = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 p = vec3(yer.xy, yer.z * (1.0 + kuyruk * 0.35)) * olcek;
	float n = ef_bulut(p + vec3(tohum, tohum * 1.7, -TIME * hiz));
	float isi = yuz * 0.95 + (n - 0.5) * 1.5 - arka * 0.55 * step(0.001, kuyruk) - sonme * 1.5;
	ALBEDO = ef_ates(isi * 1.05);
	ALPHA = smoothstep(0.02, 0.38, isi);
}
