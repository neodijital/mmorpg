# Mixamo skill klipleri

Skill animasyonlarının kaynağı (Mixamo, `mixamorig:` iskeleti). Godot projesinin dışında; APK'ya girmez.
`mixamo/<sinif>/<klip>.fbx`: klip adı = `server/data/yetenekler.yaml` → `anim:`. `<klip>.2.fbx` ikinci parçadır.
Oyuna çevirmek: `python tools/meshy/mixamo_klip.py` → `client-godot/Animasyonlar/` (ayrıntı `tools/meshy/OKU.md`).
Kaynak: Yavuz'un Animasyon.rar paketi (19.12.2026); hangi Mixamo klibinin hangi ada gittiği `tools/meshy/mixamo_paket.py`'de.
Eksik: savasci/kalkan (Kalkan Duruşu), saglikci/savurma (Arındıran Vuruş): bu iki skill olağan animasyonla oynar.
`ortak/`: bütün sınıflara giren klipler. `kos_dur` = "Run To Stop" (Yavuz, 23.12.2026). Aynı gün gelen "Great Sword Blocking",
"Standing Melee Attack Horizontal" ve "Standing 1H Magic Attack 03" zaten savasci/blok, saglikci/savurma ve buyucu/isinlanma.

## Canavarlar (`mixamo/canavar/<model>/`)

`model.fbx`: Mixamo auto-rigger'dan "With Skin" inen iskeletli model; yanındakiler "Without Skin" klipler (Mixamo adlarıyla).
Oyuna çevirmek: `python tools/meshy/mixamo_canavar.py` → `client-godot/Canavarlar/<model>.glb` (ayrıntı `client-godot/Canavarlar/KAYNAKLAR.md`).

## NPC'ler (`mixamo/npc/`)

`tuccar.glb` ve `pazarci.fbx`: 0.166.0'a kadar oyundaki Mixamo NPC'leri. Modelleri artık kullanılmıyor, sakin bekleme klipleri bütün
şehir NPC'lerine aktarılıyor: `python tools/tripo/npc_bekleme.py client-godot/NPC <ad>:tuccar[:ayna] ...`.
