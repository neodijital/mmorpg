# Özel silah modelleri (Meshy.ai)

Yavuz'un Meshy.ai aboneliğiyle metinden 3B üretildi (Aralık 2026, `tools/meshy/metinden_model.py`, model başına ~30 kredi).
Ücretli abonelikle üretilen modellerin sahibi üreten kişidir, ticari oyunda kullanılabilir.

| Dosya | Ne | Üçgen | Kullanan eşyalar |
|---|---|---|---|
| `ozel_kilic.glb` | ejder kanatlı balçaklı, runlu uzun kılıç | 4000 | Safir Kılıç, Yakut Ejder Kılıcı, Gül Dikeni Kılıcı, Bordo Fırtına Kılıcı |
| `ozel_hancer.glb` | kavisli suikastçı hançeri | 3000 | Zümrüt Diş, Gece Gülü, Buz Kesen, Kan Pençesi |
| `ozel_asa.glb` | pençeler arasında kristalli asa | 4000 | Gül Kristali, Buzul, Alev, Zümrüt Yıldız asaları |
| `ozel_topuz.glb` | kanatlı, kristalli kutsal topuz | 4000 | Yaprak, Gül Işığı, Gök, Bordo Kutsal topuzları |

Hazırlama: doku 512 px (`glb_doku_kucult.py`), sonra `silah_hazirla.py` (uzun eksen +Y, sap y=0, uç y=1).
Renk tonu oyunda verilir (`silah.gdshader`): modeldeki mavi kristaller eşyanın rengine döner ve parlar.
Bu modellerin ikonları da (Esya/Ikon/<kod>.png) aynı modelden çizildi: `godot --path client-godot -- --oto-test --silah-ikon`.
