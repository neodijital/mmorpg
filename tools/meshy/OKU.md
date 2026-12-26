# Meshy.ai modellerini oyuna hazırlama

Meshy'den inen karakterler **iskeletsiz** ve A-pozunda gelir (yalnız mesh + 2048 px dokular). Bu klasördeki
betikler onları telefona uygun `.glb`'ye çevirir. Blender kurmak gerekmez: Blender'ın Python modülü (`pip install bpy`,
Python 3.13) yeterli.

## Karakter: Meshy iskeleti ve animasyonları (`meshy_api.sh` + `animasyon.py`)

Karakterler Meshy'nin kendi Rigging ve Animation API'siyle iskelet ve animasyon alır (Meshy aboneliği, kredi harcar:
rig 5, 9 animasyonluk paket 27 kredi). Adımlar:

1. Meshy'den indirilen `*_texture.fbx` + `*_texture.png` → GLB (1024 px doku):
   `python glb_hazirla.py -- <texture.fbx> <texture.png> karakter.glb`
2. API anahtarını yalnız ortam değişkenine koy (`export MESHY_API_KEY=...`, dosyaya yazma), sonra
   `./meshy_api.sh karakter.glb savasci indir/` → `rig.glb`, `walk.glb`, `run.glb` (rigging'in temel yürüme/koşusu) ve
   `anim.glb` (kütüphaneden bekleme, savaş duruşu, darbe alma, ölüm ve sınıfa göre 3 saldırı/büyü).
3. Birleştir, silahı sağ ele tak:
   `python animasyon.py -- indir/rig.glb indir/walk.glb indir/run.glb indir/anim.glb <Kaynak/Warrior.fbx> Warrior_Sword <Doku/Warrior_Sword_Texture.png> savasci savasci_insan.glb`
   Klipler oyunun beklediği adlara çevrilir (Idle, Walk, Run, Sword_Attack..., Spell1/2, RecieveHit, Death), yerinde
   oynayacak şekilde kalça kayması alınır. Betik `ADIM_HIZI walk=.. run=..` yazar: bu değerleri
   `Scripts/Entities/CharacterView.cs`'teki `MeshyStride` tablosuna gir (animasyon hızı gerçek yürüme hızına bu sayılarla
   eşlenir, ayak kaymaz).

Sınıfa göre animasyonları değiştirmek için `meshy_api.sh`'deki kimlikleri ve `animasyon.py`'deki `CLASS_NAMES`'i
birlikte güncelle. Kütüphanenin tamamı: `GET https://api.meshy.ai/openapi/v1/animations/library` (ücretsiz).

## Kredisiz: oyundaki iskeleti yeni modele aktarma (`karakter_kucult.py` + `iskelet_aktar.py`)

Meshy API'si kullanılmadan, oyundaki bir karakterin (Meshy iskeletli, animasyonlu `.glb`) iskeleti ve bütün klipleri yeni
bir modele oturtulur. Model A/T-pozunda olmak zorunda değil (kolları aşağıda, elinde kitap olan modeller de olur):
eklemlerin yeri elle verilir, uzuvlar eski modelin dinlenme pozuna çevrilir, kemik yönelimleri eskiyle birebir aynı yapılır;
böylece eski klipler (bekleme, yürüme, koşu, saldırı/büyü, darbe, ölüm) aynen oynar. Aralık 2026'da insan savaşçı, elf büyücü,
elf sağlıkçı, Kâhya ve Demirci böyle yapıldı.

1. Küçült (milyonlarca üçgen → 9.500, 1,85 m, ayak yerde, 1024 px doku):
   `python karakter_kucult.py -- <texture.fbx> <texture.png> yeni.glb 9500 1.85 0.0004`
2. Eklemleri yaz (`eklemler/*.json`, örnekler orada): önden bakışta (x sağ/sol, z yukarı; modelin solu +x) omuz,
   dirsek, bilek, parmak ucu, kalça, diz, ayak bileği; kalça/boyun/baş yüksekliği. Derinlik (y) modelden ölçülür.
   Modelin içindeki fazlalık (asa, kitap) `sil` kutularıyla ya da `sil_cizgi` (eğik çubuk) ile silinir, `koru` kutusu eli korur;
   gövde ortada değilse `kaydir`.
3. Aktar: `python iskelet_aktar.py -- <eski.glb> yeni.glb eklemler/x.json cikti.glb [hepsi|Idle] [silah 1|0]`
   Betik `ADIM_HIZI walk=.. run=..` yazar: `CharacterView.cs → MeshyStride`. NPC'ler için `Idle 0` (yalnız bekleme, silahsız).

Deri ağırlıkları: Meshy modelleri kopuk parçalardan oluşur, bone heat doğrudan çalışmaz; betik kapalı bir vekil (voxel remesh)
üzerinde bone heat hesaplar, en yakın yüzeyden modele aktarır; vekilde olmayan ince yerler (kol, pelerin) kemiğe uzaklıkla ağırlık alır.

### Şehir NPC'leri (`eklem_tahmin.py` + `../tripo/npc_bekleme.py`)

T-pozunda üretilen NPC'de eklemler elle yazılmaz: `python eklem_tahmin.py statik.glb eklemler/npc_x.json <boyun_z> [baş tepesi] [etek_z]`,
sonra `iskelet_aktar.py -- ../../client-godot/Karakterler/savasci_insan.glb statik.glb eklemler/npc_x.json x.glb Idle 0`. En son
`python ../tripo/npc_bekleme.py ../../client-godot/NPC x:tuccar[:ayna]` savaş duruşu yerine sakin bekleme (`Idle`) ve oyuncu
yaklaşınca oynayan selamı (`Selam`) yazar; kaynak klipler `mixamo/npc` içindedir.

## Tripo3D karakterleri (`tripo_karakter.py`)

Tripo'dan inen karakter FBX'i 50 bin üçgen, 1 birim boyda ve dokular yanındaki `.fbm` klasöründe gelir; modelin elinde
silah (balta, hançer) olabilir. `tripo_karakter.py` silahı ölçeklemeden önce siler (kutu/eğik çubuk, kaynak koordinatında),
küçültür, boyu ayarlar: `python tripo_karakter.py -- <tripo.fbx> <..._basecolor.png> statik.glb 9500 1.85 sil.json`.
Sonra `iskelet_aktar.py` ile iskelet aktarılır (kaynak olarak `head_end` kemiği olan özgün Meshy karakteri ver: ör. `savasci_elf.glb`).
Eklemlerde üçüncü sayı derinliktir (`[x, z, y]`): öne/arkaya bükük kollarda elle verilir. Model çömelik/geniş duruşluysa json'a
`"ayak_yere": true` yaz: ölçek bacak boyundan alınır, bacaklar düzelince model yere oturtulur (çevikte boy 1,75 ile verildi).
Örnekler: `eklemler/savasci_tripo.json`, `eklemler/cevik_tripo.json`.

## Eski yöntem: Quaternius iskeleti (`rig.py`)

