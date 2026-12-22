# İstemci (client-godot) denetimi ve toparlama yol haritası

Bu dosya, `client-godot` istemcisinin 19.12.2026'daki mimari denetimini ve adım adım temizlik planını tutar.
Toparlama işine başlayan her oturum önce burayı okumalı. Bir adım bitince kutusunu işaretleyin ve PR numarasını
yanına yazın. Plan değişirse bu dosyayı da güncelleyin.

Belgenin düzenlenebilir hali (Claude Doc): https://claude.ai/artifact/SoL7T2ksUfcRdq7WGaEmjm
Denetlenen sürüm: `main` @ `01db1a7` (0.92.0).

## Özet

- Proje **GDScript değil, C# (Godot 4.8 / .NET 10)** ile yazılmış.
- `Main.tscn` tek düğümden oluşuyor; geri kalan her şey koddan kuruluyor (`Scripts/Main.cs`).
- Projede `get_node` zinciri ya da Autoload yok. Onların yerine 14 statik `Instance` tekili var. En çok kullanılanlar:
  - `LocalPlayer.Instance`: 141 yer
  - `GameUI.Instance`: 104 yer
- Büyüklük: yaklaşık 34.000 satır el yazısı C#, ayrıca 68.000 satır üretilmiş protobuf kodu (`Scripts/Net/Proto`).
- Kalan en kritik riskler şunlar:
  - Şifre düz metin gidiyor.
  - Varlık başına birden fazla `_Process` çalışıyor.
  - Oyun mantığı arayüze doğrudan bağımlı.
- Şişkin dosyalar ve statik bağımlılıklar yavaşlatıyor ama oyunu bozmuyor. Bunlar adım adım çözülecek.

## Kurallar

- Her adım ayrı ve küçük bir PR olsun. Oyuncunun gördüğü davranış değişmesin; değişecekse PR'da açıkça yazılsın.
- Her PR'da sürüm artırılır: `client-godot/project.godot` → `[application]` `config/version` (ad) ve `config/version_code`
  (kod); kod `export_presets.cfg` → `version/code`'da da aynı (PR kontrolü bakar). `Settings.cs` sürümü çalışırken
  `project.godot`'tan okur (PR 150'den önce dört yerdi). `ClientVersion` yalnız sunucu protokolü değişince artar.
- Bu depoda birden fazla oturum aynı anda çalışabilir. PR açmadan önce ana dalı birleştirin. Sürüm çakışması çıkarsa
  ana daldakinin bir üstünü alın.
- Derleme kontrolü için `cd client-godot && dotnet build Mmorpg.csproj` kullanın. Bu komut Godot olmadan çalışır.
  PR'larda aynı kontrolü `.github/workflows/derleme.yml` yapar.

## Bulgular

### Mimari

- **Statik servis bulucu:** Her sınıf her şeye `X.Instance` ile uzanıyor. Başlatma sırası `Main._Ready`'deki ekleme
  sırasına bağlı ama bu hiçbir yerde belgelenmemiş. Örneğin `WorldView._EnterTree`, `NetworkManager.Instance.Client`'a
  abone oluyor.
- **Katman tersine:** `PlayerCombat.Interact` (`Scripts/Gameplay/PlayerCombat.cs`) arayüzü doğrudan çağırıyor
  (`GameUI.Instance?.Hud?.OpenShop()` vb.). Oyun mantığı UI'yi tanıyor.
