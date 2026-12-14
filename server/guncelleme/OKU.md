# Uygulama güncellemesi

Bu klasördeki en yeni APK, login sunucusunun portundan (7000) telefonlara sunulur:

- `http://SUNUCU:7000/surum` → en yeni sürümün bilgisi
- `http://SUNUCU:7000/indir/<dosya>` → APK

Oyun açılışta `/surum`'a bakar; buradaki APK'nın kodu telefondakinden büyükse "Güncelle" sorar.
Dosya adı kuralı: `diyarlar-<sürüm>-<kod>.apk` (ör. `diyarlar-0.4.0-4.apk`). Kod, `client-godot/export_presets.cfg`'deki
`version/code` ve `Scripts/Settings.cs`'teki `AppVersionCode` ile aynı olmalı. Klasörde sadece en yeni APK'yı tut.
Ek port açmaya gerek yok. APK'lar aynı debug anahtarıyla imzalanır, bu yüzden eski sürümün üstüne kurulur.
