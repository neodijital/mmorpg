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

İkinci binek 16.12.2026'ya dek boz ayıydı (`ayi.glb`); kartal onun yerine geçti. Sunucudaki kod (`ayi`, `ayi_muhru`)
bineği öğrenmiş karakterler kaybetmesin diye aynı kaldı.
