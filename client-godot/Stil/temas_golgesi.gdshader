// Karakter ve yaratığın yere değdiği yerdeki yumuşak karanlık (Scripts/Entities/TemasGolgesi.cs). Mobile çizicide SSAO ve
// temas gölgesi yok; bu olmadan ayaklar yerin üstünde süzülüyor gibi durur. Güneş gölgesinin yerine geçmez, ona eklenir;
// güneş gölgesi olmayan Düşük kademede tek gölge budur. Siyahı alfa ile karıştırır, yani zemini oranla
// koyulaştırır. blend_mul KULLANMA: Mobile çizici rengi yarıya bölerek yazar, karo kare biçiminde kararır.
shader_type spatial;
render_mode unshaded, depth_draw_never, shadows_disabled, cull_disabled, fog_disabled;

instance uniform vec4 ayak = vec4(0.0);     // iki ayağın yeri (sol x,z; sağ x,z), karonun birimiyle (-1..1)
instance uniform vec2 basma = vec2(0.0);    // ayakların yere basma payı (0: havada ya da ayak bilinmiyor)
instance uniform float guc = 0.4;           // gövdenin altındaki geniş gölge
instance uniform float ayak_boy = 0.2;      // ayak lekesinin yarıçapı (karo birimi)

uniform float kat = 1.0;                    // güneş gölgesi kapalıyken büyür (TemasGolgesi.GunesGolgesi)

varying float uzak;

void vertex() {
	uzak = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float g = max(1.0 - dot(p, p), 0.0);
	float a = min(g * g * guc * kat, 0.85);
	vec2 l = (p - ayak.xy) / ayak_boy, r = (p - ayak.zw) / ayak_boy;
	float al = max(1.0 - dot(l, l), 0.0) * basma.x, ar = max(1.0 - dot(r, r), 0.0) * basma.y;
	a = 1.0 - (1.0 - a) * (1.0 - al * 0.55) * (1.0 - ar * 0.55);
	a *= 1.0 - smoothstep(24.0, 32.0, uzak);
	ALBEDO = vec3(0.0);
	ALPHA = a;
}
