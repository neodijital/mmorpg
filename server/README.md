# Sunucu (Go)

Kurulum ve çalıştırma için kök klasördeki README.md'ye bakın.

```
cmd/loginserver   login sunucusu (main)
cmd/gameserver    oyun sunucusu (main)
cmd/bot           bot / yük testi aracı
proto/game.proto  istemci-sunucu mesajları
internal/config   config.yaml okuma
internal/netx     TCP paket çerçeveleme ([4 bayt uzunluk][protobuf])
internal/db       PostgreSQL bağlantısı + otomatik şema göçü (migrations/*.sql)
internal/store    hesap/karakter sorguları
internal/session  Redis: tek kullanımlık giriş jetonları, deneme sayaçları
internal/login    login sunucusu mantığı
internal/game     dünya döngüsü, AOI ızgarası, hareket doğrulama, sohbet, kayıt kuyruğu
```

Mimari özeti: oyun sunucusunda her harita tek bir goroutine'de çalışır (kilit yok). Ağ
goroutine'leri paketleri olay kanalıyla dünyaya iletir; dünya her tick'te her oyuncuya
çevresindeki değişiklikleri tek pakette (`WorldUpdate`) gönderir. Veritabanı yazmaları ayrı bir
kuyrukta yapılır, dünya döngüsü veritabanını hiç beklemez.

Yeni tablo eklemek: `internal/db/migrations/0002_aciklama.sql` dosyası ekle; sunucu açılışta uygular.
Var olan göç dosyalarını asla değiştirme.

Testler: `go test ./...`