Ne yapar:
1. Modeli ayak tabanı yerde, yüzü +Z'ye bakacak şekilde istenen boya (varsayılan 1,85 m) getirir.
2. Quaternius "RPG Characters" iskeletini (`client-godot/Karakterler/Kaynak/*.fbx`) modelin eklemlerine oturtur
   (omuz, dirsek, bilek, kalça, diz, bilek; mesh'ten otomatik bulunur).
3. Deri ağırlıklarını Blender'ın "bone heat" yöntemiyle verir, kolları kaynağın T-pozuna getirip dinlenme pozu yapar.
   Böylece kaynak modelin bütün animasyonları (Idle, Walk, Run, Sword/Dagger/Staff_Attack, Spell1/2, RecieveHit,
   Death) doğrudan çalışır.
4. Kaynak modelin silahını (kılıç, hançer, asa) sağ ele takar.
5. Yalnız renk dokusunu 1024 px JPEG olarak gömer (normal/metal/pürüz haritaları telefonda ısınmaya değmez).

```
python rig.py -- <meshy_texture.fbx> <meshy_texture.png> <Kaynak/Warrior.fbx> Warrior_Sword <Doku/Warrior_Sword_Texture.png> savasci_insan.glb 1.85
```

| Sınıf | Kaynak | Silah objesi | Silah dokusu |
|---|---|---|---|
| Savaşçı | Warrior.fbx | Warrior_Sword | Warrior_Sword_Texture.png |
| Çevik | Rogue.fbx | Rogue_Dagger | Rogue_Dagger_Texture.png |
| Büyücü | Wizard.fbx | Wizard_Staff | Wizard_Staff_Texture.png (elfte `_Elf`) |
| Sağlıkçı | Cleric.fbx | Cleric_Staff | Cleric_Staff_Texture.png |

Çıktıyı `client-godot/Karakterler/<sınıf>_<ırk>.glb` adıyla koy; oyun hazır modelin yerine onu kullanır.
Meshy'de karaktere **"A-pose / T-pose"** seçerek üret; kolları gövdeye yapışık modellerde iskelet oturmaz.

## Geçit ve dekor (`portal.py`)

Meshy'nin yapı/dekor modelleri milyonlarca üçgenle gelir (portal: 2,07 milyon). Betik üçgeni istenen sayıya indirir,
boyu ayarlar, dokuyu 1024 px yapar:

```
python portal.py -- <portal_texture.fbx> <portal_texture.png> gecit.glb 14000 5.0 Gecit
```

Telefon için ölçü: karakter ≤ 10 bin üçgen, tek dekor ≤ 15 bin, doku 1024 px.

## Yayla (arazi süsü)

`portal.py` ile aynı: `python portal.py -- <plateau_texture.fbx> <plateau_texture.png> yayla.glb 8000 1.0 Yayla`
(boy 1 m çıkar; oyun her yaylaya göre ölçekler). Kanyon sürümü için doku önce kızıla boyandı (çimen tonları turuncu-kızıl
toprağa, genel renk kızıla kaydırıldı), sonra aynı komutla `yayla_kanyon.glb`.

## Kızıl Kanyon kayaları (`kizil_kaya.py`)

Kızıl Kanyon'un kayaları üç Meshy modelinden gelir: kumtaşı kanyon ucu (sütun, 5 milyon üçgen), bakır cevheri kümesi
(15 bin) ve kumtaşı kayrak köprüsü (2 milyon). Betik üçgeni azaltır, isteğe göre keser/ölçekler/döndürür (türevler),
dokuyu 1024 px yapıp kanyon zeminiyle aynı tona çeker ve `Doga/Bitki/` biçiminde OBJ yazar (`Kit_` adı → dokulu 3B malzeme):

```
python kizil_kaya.py -- <kanyon_ucu.fbx> <png> cikti Kit_KizilKule 3000 doku=Kit_KizilSutun renk=0.9,0.68,0.55
python kizil_kaya.py -- <kanyon_ucu.fbx> <png> cikti Kit_KizilKuleAlcak 2000 ust=0.42 doku=Kit_KizilSutun   # kemer
python kizil_kaya.py -- <kanyon_ucu.fbx> <png> cikti Kit_KizilSivri 2400 olcek=0.55,0.55,1.25 doku=Kit_KizilSutun
python kizil_kaya.py -- <cevher.fbx> <png> cikti Kit_KizilKaya 1500 doku=Kit_KizilCevher renk=1.08,0.72
python kizil_kaya.py -- <cevher.fbx> <png> cikti Kit_KizilKayaYassi 1200 olcek=1.25,1.1,0.5 doku=Kit_KizilCevher
python kizil_kaya.py -- <kayrak.fbx> <png> cikti Kit_KizilKayrak 1500 doku=Kit_KizilKayrak renk=1.08,0.8
python kizil_kaya.py -- <kayrak.fbx> <png> cikti Kit_KizilDikili 1500 dik doku=Kit_KizilKayrak
```

Aynı dokuyu paylaşan türevlerde doku bir kez (ilk komutta) yazılır; `renk=` ilk komutta verilir. Betik dokuyu yüksek kaliteyle
kaydeder, depoya koymadan önce `quality=85` JPEG'e küçült (PIL). `.jpg.import`'ta `compress/mode=2` ve `mipmaps/generate=true`.
Nereye konduklarını `Scripts/World/RockFormations.cs` seçer (yalnız 4. harita); küçük kayalar ayrıca `Nature.cs`'teki kanyon
temasının `Decors` listesinde. Kontrol: `godot --path client-godot -- --oto-test --cikti=/tmp/ekran --kaya` (sunucu açıkken).

Aynı betik Tripo/Meshy `.glb` de alır: doku yerine `-` verilirse renk dokusu modelin kendi malzemesinden okunur
(`python kizil_kaya.py -- "wooden well.glb" - cikti Kit_Kuyu 4000`). Yavuz'un Tripo süsleri (kadim ağaç, ağaç kemer, totem,
kuyu, çit, fıçı, bank, kaya) böyle yapıldı; çiftlik avlularını `Scripts/Game/Homesteads.cs` dizer.

## Silah sayfası (`silah_kit.py`)

Birkaç silahın tek mesh'te yan yana durduğu Tripo "fantasy weapon" gibi sayfalar kutuyla ayrılır (önden bakış: x sağ, z yukarı;
parçalar `kitsplit.py ... list` ile görülür), yan yana eğik duran ikiz silahlar `egik=k,c,sol|sag` ile:

```
python silah_kit.py -- <sayfa.fbx> <basecolor.png> cikti "kilic_runlu:0.17,0.6,0.5,1.1:4000" "hancer_yesil:-0.6,-0.17,-0.1,0.5:3000:egik=0.45,-0.47,sol"
python silah_hazirla.py cikti/kilic_runlu.glb kilic_runlu.glb -1 profil
```

### Silah başına kendi dokusu (`silah_pisir.py`, 0.154.0)

`silah_kit.py` sayfanın ortak dokusunu 512 px'e küçültür, 5-6 silahlık sayfada silah bulanık kalır. `silah_pisir.py` milyon üçgenli
Tripo sayfasını (HD v3.1, 25 kredi, `pbr` açık) bağlı parçalarına ayırır ve her silaha yeni UV ile kendi renk, kabartma, pürüzlülük
ve temas gölgesi haritasını pişirir (silah başına ~1 dk, ekran kartı gerekmez; aynı anda en çok 3 iş).

```
npx @gltf-transform/cli copy inen.glb c.glb && npx @gltf-transform/cli dequantize c.glb sayfa.glb   # meshopt çöz
python tools/meshy/silah_pisir.py -- sayfa.glb liste                                  # parçalar, soldan sağa
python tools/meshy/silah_pisir.py -- sayfa.glb cikti "kilic_reis:-.41,-.39,-1,1" ...  # ortası kutuda olan parçalar
python tools/meshy/silah_pisir.py -- sayfa.glb cikti --kes=.2,.025 ...                # birbirine değen iki silahı en dar yerinden ayır
python tools/meshy/silah_ekle.py cikti/kilic_reis.glb kilic_reis reis_kilici --dik --haritalar=cikti/kilic_reis --kaynak="..."
```

Sonra `--import`; çıkan `.jpg.import` dosyalarında `compress/mode=2`, `mipmaps/generate=true`, `_normal`'de ayrıca
`compress/normal_map=1` ve `process/size_limit=256`; yeniden `--import`. İstemde "exactly N separate", "blade tip up", "wide empty
gaps" yaz; yine de kimi silah ters ya da eksik gelir, bozukları tek bir telafi sayfasında topla.

Topuz başı tek yüzlü geldiyse (arkası düz) `silah_ekle.py`'den önce `python tools/meshy/silah_aynala.py -- cikti/topuz_gul.glb`:
ön yüzü arkaya aynalar (0.156.0; Verdant, Roselight, Skyhammer, Crimson Saint böyle yapıldı).

## Ağaç ve çimen (`cards.py`)

Meshy'nin bitki modelleri çok ağır (ağaç 1,5-3 milyon üçgen) ve yaprakları birbirinden kopuk olduğu için üçgen
azaltma 60-80 binin altına inemiyor. Bunun yerine model üç açıdan fotoğraflanır (Cycles, saydam arka plan) ve oyunda
kameraya dönen tek bir dörtgen (2 üçgen) bu fotoğrafla kaplanır:

```
python cards.py -- <agac_texture.fbx> <cikti_klasoru> Meshy_Koru agac 1024
python cards.py -- <cimen_texture.fbx> <cikti_klasoru> Meshy_Cimen_Yesil cimen 1024
```

Çıktı: `<ad>.png` (2x2 atlas, 1024 px), `<ad>.mtl`, `<ad>_a.obj`, `<ad>_b.obj`, `<ad>_c.obj`. Hepsini
`client-godot/Doga/Bitki/`'ye koy; `.png.import` dosyasında `compress/mode=2` ve
`mipmaps/preserve_alpha_test_coverage=true` olsun (telefonda sıkıştırılmış doku, uzakta seyrelmeyen yaprak).
Sonra `Scripts/World/Nature.cs`'te bölgenin `Decors` listesine `"<ad>_a", "<ad>_b", "<ad>_c"` olarak ekle.
Dokulu her doğa modeli kendiliğinden kart malzemesi alır (alfa kesme, Y ekseninde kameraya dönme).

## Şehir dekoru

