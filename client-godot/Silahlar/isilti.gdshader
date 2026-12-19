// Yükseltme ışıltısı, iç katman (Scripts/Entities/CharacterWeapon.cs → WeaponAura): silahın yüzeyinin hemen üstünde
// toplamalı (additive) bir parıltı. Kenarlarda eşyanın ışıltı renginde parlama, sapdan uca doğru akan ışık dalgası
// ve rastgele yanıp sönen küçük yıldızlar. Karışımlı (blend_mix) çizilir ki açık renkli (gümüş, buz) silah da ışıltının
// rengine bürünsün; toplamalı olsa beyaz silahta renk görünmezdi. Güç (power) artıyla büyür. Telefon için doku okuması yok.
// Model uzayında çalışır: axis_origin/axis_dir/axis_len silahın sap ucunu, yönünü ve boyunu verir
// (Meshy modellerinde sap y=0, uç y=1), grow bu boyun oranıdır.
shader_type spatial;
render_mode blend_mix, unshaded, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

uniform vec3 aura_color : source_color = vec3(1.0, 0.4, 0.8);
uniform float power = 0.6;
uniform vec3 axis_origin = vec3(0.0);
uniform vec3 axis_dir = vec3(0.0, 1.0, 0.0);
uniform float axis_len = 1.0;
uniform float grow = 0.006;

varying float along;
varying vec3 mpos;

float hash3(vec3 p) {
	return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453);
}

void vertex() {
	// Eksenden dışa doğru şişirme (köşe normali değil): sert kenarlı modelde yüzler ayrılıp kırık görünmesin.
	float t = dot(VERTEX - axis_origin, axis_dir);
	vec3 r = VERTEX - (axis_origin + axis_dir * clamp(t, 0.0, axis_len));
	vec3 out_dir = length(r) > 1e-5 ? normalize(r) : NORMAL;
	VERTEX += out_dir * grow * axis_len;
	along = t / axis_len;
	mpos = VERTEX / axis_len;
}

void fragment() {
	float fres = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 2.0);
	float breathe = 0.8 + 0.2 * sin(TIME * 2.2);
	// Sapdan uca akan iki ışık dalgası.
	float w = fract(along * 1.4 - TIME * 0.55);
	float band = smoothstep(0.0, 0.12, w) * (1.0 - smoothstep(0.12, 0.3, w));
	// Yıldızlar: model uzayında küçük hücreler; her hücre kendi zamanında yanıp söner.
	vec3 cell = floor(mpos * 38.0);
	float h = hash3(cell);
	float star = 0.0;
	if (h > 0.82) {
		vec3 f = fract(mpos * 38.0) - 0.5;
		float d = length(f);
		float tw = pow(max(sin(TIME * (2.0 + h * 3.0) + h * 40.0), 0.0), 14.0);
		star = tw * (1.0 - smoothstep(0.05, 0.32, d)) * smoothstep(0.55, 1.0, power + 0.3);
	}
	float a = power * (fres * 0.9 * breathe + band * 0.45 + 0.22) + star * 1.5;
	vec3 hot = mix(aura_color, vec3(1.0), 0.55); // yıldız ve dalganın tepesi daha beyaz
	ALBEDO = mix(aura_color * 1.25, hot, clamp(star + band * 0.4, 0.0, 1.0));
	ALPHA = clamp(a, 0.0, 0.85);
}
