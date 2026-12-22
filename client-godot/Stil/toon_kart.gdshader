// Kameraya dönen fotoğraf kartı (yalnız Y ekseninde): Meshy huş ve koru ağaçları, tek dörtgen.
// Düz kart hacimliymiş gibi ışık alsın diye normal, kartın ortasından kenarlarına doğru yuvarlanır. Kart gölge geçişinde
// güneşe döndüğü için kendi gölgesi kendini ortadan kesiyordu (yarısı aydınlık, yarısı kara ağaç); bu yüzden gölge
// almaz (shadows_disabled), yere düşürdüğü gölge durur.
shader_type spatial;
render_mode cull_disabled, shadows_disabled;

#include "res://Stil/toon_ortak.gdshaderinc"
#include "res://Stil/ruzgar.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable, hint_default_white;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float vertex_renk = 0.0;
uniform float alpha_scissor = 0.5;

varying vec3 kart_normal;   // görüş uzayında

void vertex() {
	vec3 yuvarlak = vec3(VERTEX.x * 2.4, 0.25 + VERTEX.y * 0.5, 0.75);   // kart 1 birim eninde ve boyunda, kökü 0'da
	if (ruzgar > 0.0) VERTEX = ruzgar_salla(VERTEX, MODEL_MATRIX[3].xyz);
	// StandardMaterial3D'nin "Y-Billboard + ölçeği koru" kodunun aynısı (MultiMesh örnekleriyle de çalışır).
	mat4 don = VIEW_MATRIX * mat4(
		vec4(normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz)), 0.0),
		vec4(0.0, 1.0, 0.0, 0.0),
		vec4(normalize(cross(INV_VIEW_MATRIX[0].xyz, vec3(0.0, 1.0, 0.0))), 0.0),
		MODEL_MATRIX[3]);
	kart_normal = mat3(don) * yuvarlak;
	MODELVIEW_MATRIX = don * mat4(
		vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
		vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
		vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
		vec4(0.0, 0.0, 0.0, 1.0));
}

void fragment() {
	vec4 t = texture(albedo_tex, UV) * albedo_color;
	ALBEDO = stil_renk(t.rgb * mix(vec3(1.0), COLOR.rgb, vertex_renk));
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_scissor;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;   // şart: varsayılan 0,5 ile Mobile çizicide gök ışığı bozuluyor, güneşe karşı bakınca ağaç simsiyah kalıyordu (0.148.0)
	NORMAL = normalize(kart_normal);
}
