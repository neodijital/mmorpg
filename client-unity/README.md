# Unity istemcisi — kurulum ve kullanım

> **Not:** Proje Godot'a geçti (bkz. `client-godot/README.md`). Bu Unity klasörü artık kullanılmıyor; ileride silinecek.

Bu klasör (`client-unity`) doğrudan bir Unity projesidir. Unity **6000.3.30f1 LTS** ile açılır.
Arayüz, sahne ve ayarlar kodla kurulduğu için elle UI veya sahne hazırlamak gerekmez.

## 1. İlk açılış (bir kez)

1. Depoyu bilgisayara al (örnek: `C:\oyun`). Zaten varsa güncelle:
   ```powershell
   cd C:\oyun
   git pull
   ```
2. `C:\oyun\client-unity\ProjeyiAc.bat` dosyasına **çift tıkla**.
   Unity'yi bulup bu klasörü proje olarak açar. (Unity başka bir yere kurulduysa ve bulamazsa:
   bat dosyasını Not Defteri ile açıp `UNITY` yolunu yaz, ya da PowerShell'de
   `& "C:\...\Editor\Unity.exe" -projectPath "C:\oyun\client-unity"`.)
3. İlk açılış birkaç dakika sürer (Unity `Library`, `Packages`, `ProjectSettings` klasörlerini kendisi oluşturur).
   Lisans/oturum sorarsa Unity hesabınla (Personal, ücretsiz) giriş yap.
4. Açılınca **MMO Kurulum** penceresi kendiliğinden çıkar. Çıkmazsa üst menüden **MMO → Kurulum Penceresi**.

> Protobuf kütüphanesi (`Assets/Plugins/Protobuf/Google.Protobuf.dll`) depoda hazır geliyor; NuGet kurmana gerek yok.

## 2. MMO Kurulum penceresi

| Buton | Ne yapar |
|---|---|
| **IP / alan adı** | Login sunucusunun adresi. VPS için `185.210.93.176` hazır yazılı. Sunucu aynı bilgisayardaysa `127.0.0.1`. |
| **1) Sahneyi Kur** | `Assets/Scenes/Oyun.unity` sahnesini oluşturur: zemin, yer tutucu ağaç/kayalar, oyuncu, kamera, ağ yöneticisi, arayüz. Derleme listesine ekler. |
| **2) Android Ayarlarını Yap** | Yatay ekran, internet izni, IL2CPP + ARM64 (Google Play şartı), uygulama kimliği `com.neodijital.mmorpg`. İstersen Android'e geçer. |
| **3) Model Kütüphanesini Aç** | Karakter modellerinin sürüklenip bırakılacağı dosyayı ve hazır bir Animator'ı oluşturur (bkz. 5. bölüm). |
| Oyun sahnesini aç ve Play'e bas | Kısayol. |

Sırayla **1** ve **2**'ye bas, sonra Unity'nin üstündeki ▶ (Play) butonuna bas.

## 3. Editörde deneme

1. Play'e bas. Giriş ekranı gelir.
2. **Hesabın yok mu? Kayıt ol** → kullanıcı adı + şifre → hesap açılır ve otomatik giriş yapılır.
3. İlk girişte karakter oluşturma ekranı açılır: sınıf, ulus, ad → **Oluştur**.
4. Karakter kartına dokun → **Oyuna Gir**.
5. Oyunda:
   - **Yürü:** sol alttaki joystick (editörde fareyle sürükle) veya **WASD / ok tuşları**.
   - **Kamerayı döndür:** ekranın boş yerinde sürükle. **Yakınlaş:** fare tekerleği (telefonda iki parmak).
   - **Sohbet:** sol üstteki kutu. Kanal butonuna basarak **Yakın → Genel → Fısıltı** arasında geç.
     Bir mesajdaki isme dokunursan o kişiye fısıltı moduna geçer.
     Kısayollar: `/g mesaj` (genel), `/y mesaj` (yakın), `/w isim mesaj` (fısıltı), `/r mesaj` (son fısıldayana cevap).
     Yakın sohbet mesajları konuşanın başının üstünde balon olarak da görünür.
   - **Menü** (sağ üst): Karakter Seç / Çıkış Yap.
6. Aynı anda VPS'te `bot.exe` çalışıyorsa çevrende isim etiketli diğer karakterler dolaşır.
   Düşman ulusun isimleri kırmızı, kendi ulusun beyaz, sen yeşil görünürsün.

