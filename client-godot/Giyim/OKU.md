# Giyim: karakterin üstünde görünen eşya modelleri

Kask, zırh, eldiven, çizme, yüzük, küpe, kemer ve kolyenin karakterde görünen 3B modelleri bu klasöre konur
(silahlar `../Silahlar/`). Kod: `Scripts/Entities/CharacterGear.cs`. Bir eşyanın görünmesi için iki adım yeter:

1. Modeli buraya koy: `Giyim/<model>.glb` (ör. `Giyim/kask_demir.glb`).
2. Eşyaya yaz: `server/data/esyalar.yaml` → `model: kask_demir`.

Model yoksa ya da `model:` boşsa eşya karakterde görünmez (pencerede yalnız ikonu durur). Aynı modeli birden çok eşya
kullanabilir. Diğer oyuncular da görür: sunucu takılı eşyaları `EntityInfo.gear` ile yollar (0.59.0+).

## Nereye takılır (soketler)

Her karakter modelinde kendiliğinden ölçülür; insan/elf ve dört sınıfta aynı model doğru yere oturur.

| Yuva | Soket | Modelin başlangıç noktası (0,0,0) |
|---|---|---|
| Kask | baş | başın ortası |
| Küpe 1 / Küpe 2 | sağ / sol kulak | kulak memesi (küpe buradan aşağı sarkar) |
| Kolye | boyun | boynun dibinin önü (kolye buradan göğse sarkar) |
| Zırh | göğüs | göğsün ortası |
| Eldiven | iki el | elin ortası; model **sağ el** için yapılır, sol ele aynalanarak takılır |
| Yüzük 1 / Yüzük 2 | sağ / sol el | parmak hizası (yüzük halkasının ortası) |
| Kemer | bel | belin ortası (kalça kemiği hizası) |
| Çizme | iki ayak | tabanın ortası; model **sağ ayak** için yapılır, sol ayağa aynalanır |

## Model biçimi

- +Y yukarı, karakter **-Z yönüne bakar** (önü -Z), +X karakterin sağı.
- 1 birim = 1 metre, 1,8 m boyunda bir karaktere göre ölçülü (yüzük çapı ~3-4 cm, kask ~25 cm).
  Karakter daha kısa/uzunsa model aynı oranda ölçeklenir.
- Dokulu olsun (düz renkli low-poly model kullanılmaz). Gölge düşürmez; toon stili kodla uygulanır.
- Gerekirse ince ayar: `CharacterGear.cs → GearFit` tablosuna `{ "model_adi", (kaydırma, boy çarpanı) }`.

## Tam zırh (giyilen gövde)

`.glb` kendi iskeletini ve deriye bağlı mesh'ini içeriyorsa (karakterlerle aynı kemik adları: Hips, Spine02, neck,
Head, LeftHand, RightFoot...), mesh karakterin iskeletine bağlanır ve animasyonlarla birlikte hareket eder.

