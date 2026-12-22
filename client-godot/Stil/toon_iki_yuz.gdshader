// Stil/toon.gdshader'ın iki yüzü de çizilen, saydam yerleri kesilen sürümü: yaprak kartları, çimen, pelerin, bayrak.
// billboard_y = 1: kameraya dönen kart (yalnız Y ekseninde).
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
uniform float billboard_y = 0.0;      // 1: kart hep kameraya döner, yalnız Y ekseninde (Meshy ağaç/çimen kartları)

void vertex() {
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
	if (billboard_y > 0.5) {
		// StandardMaterial3D'nin "Y-Billboard + ölçeği koru" kodunun aynısı (MultiMesh örnekleriyle de çalışır).
		MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
			vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
			vec4(0.0, 1.0, 0.0, 0.0),
			vec4(normalize(cross(INV_VIEW_MATRIX[0].xyz, vec3(0.0, 1.0, 0.0))), 0.0),
			MODEL_MATRIX[3]);
		MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(
			vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
			vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
			vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
			vec4(0.0, 0.0, 0.0, 1.0));
		MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
	}
}

void fragment() {
	vec4 t = texture(albedo_tex, UV) * albedo_color;
	vec3 c = t.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk);
	c = stil_renk(c);
	if (ton_guc > 0.0) {
		float L = stil_luma(c);
		c = mix(c, ton * L / max(stil_luma(ton), 0.05), ton_guc);
	}
	ALBEDO = c;
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_scissor;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	EMISSION = emission_color;
	// Arka yüzün normali: çizici cull_disabled'da kendisi çeviriyor. Mobile'da burada bir kez daha çevirmek modelin güneş
	// almamasına yol açıyordu (0.104.0 denemesi: fener direkleri, huş gövdeleri, yapraklar mavi-kara kalıyordu).
	// Compatibility'de (Vulkan'ı olmayan telefonda geri düşülen çizici) eski görünüm aynen kalsın diye satır duruyor.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	if (!FRONT_FACING) NORMAL = -NORMAL;
#endif
}
