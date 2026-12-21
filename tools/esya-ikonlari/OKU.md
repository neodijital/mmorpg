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

Değerli taşlı takılar (`yakut_`, `zumrut_`, `safir_`, `kehribar_` + `altin`/`platin`) ve sınıf takı setleri
(`alp_`, `akinci_`, `kam_`, `otaci_`) rozetlerini `esleme.yaml`'ın başındaki `gruplar` kısmından kendiliğinden alır.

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
dışından); çizme = tek (sağ) çizme diz hizasına kadar, yakın kadraj, burnu sağa (cübbe/etek ucu alınmaz). 0.130.1: Yavuz
çıplak el ve uzak çizme kadrajını beğenmedi, eldiven bilekten, çizme dize kadar yapıldı. Bölge sınırında kopup kalan küçük parçalar (bölgenin %4'ünden küçük) çizilmez.
Unique setlerin (Valor/Titan/Dragonlord) miğferi ayrı modeldir (`kask_<set>_<sınıf>.glb`), o çizilir. Bazı cübbeli
modellerde el çıplak: eldiven ikonu da çıplak el görünür (oyunda da öyle). `uret.py` bu eşyaları atlar.
