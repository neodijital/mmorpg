# Özel silah modelleri (Meshy.ai)

Yavuz'un Meshy.ai aboneliğiyle metinden 3B üretildi (Aralık 2026, `tools/meshy/metinden_model.py`, model başına ~30 kredi).
Ücretli abonelikle üretilen modellerin sahibi üreten kişidir, ticari oyunda kullanılabilir.

| Dosya | Ne | Üçgen | Kullanan eşyalar |
|---|---|---|---|
| `ozel_kilic.glb` | ejder kanatlı balçaklı, runlu uzun kılıç | 4000 | Sapphire Edge, Ruby Drake, Rosethorn, Crimson Storm |
| `ozel_hancer.glb` | kavisli suikastçı hançeri | 3000 | Zümrüt Diş, Gece Gülü, Buz Kesen, Kan Pençesi |
| `ozel_asa.glb` | pençeler arasında kristalli asa | 4000 | Gül Kristali, Buzul, Alev, Zümrüt Yıldız asaları |
| `ozel_topuz.glb` | kanatlı, kristalli kutsal topuz | 4000 | Yaprak, Gül Işığı, Gök, Bordo Kutsal topuzları |
| `ozel_gurz.glb` | `cekic_safir.glb`'nin kopyası (Yavuz'un Tripo çekici); safir başı eşyanın rengine boyanır | 4000 | Güç topuzları ve gürzler (geçici, aşağıda) |

Hazırlama: doku 512 px (`glb_doku_kucult.py`), sonra `silah_hazirla.py` (uzun eksen +Y, sap y=0, uç y=1).
Renk tonu oyunda verilir (`silah.gdshader`): modeldeki mavi kristaller eşyanın rengine döner ve parlar.
Bu modellerin ikonları da (Esya/Ikon/<kod>.png) aynı modelden çizildi: `godot --path client-godot -- --oto-test --silah-ikon`.

### Geçici atamalar (0.81.0, Yavuz kararı 19.12.2026)

Kendi modeli olmayan her silah (yaylar hariç) türüne uyan `ozel_*` modeli eşyanın rengine boyalı taşır; `esyalar.yaml`'da
bu satırların sonunda `# gecici` yorumu var. Kılıç → `ozel_kilic`, hançer → `ozel_hancer`, asa → `ozel_asa`, Zekâ topuzu →
`ozel_topuz`, Güç topuzu/gürz (Bruxor, Crushel, Thundrax, Ragnor, Doomcrest, Grimmaul) → `ozel_gurz` (Zekâ topuzundan ayrı
görünsün diye çekiç). Hepsinin listesi ve Tripo istemleri: `tools/silah-durum/rapor.py`, `tools/silah-durum/tripo_listesi.md`.
Gerçek model gelince: `python tools/meshy/silah_ekle.py <indirilen.glb> <model_adi> <kod,...>` (`# gecici` kalkar).

## Kendi renkli silahlar (Meshy.ai, Aralık 2026)

Yavuz'un Meshy.ai aboneliğiyle üretildi (`silahlar.rar`, `silahlar2.rar`), FBX'ten `tools/meshy/silah_fbx.py` + `silah_hazirla.py`
ile çevrildi (≤ 4000 üçgen, 512 px doku). Boyanmazlar: renkleri modelin kendisinden gelir; parlak kısımları hafifçe ışır,
nadir/unique eşyada kenarda eşyanın rengi belirir.

