// Aurelia'nın adası (ada.gdshader) zemininin rengi ve katmanları (göl, kar, kaya, toprak), piksel başına.
// Normal haritaları burada değil, ada.gdshader'ın fragment'ında.
// İçeren dosya önce arazi_ortak.gdshaderinc'i ve ZTEX(s, uv) makrosunu tanımlar.

uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_a : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_b : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D dirt : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D snow : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

uniform float tile_grass = 4.0;
uniform float tile_dirt = 5.0;
uniform float tile_rock = 10.0;
uniform float tile_snow = 8.0;
uniform float snow_amount = 1.0;         // 0: haritada kar yok, açık gri yerler kaya olur (Harita/<ad>_zemin.json → kar)
uniform float macro_tint = 0.55;          // Meshy haritasının renk farklarını (orman koyuluğu vb.) ne kadar taşısın
uniform float dirt_patches = 0.55;        // haritada olmayan yerlerde de doğal toprak lekeleri
uniform vec3 grass_tint = vec3(0.58, 0.70, 0.50);
uniform vec3 water_deep : source_color = vec3(0.08, 0.22, 0.26);
uniform vec3 water_sky : source_color = vec3(0.40, 0.55, 0.66);

struct AdaOrnek {
	vec3 col;
	float rough;
	float spec;
	float w_water;
	float w_snow;
	float snow_mix;    // karın rengi karıştırdığı oran (normal haritası da buna göre karışır)
	float w_rock;
	float w_dirt;
	float dirt_edge;   // toprağın çimene karışma payı (normal haritası da buna göre karışır)
	vec2 ud;           // toprak dokusunun koordinatı
	float rock_side;   // > 0.5: kaya dokusu yandan
	vec2 ur;           // kaya dokusunun koordinatı
	float shore;
	vec3 water_n;
	float n_big;
	float n_mid;
};

