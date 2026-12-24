// Stil/toon.gdshader'ın iki yüzü de çizilen, saydam yerleri kesilen sürümü: yapraklar, pelerin, bayrak.
// Kameraya dönen ağaç kartları: Stil/toon_kart.gdshader.
shader_type spatial;
render_mode cull_disabled;

#define TOON_RIM
#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float vertex_renk = 0.0;
uniform vec3 emission_color : source_color = vec3(0.0);
uniform vec3 ton : source_color = vec3(1.0);
uniform float ton_guc = 0.0;
uniform float alpha_scissor = 0.5;

void vertex() {
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
}

void fragment() {
	vec4 t = texture(albedo_tex, UV) * albedo_color;
	if (canli > 0.5) t.rgb = canli_doku(albedo_tex, UV) * albedo_color.rgb;
	vec3 c = t.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk);
	c = stil_renk(c);
	if (ton_guc > 0.0) {
		float L = stil_luma(c);
		c = mix(c, ton * L / max(stil_luma(ton), 0.05), ton_guc);
	}
	ALBEDO = canli_renk(c);
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_scissor;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	EMISSION = emission_color;
	// Arka yüzün normalini cull_disabled'da iki çizici de (Mobile ve OpenGL) kendisi çevirir; burada bir kez daha çevirmek
	// yaprakları ve direkleri güneşsiz bırakıyordu.
}
