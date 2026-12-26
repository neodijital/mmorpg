// Fenerlerin gece parıltısı (Scripts/World/YapayIsik.cs → Haleler): alevin çevresinde kameraya dönen hale (örnek rengi r = 0) ve
// yerde yatan sıcak leke (r = 1). Doku yok; gündüz tek noktaya büzülür, piksel çizilmez.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://Stil/hava.gdshaderinc"

varying float yerde;
varying float guc;
varying vec3 renk;   // örnek renginin g, b, a'sı: kendi rengi olan ışık (mantar); hepsi 0 ise ateş

void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz;
	float s = length(MODEL_MATRIX[0].xyz);
	yerde = COLOR.r;
	renk = COLOR.gba;
	float faz = o.x * 1.7 + o.z * 2.3;
	guc = stil_hava.x * (0.92 + 0.08 * sin(TIME * 7.0 + faz) * sin(TIME * 3.3 + faz));
	vec3 w;
	if (yerde > 0.5) {
		w = (MODEL_MATRIX * vec4(VERTEX.x, 0.0, VERTEX.y, 1.0)).xyz;
	} else {
		vec3 bak = CAMERA_POSITION_WORLD - o;
		float u = length(bak);
		w = o + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * s * (1.0 + u * 0.008) + bak / max(u, 0.1) * 0.35;
	}
	if (stil_hava.x < 0.03) w = o;
	MODELVIEW_MATRIX = VIEW_MATRIX;
	VERTEX = w;
}

void fragment() {
	float u = length(UV - 0.5) * 2.0;
	float k = max(1.0 - u, 0.0);
	float a = yerde > 0.5 ? k * k * 0.10 : k * k * k * 0.55 + exp(-u * u * 90.0) * 1.6;
	if (renk.r + renk.g + renk.b > 0.0) ALBEDO = renk * k * k * 0.26 * guc;
	else ALBEDO = mix(vec3(1.0, 0.50, 0.16), vec3(1.0, 0.82, 0.5), (1.0 - yerde) * exp(-u * u * 90.0)) * a * guc;
}
