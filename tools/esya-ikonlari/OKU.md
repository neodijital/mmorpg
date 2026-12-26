# Eşya ikonu üretici

Her eşyanın çanta/sandık/tüccar/pazar ikonu `client-godot/Esya/Ikon/<eşya kodu>.png` dosyasıdır (128×128, şeffaf).
Bu dosyalar elle çizilmedi: [game-icons.net](https://game-icons.net)'in tek renkli SVG çizimleri bu araçla
eşyanın rengine boyanıp gölgelendirildi. Lisans ve yazarlar: `client-godot/Esya/KAYNAKLAR.md` (araç kendisi yazar).

## Yeni eşya eklediğinde

1. `server/data/esyalar.yaml`'a eşyayı ekle (renk alanı ikonun rengi olur).
2. `esleme.yaml`'a bir satır ekle: `yeni_kod: { ikon: lorc/broadsword }`. İkon adlarını https://game-icons.net'te
   ara; sayfa adresindeki `yazar/ad` kısmını yaz. İstersen `renk:` (eşyanın rengini ezer) ve köşeye küçük bir
   `rozet:` + `rozet_renk:` ver.
3. Çalıştır (Linux/WSL/Mac; Windows'ta da Node + Python kuruluysa çalışır):
   ```
   git clone --depth 1 https://github.com/game-icons/icons /tmp/game-icons
   pip install pyyaml pillow && npm i -g playwright && npx playwright install chromium
   python3 tools/esya-ikonlari/uret.py /tmp/game-icons
   ```
4. Godot'yu bir kez açınca yeni PNG'leri içe aktarır. İkonu olmayan eşya eskisi gibi renkli kutu + adla görünür.

Değerli taşlı takılar (`yakut_`, `zumrut_`, `safir_`, `kehribar_` + `altin`/`platin`) rozetlerini `esleme.yaml`'ın
başındaki `gruplar` kısmından kendiliğinden alır. Sınıf takı setlerine (`alp_`, `akinci_`, `kam_`, `otaci_`) 0.132.0'dan
beri rozet gömülmez: giyebilecek sınıfın simgesini çanta kutusu kendisi çizer.

Yalnız birkaç eşyayı yeniden çizmek için: `python3 tools/esya-ikonlari/uret.py /tmp/game-icons --sadece=kod1,kod2`.

## Kutu zemini (0.132.0)

İkonlar zeminsiz (şeffaf) çizilir; kutunun zemin rengini ve çerçevesini oyun çizer (`ItemSlot`, `GameDB.GradeOf`):
derece `server/data/esyalar.yaml` → `derece:` (gumus zeminsiz, altin yeşil, mithril mor) ya da unique setin kademesi
(Valor turkuaz, Titan kızıl + köşe perçinleri, Dragonlord altın + süslü köşeler). Derecesiz nadir eşya mavi, derecesiz
unique turuncu zemin alır. İkona renkli arka plan koyma: kademe rengiyle çakışır.

## 3B modeli olan silahlar (0.81.0)

Modeli olan silahın (`esyalar.yaml` → `model:`, yer tutucu yay `yay_yer_tutucu` hariç) ikonu sembolden değil, kendi 3B
modelinden çizilir: `godot --path client-godot -- --oto-test --silah-ikon [--sadece=model1,model2]` (128 px, şeffaf, köşegene
oturur, kutusu ikonun en az %80'i, ince koyu dış çizgi; nadirlik çerçevesini çanta yuvası çiziyor). `uret.py` bu eşyaları her
zaman atlar ve `esleme.yaml`'da satırları yoktur. Yalnız `KAYNAKLAR.md`'yi (atıf tablosu) yeniden yazmak için:
`python3 tools/esya-ikonlari/uret.py --kaynaklar` (game-icons klasörü gerekmez).

## 3B modeli olan zırh, miğfer, eldiven, çizme (0.130.0)

Giyim modeli olan zırh/kask/eldiven/çizmenin ikonu da modelinden çizilir (Yavuz isteği, 21.12.2026):
`godot --path client-godot -- --oto-test --zirh-ikon [--sadece=kod_veya_model,...] [--ikon-dizini=/tmp/deneme]`.
Silahla aynı kurallar (512→128 px, şeffaf, nadirlik zemini yok, 1 px koyu çizgi). Eşyanın ilk sınıfının **insan** modeli
kullanılır. Tam karakter zırhında (iskeletli tek parça) bölgeler ayrı kadrajlanır: zırh = başsız gövde, göğüs/omuz
kadrajı (önden hafif dönük); miğfer = omuzların üstü (baş, boyun); eldiven = sağ el + bilekten itibaren önkolun alt kısmı (elin
dışından); çizme = tek (sağ) çizme diz hizasına kadar, yakın kadraj, burnu sağa (cübbe/etek ucu alınmaz). 0.131.1: Yavuz
çıplak el ve uzak çizme kadrajını beğenmedi, eldiven bilekten, çizme dize kadar yapıldı. 0.132.1 (Yavuz: "her eldiven başka
açıda, kaskta yüz var, cübbelerde kollar açık"): eldiven karakterin önüne göre değil elin kendi eksenine göre döner (bilek →
el ekseni ekranda yukarı, 20° sağa yatık; elin sırtı kameraya, 30° yandan), böylece bütün eldivenler aynı açıda; miğfer
bölgesinde ten rengi üçgenler (yüz) çizilmez, yüze bitişik dudak/göz/gölge üçgenleri de gevşek ölçüyle üç halka
temizlenir (0.132.2; ilk denemedeki karartmayı Yavuz beğenmedi); eldiven ikonu sağ eldiven ve aynadaki sol eldivenden,
bileğe yakın yerden çapraz (X), üstten görünür; eldiveni modellenmemiş çıplak el ve parmaklar ince siyah eldivenle
kaplı çizilir (0.132.2, Yavuz); zırh ikonuna önkol ve el alınmaz (T/A pozu farkı kalmasın). Bölge sınırında kopup kalan küçük parçalar (bölgenin %4'ünden küçük) çizilmez.
Unique setlerin (Valor/Titan/Dragonlord) miğferi ayrı modeldir (`kask_<set>_<sınıf>.glb`), o çizilir. Bazı cübbeli
modellerde el çıplak: eldiven ikonu da çıplak el görünür (oyunda da öyle). `uret.py` bu eşyaları atlar.

## Süreli binek ve yardımcı (0.301.0)

Mağazadaki 30 günlük at, kartal ve perinin ikonu (7 ve 15 günlükler de bunu kullanır) oyundaki 3B modelinden çizilir: `godot --path client-godot -- --oto-test --sureli-ikon`.
Yeni bir süreli eşyada modeli ve kadrajı `Scripts/Dev/MagazaTest.cs` → `SureliIkon` listesine ekle.

## İksirler (0.158.0)

Can ve Mana iksirlerinin ikonu Yavuz'un dört Tripo şişe modelinden çizilir (küçük, orta, büyük, dev). Aynı şişe can için
kırmızı, mana için mavi sıvıyla boyanır; mantar, deri bağ ve metal süs kendi renginde kalır. Oyunda 3B şişe yoktur, yalnız
ikondur. Yeniden çizmek için (modeller proje dosyalarında `iksir/` klasöründe, depoda değil):
```
npm i --prefix /tmp/iksir three@0.170
node tools/esya-ikonlari/iksir_ciz.js <modeller klasörü> /tmp/iksir/node_modules/three [deneme çıktısı]
```
Açı (`yaw`) ve boyanacak renk aralığı (`sivi`) dosyanın başındaki `BOYLAR` tablosunda, iki sıvı rengi `RENKLER`'de.
`uret.py` iksirleri atlar, `esleme.yaml`'da satırları yoktur.

## Scroll'lar ve Koruma Tılsımı (0.160.0)

Beş `parsomen`, beş `sc` ve `koruma_tilsimi` ikonu dört Tripo modelinden (kurdeleli rulo, sekiz kollu tılsım,
scroll tutan zırhlı el, açık ferman) çizilir:
```
node tools/esya-ikonlari/scroll_ciz.js <modeller> /tmp/iksir/node_modules/three [deneme çıktısı] [kod1,kod2]
```
`<modeller>` içinde `scroll.glb`, `tilsim.glb`, `el.glb` ve `ferman.glb` olmalı (proje dosyalarında `scroll/`, depoda değil). Kurdele rengi sınıfı
gösterir: Low yeşil, Middle mavi, High mor, Superior altın; sınıf yükseldikçe ışıma ve şimşek artar. Accessory Scroll'da taşlı yüzük durur. Arkadaki
yarı saydam ışıma kutunun zemin rengini kapatmaz. Renk ve güç `IKONLAR` tablosundadır.

Buff scroll'ları (SC) 0.162.0'dan beri bilerek başka tasarımdadır (Yavuz: yükseltme scroll'larına benzemesin): çerçeveli,
renkli zeminli kare. Atak turuncu zeminde scroll tutan zırhlı yumruk, Defans mavi zeminde kalkan mühürlü açık ferman, Can
yeşil zeminde kalp mühürlü ferman; düello sürümlerinin çerçevesi ve mührü gümüştür. SC'lerin derecesi olmadığı için zemin
kutu rengiyle çakışmaz.

## Modeli olmayan zırh, miğfer, eldiven, çizme (0.132.4)

Yavuz (21.12.2026): düz simgeli "basit eşya" grubu kalmasın. Kendi modeli olmayan 53 giyim eşyasının ikonu da 3B çizilir:
`esleme.yaml` → `model_ikonu:` bölümünde her eşya için `taban` (Giyim/ set eki: `kara_plaka` Savaşçı Gümüş, `cevik_plaka`
Çevik Gümüş, `buyucu_deri` Büyücü Gümüş, `saglikci_pullu` Sağlıkçı Gümüş; `altin`, `mithril` da olur), `sinif` (o setin
hangi sınıf modeli) ve `renk` yazılır. `--zirh-ikon` bu modeli aynı kurallarla çizer, açık gri gümüş dokuyu rengin 1,5 katı
açılmışıyla çarpar (Stil.Uygula tint). Yalnız ikondur, karakterde görünmez (eşyanın `model:` alanı yok). Büyücü/Sağlıkçı
Gümüş setinde eldiven modeli olmadığından eldivenler Savaşçı ya da Çevik tabanını kullanır. Demir için koyu gri
(`#5c5c66`), yoksa gümüşle aynı görünür. Yaylar hâlâ düz simgedir: yalnız Valor/Titan/Dragonlord yayının modeli var.
