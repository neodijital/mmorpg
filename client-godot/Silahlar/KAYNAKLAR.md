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

## Kendi renkli silahlar (Meshy.ai, Aralık 2026)

Yavuz'un Meshy.ai aboneliğiyle üretildi (`silahlar.rar`, `silahlar2.rar`), FBX'ten `tools/meshy/silah_fbx.py` + `silah_hazirla.py`
ile çevrildi (≤ 4000 üçgen, 512 px doku). Boyanmazlar: renkleri modelin kendisinden gelir; parlak kısımları hafifçe ışır,
nadir/unique eşyada kenarda eşyanın rengi belirir.

| Dosya | Meshy adı | Sınıf | Kullanan eşyalar |
|---|---|---|---|
| `kilic_celik.glb` | Warrior Sword Steel | Savaşçı | Eğitim Kılıcı, Çelik Kılıç |
| `pala.glb` | Warrior Falchion | Savaşçı | Ork Kılıcı |
| `balta_demir.glb` | Warrior Axe Iron | Savaşçı | Dağ Yaran Balta |
| `kilic_sovalye.glb` | Warrior Sword Knight | Savaşçı | Şövalye Kılıcı |
| `kilic_suvari.glb` | Doomthorn Reaver (uzun saplı pala) | Savaşçı | Süvari Kılıcı |
| `kilic_mor.glb` | Warrior Sword Purple | Savaşçı | Obsidyen Kılıç |
| `kilic_kizil.glb` | Warrior Sword Red | Savaşçı | Kül Kesen Kılıç |
| `kilic_pembe.glb` | Warrior Sword Pink | Savaşçı | Göksel Kılıç |
| `balta_buz.glb` | Warrior Axe Ice | Savaşçı | (henüz yok: oyunda buz baltası eşyası yok) |
| `hancer_celik.glb` | Rogue Dagger Steel | Çevik | Eğitim Hançeri, Çelik Hançer |
| `hancer_kukri.glb` | Rogue Dagger Kukri | Çevik | Haydut Hançeri |
| `hancer_mor.glb` | Rogue Dagger Purple | Çevik | Gece Hançerleri |
| `hancer_buz.glb` | Rogue Dagger Ice | Çevik | Mithril Hançer |
| `hancer_kizil.glb` | Rogue Dagger Red | Çevik | Kara Cam Hançeri |
| `hancer_pembe.glb` | Rogue Dagger Pink | Çevik | Göksel Hançer |
| `asa_mese.glb` | Mage Staff Oak | Büyücü | Eğitim Asası, Meşe Asa |
| `asa_buz.glb` | Mage Staff Ice | Büyücü | Kristal Asa |
| `asa_ulu_agac.glb` | Mage Staff Elderwood | Büyücü | Sarmaşık Asası |
| `asa_demir.glb` | Mage Staff Iron | Büyücü | Sertleştirilmiş Asa |
| `asa_mor.glb` | Mage Staff Purple | Büyücü, Sağlıkçı | İblis Asası |
| `asa_basbuyucu.glb` | Mage Staff Archmage | Büyücü | Arkan Asası |
| `asa_kizil.glb` | Mage Staff Red | Büyücü | Alev Özü Asası |
| `asa_pembe.glb` | Mage Staff Pink | Büyücü | Göksel Asa |
| `topuz_buz.glb` | Priest Mace Ice | Sağlıkçı | Mithril Topuz |
| `topuz_kizil.glb` | Priest Mace Red | Sağlıkçı | Magma Topuzu |

## Yavuz'un Tripo silahları (Aralık 2026, istemci 0.69.0)

Tripo3D'de Yavuz'un hesabıyla üretildi. "fantasy weapon" altı silahlık tek bir sayfa (tek mesh) olarak geldi;
`tools/meshy/silah_kit.py` kutularla (ikiz hançerde eğik kesimle) silah silah ayırdı, sonra `silah_hazirla.py ... -1`.
≤ 4000 üçgen, 512 px doku, boyanmaz.

| Dosya | Ne | Sınıf | Kullanan eşyalar |
|---|---|---|---|
| `kilic_runlu.glb` | mor taşlı rünlü kılıç | Savaşçı | Rünlü Kılıç |
| `balta_kizil.glb` | kızıl kristalli kara balta | Savaşçı | (henüz yok: oyunda bu baltaya uyan eşya yok) |
| `hancer_yesil.glb` | yeşil bıçaklı hançer (ikiz hançerin biri) | Çevik | Akrep İğnesi Hançer |
| `hancer_kor.glb` | kor çatlaklı kara uzun hançer ("çevik silah") | Çevik | Efsane Suikastçı Hançeri |
| `cekic_safir.glb` | safir taşlı savaş çekici | Sağlıkçı | Usta Çekici Topuz |
| `topuz_altin.glb` | turuncu kristalli altın topuz | Sağlıkçı | Altın Kakmalı Topuz |
| `asa_yesil.glb` | ak kristalli kara asa | Büyücü | Cadı Asası |

Rogue Bow Hunter ve Rogue Bow Noble (yaylar) eklenmedi: oyunda yay kullanan sınıf ve yay eşyası yok.
