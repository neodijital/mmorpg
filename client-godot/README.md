# Godot istemcisi — kurulum ve kullanım

Bu klasör (`client-godot`) **Godot 4.8 (.NET / C#)** projesidir. Godot ücretsiz ve açık kaynaktır:
**hesap, lisans veya giriş istemez.** Arayüz, dünya ve ayarlar kodla kurulduğu için editörde sahne hazırlamak gerekmez.

> Eski `client-unity` klasörü şimdilik duruyor ama artık kullanılmıyor.

> Kod düzeni ve temizlik planı: [`docs/istemci-toparlama.md`](../docs/istemci-toparlama.md) (mimari denetim ve aşamalı yol haritası; toparlama işine başlamadan önce okuyun).

---

## 1. Kurulum (bir kez, ofis bilgisayarında)

### 1.1 .NET 10 SDK
Godot 4.8'in C# sürümü .NET 10 ister.
1. https://dotnet.microsoft.com/download/dotnet/10.0 → **SDK** sütunu → **Windows x64 Installer** → indir, kur.
2. Yeni bir PowerShell aç: `dotnet --version` → `10.0...` yazmalı.

### 1.2 Godot'yu zip'ten kurma
1. https://godotengine.org/download/windows/ → **Godot Engine - .NET** (adında `mono` geçen) → `Godot_v4.8-stable_mono_win64.zip` indir.
   *(Düz "Godot Engine" sürümünü değil, **.NET** sürümünü indir; yoksa C# kodu çalışmaz.)*
2. Zip'i `C:\Godot` klasörüne çıkar. İçinde `Godot_v4.8-stable_mono_win64.exe` ve `GodotSharp` klasörü olmalı (ikisi aynı yerde kalsın).
3. `.exe`'ye sağ tık → **Gönder → Masaüstü (kısayol oluştur)**. Kurulum bu kadar.

### 1.3 Projeyi açma
1. Depoyu güncelle:
   ```powershell
   cd C:\oyun
   git pull
   ```
2. Godot'yu aç → Proje Yöneticisi → **İçe Aktar (Import)** → `C:\oyun\client-godot\project.godot` dosyasını seç → **İçe Aktar ve Düzenle**.
3. İlk açılış bir iki dakika sürer (C# kodu derlenir, gerekli kütüphane — Google.Protobuf — internetten otomatik iner).
4. Sağ üstteki **▶ (F5)** ile oyunu başlat.

---

## 2. Bilgisayarda deneme

1. Giriş ekranı gelir. Sağ alttaki **Sunucu: ...** butonu sunucu adresini gösterir (varsayılan VPS: `185.210.93.176`).
   Sunucu aynı bilgisayardaysa `127.0.0.1` yaz. Adres cihazda saklanır.
2. **Hesabın yok mu? Kayıt ol** → hesap açılır ve otomatik giriş yapılır.
3. İlk girişte karakter oluşturma: sınıf, ulus, ad → **Oluştur**. Karakter kartına dokun → **Oyuna Gir**.
4. Oyunda:
   - **Yürü:** sol alttaki joystick (fareyle sürükle) veya **WASD / ok tuşları**.
   - **Kamerayı döndür:** boş yerde sürükle. **Yakınlaş:** fare tekerleği (telefonda iki parmak).
   - **Sohbet:** sol üstte. Kanal butonuyla **Yakın → Genel → Pazar** (varsa Parti, Klan). Bir mesajdaki isme dokununca özel mesaj penceresi açılır.
     Kısayollar: `/g mesaj` genel, `/y mesaj` yakın, `/w isim mesaj` özel mesaj, `/r mesaj` sana son yazana cevap.
     Yakın sohbet, konuşanın başının üstünde balon olarak da görünür.
   - **İsim etiketleri:** sen yeşil, kendi ulusun beyaz, düşman ulus kırmızı.
   - **Harita** (sağ üstteki küçük harita, kısayol **H**): çevrendeki canavar bölgeleri renkli daire (yeşil = seviyene uygun,
     turuncu/kırmızı = zor, gri = kolay), geçitler mor, şehir altın, görünen canavarlar kırmızı nokta. Dokununca büyük harita
     açılır: haritanın tamamı, diğer haritaların sekmeleri ve canavar listesi (birine dokununca yeri haritada yanıp söner).
     Bosslar haritada yok; onlar duyuruyla çıkar.
   - **Menü** (sağ üstteki ikonlu butonlar: Çanta, Karakter, Menü): Menü tam ekran açılır; solda karakter kartı
     (portre, seviye, EXP), Karakter Değiştir ve Pazar, sağda ikon ızgarası (Çanta, Karakter, Demirci, Çıkış Yap...).
     "YAKINDA" yazanlar henüz yok. Esc (telefonda Geri tuşu) veya **M** da menüyü açar.
   - **Dövüş:** bir canavara dokun → seçilir, karakter yürüyüp otomatik vurur. Sağ alttaki büyük küre **SALDIR** hedef yoksa
     en yakın canavarı seçer. Saldırırken küre kırmızı olur ve **DURDUR** yazar: basınca saldırı ve canavarın peşinden gitme
     durur (hedef seçili kalır, tekrar basınca devam eder). Üstünde 4'lü bir sıra ve solunda 2 sütun × 3 sıra, L biçiminde 10 yuva (1-8, Q, E) var; varsayılan olarak sınıfın skill'leri
     ve can/mana iksiri: seviyesi yetmeyen kilitli ("Sv 5"), mana yetmeyenin kenarı kırmızı, bekleme süresi ortada sayı olarak görünür.
   - **Yuvaları düzenle:** yuvaların yanındaki **Düzenle** butonu (ya da Menü → Yetenekler). Açılan kutudan skill'i ya da iksiri
     sürükleyip istediğin yuvaya bırak; yuvadakini başka yuvaya sürüklersen yer değiştirirler, dışarı sürüklersen yuva boşalır.
     Diziliş her karakter için telefonda saklanır. **Varsayılan Diziliş** eski haline döndürür.
     Ekranın en altındaki ince şerit XP. Üst ortada seçili hedefin canı görünür.
     Bilgisayarda: **Boşluk** saldır/durdur, **1-8, Q, E** yuvalar (yuvanın yerine göre), **Tab** hedefi bırak.
   - **Sandık:** canavarı kesince yere senin sandığın düşer (2 dakika durur). Dokun → içindekileri gör → **Al / Hepsini Al**.
   - **Çanta** (sağ üst, kısayol **I**): eşyaya dokun → Kullan / Tak; takılı eşyaya dokun → Çıkar.
     Tüccarın yanındayken **Tüccara Sat**, pazarcının yanındayken **Pazara Koy** de çıkar.
   - **Karakter** (kısayol **C**): HP/MP, saldırı, zırh ve statlar. Seviye atlayınca gelen puanları **+** ile dağıt.
   - **Tüccar / Hazinedar / Demirci:** şehir merkezindeki NPC'lere dokun, yanlarına yürüyüp pencereyi açarsın.
   - **Pazar:** Menü → Pazar her yerden açılır. İlanı olan oyuncuların tezgâhları şehrin güneyindeki pazar meydanında durur
     (oyuncu çıksa da); bir tezgâha dokununca o satıcının malları ve "Satıcıya Fısılda" açılır. Sohbette Pazar kanalı var (`/p mesaj`).
     Pazarda: **Ara** (başkalarının ilanları, satın al), **İlanlarım** (iptal), **Sat** (eşya seç, adet ve toplam fiyat yaz).
   - **Ölünce:** ekranda **Şehirde Diril** butonu çıkar.
5. VPS'te `bot.exe` çalışırken çevrende isim etiketli karakterler dolaşır ve "merhaba!" der.

Bağlantı koparsa ekranda "yeniden bağlanılıyor" çıkar; 30 saniye içinde kendiliğinden kaldığın yerden devam eder.

---

## 3. Telefonda deneme (Android)

> Godot'da C# ile Android çıktısı Godot'nun kendi deyişiyle "deneysel" ama bu proje gibi işler için kullanılabiliyor.
> Bir sorun çıkarsa hata mesajını bana gönder.

### 3.1 Dışa aktarma şablonları
Godot → **Editör → Dışa Aktarma Şablonlarını Yönet → İndir ve Yükle**. (Bir kez; birkaç yüz MB.)

### 3.2 Java (JDK 17) ve Android SDK
Godot 4.8 editörü Android ve Java SDK'larını kendisi indirip ayarlayabiliyor: **Proje → Dışa Aktar → Android** ön ayarını seçince
eksikleri gösterir; indirme teklif ederse onu kullan. Teklif etmezse elle:

1. **JDK 17:** https://adoptium.net → Temurin **17 LTS**, Windows x64 **.msi** → kurarken "Set JAVA_HOME" seçeneğini işaretle.
2. **Android SDK:** https://developer.android.com/studio → Android Studio'yu kur, aç → **More Actions → SDK Manager**:
   - *SDK Platforms:* **Android 16 (API 36)**
   - *SDK Tools:* sağ altta "Show Package Details" işaretle → **Android SDK Build-Tools 36.1.0**,
     **Android SDK Platform-Tools**, **Android SDK Command-line Tools (latest)**
   - (Godot 4.8 tam olarak bunları arıyor; uyarısı başka bir sürüm isterse onu da işaretle.)
3. Godot → **Editör → Editör Ayarları → Dışa Aktar → Android**:
   - **Java SDK Path:** `C:\Program Files\Eclipse Adoptium\jdk-17...`
   - **Android SDK Path:** `C:\Users\<kullanıcı-adın>\AppData\Local\Android\Sdk`

### 3.3 Telefona yükleme
1. Telefonda: Ayarlar → Telefon hakkında → **Yapım numarasına 7 kez dokun** → Geliştirici seçenekleri → **USB hata ayıklama** aç. USB ile bağla, telefondaki izni onayla.
2. Godot'nun sağ üstünde Android simgesi belirir → tıkla: derler, telefona yükler ve başlatır.
3. APK dosyası istersen: **Proje → Dışa Aktar → Android → Projeyi Dışa Aktar** → `build/elvoras.apk`.

Hazır Android ön ayarı (`export_presets.cfg`): paket adı `com.neodijital.mmorpg`, ARM64, internet izni açık, yatay ekran.
VPS'te 7000 ve 7100 portları açık olmalı (ana README 2.7).

---

## 4. Karakter modelleri ve animasyonları

**0.18.0'dan beri oyunda Meshy.ai ile üretilmiş 8 karakter var** (`Karakterler/<sınıf>_<ırk>.glb`, gerçek oranlı, 1,85 m).
Meshy modelleri iskeletsiz gelir; iskelet, animasyonlar ve silahlar aşağıdaki Quaternius modellerinden aktarıldı
(`tools/meshy/OKU.md`, kaynaklar `Karakterler/KAYNAKLAR_MESHY.md`). Şehirdeki ve bölgelerdeki geçitler de Meshy'nin taş
portalı (`Gecit/gecit.glb`). Bu dosyalar silinirse oyun aşağıdaki eski modellere döner.

Eski (yedek) modeller: her sınıfın insan ve elf için hazır 3D modeli (Quaternius "RPG Characters", CC0; kaynaklar `Karakterler/KAYNAKLAR.md`):

| Sınıf | İnsan | Elf |
|---|---|---|
| Savaşçı | Kılıçlı, çelik zırhlı | Gümüş-yeşil zırh, sarı saç |
| Çevik | Kızıl kukuletalı, hançerli | Yeşil kukuletalı, hançerli |
| Büyücü | Mavi cübbeli, sakallı | Zümrüt cübbe, kukuleta |
| Sağlıkçı | Maskeli, asalı | Fildişi-altın kıyafet |

Elfler daha ince ve uzun, kulakları sivri, tenleri daha açık. Animasyonlar: durma, yürüme, koşma, saldırı (sınıfa göre
kılıç/hançer/asa), skill (büyücü ve sağlıkçıda büyü), vurulunca sarsılma ve ölüm. Saldırı animasyonu sunucudan gelen
vuruşla oynar, yani başka oyuncuların saldırıları da görünür.

Elf dokuları `tools/karakter-modelleri/elf_doku.py` ile üretilir (renkleri değiştirmek için oradaki `PALETTE`).
Karakterleri sunucusuz görmek için: `godot --path client-godot -- --oto-test --karakterler --cikti=C:\oyun\ekranlar`.

**Kendi modelini koymak (kod gerekmez):** dosyayı şu adla koy, hazır modelin yerine o kullanılır.
`.glb` yerine `.gltf`, `.fbx` veya `.tscn` de olur.

| Dosya (Godot'da `res://` = `client-godot` klasörü) | Ne için |
|---|---|
| `Karakterler/savasci_insan.glb`, `Karakterler/savasci_elf.glb` | Savaşçı (ırka göre) |
| `Karakterler/cevik_...`, `buyucu_...`, `saglikci_...` | Diğer sınıflar |
| `Karakterler/savasci.glb` (cevik, buyucu, saglikci) | Irktan bağımsız |

Kurallar: model ayak tabanı yerde, yüzü **+Z** yönüne bakacak; animasyon adlarında `idle`, `walk`, `run`, `attack`,
`death` geçmesi yeterli (büyük/küçük harf fark etmez).

### NPC modelleri (Tüccar, Hazinedar, Demirci, Tellal)

Şehirdeki yedi NPC'nin de gerçekçi modeli var (Demirci Meshy, ötekiler Tripo; 0.172.0). Her dosyada `Idle` (sakin bekleme) ve
`Selam` (oyuncu yaklaşınca bir kez) klibi bulunur; ikisini de `tools/tripo/npc_bekleme.py` yazar. İsim plakasında adın altında
unvanı yazar. Oyuncu 7 metre yaklaşınca NPC ona döner ve selam verir.

| Dosya | Ne için |
|---|---|
| `NPC/tuccar.glb` | Tüccar (şehirde ve bölgelerde) |
| `NPC/hazinedar.glb` | Hazinedar Midas |
| `NPC/tellal.glb` | Tellal Cassius |
| `NPC/demirci.glb` | Demirci Hephaistos |
| `NPC/kahya.glb` | Kâhya Theodora |
| `NPC/bankaci.glb` | Bankacı Crassus |
| `NPC/pvp_tuccar.glb` | PvP Tüccarı Ares |
| `NPC/varsayilan.fbx` | Özel modeli olmayan NPC'ler (yoksa renkli yer tutucu çizilir) |
| `NPC/<kod>_selam.fbx` | (İsteğe bağlı) Modelin içindeki `Selam` yerine ayrı dosyadan selam |

Ad, sunucudaki NPC kodudur (`server/data/genel.yaml` → `sehir`). `.fbx` yerine `.glb` / `.gltf` / `.tscn` de olur.
Model çok büyük/küçük gelirse (santimetre/metre farkı) kod onu kendiliğinden ~1,8 m boya getirir.

**Mixamo'dan NPC indirme** (her NPC için):
1. **Characters** sekmesinde karakteri seç.
2. **Animations** sekmesinde durma animasyonunu ara ve seç (ör. "Idle", "Standing Idle", "Breathing Idle").
3. **Download** → Format: **FBX Binary (.fbx)**, Skin: **With Skin**, Frames per Second: **30**, Keyframe Reduction: **none**.
4. Dosyayı `NPC/tuccar.fbx` (veya pazarci / demirci) adıyla kaydet.
5. (İsteğe bağlı) Aynı karakter seçiliyken bir selam animasyonu ("Waving", "Talking") → Download → **Without Skin** →
   `NPC/tuccar_selam.fbx`.

Godot açılınca dosyaları kendisi içe aktarır; kod değişikliği gerekmez.

Bazı Mixamo karakterleri 4K dokularla gelir (dosya 100 MB'ı geçer: GitHub almaz, APK şişer). Öyle bir karakter, dokuları
1024 px'e küçültülüp `.glb`'ye çevrilerek eklenir (Tüccar böyle: 116 MB FBX → 11 MB `tuccar.glb`).

**Unity Asset Store paketleri Godot'da doğrudan kullanılamaz** (Unity'ye özel `.unitypackage` / prefab / shader).
İçindeki FBX'ler bazen işe yarar ama malzemeleri yeniden ayarlamak gerekir. Bunun yerine Godot'ya doğrudan uyan,
**ücretsiz ve ticari kullanıma açık (CC0)** low-poly kaynaklar:

| Kaynak | Ne var |
|---|---|
| [KayKit Adventurers](https://kaylousberg.itch.io/kaykit-adventurers) | Şövalye, Barbar, Büyücü, Hırsız, Okçu — animasyonlu, glTF + FBX, CC0. **Dört sınıfımıza birebir uyuyor.** Godot Asset Library'de de var. |
| [KayKit Dungeon / diğer KayKit paketleri](https://kaylousberg.itch.io/kaykit) | Zindan, silah, eşya, iskelet düşmanlar (3. aşama canavarları için) |
| [Quaternius](https://quaternius.com) | Animasyonlu karakterler, canavarlar, doğa (ağaç, kaya), köy — glTF, CC0 |
| [Kenney](https://kenney.nl/assets) | Binlerce CC0 model ve arayüz görseli |
| [Poly Pizza](https://poly.pizza) | Low-poly model arama motoru (lisansı her modelde yazar: CC0 veya CC-BY) |
| [Mixamo](https://www.mixamo.com) | Animasyonlar (ücretsiz) |

Lisans kontrolü: CC0 = istediğin gibi kullan. CC-BY = oyunun "Emeği geçenler" kısmına yazarın adını yaz.

**Zemin ve ağaçlar:** Her bölgenin kendi zemin dokuları (ana doku + lekeler + yol; şehirde taş meydan, bataklıkta su
birikintileri) ve kendi ağaç/bitki/kaya çeşitleri var: Çayırlar'da yapraklı ağaç, huş, çalı, çiçek; Fısıldayan Orman'da çam
ağırlıklı sık korular, yosunlu kaya ve kütükler; Sisli Bataklık'ta söğüt, kuru ağaç, saz ve nilüfer; Kızıl Kanyon'da Meshy kumtaşı
sütunları, kemerler, dikili taşlar ve kayalar (`Scripts/World/RockFormations.cs`), kaktüs ve kuru ağaç. Dosyalar `Doga/` klasöründe (hepsi CC0; kaynak ve yazarlar `Doga/KAYNAKLAR.md`).
Hangi bölgenin hangi dokuyu ve bitkileri kullandığı, sıklıkları ve renkleri `Scripts/World/Nature.cs` başındaki `Themes`
listesinde; zemin gölgelendiricisi `Doga/zemin.gdshader`. Harita id'si 1-4 dışında yeni bir bölge eklenirse zemin rengi
(haritalar.yaml → `zemin`) en yakın olan tema kullanılır.

**Yaylalar (0.19.0):** sunucunun arazisindeki her yayla (kenarı uçurum, üstü düz tepe; `haritalar.yaml` → `arazi.yayla`)
Meshy'nin çimenli kayalık platosuyla çizilir (`Doga/Yayla/yayla.glb`, 757 bin → 8 bin üçgen). Kızıl Kanyon'da aynı model
kızıl kaya dokusuyla (`yayla_kanyon.glb`). Yürünebilirlik değişmez (sunucunun arazisi); kod `Scripts/World/Plateaus.cs`.
Şu an Çayırlar'da 3, Kızıl Kanyon'da 22 yayla var; başka bölgeye eklemek için o haritanın `arazi`sına `yayla: 4` yaz.

**Harita:** Hazır bir harita sahnesi (`.tscn` veya `.glb`'den yapılmış sahne) `Harita/harita.tscn` adıyla kaydedilirse,
şehrin haritası yerine o yüklenir.

**Canavarlar:** `Canavarlar/<kod>.glb` (kod `server/data/canavarlar.yaml`'daki ad, ör. `yaban_domuzu.glb`, `tepegoz.glb`)
konursa o model kullanılır; yoksa basit kutulardan yapılmış geçici bir görünüm çıkar. Sunucu haritası 0–1024 m (X ve Z), doğma noktası yaklaşık (500, 500).

---

## 5. Dosyalar

| Klasör | İçerik |
|---|---|
| `Scripts/Net` | Ağ bağlantısı, giriş akışı, otomatik yeniden bağlanma (motordan bağımsız C#, Unity'den aynen taşındı) |
| `Scripts/World` | Dünyanın kendisi: arazi (`Terrain.cs`), bölge görünümü ve doğa (`Nature.cs`), şehir, kale, köprüler, görsel stil (`Stil.cs`), dünyayı kuran `WorldBuilder.cs` |
| `Scripts/Entities` | Dünyadaki varlıkların görünüşü: oyuncu karakteri, canavar, NPC, binek, peri, sandık, geçit, tezgâh, isim etiketi, hasar yazısı, element efektleri; sunucudan gelen varlıkları yöneten `WorldView.cs` |
| `Scripts/Gameplay` | Oyunun kendisi: kendi karakterin (`LocalPlayer.cs`), dövüş (`PlayerCombat.cs`), oyun verisi (`GameDB.cs`), ağ döngüsü (`NetworkManager.cs`), kamera, grafik kalitesi, fotoğraf modu, pil ekranı |
| `Scripts/UI` | Tüm ekranlar: giriş, kayıt, karakter seç/oluştur, oyun içi (joystick, sohbet, menü, saldırı/skill butonları); pencereler kendi dosyalarında (`GameWindow.cs` tabanı) |
| `Scripts/Dev` | Otomatik denemeler (`--oto-test`, `DevAutomation.cs` ve parçaları); oyun içinden yalnız bu bayrakla çalışır |
| `Scripts/Main.cs` | Başlangıç: her şeyi kurar |
| `Scripts/Settings.cs` | Varsayılan sunucu adresi, port, istemci sürümü |

Görünen isimler (oyun adı, sınıf/ulus adları, hata mesajları): `Scripts/UI/GameTexts.cs`.
Eşya, skill, canavar isimleri ve bütün sayılar istemcide yazılmaz: sunucu girişte `server/data/*.yaml`'dan gönderir.
Renkler ve yazı boyutları: `Scripts/UI/UiKit.cs` başındaki `UiTheme`.
Eşya ikonları: `Esya/Ikon/<eşya kodu>.png` (game-icons.net, CC BY 3.0; kaynaklar `Esya/KAYNAKLAR.md`). Yeni eşyaya ikon: `tools/esya-ikonlari/OKU.md`.

### Otomatik test (geliştirici için)
Sunucular açıkken oyunu kendi kendine oynatıp ekran görüntüsü alır (kayıt → karakter → oyuna giriş → sohbet → joystick → kamera → çanta → tüccar → pazar → canavar kesme → sandık):
```powershell
C:\Godot\Godot_v4.8-stable_mono_win64_console.exe --path C:\oyun\client-godot -- --oto-test --cikti=C:\oyun\ekranlar --sunucu=127.0.0.1
```
Sonunda `[OTO-TEST] BAŞARILI` yazmalı.

**Görsel ölçüm** (görsel iyileştirmelerden önce ve sonra): her kalite kademesinde 5 bölgenin sabit 3 noktasında ekran görüntüsü alır, sonra 10 sn ölçüp `olcum.csv`'ye ortalama / en düşük / %1 düşük FPS, ortalama ve en uzun kare süresi, çizim çağrısı, üçgen ve nesne sayısını yazar. Arayüz ve bütün varlıklar gizlenir, kamera karakteri yürütmeden noktadan noktaya taşınır; bitince her şey ve kalite ayarın eski haline döner.
```powershell
C:\Godot\Godot_v4.8-stable_mono_win64_console.exe --path C:\oyun\client-godot -- --oto-test --gorsel-olcum --sunucu=127.0.0.1 --cikti=C:\olcum\once [--kademe=pil,dengeli,yuksek] [--bolge=cayirlar,orman,bataklik,kanyon,kul] [--sure=10] [--kilitsiz]
python ..\tools\gorsel-olcum\karsilastir.py C:\olcum\once C:\olcum\sonra -o C:\olcum\fark.html
```
`--kilitsiz` FPS sınırını ve dikey eşitlemeyi kapatır (bilgisayarda kademe farkını görmek için). Noktalar APK'ya girmeyen `tools/gorsel-olcum/noktalar.json`'da; ayrıntı `tools/gorsel-olcum/OKU.md`.

---

## 6. Sorun giderme

- **Açılışta "Unable to load .NET runtime" / C# derlenmiyor:** .NET 10 SDK kurulu mu (`dotnet --version`)? Godot'nun **.NET** sürümünü mü indirdin?
- **"Sunucuya bağlanılamadı":** adres doğru mu (giriş ekranı sağ alt), VPS'te `Get-Service mmo-*` çalışıyor mu, 7000/7100 portları açık mı.
- **Android simgesi çıkmıyor:** 3.2'deki SDK yolları ve 3.1'deki şablonlar tamam mı; telefon USB hata ayıklamada mı (`adb devices`).
- Başka bir hata: Godot'nun alttaki **Çıktı / Hata Ayıklayıcı** panelindeki kırmızı satırı bana gönder.
