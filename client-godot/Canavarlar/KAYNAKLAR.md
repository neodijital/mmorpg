# Canavar ve sandık modelleri (Meshy.ai)

Yavuz'un Meshy.ai aboneliğiyle üretildi (Aralık 2026); ücretli abonelikle üretilen modeller ticari oyunda kullanılabilir.
Hepsi iskeletsiz; hareketleri kod verir (`Scripts/Entities/MonsterView.cs`). Hazırlama: `tools/meshy/canavar.py`.

| Dosya | Meshy modeli | Üçgen (önce → sonra) | Kullanan canavarlar |
|---|---|---|---|
| `yaban_domuzu.glb` | Tusker_of_the_Wild | 3,3 bin | Yaban Domuzu |
| `boz_kurt.glb` | giant_mythical_white_wolf | 4,6 milyon → 8 bin | Gri Kurt (griye boyalı), Sürü Lideri Kurt (koyu) |
| `dev_orumcek.glb` | Emberclaw_Scorpion (örümcek) | 4,0 milyon → 8 bin | Dev Örümcek |
| `boz_ayi.glb` | model_20260821 | 3,3 bin | Boz Ayı, Kara Ayı (koyu) |
| `sandik.glb` | Rune_etched_Treasure | 32 bin → 4 bin | ölen canavarın ganimet sandığı, etkinlik hazinesi |
| `bataklik_trolu.glb` | Siege_Colossus_Tower_Shield | → 8 bin | Bataklık Trolü (yeşile çalan), Trol Şefi (koyu) |
| `ork_savascisi.glb` | Armored_Orc_Warrior | → 8 bin | Ork Savaşçısı, Ork Savaş Beyi (altın tonlu) |
| `ork_okcusu.glb` | Hobgoblin_Archer | → 8 bin | Ork Okçusu |
| `alev_kartali.glb` | Emberwing_Harbinger | → 8 bin | Alev Kartalı |
| `kara_cam_akrebi.glb` | Molten_Scorpion | → 8 bin | Kara Cam Akrebi, Kum Akrebi (soluk), Dev Akrep |
| `ates_semenderi.glb` | Spined_Sentinel | → 8 bin | Ateş Semenderi (turuncu), Yaşlı Semender (kızıl) |

