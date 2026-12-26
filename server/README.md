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
internal/magaza   gerçek parayla satın alma: Google Play doğrulaması, hesaba yükleme, iade
internal/game     dünya döngüsü, AOI ızgarası, hareket doğrulama, sohbet, kayıt kuyruğu
```

Mimari özeti: oyun sunucusunda her harita tek bir goroutine'de çalışır (kilit yok). Ağ
goroutine'leri paketleri olay kanalıyla dünyaya iletir; dünya her tick'te her oyuncuya
çevresindeki değişiklikleri tek pakette (`WorldUpdate`) gönderir. Veritabanı yazmaları ayrı bir
kuyrukta yapılır, dünya döngüsü veritabanını hiç beklemez.

Yeni tablo eklemek: `internal/db/migrations/0002_aciklama.sql` dosyası ekle; sunucu açılışta uygular.
Var olan göç dosyalarını asla değiştirme.

Testler: `go test ./...`

## Mağaza (Google Play)

Oyuncu Google Play'den Elmas paketi alır, telefon ödemenin anahtarını sunucuya verir. Sunucu ödemeyi Google'a sorar,
Elmas'ı hesaba yükler (`accounts.store_balance`, hareketler `store_ledger`) ve teslimi Google'a bildirir. Bildirilemeyenler
ve iadeler 30 dakikada bir denetlenir; iade edilen Elmas bakiyeden düşer, harcandıysa bakiye eksiye iner.
Paketler `data/magaza.yaml`'dadır. **Şimdilik kapalı:** telefondan sunucuya satın alma mesajı ve mağaza ekranı henüz yok.

Bir kerelik kurulum (Play Console hesabı açılınca):
1. Google Cloud'da bir proje aç, "Google Play Android Developer API"yi etkinleştir, bir servis hesabı oluştur ve JSON
   anahtarını indir.
2. Play Console → Kullanıcılar ve izinler'de servis hesabının e-postasını davet et; finansal verileri görme ve
   siparişleri yönetme izinlerini ver.
3. JSON dosyasını sunucuya `server\play-anahtari.json` adıyla koy (kimseyle paylaşma, depoya koyma) ve `config.yaml`'a yaz:
   `google_play: { key_file: "play-anahtari.json" }`.
4. Play Console'da `magaza.yaml`'daki kimliklerle uygulama içi ürünleri aç, sonra dosyada `acik: true` yap.
