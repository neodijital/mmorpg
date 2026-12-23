// Savrulan silahın arkasındaki iz (Scripts/Entities/SilahIzi.cs). UV.x: ağzın dibi 0, ucu 1; UV.y: yaş (0 silahın
// yanında, 1 sönmüş). Köşe rengi: silahın rengi, a: hız ve yaşa göre güç. İz ucun yolunda ince ve parlaktır; dibe ve
// geçmişe doğru tel tel dağılır (yarılan hava), geniş düz bir perde gibi durmaz.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;

void fragment() {
	float u = UV.x;
	float tel = 0.55 + 0.25 * sin(u * 47.0) + 0.2 * sin(u * 113.0 + 1.3);
	float agiz = smoothstep(0.80, 0.955, u) * (1.0 - smoothstep(0.965, 1.0, u));
	float hava = smoothstep(0.15 + 0.5 * UV.y, 1.0, u) * tel * 0.38 * (1.0 - smoothstep(0.93, 1.0, u));
	ALBEDO = COLOR.rgb * (1.0 + 0.6 * agiz);
	// Silahın hemen yanında yumuşak başlar: kare arası kaymada kesik kenar görünmesin.
	ALPHA = COLOR.a * clamp(agiz + hava, 0.0, 1.0) * smoothstep(0.0, 0.12, UV.y + 0.03);
}
