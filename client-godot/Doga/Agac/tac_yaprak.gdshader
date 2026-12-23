// Çiçekli ağaçların dibine dökülmüş taç yaprakları (Scripts/World/SehirSusleri.cs): yere serili dörtgen.
shader_type spatial;
render_mode blend_mix, depth_draw_never;

#include "res://Stil/toon_ortak.gdshaderinc"

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;

void fragment() {
	vec4 t = texture(albedo_tex, UV);
	ALBEDO = stil_renk(t.rgb);
	ALPHA = t.a * smoothstep(90.0, 55.0, -VERTEX.z);
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
