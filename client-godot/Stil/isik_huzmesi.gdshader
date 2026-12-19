// Ağaç arası sahte ışık huzmesi (Scripts/World/IsikHuzmesi.cs). Dokusuz, yumuşak kenarlı, saydam (eklemeli) bir kart:
// alt ucu yerde iki ağacın arasında, üst ucu güneşe doğru. Kart kendi ekseni çevresinde kameraya döner.
// Yön ve renk global uniform'dan (Stil.cs → StilOrtam: stil_gunes_yon, stil_huzme = güneş rengi × bölgenin huzme gücü),
// bölge geçişinde 2 sn'de yumuşakça değişir; huzme gücü 0 olan bölgede görünmez.
// Telefon için: piksel başına birkaç çarpma, doku yok, derinliğe yazmaz. Maliyet saydam alanın kapladığı piksel kadar
// (kartlar az ve yakında: MultiMesh örnek sayısı ve görünürlük mesafesi IsikHuzmesi.cs'te).
// Örnek dönüşümü: konum = alt uç, X ölçeği = genişlik, Y ölçeği = uzunluk; örnek rengi.a = huzmenin kendi gücü,
// örnek rengi.r = titreşim evresi.
shader_type spatial;
render_mode blend_add, unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled, world_vertex_coords;

global uniform vec3 stil_gunes_yon;
global uniform vec4 stil_huzme;

varying float v_guc;
varying float v_mesafe;

void vertex() {
	vec3 taban = MODEL_MATRIX[3].xyz;
	float gen = length(MODEL_MATRIX[0].xyz);
	float boy = length(MODEL_MATRIX[1].xyz);
	vec3 eksen = normalize(stil_gunes_yon + vec3(0.0, 1.1, 0.0));    // güneşten dik: yukarıdan bakan kamerada yere serilmiş gibi durmasın
	float h = 1.0 - UV.y;                                       // QuadMesh: UV.y 0 üstte
	vec3 merkez = taban + eksen * boy * h;
	vec3 bak = CAMERA_POSITION_WORLD - merkez;
	vec3 yan = normalize(cross(eksen, bak));
	// Üstte biraz daha geniş (dağılan ışık).
	VERTEX = merkez + yan * (UV.x - 0.5) * gen * mix(0.7, 1.25, h);
	v_mesafe = length(CAMERA_POSITION_WORLD - taban);
	float titre = 0.85 + 0.15 * sin(TIME * 0.7 + COLOR.r * 6.2831);
	v_guc = COLOR.a * titre;
	// Görünmeyecek kart (uzak, kameranın dibinde ya da bölgede huzme yok): tek noktaya büzülür, hiç piksel çizilmez.
	if (v_mesafe > 82.0 || v_mesafe < 3.5 || stil_huzme.a < 0.005) {
		VERTEX = taban;
	}
}

void fragment() {
	float x = abs(UV.x - 0.5) * 2.0;
	float h = 1.0 - UV.y;                                      // QuadMesh: UV.y 0 üstte
	float kenar = 1.0 - smoothstep(0.15, 1.0, x);              // yumuşak kenar
	float alt = smoothstep(0.0, 0.18, h);                   // yere değdiği yer yumuşak
	float ust = 1.0 - smoothstep(0.55, 1.0, h);             // yukarıda kaybolur
	float yakin = smoothstep(4.0, 10.0, v_mesafe);             // kameranın dibinde kaybolur
	float uzak = 1.0 - smoothstep(55.0, 80.0, v_mesafe);       // uzakta kaybolur (görünürlük mesafesinden önce)
	float a = kenar * kenar * alt * ust * yakin * uzak * v_guc * stil_huzme.a * 0.45;
	ALBEDO = stil_huzme.rgb;
	ALPHA = clamp(a, 0.0, 1.0);
}
