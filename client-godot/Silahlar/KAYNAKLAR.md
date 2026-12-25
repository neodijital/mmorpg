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

## silah_ekle.py ile eklenenler

`tools/meshy/silah_ekle.py` ile eklendi (≤ 4000 üçgen, 512 px doku, boyanmaz).

| Dosya | Kaynak dosya | Sınıf | Kullanan eşyalar | Tarih |
|---|---|---|---|---|
| `topuz_valor.glb` | tripo_convert_3c359002-edba-47a5-be2b-299a704c8b6b.fbx | Sağlıkçı | Valor Scepter | 19.12.2026 |
| `hancer_valor.glb` | tripo_convert_829c0577-29bc-480d-8f78-071e5a467f0e.fbx | Çevik | Valor Fang | 19.12.2026 |
| `kilic_titan.glb` | tripo_convert_ac97be69-b9e5-4f78-8b3f-04c2d6afb110.fbx | Savaşçı | Titan Blade | 19.12.2026 |
| `hancer_titan.glb` | tripo_convert_5919cf69-c089-4497-abe0-ebf18bc94455.fbx | Çevik | Titan Fang | 19.12.2026 |
| `asa_titan.glb` | tripo_convert_49f3f681-6192-4494-8326-fe88ba3bdd2e.fbx | Büyücü | Titan Staff | 20.12.2026 |
| `topuz_titan.glb` | tripo_convert_4e228ebc-6df7-49f2-9fdc-a7af44cb0ccf.fbx | Sağlıkçı | Titan Scepter | 20.12.2026 |
| `kilic_dragonlord.glb` | tripo_convert_e0a6ffc4-d282-44d6-9c56-8185af19de87.fbx | Savaşçı | Dragonlord Blade | 20.12.2026 |
| `asa_dragonlord.glb` | tripo_convert_57868060-3c22-4ff2-9581-47db1c91cfe4.fbx | Büyücü | Dragonlord Staff | 20.12.2026 |
| `topuz_dragonlord.glb` | tripo_convert_209608f8-5e25-4863-ad8f-35e36bb43955.fbx | Sağlıkçı | Dragonlord Scepter | 20.12.2026 |
| `yay_valor.glb` | tripo_convert_733807d2-e248-4ff4-befb-5bd259901df6.fbx | Çevik | Valor Bow | 20.12.2026 |
| `yay_titan.glb` | tripo_convert_487e5995-1ba8-46db-938a-8159e25da8b6.fbx | Çevik | Titan Bow | 20.12.2026 |
| `yay_dragonlord.glb` | tripo_convert_885704a8-a933-4fea-b835-dec2bb0d4395.fbx | Çevik | Dragonlord Bow | 20.12.2026 |
| `ok.glb` (ok efekti, ElementFx.Ok; silah değil) | tripo_convert_e6908d57-ef70-4e6f-a223-cd653b811039.fbx (arrow 3d model.zip) | Okçu oku | — | 21.12.2026 |
| `yay_egitim.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Twigbow | 22.12.2026 |
| `yay_avci.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Huntbow | 22.12.2026 |
| `yay_gumus.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Ashbow | 22.12.2026 |
| `yay_mithril.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Hawkstring | 22.12.2026 |
| `yay_yildiz.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Starshot | 22.12.2026 |
| `yay_goksel.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Skypiercer | 22.12.2026 |
| `yay_haydut.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Thornshot | 22.12.2026 |
| `yay_gulyabani.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Gravestring | 22.12.2026 |
| `yay_akrep.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Venomarc | 22.12.2026 |
| `yay_kara_cam.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Obsidarc | 22.12.2026 |
| `yay_cark.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Fortune Bow | 22.12.2026 |
| `yay_runlu.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Galebow | 22.12.2026 |
| `yay_gece.glb` | Tripo metinden (Smart Mesh Nexus v2) | Çevik | Duskwing | 22.12.2026 |
| `kilic_reis.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Outrider | 22.12.2026 |
| `kilic_gumus.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Falcora | 22.12.2026 |
| `kilic_kertenkele.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Scalebiter | 22.12.2026 |
| `kilic_mithril.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Rapcore | 22.12.2026 |
| `kilic_yildiz.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Stormrend | 22.12.2026 |
| `hancer_keskin.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Krisk | 22.12.2026 |
| `hancer_gulyabani.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Ghoulfang | 22.12.2026 |
| `hancer_gumus.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Jamdar | 22.12.2026 |
| `hancer_runlu.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Cleavor | 22.12.2026 |
| `hancer_yildiz.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Miraje | 22.12.2026 |
| `asa_gumus.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Starcaller | 22.12.2026 |
| `asa_mithril.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Lycanis | 22.12.2026 |
| `asa_totem.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Totemfire | 22.12.2026 |
| `asa_runlu.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Salamar | 22.12.2026 |
| `asa_yildiz.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Elixion | 22.12.2026 |
| `asa_ruh_atesi.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Soulpyre | 22.12.2026 |
| `topuz_egitim.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Cudgel | 22.12.2026 |
| `topuz_kutsal.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Tusk | 22.12.2026 |
| `topuz_dal.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Barkmaul | 22.12.2026 |
| `topuz_gumus.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Lobran | 22.12.2026 |
| `topuz_runlu.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Totarion | 22.12.2026 |
| `topuz_yildiz.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Ironpact | 22.12.2026 |
| `topuz_goksel.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Hellcrush | 22.12.2026 |
| `topuz_kor_isigi.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Cinderlight | 22.12.2026 |
| `gurz_tunc.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Bruxor | 22.12.2026 |
| `gurz_demir.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Crushel | 22.12.2026 |
| `gurz_trol.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı, Savaşçı | Grimmaul | 22.12.2026 |
| `gurz_runlu.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Thundrax | 22.12.2026 |
| `gurz_yildiz.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Ragnor | 22.12.2026 |
| `gurz_goksel.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Doomcrest | 22.12.2026 |
| `kilic_safir.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Sapphire Edge | 22.12.2026 |
| `kilic_yakut.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Ruby Drake | 22.12.2026 |
| `kilic_gul.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Rosethorn | 22.12.2026 |
| `kilic_firtina.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Crimson Storm | 22.12.2026 |
| `kilic_cark.glb` | Tripo metinden, silah sayfası (HD v3.1) | Savaşçı | Fortune Blade | 22.12.2026 |
| `hancer_zumrut.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Emerald Fang | 22.12.2026 |
| `hancer_gece_gulu.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Nightrose | 22.12.2026 |
| `hancer_buz_kesen.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Frostbite | 22.12.2026 |
| `hancer_kan.glb` | Tripo metinden, silah sayfası (HD v3.1) | Çevik | Bloodclaw | 22.12.2026 |
| `asa_gul.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Rose Crystal | 22.12.2026 |
| `asa_buzul.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Glacius | 22.12.2026 |
| `asa_alev.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Flamecaller | 22.12.2026 |
| `asa_zumrut.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Emerald Star | 22.12.2026 |
| `asa_cark.glb` | Tripo metinden, silah sayfası (HD v3.1) | Büyücü | Fortune Staff | 22.12.2026 |
| `topuz_cark.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Fortune Scepter | 22.12.2026 |
| `gurz_cark.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Fortune Mace | 22.12.2026 |
| `topuz_yaprak.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Verdant | 22.12.2026 |
| `topuz_gul.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Roselight | 22.12.2026 |
| `topuz_gok.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Skyhammer | 22.12.2026 |
| `topuz_bordo.glb` | Tripo metinden, silah sayfası (HD v3.1) | Sağlıkçı | Crimson Saint | 22.12.2026 |
| `hancer_cark.glb` | Tripo metinden (HD v3.1) | Çevik | Fortune Fang | 22.12.2026 |

## Unutulmuş Mahzen silahları (25.12.2026)

Var olan modellerden `tools/meshy/silah_boya.py` ile boyandı (koyu metal, yeşil parlayan rün ve taşlar). Üç kademe (Crypt,
Tomb, Gravelord) aynı modeli taşır.

| Dosya | Şeklin kaynağı |
|---|---|
| `kilic_mahzen.glb` | `kilic_mor.glb` |
| `hancer_mahzen.glb` | `hancer_mor.glb` |
| `yay_mahzen.glb` | `yay_runlu.glb` |
| `asa_mahzen.glb` | `asa_demir.glb` |
| `topuz_mahzen.glb` | `topuz_altin.glb` |