Hepsi `canavar.py` ile 8 bin üçgene indirildi, dosyada son boylarında (trol 2,0 m, ork 1,8, okçu 1,7, harpi 1,8, kartal 1,6,
akrep 0,9, semender 0,7; yaml'daki `boyut` bunun üstüne çarpılır). Gömülü dokunun adı model adına çevrildi ki Godot
`<ad>_<ad>.jpg` olarak çıkarsın. Görmek için `--oto-test --canavarlar2`.

# Animasyonlu hazır modeller (Adım 3, 17 Aralık 2026)

Modelin içinde `AnimationPlayer` varsa `MonsterView` hareketleri onunla oynatır (bekle, yürü, koş, saldırı, darbe, ölüm);
paketlerin farklı animasyon adları `MonsterView.AnimAdlari` tablosuyla eşlenir. Animasyonu olmayan modeller eskisi gibi
kodla oynar. Görmek için `--oto-test --canavarlar3`.

| Dosya | Kaynak | Lisans | İndirme | Kullanan canavarlar |
|---|---|---|---|---|
| `kaykit/iskelet_minion.glb` | KayKit Character Pack: Skeletons 1.0, Skeleton_Minion — Kay Lousberg, https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0 (commit 15b62b9) | CC0 1.0 (`kaykit/LICENSE.txt`) | 17.12.2026 | Hortlak (gulyabani, yeşile çalan) |
| `kaykit/iskelet_rogue.glb` | aynı paket, Skeleton_Rogue | CC0 1.0 | 17.12.2026 | Ocak Hortlağı (köz tonlu) |
| `kaykit/iskelet_warrior.glb` | aynı paket, Skeleton_Warrior | CC0 1.0 | 17.12.2026 | Lanetli Ustabaşı (boss) |
| `quaternius/yarasa.fbx` | Quaternius "LowPoly Animated Monsters", Bat — OpenGameArt kopyası: https://github.com/zuujis-cc0/opengameart-quaternius-3d-art (`lowpoly-animated-monsters`), asıl sayfa https://opengameart.org/content/lowpoly-animated-monsters | CC0 1.0 (`quaternius/License.txt`) | 17.12.2026 | Kül Yarasası (küle çalan) |
| `quaternius/ejder.fbx` | aynı paket, Dragon | CC0 1.0 | 17.12.2026 | Ejder Yavrusu (kızıla çalan) |
| `quaternius/kurt.glb` (kaynak `kurt.fbx`, `tools/canavar-modelleri/kurt_glb.py` ile çevrildi) | Quaternius "Animated Animales Low Poly" (Animal Pack Vol.2), Wolf — aynı arşiv (`animated-animales-low-poly`), asıl sayfa https://opengameart.org/content/animated-animales-low-poly | CC0 1.0 (arşivin `LICENSE` dosyası) | 17.12.2026 | Sinsi Tilki (küçük, turuncuya boyalı; paketteki tilki animasyonsuz ve yan yatık olduğu için) |
| `res://Karakterler/Kaynak/Rogue.fbx` (zaten projede) | Quaternius RPG Characters, Rogue | CC0 1.0 (`Karakterler/Kaynak/License.txt`) | — | Haydut Çırağı, Haydut Reisi (yana geniş, altın tonlu) |

Lisans sayfası indirmeden önce okundu: paketin `LICENSE.txt` dosyası "Creative Commons Zero, CC0 … free to use in personal,
educational and commercial projects" diyor (atıf zorunlu değil; yine de Teşekkürler ekranında anılıyor).
Hazırlama (`tools/canavar-modelleri/glb_kirp.py`): paketin 70+ animasyonundan yalnız Idle, Walking_A, Running_A,
1H_Melee_Attack_Chop, Unarmed_Melee_Attack_Punch_A, Hit_A, Death_A tutuldu; 1024 px doku 512 px'e indirildi.
Üçgen: ~5,3 bin (sınır 8 bin), dosya 0,6 MB.

## En çok görülen 10 canavar (bölgelerdeki doğma noktası sayısına göre)

| # | Canavar | Doğma noktası | Model | Hareket |
|---|---|---|---|---|
| 1 | Dev Örümcek (`dev_orumcek`) | 30 | Meshy | kod |
| 2 | Haydut Çırağı (`haydut_ciragi`) | 30 | **yeni: Quaternius Rogue** | **animasyon** |
| 3 | Gri Kurt (`boz_kurt`) | 25 | Meshy | kod |
| 4 | Boz Ayı (`boz_ayi`) | 24 | Meshy | kod |
| 5 | Sinsi Tilki (`sinsi_tilki`) | 20 | **yeni: Quaternius kurdu, turuncu** | **animasyon** |
| 6 | Yaban Domuzu (`yaban_domuzu`) | 20 | Meshy | kod |
| 7 | Çayır Tavşanı (`cayir_tavsani`) | 16 | **yok** (basit şekil) | kod |
| 8 | Orman Goblini (`orman_goblini`) | 12 | Meshy | kod |
| 9 | Hortlak (`gulyabani`) | 12 | **yeni: KayKit iskelet** | **animasyon** |
| 10 | Goblin Okçusu (`goblin_okcusu`) | 12 | Meshy (goblin) | kod |

Önceden 10'un 4'ünün modeli yoktu (haydut çırağı, sinsi tilki, çayır tavşanı, hortlak); şimdi yalnız çayır tavşanının yok.
Modelsiz kalan diğerleri: haydut reisi (artık var), ağaç ruhu, dev eşekarısı, zehirli sarmaşık ve daha üst bölgelerdeki pek çoğu.

## İleride eklenebilecekler

Yavuz 17.12.2026: Mixamo ve elle indirme şimdilik yok. Kendimizin indirebildiği CC0 kaynaklar:
- https://github.com/zuujis-cc0/opengameart-quaternius-3d-art (Quaternius'un OpenGameArt paketleri, CC0): örn.
  `lowpoly-animated-farm-animal-pack` (inek, at, domuz, koyun), `animated-human-low-poly`, `lowpoly-animated-knight`.
- KayKit paketleri GitHub'da (https://github.com/KayKit-Game-Assets), CC0.
Çayır Tavşanı için bu arşivlerde uygun model yok; şimdilik basit şekil.

İsteğe bağlı: Mixamo ile animasyon eklenirse `Canavarlar/mixamo/<model>/model.fbx` + `bekle/yuru/kos/saldiri/darbe/olum.fbx`
konduğunda oyun kendiliğinden kullanır (kod hazır, `MonsterView.MixamoYukle`). Şu an kullanılmıyor.

## Mixamo iskeletli canavarlar (istemci 0.94.0, 19 Aralık 2026)

Yukarıdaki FBX yolu yerine tek, animasyonlu `.glb` kullanılır (telefonda daha hafif, yatay kayma silinmiş).
Adımlar: statik model `.glb` → Mixamo'ya yüklenecek FBX (köşeler kaynatılmış: Mixamo ayrık köşeli modelde
"Unknown error while generating motion" verir) → Yavuz Mixamo'da iskelet takar, "With Skin" model + "Without Skin" klipler
→ `python tools/meshy/mixamo_canavar.py -- model.fbx <klasör> <ad>.glb "Idle=.." "Walk=.." "Run=.." "Attack=.." "Death=.."`.
Betik her klibin yolunu yazar: yürüme/koşu hızını (m/sn) `MonsterView.Models`'te `Yuru:`/`Kos:` olarak gir; oyun klibi
canavarın gerçek hızına uydurur ve hızlıyken koşuya geçer. Kaynak FBX'ler: depoda `mixamo/canavar/<model>/` (APK'ya girmez).

