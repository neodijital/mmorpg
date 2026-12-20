// +9/+10 silahın ucundan kopan küçük kıvılcım (Scripts/Entities/CharacterWeapon.cs → AuraSparks, CPUParticles3D).
// Kameraya dönük yumuşak bir nokta, toplamalı; parlak çekirdeği glow eşiğini geçer, kenarı söner. Doku okuması yok.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

void vertex() {
	// Parçacık billboard'u (boyutu parçacığın ölçeğinden).
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
	MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(
		vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
		vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
		vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
		vec4(0.0, 0.0, 0.0, 1.0));
}

void fragment() {
	float d = length(UV - 0.5) * 2.0;
	float core = 1.0 - smoothstep(0.0, 0.35, d);
	float soft = 1.0 - smoothstep(0.2, 1.0, d);
	ALBEDO = COLOR.rgb * (core * 1.4 + soft * soft * 0.5);
}
