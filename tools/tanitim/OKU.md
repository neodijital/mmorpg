# Tanıtım videoları

Oyunun kendi haritaları, karakterleri, yaratıkları ve efektleriyle sinematik reklam videosu üretir. Üç video tanımlı: `dunya` (15 sn, bölgeler), `savas` (15 sn, sınıflar ve ejderha), `ana` (30 sn). Hepsi 1920×1080, 30 kare/sn.

1. **Çekim** (`client-godot/Scripts/Dev/TanitimCekimi.cs` araçlar, `TanitimSahneleri.cs` 16 sahne). Sunucu gerekmez; oyun verisi `user://dunya_verisi.bin` önbelleğinden okunur.

   ```
   godot --path client-godot --fixed-fps 30 --resolution 1920x1080 -- --oto-test --tanitim --cikti=/tmp/kareler --msaa --cekim=ejder,parti
   ```

   `--onizle=N` her N karede bir çizer (kadraj denemesi, küçük çözünürlükle birkaç saniye). `--cekim` verilmezse hepsi çekilir. Farklı haritaların sahnelerini ayrı süreçlerde çek: aynı süreçte önceki bölgenin sis rengi uzak dağlarda bir iki saniye kalıyor. Ekran kartı olmayan bulutta 16 sahne yaklaşık 40 dakika sürer.
   Her sahnenin klasöründe `k_00000.jpg…` ve seslerin anlarını tutan `sesler.csv` (saniye, ad, güç) oluşur.

2. **Kurgu** (`kurgu.py`): kesmeler, yazılar, kapanış kartı ve ses. Sahne sırası, süreler, yazılar ve slogan dosyanın başındaki `VIDEO` tablosunda.

   ```
   pip install numpy scipy pillow     # ffmpeg de gerekir
   python3 tools/tanitim/kurgu.py /tmp/kareler /tmp/cikti dunya savas ana
   python3 tools/tanitim/kurgu.py /tmp/kareler /tmp/cikti ana --kare=2,18.5,28   # yalnız o saniyelerin kareleri
   ```

3. **Ses** (`ses.py`): müzik ve bütün efektler kodla üretilir, hazır kayıt yoktur; reklamda telif sorunu çıkmaz.

Yazı tipi: `font/Cinzel.ttf` (The Cinzel Project Authors, SIL Open Font License 1.1, `font/OFL.txt`). Küçük harf `i` noktasız çizildiği için bütün yazılar büyük harfe çevrilir.

Videolar depoya konmaz.

Çekimde yürüyen Tripo yaratıklarının klibindeki ileri kayma `TanitimCekimi.YerindeYuru` ile çıkarılır; oyunun kendisi (MonsterView) bunu yapmıyor.