Fener (`client-godot/Doga/Sehir/fener.glb`): `python portal.py -- <fener.fbx> <fener.png> fener.glb 3000 3.2 Fener`.
Oyunda `Scripts/World/CityDecor.cs` yollar boyunca ve meydanın çevresine dizer (tek MultiMesh).

## Kit sayfaları (`kitsplit.py`)

Bazı Meshy modelleri tek mesh'te yan yana dizilmiş birçok nesneden oluşan bir "sayfa"dır (ör. Enchanted Forest Mosaic:
mantarlar, çiçekler, kütükler; Whispering Wetland Grove: üç ağaç ve küçük bitkiler). Betik önce parçaları listeler,
sonra seçilenleri ayrı OBJ'lere ayırır, üçgen sayısını indirir ve hepsine ortak bir doku atlası (2048 px JPEG) verir:

```
python kitsplit.py -- <kit_texture.fbx> list
python kitsplit.py -- <kit_texture.fbx> export <cikti> Kit_Orman <kit_texture.png> 2048 "5:Kit_MantarKirmizi:1200,13:Kit_KutukBos:2000"
```

Birbirine değen iki nesne tek parça görünürse adaların merkezine göre bölünür: `1<0.26:Kit_BatakAgac:4000,1>0.26:Kit_KuruAgac:3000`.
Her OBJ'nin en büyük boyu 1'dir; `Nature.cs`'teki ölçek doğrudan metre olur. Adı `Kit_` ile başlayan modeller oyunda
dokulu gerçek 3B malzeme alır (kart değil). `.jpg.import` dosyasında `compress/mode=2` olsun.

## Ada haritası (`ada_hazirla.py` + `ada_kur.py`)

Aurelia'nın haritası Meshy'de yapılmış bir uçan ada ("Skyfall Peaks", 7,5 milyon üçgen, 8192 px doku). Oyunda zemin
formülden değil bu modelden gelir; sunucu ve istemci aynı yükseklik haritasını (`.ada`) okur.

1. Küçült (≈2 dk): `python ada_hazirla.py -- <texture.fbx> ada.blend 1100 1.0 240000`
   (en geniş kenar 1100 m, 240 bin üçgen).
2. Kur (≈30 sn): `python ada_kur.py -- ada.blend <texture.png> cikti/ aurelia 0.6 48 -128 560 640 97 30`
   - `0.6`: yükseklik çarpanı (dağ ~130 m; yamaçlar yürünebilsin diye basık),
   - `48 -128`: şehrin modeldeki yeri (adanın ortası 0,0; +y kuzey), `560 640`: oyundaki yeri (genel.yaml → sehir),
   - `97 30`: şehrin dümdüz yarıçapı ve kenar geçişi (kalenin köşelerini kapsar).
   Çıktı: `aurelia.glb` (128 m'lik 68 parça, 4096 px doku), `aurelia.ada` (2 m'lik yükseklik + şehirden ulaşılamayan
   yerler), `aurelia_harita.jpg` (mini harita).
3. `aurelia.ada`'yı hem `server/data/arazi/`'ye hem `client-godot/Harita/`'ya koy (aynı dosya olmalı: sunucu CRC'sini
   gönderir, istemci tutmazsa "uygulamayı güncelle" der). `.glb` ve `_harita.jpg` → `client-godot/Harita/`.
   Godot'da dokunun `.import` dosyasında `compress/mode=2` olsun (telefonda sıkıştırılmış doku).
4. Şehir taşınırsa genel.yaml'daki NPC'ler, pazar.alan, haritalar.yaml'daki giriş/geçitler ve bolgeler.yaml'daki
   canavar bölgeleri de taşınmalı; `gameserver -check-data` yürünemeyen yere düşeni söyler.

## Şehir yapıları (`metinden_model.py` + `glb_doku_kucult.py`)

Evler, dükkân, han, çeşme ve heykel Meshy'nin metinden model API'siyle yapıldı (istemler `sehir_yapilari.json`,
gerçekçi stil, 6-9 bin üçgen; 7 model 210 kredi). `export MESHY_API_KEY=...` sonra
`python metinden_model.py sehir_yapilari.json durum.json`, ardından her model için
`python glb_doku_kucult.py /tmp/meshy/out/ev_a.glb client-godot/Doga/Sehir/Yapi/ev_a.glb 1024`.
Godot dokuyu `<ad>_0.jpg` olarak çıkarır; `.import`'ta `compress/mode=2` olsun. Yerleri sunucu ve istemcide aynı formül:
`server/internal/gamedata/arazi.go → CityBuildings` ve `client-godot/Scripts/World/CityBuildings.cs`.

## Canavarlar ve ganimet sandığı (`canavar.py`)

Meshy'nin hayvan/canavar modelleri iskeletsiz gelir (Meshy'nin rig API'si yalnız insan biçimli karakterleri destekler).
Bu yüzden canavarlar animasyonsuz, tek parça modeldir; yürüme (sallanma), saldırı (öne atılma), darbe (geri sarsılma) ve
ölüm (yana devrilme) hareketlerini `Scripts/Entities/SelectionRing.cs → MonsterView._Process` kodla verir.

```
python canavar.py -- <texture.fbx> <texture.png> boz_kurt.glb 8000 1.3 0 boz_kurt /tmp/onizleme/boz_kurt.png
```

Çıktıyı `client-godot/Canavarlar/<canavar kodu>.glb` olarak koy (kod: `server/data/canavarlar.yaml`). Bir modeli başka
canavarlarda renk ve boy farkıyla kullanmak (ör. Kara Ayı = Boz Ayı modeli, koyu) ve modelin boyunu ayarlamak için
`MonsterView.Models` tablosuna satır ekle. Godot dokuyu `<ad>_<ad>.jpg` olarak çıkarır; `.import`'ta `compress/mode=2` olsun.
Kontrol: `godot --path client-godot -- --oto-test --cikti=/tmp/ekran --canavarlar` (sunucusuz vitrin).
Ganimet sandığı aynı yolla `Canavarlar/sandik.glb` (0,7 m, 4 bin üçgen); nadir eşyalı sandık altına boyanır.

## Silahlar (`metinden_model.py` + `silah_hazirla.py`)

Özel silah modelleri (`client-godot/Silahlar/`) Meshy'nin metinden 3B servisiyle üretildi (model başına ~30 kredi):

```
export MESHY_API_KEY=...            # dosyaya yazma
python metinden_model.py silahlar.json durum.json        # {"ozel_kilic": ["a single ornate fantasy longsword ...", 4000]}
python glb_doku_kucult.py /tmp/meshy/out/ozel_kilic.glb kucuk.glb 512
python silah_hazirla.py kucuk.glb ozel_kilic.glb 1 profil  # profilde balçak/kristal y=1 tarafında değilse -1 ile tekrar
```

Modeli `client-godot/Silahlar/`'a koy, `esyalar.yaml`'da eşyaya `model: ozel_kilic` yaz. Elde tutulan yer
`Scripts/Entities/CharacterWeapon.cs` → `WeaponFit` (boyun oranı); yerleşim karakterin kendi silahından ölçülür.
Boy türünden gelir (`KindLength`, karakter boyuna oran: kılıç 0,50, hançer 0,22, asa 0,80, topuz 0,42); çevik hançeri iki elde taşır.
İstemde "isolated weapon only, no stand, no base" yaz ve kristalleri mavi iste: oyun mavi kısımları eşyanın rengine boyar.

**Kendi renkli silahlar (Meshy sitesinden FBX, Aralık 2026):** Meshy'den indirilen doku paketi (`*_texture.fbx` + `*_texture.png`)
Blender'la çevrilir, sonra aynı şekilde yönlendirilir:

```
blender -b -P silah_fbx.py -- X_texture.fbx X_texture.png ham.glb 4000
python silah_hazirla.py ham.glb kilic_kizil.glb 1 profil   # kılıç/hançer: balçak alt yarıda; asa/topuz: baş y=1'de olmalı
```

Betik dokuya `0` adını verir (Godot onu `<model>_0.jpg` diye çıkarır). Bu modeller boyanmaz (adı `ozel_` ile
başlamayanlar, `CharacterWeapon.cs → WeaponTinted`): kızıl, buz, pembe, mor renkleri modelin kendisinden gelir. Ele oturuşu
`WeaponFit`'e ekle, görmek için `--oto-test --yeni-silahlar`, ikonları `--oto-test --silah-ikon --sadece=kilic_kizil,...`.

## Skill animasyonları: Mixamo klipleri (`mixamo_paket.py` + `mixamo_klip.py`, 0.82.0)

