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
