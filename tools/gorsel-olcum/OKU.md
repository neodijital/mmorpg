# Görsel ölçüm

Görsel iyileştirmelerden önce ve sonra aynı yerlerin ekran görüntüsünü ve kare hızını ölçmek için.
Kod: `client-godot/Scripts/Dev/GorselOlcum.cs` (`--oto-test --gorsel-olcum`). Bu klasör APK'ya girmez.

## Çalıştırma

Sunucular açıkken (oyun normal girer, yeni bir test hesabı ve karakteri açar):

```powershell
C:\Godot\Godot_v4.8-stable_mono_win64_console.exe --path C:\oyun\client-godot -- --oto-test --gorsel-olcum --sunucu=127.0.0.1 --cikti=C:\olcum\once
```

Seçenekler:

| Seçenek | Ne yapar |
|---|---|
| `--cikti=KLASÖR` | görüntüler ve `olcum.csv` buraya |
| `--kademe=pil,dengeli,yuksek` | hangi kalite kademeleri (varsayılan üçü) |
| `--bolge=cayirlar,orman,bataklik,kanyon,kul` | hangi bölgeler (varsayılan hepsi) |
| `--kamera=arka` | karakterin arkasındaki varsayılan kamera (12 derece, 5,5 m); verilmezse yukarıdan (45 derece, 15 m) |
| `--sure=10` | her noktada kaç saniye ölçülür |
| `--kilitsiz` | FPS sınırı (30/60) ve dikey eşitleme kapalı: bilgisayarda kademeler arasındaki farkı görmek için |
| `--noktalar=DOSYA` | başka bir nokta dosyası (varsayılan bu klasördeki `noktalar.json`) |

Akış: istenen bölgelerin arazisi kurulana kadar bekler; arayüz, kendi karakterin ve diğer varlıklar (oyuncular,
canavarlar, NPC'ler) gizlenir; kamera görünmez bir işaretçiye bağlanıp noktadan noktaya taşınır (yukarıdan bakış,
45 derece, 15 m; `--kamera=arka` ile oyunun varsayılanı). Işık, sis ve gökyüzü ölçülen noktanın bölgesinin paletidir. Her noktada 2 sn bekler, ekran
görüntüsünü alır, sonra `--sure` saniye kare kare ölçer. Bitince kamera, görünürlük, kalite ayarın ve dikey eşitleme
eski haline döner (kalite ayarı ölçüm boyunca dosyaya hiç yazılmaz).

Süre: 3 kademe × 15 nokta × (~3 sn + `--sure`) ≈ 10 dk, artı oyuna giriş ve haritaların kurulması.

## Çıktı

- `<kademe>_<bolge>_<nokta>.png` (ör. `dengeli_orman_yol.png`)
- `olcum.csv`: her noktadan sonra yeniden yazılır, yarıda kesilirse eldekiler kalır. Sütunlar:
  `kademe, bolge, nokta, harita_x, harita_z, yon, kaydirildi` (1: nokta yürünemez yerdeydi, kaydırıldı),
  `kare_sayisi, ort_fps, en_dusuk_fps` (en uzun kareden), `yuzde1_dusuk_fps` (en yavaş %1 karenin ortalamasından),
  `ort_kare_ms, en_uzun_kare_ms, cizim_cagrisi, ucgen, nesne` (karede ortalama), `golge_cizim, golge_ucgen` (bunların güneş gölgesine giden payı), `cozunurluk, olcek_3d, fps_siniri, goruntu, buyutme` (3B görüntünün ekrana büyütülme yöntemi: `bilinear`, `bilinear+keskin` ya da Forward+'ta `fsr`).

## Karşılaştırma

```powershell
python tools\gorsel-olcum\karsilastir.py C:\olcum\once C:\olcum\sonra -o C:\olcum\fark.html --ad1 "0.66.0" --ad2 "yeni gölge"
```

Ek paket istemez. Sayfada kademe ortalamaları ve her nokta için iki görüntü yan yana, altında değerler ve fark
(yeşil iyileşme, kırmızı kötüleşme). Görüntüler göreli yolla bağlanır.

## Noktalar (`noktalar.json`)

Her bölgede üç nokta: giriş, yolun ortası, yoldan uzakta doğanın içi. Çayırlar'da: doğuş noktası (kale meydanı),
kalenin doğu kapısının dışı, kalenin güneydoğusundaki çayır. `x, z` haritanın kendi koordinatı (0..1024,
`server/data/haritalar.yaml` gibi), `yon` kameranın Yaw'ı (0: kamera güneyde, kuzeye bakar; 270: batıda, doğuya bakar).
Yürünemeyen yere düşen nokta, 2 m adımlı halkalarda her halkada 0°'den 15°'lik adımlarla aranan ilk yürünebilir yere
kaydırılır ve günlüğe `[OLCUM] kaydırıldı:` diye yazılır (hep aynı sonuç). Önce/sonra ölçümleri arasında noktaları
değiştirme.