Mixamo'dan inen klipler (`mixamorig:` kemikli FBX, "Without Skin"; With Skin da olur) depo kökündeki `mixamo/<sinif>/<klip>.fbx`
dosyalarıdır (Godot projesinin dışında, APK'ya girmez). Klip adı = dosya adı = `yetenekler.yaml` → `anim:`. İki parçalı
klipte ikinci parça `<klip>.2.fbx` (ör. `yay_atis` = ok çekme + bırakma).

```
pip install bpy numpy
python tools/meshy/mixamo_paket.py /tmp/paket      # Yavuz'un Animasyon.rar'ı (unrar ile açılmış) → mixamo/ (ad eşlemesi betikte)
python tools/meshy/mixamo_klip.py                  # → client-godot/Animasyonlar/<sinif>_<irk>.glb + vurus.json
python tools/meshy/mixamo_klip.py savasci          # yalnız bir sınıf
```

- Çıktı karakter başına (8 dosya): kemik adları aynı ama her Meshy karakterinin dinlenme pozu, boyu ve birimi (m/cm) farklı.
  Yalnız iskelet + klipler, mesh yok (~0,2-0,3 MB).
- Eşleme karakter .glb'sinin hiyerarşisinden: Hips → Spine02 → Spine01 → Spine zinciri sırayla mixamorig Spine, Spine1,
  Spine2; neck → Neck; kol/bacak adıyla. Parmaklar ve uç kemikler atılır.
- Dinlenme pozu farkı (Mixamo T, Meshy A): kemik başına dinlenme yönleri arasındaki dönüşle düzeltilir; kalça yerinde kalır,
  yüksekliği kalça boyu oranıyla ölçeklenir.
- `vurus.json`: klip süresi ve vuruş anı (ellerin en hızlı savuruşunun durduğu an). Oyun klibi olay geldiğinde vuruştan biraz
  önceden başlatır ve kalanı ortak beklemeye sığacak kadar (en çok 2,5 kat) hızlandırır (`CharacterView.PlaySkill`).
- `mixamo/ortak/`: dört sınıfa da giren klipler. `mixamo_klip.py`'deki `AYNA` listesindeki klip sağı solu çevrilmiş olarak da
  yazılır (`<klip>_ayna`), `DURAN` listesindekine `vurus.json`'da `kalan` (kare başına duracağı yere kalan yol, m) eklenir.
- With Skin FBX'i `mixamo_paket.py` tek üçgene indirip yazar: mesh tamamen silinirse FBX'e bind pozu yazılmıyor ve Blender
  ilk kareyi dinlenme pozu sanıyor (klip bozulur).
- Yeni klip: FBX'i `mixamo/<sinif>/<ad>.fbx` olarak koy, `mixamo_klip.py <sinif>`, skill'e `anim: <ad>` yaz, sunucuyu yeniden
  başlat. Kontrol: `godot --path client-godot -- --oto-test --skill-animasyon [--sinif=savasci]` (vuruş anında önden, yandan,
  üst gövde ve ayaklar).

## Yeni silahı tek komutla eklemek (`silah_ekle.py`, 0.81.0)

Tripo/Meshy'den inen silahı (`.glb` ya da `.fbx`) yukarıdaki adımların hepsinden geçirir: çevirme (≤ 4000 üçgen, 512 px doku),
yönlendirme (uzun eksen +Y, sap y=0, uç y=1), `Silahlar/<model_adi>.glb`, `WeaponFit`'e türüne göre varsayılan satır,
`esyalar.yaml`'da eşyaların `model:` alanı (`# gecici` yorumu kalkar), `esya-ikonlari/esleme.yaml`'dan sembol satırı,
`Silahlar/KAYNAKLAR.md`'ye satır, en sonda Godot ile ikon (`--silah-ikon --sadece=<model_adi>`).

```
pip install bpy numpy pyyaml          # Python 3.13; Blender kurmak gerekmez
python tools/meshy/silah_ekle.py indirilen.glb kilic_ejder gumus_kilic,yildiz_kilic
python tools/meshy/silah_ekle.py X_texture.fbx asa_yildiz runlu_asa --doku=X_texture.png
python tools/meshy/silah_ekle.py sayfa.glb hancer_zehir runlu_hancer --sayfa=-0.6,-0.17,-0.1,0.5        # sayfadan bir silah
python tools/meshy/silah_ekle.py sayfa.glb hancer_ikiz yildiz_hancer --sayfa=-0.6,0.6,-0.1,0.5:egik=0.45,-0.47,sol
```

- Bir model tek türe verilir (kılıç, hançer, asa, Zekâ topuzu, Güç topuzu/gürz, yay); eşya listesi farklı türdense durur.
- Yön kendisi seçilir: kılıç/hançerde en geniş yer (balçak) alt yarıda, asa/topuz/gürzde baş üst yarıda. Simgede ya da elde
  ters görünürse `--yon=1` / `--yon=-1` ile tekrar çalıştır.
- `--sayfa` kutusu `silah_kit.py` biçimindedir (parçaları `kitsplit.py ... list` gösterir); sayfadaki her silah için ayrı çalıştır.
- Godot `GODOT` ortam değişkeninden ya da PATH'ten bulunur (Linux'ta ekran yoksa `xvfb-run`). Yoksa ikon komutunu yazar, `--ikonsuz` atlar.
- Sonra: `--oto-test --yeni-silahlar` ile elde bak, tutma yeri yanlışsa `WeaponFit` satırını düzelt;
  `python tools/silah-durum/rapor.py` ile durum. Sunucu `esyalar.yaml`'ı açılışta okur: yeniden başlat.

## Binekler (`binek.py`)

Meshy'nin hayvan modelleri iskeletsiz gelir ve rig API'si yalnız insan biçimli karakterleri iskeletler. Binekler için iskeleti
bu betik kurar: bacakları mesh'ten bulur (yere değen dört küme), gövde/boyun/baş/kuyruk ve her bacağa iki kemik koyar,
ağırlıkları "bone heat" ile verir, Idle (soluma), Walk (dört vuruşlu yürüyüş) ve Run (dörtnala) döngülerini yazar.

```
python binek.py -- <texture.fbx> <texture.png> at.glb 9000 2.2 0 at /tmp/onizleme/at.png
python binek.py -- <ayi_texture.fbx> <ayi_texture.png> ayi.glb 8000 1.9 0 ayi /tmp/onizleme/ayi.png
```

Çıktıyı `client-godot/Binekler/<model>.glb` olarak koy (`binekler.yaml → model`). Betiğin yazdığı `EYER x y z` ve
`ADIM_HIZI walk=.. run=..` değerlerini `Scripts/Entities/MountView.cs → Specs` tablosuna gir (binicinin oturduğu yer,
animasyon hızının gerçek hıza eşlenmesi). Önizleme dosyaları dörtnala ve yürüyüşten dörder kare gösterir.
Kontrol: `godot --path client-godot -- --oto-test --cikti=/tmp/ekran --binekler` (sunucusuz vitrin).
## Kale ve ana harita (`kale_kur.py` + `vadi.json`)

0.33.0'dan beri Aurelia'nın haritası Meshy'de yapılmış bir vadi ("main camp": ortada çayır, kuzeyde şelaleli göl, batıda
nehir, köşelerde dağ ve ormanlar), şehir de Meshy'nin "Azure Citadel" kalesi. Kalenin büyük şatosu silinip yerine anıt
("Floating Celestial Temple") konur; surlarda üç kapı açılır, arsalara eski Meshy evleri, dükkân ve han, anıtın merdiveninin
iki yanına heykeller gelir. Her şeyin yeri `vadi.json`'da, **kale planı** koordinatında: kalenin ortası 0,0; x doğu, y mini
haritada yukarı. Oyunda `x_oyun = 542 + x`, `z_oyun = 452 - y`.

1. Üç modeli küçült (her biri ≈1-3 dk; kale 5 milyon üçgen, belleği tek başına doldurur, sırayla çalıştır):
   ```
   python ada_hazirla.py -- <main_camp_texture.fbx> camp.blend 1024 0.7 260000
   python ada_hazirla.py -- <azure_citadel_texture.fbx> kale_m.blend 210 1.0 220000
   python ada_hazirla.py -- <celestial_temple_texture.fbx> anit_m.blend 60 1.0 80000
   ```