// m: Meshy haritasının rengi (macro_tex), wpos: dünya konumu, wn: yüzey normali (dünya), cam: kameranın konumu.
AdaOrnek ada_ornek(vec3 m, vec3 wpos, vec3 wn, vec3 cam) {
	AdaOrnek a;
	vec2 p = wpos.xz;
	vec3 mHam = m;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	m = pow(m, vec3(2.2));   // OpenGL çizicide doku sRGB gelir: eşikler tutmuyor, çimenlik kayaya dönüyordu
#endif
	float nBig = ZTEX(noise_tex, p * 0.0045).r;
	float nMid = ZTEX(noise_tex, p * 0.021 + 0.37).r;

	float lum = luma(m);
	float sat = max(m.r, max(m.g, m.b)) - min(m.r, min(m.g, m.b));
	float up = wn.y;

	// Haritadan katmanlar.
	float wWater = smoothstep(0.10, 0.20, m.b - m.r) * smoothstep(0.80, 0.95, up);
	float wSnow = smoothstep(0.50, 0.68, lum) * (1.0 - smoothstep(0.10, 0.22, sat)) * snow_amount;
	float steep = 1.0 - smoothstep(0.58, 0.82, up);
	float wRock = max(steep, (1.0 - smoothstep(0.08, 0.18, sat)) * (1.0 - wSnow) * smoothstep(0.30, 0.45, lum) * 0.8);
	wRock = smoothstep(0.3, 0.7, wRock + (nMid - 0.5) * 0.25);
	float wDirt = smoothstep(-0.03, 0.07, m.r - m.g);
	wDirt = max(wDirt, smoothstep(1.0 - dirt_patches * 0.5, 1.07 - dirt_patches * 0.5, nBig * 0.55 + nMid * 0.45) * 0.9);
	wDirt *= 1.0 - wSnow;

	// Çimen: iki doku, farklı açı ve ölçek; gürültüyle karışır (tekrar deseni görünmesin).
	vec2 ug = p / tile_grass;
	vec3 g1 = ZTEX(grass_a, ug).rgb;
	vec3 g2 = ZTEX(grass_b, rot2(p, 0.8) / (tile_grass * 1.7)).rgb;
	vec3 col = mix(g1, g2 * vec3(1.0, 0.97, 0.85), smoothstep(0.35, 0.7, nMid) * 0.6) * grass_tint;
	float rough = 0.95;
	float spec = 0.25;

	a.dirt_edge = 0.0;
	a.ud = rot2(p, -0.4) / tile_dirt;
	if (wDirt > 0.01) {
		vec3 dc = ZTEX(dirt, a.ud).rgb;
		// Doku kiremit kızılı: boz kahverengi toprak.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
		dc = mix(vec3(luma(dc)), dc, 0.55) * vec3(0.80, 0.74, 0.62);
#else
		dc = mix(vec3(luma(dc)), dc, 0.58) * vec3(0.72, 0.62, 0.46);
#endif
		// Kenar: toprak çimenin arasından kırpık çıksın (dokunun parlaklığına göre).
		float edge = smoothstep(0.25, 0.75, wDirt + (luma(dc) - 0.35) * 0.9);
		col = mix(col, dc, edge);
		a.dirt_edge = edge;
	}

	// Büyük ölçekli renk farkları haritadan (koyu ormanlık yerler, sararmış çayırlar).
	vec3 ref = vec3(0.36, 0.52, 0.20);
	vec3 macroMul = clamp(m / ref, vec3(0.45), vec3(1.6));
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	macroMul = pow(macroMul, vec3(1.0 / 2.2));
#endif
	// Toprakta yalnız açık/koyu farkı kalsın: haritanın kızıllığı toprağı pembeleştiriyordu.
	macroMul = mix(macroMul, vec3(min(luma(macroMul), 1.15)), a.dirt_edge);
	col *= mix(vec3(1.0), macroMul, macro_tint * (1.0 - wDirt * 0.6));
	col *= 0.82 + nBig * 0.16 + nMid * 0.2;

	a.rock_side = 0.0;
	a.ur = p / tile_rock;
	if (wRock > 0.01) {
		// Kaya: dik yüzde yandan (baskın eksen), düzde üstten yansıt.
		vec2 uvSide = abs(wn.x) > abs(wn.z) ? vec2(wpos.z, -wpos.y) : vec2(wpos.x, -wpos.y);
		float side = smoothstep(0.45, 0.75, 1.0 - up);
		a.rock_side = side;
		a.ur = mix(p, uvSide, step(0.5, side)) / tile_rock;
		// Döşeme belli olmasın: doku geniş ve yumuşak bir dalgayla kaydırılır (hesapla; okuma artmaz).
		a.ur += (vec2(vnoise(a.ur * 0.55 + 3.0), vnoise(a.ur * 0.55 + 41.0)) - 0.5) * 0.9;
		vec3 rc = ZTEX(rock, a.ur).rgb * vec3(0.92, 0.92, 0.90);
		rc *= mix(1.0, clamp(luma(m) / 0.45, 0.6, 1.4), 0.4);
		// Yatay katmanlar, yukarıdan inen koyu su izleri ve iri lekeler: uçurum tek desenli duvar kâğıdı gibi durmasın.
		float yatay = uvSide.x;
		float serit = vnoise(vec2(wpos.y * 0.16 + nMid * 4.0, yatay * 0.010));
		float iz = vnoise(vec2(yatay * 0.33, wpos.y * 0.035)) * side;
		rc *= (0.66 + 0.36 * serit + 0.30 * nBig) * (1.0 - 0.38 * smoothstep(0.52, 0.80, iz));
		col = mix(col, rc, wRock);
		spec = mix(spec, 0.35, wRock);
	}

	a.snow_mix = 0.0;
	if (wSnow > 0.01) {
		vec3 sc = ZTEX(snow, p / tile_snow).rgb * vec3(0.96, 0.98, 1.02);
		float ws = wSnow * smoothstep(0.35, 0.65, up + (nMid - 0.5) * 0.3);
		col = mix(col, sc, ws);
		a.snow_mix = ws;
		rough = mix(rough, 0.6, ws);
		spec = mix(spec, 0.5, ws);
	}

	a.shore = 0.0;
	a.water_n = vec3(0.0, 1.0, 0.0);
	if (wWater > 0.01) {
		// Göl: hafif dalgalı, gökyüzünü yansıtan koyu su; kıyıda ıslak koyuluk.
		vec2 q = p * 0.05;
		float w1 = ZTEX(noise_tex, q + vec2(TIME * 0.010, TIME * 0.006)).r;
		float w2 = ZTEX(noise_tex, q * 1.7 - vec2(TIME * 0.008, -TIME * 0.011)).r;
		vec3 wN = normalize(vec3((w1 - 0.5) * 0.35, 1.0, (w2 - 0.5) * 0.35));
		vec3 V = normalize(cam - wpos);
		float fres = pow(1.0 - clamp(dot(V, wN), 0.0, 1.0), 3.0);
		vec3 wc = mix(water_deep, water_sky, 0.05 + fres * 0.6);
		float shore = smoothstep(0.0, 0.4, wWater);
		col *= 1.0 - (1.0 - shore) * 0.35;
		rough = mix(rough, 0.35, (1.0 - shore) * smoothstep(0.01, 0.1, wWater));   // kıyıdaki ıslak şerit gökyüzünü yansıtır
		spec = mix(spec, 0.5, smoothstep(0.01, 0.1, wWater));
		col = mix(col, wc, shore);
		rough = mix(rough, 0.12, shore);
		spec = mix(spec, 0.6, shore);
		a.shore = shore;
		a.water_n = wN;
	}

	// Uzakta ayrıntı yerine haritanın kendi rengi (desen titremesin, dağlar seçilsin).
	float far = smoothstep(140.0, 420.0, length(cam - wpos));
	col = mix(col, mHam * 0.92, far * 0.55);

	a.col = col;
	a.n_big = nBig;
	a.n_mid = nMid;
	a.rough = rough;
	a.spec = spec;
	a.w_water = wWater;
	a.w_snow = wSnow;
	a.w_rock = wRock;
	a.w_dirt = wDirt;
	return a;
}
