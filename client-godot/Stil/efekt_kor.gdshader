// Meteorun kayası (ElementFx.Gorsel.cs): eğri büğrü, kararmış taş; çatlaklarından kor görünür.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#include "efekt_ortak.gdshaderinc"

varying vec3 yer;

void vertex() {
	yer = normalize(VERTEX);
	VERTEX *= 0.72 + 0.5 * ef_gurultu(yer * 1.9 + 3.0);
}

void fragment() {
	float n = ef_bulut(yer * 3.2);
	float catlak = 1.0 - smoothstep(0.0, 0.09, abs(n - 0.5));
	float yuz = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 tas = mix(vec3(0.05, 0.035, 0.03), vec3(0.16, 0.10, 0.07), ef_gurultu(yer * 9.0));
	float kizil = pow(1.0 - yuz, 2.0) * 0.5;
	ALBEDO = tas + ef_ates(0.35 + catlak * 0.6) * max(catlak, kizil);
}