- **HUD bir olay merkezine dönmüş:** `HudScreen` 39 ağ olayına abone. Pencereler kendi verilerini HUD üzerinden alıyor.
- **Şişkin dosyalar:**
  - `DevAutomation.cs` (4.446 satır, release APK'ya giriyor)
  - `UI/GamePanels.cs` (1.634 satır, 9 sınıf)
  - `UI/HudScreen.cs` (1.281 satır)
  - `Game/EntityVisuals.cs` (8 sınıf)
  - `Game/PlayerCombat.cs` (698 satır)
  - `Net/GameClient.cs` (36 olay, durum önbelleği)
- **Klasör yapısı:** `Scripts/Game` hem dünya üretimini hem oyun mantığını tutuyor. Test ve otomasyon dosyaları da
  oyun koduyla karışık.
- **Depo:** `client-unity/` kullanılmıyor. `tools/meshy/__pycache__/` git'te takip ediliyor. Git LFS yok
  (`.git` 176 MB).

### Mobil performans

- **Varlık başına birden fazla `_Process`:** Her canavar ya da oyuncu için ayrı ayrı çalışıyor: `RemoteEntity`,
  `NameTag`, `MonsterView`, `CharacterView`, `SelectionRing`, `PvpIsaret`. `RemoteEntity`, dururken bile her karede
  `Terrain.Height` hesaplıyor.
- **`FloatingText`:** Her karede `GetChildren()` çağırıyor, bu da çöp toplayıcıyı yoruyor. Havuzlama yok.
- **`WorldBuilder`:** Tüm haritaları açılışta kurup bellekte tutuyor. (22.12.2026'da değişti: yükleme ekranı, aşağıda.)
- **Koşulsuz yeniden çizim:** `EventJoinIcon` ve `ToolCanvas` her karede `QueueRedraw()` çağırıyor.
- **Canavar havuzu yok:** `RemoteEntity`'ler her spawn'da yeniden oluşturuluyor.

### Hata ve veri riskleri

- **Lambda abonelikleri:** `HudScreen`'deki 39 abonelik hiç bırakılmıyor. Pencereler uygulama boyunca yaşadığı için
  bugün bir sorun çıkarmıyor.
- **Nullable kapalı:** `Mmorpg.csproj` `<Nullable>disable</Nullable>` olduğu için null hatalarını derleyici göstermiyor.
- **Aksiyon barı yalnız cihazda:** Diziliş `user://ayarlar.cfg` içinde tutuluyor; telefon değişince kaybolur.
- **Oturum sıfırlaması dağınık:** Karakter değişince durum `GameClient`, `HudScreen` ve `WorldView`'da ayrı ayrı
  temizleniyor. Tek bir yer yok.

### Yayın riskleri

- **Şifre düz metin:** Giriş TCP üzerinden düz metin gidiyor, TLS yok. Sunucu tarafının da değişmesi gerekiyor.
- **APK debug anahtarıyla imzalanıyor:** Play Store için release anahtarı ve AAB çıktısı gerekiyor.
- **Sürüm iki yerde tutuluyor:** Sunucu IP'si de kodda sabit (`Settings.DefaultServerHost`).

## Yol haritası

### Aşama 0: Güvenlik ağı

- [x] PR'larda C# derleme kontrolü: `.github/workflows/derleme.yml` (PR 136)
- [ ] Yeni dosyalarda `#nullable enable` ile başla; projeye kademeli yay
- [ ] Ölçüm temeli: kalabalık bir sahnede `GrafikIzleyici` ile FPS ve kare süresi kaydı
- [ ] `DevAutomation` senaryolarını (`--oto-test`, `--sosyal`, `--klan`) duman testi olarak belgele

### Aşama 1: Çökme ve güvenlik düzeltmeleri

- [x] `GameClient.Raise`: ağ olayları dinleyici dinleyici çağrılır, bir hata diğerlerini durdurmaz (PR 135)
- [x] `StartReconnect`: soket sızıntısı, `World` null kontrolü, çıkış sırasında eski oturuma dönmeme (PR 135)
- [x] `GameUI.Instance?.Hud?.…` ve `ModalOpen` null korumaları (PR 135)
- [x] `Settings`: atomik kayıt (önce `.tmp`'ye yaz, sonra taşı) (PR 135)
- [x] `GameWindow.Listen`: pencere abonelikleri pencere silinince bırakılır (PR 135)
- [ ] `HudScreen`'in 39 aboneliği. Aşama 3'te pencerelere dağıtılırken yapılacak.
- [ ] Giriş bağlantısında TLS (`SslStream`). Sunucuda da sertifika gerekiyor; Play Store'dan önce bitmeli.

### Aşama 2: Mobil performans

Her maddeden önce ve sonra FPS ölçün.

- [x] `ActionButton`: yalnız değişince ya da animasyon sürerken yeniden çiz (PR 136)
- [x] `HudScreen.UpdateCombat`: değişmeyen yazı ve tema güncellemelerini atla (PR 136)
- [x] `RemoteEntity`: hedefe varınca `SetProcess(false)` (PR 138). `SelectionRing` aynı anda tek tane olduğu için bırakıldı.
- [x] Ekran dışındaki varlıkların görünüş düğümleri (animasyon) durur (`VisibleOnScreenNotifier3D`); `NameTag` yalnız balon ya da süreli etki varken işler (PR 138)
- [x] `FloatingText`: her karede çocuk listesi yerine tek referans (PR 138)
- [x] `FloatingText` havuzu (PR 139)
- [x] Küçük/büyük harita: sabit kısım bir kez çizilir, yalnız kaydırılır (profilde en pahalı C# işiydi; PR 139)
- [ ] Canavar `RemoteEntity` havuzu. Ertelendi: `PlayerCombat`, `LocalPlayer.AutoTarget` ve `ElementFx` eski varlığı `IsInstanceValid` ile tanıyor; havuzda geri dönen düğüm başka canavar olarak "canlı" görünür. Önce bu referanslar kimlik (id) ile tutulmalı.
- [x] `GameDB.SkillLockBadge`: yuva kilit rozeti önbellekten (PR 138)
- [x] `WorldBuilder`: bellekte yalnız bulunulan harita, geçişte yükleme ekranı (Yavuz kararı 22.12.2026, `HaritaYukleyici.cs`). Eski not: yalnız oyuncunun haritasını ve komşularını kur, kurulumu karelere yay. En riskli madde; sona bırakın. Ölçüm (PR 139): girişte 10 harita kuruluyor, şehir 928 ms, diğerleri 28–301 ms; uzaktaki haritalar ~70 MB RAM, ~110 MB görüntü belleği. Tembel kurulum belleği kazandırır ama geçitte 30–300 ms takılma getirir. Karar (Yavuz, 19.12.2026): akıcılık öncelikli, şimdilik yapılmıyor; bellek sorunu yaşayan cihaz çıkarsa yeniden bakılır.

### Aşama 3: Bağımlılık yönünü düzeltme

- [x] `PlayerCombat.Interact` bir `NpcInteracted` olayı yayınlasın, pencereleri `HudScreen` açsın (PR 141)
- [x] Her pencere kendi ağ aboneliğini `GameWindow.Listen` ile yapsın; `HudScreen`'deki aboneliklerin dağıtılması (PR 141: Banka, Parti, Takas, Arkadaşlar, Posta; Klan ve Etkinlik zaten öyleydi. HUD'da yalnız kendi parçaları kaldı: davet kutuları, menü noktası, parti çerçevesi.)
- [ ] `NetworkManager`, `Settings` ve `GameDB` için açık bir servis kökü ile belgelenmiş başlatma sırası
- [ ] `Client => NetworkManager.Instance.Client` yerine kurulumda enjeksiyon
- [ ] Tek bir `SessionReset` olayı

### Aşama 4: Dosya ve klasör düzeni

Bu aşamada yalnız taşıma yapılır, mantık değişmez.

- [x] Çok sınıflı dosyaları böl: `GamePanels.cs`, `EntityVisuals.cs`, `HudWidgets.cs` (PR 143: 26 dosya, sınıf başına; satırlar aynen taşındı)
- [x] `Scripts/Game` klasörünü ayır (PR 149): `Scripts/World` (dünya kurulumu), `Scripts/Entities` (varlık görünüşleri; ikiye bölününce Gameplay'in yarısından fazlası olacağı için ayrı klasör), `Scripts/Gameplay` (oyuncu, dövüş, veri, ağ, kamera, ayarlar)
- [x] `DevAutomation` ve test dosyalarını `Scripts/Dev/` altına taşı (PR 143). APK'dan çıkarıldı (PR 149): `Scripts/Dev` yalnız `Debug` yapılandırmasında derlenir (editör, `dotnet build`, CI); APK'nın `ExportDebug`/`ExportRelease` derlemesinde yok, `Main.cs` ve `UpdateChecker.cs` `#if DEV_ARACLARI` ile ayrıldı. CI ikisini de derler.
- [x] `HudScreen`'i böl (PR 149): şimdilik `partial` dosyalar, mantık aynı: `HudScreen.cs` (kurulum, olaylar, ekran), `HudScreen.ActionBar.cs` (aksiyon barı ve yuvalar), `HudScreen.Target.cs` (hedef kutusu, her kare güncelleme), `HudScreen.Windows.cs` (pencereler). Ayrı sınıflara (`ActionBarModel`, `TargetFrame`, `WindowManager`) çıkarmak davranışa dokunur; gerekirse sonra.
- [ ] `client-unity/` ve `__pycache__` silinsin; Git LFS değerlendirilsin

### Aşama 5: Yayına hazırlık

- [ ] Release imza anahtarı ve AAB çıktısı
- [x] Sürüm tek kaynaktan gelsin (PR 150): ad ve kod `project.godot`ta, `Settings.cs` çalışırken okur; kod ön ayarda da aynı olmalı (Android şartı), PR kontrolü bakar
- [ ] Sunucu adresi IP yerine alan adı olsun
- [ ] Aksiyon barı dizilişi sunucuda saklansın (sunucu işi)
- [x] Çökme raporlama: yakalanmayan istisnaları log dosyasına yaz (PR 150: `CokmeKaydi.cs` → `user://cokme.log`; Godot günlüğü telefonda da açık → `user://logs/godot.log`)

## Korunacak güçlü yanlar

- **Ağ katmanı:** Motordan bağımsız. Okuma ayrı iş parçacığında yapılıyor, olaylar `Poll()` ile ana iş parçacığında
  tetikleniyor.
- **Bağlantı:** Devam jetonuyla yeniden bağlanma var. Uygulama arka plandan dönünce bağlantı kontrol ediliyor.
- **Mobil tercihler:**
  - GL Compatibility ve ETC2/ASTC
  - Grafik kademeleri ve otomatik ölçüm (`GrafikIzleyici`)
  - Boşta pil ekranı
  - `SafeArea`
  - Android geri tuşu yönetimi
- **Dünya üretimi:** Arazi hesabı `Task.Run` ile arka planda yapılıyor. `VisibilityRange` ve MultiMesh kullanılıyor.
- **Güvenlik:** Şifre diske yazılmıyor.
- **Kod okunurluğu:** Dosya başı yorumları ayrıntılı ve Türkçe.
