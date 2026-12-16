// Özel silah malzemesi (Scripts/Game/CharacterWeapon.cs). Meshy silahlarındaki mavi kristaller/runlar
// eşyanın rengine (tint) döner ve yavaşça nabız gibi parlar; metal kısımlar o renge hafifçe bürünür,
// kenarlarda aynı renkte ince bir hale olur. Telefon için tek doku okuması, ışık hesabı standart.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 tint : source_color = vec3(1.0);
uniform float glow = 1.0;

void fragment() {
	vec3 c = texture(albedo_tex, UV).rgb;
	float mx = max(c.r, max(c.g, c.b));
	float mn = min(c.r, min(c.g, c.b));
	float sat = mx > 0.001 ? (mx - mn) / mx : 0.0;
	// Kristal maskesi: doygun ve mavinin baskın olduğu pikseller.
	float blue = clamp((c.b - max(c.r, c.g)) * 5.0, 0.0, 1.0);
	float m = smoothstep(0.2, 0.55, sat) * blue;
	float lum = dot(c, vec3(0.299, 0.587, 0.114));
	vec3 gem = tint * (0.45 + lum * 1.2);
	vec3 metal = c * mix(vec3(1.0), tint, 0.45);
	ALBEDO = mix(metal, gem, m);
	METALLIC = 0.55 * (1.0 - m);
	ROUGHNESS = mix(0.38, 0.18, m);
	float pulse = 0.75 + 0.25 * sin(TIME * 2.4);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = tint * (m * 1.4 * pulse + rim * 0.6) * glow;
}
