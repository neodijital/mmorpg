# Binek modelleri (Meshy.ai)

Yavuz'un Meshy.ai aboneliğiyle üretildi; ücretli abonelikle üretilen modeller ticari oyunda kullanılabilir.
İskelet ve animasyonlar `tools/meshy/binek.py` (dört ayaklı) ve `tools/meshy/binek_kus.py` (iki ayaklı) ile kuruldu
(Meshy kredisi harcanmadı).

| Dosya | Meshy modeli | Üçgen | Animasyonlar |
|---|---|---|---|
| `at.glb` | Saddled_Chestnut_Horse (eyerli doru at) | 150 bin → 9 bin | Idle, Walk, Run |
| `kartal.glb` | Ratite_Mount_20260414 (eyerli, kartal başlı koşucu kuş) | 925 bin → 9 bin | Idle, Walk, Run |

Kartal: `python binek_kus.py -- <texture.fbx> <texture.png> kartal.glb 9000 2.4 0 KosucuKartal`
(çıktı: `EYER 0.000 1.873 0.197`, `ADIM_HIZI walk=2.41 run=8.02` → `MountView.Specs`).

`ejderha.glb` (mağazaya özel, uçan; 26.12.2026): Yavuz'un Tripo Studio hesabıyla metinden üretildi (HD v3.5, 498 bin → 14 bin üçgen),
iskelet ve klipler (Idle, Walk, Run, Fly, Glide) kredisiz `tools/meshy/binek_ejderha.py` ile kuruldu:
`python binek_ejderha.py -- coz.glb ejderha.glb 14000 1.7 -90 ejderha 1.35 0.72` (kanatlar 1,35 kat büyütüldü, koyu doku açıldı).
Uçuş: `Scripts/Entities/MountView.Ucus.cs`. Görmek için `--fixed-fps 60 -- --oto-test --ucan-binek`.

İkinci binek 16.12.2026'ya dek boz ayıydı (`ayi.glb`); kartal onun yerine geçti. Sunucudaki kod (`ayi`, `ayi_muhru`)
bineği öğrenmiş karakterler kaybetmesin diye aynı kaldı.
