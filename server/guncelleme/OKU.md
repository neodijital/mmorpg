# Uygulama güncellemesi

Bu klasördeki en yeni APK, login sunucusunun portundan (7000) telefonlara sunulur:

- `http://SUNUCU:7000/surum` → en yeni sürümün bilgisi
- `http://SUNUCU:7000/indir/<dosya>` → APK

Oyun açılışta `/surum`'a bakar; buradaki APK'nın kodu telefondakinden büyükse "Güncelle" sorar.
Dosya adı kuralı: `diyarlar-<sürüm>-<kod>.apk` (ör. `diyarlar-0.20.0-21.apk`). Kod, `client-godot/export_presets.cfg`'deki
`version/code` ve `Scripts/Settings.cs`'teki `AppVersionCode` ile aynı olmalı.
Ek port açmaya gerek yok. APK'lar aynı debug anahtarıyla imzalanır, bu yüzden eski sürümün üstüne kurulur.

## APK depoda tutulmaz, GitHub Releases'ten gelir

APK ~100 MB'a yaklaştı; GitHub depoya 100 MB'tan büyük dosya koymaya izin vermiyor. Bu yüzden APK'lar artık
commit edilmez (`.gitignore`'da `*.apk`). Her sürüm GitHub'da bir Release'e dosya olarak eklenir:

1. GitHub → depo → **Releases** → **Draft a new release**.
2. Etiket: `apk-<sürüm>` (ör. `apk-0.20.0`), başlık: `Diyarlar <sürüm>`.
3. APK'yı `diyarlar-<sürüm>-<kod>.apk` adıyla ekle, **Publish release** (Pre-release işaretleme: sunucu onu görmez).

Sunucuda `scripts/auto-update.ps1` (zamanlanmış görev, birkaç dakikada bir) her çalışmada en yeni Release'e bakar,
içindeki APK bu klasörde yoksa indirir ve eskilerini siler. Sunucu yeniden başlatılmaz; telefonlar bir sonraki
açılışta güncellemeyi görür. Log: `C:\oyun\services\logs\auto-update.log` ("APK indiriliyor" / "APK hazır").

Elle de olur: APK'yı bu klasöre kopyalamak yeter (GitHub'a gerek yok). Release 100 MB sınırına takılmaz (dosya başına 2 GB).
