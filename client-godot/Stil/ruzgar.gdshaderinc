// Ağaçların rüzgârda hafifçe sallanması (Nature.Model → "ruzgar" uniform'u). Modelin boyu 1 birim, kökü y = 0'da:
// kök yerinde durur, tepe en çok oynar. Her ağacın evresi yerinden gelir, koru aynı anda sallanmaz.
uniform float ruzgar = 0.0;           // 0: sallanmaz (kaya, bina, karakter), 1: yapraklı ağaç

vec3 ruzgar_salla(vec3 v, vec3 yer) {
	float faz = yer.x * 0.21 + yer.z * 0.17;
	float g = sin(TIME * 0.9 + faz) * 0.65 + sin(TIME * 2.1 + faz * 1.9) * 0.35;
	float ince = sin(TIME * 3.4 + faz + v.x * 9.0 + v.y * 7.0) * length(v.xz);   // dal uçlarının kendi kıpırtısı
	float e = v.y * v.y * ruzgar;
	return v + vec3(g * 0.014 + ince * 0.006, ince * 0.004, g * 0.007) * e;
}
