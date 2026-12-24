// Stil/toon.gdshader'ın ayrıntılı sürümü: normal (kabartma) ve metal/pürüzlülük haritası olan karakter ve zırh modelleri.
// Stil.Cevir, malzemenin normal dokusu varsa bunu seçer (haritaları .glb'ye tools/meshy/doku_ayrinti.py koyar).
//   - Normal haritası: kıvrım, dikiş, perçin ve plaka kenarları ışıkta kabarır (üçgen sayısı artmaz).
//   - Metal haritası: metal yerler güneşte parlar, gökyüzünü yansıtır (Godot'nun gökyüzü yansıması; ek çizim yok);
//     kumaş, deri ve ten mat kalır.
// 3 doku okuması. Düşük'te (stil_kalite = 0,4) canlılarda 4 (canli_doku), çevrede 2: kabartma ve yansıma yok, metal yalnız koyulaşır.
// Tripo modelleri iki yüzlü çizilir (toon_iki_yuz.gdshader ile aynı): açık etek ve yaka içleri görünsün.
shader_type spatial;
render_mode cull_disabled;

#include "res://Stil/toon_ayrinti_govde.gdshaderinc"