2. `vadi.json`'daki `blend` / `doku` yollarını kendi dosyalarına göre düzelt, sonra kur (≈1 dk):
   `python kale_kur.py -- vadi.json cikti/`
   - `kale.donus`: kale -30° döndürülür (arsaların ızgarası eksenlere otursun, Agora'nın sıraları arsalara paralel).
   - `kale.sil`: şatonun yeri; o noktadan başlayan, yerden 1,5 m yüksek bitişik bölge silinir.
   - `kale.kapilar`: `aci` (plan, derece; 0 doğu, 90 yukarı) ve `genislik`. Açıklığın iki yanına `kule_kaynak`taki kule
     kopyalanır; kulenin sura bitişik (yüzü olmayan) yanı, kulenin dış yüzünden bir şeritle kapatılır.
   - `kale.duzle`: bu dikdörtgendeki arsa kenarları (alçak taş çerçeveler) yere yatırılır: Agora'nın tezgâhları düz yerde dursun.
   - `anit`: merkez, dönüş (merdiven şehre baksın) ve ölçek; bahçe seviyesi yere oturur.
   - `yapilar`: `client-godot/Doga/Sehir/Yapi/*.glb` (ev_a/b/c, dukkan, han, cesme, heykel), `w`×`d` kutusuna ya da `boy`'a göre.
   - `fenerler`: [x, y, yön] → `vadi_fener.json` (istemci tek MultiMesh ile diker).
   - `dogus`: yürüyerek ulaşılabilirlik buradan başlar (genel.yaml → sehir.x/z ile aynı yer olmalı).
   Çıktı: `vadi.glb` (zemin, 128 m parçalar), `vadi_kale.glb` (kale 64 m parçalar + anıt + yapılar), `vadi.ada`,
   `vadi_harita.jpg`, `vadi_fener.json`, `vadi_plan.png` (kalenin içi: yeşil yürünür, kırmızı kapalı).
3. `vadi.ada` → `server/data/arazi/` ve `client-godot/Harita/` (aynı dosya); `.glb`, `_harita.jpg`, `_fener.json` →
   `client-godot/Harita/`. Godot'nun çıkardığı `vadi_*.jpg` dokularının `.import`'unda `compress/mode=2`, `mipmaps/generate=true`.
4. Surlar, binalar, ağaçlar yükseklik haritasında dik olduğu için kendiliğinden yürünemez; ayrıca kutu gerekmez
   (genel.yaml → sehir.sur.yari: 0). NPC, Agora, geçit ve canavar bölgesi taşınırsa `gameserver -check-data` yürünemeyen
   yere düşeni söyler.

İstemcide: `Scripts/World/Island.cs` → `BuildCitadel` (`<ad>_kale.glb` varsa kodla kurulan kare kale, evler ve fener dizisi
kurulmaz). Kalenin malzemesi `Kale/meshy_detay.gdshader`: renk Meshy dokusundan, yakında gerçek taş döşeme/çimen/taş duvar
ayrıntısı.


## PvP haritası (`ada_hazirla.py` + `harita_kur.py` + `savas.json`)

0.42.0'dan beri Savaş Ovası (PvP haritası) Meshy'de yapılmış bir ada ("Emerald Crag Isle": çayırlar, kaya yığınları,
ortada göl). `harita_kur.py`, `ada_kur.py` gibi çalışır ama şehir yoktur: birden çok küçük düz alan (kamplar, geçitler)
ve ayarlar bir JSON dosyasında.

1. Küçült (≈1 dk): `python ada_hazirla.py -- <Emerald_Crag_Isle_texture.fbx> /tmp/is/pvp_ham.blend 1024 1.0 260000`
2. `savas.json`'daki `blend` / `doku` yollarını düzelt, kur (≈1 dk): `python harita_kur.py -- savas.json cikti/`
   - `dikey: 0.7`: yükseklik çarpanı (kaya yığınları yürünemez kalır, çayırların yamaçları yürünür).
   - `model_merkez` → `oyun_merkez`: modelin ortası haritanın ortasına (512, 512) gelir.
   - `duzler`: kampların ve geçitlerin yeri, küçük daireler (yarıçap 4-8 m). Yalnız üst yüzey düzlenir (uçan adanın alt
     yüzü yukarı çekilmez). İlk dairenin yüksekliği 0; ulaşılabilirlik oradan başlar.
   - `ulasilmali`: ilk kamptan yürünerek ulaşılamazsa betik durur (öbür kamp, geçitler, giriş, kamp surlarının
     dört kapısının dışı).
   - 0.44.0'dan beri kamplar 28 m yarıçapla düzlenir: üstlerine `haritalar.yaml → kamp_suru` (yarı 22 m) surları oturur.
   Çıktı: `savas.glb` (128 m'lik 59 parça), `savas.ada`, `savas_harita.jpg`.
3. `savas.ada` → `server/data/arazi/` ve `client-godot/Harita/` (aynı dosya); `.glb` ve `_harita.jpg` → `client-godot/Harita/`.
   Godot'nun çıkardığı `savas_*_texture.jpg`'nin `.import`'unda `compress/mode=2`, `mipmaps/generate=true`.
4. `client-godot/Harita/savas_zemin.json` → `{"kar": 0}`: bu adanın açık gri kayaları `ada.gdshader`'da kar sanılmasın
   (kaya dokusuyla çizilir). Başka bir hazır haritada da `<ad>_zemin.json` aynı şekilde çalışır.
5. Kamplar, geçitler ve giriş `haritalar.yaml → savas_ovasi`'da; `gameserver -check-data` yürünemeyen yere düşeni söyler.
   Oyunda görmek için: `--oto-test --pvp` (karakter `genel.yaml → pvp.min_seviye`'de olmalı; denemede o sayıyı geçici düşür).


## Yürünebilirlik ve köprüler (`vadi_yurunur.py`)

`kale_kur.py`'nin yazdığı `vadi.ada` modele yalnız yukarıdan bakar (her noktada en üstteki yüzey). 0.38.0'dan beri
`vadi.ada` bunun yerine `vadi_yurunur.py` ile, kale_kur.py'nin çıktısından (Blender gerekmez) yeniden üretilir:

```
pip install numpy scipy trimesh embreex pillow
python vadi_yurunur.py vadi.json ../../client-godot/Harita cikti/
```

- **Katmanlı zemin:** her 2 m'de modelin bütün katmanlarına bakılır; üstünde en az `yurunur.bas_boslugu` (1,8 m) boşluk
  olan en alçak yukarı bakan yüzey zemin olur. Ağaç taçlarının ve kaya çıkıntılarının altı yürünür (eskiden taç/çıkıntı
  "zemin" sayıldığı için kapalıydı); gövde, kaya, duvar dik kaldığı için yine yürünmez.
- **İnce engeller:** düz bir yerde tek başına yükselen küçük şey (fener direği, küçük heykel; ayak izi 4 m²'den küçük)
  çevresindeki 4×4 m'yi değil, yalnız durduğu 2×2 m'lik kareleri kapatır.
- **Su:** mini haritadaki su rengi (`vadi_harita.jpg`; `yurunur.su_en_kucuk` m²'den küçük mavi lekeler su sayılmaz) yürünemez.
- **Köprüler (`kopruler`):** `a` ve `b` iki kıyıdaki uç (oyun koordinatı, ikisi de karada), `genislik`, `kemer` (ortadaki
  yükselme, m). Köprünün üstü yürünür, iki yanındaki 2,5 m kapalı (sudan aşağı inilmez). Araç, her köprünün iki ucunun
  doğuş noktasından yürünerek ulaşılabildiğini denetler. İstemci köprüyü `vadi_kopru.json`'dan kendisi kurar
  (`Scripts/World/Bridges.cs`: taş döşemeli tabliye, korkuluk, ayaklar).
- Çıktı: `vadi.ada` → `server/data/arazi/` ve `client-godot/Harita/` (aynı dosya), `vadi_kopru.json` → `client-godot/Harita/`,
  `vadi_yurunur.png` (mini harita üstünde kırmızı kapalı, mavi su, sarı köprü).
- `kale_kur.py` yeniden çalıştırılırsa ardından bunu da çalıştır (yoksa eski usul `vadi.ada` kalır, köprüler yürünmez).

Sunucu ayrıca, iki konum arasındaki düz çizgi bir duvarın köşesini kesiyorsa küçük bir ızgara araması yapar
(`terrain.Grid.Reachable`): istemci köşede kayarak dönerken geri çekilmez. İstemci duvara çarpınca eksenlerde ve 25°/50°/75°
sapan yönlerde kayar (`LocalPlayer.Blocked`).
## Kalenin ortasındaki meydan (`kale_meydan.py` + `meydan_harita.py`)

Aralık 2026'da kalenin ortasındaki Meshy yapıları (mavi çatılı üç iç şato, arena, aradaki bahçeler ve ağaçlar) kaldırıldı;
yerinde ~6.000 m²'lik düz taş meydan var, pazar (Agora) onun ortasında. Surlar, anıt ve kenardaki yapılar aynı.
`kale_kur.py`'nin kaynak dosyaları (Meshy blend'leri) gerekmez: araç var olan `vadi_kale.glb`'yi düzenler.

```
pip install bpy numpy scipy matplotlib pillow trimesh embreex
git show <eski sürüm>:client-godot/Harita/vadi_kale.glb > eski_kale.glb       # meydan açılmamış kale
python kale_meydan.py -- vadi.json eski_kale.glb yeni/vadi_kale.glb [maske.png]
python meydan_harita.py -- vadi.json <vadi.glb + yeni/vadi_kale.glb + eski vadi_harita.jpg olan klasör> yeni/vadi_kale.glb.maske.npy
python vadi_yurunur.py vadi.json <aynı klasör> cikti/
```

- Alan `vadi.json → meydan.cokgen` (kale planı koordinatı). İçinde ortası kalan her yüksek yapı (1 m'den yüksek bitişik
  bölge) taşan kısmıyla birlikte silinir; ortası dışarıda kalan yapı (sur, anıt, kenardaki şato, çeşmeli meydan) korunur.
- Silinen yere tek parça "Meydan" zemini (y = 0,04) gelir; istemci onu `Doga/sehir.gdshader` ile arnavut kaldırımı çizer
  (`Island.cs → BuildCitadel`). Kesik kenarda kalan bahçe/kaldırım meydandan 0,3-0,9 m yüksek: kenarından meydana dik bir
  taş "etek" iner (havada kâğıt gibi durmasın).
- `meydan_harita.py` mini haritanın (`vadi_harita.jpg`) yalnız meydan kısmını yeniden çizer; `vadi_yurunur.py` `vadi.ada`'yı
  yeniden üretir (meydan dışında hiçbir hücre değişmez). Çıktıları `client-godot/Harita/` ve `server/data/arazi/` altına koy.
- Pazar meydanı `genel.yaml → pazar.alan` çokgenin içinde kalmalı; Tellal ve dirilme noktası da orada (`sehir`).
- Görmek için: `godot --path client-godot -- --oto-test --meydan --sunucu=127.0.0.1`.

## Kalenin ağaçlarına arka yüz (`kale_yaprak.py`)

Meshy kalesinin ağaç ve çalıları ince, yer yer delik kabuk (bir kısmı meydan açılırken yarıdan kesildi). Kale tek yüz
çizildiği için (`Kale/meshy_detay.gdshader`, cull_back) delikten bakınca ağacın içi boş, arkası görünür oluyordu. Araç
yaprak renkli (zeytin yeşili) ve yerden 0,8 m'den yüksek üçgenlerin ters yüzlü kopyasını aynı parçaya ekler (~25 bin
üçgen, kalenin %14'ü); bütün kaleyi iki yüzlü çizmekten ucuz. Yalnız numpy ve pillow ister (Blender gerekmez).

```
python3 kale_yaprak.py eski/vadi_kale.glb client-godot/Harita/vadi_kale.glb
```

- `kale_kur.py` ya da `kale_meydan.py` yeniden çalıştırılırsa bu da en sona çalıştırılır; işlenmiş dosyayı ikinci kez
  işlemez (glb `extras.kale_yaprak`).
- Gölgelendirici aynı yaprak rengi ölçüsüyle ağaçlara taş duvar yerine yaprak (çimen) ayrıntısı biner.

## Kalenin ağaçlarını değiştirme (`kale_agac.py`, `agac_uret.py`)

0.149.0'da kalenin kendi ağaçları, çalıları ve servileri modelden silindi. `kale_agac.py` onları siler, açılan delikleri
yamar, dipteki tümsekleri zemine indirir ve yerlerine konacakların listesini (`[x, y, z, tür, ölçek, yön]`) yazar.
`kale_yaprak.py`'den sonra, `kale_kenar.py`'den önce çalıştırılır; girdisi ağaçları silinmemiş kaledir:

```
python3 kale_agac.py eski/vadi_kale.glb client-godot/Harita/vadi_kale.glb client-godot/Harita/vadi_agac.json
```

`agac_uret.py` yeni modelleri ve yaprak dokusunu üretir (numpy, pillow, scipy). Dokular Poly Haven "Island Tree 01"
(CC0) `leaves_diff`, `leaves_alpha`, `branches_diff`, 1k:

```
python3 agac_uret.py yaprak_renk.png yaprak_alfa.png kabuk.png client-godot/Doga/Agac
```

## Şehir zemininin kenarları (`kale_kenar.py`)

Meydanın ızgarayla kesilmiş kenarının eteğini siler, kenarı yumuşak bir çizgiye çeker ve o çizgiye taş bordür dizer;
adanın çimeni üstünde havada kalan bahçe kenarlarına yere inen yamaç ekler. `kale_agac.py`'den sonra,
`kale_arka.py`'den önce çalıştırılır (numpy, scipy, contourpy). `.ada` dosyasına dokunmaz:

```
python3 kale_kenar.py eski/vadi_kale.glb client-godot/Harita/vadi_kale.glb client-godot/Harita/vadi_bordur.glb
```

## Kalenin görünen arka yüzleri (`kale_arka.py`)

Yürünen yerlerden her yöne ışın atar, arkasından görülen üçgenlerin ters yüzlü kopyasını ekler (kırık kulelerin içinden
gökyüzü görünmesin). `kale_kenar.py`'den sonra, `kale_kaya.py`'den önce çalıştırılır (numpy, embreex):

```
python3 kale_arka.py eski/vadi_kale.glb client-godot/Harita/vadi.ada client-godot/Harita/vadi_kale.glb
```

## Kalenin kayaları (`kale_kaya.py`)

Kaleyle kayalar tek örgü. Araç çevresi eğimli yüzlerden oluşan, yere değen köşeleri kaya sayıp köşe rengine yazar (R: 1 duvar,
0 kaya); gölgelendirici oraya taş duvar yerine kaya dokusu döşer. En sona çalıştırılır (numpy, scipy):

```
python3 kale_kaya.py eski/vadi_kale.glb client-godot/Harita/vadi_kale.glb
```

## Kamp, maden ve harabe eşyaları (`kume_model.py`)

Kredi harcamaz: eşyayı koddan kurar, Poly Haven (CC0) dokularıyla tek 1024 dokuya pişirir, `Doga/Bitki` biçiminde yazar
(`pip install bpy numpy`, Python 3.13). Gereken dosyalar betiğin başında. Yeni eşya: `Kit_<Ad>(k)` işlevi yaz, `ESYA` listesine ekle.

```
python kume_model.py <poly haven klasörü> client-godot/Doga/Bitki Kit_OdunYigini
```

`Kit_Demirhane` şehrin demirhanesidir (2048 doku, `Kur.blok` ile duvar ve direk).

## Geçidin arka yüzü (`gecit_cift_yuz.py`)

Kredi harcamaz: Meshy portalını ortadan keser, ön yarısını arkaya da koyar. Girdi ve komut betiğin başında.

## Klan Kale Savaşı'nın kalesi (`kale_savas.py`)

Kredi harcamaz: Poly Haven ve ambientCG taramalarından (CC0) surları, kuleleri, avluyu ve tahtı kurar; `savas_kalesi.glb`,
`savas_kapisi.glb` ve sunucunun yürünmez kutularını (`server/data/savas_kalesi.json`) yazar. Gereken dosyalar betiğin
başında. Duvarların yeri değişirse `etkinlikler.yaml` → `kale` ölçülerini de değiştir.

```
python -I kale_savas.py <poly haven klasörü> client-godot/Harita server/data/savas_kalesi.json [önizleme.jpg]
```

## Eğrelti (`egrelti_uret.py`)

Kredi harcamaz: Poly Haven `fern_02` modelinden (CC0) `Kit_Egrelti_a/b` ve ortak dokuyu yazar. Gereken dosyalar betiğin başında.

```
python egrelti_uret.py <fern_02 klasörü> client-godot/Doga/Bitki
```

## Kır çiçekleri (`cicek_uret.py`)

Kredi harcamaz: Poly Haven `periwinkle_plant` modelinden (CC0) `Kit_CicekMor` ve `Kit_CicekBeyaz`'ı yazar; iki renk aynı
modelin iki dokusudur. Her yaprak ve çiçek 4 üçgenlik eğri bir karta iner, çiçekler göz hizasından seçilsin diye dışa döner.

```
python cicek_uret.py <periwinkle_plant klasörü> client-godot/Doga/Bitki
```

Yeni `.png.import` elle ayarlanır: `compress/mode=2`, mipmap açık, `preserve_alpha_test_coverage=true`, eşik 0,45.

## Şehrin çiçekleri (`cicekli_uret.py`, `sehir_sus.py`)

`cicekli_uret.py` kredi ve indirme istemez: çiçekli ağaçların dokusunu çizer ve saksıların çiçek öbeğini yazar (ağaç modeli yeşil
ağaçlarınkiyle aynı). `sehir_sus.py` Tripo'dan gelen saksıyı oyuna hazırlar (boy, yön, doku, üçgen; `sakin`: pembeleri yeşile çevirir, renkleri soldurur).

```
python cicekli_uret.py client-godot/Doga/Agac
python sehir_sus.py acik.glb client-godot/Doga/Sehir/cicek_saksi.glb 1.5 0 1024 1000 sakin
```

Yerler `client-godot/Harita/vadi_sus.json`'da. Yeni dokuların `.import`'u: `compress/mode=2`, `_normal` için `normal_map=1`.

## Dev at heykelleri (`dev_at.py`)

Tripo'dan dokusuz gelen 1 milyon üçgenlik atı 26 bin üçgene indirir, taş rengini ve yüksek modelin kabartmasını pişirir, kaidesini
kurar; aynadaki eşi dokusuz ayrı dosyadır (malzemeyi `SehirSusleri.cs` ilk modelden verir). Yaklaşık 1,5 dakika.

```
npx gltf-transform copy ham.glb acik.glb
python3 -I dev_at.py acik.glb ../../client-godot/Doga/Zemin/aerial_rocks_02.jpg ../../client-godot/Doga/Sehir
```

Kaidenin ölçüsü ya da yeri değişirse `server/data/haritalar.yaml → engeller` de değişmeli.

## Orman tabanı süsleri (`orman_uret.py`)

Kredi harcamaz: mantarlar, kütük, kesik gövde, yosunlu taş (ortak atlas `Kit_Orman.jpg`, 2048) ve devrik ağaç
(`Kit_Devrik.jpg`, 1024). Yüksek üçgenli kaynaktan renk, temas gölgesi ve kabartma pişirilir (Cycles, 2 dakika kadar).
Gereken Poly Haven ve ambientCG dosyaları betiğin başında.

```
python orman_uret.py <kaynak klasörü> client-godot/Doga/Bitki
```

Oyunun güneşi güçlü: gerçek mantar renkleri soluk pembe görünüyordu, `KOYU` ile yarıya indirildi.

## Anıtın uzak kopyası (`anit_sade.py`)

Agora'daki anıt (`Anit`, 80 bin üçgen) 55 m'den uzakta 34 bin üçgenlik kopyasıyla çizilir (`Island.AnitUzak`). Kale ya da anıt
değişince yeniden çalıştırılır; `kale_golge.py` ile sıraları fark etmez (bpy, Python 3.13):

```
python3 anit_sade.py client-godot/Harita/vadi_kale.glb client-godot/Harita/vadi_anit_uzak.glb
```

Denenip bırakılanlar: özgünün yerine sade model (45 binde bile basamaklar yokuşa dönüyor), 20 bin üçgenlik kopya (heykeller
uzaktan da koni gibi). Yüzey yönleri özgünden aktarılır; aktarılmazsa basamak çizgileri ve yosun kaybolur. İçe aktarmada
çıkan `vadi_anit_uzak_renk.jpg` glb ile birlikte gönderilir.

## Kalenin gölge modeli (`kale_golge.py`)

Kalenin güneş gölgesini düşüren, oyunda görünmeyen sade kopya: 295 bin → 79 bin üçgen. Kale her değiştiğinde **en son**,
`kale_kaya.py`'den sonra çalıştırılır; atlanırsa eski kalenin gölgesi kalır (bpy, Python 3.13):

```
python3 kale_golge.py client-godot/Harita/vadi_kale.glb client-godot/Harita/vadi_kale_golge.glb
```

Parça adları kaledekiyle aynı kalır, oyun eşi ada göre bulur (`Island.GolgeModelleri`). Korunanlar: 64 m'lik parçaların açık
kenarları (yoksa aradan ışık sızar) ve surların üst 2 metresi (yoksa mazgal dişleri gölgede kaybolur). Alçak zemin yüzleri 30 cm
aşağı iner (yoksa yamaçta çizgi çizgi gölge olur). `.import` dosyasında `generate_lods=false`.

## İki ayaklı binek kuşu (`binek_kus.py`)

`binek.py`'nin iki ayaklı sürümü: iki bacağı (uyluk, inik, ayak), gövde, boyun, baş, kuyruk ve iki kanadı iskeletler;
Idle (baş çevirme, kanat kıpırdatma), Walk (kuş gibi boyun öne arkaya) ve Run (iki ayaklı koşu) yazar.

```
python binek_kus.py -- <texture.fbx> <texture.png> kartal.glb 9000 2.4 0 KosucuKartal [onizleme.png]
```

Çıktıdaki `EYER` ve `ADIM_HIZI` değerlerini `Scripts/Entities/MountView.cs`'teki `Specs` tablosuna gir.

## Karakter yüzleri (`yuz_yap.py`, `zirh_sac_boya.py`)

Sekiz oyuncu karakterinin (2 ırk × 4 sınıf) yüzü MakeHuman'ın CC0 baş modelinden kurulur, kredi harcamaz. Yüz hatları, ten,
göz, kaş, sakal, yara, çil ve saç rengi `yuz/ayarlar.json`'dadır. Saç, giysi, iskelet ve animasyonlar eski modelden kalır.

1. Kaynak: `makehuman-data` 1.1.1 Ubuntu paketi (`3dobjs/base.npz`, `skins`, `eyes`, `eyebrows`) ve PyPI `makehuman` 1.3.2
   içindeki `data/targets.npz`. Görsel varlıklar CC0 (paketin kendi açıklaması ve dosya damgaları).
2. `git show eb7b649:client-godot/Karakterler/<ad>.glb > ozgun/<ad>.glb` (0.271.0). Araç kendi çıktısının üstüne çalışmaz.
3. `python yuz_yap.py <MakeHuman data> <targets.npz> ozgun/<ad>.glb client-godot/Karakterler/<ad>.glb`, sonra `--headless --import`.
4. `--oto-test --yuzler [--zirh=titan]` önden, çaprazdan, yandan, arkadan ve oyun uzaklığından çeker; `--kasklar [--elf]` kasklar.

- Yüz, dokunun altına eklenen yarım boy şeritte (1024x1536; Savaşçı 2048x2560). Ek yüzey ve çizim çağrısı yok. Kabartma
  dokularının `size_limit`'i bu yüzden 768 (Savaşçı 640): gövdenin payı eskisi gibi 512 kalır.
- Elf Büyücü ve Sağlıkçı zırhlarının ensesinde gümüş saç vardı. Saç rengi değişirse `zirh_sac_boya.py`'yi özgün zırhlarla
  (git, 0.271.0) yeniden çalıştır: titan_buyucu `--on=0.15 --yan=0.2`, dragonlord_buyucu `--on=0.18 --sari=0.25`,
  altin_saglikci `--alt=1.5 --yan=0.12 --on=0.02`, titan_saglikci `--alt=1.4 --yan=0.15`, dragonlord_saglikci ayarsız.
- Bazı kasklar setin tam zırh modelinden kesilir (`OduncTak`); onlarda görünen yüz hâlâ setin modelininkidir.

## Ayrıntılı doku (kabartma + metal, 0.133.0)

Normal haritası olan karakter/zırh oyunda `Stil/toon_ayrinti.gdshader` ile çizilir (Stil.Cevir kendisi seçer). Yol:

1. Kaynağın normal/metal/pürüzlülük dokusu varsa (Tripo zip'indeki `.fbm`): doğrudan 3. adım.
2. Yalnız renk dokusu varsa: `doku_turet.py <renk> <klasor> --model=<oyun.glb>` (zırh: `--ton=0.66`; kumaş/deri: `--metal=0`).
   Kaynak yüksek üçgenliyse önce `normal_pisir.py -- <kaynak.fbx> <statik.glb> n.png`, sonra `--normal=n.png --kabartma=0.5`.
3. `doku_ayrinti.py <oyun.glb> <doku_klasoru> [--ad=<ASCII ad>]`: haritaları .glb'ye koyar; üçgen, UV, iskelet değişmez.
4. `--import` sonrası çıkan .jpg.import dosyalarında `compress/mode=2`, `_normal` olanda ayrıca `compress/normal_map=1`; yeniden `--import`.

Doku klasöründe `*basecolor*`, `*normal*`, `*metallic*`, `*roughness*` adları aranır. Deneme: `--oto-test --giyim-vitrin=...`.

### Tam zırhı karaktere uydurma (0.194.0)

```
python bas_bagla.py <zirh.glb> <cikti.glb> [--onizleme=x.jpg]     # modelin kendi çenesi, boynu, saçı başa bağlanır (başla birlikte gizlenir)
python pelerin_yumusat.py <zirh.glb> <cikti.glb> [--astar=0.06]   # iki katlı pelerinin astarı dış yüzden çıkmaz
python bacak_daralt.py <zirh.glb> <cikti.glb>                       # koşarken diz cübbeyi delmez
python etek_yumusat.py <zirh.glb> <cikti.glb> [--tur=40] [--yay=0.08] [--baldir=0.5]   # koşarken cübbenin etek ucu parçalanmaz
python astar_esle.py <zirh.glb> <cikti.glb> [--kip=etek|pelerin] [--kalin=] [--bosluk=]   # astar dış kumaşla birlikte hareket eder
python astar_boya.py <zirh.glb> <cikti.glb> --merkez=x,y,z [--doku=renk.jpg]   # kumaşın önüne çıkan koyu astarı kumaş rengine boyar
python metal_boya.py <zirh.glb> <cikti.glb> --orm=orm.jpg --doku=renk.jpg [--guc=0.8] [--kemik=...]   # metale kademe rengi (altın)
python delik_yama.py <zirh.glb> <cikti.glb> --merkez=x,y,z --yon=x,y,z --doku=renk.jpg   # kumaştaki yuvarlak deliği kapatır
```

### Yüksek detaylı kopyadan kabartma (`zirh_yont.py`, `kabartma_toplu.py`, 0.137.0)

Betik kaynak modeli Blender'da ~4 milyon üçgene böler (400 binden büyük kaynak bölünmez), plaka kenarlarını, oymaları,
perçinleri ve kumaş/deri dokusunu gerçek yüzey olarak yontar, sonra normal, temas gölgesi (AO), metal ve pürüzlülüğü
oyun modelinin UV'sine aktarır. Yüksek kopya oyuna girmez, üçgen sayısı değişmez, kredi harcamaz. 0.137.0'da sekiz
sınıf gövdesine, bütün giyim parçalarına ve silahlara (`yay_yer_tutucu` hariç) uygulandı.

```
pip install bpy numpy scipy pillow
python zirh_yont.py -- <kaynak.fbx|-> <oyun.glb> <basecolor|-> cikti/ [--boyut=1024 --notr=1 --oyma=1.6 --onizleme=y.png]
python doku_ayrinti.py client-godot/Giyim/<model>.glb cikti/ [--guncelle]      # --guncelle: renk ve metal kalır
python kabartma_toplu.py esle.json gecici/ [--sadece=model1,model2] [--is=2]    # hepsi; haritası olan model atlanır
```

- 0.138.0: aynı yöntem yaratık, binek, NPC, geçit, fener, yayla ve düello arenasına da uygulandı (`--olcekle`: her boydaki
  model insan boyundaymış gibi yontulur; `--taban=0.35`: parça parça UV'li eski modellerde yama sınırı görünmesin).
  Kaya, harabe gibi `Doga/Bitki/Kit_*` parçaları: `python kit_kabartma.py gecici/`. Yapraklı ağaçlar, UV'si üst üste binen
  `Kit_Fici`, KayKit/Quaternius/Kenney modelleri ile ada ve kale (döşenen taş kabartmaları zaten var) yapılmadı.
- Görmek için (sunucusuz): `--oto-test --model-vitrin=Canavarlar/boz_kurt,Gecit/gecit,Kit_Kaya`.
- `esle.json`: oyun modeli → Tripo kaynağı (`{"zirh_x.glb": ["kaynak.fbx", "renk.jpg"]}`). Eşi olmayan modelde (`-`)
  kaynak, oyun modelinin kendisidir. Kaynağın UV'si oyun modelininkiyle aynı olmalı.
- `--notr`: 1 plaka metali, 0 kumaş/deri. Bellek için milyon üçgenli elf gövdelerini `--is=1` ile çalıştır (15 GB).
- ORM: R = AO, G = pürüzlülük, B = metal. `toon_ayrinti.gdshader` (giyim, gövde) ve `silah.gdshader` Orta/Yüksek'te okur.
- `.import`: VRAM sıkıştırmalı + mipmap; normal haritasında `process/size_limit` zırh ve gövdede 512, silahta 256. Kask, eldiven ve çizmenin renk dokusu ile
  dekorun (`Doga/`) normal haritası da 512.
  1024/512 ile yakın çekimde fark görülmedi, APK'da ~60 MB ham doku kazandırdı. Yeni modelde aynısını elle ver.

### Ağaçların dibi ve çam gövdesi (`agac_dip.py`, `cam_govde.py`, 0.222.0)

`python agac_dip.py client-godot/Doga/Bitki`: Meshy ağaç kartlarının düz kesik tabanını siler. `python cam_govde.py <eski Kart_Cam.png> <yeni>`:
çam kartının gövdesini kalınlaştırır ve kabuk boyar. Kartlar yeniden çizilirse ikisi de yeniden çalıştırılır.

### Kurt kürkü (`kurt_kurk.py`, 0.209.0)

`python kurt_kurk.py <eski.glb> client-godot/Canavarlar/boz_kurt.glb client-godot/Canavarlar/boz_kurt_boz_kurt.jpg`: dokuyu modeldeki yere göre
yeniden boyar. Girdi, boyanmamış eski dosyadır (git geçmişinde 0.208.0); boyanmışın üstüne ikinci kez çalıştırma.

### Ağaç kartı (`kart_ciz.py`, 0.194.0)

`python kart_ciz.py <ağaç.blend> client-godot/Doga/Bitki/Kart_Cam.png nesne:açı:yükseklik ×4`: 3B ağacın dört görünüşünü yan yana
dizen saydam atlas. Örgüsü (`Kart_Cam.obj`) ağacın siluetine göre daralan 8 üçgendir: boş piksel az boyansın.

### Ağaç kartını kırpma (`kart_kirp.py`, 0.263.0)

`python kart_kirp.py`: Meshy_Koru ve Meshy_Hus kartlarının dörtgenini ağacın dış çizgisine kırpar (10 üçgen; Koru'da alanın %49'u, Huş'ta
%78'i kalır). Doku değişirse yeniden çalıştır; _a, _b ve _c aynı çizgiyi kullanır, oyunda tek çizimdirler.

### Yere oturtma (`yere_oturt.py`, 0.230.0)

Tek bir kökün ucu en alçak nokta olunca ağacın kalan kökleri havada duruyordu. `python yere_oturt.py <model.obj> <pay>` bütün köşeleri pay kadar
(modelin kendi biriminde) aşağı indirir. Uygulanan paylar (ikinci kez uygulama): Kit_Sogut 0,041; Kit_KuruAgac 0,032; Kit_BatakAgac 0,014;
Kit_BatakKuru 0,005; Kit_YanikAgac 0,009; Kit_TasYosun 0,045; Kit_Kutuk 0,030; Kit_KizilKayrak 0,015; Kit_CicekMor ve Kit_CicekBeyaz 0,040;
Meshy_Koru_a/b/c 0,020; Meshy_Hus_a/b/c 0,014; Kart_Cam 0,008.

### Yontulan araziler (`arazi_yontu.py`, `arazi_tarif.py`, `yontu_kit.py`, 0.280.0)

Kızıl Kanyon ve Kül Dağları'nın yükseklikleri, yürünmez yerleri, nehri/lavı ve elle konan yapıları tek tariften çıkar.
Tarif `arazi_tarif.py`'dedir: `yollar` (x, z, kot), `meydanlar`, `basamaklar` (teraslar), `sivilar`, `yapilar`.

1. Tarifi değiştir, `python3 tools/meshy/arazi_yontu.py kanyon --onizle <klasör>` (ya da `kul`) çalıştır. Üstten görünüşü jpg olarak
   verir; yaratık yeri yürünmez yere, lava ya da yapının içine düşerse "sorunlu" der. Sorunlu sayısı 0 olmalı.
2. Çıktılar: `server/data/arazi/<ad>.ada` ve bire bir aynısı `client-godot/Harita/<ad>.ada` (biçim ADA2, betiğin başında), `client-godot/Harita/<ad>_yontu.json`
   (sıvı örgüsü ve yapıların yeri). İkisini birlikte commit et: sunucu ile istemcinin arazisi aynı olmalı.
3. Yaratık yerleri `server/data/bolgeler.yaml`'dan okunur; yer değişirse betiği yeniden çalıştır.
4. Yükleme resmi ve giriş kamerası için `tools/yukleme-resimleri/noktalar.json`, `Harita/giris_rotalari.json`; sonra `--giris-verisi-yaz`.

Zemin rengi: yol uzaklığı ve "ton" köşe rengindedir (kanyonda nehir otu, külde kara kül ve lavın ısıttığı toprak). `yontu_kit.py`
kazık çit, dev kaburga, sancak ve bazalt sütunu hesapla üretir. Aynı `grup` ve aynı model oyunda tek çizimdir: yeni parçayı yakınındaki gruba ekle.
Üst sınır Agora: bir noktada Düşük 434 bin üçgen / 108 çizim, Orta 519 / 133, Yüksek 618 / 146.
