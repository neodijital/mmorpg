# Uygulama güncellemesi

Bu klasördeki en yeni APK, login sunucusunun portundan (7000) telefonlara sunulur:

- `http://SUNUCU:7000/surum` → en yeni sürümün bilgisi
- `http://SUNUCU:7000/indir/<dosya>` → APK
- `http://SUNUCU:7000/fark/<dosya>` → APK'nın dökümü: 0.165.0'dan beri telefon yalnız değişen parçaları indirir, yarıda
  kalan indirme kaldığı yerden sürer (`server/internal/login/fark.go`, `client-godot/Scripts/Net/ApkIndir.cs`)

Oyun açılışta `/surum`'a bakar; buradaki APK'nın kodu telefondakinden büyükse kapatılamayan güncelleme ekranı açılır
(0.239.0'dan beri zorunlu). Sunucular da eski uygulamayı içeri almaz, oyundakini 1 dakika uyarıp çıkarır.
Güncelle'ye basınca APK oyunun içinde iner; inince Android'in kurulum ekranı kendiliğinden açılır, oyuncu "Güncelle" ve "Aç"a
basar. Android mağaza dışı uygulamanın kendini sormadan kurmasına izin vermediği için bu iki dokunuş kalkmaz. İlk seferde
"Bu kaynaktan yüklemeye izin ver" bir kere sorulur.
0.94.9'u herkes bir kereliğine eski yolla (tarayıcıdan) kurmalı; sonrakiler oyun içinden gelir.
Dosya adı kuralı: `elvoras-<sürüm>-<kod>.apk` (ör. `elvoras-0.20.0-21.apk`). Sürüm ve kod
`client-godot/project.godot`'ta (`config/version`, `config/version_code`); kod `export_presets.cfg` → `version/code`'da da aynı.
Ek port açmaya gerek yok. APK'lar aynı debug anahtarıyla imzalanır, bu yüzden eski sürümün üstüne kurulur.

## APK depoda tutulmaz, GitHub Releases'ten gelir

APK ~100 MB'a yaklaştı; GitHub depoya 100 MB'tan büyük dosya koymaya izin vermiyor. Bu yüzden APK'lar artık
commit edilmez (`.gitignore`'da `*.apk`). Her sürüm GitHub'da bir Release'e dosya olarak eklenir.

### Otomatik: GitHub Actions derler ve yayımlar

`client-godot/` değişen bir PR `main`'e birleşince `.github/workflows/apk.yml` çalışır: Godot 4.8 .NET ile APK'yı
derler, debug anahtarıyla imzalar ve `apk-<sürüm>` etiketli Release'i `elvoras-<sürüm>-<kod>.apk` dosyasıyla yayımlar
(15–20 dakika). Sürüm `client-godot/project.godot`'tan okunur; o sürümün Release'i zaten varsa hiçbir şey yapmaz, yani yeni APK
için `config/version` ve `config/version_code` (ve `export_presets.cfg` → `version/code`) artırılmalı (kodlar uyuşmazsa derleme durur). İş akışı GitHub'da
**Actions → APK derle ve yayımla** altında görünür; **Run workflow** ile elle de başlatılır.

Bir kerelik ayar: imza anahtarı depoya konmaz, GitHub'a gizli ayar (secret) olarak eklenir.

1. Windows'ta PowerShell'de anahtarı metne çevirip panoya kopyala:
   `[Convert]::ToBase64String([IO.File]::ReadAllBytes("C:\yol\diyarlar-debug.keystore")) | Set-Clipboard`
2. GitHub → depo → **Settings → Secrets and variables → Actions → New repository secret**.
3. Name: `DIYARLAR_DEBUG_KEYSTORE`, Secret: panodakini yapıştır → **Add secret**.

Derleme betiği `.github/scripts/apk-derle.sh`; Linux'ta elle de çalıştırılabilir (gerekenler başında yazar).

### Elle (yedek yol)

1. GitHub → depo → **Releases** → **Draft a new release**.
2. Etiket: `apk-<sürüm>` (ör. `apk-0.20.0`), başlık: `Elvoras Online <sürüm>`.
3. APK'yı `elvoras-<sürüm>-<kod>.apk` adıyla ekle, **Publish release** (Pre-release işaretleme: sunucu onu görmez).

Sunucuda `scripts/auto-update.ps1` (zamanlanmış görev, birkaç dakikada bir) her çalışmada en yeni Release'e bakar,
içindeki APK bu klasörde yoksa `.apk.hazir` adıyla indirir. Yeni commit telefon sürümünü de yükseltiyorsa sunucu APK'yı bekler
(en çok 30 dakika) ve servisler yeniden başlarken APK'yı yayımlar; böylece kimse eski sürümle geri giremez.
Log: `C:\oyun\services\logs\auto-update.log` ("APK indi" / "APK yayımlandı").

Elle de olur: APK'yı bu klasöre kopyalamak yeter (GitHub'a gerek yok). Release 100 MB sınırına takılmaz (dosya başına 2 GB).