- **Zırh** yuvasında böyle bir model takılınca karakterin kendi gövdesi gizlenir: model karakterin tamamıdır
  ("aynı savaşçı, bu zırhla" Meshy'de üretilip aynı iskelete bağlanır, `tools/meshy/iskelet_aktar.py`).
- Kask, eldiven ve çizmede deriye bağlı model gövdenin üstüne giyilir (gövde gizlenmez).

## Eldiven ve çizme bükülür (0.100.0)

Statik (iskeletsiz) eldiven ve çizme sokete sabit takılmaz: soket yerine konduktan sonra köşeleri o anda en yakın
kemiklere bağlanır (eldiven: önkol + el, çizme: baldır + ayak + parmak). Böylece diz/bilek bükülünce uzun çizme
baldırla birlikte döner. Kod: `CharacterGear.cs → SkinToChain`. Modelde ek bir şey gerekmez.

## Parçalardan gövde zırhı (0.105.0)

Gövde zırhı iskeletsiz bir model de olabilir (göğüslük + etek gibi ayrı parçalar): göğüs soketine konur, köşeleri gövde
kemiklerine (kalça, omurga, boyun, omuz, kol, uyluk) o anda bağlanır ve karakterin **üstüne** giyilir (gövde gizlenmez).
Araç: `tools/meshy/zirh_kit.py -- <ayar.json> <Giyim/model.glb>` (parçaları karakterin dinlenme pozundaki kutulara
yerleştirir). İlk örnek: `zirh_kara_plaka` (Yavuz'un "low armor set"i), ayarlar `tools/meshy/zirh_kit/kara_plaka.json`.
0.105.1: Yavuz seti gümüş istedi; dört dokunun (`*_kara_plaka_*_low_set.jpg`; 0.108.0'dan beri kask ve zırhta `*_kara_plaka_*_kara_plaka.jpg`) metal kısımları
`tools/meshy/doku_gumus.py` ile gümüşe çevrildi (adlar "kara_plaka" kaldı). Dikkat: oyunun karakter stili dokuyu
belirgin açar, bu yüzden gümüş doku koyu-orta gri yapılır (açık gri oyunda beyaz görünür).
0.108.0: Savaşçı miğferi büyüktü (genişlik 0,30 m, baş kutusu insanda ~0,19 m): **miğfer genişliği 0,235 m** (başlık 0,25)
olsun; gövde zırhı kutuları daraltıldı (göğüslük ±0,28). Aynı yolla Çevik (`*_cevik_plaka`, gümüş) ve Büyücü
(`*_buyucu_deri`, deri) setleri eklendi; ayarlar `tools/meshy/zirh_kit/cevik_plaka.json` ve `buyucu_deri.json`
(içlerinde sayfa bölgeleri ve parça ayarları da yazılı). Hazır set sayfası adımları: FBX → glb, `kit_bolge.py`
(bölgelere ayır, kırıntıları at), `cift_ayir.py` (eldiven/çizme çifti), gerekirse `ust_uste.py` (dizliği çizmenin
üstüne), sonra `giyim_parca.py` ve `zirh_kit.py`. Sayfadaki eldiven eğikse `"pca":1` ekle; avuç yukarı geldiyse
`"isaret":[1,-1]`. Miğfer yüzü kapatıyorsa `"kaydir":[0,0,0.02]` gibi yukarı al. Doku adı artık modelin adı
(`<model>_<model>.jpg`); yeni doku içe aktarılınca `compress/mode=2` yap.
Deneme: `--oto-test --giyim-vitrin=sinif:cevik,kask:...,zirh:...,eldiven:...,cizme:...` (sinif: cevik, buyucu, saglikci;
yazılmazsa Savaşçı).
0.117.0: Yavuz "tam kaplamamış" dedi (karakterin kendi pantolonu/kolu zırhın arasından görünüyordu). Setin iç giysisi
(gambeson) `tools/meshy/giysi_uydur.py` ile karaktere oturtulup `zirh_kara_plaka`'ya eklendi. `CharacterGear.CoversBody`
listesindeki zırh takılıyken gövde mesh'inden yalnız baş/boyun üçgenleri kalır (eldiven yoksa eller, çizme yoksa ayaklar
da); zırh çıkınca gövde geri gelir. Zırh kemik zincirine önkol→el ve baldır→ayak eklendi (kol ve paça dirsek/dizde bükülür).
Gümüş renk: `doku_gumus.py --parlak=0.85 --ton=1,1,1.03` (telefonda mavimsi duruyordu), zırh dokusunda
`--kumas=<uv_maske.py giysi.glb>` ile iç giysi kumaş renginde kalır.
Eldiven soketinin +X'i elin dinlenme pozundaki yönüne döner (A-pozunda kol aşağı iner), uzun kolluklu eldiven önkola oturur.

## Tripo'dan giyim parçası (kask, eldiven, çizme)

`tools/meshy/giyim_parca.py -- <girdi.glb> <Giyim/model.glb> <kask|eldiven|cizme> [ayar.json]`: yön, boy, başlangıç
noktası, üçgen (kask 5000, eldiven/çizme 3500) ve doku (1024 px). Tripo Studio GLB'si meshopt sıkıştırmalıdır, önce
`gltf-transform copy`. İlk Tripo denemesi (Savaşçı Gümüş Plaka, 20.12.2026, PR 166; modelleri 0.105.0'da kara plaka setiyle değişti) ayarları:

| Parça | ayar.json |
|---|---|
| kask | `{"don":[0,0,90]}` (Tripo +X'e bakar) |
| eldiven | `{"pca":1,"ayna":1}` (eğik geldi; Tripo sol el üretti, sağa çevrildi) |
| çizme | `{"don":[0,0,180]}` |

Gövde zırhı: `tripo_karakter.py` (`{"don_z":-90,"kopuk_esik":0}`, 9500 üçgen, 1,85 m) → `iskelet_aktar.py` (kaynak
iskelet: 5343780'deki `savasci_elf.glb`, klip `Idle`, silah 0). Eklem dosyası: `tools/meshy/eklemler/zirh_gumus_plaka.json`.

Deneme: `--oto-test --giyim-vitrin=kask:kask_gumus_migfer,zirh:zirh_gumus_plaka,eldiven:eldiven_gumus_plaka,cizme:cizme_gumus_plaka`
(sunucusuz, ~20 sn): Savaşçı insan ve elf, çıplak ve giyik, dört yandan, baş yakın, saldırı.

## Tam karakter zırhı ve bölgeleri (0.124.0)

Sınıfa/ırka özel model: eşyanın modeli `m` ise önce `Giyim/m_<sınıf>_<ırk>.glb`, sonra `m_<sınıf>.glb`, sonra
`m_<ırk>.glb`, en son `m.glb` yüklenir (`CharacterGear.LoadGear`). Savaşçı Gümüş Plaka Zırh: `zirh_kara_plaka_savasci.glb`
(Tripo Studio text_to_model HD v3.1, 25 kredi; tek parça tam zırhlı şövalye, miğfer/eldiven/çizme dahil). Elf kendi
tasarımını giyer: `zirh_kara_plaka_savasci_elf.glb` (ince, yaprak işlemeli, kanatlı elf miğferi; 25 kredi). Diğer sınıflar
parçalı `zirh_kara_plaka.glb`'yi giyer.

Tam zırhın miğfer (Head kemiği; boyunluk kalır), eldiven (el/parmak) ve çizme (ayak/parmak) bölgesi yalnız o yuvada
AYNI setin parçası takılıyken görünür (`kask_kara_plaka` ↔ `zirh_kara_plaka`: tür önekinden sonraki ad aynı). Yuva boşsa
o bölge zırhtan kesilir, karakterin kendi başı/eli/ayağı görünür; başka bir setin parçası takılıysa o parça görünür.
Aynı setin ayrı parçası (kask_kara_plaka...) tam zırh takılıyken gizlenir.

Üretim: `tripo_karakter.py -- <fbx> <basecolor> statik.glb 12000 1.85 {"don_z":-90,"kopuk_esik":0}` →
`iskelet_aktar.py -- <68c95b6^ savasci_elf.glb> statik.glb eklemler/zirh_kara_plaka_savasci[_elf].json out.glb Idle 0`
(eklemler önden 0,1 m ızgaralı Cycles render'ından). Deneme: `--giyim-vitrin=zirh:zirh_kara_plaka` (yalnız zırh: baş,
el, ayak çıplak), `kask:kask_kara_plaka,zirh:zirh_kara_plaka` (miğferli) ve dört parça (tam).

## Bütün sınıflarda ırka özel tam zırh (0.125.0)

Gümüş setin her sınıf ve ırk için ayrı tam karakter modeli var (Tripo HD v3.1, 25'er kredi):
`zirh_cevik_plaka_cevik_{insan,elf}`, `zirh_buyucu_deri_buyucu_{insan,elf}`, `zirh_saglikci_pullu_saglikci_{insan,elf}`.
Yavuz: Büyücü ve Şifacı'da çelik plaka yok, kumaş/deri/tekstil ağırlıklı. Şifacı Gümüş Pullu eşyalarının yalnız sınıf/ırk
modeli var (ortak `zirh_saglikci_pullu.glb` yok; kask/eldiven/çizme modeli de yok, yalnız tam zırhın bölgesini açar).

`iskelet_aktar.py` ek ayarları (eklem json'u):
- `bas_ustu` (z) ve `bas_yani` ([|x|, z]): şapka kenarı gibi başın üstü/yanındaki her şey yalnız başa bağlanır; yoksa
  başlık takılı değilken baş kesilince kenar parçaları havada kalır.
- `etek` ([z_alt, z_ust, r]): uzun cübbe/pelerin katmanları bacak ekseninden r'den uzaksa ağırlığı yalnız (x, z)'ye göre
  (kalça ↔ o yanın uyluğu) alır; katmanlar birbirinin içinden geçip "yırtık" görünmez.
Şapkalı modelde boy, şapka ucu dahil verilir: `tripo_karakter.py` boyu 1,85 yerine 2,05 (büyücü insan), 1,94 (büyücü elf).
Kaynak iskeletler: Çevik `68c95b6^:cevik_elf.glb`, Büyücü/Şifacı `5343780:{buyucu,saglikci}_insan.glb`.

## Deneme

`godot --path client-godot -- --oto-test --giyim-soket --cikti=DIR`: 8 karakterde bütün soketlere renkli deneme
işaretleri takar ve önden/yandan çeker (işaretler yalnız bu testte var).

## Altın Kakmalı set (0.126.0)
- 16 altin_* eşyası `model: <tur>_altin` → `zirh_altin_<sınıf>_<ırk>.glb` (8 model, Tripo text_to_model, 25 kredi/model).
- Stil: çelik + ince altın işleme (sade). Büyücü/Şifacı kumaş-deri cübbe; eklem dosyalarında `etek` (insan büyücü 0.4, elf büyücü 0.38, insan şifacı 0.3, elf şifacı 0.45).
- Savaşçı kaynağı `68c95b6^:Karakterler/savasci_elf.glb`.

## Unique setler: Valor (0.126.0), Titan ve Dragonlord (0.127.0)
- Model adları `zirh_valor`, `zirh_titan`, `zirh_dragonlord` (dosya `zirh_<set>_<sınıf>_<ırk>.glb`, 24 model). Bu setlerde miğfer/eldiven/çizme eşyası yok:
  `CharacterGear.OwnExtremities` ile boş eldiven/çizme yuvası zırhın kendi el/ayağını gösterir, başka set takılınca o bölge kesilir. Baş her zaman karakterin.
- Renk: Valor beyaz-altın + kraliyet mavisi (ikon `#4a7fe0`), Titan koyu bronz + eski altın (`#b8864b`), Dragonlord siyah + kor (`#ff5a1a`).
- Modeller başsız (miğfersiz) üretildi; istemde "Bare head, no helmet".
- `etek` 4. değer x_max: kola bağlı geniş/sarkık yenler etekten sayılmasın. Sarkık yenli model yine de yürürken diken gibi gerildi (Dragonlord elf büyücü): istemde "tight fitted long sleeves" + negatifte "wide/hanging sleeves" iste.

## Unique miğfer/eldiven/çizme ve Mithril (0.128.0)
- Valor/Titan/Dragonlord'a 36 eşya (sınıf başına miğfer/başlık/şapka, eldiven, çizme; model `kask_<set>`, `eldiven_<set>`, `cizme_<set>`).
  Miğferler ayrı katı model: `kask_<set>_<sınıf>.glb` (Tripo text_to_model 8000 üçgen, ırk ortak). Eldiven/çizmenin glb'si yok:
  takılınca tam zırhın kendi el/ayağı görünür. `OwnExtremities` setlerinde zırhın baş bölgesi hiç açılmaz, miğfer ayrı görünür.
- Miğfer `giyim_parca.py` ayarı: boy savaşçı 0.235, çevik 0.22, büyücü 0.25, şifacı 0.22. Soket baş kutusunun ortası (göz hizası):
  tam miğfer `kaydir` z 0.02, şapka 0.08-0.12 (kenarı alına otursun), taç/diadem 0.02-0.07. Dik gelen halka diademde `don` [0,-90,90].
- Mithril: 16 mithril_* eşyası `model: <tur>_mithril` → `zirh_mithril_<sınıf>_<ırk>.glb` (8 model, miğferli). Mithril unique değil:
  miğfer/eldiven/çizme bölgesi yalnız aynı set parçası takılıyken açılır.
- `iskelet_aktar.py`'de "Bone Heat ... failed" ve VEKIL_AGIRLIKSIZ = hepsi çıkarsa eklem json'una `"voxel": 0.018` (veya 0.022) yaz.

## Set dışı nadir zırhlar (0.159.0)
- 5 gövde `zirh_{komutan,akrep}_savasci`, `zirh_kara_cam_cevik`, `zirh_alev_buyucu`, `zirh_magma_saglikci` (`_insan` ve `_elf`), `OwnExtremities` listesinde.
  5 kask `kask_{kor,alev_tuyu,kor_taci,kul_cadisi,demir_kubbe}`, 5 eldiven `eldiven_{ork_deri,semender,alev_oku,yavru_pulu,kertenkele}`,
  5 çizme `cizme_{kurbaga,solucan,kul_postu,magma_derisi,tavsan}`. Hepsi Tripo text_to_model HD v3.1, 25 kredi (toplam 675, iki elf gövdesi yeniden üretildi).
- `CharacterGear.KapaliUzuv`: uzun eldiven/çizmenin koncu önkol/baldır eksenine kaydırılır (`OturtUzva`), altında kalan gövde ve zırh üçgenleri
  çizilmez (`Ortulu`). Yeni uzun eldiven/çizme gelince adını bu listeye ekle.
- Kaskın içinden taşan saç/kulak: aşağıda "Kaskın baş dolgusu" (0.187.0; eski `KapaliKask` listesi kalktı).
- `UzunEtek`: diz altına inen cübbede yüksek çizmenin koncu baldırın yarısından yukarıda kesilir (yoksa kumaştan taşar).
- `giyim_parca.py`: eldiven `{"pca":1,"boy":0.40,"orta":0.68}` ya da dik gelen modelde `"don":[0,-90,180]` (sol el geldiyse `"ayna":1`),
  çizme boy 0.58 (burun -Y ise `"don":[0,0,180]`, +X ise 90), kask +X'e bakıyorsa `don` z 90, -Y'ye bakıyorsa 180.
- Model bacakları önlü arkalı (yürür gibi) gelirse iskelete oturmaz: istemde "both legs straight and side by side, both feet at the same depth",
  negatifte "walking, stride, one leg forward".

## Süreli kostüm: Warie (0.184.0)
- Çevik: `zirh_warie_cevik.glb` (14 bin üçgen; insan ve elf aynı modeli giyer, iskelet adları ortak) ve `kask_warie_cevik.glb` (8 bin üçgen).
  Tripo text_to_model HD v3.1; kaynaklar `/mnt/project-files/kostum/kaynak/` (depoda değil).
- Zırh: `tripo_karakter.py` (14000 üçgen, 1.85, `{"don_z":-90,"kopuk_esik":0}`) → `iskelet_aktar.py` (`68c95b6^:cevik_elf.glb`,
  `eklemler/zirh_warie_cevik_insan.json`; `bas_disi`: yukarı uzanan omuz tüyleri başa bağlanmasın) → `zirh_yont.py` → `doku_ayrinti.py`.
- Kask: `giyim_parca.py` `{"don":[0,0,90],"boy":0.3,"ucgen":8000}`; Tripo mavi verdi, renk dokusu griye çevrildi (mor taş kaldı).
  Açık yüzlü ama yanakları kapalı: saç ve kulak baş dolgusuyla içeride kalır.
- Mor taşlar `toon_ayrinti_govde.gdshaderinc` → `mucevher_guc` ile kendi ışığını verir (dokusunun adında `_warie_` geçen giyim).
- Savaşçı, Büyücü, Sağlıkçı (0.186.0): aynı yol, `eklemler/zirh_warie_<sınıf>.json`; renk `warie_renk.py`, cübbelerde `zirh_yont.py --notr=0.6`.
  Kasklar `don` [0,0,90], 8000 üçgen: sağlıkçı boy 0.3; büyücü tacı boy 0.3, `kaydir` z 0.09 (saçı örtmez);
  savaşçı boy 0.55, `esnet` [1,0.88,0.85], `kanat` [0.105,0.55] (kabartması esnetilmemiş kopyadan pişti: `zirh_yont.py` esnemiş kaskı kaynakla eşleyemez).
- Büyücüde bone heat `voxel` 0.02'de hiç tutmadı (eller bacağa uzuyordu), 0.012'de tuttu; `iskelet_aktar.py` artık UYARI yazar.
- Elf seti (0.188.0): `{zirh,kask}_warie_<sınıf>_elf.glb`, 4 zırh + 4 kask (Tripo HD v3.1). `_elf` yoksa ortak model giyilir. İskelet kaynağı insanınkiyle aynı,
  eklemler `zirh_warie_<sınıf>_elf.json` (hepsi `voxel` 0.012). Doku zaten parlak gümüş: `warie_renk.py … 0 0.1`; kasklarda griye çevirme yok
  (yalnız sağlıkçı `… 1 1`, yoksa yanaklara mor benek düşer). Kask boyu savaşçı 0.33, çevik 0.3, sağlıkçı 0.31, taç 0.25 ve `kaydir` z 0.1.
- Uzun cübbe koşuda delinirse `iskelet_aktar.py`: `etek_uyluk` (kumaş uylukla daha çok gider), `etek_baldir` (arka kumaş baldırla kalkar).

## Kendi modeli olmayan kask, eldiven, çizme (0.187.0)
- `kask_altin`, `eldiven_mithril`, `cizme_valor`... gibi 51 eşyanın .glb'si yoktur; eskiden yalnız aynı setin zırhıyla görünürdü.
  `CharacterGear.OduncTak` parçayı setin tam zırhından (`zirh_<set>_<sınıf>_<ırk>`) keser ve ayrı parça olarak takar: her zırhla ve
  zırhsız görünür. Ödünç kask başın tamamıdır (yüz setin modelinden gelir), karakterin kendi başı çizilmez; kendi setinin
  zırhıyla da ayrı parçadır.
- Eldiven önkolun %40'ını, çizme baldırın %45'ini kaplar; cübbe eteği ya da bol yen varsa (`Gevsek`) yalnız el/ayak alınır.
  Parça, giyenin bileğine kaydırılır (`OduncOturt`).
- `MigferAltta`: miğferin alt yarısı ya da çenesi boyun kemiğine bağlı modeller. Miğfersiz giyilince yüzde parça kalıyorsa buraya ekle.
- Yeni set eklenince `zirh_<set>` her sınıf ve ırkta varsa parçalar kendiliğinden görünür. Kontrol ve görüntü:
  `--oto-test --odunc-parca [--parca=altin] [--zirh=mithril|yok] [--elf]` (görünmeyen parçayı "GÖRÜNMÜYOR" diye yazar).

## Kaskın baş dolgusu (0.189.0, `Scripts/Entities/CharacterGear.KaskDolgu.cs`)
- Kendi modeli olan kask: başın ortasından her yöne kaskın iç duvarına uzaklık ölçülür (`DolguKur`), karakterin başı bu sınırın içine
  çekilir (`BasDolgulu`). Yüz, ten rengi ve açık yerdeki saç aynı kalır. Yeni kask için ayar gerekmez; liste yok.
- Tam zırhtan alınan kask: o modellerde kasklı baş, kasksız baş kadar (tepe kemikten 0,16 m; karakterde 0,19-0,20) yapılmış, küçük ve
  omuzlara gömük kalıyordu. `OduncKaskOturt` 1,22 kat büyütüp tepesini saç tepesinin 1,5 cm üstüne getirir. İstisnalar: `OduncKaskAyar`.
- Yan ya da öne yatık gelen kask modeli: `KaskDon` (derece). Sınıf/ırka özel boy ve yer: `GearFit` ("model|sınıf|ırk").
- Bütün kasklar yakından: `--oto-test --kasklar [--sinif-ad=savasci] [--zirh=titan|mithril|yok] [--elf]`.

## Zırhın karakterde temiz durması (0.194.0)
- Kendi setinin ödünç kaskı/kukuletası (Gümüş, Altın Kakmalı, Mithril): baş zırhtan kesilmez, zırhla tek parça büyütülür (`KaskliZirh`); kumaş yırtılmaz.
- Kask takılı değilken bu zırhların yakası üçgen üçgen değil, boyundan geçen eğik bir düzlemle düz kesilir (`CharacterGear.YakaKes.cs`:
  `YakaZirh`, istisna `YakaAyar`; sarkık kenarlı şapka `SarkikSapka`).
- Dik yakayı delen saç/topuz ve gövdenin kendi yakası boyna toplanır (`EnseDar`, `EnseTopuz`, `YakaliGovde`).
- Göz deliği ve yüz yarığı olan kapalı kaskın içi düz ten yerine koyu gölge görünür: `GolgeliKask` ("model|sınıf", `CharacterGear.KaskDolgu.cs`).
- Elf Büyücü (Gümüş, Altın, Mithril; Gümüş olan Sağlıkçı tacının aynısı) ve elf Sağlıkçı (Gümüş, Altın, Mithril) taçları ayrı modeldir (`kask_<set>_<sınıf>_elf.glb`, `AyriTac`): karakter kendi
  yüzü ve saçıyla kalır, başa dolgu yapılmaz. Tripo HD v3.1, 5 × 25 kredi, `giyim_parca.py` `{"don":[0,0,90],"boy":0.22,"ucgen":5000}`; ham glb: tripo/kask-gece/.
- Kaskın yeri ve boyu: `GearFit`, "model|sınıf|ırk" ya da "model|sınıf". Altı kapalı şapka: `TabanliSapka`.
- Tam zırh modelinin kendi çenesi/saçı: `tools/meshy/bas_bagla.py` (ayarlar `bas_bagla/ayarlar.json`); iki katlı pelerin: `pelerin_yumusat.py`;
  cübbe altındaki bacak: `bacak_daralt.py`; koşarken parçalanan etek: `etek_yumusat.py` (0.196.0, 24 cübbeye uygulandı). Hepsi yalnız .glb'yi yerinde değiştirir; yeniden ayarlamadan önce dosyanın git'teki eski hâline dön.
- Deneme (sunucusuz, set başına 4 resim: dört yan, koşu, vuruş): `--oto-test --zirh-turu [--sinif-ad=cevik] [--set=valor,mithril | zirh+kask] [--elf] [--yalniz-zirh]`.
- `kask_valor_saglikci` ve `kask_dragonlord_savasci` 0.194.0'da yenilendi (Tripo HD v3.1, `{"don":[0,0,90],"boy":0.30}` ve 0.33; ham glb: proje dosyalarında tripo/kask-gece/).

## Etekler, altın set, karışık giyim (0.213.0)
- 20 cübbe `etek_yumusat.py --yay` + `astar_esle.py` ile yeniden bağlandı; insan Valor Savaşçı pelerini `astar_esle.py --kip=pelerin --kalin=0.06`.
- Altın set gümüşten ayrılsın diye `metal_boya.py`: Savaşçı insan ve elf (`--guc=0.8`), insan Çevik (`--guc=0.95 --parlak=38`, yalnız kol, omuz, bacak plakaları).
  Dokular bir kez boyandı, yeniden çalıştırmadan önce git'teki eski hâline dön. Çanta ikonları (`altin_*`) aynı renge çevrildi.
- Gümüş setin (kara_plaka, cevik_plaka, buyucu_deri) ayrı kask/eldiven/çizme modelleri kaldırıldı: başka zırhla giyilince parça artık setin
  kendi zırhından alınır (`OduncTak`). Elf Büyücü'nün taç modeli durur.
- Tepesi başın çok üstünde olan kask (sivri şapka, yüksek taç) gözlere iner: `OduncKaskAyar` ikinci sayı (tepe) büyütülür. Şapkayla gelen yaka: `SapkaYaka`.
  Kaskla gelen omuzluk kırıntısı: `KaskYaricap`. İnsan Büyücü'nün gümüş şapkasının kenarı tamamen başa bağlandı (arkası yırtılıyordu).
- `--zirh-turu --duruslar=binek` ata binmiş hâli, `--duruslar=klip@saniye,...` skill anını gösterir (klip adları: `Animasyonlar/`).
- `--zirh-turu --duruslar=pencere [--elf]` bütün setleri karakter penceresinin ışığında tek resimde gösterir. Penceredeki metal parlaklığı `KarakterVitrin.Yansima` (yalnız yansımada görünen stüdyo göğü, 0.215.0).
- Kesilen zırh ve gövde düğüme `MeshTak` ile takılır (`mi.Mesh =` ile değil): kesim adımları köşe ve yüzey sırasını korur, `Ciz` en sonda
  kullanılmayan köşeleri ve boş yüzeyleri atar. Yoksa gizli gövdenin 7-17 bin köşesi her karede işlenir (0.224.0). Gövdeden ölçü alınacaksa `AsilGovde`.
- `--kalabalik-olcum [--adet=32] [--karisik]` zırhlı kalabalığın köşe, yüzey ve çizim sayılarını yazar (çizim sayıları için xvfb).
- `--silah-turu [--sinif-ad=] [--silah=yay_valor] [--set=titan] [--elf] [--duruslar=0:25,kos@0.3:90,yay_atis@0.6:70]` silahları zırhlı karakterin
  elinde gösterir. Yeni yayın kabzası eksende değilse ya da ters duruyorsa `CharacterWeapon.YayKabza`.
- `tools/meshy/onluk_topla.py ESKİ.glb YENİ.glb --renk=mavi|kizil|buz [--konum=.. --alt=.. --genis=..]` bacakların arasında sarkan ön/arka kumaşı
  toplar: kumaş iki bacağa birden bağlıyken koşuda yelpaze gibi açılıyordu (0.229.0, 15 set). Rengi zırhtan ayrılmayan kumaşta `--konum` ile
  yer verilir: insan Valor Savaşçı `--renk=mavi --konum=0.1 --alt=.45 --genis=2`, elf Warie Sağlıkçı `--konum=0.12 --alt=.25 --genis=1`,
  insan Magma Sağlıkçı `--konum=0.13`. Her seferinde git'teki özgün dosyadan başla. Zırhın metali kumaşla aynı
  tondaysa doygunluk sınırı yükseltilir: insan Mithril Savaşçı `--renk=buz --doy=.45 --en=.12 --genis=1` (0.230.0).
- `tools/meshy/etek_ic_yap.py` elf Valor Sağlıkçı'nın etek içini baştan kurar (koyu astar ile bacak tek parçaydı).
- `--zirh-turu --uzak=7` uzak kademeleri (LOD) yakından çizdirir: karakter uzaktan yaklaşırken görünecek hâli denetlemek için.
