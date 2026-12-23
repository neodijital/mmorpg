// Klan arması, arayüzde kalkan üstünde (KalePanel, KalePencere). Kare olmayan kutuda da oranı bozulmaz.
shader_type canvas_item;

#include "res://Stil/klan_arma_ortak.gdshaderinc"

uniform vec4 renk : source_color = vec4(0.4, 0.4, 0.38, 1.0);
uniform int arma = 0;                // 0: sahipsiz, 1 kule, 2 hilal, 3 meşe, 4 güneş
uniform vec2 boy = vec2(40.0, 48.0); // kutunun boyu

float kalkan(vec2 p) {               // en 1, tepe düz, alt sivri
	vec2 q = vec2(abs(p.x), p.y);
	float ust = max(q.x - 0.86, -0.98 - q.y);
	float yan = length(q - vec2(-0.62, -0.10)) - 1.48;
	float alt = q.y < -0.10 ? q.x - 0.86 : yan;
	return max(ust, alt);
}

void fragment() {
	float o = min(boy.x, boy.y / 1.12) * 0.5;
	vec2 p = (UV - 0.5) * boy / o + vec2(0.0, -0.06);
	float px = 1.2 / o, d = kalkan(p);
	float golge = smoothstep(0.22, -0.05, kalkan(p - vec2(0.0, 0.06))) * 0.55;
	vec3 altin = mix(vec3(0.96, 0.80, 0.42), vec3(0.55, 0.38, 0.13), clamp(p.y * 0.45 + 0.5, 0.0, 1.0));
	vec3 zemin = renk.rgb * mix(1.45, 0.8, clamp(p.y * 0.5 + 0.5, 0.0, 1.0)) * (p.x < 0.0 ? 1.12 : 0.92);
	vec3 c = mix(altin, zemin, smoothstep(px, -px, d + 0.13));
	c = mix(c, zemin * 0.5, smoothstep(0.10, 0.0, abs(d + 0.17)) * step(d, -0.13));
	if (arma > 0) {
		float s = arma_sekli(arma, (p - vec2(0.0, -0.10)) / 0.56) * 0.56;
		c = mix(c, zemin * 0.4, smoothstep(0.09, 0.0, s) * step(d, -0.13));
		c = mix(c, altin * 1.08, smoothstep(px, -px, s));
	}
	float ic = smoothstep(px, -px, d);
	COLOR = vec4(mix(vec3(0.0), c, ic), max(ic, golge)) * COLOR;
}