Giriş ekranının sağ altındaki **Sunucu: ...** yazısına basarak, uygulamayı yeniden derlemeden
sunucu adresini değiştirebilirsin (telefonda da çalışır, cihazda saklanır).

## 4. Telefonda deneme (Android)

1. Telefonda **Geliştirici seçenekleri → USB hata ayıklama** açık olsun, USB ile bağla.
2. Unity: **File → Build Profiles → Android → Switch Platform** (Kurulum penceresindeki 2. buton da yapar).
3. **Build And Run**. APK adını sorar (`oyun.apk`), derler ve telefona yükler.
4. VPS'te 7000 ve 7100 portları açık olmalı (ana README 2.7).

## 5. Karakter modelleri ve animasyonları (Asset Store + Mixamo)

Şu an herkes sınıf renginde bir kapsül (önünde beyaz bir "burun" yön gösterir). Model eklemek kod gerektirmez:

1. Modeli projeye al (Asset Store paketi veya Mixamo'dan **FBX for Unity**).
   Mixamo animasyonları için: **Idle**, **Walking**, **Running** — "In Place" kutusunu işaretle.
2. FBX'i seç → Inspector → **Rig** sekmesi → Animation Type: **Humanoid** → Apply (model ve animasyonlarda).
   Animasyon FBX'lerinde **Animation** sekmesinde **Loop Time** kutusunu da işaretle.
3. **MMO → Kurulum → 3) Model Kütüphanesini Aç**.
   Açılan `CharacterModelLibrary` dosyasında Warrior / Rogue / Mage / Priest yuvalarına modelleri sürükle.
4. `Assets/Animations/KarakterAnimator.controller` dosyasına çift tıkla → **Hareket** kutusuna çift tıkla →
   sağdaki listede 3 boş yuva var: sırayla Idle (0), Walk (1), Run (2) animasyonlarını sürükle.
5. Model çok büyük/küçükse kütüphanedeki **Model Scale**'i, isim etiketi kafanın içinde kalıyorsa **Name Tag Height**'ı değiştir.

Kod tarafında model kökü ayak hizasında kabul edilir ve hız, Animator'daki `Speed` parametresine yazılır
(0 = dur, 1 = yürüme hızı, 2 = koşu). Pozisyonu her zaman sunucu belirler; animasyonun "root motion"ı kapatılır.

## 6. Dosyalar

| Klasör | İçerik |
|---|---|
| `Assets/Scripts/Net` | Ağ bağlantısı, giriş akışı, otomatik yeniden bağlanma (Unity'den bağımsız C#) |
| `Assets/Scripts/Game` | Kendi karakterin, diğer oyuncular, kamera, karakter görünümü, isim etiketleri |
| `Assets/Scripts/UI` | Tüm ekranlar: giriş, kayıt, karakter seç/oluştur, oyun içi (joystick, sohbet, menü) |
| `Assets/Scripts/Editor` | MMO Kurulum penceresi |
| `Assets/Plugins/Protobuf` | Google.Protobuf 3.29.3 (netstandard2.0) |

Görünen isimler (oyun adı, sınıf/ulus adları, hata mesajları) tek dosyada: `Assets/Scripts/UI/GameTexts.cs`.
Renkler ve yazı boyutları: `Assets/Scripts/UI/UiFactory.cs` başındaki `UiTheme`.

## 7. Sorun giderme

- **Console'da kırmızı hata var, MMO menüsü yok:** derleme hatası var demektir. Hatanın ilk satırını bana gönder.
- **"Unable to resolve reference 'System.Runtime.CompilerServices.Unsafe'" (veya System.Memory) hatası:**
  `Assets/Plugins/Protobuf` klasörünü sil, sonra NuGetForUnity ile kur:
  Window → Package Manager → **+** → Install package from git URL →
  `https://github.com/GlitchEnzo/NuGetForUnity.git?path=/src/NuGetForUnity` →
  üst menüde **NuGet → Manage NuGet Packages** → "Google.Protobuf" → Install.
- **"Sunucuya bağlanılamadı":** IP doğru mu (giriş ekranı sağ alt), VPS'te `Get-Service mmo-*` çalışıyor mu, 7000/7100 portları açık mı.
- **Telefonda yazı kutusuna dokununca klavye açılmıyor:** EventSystem eksik olabilir; sahneyi yeniden kur.
