// Yükseltme ışıltısı, standart silah için ek geçiş (Scripts/Entities/CharacterWeapon.cs → AttachStd). Standart silahın
// kendi malzemesi karakterinki olduğundan ışıltı onun üstüne toplamalı ikinci bir geçişle gelir. Özel modellerde
// (Silahlar/<model>.glb) ışıltı silah.gdshader'ın içindedir, ek geçiş yok. Hesap Silahlar/isilti_ortak.gdshaderinc'te.
// Yalnız EMISSION: ALBEDO siyah, ışık/ortam/yansıma kapalı; toplamalı çizildiği için silahın rengi değişmez,
// üstüne yalnız ışık eklenir.
shader_type spatial;
render_mode blend_add, depth_draw_never, depth_test_default, cull_back, shadows_disabled, fog_disabled,
	specular_disabled, ambient_light_disabled, diffuse_lambert;

#include "res://Silahlar/isilti_ortak.gdshaderinc"

void vertex() {
	aura_along = isilti_konum(VERTEX);
	// Yüzeyin çok az dışında: aynı yüzeyle derinlik çakışması (titreme) olmasın.
	VERTEX += NORMAL * 0.002 * axis_len;
}

void fragment() {
	ALBEDO = vec3(0.0);
	ROUGHNESS = 1.0;
	EMISSION = isilti_emission(aura_along, NORMAL, VIEW, TIME);
}
