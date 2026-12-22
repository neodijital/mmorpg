// Savrulan silahın arkasındaki iz (Scripts/Entities/SilahIzi.cs). UV.x: ağzın dibi 0, ucu 1. Köşe rengi: silahın rengi,
// a: hız ve yaşa göre güç.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;

void fragment() {
	ALBEDO = COLOR.rgb;
	ALPHA = COLOR.a * smoothstep(0.0, 0.9, UV.x) * (1.0 - 0.6 * smoothstep(0.93, 1.0, UV.x));
}
