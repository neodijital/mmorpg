# Oyun verisi (kod bilmeden düzenlenebilir)

Bu klasördeki dosyalar oyunun bütün sayılarıdır: sınıflar, skill'ler, canavarlar, eşyalar, XP tablosu.
Asıl kurgu Google Drive'daki **"Elvoras Online – Oyun Kurgusu (Dövüş ve Ekonomi)"** belgesindedir;
buradaki sayılar o belgeden aktarılır.

Düzenleme kuralları:
- Dosyalar YAML biçiminde. `#` ile başlayan satırlar açıklamadır, oyun okumaz.
- Girintiler (satır başındaki boşluklar) önemlidir: **boşluk** kullan, Tab kullanma.
- Ondalık sayılarda **nokta** kullan: `1.8` (virgül değil).
- `kod:` alanları eşyanın/canavarın kimliğidir; oyuncuların envanteri bu kodla kaydedilir.
  Var olan bir kodu **değiştirme** (adını değiştirebilirsin: `ad:`). Yeni şey eklerken yeni bir kod uydur
  (küçük harf, Türkçe karakter ve boşluk yok: `buyuk_can_iksiri`).
- Değişiklikten sonra oyun sunucusunu yeniden başlat. Bir hata varsa sunucu açılmaz ve hangi dosyanın
  hangi satırında ne olduğunu Türkçe yazar.
- Sunucuyu yeniden başlatmadan önce denemek için: `bin\gameserver.exe -config config.yaml -check-data`

Dosyalar:
| Dosya | İçinde ne var |
|---|---|
| `genel.yaml` | Hasar formülü sabitleri, kritik/ıskalama, can yenilenmesi, ölüm cezası, şehir, envanter, pazar |
| `siniflar.yaml` | 4 sınıfın başlangıç özellikleri, seviye başı artış, menzil, saldırı hızı, başlangıç eşyaları |
| `seviyeler.yaml` | Her seviye için gereken XP |
| `yetenekler.yaml` | Skill'ler |
| `canavarlar.yaml` | Canavar türleri ve ne düşürdükleri |
| `haritalar.yaml` | Haritalar (bölgeler): seviye bandı, giriş noktası, geçit taşları, renkler, arazi (tepeler, dağlar, yaylalar) |
| `bolgeler.yaml` | Canavarların hangi haritada, nerede, kaç tane doğduğu |
| `bosslar.yaml` | Bossların günde kaç kez, nerede çıktığı |
| `esyalar.yaml` | İksirler, silahlar, zırhlar, nadir ve unique eşyalar, parşömenler ve fiyatları |
| `havuzlar.yaml` | Bossların "listeden bir" unique eşya havuzları (kademe 1-2-3) |
| `yukseltme.yaml` | Eşya basma (+1…+10): başarı oranları, yanma, kademeler ve hangi basamakta hangi parşömenin gerektiği |
| `birlestirme.yaml` | Takı birleştirme (Demirci): 3 aynı nadir/unique takı + Accessory Scroll → bir üst artı, sınırlar, artı yüzdeleri, satış çarpanı |
| `kostumler.yaml` | Süreli kostüm seti (Warie): parçalar, seçilebilen bonuslar, kaç gün sürdüğü |
| `magaza.yaml` | Gerçek parayla satılan paketler (Google Play ürün kimliği ve yüklenen miktar), mağaza açık mı |
| `klanlar.yaml` | Klan (lonca): kurma şartları, roller, seviyeler ve üye yeri, günlük bağış kademeleri, klan dükkânı |
| `setler.yaml` | Temel, Kahraman, Efsane unique setlerinin parçaları ve 2-5 parça bonusları |
| `basarimlar.yaml` | Başarımlar (adım, puan, unvan) ve oyuncu hareketleri (selam, alkış, zafer) |
| `mevsim.yaml` | Mevsim etkinliği (Yılbaşı): tarihler, kar yağan haritalar, havai fişek saatleri, hediye mektubu. `acik: false` hepsini kapatır |

İçerik planı (kurgu belgesi 13. bölüm): kademe eşyaları, takılar, Bölge 1-4 canavarları ve nadir
eşyaları `scripts/icerik_uret.py` ile üretildi. Üretilen satırlar dosyaların sonunda
`# >>> icerik_uret` ile `# <<< icerik_uret` arasında durur ve elle değiştirilebilir. Betiği yeniden
çalıştırmak bu blokları baştan yazar (elle yapılan değişiklikler gider), o yüzden yalnızca yeni
aşamaları üretirken kullan.