| Dosya | Mixamo klipleri (Creature Pack) | Yürüme / koşu | Kullanan canavarlar |
|---|---|---|---|
| `tas_dev.glb` (0.146.0'a kadarki eski model; yenisi en altta) | Idle: mutant breathing idle, Walk: mutant walking, Run: mutant run, Attack: mutant punch, Death: mutant dying (darbe klibi yok: kodla sarsılır) | 1,89 / 3,38 m/sn | Taş Dev, Jungle Taş Muhafız |

## Aralık 2026 üçüncü paket (istemci 0.61.0, Yavuz'un yüklediği modeller)

| Dosya | Kaynak | Üçgen | Kullanan canavarlar |
|---|---|---|---|
| `goblin_cekicli.glb` | Tripo3D "orman goblini" (Yavuz'un Tripo hesabı) | 50 bin → 8 bin, 1,2 m | Orman Goblini (okçu, şaman, kral eski goblinde) |
| `curuk_zombi.glb` | Meshy "Corpulent Fiend" (Yavuz'un Meshy aboneliği) | 740 bin → 8 bin, 2,0 m; yerdeki kan lekeleri silindi (`kopuk_temizle.py`) | Çürük Zombi |
| `kara_cam_muhafiz.glb` | Mixamo "Mutant" (Adobe Mixamo; Mixamo karakterleri oyunlarda telifsiz kullanılabilir, ham dosya ayrıca dağıtılmaz) | 11 bin, 1,9 m; T-pozdan kollar aşağı (`mixamo_statik.py`), iskeletsiz | Kara Cam Muhafız, Kara Cam Kolosu (mora çalan) |

Hepsi iskeletsiz; hareket `MonsterView` kodundan ("iki"). Komutlar:
`python canavar.py -- <fbx> <basecolor.png> goblin_cekicli.glb 8000 1.2 0 goblin_cekicli`,
`python canavar.py -- <Corpulent_Fiend.fbx> <png> fiend.glb 8000 2.0 0 sisko_iblis` + `python kopuk_temizle.py -- fiend.glb curuk_zombi.glb 0.1`,
`python mixamo_statik.py -- Mutant.fbx kara_cam_muhafiz.glb 1.9 kara_cam_muhafiz`.

## Aralık 2026 dördüncü paket (istemci 0.69.0, Yavuz'un Tripo modelleri)

| Dosya | Kaynak | Üçgen | Kullanan canavarlar |
|---|---|---|---|
| `tas_golem.glb` | Tripo3D "rock golem" (Yavuz'un Tripo hesabı) | 50 bin → 8 bin, 2,0 m | Kömür Golemi (koyu), Lav Golemi, Lav Devi (turuncu), Volkan Devi (kızıl-kahve) |
| `ogre.glb` | Tripo3D "ogre" | 50 bin → 8 bin, 2,0 m | Kül Devi (külrengi) |
| `kobra.glb` | Tripo3D "cobra snake" (iskeletli geldi, iskelet atıldı) | 10 bin → 6 bin, başı kalkık 0,9 m | Su Yılanı (camgöbeği ton) |

Hepsi iskeletsiz; hareket `MonsterView` kodundan (golem/ogre "iki", kobra "bocek"). Komut:
`python canavar.py -- <tripo.fbx> <..._basecolor.png> tas_golem.glb 8000 2.0 0 tas_golem` (kobra 6000 0.9).
Vitrin: `--oto-test --canavarlar5`.

# Tripo Studio paketi (istemci 0.99.0, 20 Aralık 2026)

Yavuz'un Tripo Studio hesabıyla (Studio MCP bağlayıcısı) metinden üretildi; istemler "canlı, doygun renk, elle boyanmış oyun
sanatı" der, "pastel, soluk" yasaktır. İstem listesi ve kredi hesabı: proje dosyalarında `tripo/eksik-canavarlar.md`.
Hazırlama: `tools/tripo/canavar_glb.py` (iskeletsiz, kodla oynar) ve `tools/tripo/canavar_rig.py` (Tripo iskeleti +
hazır klipler: idle, walk, run, slash/box_01/cast_a_spell, hit_to_body_01; "fall" yere yatmadığı için ölümde kullanılmıyor; ölüm klipleri aşağıdaki bölümde). Tripo'nun MCP dışa aktarımı meshopt sıkıştırmalı gelir:
önce `gltf-transform copy giris.glb cozulmus.glb`. 8 bin üçgen (bosslar 10 bin), 1024 px doku.

| Dosya | Model | Kullanan canavarlar |
|---|---|---|
| `cayir_tavsani.glb` | HD v3.1 | Çayır Tavşanı |
| `zehirli_sarmasik.glb` | HD v3.1 | Zehirli Sarmaşık |
| `agac_ruhu.glb` | HD v3.1, iskeletli ve animasyonlu | Ağaç Ruhu, Yaşlı Ağaç Ruhu (koyu) |
| `dev_esekarisi.glb` | HD v3.1 | Dev Eşekarısı |
| `bataklik_kurbagasi.glb` | HD v3.1 | Bataklık Kurbağası |
| `suluk_yigini.glb` | HD v3.1 | Sülük Yığını |
| `kertenkele_adam.glb` | HD v3.1, iskeletli ve animasyonlu | Kertenkele Adam, Kertenkele Savaşçısı (mavimsi) |
| `cadi.glb` | HD v3.1, iskeletli ve animasyonlu | Bataklık Cadısı, Sis Cadısı (soğuk), Kül Cadısı (kızıl) |
| `solucan.glb` | HD v3.1 | Kum Solucanı, Magma Solucanı (kızıl) |
| `ork_buyucusu.glb` | HD v3.1, iskeletli ve animasyonlu | Ork Büyücüsü |
| `kukurt_bocegi.glb` | HD v3.1 | Kükürt Böceği |
| `ates_elementali.glb` | HD v3.1 | Ateş Elementali, Alev Cini, Ruh Yakan (mavi), Kor Lordu, Kor Bekçisi |
| `iblis.glb` | HD v3.1, iskeletli ve animasyonlu | İblis (karabasan), İblis Okçusu, İblis Komutanı |
| `kanatli_iblis.glb` | HD v3.1 | Kanatlı İblis |
| `kor_sovalyesi.glb` | HD v3.1, iskeletli ve animasyonlu | Kor Şövalyesi, Kor Generali (altın tonlu) |
| `tepegoz.glb` | HD v3.5, iskeletli ve animasyonlu | Kiklop (boss) |
| `demir_tulpar.glb` | HD v3.5 | Demir Aygır (boss) |
| `sahmeran.glb` | HD v3.5 | Yılan Kraliçesi (boss) |
| `lav_titani.glb` | HD v3.5, iskeletli ve animasyonlu | Lav Titanı (boss) |
| `kul_ejderi.glb` | HD v3.5 | Kül Ejderi (boss) |

Kül Kurdu ve Cehennem Tazısı yeni model almadı: `boz_kurt.glb`'nin kül ve kor tonları. Görmek için
`--oto-test --canavar-dizisi=kod:boyut,kod:boyut,...` (yakın plan ilk dördü).

## Tripo iskeleti, eski modellere (istemci 0.101.0)

`boz_kurt`, `boz_ayi`, `yaban_domuzu` (quadruped) ve `dev_orumcek`, `kara_cam_akrebi` (octopod) oyundaki .glb'leri
Tripo Studio'ya içe aktarılıp (tripo_import_model) iskelet takıldı, hazır `walk` klibi verildi (tools/tripo/canavar_rig.py).
Bekleme klibi yok: MonsterView beklerken yürüme klibini ilk karesinde durdurur. Saldırı, darbe ve ölüm kodla.
Aynı modeli kullanan kurt ailesi, Kara Ayı, Sarmaşık Örümceği ve akrepler de yürür.

## Tripo iskeleti, insan biçimli eski modellere (istemci 0.123.0, 21 Aralık 2026)

Mixamo'nun otomatik iskeleti kambur ve kolu gövdeye yapışık trolde hata verdi; Yavuz'un onayıyla 6 model Tripo Studio'ya
içe aktarılıp biped iskelet takıldı (model başına 25 kredi), hazır klipler ücretsiz: idle, walk, run, slash (ateş
elementalinde cast_a_spell), hit_to_body_01. Ölüm yine kodla devrilir. `tools/tripo/canavar_rig.py` ile 8 bin üçgen.

| Dosya | Kullanan canavarlar |
|---|---|
| `bataklik_trolu.glb` | Bataklık Trolü, Trol Şefi, Çamur Trolü, Jungle Trol (yere inen zırhlı kolun eli ve parmakları ön kola katıldı: `L_Forearm=L_Hand,L_Pinky*,...`, kol dirsekten düz bükülür) |
| `tas_golem.glb` | Kömür Golemi, Lav Golemi, Lav Devi, Volkan Devi |
| `ork_savascisi.glb` | Ork Savaşçısı, Ork Savaş Beyi, Kabile Savaşçısı, Kabile Şefi |
| `goblin_cekicli.glb` | Orman Goblini |
| `ates_elementali.glb` | Ateş Elementali, Alev Cini, Ruh Yakan, Kor Lordu, Kor Bekçisi |

## Bütün canavarlara iskelet ve klip (istemci 0.129.0, 21 Aralık 2026)

Yavuz'un isteğiyle iskeletsiz kalan bütün modeller Tripo Studio'da iskelet aldı (19 iskelet × 25 kredi = 475 kredi).
Hazır klip yalnız insan biçimlide tam (idle, walk, run, slash, hit_to_body_01); dört ayaklı (quadruped) ve altı
ayaklıda (hexapod) yalnız `walk`, yılanda (serpentine) `march` (dosyada `walk` adıyla), kuşta (avian) ve "others"ta hiç
yok. Eksik bekleme, saldırı ve darbe klipleri `tools/tripo/canavar_klip.py` ile kodla yazıldı (canavar_rig.py çağırır):
gövde zinciri öne eğilip geri gelir, baş çevrilir, kuyruk sallanır, kanatlar çırpılır, bacaklar yerde kalır. Kuşta ve
"others"ta yürüme de kodla (kanat çırpma/dalgalanma). Ölüm yine kodla devrilir.

| Grup | Dosyalar |
|---|---|
| İnsan biçimli, Tripo hazır klipleri | `ogre.glb`, `curuk_zombi.glb`, `ork_okcusu.glb`, `kara_cam_muhafiz.glb`, `kanatli_iblis.glb` |
| Dört ayaklı (Tripo walk + kod klipleri) | `ates_semenderi.glb`, `bataklik_kurbagasi.glb`, `cayir_tavsani.glb`, `demir_tulpar.glb` (yandan bakıyordu, 90° döndürüldü), `kul_ejderi.glb` |
| Altı ayaklı (Tripo walk + kod klipleri) | `kukurt_bocegi.glb`, `dev_esekarisi.glb` |
| Kuş (hepsi kod) | `harpi.glb`, `alev_kartali.glb` |
| Yılan (Tripo march + kod klipleri) | `kobra.glb`, `solucan.glb`, `sahmeran.glb` |
| Others (hepsi kod) | `suluk_yigini.glb`, `zehirli_sarmasik.glb` |
| Önceden yalnız yürüyen (kod klipleri eklendi) | `boz_kurt.glb`, `boz_ayi.glb`, `yaban_domuzu.glb`, `dev_orumcek.glb`, `kara_cam_akrebi.glb` |

## Jungle Fat Warrior (21 Aralık 2026)

`jungle_fat_warrior.glb`: Jungle etkinliğinin boss'u. Yavuz'un onayıyla Tripo Studio'da metinden üretildi (HD v3.5), biped
iskelet (25 kredi) ve hazır klipler (idle, walk, run, slash, hit_to_body_01) aldı. Göbekli, yeşil derili, kabile boyalı orman
savaşçısı; sağ elinde kemik dikenli gürz. `canavar_rig.py -- coz.glb jungle_fat_warrior.glb 10000 2.0 -90 jungle_fat_warrior`
(10 bin üçgen, 1024 px doku, 2,0 m). Ölüm kodla devrilir.

# Saldırı, yürüme ve ölüm klipleri (istemci 0.139.0, 22 Aralık 2026)

Bütün yaratık modellerinde artık bekleme, yürüme, saldırı ve ölüm klibi var. Klipler `.glb` dosyalarının içindedir; mesh, doku ve
kabartma değişmedi. Hepsi kredisiz, kendi araçlarımızla yazıldı:

- `python tools/tripo/canavar_hareket.py client-godot/Canavarlar [ad ...]`: insan biçimli olmayan 19 model ve Sinsi Tilki'ye
  türüne göre elle tasarlanmış saldırı ve ölüm (kurt ısırır, ayı pençe atar, aygır şahlanır, akrep kuyruğunu saplar, böcekler
  sırtüstü kıvrılır). Tripo'nun yürüyüşü ayakları yere gömen ya da hiç yürüyüşü olmayan modellere yeni yürüme (semender,
  kurbağa, tavşan, örümcek, akrep, kükürt böceği, eşekarısı, solucan, şahmeran, harpi, kartal, sülük yığını, sarmaşık).
- `python tools/tripo/olum_aktar.py client-godot/Canavarlar [ad ...]`: 20 insansıya Mixamo ölümü. İri olanlar
  `mixamo/canavar/tas_dev/mutant dying.fbx`, ötekiler `mixamo/cevik/yay_olum.fbx` (bpy gerekir). Ayağı yere gömülen hazır
  klipleri de yere kadar kaldırır.

Bir model yeniden iskeletlenirse önce `canavar_rig.py`, sonra bu iki araç çalıştırılır; `canavar_hareket.py` içindeki `YARATIK`
tablosunda kemik sıra numaraları yeni iskelete göre yazılmalıdır. Ölüm en çok 2,2 sn (ceset 3 sn görünür).
Görmek için: `--oto-test --canavar-dizisi=boz_kurt:1,harpi:1`.

# Yeni Taş Dev (istemci 0.147.0, 22 Aralık 2026)

`tas_dev.glb`: Yavuz'un onayıyla Tripo Studio'da metinden üretildi (HD v3.1, 198 bin üçgen), biped iskelet ve hazır
`hit_to_body_01` klibi aldı. Kullanan: Taş Dev, Jungle Taş Muhafız (yosun yeşili). Bekleme, yürüme, koşu, yumruk ve ölüm
`mixamo/canavar/tas_dev/` kliplerinden aktarıldı (kredisiz). Yürüme / koşu 1,79 / 3,2 m/sn. Adımlar:

```
gltf-transform copy ham.glb ham_c.glb ; gltf-transform copy iskeletli.glb iskeletli_c.glb        # meshopt çözülür
python tools/tripo/canavar_glb.py -- ham_c.glb statik.glb 12000 3.0 -90 tas_dev
python tools/meshy/zirh_yont.py -- ham_c.glb statik.glb - kabartma --boyut=2048 --notr=0 --cekic=0 --olcekle
python tools/tripo/canavar_rig.py -- iskeletli_c.glb cikti/tas_dev.glb 12000 3.0 -90 tas_dev
python tools/tripo/olum_aktar.py cikti tas_dev                                                    # HEPSI listesi: bütün klipler
python tools/meshy/doku_ayrinti.py cikti/tas_dev.glb kabartma --renk=0 --harita=512 --orm=256
```

# Gerçekçi yaratıklar, silahlar ve gerçek vuruşlar (istemci 0.164.0, 23 Aralık 2026)

Yavuz'un gece verdiği 1.000 kredilik izinle Tripo Studio'da metinden üretildi (HD v3.1, 120 bin üçgen): `haydut`, `haydut_reisi`,
`gulyabani` (Hortlak, Ocak Hortlağı), `ustabasi` (Lanetli Ustabaşı), `goblin` (dört goblin), `kertenkele` (iki kertenkele), `tilki`,
`tavsan`, `akbaba` (Kanyon Akbabası), `harpya` (Harpi, Tapınak Harpisi), `ejder_yavrusu`, `yarasa`. Eski KayKit iskeletleri, Quaternius
kurt/yarasa/ejder, `cayir_tavsani`, `harpi`, `kertenkele_adam`, `orman_goblini`, `goblin_cekicli` oyundan çıktı (git geçmişinde durur).

Adımlar Yeni Taş Dev ile aynı; farklar:
- `canavar_rig.py ... --kuyruk=5`: insansı iskelete kuyruk kemikleri ekler (kertenkele), hareketini `olum_aktar.py` yazar.
- `canavar_hareket.py`: `kanatli` (akbaba, harpya, ejder yavrusu, yarasa) ve `kos_dort` (kurt, ayı, domuz, aygır, tilki, Kül Ejderi'ne
  dört nala koşu klibi `run`).
- `olum_aktar.py` → `HEPSI`: 24 insansının saldırıları Mixamo'dan; çoğunda iki vuruş (`attack`, `attack2`), oyun sırayla oynatır.
  Tripo'nun 5-7 saniyelik `slash` / `cast_a_spell` klipleri dosyalardan atıldı.
- `klip_hizi.py`: yürüme/koşu kliplerinin yerdeki hızını ölçer, `MonsterView.KlipHizi` satırlarını yazar. Klip değişince yeniden çalıştır.
- `canavar_silah.py`: `Silah/` klasöründeki 700 üçgenlik silahlar (oyuncu silahlarından küçültüldü). `MonsterView.SilahTak` elin parmak
  kemiklerinden yön bulup takar; ölünce silah yere düşer.
- `zirh_yont.py` bu modellerde 10 GB'a kadar bellek ister: teker teker çalıştır, o sırada oyunu açma.