| Dosya | Meshy adı | Sınıf | Kullanan eşyalar |
|---|---|---|---|
| `kilic_celik.glb` | Warrior Sword Steel | Savaşçı | Shortblade |
| `pala.glb` | Warrior Falchion | Savaşçı | Gorehew |
| `balta_demir.glb` | Warrior Axe Iron | Savaşçı | Gigaxe |
| `kilic_sovalye.glb` | Warrior Sword Knight | Savaşçı | Valor Blade |
| `kilic_suvari.glb` | Doomthorn Reaver (uzun saplı pala) | Savaşçı | Gladrix |
| `kilic_mor.glb` | Warrior Sword Purple | Savaşçı | (şimdilik kullanılmıyor; silahı 18.12.2026'da kalktı) |
| `kilic_kizil.glb` | Warrior Sword Red | Savaşçı | Ashreaver |
| `kilic_pembe.glb` | Warrior Sword Pink | Savaşçı | Imperax |
| `balta_buz.glb` | Warrior Axe Ice | Savaşçı | (henüz yok: oyunda buz baltası eşyası yok) |
| `hancer_celik.glb` | Rogue Dagger Steel | Çevik | Stinger |
| `hancer_kukri.glb` | Rogue Dagger Kukri | Çevik | Cutthroat |
| `hancer_mor.glb` | Rogue Dagger Purple | Çevik | Nightfangs |
| `hancer_buz.glb` | Rogue Dagger Ice | Çevik | Shardon |
| `hancer_kizil.glb` | Rogue Dagger Red | Çevik | Obsidra |
| `hancer_pembe.glb` | Rogue Dagger Pink | Çevik | Darkvein |
| `asa_mese.glb` | Mage Staff Oak | Büyücü | Oakwand |
| `asa_buz.glb` | Mage Staff Ice | Büyücü | Viperon |
| `asa_ulu_agac.glb` | Mage Staff Elderwood | Büyücü | Vinecaller |
| `asa_demir.glb` | Mage Staff Iron | Büyücü | (şimdilik kullanılmıyor; silahı 18.12.2026'da kalktı) |
| `asa_mor.glb` | Mage Staff Purple | Büyücü, Sağlıkçı | Fiendrod |
| `asa_basbuyucu.glb` | Mage Staff Archmage | Büyücü | Valor Staff |
| `asa_kizil.glb` | Mage Staff Red | Büyücü | Emberheart |
| `asa_pembe.glb` | Mage Staff Pink | Büyücü | Hysteron |
| `topuz_buz.glb` | Priest Mace Ice | Sağlıkçı | Smiter |
| `topuz_kizil.glb` | Priest Mace Red | Sağlıkçı | Magmor |

## Yavuz'un Tripo silahları (Aralık 2026, istemci 0.69.0)

Tripo3D'de Yavuz'un hesabıyla üretildi. "fantasy weapon" altı silahlık tek bir sayfa (tek mesh) olarak geldi;
`tools/meshy/silah_kit.py` kutularla (ikiz hançerde eğik kesimle) silah silah ayırdı, sonra `silah_hazirla.py ... -1`.
≤ 4000 üçgen, 512 px doku, boyanmaz.

| Dosya | Ne | Sınıf | Kullanan eşyalar |
|---|---|---|---|
| `kilic_runlu.glb` | mor taşlı rünlü kılıç | Savaşçı | Glaivex |
| `balta_kizil.glb` | kızıl kristalli kara balta | Savaşçı | (henüz yok: oyunda bu baltaya uyan eşya yok) |
| `hancer_yesil.glb` | yeşil bıçaklı hançer (ikiz hançerin biri) | Çevik | Scorpex |
| `hancer_kor.glb` | kor çatlaklı kara uzun hançer ("çevik silah") | Çevik | Dragonlord Fang |
| `cekic_safir.glb` | safir taşlı savaş çekici | Sağlıkçı | Forgemaul |
| `topuz_altin.glb` | turuncu kristalli altın topuz | Sağlıkçı | (şimdilik kullanılmıyor; silahı 18.12.2026'da kalktı) |
| `asa_yesil.glb` | ak kristalli kara asa | Büyücü | Hexwand |

Rogue Bow Hunter ve Rogue Bow Noble (yaylar) eklenmedi: oyunda yay kullanan sınıf ve yay eşyası yok.

## Yer tutucu yay (Okçu yolu, 18.12.2026, istemci 0.75.0)

`yay_yer_tutucu.glb`: `tools/meshy/yay_yer_tutucu.py` ile koddan üretildi (ahşap kollar, deri sap, kiriş; 312 üçgen,
dokusuz). Yavuz'un yay modelleri (Rogue Bow Hunter / Noble) depoya gelince bütün yaylar (`*_yay`, `egitim_yayi`,
`avci_yayi`) onlarla değişecek. Kullanan eşyalar: Twigbow, Huntbow, Ashbow, Hawkstring, Galebow, Starshot, Skypiercer.
