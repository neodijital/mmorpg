// Yapay ışıklar: gece yanan fener ve ateşler, çarpan büyünün çevresine vurduğu ışık (Scripts/World/YapayIsik.cs yazar).
// Gerçek ışık kaynağı (OmniLight3D) kullanılmaz: Mobile çizicide ışık yeni bir yüzeye ilk değdiğinde gölgelendirici yeniden
// derlenip yüzey birkaç saniye takılıyordu (CompanionView.cs'teki not). Burada her piksel aynı gölgelendiricide kalır;
// gündüz ve büyü yokken (stil_hava.w = 0) tek karşılaştırmadır.
global uniform vec4 stil_hava_isik;     // rgb: fenerlerin rengi, w: menzili (m)
global uniform vec4 stil_fener1;        // xyz: yeri (dünya), w: gücü (0: sönük)
global uniform vec4 stil_fener2;
global uniform vec4 stil_fener3;
global uniform vec4 stil_fener4;
global uniform vec4 stil_parla1;        // büyü ışığı: yeri ve gücü
global uniform vec4 stil_parla2;
global uniform vec4 stil_parla1_renk;   // rengi, w: menzili
global uniform vec4 stil_parla2_renk;

float yapay_pay(vec4 k, float menzil, vec3 w, vec3 n) {
	vec3 d = k.xyz - w;
	float u2 = dot(d, d);
	float s = max(1.0 - u2 / (menzil * menzil), 0.0);
	if (s <= 0.0 || k.w <= 0.0) return 0.0;
	float yon = dot(n, d * inversesqrt(u2 + 0.01));
	return k.w * s * s * (yon * 0.65 + 0.35) * step(-0.538, yon) / (1.0 + u2 * 0.045);
}

// w: yüzeyin dünyadaki yeri, n: dünya normali. Yüzeye düşen ışık (albedo ile çarpılacak).
vec3 yapay_isik(vec3 w, vec3 n) {
	vec3 t = vec3(0.0);
	float m = stil_hava_isik.w;
	t += stil_hava_isik.rgb * (yapay_pay(stil_fener1, m, w, n) + yapay_pay(stil_fener2, m, w, n)
		+ yapay_pay(stil_fener3, m, w, n) + yapay_pay(stil_fener4, m, w, n));
	if (stil_parla1.w > 0.0) t += stil_parla1_renk.rgb * yapay_pay(stil_parla1, stil_parla1_renk.w, w, n);
	if (stil_parla2.w > 0.0) t += stil_parla2_renk.rgb * yapay_pay(stil_parla2, stil_parla2_renk.w, w, n);
	return t;
}
