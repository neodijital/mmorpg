# Mobil MMORPG — sunucu ve istemci ağ kodu

Bu depo iki parçadan oluşur:

| Klasör | Ne var |
|---|---|
| `server/` | Go ile yazılmış **login sunucusu**, **oyun sunucusu** ve **bot (yük testi) aracı** |
| `client-godot/` | Godot 4.8 (C#) mobil istemci: giriş/karakter ekranları, joystick, sohbet, dövüş, çanta, tüccar, pazar |
| `client-unity/` | Eski Unity denemesi (kullanılmıyor) |

Tamamı sıfırdan yazılmıştır; başka bir oyuna ait isim, kod veya içerik yoktur.

---

## 1. Ne hazır? (Yol haritası 1–4. aşamalar)

- **Login sunucusu (port 7000):** kayıt, giriş (şifreler bcrypt ile saklanır), karakter listesi,
  karakter oluşturma (hesap başı 3), karakter seçince oyun sunucusuna tek kullanımlık jetonla yönlendirme.
  Kaba kuvvet girişlerine karşı IP başına ve hesap başına deneme sınırı var (hesabın sahibi son girdiği adresten ve
  "bu cihazda açık kal" anahtarıyla her zaman girer). 123456 gibi kolay şifreyle hesap açılmaz. Adlar tek alfabeden
  olur; GM karakterinin adını ve benzerlerini başkası alamaz. Bir adresten açılabilecek bağlantı sayısı sınırlıdır
  (`max_connections_per_ip`).
- **Oyun sunucusu (port 7100):** tek harita (1024×1024 m), saniyede 10 güncelleme (ayarlanabilir),
  harita 32 m'lik karelere bölünür ve her oyuncu sadece çevresindekileri görür (AOI).
  Hareket sunucuda doğrulanır (hız hilesi / ışınlanma reddedilir; uzun vadede kimse kendi hızının 1,05 katını aşamaz),
  davet ve sorgu yağmuru oyuncu başına sınırlıdır (`internal/game/istek.go`), yakın/genel/fısıltı sohbet,
  oyuncu verisi düzenli olarak ve çıkışta veritabanına yazılır.
- **Mobil için yeniden bağlanma:** bağlantı koparsa karakter 30 sn oyunda bekler; istemci
  "devam jetonu" ile geri bağlanır ve kaldığı yerden devam eder. Aynı hesapla ikinci cihazdan
  girilirse eski bağlantı atılır.
- **Bot aracı:** gerçek istemci gibi kayıt olur, girer, dolaşır, sohbet eder, bağlantısını koparıp
  geri gelir. Test: 300 bot aynı bölgede, 0 hata, tüm yeniden bağlanmalar başarılı.
- **Veritabanı:** PostgreSQL şeması (hesaplar, karakterler) sunucu ilk açıldığında otomatik kurulur.
- **Godot istemcisi (2. aşama):** giriş, kayıt, karakter seçme/oluşturma ekranları, ekran joystick'i,
  kamera döndürme/yakınlaştırma, sohbet (yakın/genel/fısıltı), isim etiketleri ve konuşma balonları,
  otomatik yeniden bağlanma. Karakter modeli/animasyonu dosyayı klasöre koyarak eklenir.
- **Dövüş (3. aşama):** canavarlar ve yapay zekâları (dolaşma, saldırganlık, kovalama, geri dönme), dokunarak hedef seçme
  (dokunmak yalnız seçer; saldırı Saldır butonu ya da bir skill ile başlar), otomatik saldırı, sınıf başına 3 skill, HP/MP ve yenilenme, kritik/ıska, ölüm ve şehirde dirilme, XP ve seviye (60),
  stat puanları, günde belirli sayıda rastgele saatte çıkan bosslar ve duyuruları. Hesapların hepsi sunucuda.
- **Ekonomi (4. aşama):** Gold, canavardan düşen ve sadece kesenin açabildiği sandıklar (Gold + eşya, küçük şansla nadir eşya),
  çanta (30 yuva) ve takılı eşyalar (silah, zırh, kask, eldiven, çizme, 2 yüzük, 2 küpe, kemer, kolye),
  şehirdeki Tüccar (iksir/eşya al-sat) ve oyuncular arası merkezi Pazar (ilan ver, ara, satın al; ilan ücretsiz, satışta %5 vergi;
  satıcı çevrimdışıyken satılırsa Gold'u sonraki girişte gelir).
- **Arazi ve kale (0.10.0):** haritalarda tepeler, kenarları çeviren dağlar, iç dağlar, yaylalar/uçurumlar (Kanyon) ve
  çukurlar (Bataklık). Yükseklik ve "yürünemez" yerler sunucuda ve istemcide aynı formülle hesaplanır
  (`server/internal/terrain`, `client-godot/Scripts/World/Terrain.cs`); sunucu dik yamaçlara, uçurumlara ve surlara yürümeye
  izin vermez. Ayarlar `haritalar.yaml → arazi`. Şehir 128 m'lik bir kaleyle çevrili (dört kapı, kuleler; `genel.yaml → sehir.sur`),
  modeller Kenney Castle Kit (CC0). Canavarlar geniş bölgelere seyrek dağılır, doğarken birbirine 7 m'den yaklaşmaz.
- **Ortak banka, dönüş noktası, çanta düzeni (0.14.0):** şehirdeki Bankacı'da hesabın ortak bankası (60 yuva,
  `genel.yaml → envanter.banka_yuva_sayisi`); hesaptaki üç karakter de aynı eşyaları görür. Bankaya koyma/alma karakterle
  aynı veritabanı işleminde yazılır (eşya çoğalmaz, kaybolmaz). Ölünce ve "Dönüş" tuşunda oyuncu şehre değil, bulunduğu
  haritanın girişine gider (şehrin haritasındaysa şehir meydanına). Çantada ve bankada eşyaya basılı tutup sürükleyerek
  yeri değiştirilir, aynı eşyanın yığınları birleşir; eşya takılı eşya yuvasına sürüklenirse takılır.
- **Başlangıç şehri ve pazar meydanı (0.13.0):** şehrin adı **Aurelia**. Pazar menüden her yerden açılır; ilanı olan her oyuncunun
  şehrin ortasındaki pazar meydanında (**Agora**) kendi sınıfının karakteriyle bir tezgâhı durur, oyuncu oyundan çıksa da kalır
  (Rise Online'daki pazar karakterleri gibi). Tezgâha dokununca satıcının malları açılır, satıcıya fısıldanır; satıcı tezgâhına
  tabela asar ("Ucuz iksir!"). Sohbette **Pazar** kanalı var; değerli mallar (nadir, unique, +5 ve üstü) konunca ve satılınca orada
  duyurulur. Meydandaki tellal **Cassius** ara ara gerçek tezgâhları ve malları seslenir. Eski Pazarcı'nın yerinde hazinedar **Midas** durur:
  kutular/ödüller orada açılır. NPC isimleri yurt dışına uygun olsun diye mitoloji, Roma, Bizans ve ortaçağdan
  (Hermes, Hephaistos, Theodora, Crassus, Silvanus, Charon, Ptolemaios); ne iş yaptıkları isimlerinin altındaki unvanda yazar.
  Ayarlar `genel.yaml → sehir` ve `pazar.alan`.
- **Kutu açma ve yükseltme efekti (0.28.0):** kutular yalnız şehirdeki Hazinedar **Midas**'ta açılır (çantada "Aç" yok,
  sunucu da Hazinedar'dan uzakta açmaz). Açınca ve Demirci'de yükseltince sonuç hemen çıkmaz: ~1,6 sn'lik efekt oynar
  (Meshy sandığı titreyip ışık toplar / çekiç örse üç kez iner), sonra parlamayla sonuç kartı açılır (nadir çıkarsa "NADİR!",
  yükseltmede "+N" veya alevler içinde "YANDI"). Sonucu ele veren sohbet satırı ve duyurular da sunucuda aynı süre geciktirilir
  (`server/internal/game/delayed.go`). Efekt: `client-godot/Scripts/UI/RevealFx.cs`; sunucusuz önizleme `--oto-test --efekt`.
- **Bölge tüccarları ve eşya bilgi kartı (0.12.0):** Orman, Bataklık ve Kanyon'da ışınlanınca hemen yanında bir gezgin tüccar
  durur; iksir satar, eşya alır (`haritalar.yaml → tuccar`, `mallar` ile ne satacağı seçilir). Tüccar penceresi türlere göre
  sekmeli ve ikonlu; her eşyaya dokununca bilgi kartı açılır: saldırı, defans, ek özellikler, gereken stat/sınıf (karşılanmıyorsa
  kırmızı), takılı olanla karşılaştırma ve fiyat. Aynı kart çantada ve pazarda da görünür.
- **Karakter modelleri (0.15.0):** dört sınıfın insan ve elf için animasyonlu 3D modeli (Quaternius RPG Characters, CC0).
  Elfler ince ve uzun, sivri kulaklı, kendi renkleriyle; saldırı, büyü, vurulma ve ölüm animasyonları dövüşe bağlı.
  Ayrıntı: [client-godot/README.md](client-godot/README.md) bölüm 4.
- **Harita görevleri (0.49.0):** günlük görevlerin yanında her haritanın tek seferlik görev zinciri
  (`gorevler.yaml → harita_gorevleri`): Aurelia turu (Kâhya, Tüccar, Demirci, Hazinedar, Bankacı, Agora, geçit taşı),
  Agora (eski adı Çayırlar), Fısıldayan Orman, Sisli Bataklık, Kızıl Kanyon, Kül Dağları'nın dört kuşağı ve Savaş Ovası; toplam 95 görev.
  Görevler bölüm içinde sırayla açılır, seviyesi yetmeyen görev kilitli görünür. Türleri: canavar kes, NPC'ye / pazar
  meydanına / geçit taşına git, haritaya var. Bitince ödül (XP, bazen biraz Gold) Kâhya'ya gitmeden hemen verilir.
  Görevlerin hepsini yapan oyuncu Kara Cam bölümünün sonunda 50. seviyeye ulaşır, sonrakiler ~57'ye taşır, 60 kasılır
  (`server/internal/game/mapquest_test.go` bunu sınar; ödül hesabı `tools/gorev-dengesi/denge.py`).
  İstemcide: Menü → Görevler'de **Harita Görevleri** sekmesi, küçük haritanın solunda sıradaki görevi gösteren takipçi
  (dokununca pencere açılır), haritada gidilecek yer ve kesilecek canavarın bölgeleri altın **!** ile işaretli.
- **Görevler menüde:** Menü → **Görevler** penceresi günlük görevleri her yerden gösterir: hangi canavardan kaç tane
  kesildi, kaç tane kaldı (ilerleme çubuğuyla), canavar hangi bölgede ve hangi seviyede doğuyor, ödül ne. Sayaç her kesişte
  canlı güncellenir. Menüdeki Görevler kutucuğunda "1/3" (teslim edilen/toplam) ya da "2 hazır" rozeti, teslime hazır görev
  varsa Menü butonunda kırmızı nokta durur. Ödül yine Kâhya'dan alınır; Kâhya'nın yanındaysan pencerede "Teslim Et" çıkar
  (`client-godot/Scripts/UI/QuestLogWindow.cs`).
- **Aurelia'nın adası (0.23.0):** şehrin haritası (Çayırlar) artık Meshy'de yapılmış bir uçan ada: ortasında karlı dağ, göller,
  şelaleler, kenarları boşluğa açılan uçurumlar, altında bulut denizi. Şehir (560, 640) dağın güney eteğinde, NPC'ler, Agora ve geçitler
  içinde; canavar bölgeleri adanın çayırlarında (zayıflar şehre yakın, güçlüler dağın kuzeyinde). Arazi formülden değil hazır yükseklik
  haritasından gelir (`haritalar.yaml → arazi.yukseklik_haritasi`, `server/data/arazi/aurelia.ada`, istemcide aynı dosya). Yeni karakterler
  genel.yaml'daki şehirde doğar. Hazırlama: [tools/meshy/OKU.md](tools/meshy/OKU.md) → "Ada haritası".
- **Gerçekçi zemin ve şehir (0.24.0):** adanın zemini artık Meshy'nin tek bulanık dokusundan değil gerçek dokulardan: Meshy dokusu yalnız
  "hangi yer çimen, toprak, kaya, kar, göl" haritası olarak okunur, yakındaki ayrıntı dünya koordinatıyla döşenen CC0 çimen, toprak, kaya,
  kar dokularından ve normal haritalarından gelir; dik yamaçlar kaya, göller gökyüzünü yansıtan su (`client-godot/Doga/ada.gdshader`).
  Modelin köşeli üçgenleri açılışta yumuşatılır. Surların içi baştan sona taş döşeli: halka halka döşenmiş meydan, ortada sekiz köşeli yıldız,
  pirinç şeritler, kapılara giden büyük taşlı caddeler, sur diplerinde çimen (`Doga/sehir.gdshader`). Kale gerçek taş duvar dokusuyla
  kaplı (`Kale/sur.gdshader`). Gökyüzü/ışık/sis yeniden ayarlandı (sis rengi ufukla aynı, sıcak güneş, ACES ton eşleme); telefon için
  SSAO/SSR/glow yok. Zemin dokularına mipmap eklendi (uzakta titreme yok). Doku kaynakları: `client-godot/Doga/KAYNAKLAR.md`.
  Şehrin içinde Meshy'de yapılmış 24 ev (beş çeşit: iki katlı ev, Roma evi, dar taş ev, tenteli dükkân, han), meydanda iki mermer
  çeşme, kuzey kapısında iki heykel; sunucu bunların yerini surlar gibi yürünemez yapar (`arazi.go → CityBuildings`, istemcide
  `CityBuildings.cs`, aynı formül).
- **Özel silahlar (0.27.0):** her sınıfa 4 özel silah: 2'si sadece bosslardan (Yılan Kraliçesi, Kiklop), 2'si sadece Gümüş/Altın
  Kutu'dan çıkar; aynı seviyedeki normal silahtan ~%15-18 güçlü. Kırmızı, pembe, mavi, yeşil, bordo tonlarda; elde Meshy'de
  üretilmiş kılıç, hançer, asa, topuz modeli o renkte parlar (`client-godot/Silahlar/`). `esyalar.yaml`'da `kaynak: boss|kutu`
  yazan eşya başka yerden düşürülürse sunucu açılmaz. Karakterin elindeki silah artık kuşanılan silaha göre değişir
  (diğer oyuncular da görür); modeli olmayan normal silah, sınıfın kendi silahını kendi rengine boyar.
- **Parti (0.29.0):** aynı ırktan (İnsanlar ya da Elfler) en fazla 8 oyuncu parti kurar. Davet Menü → Parti'den isimle ya da
  oyuncuyu seçip hedef kutusundaki "Partiye davet" ile yapılır; davet edilen Kabul / Reddet görür (30 sn). Sadece lider davet eder, üye çıkarır ve
  liderliği devreder; lider ayrılırsa liderlik sıradakine geçer, tek kişi kalınca parti dağılır, oyundan çıkan üye partiden düşer.
  Partideyken kesilen canavarın ödülü partinindir (üyelerin hasarı toplanır): **ganimet sandığa düşmez, eşyalar sırayla üyelerin
  çantasına girer** (1. eşya sıradaki üyeye, 2. eşya ondan sonrakine...; çantası dolu ya da uzakta olan atlanır, kimsede yer yoksa
  sandık düşer). XP ve Gold canavara 60 m yakındaki üyelere bölünür, kalabalık parti üye başına %10 fazla XP alır. HUD'da üyelerin
  can/mana listesi (★ lider, ◆ sıradaki ganimet; satıra dokununca üye hedef alınır), sohbette **Parti** kanalı (`/pt mesaj`).
  Ayarlar `genel.yaml → parti`. Deneme: `bot -n 3 -irk 1 -parti <isim>` botları o oyuncuyla parti kurar ve peşinden gider.
- **Binekler (0.31.0):** Doru At (yürüme hızının 1,6 katı) ve Koşucu Kartal (1,5 katı; 16.12.2026'ya dek Savaş Ayısı). Süreli binek eşyası (7, 15,
  30 gün) Gümüş/Altın Kutu'dan çıkar ya da mağazadan alınır, çantada "Kullan" denince süresi başlar (0.301.0; önce mühürle kalıcı öğreniliyordu). Menü → Binek'ten ya da yetenek yuvasına konup skill gibi basılarak
  binilir, aynı tuşla inilir. Saldırınca, skill kullanınca ya da ölünce binekten inilir, hasar almak indirmez (0.302.0, Yavuz 26.12.2026); dövüşten 5 sn sonra binilir.
  Hız sunucuda denetlenir. Modeller Meshy'den; dört ayaklılar için iskelet ve yürüme/dörtnala/bekleme animasyonlarını
  `tools/meshy/binek.py` kurar, iki ayaklı kuşlar için `tools/meshy/binek_kus.py` (Meshy'nin rig API'si yalnız insan biçimlileri iskeletler). Binici eyere oturur (bacaklar kodla bükülür).
  Ayarlar `server/data/binekler.yaml`; yeni binek (ör. Anka kuşu) için oraya bir satır, `esyalar.yaml`'a mührü, `kutular.yaml`'a şansı.
- **Kızıl Kanyon'un kayaları (0.32.0):** eski basit, tek renkli kayaların yerine Meshy'nin kumtaşı modelleri ve onlardan türetilen
  yedi çeşit: katmanlı kumtaşı sütunu, sütunun üst kısmından kemer, inceltilmiş sivri kule, dikili taş (yatan kayraktan),
  cevherli kaya, basık kaya ve kayrak. Büyük parçalar rastgele saçılmaz: yaylaların uçurum dibine, kanyon duvarlarının eteğine, iç
  dağların eteğine ve düzlükte seyrek kule öbekleri halinde; düzlükte ara sıra küçük taş bahçeleri. Kod
  `client-godot/Scripts/World/RockFormations.cs`, modeller `client-godot/Doga/Bitki/Kit_Kizil*`, hazırlama
  [tools/meshy/OKU.md](tools/meshy/OKU.md) → "Kızıl Kanyon kayaları". Yürünebilirlik değişmedi (sunucunun arazisi).
- **Yeni ana harita ve kale (0.33.0):** Aurelia artık Meshy'de yapılmış bir vadinin ortasındaki çayırda; şehir Meshy'nin
  "Azure Citadel" kalesi (210 m, oval surlar, kuleler, mavi çatılı yapılar). Kalenin büyük şatosunun yerinde anıt ("Floating
  Celestial Temple") duruyor, merdiveni şehre bakıyor. Surlarda güney, batı ve doğu kapıları var (iki yanında kule).
  Agora (pazar meydanı) kalenin tam ortasındaki açık meydanda (aşağıda "Şehrin ortasında meydan"); doğudaki arsalarda Meshy evleri, dükkân ve han. NPC'ler yan yana
  değil, kalenin farklı köşelerinde: Midas anıtın merdiveninde, Hermes dükkânın önünde, Hephaistos güneyde demirhanede,
  Crassus güneydoğuda banka binasının önünde, Ares güney kapısının yanındaki çadırda, Theodora çeşmeli binanın güneyinde, Cassius Agora'nın başında. Oyuncu bir NPC'ye işlem mesafesinde yaklaşınca NPC'nin
  üstünde büyük bir **"Aç"** düğmesi çıkar (`Scripts/UI/NpcPrompt.cs`); NPC'ye dokunmak gerekmez. Surlar ve binalar yükseklik
  haritasında yürünemez (`server/data/arazi/vadi.ada`). Canavar bölgeleri vadinin çayırlarına taşındı. Kurulum:
  [tools/meshy/OKU.md](tools/meshy/OKU.md) → "Kale ve ana harita".
- **Kül Dağları, seviye 34-60 (0.34.0):** son bölge (kurgu belgesi 14. bölüm). Şehirdeki geçit taşlarının en doğudakisi ve
  Kızıl Kanyon'un kuzey ucu buraya getirir; girişte tüccar Vulcanus. Güneyden kuzeye dört kuşak: Kül Etekleri (34-41), Kara Cam
  Sırtları (42-49), İblis Kapısı (50-55), Kor Zirvesi (55-60); her kuşağın ortasında bir elit, sonunda bir bölge bekçisi. 21 yeni
  canavar (+ İblis buraya taşındı), 4 elit, 4 bekçi, 3 dünya bossu (Kara Cam Kolosu günde 2, Lav Titanı ve Kül Ejderi günde 1).
  Eşyalar: Obsidyen, Rünlü, Ejderkemiği, Yıldız Çeliği, Kadim ve Göksel kademeleri (35-60), Mithril/Kadim/Göksel taşlı takılar,
  38 nadir eşya, Kahraman ve Efsane unique setleri (24'er), Dev Can / Büyük Mana / Dev Mana iksirleri, 6 günlük görev. Hepsi
  `server/scripts/icerik_uret.py` ile üretilir. İstemcide kül kaplı koyu zemin, kömürleşmiş ağaçlar ve çukurlarda parlayan lav
  gölleri (`Doga/zemin.gdshader` → `water_glow`, `Scripts/World/Nature.cs` → "kul" teması); lav şimdilik yalnız görüntüdür.
  Turu: `--oto-test --kul --isim=<GM karakter>`.
- **Oyuncular arası takas (0.35.0):** pazar kurmadan, yüz yüze eşya ve Gold değiş tokuşu. Bir oyuncuyu seçip hedef kutusundan
  **Takas**'a bas (ya da sohbete `/takas Ad` yaz); karşı tarafa istek gider, kabul edince ikisinde de takas penceresi açılır.
  Her biri çantasından eşya (yığının tamamı, 1 ya da 10 tane) ve Gold koyar, sonra **Kabul Ediyorum** der. Teklif her
  değiştiğinde iki tarafın kabulü de düşer (son anda eşya değiştirme kandırmacası olmaz); ikisi de kabul edince takas sunucuda
  tek seferde yapılır ve iki karakter aynı veritabanı işleminde yazılır (eşya çoğalmaz, kaybolmaz; vergi yok). Çantada yer
  yoksa ya da teklif edilen eşya çantada değiştiyse takas olmaz, pencere açık kalır. Ana şehirde ve geçitle gidilen bütün
  haritalarda, ırk fark etmeden yapılır; etkinlik haritalarında, ölüyken, 12 m'den uzakta olmaz. Uzaklaşan, ölen, bağlantısı
  kopan olursa takas kapanır, kimseden bir şey eksilmez. **Güven şartı (0.86.0):** 20. seviyenin altındaki karakter takas
  isteği gönderemez ve kabul edemez; toplam 10 saat oynamamış karakter takasa eşya koyabilir ama Gold koyamaz ve takasta
  Gold varsa kabul edemez (nedeni pencerede kırmızıyla yazar). Oyun süresi karakter başına `characters.play_seconds`'ta
  birikir (göç 0009). Bir tarafın verdiği Gold 1.000.000 ya da üstündeyse, veya nadir/unique ya da +7 ve üstü eşya geçiyorsa
  sunucu loguna `BÜYÜK TAKAS` satırı düşer (iki karakter, hesap yaşı, Gold, eşyalar). Ortak banka bu kurallara girmez.
  Takas için istemci 8 (0.86.0) gerekir. Ayarlar `genel.yaml → takas` (`mesafe`, `davet_suresi`, `en_fazla_esya`,
  `guven.en_az_seviye`, `guven.en_az_oyun_saati`, `buyuk_takas_gold`, `buyuk_takas_arti`). Kod:
  `server/internal/game/trade.go`, `client-godot/Scripts/UI/TradeWindow.cs`.
- **Arkadaşlar ve posta (0.89.0):** Menü → **Arkadaşlar**: en fazla 50 arkadaş. İstek yalnız çevrimiçi ve aynı ırktan
  oyuncuya gider (pencerede adı yazıp **İstek Gönder**, ya da oyuncuyu seçip hedef kutusundan **Arkadaş ekle**); karşı tarafa Kabul/Reddet
  paneli çıkar, 60 sn içinde cevaplanmazsa düşer (bekleyen istekler pencerede de görünür). Kabul edince ikisinin listesine de
  yazılır, **Çıkar** ikisinden de siler. Listede çevrimiçi noktası, seviye, sınıf ve harita (çevrimdışıysa son bilinen) görünür;
  satırdan **Fısılda**, **Parti** daveti, **Posta** ve **Engelle**. Arkadaş oyuna girince/çıkınca sohbete satır düşer.
  **Engelleme listesi** (en fazla 100, her ırktan, çevrimdışı oyuncu da adıyla engellenir): engellenen oyuncu sana fısıltı,
  parti daveti, takas isteği, arkadaşlık isteği ve posta gönderemez; ona yalnız "gönderilemedi" denir. Engellemek arkadaşlığı
  da siler. Menü → **Posta**: alıcı adıyla (çevrimdışı da olur, her ırka gider) konu (30 harf), mesaj (200 harf), en fazla 5 eşya
  yığını ve Gold gönderilir. Ücret 100 Gold + gönderilen Gold'un %1'i, oyundan silinir. Takas güven şartı postada da geçerli:
  20. seviyenin altındaki karakter ek (Gold/eşya) gönderemez ve ona ekli posta gönderilemez (yalnız yazı); 10 saat oynamamış
  karakter Gold gönderemez/alamaz. 1.000.000 Gold ya da nadir/unique/+7 eşya içeren posta loga `BÜYÜK POSTA` satırıyla düşer
  (bekletme yok). Posta her yerden okunur ve eki alınır (**Hepsini Al**, tek eşya ya da yalnız Gold); çantaya sığmayan ek
  postada kalır. Gönderme ve alma tek veritabanı işlemidir (gönderenin/alanın karakteri ve posta aynı işlemde yazılır; eşya
  çoğalmaz, kaybolmaz). Kutuda en fazla 50 posta olur. Alınmayan ekli posta 30 gün sonra göndericiye "İade" olarak döner (iade
  bir daha dönmez, süresi dolmaz); eksiz posta 30 günde silinir. Yeni posta gelince ekranda küçük bildirim çıkar, Menü
  butonunda okunmamış posta sayısı, menüdeki Posta kutucuğunda "N yeni" rozeti yanar (girişte de). Bütün postalar oyun
  sunucusunun belleğinde durur (açılışta yüklenir); arkadaşlar ve engeller girişte okunur. Tablolar `character_friends`,
  `character_blocks`, `mail` (göç 0011). İstemci 10 (0.89.0) gerekir; eskilere istek ve posta bildirimi gitmez, posta kutuda
  bekler. Ayarlar `genel.yaml → arkadas` (`en_fazla`, `davet_suresi`, `en_fazla_engel`) ve `posta` (`konu_harf`,
  `mesaj_harf`, `en_fazla_esya`, `ucret`, `ucret_yuzde`, `saklama_gun`, `kutu`). Kod: `server/internal/game/social.go`,
  `mail.go`, `server/internal/store/social.go`, `client-godot/Scripts/UI/SocialWindows.cs`. Deneme: `go test ./internal/game
  -run 'Mail|Friend|Block'`; veritabanı işlemi için boş bir veritabanıyla
  `MMO_TEST_DB=postgres://... go test ./internal/store/`; istemcide iki oyunculu uçtan uca deneme `--oto-test --sosyal
  --isim=Yavuz` (sunucu verisinde `gm.karakterler`'e Bora eklenmeli ve `takas.guven.en_az_oyun_saati: 0` olmalı).
- **Kendi renkli silah modelleri (0.36.0):** Meshy'de üretilen 24 yeni silah (8 asa, 5 kılıç, pala, 2 balta, 6 hançer,
  2 topuz) sınıfların silahlarına bağlandı: 26 eşya artık elde kendi 3B modeliyle görünür (Eğitim/Çelik silahları, Ork Kılıcı,
  Dağ Yaran Balta, Şövalye Kılıcı, Obsidyen, Kül Kesen, Göksel kademesi, Gece Hançerleri, Kara Cam, Mithril hançer/topuz,
  Kristal, Sarmaşık, İblis, Arkan, Alev Özü asaları, Magma Topuzu...). Bu modeller eski "ozel_*" modeller gibi eşyanın rengine
  boyanmaz, renkleri kendinden gelir (`Silahlar/silah.gdshader → tint_mix`); ikonları da modelden çizildi. Liste:
  [client-godot/Silahlar/KAYNAKLAR.md](client-godot/Silahlar/KAYNAKLAR.md). Görmek için `--oto-test --yeni-silahlar`.
- **Seçim halkası (0.37.0):** dokunarak seçilen canavarın, oyuncunun, NPC'nin, tezgâhın ya da sandığın ayağının altında
  yere yatık, hafifçe nabız atan bir halka çıkar; dışında yavaşça dönen üç yay var, seçilince küçük bir oturma hareketiyle belirir
  ve arazinin eğimine göre yatar. Renk hedefin ne olduğunu söyler: kırmızı düşman (canavar, düşman ırktan oyuncu), turuncu boss,
  yeşil parti arkadaşı, mavi dost oyuncu, altın NPC/tezgâh/sandık. NPC halkası 18 m uzaklaşınca kalkar.
  Kod: `SelectionRing` (`client-godot/Scripts/Entities/SelectionRing.cs`), `PlayerCombat.Mark`. Görmek için `--oto-test --halka`.
- **Takılmalar ve köprüler (0.38.0):** ana haritanın yürünebilirliği modelden yeniden çıkarıldı
  (`tools/meshy/vadi_yurunur.py`): ağaç taçlarının ve kaya çıkıntılarının altı artık yürünür (eskiden altı boş görünen yerler
  kapalıydı), kaledeki küçük süsler çevrelerindeki 4×4 m'yi kapatmaz, nehir ve göl yürünmez. Nehrin üstünde beş taş köprü var
  (Kuzey, Batı, Söğüt, Güney, Şelale; `client-godot/Scripts/World/Bridges.cs`): nehrin batısındaki ve iki kolu arasındaki
  ormanlık topraklara artık geçilir (yürünebilir alan haritanın %55'inden %70'ine çıktı). Duvar ve bina köşelerinde karakter
  duvar boyunca kayar, sunucu köşeyi dönen oyuncuyu geri çekmez (`terrain.Grid.Reachable`). Ayrıntı:
  [tools/meshy/OKU.md](tools/meshy/OKU.md) → "Yürünebilirlik ve köprüler". Görmek için `--oto-test --kopru`.
- **16.12.2026 tasarım kararları (0.39.0):** kurgu belgesindeki kararlar koda işlendi (değerler `server/data/*.yaml`,
  denetimi `server/internal/gamedata/kararlar_test.go`). Yükseltmede +8 %10, +9 %5, +10 %2, Hafif Parşömen 6.000 Gold;
  **Koruma Tılsımı** (başarısızlıkta eşya yanmaz, 1 artı düşer; bekçi %5, dünya bossu %15). Bossa özel eşya listesi yok:
  özel boss silahları ortak kademe havuzunda, bütün bosslar 60/30/10. Elit (5 kat Gold, %3 nadir, %10 kademe, %5 parşömen,
  %30 iksir) ve bölge bekçisi (20 kat Gold, kesin nadir + parşömen, %25 sonraki kademe, %2 Yüce) drop'u; bekçi günde 3 kez,
  8 saatlik dilimlerde rastgele anda çıkar (`genel.yaml → bekci`). Grup üyeleri arası seviye farkı en fazla 20. Çevik saldırı
  aralığı 1,3 sn (0.265.0'dan beri bütün sınıflarda normal vuruş 2 sn'de bir, Yavuz 25.12.2026) ve yeni çarpanlar. **Büyü hasarı**: alev/buz/yıldırım skill'leri %20 fazla vurur, zırh yerine takılardan gelen
  dirence bakar (yüzük alev, küpe buz, kolye yıldırım; kemer Kılıç/Hançer Savunması). **Yeni skill'ler**: her sınıfa 15-55.
  seviyelerde 6-7 skill ve süreli etki sistemi (sersemletme, dondurma, kafes, körlük, yavaşlatma, görünmezlik, kalkanlar,
  güçlendirme/zayıflatma, atılma, ışınlanma, diriltme, Kutsal Alan; `server/internal/game/effects.go`, `skills.go`).
- **Yeni karakter ve NPC modelleri:** insan savaşçı (Viking), elf büyücü ve elf sağlıkçı Meshy'de yapılan yeni modellerle,
  Kâhya (görevler/ödüller) ve Demirci de kendi Meshy modelleriyle değişti. Kredi harcamadan, oyundaki karakterlerin Meshy iskeleti
  ve animasyonları yeni modellere aktarıldı (`tools/meshy/iskelet_aktar.py`, [OKU.md](tools/meshy/OKU.md) → "Kredisiz").
  Büyücünün kendi asası ve sağlıkçının elindeki kitap modelden çıkarıldı: eldeki silah kuşanılan silaha göre değişiyor.
  Görmek için `--oto-test --karakterler`.
- **İkinci canavar model paketi:** Meshy'de yapılan 7 yeni yaratık, modeli olmayan (basit şekille çizilen) canavarlara bağlandı;
  renk ve boy farkıyla 13 canavar artık 3B modelli: Bataklık Trolü ve Trol Şefi (kalkanlı dev), Ork Savaşçısı ve Ork Savaş Beyi
  (zırhlı ork), Ork Okçusu (hobgoblin okçu), Harpi ve Kanyon Akbabası (karga-adam), Alev Kartalı (ateş kuşu), Kara Cam Akrebi,
  Kum Akrebi ve Dev Akrep (lav akrebi), Ateş Semenderi ve Yaşlı Semender (kertenkele). Liste:
  [client-godot/Canavarlar/KAYNAKLAR.md](client-godot/Canavarlar/KAYNAKLAR.md). Görmek için `--oto-test --canavarlar2`.
- **Irklar arası PvP (0.40.0-0.41.0, kurgu 16):** şehir ve bölgeler güvenli; öbür ırka yalnız `pvp: true` haritalarda
  (**Savaş Ovası** ve War Camp Area), iki taraf da en az 35. seviyeyken saldırılır. Irk kampları karşılıklı köşelerde,
  ölen kendi kampında korumasız doğar. Öldürmek 10 puan (5'ten fazla seviye farkında yarı ya da 1,5 kat; aynı oyuncu 10
  dakikada en fazla 3 kez), ölmek -5 (haftalıktan ve toplamdan; 0'ın altına düşmez); PvP ölümünde XP/Gold kaybı yok.
  Haftalık sıralama pazartesi sıfırlanır; biten haftanın ilk 10'u Gold (10M, 3M, 2M, 4×1M, 3×500K) ve bir haftalık unvan
  alır. Şehirdeki **PvP tüccarı Ares** sıralamayı gösterir, toplam puanla Koruma Tılsımı (300) ve Yüce Parşömen (1000)
  satar. Değerler `genel.yaml → pvp`, kod `server/internal/game/pvp.go`, `pvp_awards.go`.
- **Sınır Savaşı (0.41.0, kurgu 16.2):** cumartesi 21.00, 45 dk, 35+. Davet yok: savaş sürerken geçit listesinde War Camp
  Area çıkar. Üç bayrak: yanında 10 sn tek başına duran ırk alır, tutulan bayrak dakikada 100 puan verir; kazanan ırk 24
  saat %10 fazla XP alır, sayıca az olan ırk savaşta %10 fazla savunma alır. `etkinlikler.yaml → sinir_savasi`,
  `server/internal/game/border.go`. Kazanan bonusu ve unvanlar `world_state` tablosunda (göç 0008).
- **Jungle etkinliği (0.47.0, Yavuz kurgusu 17.12.2026):** her gün 14.00 ve 01.00, 30 dk, 35+. Davet yalnız parti
  liderlerine gider (en az 2 kişilik parti); her ırktan daveti ilk kabul eden liderin partisi girer (ırk başına tek parti).
  Her partinin kendi koridoru var: kamp → 4 aşama (Sarmaşık Yolu, Çamur Bataklığı, Yıkık Tapınak, Kabile Kampı) → iki
  ırkın karşılaştığı engelsiz arena. Aşamalar arasında sarmaşık kapıları durur; bir aşamanın yaratıklarının hepsi ölmeden
  sonraki kapı açılmaz (sunucu kapıdan öteye yürütmez). Arenadaki **Jungle Fat Warrior**'ı (şişko dev boss) ilk kesen
  parti kazanır (altın kutu), etkinlik hemen biter; sona kalan herkes gümüş kutu alır. Harita PvP haritasıdır, ölen kendi
  kampında dirilir. İlk 4 aşamanın yaratıklarından **Jungle taşları** düşer (sıklık siyah > mavi > kırmızı > silver);
  taş Hazinedar'da kırılır ve içinden kesin bir silah ya da takı çıkar: yüksek seviye en düşük olasılık, nadir ve unique
  de çıkabilir, taş değerlendikçe şansı artar (`gameserver -check-data` seviye aralıklarını yazar). Ayarlar
  `etkinlikler.yaml → jungle`, `kutular.yaml → jungle_tasi_*`, harita `haritalar.yaml → jungle`; kod
  `server/internal/game/jungle.go`. Deneme: `ELVORAS_ETKINLIK_TEST=jungle`.
- **Binek ve peri denemesi (0.50.0; 0.175.0'da kısaldı, Yavuz 23.12.2026):** Kâhya'nın giriş ödülünün 1. günü 2 günlük
  Doru At ve 2 günlük **Işık Perisi** verir (`gorevler.yaml → giris_odulu → binek: "at 2", yardimci: "peri 2"`). Deneme
  karakter başına bir kezdir (`Progress.Denenen`), çünkü ikisi de mağazada satılacak. Süre alındığı andan başlar. Süre dolunca binekten inilir, peri gider. Peri binek gibi
  çağrılır (Menü → Binek ya da yetenek yuvası, `yardimci:<kod>`), oyuncunun omzunun yanında küçük (≈0,3 m) uçar ve
  sahibinin 14 m içindeki sandıklarını kendisi toplar (Gold + eşya; çanta doluysa eşyalar sandıkta kalır), toplarken
  sandığa uçup ışık saçar. Çağrılı peri kaydedilir, oyuna girince yine yanındadır. Binek penceresinde süreli kartlarda kum
  saati rozeti var; karta dokununca son aktif tarih ve saat yazar. Kâhya'da bir günün kartına dokununca o günün ödülleri
  ve sende olanın son aktif anı yazar. Peri kodla çizilir (`Scripts/Entities/CompanionView.cs`); 3B modeli
  `client-godot/Yardimcilar/peri.glb` olarak konunca kendiliğinden o kullanılır. Ayarlar `binekler.yaml → yardimcilar`, kod
  `server/internal/game/companion.go`. Deneme: GM karakteriyle `--oto-test --isim=Yavuz --peri`; GM komutu `/sandik`.
- **Görsel iyileştirmeler (0.51.0, 17.12.2026):** (1) Ortak toon stili: bütün modeller yüklenirken
  `client-godot/Stil/toon*.gdshader`'a çevrilir (3 bantlı yumuşak ışık, ince kenar ışığı, bölge paletine çeken renk
  tonu); gökyüzü, sis, güneş ve ortam ışığı tek yerden (`Scripts/World/Stil.cs → StilOrtam`), haritaya göre
  `Stil/bolge_paletleri.json`'dan 2 sn'de geçer (Kül Dağları turuncu-kül, bataklık yeşil-gri sis). (2) PvP okunabilirliği
  (`Scripts/Entities/Okunurluk.cs`): öbür ırkın adı kırmızı, kendi ırkın mavi, parti üyeleri sarı, öbür ırkın başında 90 m'den görünen küçük kırmızı üçgen, adın yanında sınıf
  simgesi, PvP haritasında omuzda ırk rengi (ayak altında sürekli halka yok); hedef halkası öbür ırk kırmızı, kendi ırk mavi,
  canavar sarı, 14 m'den uzaksa sönük; kontrol etkileri (sersem, don, kök, kör, susturma, yavaş) baş üstünde ve HUD'da
  kalan süreyle (`EntityInfo/PlayerState.effect_ms`); hasar sayıları element renginde, kritik büyük, iyileştirme yeşil,
  direnç yüksekse kalkanlı (`CombatEvent.resisted`, `genel.yaml → direnc_gosterge_orani`). (3) Canavar animasyonları:
  modelde AnimationPlayer varsa `MonsterView` onu oynatır (ad eşleme tablosu), Mixamo klasörü desteği; kaynaklar
  `Canavarlar/KAYNAKLAR.md`. (4) Element efektleri (`Scripts/Entities/ElementFx.cs`): mermi, şimşek, çarpma, yanma/kırağı/
  elektrik, Alev Yağmuru, Meteor, Buz Kafesi (`WorldUpdate.areas`), donmuş hedefte buz kabuğu; Pil tasarrufunda yarı
  parçacık. Ayarlar → Teşekkürler'de yazarlar. Deneme: `--oto-test --okunurluk`, `--canavarlar3`, `--elementler`,
  `--alan-efekt` (büyücü, LEVEL=60).
- **Yükleme ekranı (0.141.0):** telefonun belleğinde yalnız bulunulan harita durur. Oyuna girince ve başka haritaya
  geçince haritanın adı ve ilerleme çubuğuyla yükleme ekranı çıkar, eski harita canavarlarıyla boşaltılır, yenisi kurulur
  (`client-godot/Scripts/World/HaritaYukleyici.cs`). Sunucu bu sürede oyuncuyu korur: hasar almaz, hedef olmaz; koruma
  yükleme bitince, oyuncu yürüyünce ya da saldırınca, en geç 40 sn sonra biter (`server/internal/game/loading.go`).
  Deneme: `--oto-test --tek-harita --harita-gecis`. Diğer oto-testlerde bütün haritalar eskisi gibi birden kurulur.
- **Geçitler (0.41.0):** her haritada bir geçit taşı (Savaş Ovası'nda her kampta bir); dokununca gidilebilecek bütün
  haritaların listesi açılır. Eski istemci taşa gelince güncelleme uyarısı alır (protokol 4).
- **Yeni PvP haritası (0.42.0):** Savaş Ovası artık Meshy'de yapılmış bir ada (Emerald Crag Isle): çayırlar, aralarda
  yürünemeyen kaya yığınları, ortada göl. Irk kampları adanın kuzeybatı ve güneydoğu çayırlarında (aralarında ≈730 m),
  her kampın yanında geçit. Arazi `server/data/arazi/savas.ada`'dan gelir. Kurulum: [tools/meshy/OKU.md](tools/meshy/OKU.md)
  → "PvP haritası".
- **Silah yükseltme ışıltısı (0.43.0):** elde tutulan silahın etrafında artısına göre renkli bir ışık (silahın üstünde
  parıltı, sapdan uca akan ışık, yanıp sönen yıldızlar, çevresinde yumuşak hale). Unique silah +0'da bile beyaz-altın
  hafif ışır, +1'den itibaren kendi renginde; nadir silah +8'den itibaren kendi renginde; diğerleri yüksek kademede
  +7'den, orta ve hafif kademede +8'den itibaren pembe. Artı yükseldikçe güçlenir. Başkalarının silahının artısı
  `EntityInfo.weapon_plus` ile gelir (eski istemci yok sayar). Kod: `CharacterWeapon.cs → WeaponAura`,
  `Silahlar/isilti*.gdshader`; vitrin: `godot --path client-godot -- --oto-test --isilti`.
- **PvP kampları (0.44.0):** Savaş Ovası'nda her ırkın kampı dört kapılı kare surla çevrili (44×44 m; şehrin eski
  surlarının Kenney modelleri, `haritalar.yaml → kamp_suru`); surlar sunucuda yürünmez. Kampın içindeki geçidi yalnız o
  ırk kullanır: insan elflerin, elf insanların geçidinden gidemez.
- **Karakter penceresi (0.45.0):** pencere iki sütun: solda özellikler ve "+" butonları (eşyadan gelen kısım yeşil
  "eşyadan +N" olarak yazar), sağda savaş değerleri (HP, MP, Saldırı, Defans, Kritik) ve **Bonus Statlar**: takılı
  eşyalardan gelen Saldırı, Defans, Güç, Çeviklik, Zekâ, Dayanıklılık, Alev/Buz/Yıldırım Direnci, Kılıç/Hançer Savunması;
  üstünde süreli etki varsa "Etkin Etkiler". İki sütun kendi içinde kayar, pencere hiçbir ekranda taşmaz. Bonuslar
  istemcide takılı eşyalardan toplanır (sunucuda değişiklik yok). Kod: `GamePanels.cs → StatsWindow`.
- **Yetenekler penceresi ve yere atılan büyüler (0.46.0):** Menü → Yetenekler ekranın solunda yukarıdan aşağı durur,
  hepsi sığmazsa parmakla kaydırılır. Bir yeteneğe (iksire, bineğe) dokununca alttaki bilgi kartında ne işe yaradığı,
  MP'si, bekleme süresi, menzili ve alanı yazar; sürükleyince eskisi gibi yuvaya konur. Büyücünün Alev Yağmuru, Buz Kafesi
  ve Meteor'u artık yere atılır (`yetenekler.yaml → alan: yer`): skill'e basınca oyuncunun çevresinde beyaz menzil
  halkası, yerde büyünün yarıçapı kadar bir daire çıkar; daire parmakla sürüklenir, skill'e tekrar basınca atılır.
  Daire menzil dışındaysa kırmızı olur ve büyü atılmaz; sunucu da aynı sınırı uygular (`UseSkillRequest.point`; nokta
  gelmezse eski istemci için seçili hedefin yerine düşer). Kod: `GroundAim.cs`, `PlayerCombat.cs → BeginAim`,
  `ActionBarEditor.cs`, `server/internal/game/skills.go → groundSkill`; deneme: `--oto-test --yer-buyu --isim=<GM adı>`.
- **Şehrin ortasında meydan ve pazar:** Aurelia'nın kalesinin ortasındaki mavi çatılı üç iç şato, arena ve aradaki bahçeler
  kaldırıldı; yerinde ~6.000 m²'lik düz, taş döşeli bir meydan var. Pazar (Agora, 46×42 m, 36 tezgâh yeri) bu meydanın tam
  ortasına taşındı; dirilme noktası (520, 440) ve Tellal Cassius meydanın kuzeyinde. Surlar, anıt ve kenardaki yapılar aynı.
  Pazardaki düz renkli flamalar, tahta kemer ve dokusuz sandık/fıçı yığınları kaldırıldı, çevresine dokulu Meshy fener
  direkleri kondu. Model, yürünebilirlik (`vadi.ada`) ve mini harita birlikte güncellendi: [tools/meshy/OKU.md](tools/meshy/OKU.md)
  → "Kalenin ortasındaki meydan". Görmek için `--oto-test --meydan`.
- **Normal / PvP skill dizilişi (0.48.0):** canavar keserken ve karşı ırka saldırırken farklı skill'ler gerektiği için
  skill barının sol altında **NORMAL | PvP** seçimi var. Dokununca öbür moda geçilir ve yuvalar o modun dizilişine döner
  (bilgisayarda `P` tuşu). İki modun dizilişi ayrı ayrı, her karakter için cihazda saklanır; son seçilen mod da hatırlanır.
  PvP dizilişi ilk seferde Normal'in kopyasıyla başlar. Menü → Yetenekler penceresinin başlığında da aynı seçim var:
  hangi mod seçiliyse onun dizilişi düzenlenir. Sunucuda değişiklik yok. Kod: `HudScreen.SetPvpMode`, `ModeSwitch`
  (`HudWidgets.cs`), `Settings.GetActionBar(id, pvp)`. Test: `--oto-test --yuva-modu`.
- **10 yuvalı skill barı (0.52.0):** saldırı küresinin çevresindeki yay yerine L biçiminde dizilim: kürenin üstünde 4'lü sıra,
  solunda 2 sütun × 3 sıra, toplam 10 eşit boy yuva. Tuşlar 1-4 küreye en yakın yuvalar, Q/E en alt sıra (varsayılan iksirler),
  5-8 dış köşe ve dış sütun. Düzenle butonu kürenin altında, NORMAL | PvP seçimi en alt sıranın solunda. Eski 6 yuvalı
  kayıtlar olduğu gibi okunur, yeni dört yuva boş gelir; varsayılan dizilişte 4'ten fazla skill'i olan sınıfın fazlası 5-8'e konur.
  Kod: `HudScreen.BuildActions`.
- **PvP arayüzü (0.53.0):** sol üstte küçük oyuncu kutusu (ad, HP / MP çubuğu, Gold), altında sıradaki görev; sol altta
  sohbet ve sağında dövüş kaydı (kullandığın skill ve MP'si, verdiğin / aldığın hasar, iyileştirmeler; dokunmayı geçirir);
  parti listesi sağda, küçük haritanın solunda, skill bölümünün üstünde (daha ince satırlar). PvP haritasında biri birini
  yenince o haritadaki herkesin sohbetine "Ali yendi: Elif (326, 204)" satırı düşer: kendi ırkın mavi, öbür ırk kırmızı,
  parantezde ölenin yeri (küçük haritadaki koordinat; `CHAT_KILL`, `ChatMessage.kill`; eski istemci düz metin görür).
  PvP haritasında sohbete yalnız oyuncuların yazdıkları ve bu satırlar düşer: "seni yendi / yendin / puan" satırları
  gönderilmez (puan PvP penceresinde). Başka oyuncuların canı (ırkı ne olursa olsun) sadece
  dokunup seçince görünür: baş üstünde ve hedef kutusunda sayısız çubuk (canavarda sayı kalır). Kod: `HudScreen.Build`,
  `CombatLog.cs`, `ChatPanel.AddKill`, `RemoteEntity.SetHp`, sunucuda `World.killFeed`. Test: `--oto-test --pvp-arayuz --isim=Yavuz`.
- **PvP test botları (GM):** GM karakteriyle PvP haritasında (Savaş Ovası, War Camp Area) sohbete **`/bot`** yazınca
  yanına kendi ırkından her sınıftan 1, karşısına öbür ırktan her sınıftan 1 bot gelir (4'e 4; 60. seviye, 55. seviye Kadim seti
  +5, Kadim takılar, iksir). Botlar sunucunun içinde yaşar: gerçek oyuncu gibi yürür (kaya yığınlarını ve kamp surlarını
  dolaşır), hedef seçer, otomatik saldırır, skill ve iksir kullanır, sağlıkçı dostlarını iyileştirip diriltir; ölünce
  kampında dirilip bineğe binerek savaşa döner. Veritabanına yazılmaz, PvP puanı vermez/almaz, sıralamaya girmez.
  `/bot sil` kaldırır (GM oyundan çıkınca da kalkar), `/bot dur` / `/bot devam` dondurur, `/bot durum` canlarını yazar.
  Sayılar, seviye, eşya kademesi ve artı `genel.yaml → gm.test_botlari`'nda; **canlıya geçerken `acik: false`**.
  Kod: `server/internal/game/testbots.go`, yol bulma `server/internal/terrain/path.go`. İstemcide değişiklik yok.
- **PvP ölüm logu:** her PvP ölümünde oyun sunucusunun loguna bir `PvP ölüm` satırı düşer: öldüren ve ölen (sınıf,
  seviye, bot mu), dövüşün süresi (ilk vuruştan öldüren vuruşa, `sure_sn`), vuruş sayısı, toplam hasar (`toplam_hasar`
  kalkan öncesi, `candan_giden` sonrası), dövüşte alınan iyileştirme ve kimin ne kadar vurduğu. Dövüş, `yenilenme.dovus_disi_sure`
  kadar vuruş gelmeyince sıfırlanır. Oyun içi sohbete bir şey yazmaz. Kod: `pvp.go → logPvPDeath`.
- **Boss ve nadir takı dirençleri:** aynı seviyedeki kademe takısının biraz üstü (boss ×1,1, nadir ×1,2;
  `scripts/icerik_uret.py → acc_resist_at`).
- **Karakter penceresinde ekipman ve giyilen eşya altyapısı (0.59.0):** Karakter penceresinin solunda karakterin 3B modeli
  durur (parmakla çevrilir), takılı eşya yuvaları vücuttaki yerlerine göre dizilidir: kask başın üstünde, küpeler baş hizasında,
  kolye ve zırh boyun/göğüs hizasında, silah ve kemer el/bel hizasında, yüzükler parmak hizasında, eldiven ve çizme altta.
  Yuvaya dokununca bilgi ve "Çıkar"; çantadan sürüklenen eşya bu yuvalara bırakılınca takılır. Eşyanın `model:` alanı
  doluysa (`client-godot/Giyim/<model>.glb`) model karakterin vücudunda anatomik yerine takılır: kask başa, küpeler kulaklara,
  kolye boyna, yüzükler parmaklara, eldiven/çizme iki ele/ayağa (sol taraf aynalanır), kemer bele; tam zırh modeli
  karakterin iskeletine bağlanıp gövdenin yerine geçer. Soketler her karakter modelinde kendiliğinden ölçülür. Diğer oyuncular
  da görür (sunucu `EntityInfo.gear`). Henüz `Giyim/` modeli olan eşya yok; modeller geldikçe yalnız yaml'a `model:` yazılır.
  Ayrıntı: `client-godot/Giyim/OKU.md`; sunucusuz soket denemesi `--oto-test --giyim-soket`.
- **Yeni insan Savaşçı ve Çevik, üç canavar modeli (0.61.0):** İnsan Savaşçı zırhlı, ak sakallı bir şövalye; İnsan Çevik
  kukuletalı bir suikastçı (Tripo3D modelleri, Yavuz). Modellerin elindeki balta ve hançerler silindi, oyunun silah sistemi
  sağ ele kendi silahını takar; iskelet ve animasyonlar elf savaşçı/çevikten aktarıldı (`tools/meshy/tripo_karakter.py` +
  `iskelet_aktar.py`, çevikte bacak düzeltmeli `ayak_yere`). Canavarlar: Orman Goblini çekiçli Tripo goblini, Çürük Zombi
  şişko et yığını (Meshy "Corpulent Fiend"), Kara Cam Muhafız ve Kara Cam Kolosu kristal pençeli mutant (Mixamo, kollar
  aşağı indirilip iskeletsiz yapıldı: `tools/meshy/mixamo_statik.py`). Kaynaklar `Karakterler/KAYNAKLAR_MESHY.md`, `Canavarlar/KAYNAKLAR.md`.
- **Menüde Store (0.63.0):** menü ızgarasındaki Demirci kutucuğu kaldırıldı (Demirci şehirdeki NPC'ye dokununca ve çantadaki
  eşyanın "Yükselt" düğmesiyle açılmaya devam eder). Yerine gerçek parayla alınacak eşyalar için **Store** kutucuğu geldi;
  şimdilik "YAKINDA" rozetli ve basınca "Store: yakında geliyor" der. Satış Google Play Billing ve App Store (StoreKit 2)
  üzerinden yapılacak, satın alma sunucuda doğrulanıp eşya sunucudan verilecek. (0.299.0'da Mağaza ekranı oldu.)
- **Düello Sezonu ve Etkinlikler penceresi (0.64.0, Yavuz kurgusu 17.12.2026):** haftalık 1'e 1 eleme turnuvası
  ([server/data/duello.yaml](server/data/duello.yaml)). Kayıt Pazartesi 00:00 – Salı 18:00 (en az 35. sv, hesap başı bir
  karakter), Salı 18:00'de kura; turlar Salı–Cuma akşamları, yarı final Cumartesi, final ve 3.lük maçı Pazar. Her turun iki
  saati var; eşleşmeden sonra sistem her maça bu saatlerden birini verir (oyuncu seçmez), saat sohbette, menü → Etkinlikler →
  Düello'da yazar. Maç saatinde davet gelir; 3 dk içinde gelmeyen elenir (ikisi de gelmezse ikisi de; final/3.lükte rastgele).
  Maçta sınıf yok: herkes aynı turnuva değerleriyle (60 sv, 9000 can, 400 saldırı, 200 zırh) ve aynı 6 skill'le dövüşür
  (Düello Vuruşu, Atılış, Sersemletme, Kalkan, İyileştirme, Ani Hasar); kendi ekipmanı, buff'ları, iksir/SC/binek kapalı.
  Maç en çok 3 dk; süre dolarsa can yüzdesi yüksek olan, eşitse çok hasar veren, o da eşitse rastgele kazanır. Arena:
  Yavuz'un gönderdiği Tripo modelinden (`tools/meshy/arena_hazirla.py` → `client-godot/Harita/duello_arena.glb`), her maç
  ayrı örnek. Ödül: her galibiyet Düello Can SC (+1000 can) + Düello Defans SC (+100 zırh); sezon sonu 1. 5, 2. 2, 3. 1
  Koruma Tılsımı (çevrimdışıysa teslimata). Menüdeki **Etkinlikler** penceresi bütün etkinlikleri listeler: önce
  katıldıkların, sonra yaklaşanlar en yakından itibaren (saatler İstanbul saati). Hızlı deneme: sunucu
  `ELVORAS_DUELLO_TEST=1` (+`_KAYIT_SN`, `_TUR_SN`), rakip `bot -n 1 -version 7 -fight=false -duello`, istemci `--oto-test --duello`.
- **Zemin: yol kenarı ve normal haritası kuralı (0.70.0, Yavuz 18.12.2026):** bölge zemininde (`Doga/zemin_ortak.gdshaderinc`)
  yolun iki yanında ~1,6 m'lik toprak/çakıl omzu; kenar, yol dokusunun parlaklığı ve doku okumayan hesap gürültüsüyle
  (`vnoise`, `Doga/arazi_ortak.gdshaderinc`) dağılır. Yol dokusu yalnız yol ve omuz bandında, meydan dokusu yalnız
  meydanda okunur. Yolun boyalı kenarına küçük taş ve çimen tutamları (`Nature.Theme.EdgeDecors`, 2 çimen + 1 taş modeli,
  yol boyunca 128 m'lik parçalar, 170 m'de kaybolur). Normal haritaları (zemin kayası, ada, şehir döşemesi) yalnız Yüksek
  kademede ve kameraya 45 m'den yakın zeminde okunur (global `zemin_normal`, `GraphicsQuality.Apply`); Pil ve Dengeli'de
  hiç okunmaz. Dengeli'de piksel başına doku okuması hiçbir yerde artmadı (düz zemin 7→6, ada 6→5, en kötü ada 13→10).
- **Yakın çimen kaldırıldı (0.90.0, Yavuz 19.12.2026):** 0.68.0'daki oyuncu çevresindeki sık çimen (YakinCimen.cs,
  `Doga/yakin_cimen*.gdshader`) her yeri kapladığı ve Pil Tasarrufu'nda bile kastığı için tamamen çıkarıldı. Zeminde
  yalnız seyrek dağılmış Meshy kart çimenler (Nature.cs `Meshy_Cimen_*`, tema süs ağırlıkları değişmedi) kalır; artık
  yaklaşınca sönmezler (`toon_iki_yuz.gdshader`'daki `yakin_sonme` ve global `cimen_merkez`/`cimen_yaricap` kaldırıldı).
  Zemin renk/maske ortak include'ları (`zemin_ortak`, `ada_ortak`) yerinde kaldı.
  Yerine seyrek çimen: `Theme.CimenSerpme` (öbekler arası ortalama metre; Çayırlar 11, Orman 13, Bataklık 12, Kanyon 22,
  Kül 28) kadar aralıkla 1-3 tutamlık kart çimen öbekleri haritaya serpilir (`Nature.Scatter`, ayrı tohum: öbür süslerin
  yeri kaymaz; kademe görünürlüğü küçük süslerle aynı).
- **Düz kart çimenler kapatıldı (0.95.1, Yavuz 19.12.2026):** kameraya dönen tek dörtgen Meshy kart çimenler
  (`Meshy_Cimen_*`, özellikle Bataklık'taki kuru çimenin dikdörtgen bloğu) 3B durmadığı için haritaya konmuyor
  (`Nature.KartCimen = false`; seyrek serpme, süs ağırlığı ve yol kenarı tutamları dahil). Kart çimenin payı boş kalır,
  ağaç sayısı değişmez. Yerine gerçek 3B Meshy kit bitkileri artırıldı: Orman eğrelti 1,2 → 2,0, Bataklık eğrelti
  0,6 → 1,6, Çayırlar lavanta/beyaz çiçek 0,8 → 1,4. Gerçek 3B çimen modeli gelince bayrak açılabilir ya da yenisi konur.
- **Zeminde parlak ışık lekesi kaldırıldı (0.91.0, Yavuz 19.12.2026):** ortak toon ışığının küçük, sert parlaması
  (`Stil/toon_ortak.gdshaderinc`, `light()`) pürüzlü yüzeylerde de çalışıyordu (ada çimeni ROUGHNESS 0,95, kale taşı
  0,88, sur 0,8-0,9, şehir taşı 0,85). Geniş düz zeminde bu, kameraya dönük ve oyuncuyla kayan soluk beyaz bir leke
  yapıyordu (gölge olmayan Pil Tasarrufu'nda en belirgin, Dengeli/Yüksek'te güneşte). Parlama artık ROUGHNESS 0,6'ya
  kadar aynı, 0,6-0,8 arası söner, 0,8 ve üstünde yok: silah (0,18-0,5), lav (0,6), ıslak kıyı (0,12) parlamaya devam eder.
- **Kül Dağları aydınlatıldı, lavlar seyreldi ve canlandı (0.93.0, Yavuz 19.12.2026):** bölge çok karanlık ve gölgeliydi,
  lav gölcükleri yol boyunca sık sık dizilmiş, düz parlak lekeler gibiydi. Işık (`Stil/bolge_paletleri.json` "6"): ortam
  ışığı 0,55 → 0,72 (rengi açıldı), gökten payı 0,25 → 0,4 ve gök tepesi açıldı (#3a2c2a → #5a4844), gölge bandı #665367 → #8a7a90,
  güneş 1,25 → 1,35 ve 28° → 38° (daha kısa gölge), `yumusak` 0,3, sis 0,0018 → 0,0016. Zemin tonu 0,58 → 0,70, kaya 0,36 → 0,46,
  süs (ağaç/kaya) 0,30 → 0,40, yol parlaklığı 0,62 → 0,70 (`Nature.cs` kul teması). Lav: yeri artık gürültü dokusundan değil
  hesapla üretilen pürüzsüz gürültüden (`vnoise`, ~80/33/9 m; 8 bit doku keskin kenarda kare kare basamak yapıyordu),
  çukura az bağlı, yolun 3-12 m yakınında eşik yükselir: göller yol boyuna dizilmez, haritada az sayıda ama büyükçe kümeler
  (oran 0,36 → 0,30, parıltı 2,6 → 1,8). Görünüş (`Doga/zemin.gdshader`): yavaşça akan kara kabuk plakaları, aralarında akkor
  çatlaklar, ortası sarıya dönen sıcak lav, hafif nabız gibi atan ışık, kenarda dar kızıl kıyı. Doku okuması artmadı;
  Kül zemininin çoğunda yalnız bir `vnoise` hesaplanır (ilk katman eşiğe yetişmiyorsa öbürleri atlanır). Süslerin lava
  konmaması için `Nature.LavAlani` aynı alanı C#'ta hesaplar. Ölçüm (bulut, yazılımsal çizim, Dengeli): kare hızı önce/sonra aynı.
- **Pastel (yumuşak) ışık denemesi, Çayırlar ve şehir (0.92.0, Yavuz 19.12.2026):** bulutlu gökten gelen dağınık ışık
  gibi soluk, yumuşak görünüm. Yalnız ışık ve renk: modeller ve harita değişmedi. `Stil/bolge_paletleri.json` "1"
  (Çayırlar, şehir dahil): güneş 1,3 → 0,95 ve 30° → 45° (daha kısa, açık gölge), ortam ışığı 0,42 → 0,62, gökten payı 0,6 → 0,7,
  doygunluk 1,0 → 0,82, palet çekme 1,0 → 0,85, gölge rengi açık lavanta (#9a9ec4), gök/ufuk/sis açık ve soluk (sis 0,0009 → 0,0011), yeni
  renk tablosu `Stil/lut/pastel.png` (siyahlar %3 kalkık, kontrast 0,93, doygunluk 0,88). Yeni palet alanı `yumusak`
  (0-1; Çayırlar 0,45): ortak toon ışığında düşen gölge daha az karartır, ışık bantları geniş geçer, gölge bandının tabanı
  kalkar (`stil_yumusak`; 0 eski görünümün aynısı). Diğer bölgeler değişmedi. Geri almak: "1" bloğunu yalnız "ad" bırak.
- **Pastel ışıkta renkler daha canlı (0.131.0, Yavuz 21.12.2026):** parlaklık aynı, yalnız renkler. Çayırlar ("1"):
  doygunluk 0,82 → 1,08, palet çekme 0,85 → 0,7 (soluk palete daha az çekilir), palet renkleri biraz daha doygun,
  gök üstü #86a9d4 → #78a2da; `pastel` renk tablosunun doygunluğu 0,88 → 1,08. Güneş, ortam ışığı, gölge, `yumusak` aynı.
- **Küçük harita noktaları daha ucuz (0.94.10, Yavuz 19.12.2026):** görünen davranış değişmedi.
  400 botla yük testinde küçük haritanın hareketli katmanı ana iş parçacığındaki C# zamanının ~üçte biriydi: her
  oyuncu/canavar/NPC noktası her yenilemede `DrawCircle` ile çokgen olarak kuruluyordu. Noktalar ve görev "!" zeminleri
  artık bir kez üretilen yumuşak kenarlı daire dokusuyla (`MapView.Dot`) tek dörtgen olarak çizilir; görev işaretlerinin
  yerleri saniyede bir hesaplanır. Aynı testte katmanın payı %6,7'den %1,9'a indi. Yük testi: 400 bot dövüşürken
  oyun sunucusu tek çekirdeğin %13'ü, 185 MB; istemcide model kurmak toplam zamanın ~%1'i (canavar havuzu gereksiz).
- **Çökme kaydı ve sürüm tek yerde, toparlama 5. aşama başlangıcı (0.94.8, Yavuz 19.12.2026):** oyunda görünen bir şey değişmedi.
  Yakalanmayan C# hataları telefonda `user://cokme.log`'a yazılır (zaman, sürüm, cihaz, hata; `CokmeKaydi.cs`), ağ olayı
  dinleyicisinde çıkan hatalar da. Godot'nun kendi günlüğü artık telefonda da tutulur (`user://logs/godot.log`, son 5
  açılış). Okumak: `adb shell run-as com.neodijital.mmorpg cat files/cokme.log`. Sürüm artık tek yerde:
  `client-godot/project.godot` → `config/version` ve `config/version_code`; `Settings.cs` çalışırken oradan okur,
  `export_presets.cfg`'de `version/name` boş (Godot proje sürümünü kullanır). Android sürüm kodu için ön ayarda
  `version/code` aynı kalmalı; PR derleme kontrolü ikisini karşılaştırır. Yani her PR'da: `project.godot`'ta iki satır,
  `export_presets.cfg`'de bir satır.
- **İstemci klasörleri ve APK'da deneme kodu yok, toparlama 4. aşama sonu (0.94.7, Yavuz 19.12.2026):** oyunda görünen bir şey değişmedi.
  `Scripts/Game` üçe ayrıldı: `Scripts/World` (arazi, doğa, şehir, stil, dünya kurulumu), `Scripts/Entities` (karakter,
  canavar, NPC, binek, sandık, efekt görünüşleri, `WorldView`), `Scripts/Gameplay` (`LocalPlayer`, `PlayerCombat`, `GameDB`,
  `NetworkManager`, kamera, grafik, foto, pil ekranı); depodaki yol açıklamaları güncellendi. Otomatik deneme kodu
  (`Scripts/Dev`) artık yalnız `Debug` derlemesinde (editör, `dotnet build`): APK'nın kodu ~420 KB küçüldü, `--oto-test`
  APK'da çalışmaz. PR derleme kontrolü APK hâlini (`ExportRelease`) de derler. `HudScreen.cs` (1.330 satır) `partial`
  dosyalara bölündü: `HudScreen.ActionBar.cs`, `HudScreen.Target.cs`, `HudScreen.Windows.cs`.
- **İstemci dosya düzeni, toparlama 4. aşama başlangıcı (0.94.5, Yavuz 19.12.2026):** kod mantığı değişmedi, yalnız taşındı.
  Çok sınıflı üç büyük dosya sınıf başına dosyalara bölündü: `GamePanels.cs` → `GameWindow`, `ItemSlot`, `ItemPopup`,
  `InventoryWindow`, `StatsWindow`, `ShopWindow`, `ChestWindow`, `MarketWindow`; `EntityVisuals.cs` → `Mat`, `MonsterView`,
  `GateView`, `JungleGateView`, `FlagView`, `ChestView`, `HpBar`, `SelectionRing`, `FloatingText`; `HudWidgets.cs` → `UiBar`,
  `XpStrip`, `PortraitView`, `ActionButton`, `IconButton`, `MenuTile`, `ModeSwitch`, `KontrolSatiri`, `BuffSatiri`.
  Otomatik deneme kodu (`DevAutomation.cs`, `SosyalTest.cs`, `KlanTest.cs`, `PilEkraniTest.cs`, `GirisFotoTest.cs`,
  `GorselOlcum.cs`) `Scripts/Dev/` klasörüne taşındı.
- **Arayüz bağımlılıkları toparlandı, toparlama 3. aşama başlangıcı (0.94.4, Yavuz 19.12.2026):** görünen davranış değişmedi.
  NPC'ye varınca savaş kodu artık pencere açmıyor, `PlayerCombat.NpcInteracted` olayını yayınlıyor; hangi pencerenin
  açılacağına HUD karar veriyor. Banka, Parti, Takas, Arkadaşlar ve Posta pencereleri sunucu olaylarına kendileri abone
  oluyor (`GameWindow.Listen`; pencere silinince abonelik bırakılır), HUD'da yalnızca kendi parçaları kaldı.
- **Harita ve hasar yazısı daha ucuz, toparlama 2. aşama devamı (0.94.2, Yavuz 19.12.2026):** görünen davranış değişmedi.
  Küçük ve büyük haritanın değişmeyen kısmı (zemin, bölgeler, geçitler, tüccarlar, yazılar) bir kez çizilip saklanır; oyuncu
  yürüdükçe yalnızca kaydırılır. Saniyede 15–30 kez yeniden çizilen tek şey noktalar, oyuncu oku ve yanıp sönen işaretler.
  Profilde haritanın ana iş parçacığındaki payı %12,4'ten %3'e indi. Hasar yazıları (FloatingText) silinmek yerine
  40'lık havuzda bekleyip yeniden kullanılır; fotoğraf modu havuzdaki yazıları göstermez.
- **Varlıklar daha az iş yapar, toparlama 2. aşama devamı (0.94.1, Yavuz 19.12.2026):** görünen davranış değişmedi.
  Ekran dışındaki oyuncu, canavar ve NPC'lerin animasyonu (iskelet, yürüme sallantısı, bayrak/sandık hareketi) durur,
  ekrana girince sürer (`RemoteEntity`, `VisibleOnScreenNotifier3D`); konumları ve ad etiketleri güncellenmeye devam eder.
  Hedefine varıp duran varlık her karede arazi yüksekliği hesaplamaz (yeni konum ya da yeni arazi gelince uyanır).
  Ad etiketi (`NameTag`) yalnız konuşma balonu ya da süreli etki varken kare güncellemesi yapar. Hasar yazısı her karede
  çocuk listesi oluşturmaz. Yuva kilit rozetleri (`GameDB.SkillLockBadge`) önbellekten gelir.
- **Taş Dev'e Mixamo animasyonları (0.94.0, Yavuz 19.12.2026):** Taş Dev artık iskeletli: Mixamo Creature Pack'ten
  bekleme (mutant breathing idle), yürüme, koşu, saldırı (mutant punch) ve ölüm (mutant dying) klipleriyle oynar; darbe
  klibi yok, darbe kodla sarsılır. Jungle Taş Muhafız aynı modeli kullandığı için o da animasyonlu. Klipler yerinde oynar
  (kalçanın yatay kayması silinir); yürüme/koşu hızı canavarın gerçek hızına uydurulur (`ModelInfo.Yuru/Kos`, 1,89 / 3,38 m/sn),
  yürümenin 1,4 katından hızlı giderken koşu klibine geçer. Yeni araç `tools/meshy/mixamo_canavar.py`, kaynak FBX'ler
  `mixamo/canavar/tas_dev/`. Ayrıntı `client-godot/Canavarlar/KAYNAKLAR.md`.
- **HUD daha az çizilir, PR derleme kontrolü, toparlama 2. aşama (0.93.2, Yavuz 19.12.2026):** görünen davranış değişmedi.
  Aksiyon yuvaları (`ActionButton`) artık her karede değil, yalnız görünüşü değişince ya da bir animasyon (basma, parlama,
  bekleme, düzenleme nabzı) sürerken yeniden çizilir; en geç yarım saniyede bir yine çizilir. HUD'daki HP/MP/XP ve hedef
  yazıları yalnız değer değişince üretilir, hedef adının rengi yalnız hedef değişince ayarlanır. Yeni
  `.github/workflows/derleme.yml`: `client-godot` C# kodu değişen her PR'da `dotnet build` çalışır (APK üretmez).
- **İstemci kararlılığı, toparlama 1. aşama (0.93.1, Yavuz 19.12.2026):** görünen davranış değişmedi. Ağ olayları
  (`GameClient`) dinleyici dinleyici çağrılır: bir pencerenin hatası diğerlerini (dünya, HUD) durdurmaz, konsola
  `[Ag] olay dinleyicisi hata verdi` yazılır. Yeniden bağlanmada zaman aşımına uğrayan denemenin soketi kapatılır
  (önceden her deneme açık soket ve iş parçacığı bırakıyordu); bekleme sırasında çıkış yapılırsa eski oturuma dönülmez.
  `user://ayarlar.cfg` önce `.tmp`'ye yazılıp yerine taşınır (yazarken uygulama kapanırsa ayarlar silinmez).
  Pencereler ağ olaylarına `GameWindow.Listen` ile abone olur, pencere silinince abonelik bırakılır.
- **Ekipman yuvaları krokiye göre (0.66.0, Yavuz 18.12.2026):** karakter penceresinde de çantada da takılı eşyalar ortada
  dönen 3B karakterin iki yanında: solda yukarıdan aşağı Kask, Zırh, Eldiven, Çizme, Silah; sağda yan yana iki Küpe, altında
  Kolye ve Kemer, en altta yan yana iki Yüzük (`client-godot/Scripts/UI/EquipDoll.cs`). Çantadaki eski 4 sütunlu "Takılı"
  ızgarası kalktı; eşyayı çantadan karaktere sürükleyince takılır, yuvaya dokununca "Çıkar".
- **Düello: eşit puan ve maç iksirleri (0.65.0, Yavuz 18.12.2026):** maçta karakterin kendi serbest puanları sayılmaz,
  "dağıtılacak puan" uyarısı çıkmaz ve puan dağıtılamaz. Herkes 60. seviyede, 118 serbest puanı güç/çeviklik/zekâ/dayanıklılığa
  eşit dağıtılmış (97/97/98/114) bir karakter gibidir; can, mana, saldırı, zırh bu özelliklerden dört sınıfın formülüyle
  ortalanır, üstüne turnuva ekipmanı (+7075 can, +205 saldırı, +83 zırh → 9000 / 400 / 200; mana 986). Maçta herkese
  aynı sayıda iksir verilir (5 Dev Can İksiri, 5 Büyük Mana İksiri; çantadakiler kullanılmaz), düello skill'leri mana
  harcar (15–80). Ayarlar `server/data/duello.yaml` → `degerler`, `iksir`.
- **Klan (lonca), ilk aşama (0.87.0, Yavuz 19.12.2026):** değerler [server/data/klanlar.yaml](server/data/klanlar.yaml)
  ("Claude önerisi 19.12.2026, iç testte ayarlanacak"), kod `server/internal/game/clan.go`, kayıt `0010_klanlar.sql`
  (`clans`, `clan_members`). Klan Kale Savaşı 0.174.0'da geldi (aşağıda).
  - Kurma: en az 20. seviye, 1.000.000 Gold (oyundan silinir). Ad 3-16 harf; harf, rakam, kelimeler arasında tek boşluk;
    benzersiz (büyük/küçük ve Türkçe harf farkı sayılmaz: "Işık" = "Isik"). Klan kurucunun ırkına bağlanır, karakter tek klanda olur.
  - Roller: Lider, Yardımcı (en çok 3), Üye. Lider ve Yardımcı davet eder (davet edilen çevrimiçi, aynı ırktan, istemcisi 9+;
    60 sn içinde kabul). Lider herkesi, Yardımcı yalnız Üyeleri çıkarır (çevrimdışı üye de çıkarılır). Rol verme ve liderliği
    devretme yalnız Liderde (eski lider yer varsa Yardımcı olur). Lider devretmeden ayrılamaz, tek kalınca klanı dağıtır.
  - Kendi isteğiyle ayrılan 24 saat klana giremez ve klan kuramaz; çıkarılana ve dağılan klanın liderine bekleme yok.
  - Seviye 1-5: üye yeri 20/25/30/35/40, toplam XP 0/2.000/8.000/25.000/60.000. XP yalnız bağışla gelir.
  - Bağış: günde 3 kez (gün `gorevler.yaml → sifirlama_saati`'nde değişir), her seferinde kademe seçilir: 10.000 Gold → 10 XP
    + 10 klan parası, 50.000 → 50 + 55, 200.000 → 200 + 240. Gold oyundan silinir. Klan parası karakterin
    `progress → klan`'ında durur, klandan ayrılınca kalır.
  - Klan dükkânı (klan parası, kişi başı haftalık, pazartesi sıfırlanır): Büyük Can/Mana İksiri ×50 (20, haftada 5, klan sv 1),
    Dev Can/Mana İksiri ×20 (25, 5, sv 2), Bronz Kutu (15, 5, sv 2), Gümüş Kutu (60, 2, sv 3), Altın Kutu (250, 1, sv 5).
    Parşömen, Koruma Tılsımı ve SC satılamaz (veri yüklenirken denetlenir).
  - Protokol: `ClanInfo` ve `Clan*Request` paketleri (Envelope 260-271), `CHAT_CLAN` (sohbette `/k mesaj`),
    `EntityInfo.clan` (adın altında klan adı). Klanı bilen en eski istemci 9 (`clanMinClient`); eskisine klan paketi gitmez.
  - Bellekteki hâl esastır: açılışta `LoadClans` okur (karakteri silinmiş üyelikleri ve boş klanları siler, lidersiz klana
    lider atar); her değişiklik, Gold'u düşen karakterle tek işlemde yazılır.
  - GM denemesi: `/klanxp 5000` (klanına XP), `/klanpara 1000` (klan paranı ayarlar).
  - İstemci (0.88.0): Menü → Klan Bilgisi (`Scripts/UI/ClanWindow.cs`). Klansızken kurma formu ve seviye tablosu;
    klandayken Üyeler (çevrimiçi/son görülme, rol, seviye, bağış; Lider/Yardımcı için davet, Yardımcı yap, Üye yap,
    Lider yap, Çıkar), Bağış (kalan hak, XP çubuğu, üç kademe) ve Dükkân sekmeleri. Ayrıl, Dağıt, Çıkar ve Lider yap iki
    dokunuşla çalışır. Gelen davet ortada Kabul/Reddet kutusu; oyuncu seçiliyken hedef kutusunda "Klana davet". Sohbette `/k mesaj`
    (yeşil [Klan] satırı), adın altında `<Klan adı>` (`NameTag.SetClan`). Oto-test: `--oto-test --klan --isim=Yavuz`.
  - Testler: `go test ./internal/game -run Clan` (kurma, davet, ayrılma ve bekleme, roller ve çıkarma, bağış sınırı,
    dükkân sınırı, klan sohbeti, açılışta yükleme).
- **Yavuz'un Tripo modelleri: yaratık, silah, süs (0.69.0, 18.12.2026):** Canavarlar: taş golem Kömür Golemi, Lav Golemi,
  Lav Devi ve Volkan Devi'nin (renk tonlarıyla), ogre Kül Devi'nin, kobra Su Yılanı'nın modeli oldu. Silahlar: Rünlü Kılıç,
  Akrep İğnesi Hançer, Efsane Suikastçı Hançeri (çevik silahı), Usta Çekici Topuz, Altın Kakmalı Topuz ve Cadı Asası
  modelleriyle elde ve ikonda görünür ("fantasy weapon" sayfası `tools/meshy/silah_kit.py` ile tek tek ayrıldı). Süsler:
  kadim ağaç (Çayırlar, Orman), kökleri kemer olmuş ağaç (Orman, Bataklık), kabile totemi (Bataklık, Kanyon), yosunlu kaya
  (Çayırlar, Orman, Bataklık); Çayırlar'da kalenin çevresinde 7 çiftlik avlusu: kuyu, tahta çit, fıçılar, taş bank
  (`Scripts/Game/Homesteads.cs`). Taş geçit (dokusu parçalı) ve taş döşeme (eğik gelmiş) alınmadı. Vitrinler:
  `--canavarlar5`, `--yeni-silahlar`, `--dekor-yeni` (sunucusuz), `--ciftlik` (sunucuyla).
- **Gerçekçi görünüm (0.142.0, Yavuz 22.12.2026; örnek: Death Stranding ve Red Dead Redemption mobil):** çizgi film ışığı,
  kenar ışığı, renk tablosu (LUT), palete çekme ve pastel deneme kalktı; yukarıdaki 0.51.0, 0.92.0 ve 0.131.0 maddeleri artık geçersiz.
  Işık `Stil/toon_ortak.gdshaderinc` içinde (ad eskiden kaldı): açıya göre yumuşak aydınlık ve pürüzlülüğe göre parlama.
  Kenar parlaklığı yalnız PvP'de rakip ve dostu ayırır. Gökyüzü gerçek bulut fotoğrafıdır (`Stil/gokyuzu.gdshader`,
  `Stil/gok/bulutlu.exr`), ortam ışığını da verir; bölge havası `Stil/bolge_paletleri.json`'dan. Kamera artık karakterin
  arkasında ve alçakta (5,5 m, 12 derece); eski bakış Ayarlar → Kamera → Yukarıdan. Çimen gerçek 3B'dir ve rüzgârda
  sallanır (`Scripts/World/Cimen.cs`, `Doga/cimen.gdshader`; sıklığı grafik kademesine, rengi ve gürlüğü palete bağlı),
  ağaçlar `Stil/ruzgar.gdshaderinc` ile sallanır. 7 yeni Tripo süsü: `Doga/KAYNAKLAR.md`. Düzelen eski hatalar: huş ve koru
  kartları kendi gölgesiyle ortadan ikiye bölünüyordu (`Stil/toon_kart.gdshader`), çökmüş kule ve kemer gibi modellerin
  normalleri boştu (`tools/meshy/normal_onar.py`), OpenGL yedeğinde iki yüzlü malzemelerin arka yüzü ters ışık alıyordu.
- **Vuruş hissi (0.143.0, Yavuz 22.12.2026):** yalnız görüntü; hasar, menzil ve skill süreleri aynı. Yürürken de vurulur:
  bacaklar yürür, belden yukarısı savurur (`UstGovde.cs`, `SkeletonModifier3D`; Quaternius iskeletinde yok). Vuruş anında
  iki taraf 0,05-0,09 sn duraksar, kamera darbe yönünde hafifçe itilir (`CameraRig.Tepki`), vurulan geri sarsılır
  (`PlayHit`), kıvılcım darbe yönüne saçılır. Silahın ucu hızlanınca iz bırakır (`SilahIzi.cs`, `Silahlar/iz.gdshader`).
  Dövüşten sonra 5 sn (0.190.0: 2,5 sn) dövüş duruşu (`Idle_Combat`). Yarma ve Sersemletme'nin savuruşu artık görünür: temas anı el hızından
  bulunur (`CharacterView.Vurus.cs`, `DegmeAni`); `vurus.json` savuruşun bittiği andır, temas değil. Kamera ile karakter
  arasına kütük, kaya ya da harabe girerse kamera yaklaşır (`World/KameraEngel.cs`; ağaçlar ve şehrin kalesi dışında).
  Deneme: `--oto-test --vurus-hissi` (sunucusuz, `--fixed-fps 60` ile), `--savas` ve `--savas --kamera-engel` (yerel sunucuyla).
- **Sohbet düzeni (0.145.0, Yavuz 22.12.2026):** sohbette yazışmalar, duyurular ve etkinlik haberleri görünür; alınan Gold, eşya,
  XP ve hata gibi bilgi satırları her haritada sağdaki kutuya (`CombatLog`) düşer. Sunucuda `sendSystem` = kutu,
  `sendNews` (`ChatMessage.news`) = sohbet. Pazar kanalını yalnız pazarın haritasındakiler okur ve yazar (`World.sendTrade`).
  Tezgâhın son ilanı bitince ya da tabelada adı geçen mal satıştan kalkınca tabela silinir (`World.listingGone`).
- **Karakter parlaklığı (0.144.0, Yavuz 22.12.2026: "parlaklık nedeniyle seçilmez halde"):** açık renkli cübbe ve zırh güneşte
  1,0'ı aşıp beyaza patlıyor, glow eşiğini geçip hâle yapıyordu. Karakter, NPC, yaratık, binek ve silahta açık renkler
  yumuşak bir omuzla koyulaşır (`Stil/toon_ortak.gdshaderinc` → `canli_renk`, `Stil.Cevir` → `canli`), zırh parlaması
  sınırlıdır; koyu renkler ve çevre aynı. PvP'deki altın kenar çizgisi zayıflatıldı. Deneme: `--oto-test --karakter-isigi`.
- **Hareket geçişleri (0.146.0, Yavuz 22.12.2026):** karakterin ayakları yamaca oturur, gövde dönüşte birden değil 0,3 sn'de
  döner ve içe yatar, kalkışta öne, duruşta geriye eğilir; yerinde dönerken ayaklar sırayla kalkar, ölen karakter yamacın eğimine
  yatar. Yürüme ile koşu arasında adım evresi korunur. Yalnız görüntüdür: hareketin başlaması, konum ve sunucu değişmedi. Katman
  `Scripts/Entities/AyakZemin.cs` (iskelet klibi oynadıktan sonra). Kendi karakterinde her kademede, başka oyuncularda kameraya
  30 m içinde en çok 0 / 4 / 10 kişide açıktır (`GraphicsQuality.Profiller → YuruyusKatmani`); binekte kapalıdır. Deneme:
  `--oto-test --hareket` (`--fixed-fps 60` ile; `--bolum=1..3` ayrı ayrı, `--elf`, `--sinif-kodu=0..3`).
- **Yeni Taş Dev (0.147.0, Yavuz 22.12.2026):** iri üçgenli eski model yerine kızıl kanyon taşından yeni Tripo modeli (12 bin üçgen,
  çatlaklar yüksek kopyadan kabartma). Ağır yürüyüş, koşu, yumruk ve ölüm Mixamo Creature Pack'ten, darbe Tripo'dan. Jungle Taş
  Muhafız aynı modelin yosunlu tonu. Can, hasar, boyut değişmedi. Hazırlama `client-godot/Canavarlar/KAYNAKLAR.md`; deneme
  `--oto-test --canavar-dizisi=tas_dev:1.6` ve (sunuculu) `--canavar-yerinde=tas_dev:1.6:4:400:290`.
- **Zemin, ıslak yüzeyler ve temas gölgesi (0.148.0):** toprak, çimen ve kaya kabartması belirginleşti (Orta ve Yüksek kademe), kabartının dik kenarları koyulaşır, iki zemin dokusunun sınırı bulanık değil taş taş geçer. Su kıyısında koyu ve ışığı yansıtan ıslak bir şerit var, bataklık suyu hafifçe kıpırdar ve göğü yansıtır; lav değişmedi. Karakter ve yaratıkların altına yumuşak bir temas gölgesi eklendi (`TemasGolgesi.cs`), ayakları yere bastıkça koyulaşır; güneş gölgesi olmayan Düşük kademede daha güçlüdür. Güneşe karşı bakınca simsiyah görünen uzak ağaçlar düzeldi: `toon_kart.gdshader`'da `SPECULAR = 0` şart, yoksa Mobile çizicide gök ışığı bozuluyor. Deneme: `--oto-test --canavar-yerinde=kod:boyut:harita:x:z[:su],...`
- **Kale duvarı kamerayı kapatmaz (0.149.0):** şehirde kale, ev ve anıt, düello arenasında arena modeli kamerayla karakterin arasına girince kamera karaktere yaklaşır, yol açılınca geri çekilir (`KameraEngel.cs`; kütük ve kayalarda 0.142.0'dan beri vardı). Büyük modeller 12 metrelik karelere bölünür, üçgen ağaçları arka planda kurulur. Süslerin tamamı her karede taranmıyor, 16 metrelik ızgaradan yalnız yakındakilere bakılıyor. Deneme: `--oto-test --kale-kamera [--arena]`.
- **Şehrin yeni ağaçları (0.149.0):** Meshy kalesinin kendi ağaçları (delik, düz renkli kabuklar, mavi ve gri boyanmış serviler) modelden silindi, yerlerine 89 gerçek dallı ve yaprak dokulu ağaç, çalı ve servi kondu (`SehirAgaclari.cs`, `Doga/Agac`, `Harita/vadi_agac.json`). Modelleri `tools/meshy/agac_uret.py`, silme işini ve yerleşim listesini `tools/meshy/kale_agac.py` üretir. Yaprakta parlama yok (`TOON_YAPRAK`): güneşe karşı beyazlıyordu. Bakmak için: `--oto-test --bak=x,y,z:x,y,z;...`.
- **Şehrin zemini (0.149.0):** Kalenin yerleri artık Meshy'nin bulanık rengiyle değil gerçek taş döşeme ve çimen dokusuyla çiziliyor (`Kale/meshy_detay.gdshader`); hangisi olduğunu Meshy'nin rengi söyler, sınır gürültüyle dağılır, çimen taşların arasından çıkar. Eskiden zeytin yeşili yerlere de taş deseni biniyordu. Meydanın testere dişli kenarına 283 taşlık bordür kondu (`Harita/vadi_bordur.glb`), havada kalan bahçe kenarları yamaçla yere indi (`tools/meshy/kale_kenar.py`). Yürünen yer ve yükseklik değişmedi.
- **Kale duvarları (0.149.0):** Duvarlarda Meshy'nin bulanık koyu lekeleri yakında silikleşir, gerçek taş duvar dokusu 40 m'ye kadar tam, 110 m'de söner (eskiden 22-60 m). Dokunun yönünü yüzün kendi yönü seçer, basamak ve duvar diplerinde çizgi çizgi uzamıyor. Kırık yerlerin arkasından gökyüzü görünmesin diye yalnız yürünen yerlerden görülen arka yüzlerin ters kopyası eklendi (`tools/meshy/kale_arka.py`, ~14 bin üçgen); sarayın havada duran terasının altına taş duvar indi (`kale_kenar.py`).
- **Kaledeki kayalar (0.149.0):** Kule ve saray diplerindeki kayalarda taş duvar deseni vardı; artık yosunlu kaya dokusu (`mossy_rock`) var. Kaya olan köşeleri `tools/meshy/kale_kaya.py` köşe rengine yazar, `Kale/meshy_detay.gdshader` okur.
- **Kamp, araba, maden ve harabe eşyaları (0.150.0):** Ortam kümelerinin (`Doga/kumeler.json`) eksik 14 modeli tamamlandı: yıkık at arabası, bez çadır, alevli kamp ateşi, odun yığını, baltalı kütük, sandık, tekerlek, saman, el arabası, maden girişi ve vagonu, kırık sütun, dikili taş; yıkık duvar için eldeki `Kit_YikikDuvar` kullanıldı. Küçük eşyaları `tools/meshy/kume_model.py` kredisiz üretir. Alev Jungle'ınkiyle aynı (`"alev"` alanı).
- **Jungle girişi hafifledi (0.150.0):** Sık süsler 256 m'lik parçalar yerine 40-80 m'lik parçalarda çizilir, uzaktaki eğreltiler erken kaybolur (`Nature.Theme.Hucre`, `KucukOran`). Orta ayarda girişte 1,16 milyondan 583 bin üçgene, Sarmaşık Yolu'nda 1,37 milyondan 788 bine indi (bilgisayarda ölçüldü); çizim çağrısı 67'den 98'e çıktı.
- **Orman ve Bataklık hafifledi (0.151.0):** Jungle'daki yöntem (`Nature.Theme.Hucre = 64`, `KucukOran = 0.6`) bu iki haritada da açık: süsler 256 m yerine 64-128 m'lik parçalarda çizilir, uzaktaki küçük bitkiler erken kaybolur. Alçak kamerayla Orta ayarda Orman girişi 611 binden 120 bin üçgene, ormanın içi 653 binden 328 bine; Yüksek'te en ağır nokta 1,14 milyondan 522 bine indi. Bataklık girişi 304 binden 114 bine indi (bilgisayarda ölçüldü). Çayırlar'da kazanç azdı (%16'ya kadar), orada kapalı.
- **Gerçekçi eğrelti (0.152.0):** Orman, Bataklık ve Jungle'daki kızıl, kaba eğrelti modeli yerine gerçek yaprak fotoğraflı iki yeni model (`Kit_Egrelti_a/b`, Poly Haven CC0, `tools/meshy/egrelti_uret.py`). Rüzgârda sallanır, yerleri değişmedi (`Decor.Yerine`). Üçgeni daha az: Jungle girişi Orta ayarda 583 binden 377 bine indi (bilgisayarda ölçüldü).
- **Daha hafif güneş gölgeleri (0.153.0):** gölge, görünen modelin tam ayrıntılı haliyle çiziliyordu; şehir meydanında karedeki üçgenlerin yarısı gölgeye gidiyordu. Artık ağaç, kaya ve büyük süslerin gölgesini aynı modelin sade kademesi (`Scripts/World/GolgeVekili.cs`), kaleninkini elle sadeleştirilmiş görünmez bir model (`Harita/vadi_kale_golge.glb`, `tools/meshy/kale_golge.py`) düşürür. Kanyon ve Kül'de süsler 64 m'lik kümelere bölündü. Orta ayarda şehir meydanı 917 → 703 bin, Kanyon girişi 169 → 64 bin, Kül girişi 103 → 39 bin üçgen. Ölçüm tablosuna `golge_cizim` ve `golge_ucgen` eklendi. Telefonda kare hızı ölçülmedi.
- **30 silahın kendi modeli (0.154.0):** Geçici (ortak, boyanan) modelde kalan 30 silahın hepsi kendi Tripo modelini ve 3B ikonunu aldı: 5 kılıç, 5 hançer, 6 asa, 8 Zekâ topuzu, 6 gürz. Silah başına ≤ 4000 üçgen, 512 px doku, kabartma. Stat, fiyat ve düşme oranları değişmedi. Bakmak için `--oto-test --tripo-silahlar`; sayfadan ayırma `tools/meshy/silah_pisir.py`.
- **Gerçekçi kır çiçekleri, hafif şehir ağaçları (0.155.0):** Çayırlar ve Orman'daki kaba lavanta ve beyaz çiçek yerine gerçek çiçek fotoğraflı iki model (`Kit_CicekMor`, `Kit_CicekBeyaz`; Poly Haven CC0, `tools/meshy/cicek_uret.py`, 1800 ve 1500 yerine 1220 üçgen). Şehrin 89 ağaç ve çalısı 48 m'lik kümelere bölündü (görünmeyen çizilmez), gölgeleri sade bir örgüden düşüyor (`SehirAgaclari.cs`). Orta ayarda şehir meydanı 703 → 511 bin üçgen, çizim çağrısı 101 → 117.
- **21 unique silahın kendi modeli (0.156.0):** Kutu, boss ve Şans Çarkı'ndan çıkan 21 unique silah (Sapphire Edge, Ruby Drake, Frostbite, Flamecaller, Fortune Blade...) ortak boyanan modeller yerine kendi Tripo modelini ve 3B ikonunu aldı: 5 kılıç, 5 hançer, 5 asa, 5 Zekâ topuzu, 1 gürz. Artık hiçbir eşya `ozel_*` ortak modelini kullanmıyor. Stat, fiyat ve çıkma oranları değişmedi. Bakmak için `--oto-test --tripo-silahlar --sira=5..8`.
- **Gerçekçi mantar, kütük ve taşlar (0.157.0):** Çayırlar, Orman, Bataklık, Kül ve Jungle'daki mantarlar, kütük, kesik gövde, yosunlu taş ve fosforlu yeşil yosunlu devrik ağaç yenilendi. Kütük, gövde, taş ve devrik ağaç gerçek taramalardan (Poly Haven CC0), yosun ambientCG'den (CC0), mantarlar matematikle kurulan modellerden (`tools/meshy/orman_uret.py`). Model adları ve yerler aynı; üçgen sayısı benzer (kütük ve taş azaldı, mor ve turuncu mantar 1000-1200 yerine 1287-1422). Kredi harcanmadı.
- **Yeni iksir ikonları (0.158.0):** Sekiz Can ve Mana iksirinin düz simgesi yerine Tripo şişe modellerinden çizilmiş ikon geldi: küçük, orta, büyük ve dev boyun her biri ayrı şişe, can kırmızı, mana mavi (`tools/esya-ikonlari/iksir_ciz.js`). Fiyat ve doldurma miktarları değişmedi.
- **Set dışı nadir zırhlar (0.159.0):** set dışındaki 51 nadir/unique/eski zırhtan 20'si kaldı (5 gövde, 5 kask, 5 eldiven, 5 çizme) ve hepsi kendi Tripo modelini ve 3B ikonunu aldı (gövdeler insan ve elf için ayrı, toplam 25 model). Silinen 31 parça oyuncuda varsa giriş yapınca set parçasına döner, artısı korunur: eski seviyesi 1-24 olan Gümüş, 25-39 Altın Kakmalı, 40+ Mithril (`RareArmorMigration`, `gamedata/silah_gocu.go`). Boşalan düşmelerin 5'i ve iki kutu Gümüş set parçası verir (havuz `gumus_zirh`). Uzun eldiven/çizme kola ve bacağa oturur, altındaki zırh parçası, kaskın altındaki saç ve cübbenin altındaki çizme koncu çizilmez (`CharacterGear.cs`). Bakmak için `--oto-test --giyim-vitrin=sinif:buyucu,kask:kask_kul_cadisi,zirh:zirh_alev`.
- **Koşuya kalkış ve duruş (0.161.0):** Yavuz'un Mixamo'dan gönderdiği "Run To Stop" klibi dört sınıfa ve iki ırka aktarıldı (`mixamo/ortak/kos_dur.fbx`; sağ ayak öndeyken aynası `kos_dur_ayna`). Koşan karakter durunca ön ayağını basıp çömelerek yavaşlar, doğrulur, beklemeye birer adımla geçer. Kalkışta yürümeye uğramadan öne yatarak hızlanır. Oyunda konum yine anında değişir (sunucuya giden de, hız da aynı); görünen gövde 0,12 sn geriden gelir ve duruşta kalan yolu klibin kalça yoluyla kapatır (`CharacterView.Kosu.cs`, `vurus.json` → `kalan`). Öne basan ayak yerde kilitlenir (`AyakZemin.Kilitle`). Dururken saldırınca beklenmez, saldırı üst gövdede hemen başlar. Duruşta ayağın kayması ortalama 64 cm'den 9 cm'ye indi. Deneme: `--oto-test --hareket --bolum=4` (`--headless` ile yalnız ölçer).
- **Yeni scroll ve tılsım ikonları (0.160.0):** Beş Scroll, beş Buff Scroll (SC) ve Koruma Tılsımı Tripo modellerinden çizilmiş ikon aldı: renkli kurdeleli rulo, sınıf yükseldikçe artan şimşek, SC'lerde kılıç/kalkan/kalp mührü (`tools/esya-ikonlari/scroll_ciz.js`). SC'lerin ve tılsımın önceden ikonu yoktu.
- **SC'lere ayrı ikon, Atak SC Şans Çarkı'nda (0.162.0):** Beş Buff Scroll (SC) yükseltme scroll'larından ilk bakışta ayrılan çerçeveli, renkli zeminli ikon aldı: Atak'ta scroll tutan zırhlı yumruk, Defans'ta kalkan, Can'da kalp mühürlü açık ferman; düello sürümleri gümüş çerçeveli. Atak SC artık Şans Çarkı'ndan çıkar: 1 tane %8, 10 tane %2,5 (Can ve Defans SC ile aynı). Pay Dev Can İksiri diliminden alındı (%25 → %14,5); çark 18 dilim oldu.
- **Yeni yaratıklar, şehir halkı ve vuruşlar (0.172.0):** eski çizgi film modelli yaratıkların (haydutlar, goblinler, kertenkele adamlar, harpiler, tavşan, tilki, akbaba, yarasa, ejder yavrusu, gulyabani, ustabaşı) ve şehir NPC'lerinin yerine gerçekçi modeller geldi (`tools/tripo/`, `Canavarlar/KAYNAKLAR.md`). İnsansı yaratıklar gerçek vuruş klipleriyle, çoğu iki ayrı saldırıyla dövüşür; ellerindeki silah (`Canavarlar/Silah/`) ölünce yere düşer. Dört ayaklılar kovalarken dörtnala koşar, adımları hızlarına uyar (`MonsterView.KlipHizi`, ölçüm `tools/tripo/klip_hizi.py`). NPC'lerin sakin bekleme ve selam klipleri `tools/tripo/npc_bekleme.py` ile yazılır. Kalabalık dövüşte canavarlar iç içe girmez, hedefin çevresine dizilir: yalnız görünen yer kayar, menzil ve sunucu aynı (`YaratikYeri.cs`). Karakterin önüne giren huş ve koru ağaçları seyrelir (`Stil/toon_kart.gdshader`, `--oto-test --agac-arkasi`). Kızıl Kanyon ve Kül Dağları'nda öbek öbek kuru ot biter (`bolge_paletleri.json` → cimen). Ganimet sandığının ışığı (`Stil/ganimet_isigi.gdshader`) ve Sınır Savaşı'nın dalgalanan bayrağı (`Stil/bayrak.gdshader`) yenilendi. Büyücü ve Sağlıkçı normal saldırıda tek hareketi tekrarlamaz; Güç topuzuyla Sağlıkçı topuz savurur (`CharacterView.OlaganSaldirilar`). Büyü efektleri yenilendi (hazırlıkta elde alev, buz ya da yıldırım toplanır; Mana Kalkanı kabuğu, Yer Sarsıntısı çatlakları; Arkadan Vuruş ve Gölge Vuruşu'nda hilal kesik, Atılım'da toz dalgası; alan halkası duvara tırmanmaz; `Stil/efekt_*.gdshader`, `Scripts/Entities/ElementFx.Gorsel.cs`): alevli ateş topu ve meteor, dallanan yıldırım, kristal buz, yerde is ve kırağı; süre, yarıçap ve parçacık sınırı aynı, gölgelendiriciler yükleme ekranının arkasında bir kez çizilip ısıtılır (deneme `--elementler`, `--alan-efekt`). Silah izi ucun yolunda ince bir çizgi (`Silahlar/iz.gdshader`), Jungle aşama kapısı sivri kazık ve yapraklı sarmaşık (`JungleGateView.cs`, deneme `--jungle --kapi`), Işık Perisi gerçek model (`client-godot/Yardimcilar/`), bataklık suyu alçak güneşte bembeyaz yanmaz.
- **Klan Kale Savaşı (0.174.0):** pazar 22.00'de dört klan (kalenin sahibi ve üç rakip, klan başına 15 kişi) Taht Vadisi'ndeki (11. harita) kale için 40 dakika savaşır. Aynı ırktan klanlar da birbirine vurur; SC kapalıdır, herkes aynı güçlendirmeyi alır, ölen bir şey kaybetmez. Taht ve üç savaş kulesi puan getirir, son 10 dakika iki kat sayılır; süre bitince en çok puanı olan klan kalenin sahibi olur, sancağı Aurelia'nın güney kapısında ve meydanında bir hafta dalgalanır. Lider ya da yardımcı Etkinlikler → Kale Savaşı'ndan kaydettirir. Bütün sayılar `server/data/etkinlikler.yaml` → `kale`; sunucu `castle.go` (kayıt, kadro, ödül), `castle_war.go` (kapılar, halkalar, puan); istemci `Scripts/World/KaleSahnesi.cs`, `KaleBayragi.cs`, `Scripts/UI/KalePanel.cs`, `KalePencere.cs`. Kale modeli `tools/meshy/kale_savas.py`. GM denemesi: `/kale SANİYE [DAKİKA]` botlu bir savaş açar (ödül verilmez, gerçek sahip değişmez), `/kale bitir` bitirir; ekran görüntüsü `--oto-test --tek-harita --isim=Yavuz --kale-savasi` (seçenekler `Scripts/Dev/KaleTest.cs` başında).
- **Şehre serpiştirilmiş çiçekler (0.181.0, Yavuz 23.12.2026):** şehrin yeşil ağaçlarından dördü pembe çiçekli ve birbirinden uzak, Agora'nın kuzey girişinin iki yanında kalenin renklerinde kısa flama ipi, beş taş çiçek saksısı, havada tek tük beyaz taç yaprağı, surların içinde biraz daha sıcak ışık (`1_sehir` paleti). Bilerek az ve sakin: ilk deneme (28 pembe ağaç, bütün meydanı saran yuvarlak fenerler) fazla geldi ve Japon havası verdi, çiçekli kemer de meydanda tek başına sırıttı. Yerler `client-godot/Harita/vadi_sus.json`'da, kod `Scripts/World/SehirSusleri.cs`. Yalnız görüntüdür, çarpışma ve oyun kuralı değişmez. Ağaç tacı kameranın ya da karakterin önüne gelince yapraklar seyrelir. Araçlar `tools/meshy/cicekli_uret.py` ve `sehir_sus.py`.
- **Kale girişindeki dev at heykelleri (0.182.0, Yavuz 23.12.2026):** güney kapısının önünde karşılıklı şaha kalkmış, zırhlı iki taş at. Kaideleriyle 30 m, kulelerden (24,5 m) yüksek; şehir meydanından da surların üstünden görünür. Yerleri `client-godot/Harita/vadi_sus.json → heykel`, kaidelerin yürünmez kutuları `server/data/haritalar.yaml → engeller` (ikisi birlikte değişir; sunucu kutuları istemciye gönderir). Model Tripo, taş dokusu ve kaide `tools/meshy/dev_at.py`.
- **Savaşçı daha heybetli (0.176.0, Yavuz 23.12.2026):** Savaşçı (insan ve elf) diğer sınıflardan iri görünür: omuz aralığı ×1,16, göğüs ×1,20, üst kol ×1,22, bacak ×1,14, boy ×1,05; baş aynı oranda kalır. Modeller ve zırhlar değişmedi: genişletme derinin kemiğe bağlandığı yerde yapıldığından gövde ve bütün zırhlar birlikte genişler (`Scripts/Entities/CharacterView.Cusse.cs`, değerler `CusseKemik`, `CusseOmuz`, `CusseBoy`). Yalnız görüntüdür; çarpışma, menzil, hız ve hasar aynı. Önce/sonra denemesi: `--oto-test --cusse [--set=altin,titan] [--elf] [--binek]`; eski hâliyle çalıştırmak için `--cusse-yok`.
- **Kiralık parti üyeleri (0.177.0):** parti bulamayan oyuncu Menü → Parti'den 24 saatliğine en fazla üç bot kiralar (Savaşçı, Hançer ya da Okçu Çevik, Büyücü, Sağlıkçı). Bot oyuncunun seviyesinde gelir, onunla birlikte seviye atlar, dükkân eşyası giyer ve oyuncudan zayıftır. Oyuncuyu izler, yalnız oyuncu Saldır'a basınca (ya da hasar skill'i atınca) onun hedefine saldırır, o bırakınca durur; ölürse 60 saniye sonra döner. XP, Gold ve ganimetin hepsi oyuncunundur. Gerçek oyunculu partide, PvP haritasında, düelloda, Kale Savaşı'nda ve etkinlikte botlar ortadan kalkar, sonra kendiliğinden gelir. Agora'da surların içinde de dolaşmazlar (Yavuz 26.12.2026, yalnız sunucu; `kiralik.sur_ici`): şehirde kiralanır, oyuncu surlardan çıkınca yanına gelir, süre işlemeye devam eder. Fiyat seviyeyle artar (`fiyat × (botun seviyesi/60)^fiyat_ussu`), botun seviyesi 45'i geçmez (0.178.0; oyuncu hangi seviyede olursa olsun kiralar). Bütün sayılar `server/data/genel.yaml` → `kiralik`; sunucu `kiralik.go`; boss ölçümü `KIRALIK_SIM=1 go test ./internal/game -run TestHireSim -v`; oyunda deneme `--oto-test --tek-harita --isim=Yavuz --kiralik`.
- **Süreli kostüm: Warie Seti (0.183.0, Yavuz 23.12.2026):** Knight Online'daki Valkyrie seti gibi, gerçek zırhın üstüne giyilen iki parça: Warie Kaskı ve Warie Zırhı (zırh gövdeyi, kolları, elleri ve ayakları kaplar). Takarken tek bonus seçilir, sonradan değişmez: tam set her seviyede can +300 ya da defans +40 ya da atak +%3. Alttaki eşyalar çalışmaya devam eder. Şans Çarkı'ndan 7 günlük parçalar çıkar (kask %1, zırh %0,5; Dev Can İksiri dilimi %13'e indi, çark 20 dilim). Aynı parça süreyi uzatır; kostüm gizlenince bonusu sürer; istendiği an çıkarılıp çantaya konur, seçilen bonus ve süre eşyada kalır (çantadayken bonus vermez, süre işler; 0.186.0); Düello Sezonu'nda sayılmaz. Bağlı eşya (`bagli: true`) takas, pazar, posta ve satışa kapalıdır. Karakter penceresinde sağ altta iki kostüm yuvası var. Sayılar `server/data/kostumler.yaml`; sunucu `costume.go`, istemci `GameDB.VisibleGear`, `CharacterGear.KostumUygula`. Dört sınıfın da kendi modeli var (Çevik 0.184.0, öbürleri 0.186.0; `zirh_warie_<sınıf>.glb`, `kask_warie_<sınıf>.glb`); elfin seti ayrıdır (0.188.0, sonunda `_elf`: parlak gümüş, yaprak biçimli plakalar). İnsanınki siyah çelik, gümüş kanat tüyleri, kendiliğinden parlayan mor taşlar (`Stil.MucevherliDoku`). Deneme: `--oto-test --tek-harita --isim=Yavuz --sinif=2 --kostum`.
- **Her kask, eldiven ve çizme karakterde görünür (0.187.0, Yavuz 23.12.2026):** kendi 3B dosyası olmayan 51 parça (Altın Kakmalı, Mithril, Sağlıkçı'nın Gümüş Pullu'su ve Valor/Titan/Dragonlord eldiven ve çizmeleri) yalnız aynı setin zırhıyla görünüyordu. Artık setin tam zırhından alınıp her zırhla ve zırhsız takılıyor. Ayrıntı: `client-godot/Giyim/OKU.md`.
- **Kask kendi baş dolgusuyla oturur (0.189.0, Yavuz 23.12.2026):** kask artık karakterin saçının ve kulağının üstüne konmuyor. Kendi modeli olan kaskta karakterin başı, ten rengi aynı kalarak kaskın iç duvarına göre küçülüyor (hiçbir yerden taşmaz); tam zırhtan alınan kask (Altın Kakmalı, Mithril, Gümüş Pullu) giyenin başına göre 1,12-1,4 kat büyütülüp baş tepesine oturtuluyor. Ayarlar `client-godot/Scripts/Entities/CharacterGear.KaskDolgu.cs`; bütün kaskların görüntüsü: `--oto-test --kasklar [--zirh=mithril|yok] [--elf]`.
- **Dik bekleme duruşu (0.190.0, Yavuz 23.12.2026):** karakterler beklerken kambur ve yana dönük durmuyor. Boşta gövde dik, baş karşıda (dizler 37° → 15°, baş eğimi 14° → 0°; yaylı Çevik 30° → 0°), kılıç ve hançer yanda ucu aşağıda, asa ve topuz dik tutulur. Vuruştan sonraki dövüş beklemesi 5 yerine 2,5 saniye sürüyor ve dikleşti, kollar hazır kalır. Klipleri `tools/tripo/karakter_bekleme.py` yazar (silah yönleri `SILAH`, eski klipten kalan pay `DOVUS`, `YAY`); görüntü ve ölçüm: `--oto-test --bekleme`.
- **Yaratıklar daha çabuk yeniden doğar (Yavuz 23.12.2026):** Knight Online ile kıyasa göre, en düşük seviyesi 28 ve altı olan sıradan yaratıklar en çok 30, üstündekiler 35 saniyede doğar (önce 60 saniyeye kadar çıkıyordu). Elit (10 dk), bölge bekçisi ve bosslar aynı. Ayar: `server/data/canavarlar.yaml` → `yeniden_dogma`.
- **Harita bossları güçlendi (Yavuz 23.12.2026, yalnız sunucu):** 25. seviye ve üstündeki dört boss (Kiklop, Kara Cam Kolosu, Lav Titanı, Kül Ejderi) 3-4 kişilik gruba göre: canları 8-20, saldırıları 3,5-6 katına çıktı, hızları 6,5 m/sn. Demir Aygır ve Yılan Kraliçesi oyun başında kimse pes etmesin diye eski can, saldırı ve zırhlarının yalnız 2 katı. 10 saniye kimseye yetişemeyen boss evine döner ve canı dolar. Ölçüm: `BOSS_SIM=1 go test -run TestBossSim -v -timeout 40m ./internal/game` (`internal/game/boss_sim_test.go`).
- **Savaşçı'nın ve hançerli Çevik'in canı arttı (Yavuz 23.12.2026, yalnız sunucu):** Knight Online'daki gibi Büyücü'nün canının yaklaşık 1,5 katı oldu: 60. seviyede Göksel +7 ve Can SC ile 4.856 → 5.918 (Büyücü 3.957). Hançerli Çevik'in canı 4.467 → 4.821 (yalnız hançer takılıyken; yaylı Çevik 4.467 kalır). Büyücü ve Sağlıkçı değişmedi. Değerler `server/data/siniflar.yaml` → `hp_seviye_basi` (Savaşçı 24 → 42) ve `hancer_hp_seviye_basi` (Çevik 25), her seviyede işler.
- **Normal vuruş (R) zayıfladı (Yavuz 24.12.2026, yalnız sunucu):** Saldır butonunun kendiliğinden yaptığı vuruş eski hasarının %60'ını verir; skill kadar vuruyordu. Skill'ler, canavarların vuruşu, düello maçı ve kale kapısı değişmedi. Değer `server/data/genel.yaml` → `dovus.normal_vurus_orani` (1 = eski hâli).
- **Zırhlar karakterde temiz durur (0.194.0, Yavuz 24.12.2026, gece çalışması):** 74 sınıf, ırk ve set görünümü dört yandan, koşarken ve vururken denendi. Zırhın içinde kalan ikinci çene, sakal ve saç gizlenir; Gümüş, Altın Kakmalı ve Mithril kukuletası kendi zırhından yırtılmadan devam eder; kask yokken yaka düz biter (`CharacterGear.YakaKes.cs`). Büyücü şapkaları ve Çevik kaskları başa oturur, Titan tacı göze inmez, çıplak eldeki ince eldiven bilekte düz biter. Koşarken diz cübbeyi, Valor pelerininin astarı dış yüzü delmez. Sağlıkçı Valor başlığı ve Savaşçı Dragonlord miğferinin modeli ve ikonu yeni (50 Tripo kredisi). Yalnız görünüm değişti. Deneme: `--oto-test --zirh-turu`. Ayrıntı: `client-godot/Giyim/OKU.md`.
- **Cübbe etekleri ve kask içi (0.196.0, Yavuz 24.12.2026, gece çalışması):** Büyücü ve Sağlıkçı'nın 24 cübbesinde etek koşarken parçalanmaz, tek kumaş gibi savrulur (`tools/meshy/etek_yumusat.py`). Savaşçı ve Çevik'in Dragonlord ve Titan, Çevik'in Valor kaskında göz delikleri düz ten rengi yerine gölgeli görünür. Yalnız görünüm değişti.
- **Elf taçları (0.201.0, Yavuz 24.12.2026, gece çalışması):** Elf Büyücü'nün Gümüş, Altın Kakmalı ve Mithril, elf Sağlıkçı'nın Gümüş, Altın Kakmalı ve Mithril tacı ayrı model oldu (Tripo, 125 kredi). Eskiden taç takınca karakter başka bir yüze ve saça dönüşüyordu; artık kendi yüzü, saçı ve kulaklarıyla kalır. Elf Büyücü nadir cübbesinin omzundaki delik kapandı. Yalnız görünüm değişti. Ayrıntı: `client-godot/Giyim/OKU.md`.
- **Altın set altın renginde, karışık giyim (0.213.0, Yavuz 24.12.2026, gece çalışması, yalnız istemci):** Altın set Savaşçı'da ve insan Çevik'te gümüşle karışmaz, çanta ikonları da altın. Gümüş kask, eldiven ve çizme başka zırhla giyilince setin kendi parçaları görünür (eski kaba modeller kaldırıldı). İnsan Büyücü'nün şapkası ve insan Sağlıkçı'nın Mithril tacı gözlere inmez. 20 cübbede etek ucu ve astar koşarken düzgün durur. Ayrıntı: `client-godot/Giyim/OKU.md`.
- **Karakter penceresinde parlak metal (0.215.0, 24.12.2026, gece çalışması, yalnız istemci):** karakter penceresi, karakter seçme ve oluşturma ekranındaki zırhlar koyu durmuyor, gümüş, altın ve çelik plakalar ışığı yansıtıyor (`KarakterVitrin.cs`).
- **Kalabalıkta hafif zırh, avuçta yay (0.224.0, 24.12.2026, gece çalışması, yalnız istemci):** zırhın altında kalan görünmez gövde artık her karede işlenmiyor: 32 zırhlı oyuncuda işlenen köşe 1,23 milyondan 461 bine, çizim çağrısı 1023'ten 789'a indi (`CharacterGear.Ciz`, ölçüm `--kalabalik-olcum`). 16 yayın hepsi avucun içinde durur, ters tutulan Valor, Titan ve Dragonlord yayları düzeldi; Savaşçı'nın gürzü ve çekici önkolun içinde kaybolmaz (`CharacterWeapon.YayKabza`, deneme `--silah-turu`).
- **Hata düzeltmeleri (0.192.0, 24.12.2026):** telefonun saati yanlışken davet pencereleri görünmüyor, etkinlik geri sayımları şaşıyordu; kalan süreler artık sunucunun saatiyle hesaplanır (`client-godot/Scripts/Net/SunucuSaati.cs`, Ping/Pong'dan ölçülür; yeni bir geri sayımda cihaz saati değil `SunucuSaati.SimdiMs` kullanılır). Takasta karşı teklif değiştikten sonraki 1,2 saniyede kabul edilemez (`trade.go tradeLookTime`): son anda eşyasını çeken biri kandıramasın. Engellediğin oyuncu klan daveti yollayamaz; bakılan bir parti ya da klan davetinin yerine başkasınınki geçmez. Aşınmış eşya yer değiştirmeyle de bankaya giremez. Jungle'a başvurduktan sonra çıkıp giren oyuncunun başvurusu geçerli kalır.
- **Arayüzün yeni görünümü (0.191.0, Yavuz 24.12.2026, gece çalışması):** oyunun kendi yazı tipleri (başlıkta Philosopher, gerisinde Barlow Semi Condensed; `client-godot/Yazi/`), altın çerçeveli pencereler, kabartmalı düğmeler, çökük eşya yuvaları (`client-godot/Arayuz/`, `tools/arayuz/doku_uret.py` çizer; kodda `UiDoku`, `UiYazi`). Küçük yazılar 28 → 30, normal 34 → 36. Pencereler sağ üstte yuvarlak × ile kapanır, 0,12 sn'de belirir. Çantada **Sırala** (yığınları birleştirir, türe ve dereceye göre dizer) ve doluluk sayısı; takılıdan iyi eşyada yeşil ok. Karakter penceresinde + adımı 1/10/50. Eşya kartında ilk iş altın, Sil kırmızı. Dövüş kaydı ve sohbet zemini hep görünür (sönmeleri 0.237.0'da kaldırıldı, Yavuz 24.12.2026). Bütün pencereleri görmek: `--oto-test --tek-harita --arayuz --hizli [--dolu --isim=Yavuz] [--bolum=canta,pazar]`, NPC pencereleri `--npc-turu --hizli`.
- **Karşılaştırma, hedef rengi, sade harita, pazar süzgeci (0.193.0, 24.12.2026, gece çalışması):** eşya kartının sağında **Takılı olan** ve değer değer fark (`GameDB.Karsilastir`; sınıfına uymayan eşyada yok). Karakter penceresinde XP çubuğu, yalnız olan eşya bonusları. Can çubuğu 24 → 34, mana 20 → 27, hedef canı 30 → 36. Hedef canavarın adı seviye farkına göre renkli (`SeviyeRengi`: +5 kırmızı, +2 turuncu, denk sarı, −5 yeşil, −9 gri) ve XP/nadir eşya azalınca altında yazar. Büyük haritada seviye dairenin içinde, ad bir yerde; bölge düğmelerinde seviye aralığı; canavar listesinde **Git** (oraya yürür, saldırmaz). Pazarda tür düğmeleri ve **Bana uygun**. Geçitte "Seviyene uygun / Sana zor". Sayılar her yerde 1.250.000 biçiminde (`UiKit.Sayi`). Denemelerde `--hizli` oyuna girdikten sonra 3B çizimi kapatır.
- **Yeni ikonlar, boş listeler, okunur yetenek isimleri (0.197.0, 24.12.2026, gece çalışması):** menü ve ana ekran ikonları `client-godot/Simgeler/arayuz/*.svg` dosyalarından gelir (game-icons.net, yazarlar CREDITS.md); `HudArt.DrawIcon` dosya yoksa eski çizgiyle çizer. Atılım artık koşan boğa (eski resim pildi), Koşucu Kartal kartal başı. Boş pazar, arkadaş ve posta listesinde ortada ikon ve ne yapılacağı yazar (`UiKit.BosDurum`). Yetenekler penceresinde isimler kesilmez, iki satıra iner. Klan seviyeleri beş kart. En üst seviyede menü EXP %100 gösterir. Saldır düğmesi, yuvarlak düğmeler ve altın halkalar doku oldu (`HudArt.Daire`, `tools/arayuz/doku_uret.py` → `daire`); kilitli skill koyu ve sönük, üstünde kilit yok, altında nedeni yazar.
- **Davet kutuları, seviye duyurusu, parti listesi (0.202.0, 24.12.2026, gece çalışması):** parti, klan, takas ve arkadaşlık isteği aynı kutudan türer (`DavetPaneli.cs`: ikon, süre çubuğu, Reddet / Kabul Et). Seviye atlama ve bölüm sonu duyurusunun arkasında altın ışık (`Kutlama.IsikCiz`). Parti listesinde satır 48 → 60, yazı 18 → 23 (beşten kalabalıkta 48 ve 20; sekiz kişide kendi satırın yazılmaz, liste skill yuvalarına binmesin). Dövüş kaydında yazı 20 → 24; kutu kaybolduktan sonra eski satırlar geri gelmez. Sönen hasar yazısının siyah dış çizgisi de söner. Denemeler: `--arayuz --bolum=davet_parti,davet_klan,davet_takas,duyuru_seviye`, `--bolum=hedef` artık dövüşü ve sandığı da çeker, ölüm ekranı `--yol-oneri --olum-ekrani`.
- **Karakter oluşturmada yetenekler, pazarda yeşil ok (0.210.0, 24.12.2026, gece çalışması):** Yeni Karakter ekranında seçilen sınıfın bütün yetenekleri ikonlarıyla durur; dokununca adı, açıldığı seviye ve açıklaması sağda yazar (veri açılıştaki önbellekten, `DunyaOnbellek`). Pazar listesinde ve tüccarda takılıdan iyi eşyanın resminde çantadaki yeşil ok çıkar (`OneriKarti.Fayda`). Deneme: `--oto-test --giris`.
- **Nöbet Kulesi (0.281.0, gece çalışması 26.12.2026):** Etkinlikler → Nöbet Kulesi. Tek kişilik, 10. seviyeden itibaren, sınırsız giriş; harita `kule` (id 13), her oyuncu kendi örneğinde. Kat temizlenince üç lütuftan biri seçilir, her 5. kat bekçi; ölünce ya da süre dolunca çıkış biter (ceza yok). Günlük sandık, ilk kez ödülü, haftalık sıralama (world_state kaydında), haftanın laneti. Bütün sayılar `server/data/kule.yaml`; kod `internal/game/kule.go`, `lutuf.go`, istemci `KuleSahnesi.cs`, `KulePencere.cs`, `LutufSecimi.cs`, `KuleGostergesi.cs`. Ölçüm: `KULE_SIM=1 go test ./internal/game -run TestKuleSim -v`; deneme: `--oto-test --tek-harita --isim=Yavuz --kule` (`--kule-yalniz=gok|alan`); GM: `/kule`, `/kule 15`, `/olmez`.
- **Hazine Haritaları (0.286.0, gece çalışması 26.12.2026):** 10. seviyeden itibaren kendi seviyesine yakın yaratık kesen oyuncu arada bir harita bulur (günde en çok 4, karakter kaydında durur, eşya değildir). İpucu ve arama çemberi → pusula → KAZ → nöbetçiler → sandık; sandıktan yeni durak çıkabilir, son durak Kadim'dir. Bütün sayılar `server/data/hazine.yaml`; kod `internal/game/hazine.go`, istemci `HazineGostergesi.cs`, `HazineYeri.cs`, `HudScreen.Hazine.cs`. Kesin yer istemciye ancak oyuncu üstüne gelince gider. Ölçüm: `HAZINE_SIM=1 go test ./internal/game -run HazineSim -v`; deneme: `--oto-test --tek-harita --isim=Yavuz --hazine`; GM: `/hazine`, `/hazine kadim`, `/hazine git`, `/hazine yen`.
- **Nöbet Kulesi dengesi (0.286.0):** lütuflar güçlendi; `sinif_saldiri` (kuledeki yaratık saldırısının sınıf katı) dört sınıfı yakın katlara getirir; aynı gün yeniden temizlenen kat `tekrar_pay` (0,4) kadar Gold ve XP verir; bağlantısı kopan çıkışta toplam `kopma_sn` (90) beklenir. Sınıfların kendi değerleri değişmedi. Lütuf ölçümü: `TestKuleLutufSim`.
- **Büyük saldırılar (0.281.0):** boss ve bekçiler önce yerde alan gösterir (daire, koni, çizgi, halka), alan dolunca içindekiler vurulur. Tablo `server/data/saldirilar.yaml`, kod `internal/game/uyari.go`, istemci `YerUyari.cs` (`GroundWarning`).
- **Haftalık hedefler ve dinlenme payı (0.281.0):** `server/data/hedefler.yaml` (Görevler → Haftalık, `hedef.go`); `genel.yaml` → `dinlenme` (oyunda olunmayan saat başına seviyenin %0,6'sı, en çok %30, o kadar XP iki kat gelir).
- **Süreli zindan: Unutulmuş Mahzen (0.266.0, Yavuz isteği 25.12.2026):** Etkinlikler → Unutulmuş Mahzen → Aç. 1-4 kişi, 10. seviyeden itibaren günün her saatinde girer; partide lider başlatır (üyelere davet), partisiz oyuncu kiralık üyeleriyle girebilir. Her grup haritanın (`mahzen`, id 12) kendi örneğinde oynar: beş oda, odadaki yaratıklar ölünce sonraki kapı sarsılıp yere gömülür (0.295.0: oyuncu kapıya bakınca başlar, bakmazsa 5 sn sonra; kapalı kapılar uzaktan da gönderilir), sonda Mezar Kralı. Süre 20 dk; bitirene Gümüş Kutu, 12 dakikanın altında ayrıca Bronz Kutu, günde 3 ödül. Yaratıklar grubun ortalama seviyesine çıkar. Bütün kural, yerleşim ve dekor `server/data/zindan.yaml`; kod `internal/game/zindan.go`, istemci `ZindanSahnesi.cs`, `ZindanKapiView.cs`, `ZindanPencere.cs`. Dekor modelleri `Doga/Bitki/Kit_Zindan_*` (yoksa eldeki parçalar konur). Ölçüm: `ZINDAN_SIM=1 go test ./internal/game -run TestZindanSim -v`; deneme: `--oto-test --tek-harita --isim=Yavuz --zindan` (yalnız kapılar: `--zindan-yalniz=kapi`); GM: `/zindan` açık odayı temizler.
- **Kutu içerikleri (Yavuz isteği 25.12.2026, yalnız sunucu):** Bronz, Gümüş ve Altın Kutu'dan iksir çıkmaz. Bronz %5 Gümüş set parçası ve %0,4 unique silah; Gümüş %10 Gümüş set parçası ve %4 unique silah; Altın %15 Altın Kakmalı set parçası ve %5 unique silah verir, Gold aynı kaldı. `server/data/kutular.yaml`'da `esyalar: [a, b, c]` satırı tek zar atar, tutarsa listeden yalnız biri çıkar.
- **Zindana özel silah ve takılar (0.267.0, Yavuz isteği 25.12.2026):** Unutulmuş Mahzen'in ödüllü bitirişinde (günde 3) her oyuncuya ayrı %10 ihtimalle sınıfına uygun silah, %15 ihtimalle yüzük, %1 ihtimalle kolye (0.268.0). Her eşyanın tek sürümü ve sabit değeri vardır (0.269.0, Yavuz 26.12.2026: hiçbir eşya seviyeye göre bölünmesin); eski Crypt/Tomb/Mahzen/Mezar sürümleri `ZindanMigration` ile kalan eşyaya döner. Eşyalarda `kaynak: zindan`, bonuslar `ozel:` alanında (`can_cal`, `zayif_vurus`, `ilk_vurus`, `olum_mana`, `olum_can`, `sifa`, `mahzen_hasar`, `koruma`, yüzde); `mahzen_hasar` dışında hepsi yaratığa da oyuncuya da karşı işler (Yavuz 26.12.2026; değerler can çalma 1,5, zayıf/ilk vuruş 5, mana 2, can 1, şifa 5, koruma 10); Düello Sezonu maçında değerler eşit olduğu için hiçbiri sayılmaz. Oranlar `server/data/zindan.yaml` → `ganimet`; zindan yaratıkları Upgrade Scroll da düşürür (0.268.0, `canavarlar.yaml`); kod `gamedata/ozel_bonus.go`, `game/ozel_bonus.go`. Modeller eldeki silahların `tools/meshy/silah_boya.py` ile boyanmış kopyaları.
- **Eşyalarda seviye şartı yok (0.270.0, Yavuz isteği 26.12.2026):** silah, zırh, kask, eldiven ve çizme yalnız karakterin kendi statını ister (`esyalar.yaml → stat_sarti`), takının şartı yoktur. Zırhta Savaşçı Güç, Çevik Çeviklik, Büyücü Zekâ (25. kademe 100, 40. kademe 150, 46. kademe 170, 60. kademe 200), 40. kademeden başlayarak yanında az miktarda Dayanıklılık (45, 55, 60. kademede 100; `req_vit`); Sağlıkçı zırhında Zekâ ile Güç'ten yüksek olanı aynı değeri tutmalı (`zeka_guc`); herkesin giydiği parçalar yalnız Dayanıklılık (20-80). Şart sonradan tutmazsa parça takılı kalır, zırhı sayılmaz. `seviye` alanı iç değerdir (yükseltme kademesi, düşme havuzları, botlar), oyuncuya gösterilmez. Aynı adı taşıyan iki eşya olamaz (yüklemede hata).
- **Yükleme ekranında harita resmi (0.216.0, 24.12.2026, gece çalışması):** her haritanın yükleme ekranında o haritanın oyundan çekilmiş resmi durur (`Arayuz/yukleme/<harita no>.jpg`; yeniden çekme: `tools/yukleme-resimleri/noktalar.json`), ad, seviye, çubuk ve bilgi altta. Resim ekran kapanınca bellekten çıkar. Geri alınamayan onaylarda (silme, engelleme, tılsımsız yükseltme) düğme kırmızı, öteki "Vazgeç". APK'daki ilk kurulum verisi (`giris_verisi.bin`) yenilendi: Taht Vadisi ve güncel yetenekler. Denemeler: `--arayuz --bolum=yukleme`, `--sil=<kullanıcı>`.
- **Giriş ekranının dünyası geri geldi (0.217.0, 24.12.2026, gece çalışması):** 0.191.0'da eklenen ışık dokusu giriş ve karakter ekranlarının arkasında dolaşan dünyayı örtüyordu; artık perdeyle birlikte çekilir (`GameUI.ArkaPlanPerdesi`). Dünyanın üstündeki yazılar koyu dış çizgili (`UiKit.Disli`). `--giris-kamera` dünya görünmüyorsa artık HATA verir.
- **Çentikli ve dar ekran, ilk adımlar (0.227.0, 24.12.2026, gece çalışması):** haritanın sağ paneli tablet boyunda ekrandan taşmaz (kare küçülür), ekrandan geniş pencere sığacak kadar küçülür (`GameWindow.Belir`), dövüş kaydı Normal/PvP düğmesinin altına girmez, karartma çentik payını da örter (`Perde`). İlk adım ipuçlarında "iksir" ve "sandık" öne geçer, yetenek ipucu "Topla" düğmesini örtmez. Partide canı %30'un altındaki üye kırmızı çerçeveli; 8 kişilik liste yetenek yuvalarına binmez. Denemeler: `--centik=100` çentikli telefon, `--arayuz` üst üste binen düğmeleri de yazar, `--bolum=hedef` dolu partiyi de çeker.
- **Boss ve düello ekranı (0.233.0, 24.12.2026, gece çalışması):** boss hedefinin kutusu altın çerçeveli, can çubuğu 46 piksel (önce 36), canı sayı ve yüzdeyle yazar. Etkinlik ya da düello bandı açıkken hedef kutusu bandın altına iner (`HudScreen.HedefYeri`); düelloda görev takipçisi ve kayan duyuru gizlenir. Can azalınca kızaran kenar çentikli telefonda ekranın ucuna kadar gider, PvP sohbetindeki isimler daha açık renk, karakter oluşturma ekranının kaidesi dar ekranda kesilmez. Deneme: `--arayuz --bolum=boss`.
- **Daha dar av haritaları, büyük gruplar (0.241.0, Yavuz 24.12.2026):** Orman, Bataklık, Kanyon ve Kül Dağları 1024 yerine 820 m (`haritalar.yaml` → haritanın içinde `boyut`; en çok baştaki `boyut`, 4'ün katı; yükseklik haritası dosyadan gelen haritada değiştirilemez). Normal yaratıklar 5'li, okçu ve büyücüler 4'lü; yaratık yeri 286'dan 219'a indi, toplam yaratık 949 yerine 967. Yol devriyeleri ikili, elit ve bekçiler tek kaldı. Agora'da (Çayırlar) arazi aynı, gruplar sıklaştı (yarıçap 30-38 yerine 18-20 m) ve uzak yerler kaleye yaklaştı. İstemci boyutu sunucudan alır. Eski boyuttaki kayıtlı konum haritanın dışında kalırsa oyuncu şehirde başlar.
- **Dövüş kaydı sabit (0.237.0, Yavuz 24.12.2026):** sohbetin yanındaki dövüş kaydı 8 sn sonra kaybolmaz, sohbetin zemini 12 sn sonra solmaz; ikisi de boşken de yerinde durur.
- **İsim yanındaki simgeler gölge yapmaz (0.238.0, Yavuz 24.12.2026):** adın yanındaki sınıf simgesi, kırmızı düşman üçgeni, kontrol etkisi simgeleri ve hasar sayısının yanındaki kalkan yere gölge düşürmez (`CastShadow = Off`; `Sprite3D`'de varsayılan açık, `Label3D`'de kapalı). Deneme: `--okunurluk`.
- **İkonlu görev ödülleri, etkinlik saatleri (0.204.0, 24.12.2026, gece çalışması):** görev ödülleri yazı değil ikonlu kutular (`OdulSeridi.cs`: Gold, XP, eşya; Görevler penceresi ve Kâhya); görev kartında hedef ve yeri tek satırda. Etkinlikler'de her satırda büyük başlama saati ve kalan süre, seviyen tutuyorsa seviye aralığı yeşil. Grafik kademesinin ikonu çubuk sayısı. Parti, Arkadaşlar, Binekler ve Şans Çarkı'nda açıklamalar kısaldı. Deneme: `--arayuz --bolum=gorev_harita,gorev_gunluk,etkinlik,cark,ayarlar`.
- **Hata düzeltmeleri 2 (0.195.0, 24.12.2026, gece çalışması):** dükkân penceresi yarım saniyede bir, açık liste pencereleri her can dolumunda baştan kuruluyordu ve o anda basılan düğme çalışmıyordu; artık yalnız içerik değişince (`ShopWindow._cizilen`, `HudScreen.DurumGeldi`). Pazarda satış, postada ek: çanta bu arada değiştiyse yanlış eşya gitmez. Pazarda son arama geçerli (`_arama`). Klan penceresi yazarken klavyeyi kapatmaz. Saldırırken kısa kopmadan dönünce saldırı sürer (`PlayerCombat.KopandanDevam`, deneme: `--kopma-saldiri`). Uzun otomatik yürüyüş ikinci takılmada bırakmaz. Güncelleme: açılışta internet yoksa yeniden sorulur, inerken yeni sürüm çıkarsa ona geçilir. Kare başı çöp ölçümü: `--cop-olcumu`.
- **Gerçekçi sıradağlar, ufka kadar arazi, çam ormanı (0.194.0, 24.12.2026, gece çalışması):** dağlar düzgün külah değil: tepeleri küt, yamaçları sırtlı ve oyuklu (`Scripts/World/DagBicimi.cs`; yalnız çizilen örgü ve yalnız yürünmeyen yer, yürünen kareye değen köşeler, sunucu arazisi ve parmak izi aynı). Kamera 400 yerine 1200 m'yi görür; 300 m'den ötesi dörtte bir üçgenle ve ucuz gölgelendiriciyle çizilir (`Terrain.cs` → `ZeminUzak`, `Doga/zemin_uzak.gdshader`), eskiden 520 m'den ötesi hiç yoktu, ufuk boş kalıyordu. Dik kayada doku artık uzamaz (yandan izdüşüm, `kaya_yan`). Orman'a çamlar geldi (`Kart_Cam`, dört çeşit tek dokuda; Süs 1600 → 1700), Çayırlar, Orman ve Bataklık dağlarının yamaçları ağaçlı (`Theme.DagSus`). Kare süresi (Orta kademe, bulutta, 9 nokta): +%3.
- **Uzak zemin çimenin renginde (0.203.0, 24.12.2026, gece çalışması):** 3B çimen karakterin çevresinde biter (Orta 22 m); eskiden orada keskin bir çizgi ve ötesinde çıplak, başka renkte zemin görünüyordu. Zemin artık çimenin kendi rengine boyanır: dibinde %30, bittiği yerden öteye %78 (`arazi_ortak.gdshaderinc` → `cimen_boya`; renk ve sıklık `bolge_paletleri.json → cimen`'den, `Cimen.ZeminBoyasi` yazar; yol, su, kaya, kar, meydan boyanmaz; seyrek bölgede yarısı). Doku okuması artmadı. Orman'ın turuncu yaprak lekeleri toprak rengine çekildi (`Theme.TintB` 0,62 / 0,78 / 0,74).
- **Efekt ve hasar vuruş anıyla eşleşir (0.198.0, 24.12.2026, gece çalışması, yalnız istemci):** hasar yazısı ve hedefin sarsılması ateş topu ya da buz mızrağı varınca (`ElementFx.MermiUcus`), Meteor ve Alev Yağmuru yere değince (`AlanInis`) çıkar; alan büyüsü büyücü elini savurunca başlar. Öldüren vuruş değmeden yaratık yere yıkılmaz (`RemoteEntity.SetHp` `vurusSn`; can hemen işlenir). Yaratığın vuruşunda da yazı ve sarsılma pençe/silah değince: vuruş anı klipten ölçülür (`MonsterView.VurusTepesi`). Mermi, şimşek ve ok gövdeden değil elden çıkar. Yer Sarsıntısı'nın sıçrayışı, Kahraman Vuruşu ve Ölüm Darbesi'nin hazırlığı görünür (`CharacterView.Hazirlanis`). Ölüm klibi beklemeden başlar. Hasar, menzil ve bekleme süreleri değişmedi. Skill'leri kare kare görmek: `--fixed-fps 60 -- --oto-test --serit [--sinif=] [--skill=] [--elf] [--kamera=arka]`.
- **Bataklık suyu (0.203.0, 24.12.2026, gece çalışması):** su birikintileri düz koyu leke değil: yüzey göğü ve bulutları yansıtır (alçaktan bakınca çok, tepeden az), hafifçe kıpırdar, yer yer yeşil su mercimeği yüzer, kıyısı net ve girintili (`zemin.gdshader`; hepsi hesapla, doku okuması artmadı). Suyun yeri sunucuyla aynı gürültüden, değişmedi.
- **Hata düzeltmeleri 3 (0.199.0, 24.12.2026, gece çalışması):** posta konusu ve mesajındaki denetim karakterleri sunucuda atılır (`cleanText`): Postgres 0 baytlı metni reddediyor, posta ekindeki eşya ve Gold ile birlikte kaydı düşüyordu; böyle bir adla karakter de aranmaz. Büyü mermisi hedefi görüşten çıkınca dünyanın köşesine değil son görüldüğü yere gider. Kale Savaşı'nda kırılan kapı yeni savaşta yerine oturur. Deneme botu: `-etkinlik` (bütün etkinlik davetlerini kabul eder, karşı ırka saldırır) ve `-rastgele` (her paket türünden rastgele içerik).
- **Her skill'in kendi efekti (0.200.0, 24.12.2026, gece çalışması, yalnız istemci):** normal vuruş ve ana skill küçük ışıltıda kalır; ağır, alan ve kontrol skill'leri tek bakışta tanınır (`ElementFx.Ozel.cs`, `ElementFx.Kutsal.cs`). Savaşçı: Yarma 3 m savuruş yayı, Kahraman Vuruşu altın kesik ve dalga, Sersemletme yıldız, Savaş Narası dalga ve kor sütunu, Demir İrade çelik kabuk, Kalkan Duruşu kalkan. Çevik: Zehirli Hançer yeşil, Zayıflatan Kesik yarılan kalkan, Büyü Kesen susturma halkası, Ölüm Darbesi çapraz kızıl kesik, Gölgeye Karış duman, Geri Sıçrama toz. Okçu: okun ince izi (yelpaze mavi, Nişancı altın ve hedefte nişangâh). Sağlıkçı: Şifa sütun ve haç, Toplu Şifa ve Kutsal Alan yerde mühür (Kutsal Alan 10 sn kalır), Diriltme gökten inen sütun, Kutsama/Koruma Duası/Işık Kalkanı/Arındırma, Lanet/Halsizlik mührü, Kutsal Darbe. Büyücü: ateş topu ve buz mızrağında kesintisiz iz, Işınlanma sütunu, küçük köz. Yer Sarsıntısı ve Meteor'da kamera kısa titrer (`CameraRig.Sars`, 15 m). Şekiller `Stil/efekt_{savurma,sutun,simge,iz}.gdshader`, mühürler `GroundDisc.Tur` 4-5; dosya dokusu yok.
- **Kül Dağları'nın yanardağı (0.208.0, 24.12.2026, gece çalışması):** haritanın kuzeyinde, her yerden görünen, tüten bir yanardağ (`Scripts/World/Yanardag.cs`, `Stil/yanardag*.gdshader`). Kesik tepesinden birkaç ince lav kolu iner; parlaklığı ölçülü. Yalnız görüntü: arazi, yürünen yer ve sunucu değişmedi. İki çizim, 5 bin üçgen, dokusuz; yalnız oyuncu bu haritadayken görünür. Kare süresi +%2 (Orta, bulutta).
- **Çayırlar'ın uçurumları (0.208.0, 24.12.2026, gece çalışması):** yüksek kaya duvarlarında aynı doku yan yana döşenmiş duvar kâğıdı gibi görünüyordu. Doku artık geniş bir dalgayla kaydırılır, üstüne yatay kaya katmanları ve yukarıdan inen koyu su izleri gelir (`ada_ortak.gdshaderinc`; hesapla, doku okuması artmadı).
- **Kalabalıkta zırh takılması (0.206.0, 24.12.2026, gece çalışması, yalnız istemci):** başka bir oyuncunun daha önce görülmemiş zırh karışımı ilk kez ekrana girince modeller, dokular ve örtülen üçgenler ana iş parçacığında hesaplanıyor, oyun o an donuyordu (kırk karışık görünüşte 17-24 kare 50 ms'yi aşıyordu; şimdi 0-5). Artık dosyalar tek tek arka planda okunur, görünüş sahneye girmeyen bir karakterde ayrı iş parçacığında hazırlanır (`CharacterGear.Hazirla.cs`, `SetGearSirayla`); ekran kartına dokunan adımlar ana iş parçacığında, kare başına en çok 4 ms ile yapılır (Godot 4.8 çizicisi birkaç iş parçacığı aynı anda aktarınca kilitleniyor). Oyuncu hazır olunca 1-2 ms'de giyinir; o ana dek (tek oyuncuda birkaç yüz ms, kırk kişi birden gelirse 7-8 sn'ye kadar) önceki görünüşüyle durur. Ekran kartından art arda okunan örgü verisi giydirme boyunca tutulur (`MeshVeri.cs`), ince eldiven denetimi için çözülen dokular (her biri 4-5 MB) giydirme bitince bırakılır; eskiden görülen her zırhla birikiyordu. Görüntü değişmedi: 48 tam set ve 180 karışımda örgüler eskisiyle birebir. Ölçüm: `--giyim-suresi [--kalabalik [--sirayla]]`. Sunucuya rastgele eşya/Gold işlemi testi eklendi (`korunum_test.go`).
- **Atılmalar kayarak ve düello skill'leri (0.205.0, 24.12.2026, gece çalışması, yalnız istemci):** Atılım, Arkadan Vuruş, Geri Sıçrama, Kaçış Atışı ve Düello Atılışı'nda sunucu karakteri bir anda yeni yerine koyar; görünen gövde artık eski yerinden 0,1-0,34 sn'de kayar, arkasında renkli iz ve kalktığı yerde toz bırakır, kamera da gövdeyi izler (`CharacterView.Atilma.cs`). Işınlanma'nın çıkış ışığı eski yerde, varış ışığı yeni yerde (önce ikisi de varış yerindeydi). Küçük ağ düzeltmeleri de izsiz kayarak kapanır. Düello Sezonu'nun altı ortak skill'i her sınıfın kendi klibi ve efektiyle oynar (`CharacterView.Duello.cs`). Bakmak için: `--oto-test --serit --skill=atilim,duello_atilis` (`--fixed-fps 60`).
- **Yaratık saldırıları görünür (0.207.0, 24.12.2026, gece çalışması, yalnız istemci):** menzilli 12 yaratık artık mermi atar: okçular ok, elementaller ateş topu, şaman, cadı ve büyücüler kendi renginde büyü topu (`ElementFx.Yaratik.cs` → `YaratikAtis` tablosu; yeni menzilli yaratık buraya eklenir). Hasar yazısı ve sarsılma mermi değince; ıskalayan mermi yandan geçer. Yakın dövüşen yaratığın vuruşunda küçük ışıltı; bossun vuruşunda yere yayılan dalga, toz ve vurulan oyuncuda kısa kamera titremesi. Bakmak için: `--oto-test --serit --sinif=savasci --skill=darbe --hedef=goblin_okcusu,lav_titani` (`--fixed-fps 60`).
- **Kurtların kürkü (0.209.0, 24.12.2026, gece çalışması, yalnız istemci):** Boz Kurt düz beyaz bir heykel gibi duruyordu. Dokusu gerçek kurt renkleriyle yeniden boyandı (`tools/meshy/kurt_kurk.py`): sırt ve kuyruk ucu kömür, böğür kır, karın, yanak ve pençeler açık; buz mavisi damarlar kalktı. Aynı modeli kullanan Sürü Lideri Kurt, Kül Kurdu ve Cehennem Tazısı'nın renk tonları yeni dokuya göre ayarlandı. Üçgen, doku boyu ve yaratık değerleri değişmedi. Görmek için: `--oto-test --model-vitrin=Canavarlar/boz_kurt@kul_kurdu`.
- **Seviye atlama ışığı (0.211.0, 24.12.2026, gece çalışması):** seviye atlayan karakterin çevresinde altın sütun, yerde mühür ve yükselen ışıltılar (`ElementFx.SeviyeAtladi`). Yakındaki oyuncular da görür: sunucu seviye değişince görünüşü yeniden yollar (`addXP` → `lookDirty`), böylece hedef kutusundaki seviye de hemen yenilenir. Bakmak için: `--oto-test --serit --skill=seviye`; koşarken skill: `--kos`.
- **Ceset gömülür, yaratık belirir (0.212.0, 24.12.2026, gece çalışması, yalnız istemci):** ölen yaratığın cesedi bir anda yok olmaz, 1,1 sn'de toprağa gömülür (`RemoteEntity.Git`); 22 m'den yakında doğan yaratık 0,45 sn'de büyüyerek ve hafif tozla belirir (`Belir`). Mermi, ok ve atılma izlerinin işlemci yükü yarıya indi (`IzSeridi` ağı doğrudan dizilerle kurar). Efektlerin yükünü ölçmek için: `godot --headless --fixed-fps 60 -- --oto-test --efekt-yuku` (4 sn). Bakmak için: `--oto-test --serit --skill=ceset`.
- **Uzun aradan oyuna dönüş ve pencere düğmeleri (0.214.0, 24.12.2026, gece çalışması):** uygulama yaklaşık 45 saniyeden uzun arka
- **Boşa giden atış ve takı düzeltmeleri (0.220.0, 24.12.2026, gece çalışması):** yere atılan büyüde (Meteor, Alev Yağmuru, Buz Kafesi) ortak bekleme sürerken ikinci basış kaybolmaz: nişan açık kalır, kilit bitince daire neredeyse oraya atılır; hedefe yürürken bekleyen skill de kilidi bekler (`PlayerCombat.cs`, deneme `--yer-buyu`). Güncelleme inerken telefonda yer biterse bunu söyler, internet hatası sanıp yeniden denemez (`ApkIndir.YerKalmadi`). Parmak basılıyken arka plana geçilince pil ekranı, fotoğraf modu ve skill dizilişinde dokunuş takılı kalmaz. Karakter penceresindeki eşya bonusları birleştirilmiş takının artısını ve kırık eşyayı doğru sayar; yüzük ve küpede karşılaştırma gerçekten çıkacak olanla (ilk yuva) yapılır.
- **Boss hakları ve kopma düzeltmeleri (0.218.0, 24.12.2026, gece çalışması):** bosslar artık günlük/haftalık hakkından (`bosslar.yaml` → `gunde`, `haftada`) çok çıkmaz: son çıkıştan sonra aynı gün için yeniden saat atılıyordu (`boss.go` → `planBossDay`). Plan `world_state` → `boss_saatleri`nde saklanır; sunucu güncellenince saatler değişmez, o sırada haritada olan boss yeniden çıkar. Düello maçındayken etkinlik daveti kabul edilemez. Takas açıkken bağlantısı kopup dönen oyuncunun takası iptal edilir. Uygulama 8 sn'den uzun arka planda kalıp dönünce ölü bağlantı 12 yerine 4 sn'de fark edilir (`GameClient.DonusSessizlikMs`).
  planda kalınca oyuna dönmek 30 saniye fazladan sürüyordu: sunucu "bu oturum kapandı" cevabını yazamadan bağlantıyı kapatıyor,
  istemci de aynı oturumu boşuna yeniden deniyordu. Cevap artık ulaşıyor, karakter hemen yeniden giriyor (`ret_cevabi_test.go`).
  Av sırasında açık duran pencerelerde (görevler, klan, posta, binek...) çanta ya da sayaç haberi gelince düğmeler baştan
  kuruluyor, o anda basılan düğme çalışmıyordu; yenileme artık parmak kalkınca yapılıyor (`GameWindow.Yenile`).
  Deneme: `--oto-test --tek-harita --pencere-dokunus`.
- **Boss ölümü (0.215.0, 24.12.2026, gece çalışması, yalnız istemci):** boss yere yıkılınca yer sarsılır; gövdesinden altın ışık, geniş dalga ve toz yükselir (`ElementFx.BossOlumu`, `WorldView.BossYikildi`). Büyü Kesen Vuruş'un büyü hasarı düşürmesi hedefin çevresinde dönen mavi halkayla görünür. Atılmayı gerçek sunucuda kare kare ölçen deneme: `--headless -- --oto-test --atilma --isim=Yavuz --sinif=2` (GM karakteri; `--sinif=3` Işınlanma).
- **Kum ve kül örtüsü (0.219.0, 24.12.2026, gece çalışması, yalnız istemci):** Kızıl Kanyon'un ve Kül Dağları'nın geniş düzlükleri tek renk duruyordu. Artık kanyonda rüzgârın yığdığı açık kum, Kül'de boz kül birikintileri var (`Nature.Theme.Ortu`, `zemin_ortak.gdshaderinc` → `ortu_ton`, `ortu_guc`): ~75 m'lik yığınlar dokunun çukurlarına dolarak biter, yakında üstlerinde ince rüzgâr dalgaları görünür. Kanyon renkli Savaş Ovası da alır. Yeni doku okuması yok; yol, kaya, lav ve yürünen alan aynı.
- **Taş kemerler yere oturdu (0.219.0, 24.12.2026, gece çalışması, yalnız istemci):** `Kit_TasKemer` modelinde bir taş blok 5 m havada asılı duruyordu, dört sütunun altı da 0,4 ile 2,7 m boştaydı. Blok kaldırıldı, sütunlar yere indirildi (Orman, Kanyon, Çayırlar). Yürünmez alan aynı.
- **Dağ yamaçları (0.219.0, 24.12.2026, gece çalışması, yalnız istemci):** yamaçlarda aynı kaya karosu sıra sıra tekrar ediyordu. Doku artık yavaşça bükülüyor, 80-120 m'den ötede dört kat iri döşeniyor (`zemin_ortak.gdshaderinc` → `kaya_renk`); 300 m'den uzak dağlarda da düz boya yerine gerçek kaya dokusu var. Kül Dağları'nın yanık katedrali 3 m havada, altı görünen bir çanağın üstünde duruyordu, tabanı yere indi.
- **Ağaçların dibi (0.222.0, 24.12.2026, gece çalışması, yalnız istemci):** Çayırlar, Orman ve Taht Vadisi'nin huş ve koru ağaçları yakından düz kesik bir tepsinin üstünde duruyor gibiydi; dipteki taşlar kalktı, alt kenar çimene karışıyor. Çamların ince bej gövdesi 1,5 kat kalınlaştı, kabuk ve gölge aldı. Yalnız dokular değişti (`tools/meshy/agac_dip.py`, `cam_govde.py`); çizim yükü aynı. Çayırlar, Orman, Bataklık ve Kül'ün yükleme ekranı resimleri yeniden çekildi.
- **Binekte duruş (0.221.0, 24.12.2026, gece çalışması, yalnız istemci):** binici bir eliyle dizgin tutar, dörtnalda öne eğilir ve adımla yaylanır (`RidePose`); asa ve topuz dik durur, yay bacağın dışındadır (`CharacterView.BinekSilahi`). Dörtnalda toynak tozu, bineğe binince toz halkası ve kısa altın parıltı çıkar. Deneme: `--fixed-fps 60 -- --oto-test --binekler --cikti=DIR`.
- **Toz kesesi ve okçu ölümü (0.223.0, 24.12.2026, gece çalışması, yalnız istemci):** Kör Eden Toz'da elden çıkan kese hedefin yüzüne uçar ve orada kum rengi bulut patlar (`ElementFx.TozAt`; önceki bulut neredeyse görünmüyordu). Yaylı ölüm klibi hızlandı: ölen okçu bir saniye ayakta sendelemez, yarım saniyede yıkılır.
- **Koşarken zırh kumaşı (0.229.0, 24.12.2026, gece çalışması, yalnız istemci):** 15 zırhın bacaklar arasında sarkan ön kumaşı koşarken yelpaze gibi açılmaz (`tools/meshy/onluk_topla.py`); elf Sağlıkçı'nın Valor eteğindeki koyu astar kapandı (`etek_ic_yap.py`). 0.230.0: insan Savaşçı'nın Mithril ön kumaşı da toplandı. Deneme: `--zirh-turu --uzak=7` uzak görünümleri yakından çizer.
- **Toprak, çamur ve su renkleri (0.225.0, 24.12.2026, gece çalışması, yalnız istemci):** Çayırlar ve Er Meydanı'nın pembe duran toprak lekeleri boz kahverengi oldu; Bataklık'ta güneşe karşı bembeyaz parlayan ıslak çamur sakinleşti; War Camp'in fosforlu sarı suyu koyulaştı, haritanın doygunluğu 0,8'e indi. OpenGL çizici kullanan (Vulkan'ı olmayan) telefonlarda Çayırlar'ın çimenliği yer yer kayaya dönüyor ve çimen soluk duruyordu: düzeldi.
- **Kalabalıkta okunaklı efekt (0.226.0, 24.12.2026, gece çalışması, yalnız istemci):** başka oyuncuların efektinde parçacık %30 az, yerdeki daire %40 parlaklıkta; başkasının Meteor ve Yer Sarsıntısı kamerayı hafif titretir. Kameranın dibindeki alev ve parçacık saydamlaşır. Pil Tasarrufu'nda aynı anda en çok 14 yabancı efekt (diğer kademelerde 24). Kendi efektin ve sana gelen vuruş değişmez (`ElementFx.Baskasi`). Ölçüm: `--fixed-fps 60 -- --oto-test --kalabalik-efekt --kademe=0|1|2 --cikti=DIR`.
- **Yüzük ve küpe yuvası (0.228.0, 24.12.2026, gece çalışması):** iki yüzük (ya da küpe) takılıyken yenisi hep ilk yuvadakini çıkarıyordu; zayıf olan ikinci yuvada kalıyordu. "Tak" artık karaktere daha az yarayanı değiştirir (`GameDB.WornFor`, `OneriKarti.Tak`), sürüklenen takı bırakıldığı yuvaya girer. İstemci yuvayı `UseItemRequest.option` ile "1" ya da "2" olarak söyler; eski istemcide davranış aynıdır. Ayrıca PvP haritasında zırh değiştirince gövdenin ırk rengi kaybolmuyor (`CharacterGear.MeshTak`). Deneme: `--birlestir --isim=Yavuz`, `--giyim-suresi --kalabalik`, `TestEquipChosenRingSlot`.
- **Yere oturan ağaçlar ve şehir meydanı (0.231.0, 24.12.2026, gece çalışması, yalnız istemci):** Bataklık'ın söğütlerinin, kuru ağaçların, huşların, yosunlu kayaların ve çiçek öbeklerinin dibi havada kalmıyor. Şehrin pazar meydanı ve kaldırımları tek düze değil: aşınmış açık ve nemli koyu alanlar, nemli yerlerde taş aralarında yosun var. Doku okuması ve çizim artmadı.
- **Etkinlikte açılmayan sandık (24.12.2026, gece çalışması, yalnız sunucu):** etkinlik son canavarla birlikte bitip oyuncuyu geldiği yere gönderdiği için o anda düşen sandık kayboluyordu. Oyuncunun etkinlik haritasında kalan sandıkları artık kendisine verilir; çantaya sığmayan eşya sonraki girişte teslim edilir (`events.go` → `collectEventChests`).
- **Parti penceresi takılmıyor (0.232.0, 24.12.2026, gece çalışması, yalnız istemci):** pencere ilk açılışta 80 ms bekletiyordu (protobuf mesajının JSON yazılması). Bütün pencerelerin açılış süresi `--oto-test --arayuz --acilis` ile ölçülür; `--bastan-oyna` uzun karede ne eklendiğini ve çöp toplamayı yazar.
- **Bulut gölgeleri (0.234.0, 24.12.2026, gece çalışması, yalnız istemci):** açık arazide 60-100 metrelik yumuşak bulut gölgeleri rüzgârla yavaşça geziyor, çayır tek düze durmuyor. Karakter, yaratık ve binalar kararmaz; koyuluk bölgeye göre (`Stil/bolge_paletleri.json` → `bulut`). Uzak dağların kayası daha az doku okur, dağın görünmeyen katmanları hesaplanmaz.
- **Rastgele dokunuş denemesi (24.12.2026, gece çalışması, yalnız geliştirici aracı):** `--oto-test --rastgele-dokunus [--sure=60] [--tohum=N] [--isim=Yavuz]` görünen düğmelere, boş yerlere ve yazı kutularına rastgele basar; `--arayuz --dokun` bunu bütün pencerelerde tek tek yapar. Hata günlükte `ERROR:` satırıdır, üstündeki "dokunuş" satırı nedenini gösterir.
- **Sade zemin (0.235.0, 0.236.0, 24.12.2026, yalnız istemci):** Oppo Reno 3 Pro'da Orta ve Yüksek kademede yakın zemin çizilmiyordu. PowerVR ve Adreno 620 ekran kartlı telefonlarda ve Oppo Reno 3 Pro modellerinde zemin, Çayırlar, şehir ve kale gölgelendiricileri `ZEMIN_SADE` tanımıyla derlenir (`Scripts/World/ZeminSade.cs`): kabartma dokuları, su yansıması ve lav plakaları çıkar. Öteki telefonlar aynı kalır. Deneme: `--sade-zemin`.
- **Çayırlar'ın adı Agora oldu (24.12.2026, Yavuz, yalnız sunucu verisi):** haritanın ve görev bölümünün oyuncuya görünen adı Agora (`haritalar.yaml`, `gorevler.yaml`). Kod (`cayirlar`) ve id (1) aynı, kayıtlar etkilenmez; bu belgedeki ve koddaki "Çayırlar" aynı haritadır. Şehrin adı Aurelia kaldı; ortadaki pazar yerinin adı harita ile karışmasın diye "Agora"dan "Agora Meydanı"na döndü (`genel.yaml` → `pazar.alan.ad`).
- **Zorunlu uygulama güncellemesi (0.239.0, Yavuz 24.12.2026):** `server/guncelleme/` klasöründe telefondakinden yeni bir APK varsa
- **Kopukken ölüm (24.12.2026, yalnız sunucu):** bağlantısı koptuğu ya da 8 sn sustuğu sırada canavara ölen oyuncu XP kaybetmez, eşyası aşınmaz; son paketi geldiğinde canı en az yarı dolu olmalıdır, yoksa ölürken uygulamayı kapatan cezadan kaçardı (`internal/game/kopma.go`).
- **Parti Ara ve yetkili işareti (0.250.0, 24.12.2026):** Menü → Parti → "Parti Ara": oyuncu ilan koyar; parti ilanına dokunan doğrudan girer, yalnız oyuncunun ilanına dokunan ona davet yollar. Irk ve seviye farkı kuralları davettekiyle aynı; ilan 2 saat sonra, parti dolunca ya da oyundan çıkınca düşer (`internal/game/party_board.go`). GM'in sohbet satırında altın renkli "YETKİLİ" yazar (`ChatMessage.official`, sunucu koyar); fısıltıda şifre sorulursa uyarı çıkar. Deneme: `--parti-ara`.
- **Hesap işlemleri (0.249.0, 24.12.2026):** karakter seçme ekranında "Hesap": şifre değiştirme (eski cihaz anahtarları düşer), kurtarma kodu (e-posta istemediğimiz için unutulan şifrenin tek yolu; bir kez gösterilir, sunucu özetini saklar, giriş ekranında "Şifremi unuttum"), karakter silme (7 gün içinde geri alınır, adı o sürede ayrılmış kalır, haftada en çok 3, klan lideri ve GM silinemez) ve hesap silme (30 gün sonra kapanır, giriş iptal eder). Satırlar veritabanında kalır (`deleted_at`), kapanan hesabın kullanıcı adı, şifresi ve adresi silinir (`login/account.go`, `store/account.go`, göç 0016). Deneme: `--hesap`.
- **Şikâyet, ceza, itiraz ve sohbet süzgeci (0.247.0, 24.12.2026):** hedefteki ya da özel mesajlaşılan oyuncu "Şikâyet" ile bildirilir (sebep + not); sunucu kanıtı kendisi ekler (son sohbet satırları, yer, eşya; `internal/game/report.go`, tablo `reports`). Şikâyet edilen, kimin şikâyet ettiğini öğrenmez; sonuç bildirene postayla gelir. Ceza her zaman sebep ve bitiş tarihi taşır, giriş ekranında yazar ve oradan itiraz edilir. GM komutları sohbetten: `/sikayetler`, `/sikayet <no>`, `/kapat <no> <sonuç>`, `/sustur <ad> <süre> <sebep>`, `/konustur`, `/ban <ad> <süre> <sebep>`, `/banac`, `/ceza <ad>`. Küfür yıldızlanır, para karşılığı Gold satan ve dış adres veren satır gitmez (`internal/suzgec`); adlarda küfür ve yetkili adı olmaz. Kurallar ve destek: Ayarlar → Destek; kayıtta kurallar kabul edilir. Deneme: `--sikayet`.
- **Gündüz ve gece, hava durumu, ışık saçan büyüler (0.282.0, Claude 26.12.2026, yalnız istemci):** Agora, Orman, Bataklık, Kızıl Kanyon, Kül Dağları ve Savaş Ovası'nda bir oyun günü gerçek 60 dakikadır (34 dk gündüz, 6 dk gün batımı, 14 dk gece, 6 dk gün doğumu; saat başı gece yarısıdır, havai fişek gece göğünde atılır). Saat ve hava sunucu saatinden hesaplanır, herkeste aynıdır, ağdan bir şey gelmez; hasara, hıza, isabete etkisi yoktur. Etkinlik haritalarında işlemez. Kod: `World/GunDongusu.cs`, `World/HavaDurumu.cs` (8 dakikalık dilimler; yağmur, fırtına, kum, kül; olasılıklar `Stil/bolge_paletleri.json` → `hava`, gün döngüsü → `saat`), `World/YapayIsik.cs` (en yakın 4 fener ve 2 büyü ışığı; gerçek ışık kaynağı yok, `Stil/yapay_isik.gdshaderinc`), sesler `tools/ses/gok_ve_ruzgar.py`. Mevsim karı artık yeri, kaleyi ve pazar döşemesini de örter (`Stil/hava.gdshaderinc` → `kar_yer`). Denemeler öğlen ve açık havada koşar; `--an=21.5:firtina`, `--an=23:kar`, `--an=canli`, `--gorsel-olcum --anlar=12,19,23`.
- **Yaşayan bataklık, ışıldayan orman, vuruş hissi (0.289.0, Claude 26.12.2026, sunucuda yalnız site haberi ve resimleri):** Sisli Bataklık'ta derin gölcüklerin çevresine sığ su yayılır (`Doga/zemin_ortak.gdshaderinc` → `su_sig` 0,16; `Nature.SigSuAlani` aynısı): göğü ve ayı yansıtır, üstünde su mercimeği ve nilüfer yüzer (hesapla, doku yok), kıyısında ot uzar. Yalnız görüntüdür: yürünür, sunucu bilmez. Suda yürüyünce halkalar açılır (`stil_adim`) ve şıpırtı duyulur (`adim_su_*.wav`, `tools/ses/adim_su.py`). Orman ve Bataklık'ta mantar halkaları (130 ve 70) geceleri ışıldar (`gece_isik`, `YapayIsik.Isiltilar`), Orman'da gece ateşböceği uçar (`parcacik_gece`). Savaş Ovası'nda 9 savaş izi ve 5 harabe (`Doga/kumeler.json`). Kendi vuruşun değdiği gövde 0,16 sn parlar (`YapayIsik.VurusParla`), kritik çevreyi aydınlatır, öldüren vuruş cesedi 0,25–1,1 m geri savurur. Kızıl Kanyon'un kareli kumu ve Kül Dağları'nın kıvrılan kayası düzeldi. Deneme: `--serit --kritik --oldur`.
- **Meydandaki güvercinler (0.289.0, Claude 26.12.2026, yalnız istemci):** Aurelia'nın meydanında dört sürü (32 kuş) yem arar; 5,5 m yaklaşınca kanat sesiyle havalanıp boş bir yere konarlar, gece ve yağmurda çekilirler (`Scripts/World/Kuslar.cs`, yerleri `Harita/vadi_sus.json` → `guvercin`). Hepsi tek MultiMesh, kanat çırpma gölgelendiricide. Yalnız görüntü. Doku `tools/kuslar/doku.py`, ses `tools/ses/kanat.py`. Deneme: `--oto-test --tek-harita --kuslar`.
- **Girişte kamera gökten iner (0.291.0, Claude 26.12.2026, yalnız istemci):** Aurelia'da oyuna girince 2,8 sn'de (geçitten dönünce 1,8 sn) kamera ~52 m'den döne döne karakterin arkasına süzülür; öbür haritalarda 1,4 sn'lik kısa bir yaklaşma (15 m; ağaçların tacına girmesin) (`CameraRig.Inis`). Oyun beklemez: yürüyünce ya da kamera çevrilince üçte bir saniyede biter. Yalnız yükleme ekranı açıldıysa ve açık haritalarda (1, 2, 3, 4, 6) oynar; PvP haritasında, zindanda, kulede, Jungle'da oynamaz. Denemelerde kapalıdır; deneme: `--oto-test --tek-harita --inis [--inis-yalniz]`.
- **Kızıl Kanyon ve Kül Dağları baştan kuruldu (0.280.0, Yavuz 26.12.2026, istemci sürümü 16):** iki harita düz çöl gibiydi.
  Artık elle yontulan bir araziyle gelir (`server/data/arazi/kanyon.ada`, `kul.ada`; aynısı `client-godot/Harita/`):
  yol tepelerin arasından kıvrılır, seviyeler teraslarla yükselir. Kanyon: kat kat kızıl kayalar, içinden geçen nehir ve
  vaha, çitli ork kampları, Tepegöz'ün taş çemberi, maden, yıkık tapınaklar, kumda dev iskeletler. Kül: yosunlu bazalt, lav
  ırmağı ve Kor Zirvesi'ni saran lav hendeği, taş geçitler, yanmış köy, İblis Kapısı, mezarlıklar. Yaratık grupları bu yerlerin çevresinde.
  Yük Agora'nın altında tutuldu. Üretim: `tools/meshy/arazi_yontu.py` (OKU.md → "Yontulan araziler"), istemci `Scripts/World/Yontu.cs`.
  Eski istemci (sürüm < 16) bu iki haritaya geçemez, oradaysa şehirde başlar (`game/maps.go` → `yontuMinClient`).
- **41 yaratığa kendi görünüşü (0.278.0, 26.12.2026, istemci ve site resimleri):** yalnız rengi farklı olan ikizler ayrıldı: üç başlı Cehennem Tazısı, taçlı Goblin Kralı, sırtında ağaç bitmiş Yosunlu Taş Muhafız, tüy başlıklı kabile, buz kristalli Mahzen Hortlağı... Modeller `tools/tripo/varyant.py` ile oyundaki modellerden üretilir (tarifler `varyant_tarif.py`): iskelet, klipler ve hız aynı, parçalar tek malzemede olduğu için yaratık başına çizim çağrısı artmaz. Yaratıkların değerleri aynı.
- **Sekiz ayrı yüz (0.277.0, Yavuz 26.12.2026, yalnız istemci):** iki ırkın dört sınıfının yüzü birbirinden ayırt edilir. İnsan: Savaşçı sakallı ve yaralı, Çevik genç ve siyah saçlı, Büyücü ak sakallı yaşlı, Sağlıkçı koyu tenli ve kısa saçlı. Elf: Savaşçı gümüş saçlı ve sert, Çevik bakır saçlı ve çilli, Büyücü siyah saçlı ve solgun, Sağlıkçı altın saçlı ve yumuşak hatlı. Yüz ayarları `tools/meshy/yuz/ayarlar.json`, araç `yuz_yap.py` (OKU.md "Karakter yüzleri"). Deneme: `--oto-test --yuzler [--zirh=titan]`.
- **Harita, yol işareti ve "Nasıl Yapılır?" (0.276.0, Claude önerisi 26.12.2026, istemci ve sunucu):** Büyük harita (`UI/WorldMapWindow.cs`) iki parmakla yakınlaşır, parmakla kayar; şehrin kişileri (Demirci, Banka, Kâhya…) işine göre simgeyle ve adıyla görünür (yerleri `CityDef.npcs`, sunucudan). Sağdaki "Yerler" listesinde her yerin "Git" düğmesi vardır; başka bölgedeki yere de basılır: karakter geçide yürür, geçince yol kendiliğinden sürer (`OtoYuruyus.DevamEt`, 120 sn). Yol işareti (`UI/YolOku.cs`) sıradaki görevin yerini ve kaç metre kaldığını oyun alanında gösterir, ekranda değilse yönünü ok gösterir; Ayarlar → "Yol işareti" ile kapanır. Menü → "Nasıl Yapılır?" (`UI/RehberWindow.cs`) 17 kısa konu ve adımı yaptıran düğmelerdir; oranlar sunucu verisinden okunur. Karakter penceresindeki "Önerilen dağılım" boş puanın üçte ikisini sınıfın ana statına, kalanını Dayanıklılık'a verir (`outfitBot` kuralı). Deneme: `--harita-deneme`.
- **Lav Golemi'nin kendi modeli (0.275.0, Yavuz 26.12.2026, yalnız istemci ve site resmi):** Kül Dağları'ndaki Lav Golemi artık Kömür Golemi'nin turuncu hâli değil; göğsünde lav yanan, boynuzlu kendi modeliyle (`Canavarlar/lav_golemi.glb`). Değerleri aynı. Lav Devi, Volkan Devi ve Kömür Golemi `tas_golem` modelini paylaşmayı sürdürür.
- **Başarımlar, hareketler, ölüm özeti, yılbaşı ve yağmur (0.274.0, 26.12.2026):** Menü → Görevler → Başarımlar: 18 başarım, basamaklar puan ve adın altında görünen unvan verir, güç vermez (`basarimlar.yaml`, `internal/game/basarim.go`). Haftalık PvP ve kale unvanı seçilen unvanın önündedir. Sohbetteki gülen yüz: selam, alkış, zafer ve hazır sözler (reverans, dans, zeybek ve oturma 0.293.0'da Yavuz'un isteğiyle kaldırıldı) (`HareketMenusu.cs`; klipler `tools/tripo/karakter_jest.py`). Ölünce son saniyelerde kimin ne kadar vurduğu yazar (`olum_ozeti.go`, `OlumOzeti.cs`). 26 Aralık-4 Ocak arası Agora'ya kar yağar, her saat başı 45 sn havai fişek atılır ve hava kararır, 1 Ocak 00.00'da 5 dakikalık gösteri olur, 1-4 Ocak arası 10. seviye ve üstüne postayla bir Gümüş Kutu gider (`mevsim.yaml`, `acik: false` kapatır, APK istemez). Orman ve Bataklık'ta 20 dakikalık dilimlerin %30'unda yağmur yağar, herkeste aynı anda (`Hava.cs`). Deneme: `--basarim`, `--olum-ozeti`, `--yalniz-hava`.
- **Zehirli Kertenkele'nin kendi modeli (0.273.0, Yavuz 26.12.2026, yalnız istemci ve site resmi):** Jungle'ın ilk aşamasındaki Zehirli Kertenkele artık yeşile boyanmış Ateş Semenderi değil, iki ayak üstünde, boynuzlu kendi modeliyle (`Canavarlar/zehirli_kertenkele.glb`, `MonsterView.Models`). Değerleri (can, hız, saldırı, boyut) aynı. Yaratık Defteri ve site resmi yenilendi.
- **Düello Sezonu sitede, etkinlik haritaları harita listesinde yok (0.297.0, Yavuz 26.12.2026):** sitenin Etkinlikler sayfasında
  Düello Sezonu bölümü ve takvim satırları `server/data/duello.yaml`'dan gelir (`server/internal/login/web_duello.go`). Oyundaki
  büyük haritanın listesinde yalnız geçitle gidilen altı harita çıkar; etkinlik haritası ancak oyuncu içindeyken görünür.
- **Agora'nın hizmetleri meydana yayıldı, geçit iki yüzlü (0.294.0, Yavuz 26.12.2026):** demirci, banka ve PvP tüccarı şehrin boş
  duran güney yarısına taşındı (demirhane, sütunlu banka binası, savaş çadırı; yanlarında han ve kuyu). Yerler `genel.yaml → sehir`
  (`yon`: baktığı yön), yapılar `client-godot/Harita/vadi_sus.json → yapi / esya / agac`, yürünmez kutuları `haritalar.yaml →
  engeller`. "Git" görünmeyen NPC'ye de doğrudan yürür. Geçit kapısının iki yüzü de aynı, içinde dönen girdap, çevresinde ışık
  halkası var (`tools/meshy/gecit_cift_yuz.py`, `Stil/gecit_girdap.gdshader`). Fenerler ve evler uzakta sade çizilir: doğuş yerinde
  üçgen %7-11 azaldı.
- **Yakın kamera ve küçülen özel mesaj (0.272.0, Yavuz 26.12.2026, yalnız istemci):** kamera en çok 13 m uzaklaşır (eskiden 28 m); Ayarlar → Kamera → Yukarıdan 12 m'den bakar (eskiden 15 m). Sayılar `CameraRig.cs`. Özel mesaj penceresinde çarpının yanındaki tire pencereyi küçültür: dövüş kaydının üstündeki satırda bekler, dokununca aynı konuşma ve yarım kalan yazıyla açılır; çarpı satır bırakmadan kapatır (`OzelMesaj.Kucult`).
- **Özel mesaj penceresi (0.262.0, Yavuz 25.12.2026):** fısıltının yerine, Knight Online'daki gibi sohbet alanının dışında ayrı pencere (`OzelMesaj.cs`). Pencere küçük ve taşınabilir, oyunu karartmaz. Kapalıyken gelen mesaj ekranı kesmesin diye pencere açmaz: dövüş kaydının üstünde tek satır haber çıkar, dokununca konuşma açılır. Açan yerler: hedef kutusundaki oyuncu menüsü, sohbette ada dokunmak, `/w isim mesaj`, Arkadaşlar → Mesaj, pazar tezgâhı → Satıcıya Yaz, Menü → Mesajlar. Yazışma yalnız oyun açıkken durur. Sunucu `ChatMessage.target_name` ile kime gittiğini, `ErrorResponse.whisper_to` ile hangi mesajın neden gitmediğini söyler. Deneme: `--ozel-mesaj`.
- **Oyuncu menüsü (0.261.0, Yavuz 25.12.2026, yalnız istemci):** oyuncu seçince ekrana düğme çıkmaz. Özel mesaj, Partiye davet, Takas, Klana davet, Arkadaş ekle ve Şikâyet, üstteki hedef kutusuna (üç nokta) dokununca açılan menüdedir; seçim yapınca, dışarı dokununca ya da hedef değişince kapanır (`OyuncuMenusu.cs`, satırlar `HudScreen.Target.cs`). Deneme: `--sikayet`.
- **Oyunun adı Elvoras Online (0.271.0, Yavuz 26.12.2026):** uygulama adı, giriş ekranı, güncelleme penceresi, site başlıkları ve "Elvoras Online Ekibi" postaları (göç `0021_elvoras_online.sql`). **Elvoras** tek başına artık yalnız hikâyedeki ülkenin adıdır; hikâye, görev ve duyuru metinleri bu yüzden değişmedi. Oyunun kendisinden söz eden yeni metne "Elvoras Online" yazılır. Aynı kalanlar: Android paket adı, imza anahtarı, APK dosya adı (`elvoras-<sürüm>-<kod>.apk`; sunucu bu ada bakar), sunucu adresi, servis ve veritabanı adları, telefondaki fotoğraf klasörü (`Pictures/Elvoras`).
- **Oyunun adı Elvoras (0.260.0, Yavuz 25.12.2026):** eski adı Diyarlar'dı. Oyun, uygulama, site, hikâye, "Elvoras Ekibi" postaları ve APK dosyası (`elvoras-<sürüm>-<kod>.apk`) yeni adla. Android paket adı (`com.neodijital.mmorpg`) aynı kaldı: güncelleme eski uygulamanın üstüne kurulur, hesap ve ayarlar durur. Bilerek eski adla kalanlar: GitHub gizli ayarı `DIYARLAR_DEBUG_KEYSTORE`, eski APK adını tanıyan kod, uygulanmış veritabanı göçü `0018_site.sql`. Deneme değişkenleri artık `ELVORAS_ETKINLIK_TEST`, `ELVORAS_DUELLO_TEST`.
- **Resmî oyun sitesi (0.259.0, Yavuz 25.12.2026):** loginserver sunar; ayrı program ya da klasör yoktur (`internal/login/web*.go`, sayfalar ve resimler `internal/login/web/`). Haber, sınıf, dünya, hikâye, etkinlik saati ve sıralama sayfaları oyunun kendi verisinden (`server/data`) ve veritabanından gelir. Hesap: üyelik, giriş, şifre, kurtarma kodu, destek talebi, hesap silme (30 gün). Ekip paneli `/ekip`: GM karakterinin hesabı yöneticidir; "destek" yetkisi verilen hesap yalnız talep cevaplar ve en çok 7 gün susturur. Paneldeki cevap ve cezayı oyun sunucusu `panel_jobs` tablosundan 3 saniyede bir alır.
  - **Adresler:** resmî adres `https://elvorasonline.com` (Yavuz, 26.12.2026; `server/data/site.yaml` → `adres`). `http://SUNUCU:7000/` de çalışır ama yalnız herkese açık sayfaları gösterir. Adres sunucuya bağlanıp https ile ilk kez açılana kadar site kimseyi oraya göndermez; açılınca şifre isteyen sayfalar kendiliğinden oraya yönlendirir (`web.go` → `alanAdi`). Oyunun bağlandığı sunucu adresi ayrıdır, değişmedi.
  - **Alan adını bağlamak (bir kez, sırayla):** 1) DNS'te `@` ve `www` A kaydı sunucunun IP'sine. 2) Plesk'te alan adı eklenir (boş site), Let's Encrypt sertifikası `www` ile birlikte alınır. 3) IIS'e URL Rewrite ve Application Request Routing (ARR) kurulur; IIS Yöneticisi → sunucu → Application Request Routing Cache → Server Proxy Settings → yalnız "Enable proxy" işaretlenir (sunucudaki öbür siteler etkilenmesin diye başka ayara dokunulmaz). 4) `server/scripts/site-web.config` yalnız bu alan adının kök klasörüne `web.config` adıyla konur. İletişim bilgileri `site.yaml`'a yazılır.
  - **Resimler:** Sınıf resimleri: `--sinif-modelleri` denemesi karakterleri duruşuyla dışa yazar, `tools/site/karakter_ciz.py` (Blender) çizer, `tools/site/resimler.py <klasör>` siteye koyar. Öbür resimleri klasörsüz `tools/site/resimler.py` webp yapar.
  - **Yeni içerik eklenince site de güncellenir (Yavuz, 25.12.2026):** `/zindan` (Unutulmuş Mahzen, özel eşyalar, kutular; `web_zindan.go`) ve `/kule` (Nöbet Kulesi; `web_kule.go`), `/dunya#hazine` (Hazine Haritaları; `web_hazine.go`) sayı ve adları `zindan.yaml`, `esyalar.yaml` ve `kutular.yaml`'dan alır, değer değişince kendiliğinden değişir. Elle eklenecek olan yeni tür içerik, resimler (`y_<canavar>`, `e_<eşya>`, `harita_<ad>`; eksikse `TestSiradakiler` düşer) ve haberdir (göçle ya da `/ekip/haberler`).
- **Destek talepleri (tiket) (0.259.0, Yavuz 25.12.2026):** her şikâyet, hata, soru, öneri, hesap sorunu ve itiraz numaralı bir taleptir (`#12`). Ayarlar → Destek → "Taleplerim": oyuncu durumu (inceleniyor, cevaplandı, kapandı) ve yazışmayı görür, altına yazar; ekip cevap verince posta ve menüde kırmızı nokta gelir. Kapanan talebe yazılmaz; ekip cevap vermeden art arda en çok 5 satır. Tablolar `reports` + `report_messages`, kod `internal/store/ticket.go`, `internal/game/ticket.go`, istemci `TalepWindow.cs`. Deneme: `--sikayet`.
- **Silineni geri alma (0.258.0, Yavuz 25.12.2026):** çöp kutusunda silinen eşya oyundan çıkana kadar tüccarın "Geri Al" sayfasından satış fiyatının 10 katına alınır; tüccarın almadığı eşyanın (SC, kutu, mühür, kostüm) tanesi 100.000 Gold (Claude önerisi). `internal/game/lock.go`, deneme `--esya-guven`.
- **Eşya kilidi, geri alma, fiyat uyarısı (0.247.0, 24.12.2026):** kilitli eşya satılamaz, silinemez, verilemez, yükseltilemez, birleştirilemez (`internal/game/lock.go`, kayıtta `k` ve `kilit`). Tüccara satılan son eşyalar aynı fiyata geri alınır, liste oyundan çıkınca silinir. Pazar, eşyanın son satışlarından olağan fiyatını bulur (`internal/game/prices.go`); ilan çok yüksekse satırda ve onayda yazar, satıcı çok ucuza koyarken uyarılır. Deneme: `--esya-guven`.
- **Ayrıntılı grafik ayarları (0.245.0, Yavuz 24.12.2026):** Ayarlar → "Ayrıntılı ayarlar". Düşük/Orta/Yüksek temel kalır; oyuncu çözünürlük, gölge, kenar yumuşatma, efekt, çimen ve süs, ışık ve sis, karakter ve zemin satırlarını tek tek değiştirir (`GraphicsQuality.Ayrinti.cs`). Seçenekler değerini kademe tablosundan (`Profiller`) kopyalar; tabloya yeni alan eklenince bir satıra da eklenmeli, `--grafik-ayrinti` unutulanı bulur. Hazır seviye seçilince satırlar sıfırlanır. Kare hızı sınırı kademeden bağımsız: 30 / 60 (varsayılan) / 90 / 120, 60'ın üstü yalnız ekran o hızdaysa görünür ("Düşük kademede kare hızı"nın yerine geçti). Kasma koruması ve ısınma sınırı seçimin üstünde geçici çalışır, koruma en çok 60 FPS'i hedefler. Deneme: `--grafik-ayrinti` (korumayla birlikte: arkasına `--akici-koruma`).
- **Orta seviye telefonlarda akıcılık (0.240.0, Yavuz 24.12.2026):** (1) Skill düğmeleri ve küçük harita dokuya bir kez çizilir (`CizimOnbellek.cs`), şehirde arayüzün çizim çağrısı 531'den 175'e indi. (2) Kademelere yön süzmesi (`Aniso`: Düşük 0, Orta 1, Yüksek 2), uzak üçgen eşiği (`LodEsik`: 3 / 1,5 / 1) ve keskinleştirme (`Keskin`: Düşük'te kapalı) alanları geldi. (3) FPS hedefin %90'ının altında kalırsa `GrafikIzleyici.Akici.cs` sırayla 3B çözünürlüğü düşürür (×0,88 / 0,76 / 0,65), pahalı efektleri kapatır, en son 30 FPS'e sabitler; 45 sn rahat giderse geri alır. Ayar: "Isınınca, kasınca hafiflet". (4) Adreno 615-620 ilk girişte Düşük'ten başlar; kısa kenarı 1080 pikseli aşan ekranda 3B 1080'e göre çizilir. (5) Ayarlar'a "Düşük kademede kare hızı" (60 varsayılan / 30) ve "Hız göstergesi" geldi. Denemeler: `--akici-koruma`, `--akicilik --dokum` (çizim dökümü), `--gorsel-olcum --arayuz --dene="ad:Alan=değer+..."`, `--onbelleksiz`, `--hiz-gunluk`.
- **Oyunun hikâyesi (0.251.0, Claude kararı 25.12.2026, Yavuz'un gece görevi):** bütün oyun tek bir hikâyeye bağlandı: Güneş Mührü. Yazıların hepsi `server/data/hikaye.yaml`'da (dünyanın aslı ve yazım kuralları dosyanın başında); sunucu `GameData.story` ile yollar, yazı değiştirmek için APK gerekmez. Kurallar `internal/gamedata/hikaye.go` (uzunluk ve eksik söz denetimi), `internal/game/story.go`.
  - İstemci: yeni karaktere resimli açılış (`HikayeAnlatim`), görev bitince konuşma kutusu (`HikayeKutusu`; sohbetin üstünde, oyunu durdurmaz), bölüm girişi, NPC selamı, Görevler → Hikâye sekmesi (Güneş Mührü n/8, okunabilir bölümler), yükleme ekranında haritanın hikâyesinden satırlar. Ne zaman konuşulacağı `Gameplay/Hikaye.cs`. Görülen anlatımlar karakterle saklanır (`mapQuests.hikaye`).
  - Görevler: 23-33. seviyede hiç günlük görev yoktu ve 13-22. seviyeye 26-28. seviye canavar veriliyordu; 14 yeni günlük görev eklendi. Yeni son bölüm "Eski Devler" (55+): altı dünya bossu birer kez.
  - Yaratık Defteri (0.253.0, 25.12.2026): Görevler → Yaratıklar. Ptolemaios'un her canavar için bir notu (`hikaye.yaml` → `yaratiklar`), canavarın resmi ve kaç kez kesildiği; ilk kesişte açılır, ödülü yoktur. Sayılar karakterin ilerlemesinde (`harita_gorev.yaratik`), yalnız defter açılınca yollanır (`BeastBook`). Yeni canavara not ve resim gerekir (`TestYaratikDefteri`; resim `--yaratik-resimleri`, `isle.py --yaratiklar`).
  - Dünya bossu duyuruları (0.255.0, 25.12.2026): boss çıkınca, yenilince (yenen partinin adlarıyla; önceden duyurulmuyordu) ve kaçınca tellalın sözü eklenir (`hikaye.yaml` → `duyurular`). Bölge tüccarları (Silvanus, Charon, Ptolemaios, Vulcanus) artık Hermes'in değil kendi portrelerinin modeliyle görünür (`NpcView.KisiGorunusu`; deneme `--bolge-tuccarlari --isim=Yavuz`). Unique eşyaların açıklamasına hikâyeye bağlı birer söz eklendi (`esyalar.yaml` → `aciklama`); set kartı bakanın değil setin sınıfının statını yazar.
  - Resimler oyunun kendi modellerinden: `tools/hikaye-resimleri` (`--kisi-portreleri`, `--hikaye-resimleri`). Deneme: `--oto-test --tek-harita --hikaye` (`--isim=Yavuz` ile son ve dolu sekme).
- **Düşük kademede netlik (0.242.0, Yavuz 24.12.2026):** adlar, unvan, klan, konuşma balonu, kontrol simgeleri ve hasar sayıları artık 3B görüntüyle birlikte küçülmez, ekranın kendi çözünürlüğünde çizilir (`EkranYazisi.cs`, katman 1). Duvar, büyük süs ve tepe arkasındaki ad `KameraEngel.Gorunur` ve arazi yüksekliğiyle gizlenir. Düşük'te 3B ölçek 0,67'den 0,80'e çıktı ve 2x MSAA açıldı; kasma koruması Düşük'te yine 0,45'e kadar indirebilir (3. basamak ×0,56).
- **Düşük kademede canlı karakterler (0.243.0, Yavuz 24.12.2026):** karakter, yaratık ve silahta kabartma ve metal parlaması artık Düşük'te de açık (`Profil.KarakterAyrinti` → `stil_kalite` 0,4; çevrede yine kapalı). Tam ekran keskinleştirme yerine yalnız canlıların dokusu keskinleşir (`toon_ortak.gdshaderinc` → `canli_doku`). `LodEsik` Düşük'te 3'ten 2'ye indi.
- **Ekran düzeni ve okunurluk (0.256.0, 24.12.2026, gece çalışması):** Ayarlar → "Ekran düzeni" (`EkranDuzeni.cs`): joystick, skill, sohbet, dövüş kaydı, harita, parti ve karakter kutusu sürüklenir, %70-%140 arası boyu değişir, "Solak düzeni" tuşları sola alır, joystick istenirse yalnız kendi dairesinden yürütür. HUD'a yeni parça eklenince uygun `DuzenGrubu`'nun içine konur, yoksa taşınmaz. Yer ve boy telefonda saklanır (`Settings` → `duzen`). Pencere açıkken arkası kararır. Küçük yazılar büyüdü (menü, harita, kuşanma yuvaları, kale savaşı şeridi); yeni yazı 1920x1080 biriminde 22'den küçük olmasın. Giriş ekranındaki "Bu cihazda açık kal" onay kutusu oldu. Sunucu: yeni karakter `genel.yaml` → `sehir.ilk_bakis` yönüne bakarak doğar (anıt ve kale), meydanda tezgâh yokken tellal beş kat seyrek seslenir. Deneme: `--duzen` (`DuzenTest.cs`).
- **Savaşta okunurluk ve pencere düzeltmeleri (0.257.0, 25.12.2026, gece çalışması):** (1) Hasar sayıları: aynı hedefe art arda gelenler birbirini yukarı iter, binmez; büyük belirip yerine oturur, kritikte daha belirgin (`FloatingText.cs`). (2) Kalabalıkta üst üste binen adlardan yakındaki kalır, arkadaki solar; kendi adın ve seçili hedef hep görünür (`EkranYazilari.Seyrelt`). Konuşma balonu ada binmez. (3) Orman, bataklık ve Kül Dağları'nın 3B ağaçları da kamera ile karakterin arasına girince seyrelir (`Stil/toon_agac.gdshader`). (4) Pazar → İlanlarım'daki "Tabelan" satırı harf harf alt alta iniyordu; aynı hata başka satırda çıkmasın diye `UiKit.Label` yan yana dizilen dar yazıda sarmayı kapatır. (5) Kayıt ekranı giriş ekranıyla aynı yerleşimde; kurtarma kodu büyük yazılır; şikâyette "engelle" işaret kutusu; düello kuralları başlıklı liste (`UiKit.Kurallar`); sunucunun yazdığı Gold miktarları noktalı (`binlik.go`); oyunun kendi postasına cevap düğmesi çıkmaz. (6) Ses: kalabalık dövüşte cızırdamasın diye ana çıkışta sınırlayıcı var, başkasının vuruş sesi kendininkini bastırmaz.
- **Kalabalıkta akıcılık, az veri, küçük APK (0.248.0, 24.12.2026, gece çalışması):** (1) Uzaktaki oyuncu, NPC ve yaratıkların klibi 18 m ötede saniyede 28, 32 m ötede 18 kez ilerler (`SeyrekKlip.cs`; ekranda 20'den çok varlık varsa sınırlar 11 ve 22 m; seçili hedef hep her karede). Şehirde 60 oyuncuyla ana iş parçacığı 3,50 yerine 2,42 ms. Kapatma: `--her-kare-klip`, ölçüm: `--kalabalik-sehir`. (2) Yürüyenler `WorldUpdate.packed_moves` ile sıkışık gider (`server/internal/game/packed_moves.go`, istemci sürümü 14; eskisi `moves` almayı sürdürür): 60 botla trafik 890 yerine 442 KB/sn. (3) Dekor kabartmaları, kask, eldiven ve çizme dokuları 512'ye indi, kullanılmayan eski gövdeler ve kart çimenler APK'ya girmez (`export_presets.cfg` → `exclude_filter`). (4) Oyunda yalnız gereken haritanın arazisi hemen hesaplanır, kalanlar o açıldıktan sonra teker teker (`WorldBuilder.cs`): iki çekirdekte ilk yükleme 2,5 yerine 2,0 sn.
- **Sekiz nesneye gerçek model (0.303.0, Yavuz 26.12.2026, yalnız istemci):** kodla çizilen deri çadır, tapınak sütunu (sağlam, kırık, dip, devrik), sivri kazık, sarmaşık kapısı, mangal, Agora köprüleri, zindan kemeri ve meşale ayağı artık Tripo modeli (`Doga/Bitki/Kit_*`). Hazırlama: `tools/tripo/dekor_hazirla.py`, sonra `kit_kes.py` (keser, orantılar, metreye çevirir). Köprü 12 m'lik parçalardan dizilir ve yükseklik haritasına göre eğilir (`Bridges.Hazir`). Model dosyası yoksa eski kodla çizilen hâli kullanılır. Yürünen yerler ve çarpışma değişmedi. Deneme: `--kopru`, `--jungle`, `--zindan --zindan-yalniz=gez`, `--kale-savasi --kale-yalniz=gez`.
- **Kalıcı binek yok, süre kullanınca başlar, kullanılmayan satılır (0.301.0, Yavuz kararları 26.12.2026):** Bütün binek ve periler sürelidir. Kutulardan 7, 15 ya da 30 günlük at ve kartal çıkar (kısa olan daha sık; karaktere bağlıdır, satılamaz), mağazada 30 günlükleri satılır (`tur: sureli`, `esyalar.yaml`). Eşya çantada bekler; süre "Kullan" denince, kostümde ilk takınca başlar, süresi işleyen varsa üstüne eklenir. Mağazadan alınıp kullanılmamış olan pazara, takasa, postaya konur (pazarda "Binek" ve "Kostüm" sekmeleri). Süresi başlamış kostüm çıkarılsa da satılamaz (`World.bound`), çünkü el değiştirirken süresi sıfırlanırdı. Eski binek mühürleri 30 günlük eşyaya, öğrenilmiş kalıcı binekler ilk girişte 30 güne döner (`Progress.surelendir`); GM'in de kalıcı bineği yok (`/ver doru at`, `/ver kartal`, `/ver peri`). İkonlar 3B modelden: `--oto-test --sureli-ikon`.
- **Koruma Tılsımı'nın adı Elvoras Grace oldu (0.302.0, Yavuz 26.12.2026):** yalnız görünen ad değişti (çanta, Demirci, rehber, pazar, site); eşyanın kodu `koruma_tilsimi` ve etkisi aynı, oyuncuların elindekiler kaybolmaz.
- **Koruma Tılsımı artık şans veriyor (0.300.0, Yavuz 26.12.2026):** tılsım takılıyken +5'e kadar her basma kesin tutar; +6'ya 18, +7'ye 15, +8'e 10, +9'a 4, +10'a 2 puan ekler (şanslar %68, %50, %20, %9, %4). Eski koruması kalktı: başarısız olursa eşya tılsımla da yanar (eskiden 1 artı düşerdi). Tılsım +4 ve üstünde her denemede harcanır, +1..+3'te harcanmaz. Değerler `yukseltme.yaml` → `tilsim_garanti`, `tilsim_ek_sans`. Demirci penceresi tılsımlı şansı gösterir, yanabilecek her basmada onay sorar. Deneme: `--demirci`.
- **Mağaza ekranı (0.299.0):** Menü → Mağaza. Elmas'la Işık Perisi, binekler, 30 günlük Warie kostümü ve SC'ler alınır; seçilen ürün kendi karakterinin üstünde görünür. Ürünler ve fiyatlar `server/data/magaza.yaml` (fiyatlar öneri), kod `internal/game/magaza.go`, istemci `MagazaWindow.cs`. Mağaza açılana kadar (`acik: false`) kutucuk oyuncularda "YAKINDA" durur, yalnız GM dener (`/elmas 1000`). Elmas paketi satışı Google Play sürümüyle gelecek. Deneme: `--oto-test --tek-harita --isim=Yavuz --magaza`.
- **Kısa açılış (0.290.0, 26.12.2026, gece çalışması):** oyun içi arayüz ve karakter oluşturma ekranı giriş ekranından sonra, adım adım kurulur (`UiScreen.Adimlar`: uzun ekran araya `yield return 0` koyar; `GameUI.KurulumuYurut`; `GameUI.Hud` daha önce istenirse kurulum o anda biter). Ada modellerinin normalleri oyun açılırken değil içe aktarırken yumuşatılır (`Harita/yumusat.gd`; yeni ada modelinde `.import` → `import_script/path`). Bilgisayarda giriş ekranı 2,0 → 0,9 sn, Agora'nın yüklenmesi 1,26 → 0,82 sn.
- **Doku ayarı APK'ya yansıyor (0.252.0, 24.12.2026, gece çalışması):** GitHub derlemesi, resmi değişmeyip yalnız `.import` ayarı değişen dokunun eski halini önbellekten alıyordu; 0.248.0'da küçültülen dokular bu yüzden eski boyuyla çıktı. `.github/scripts/iceaktarma-tazele.py` ayarı değişenlerin eski çıktısını derlemeden önce siler. APK 683 yerine 626 MB, güncelleme ~19 MB.
- **Daha küçük APK, hafif uzak çimen (0.254.0, 24.12.2026, gece çalışması, yalnız istemci):** Agora ve Savaş Ovası'nın tek parça zemin dokusu 4096 yerine 2048 (yalnız renk haritası; yakın ayrıntı ayrı dokulardan gelir). Hazır kale gelince hiç açılmayan eski evler (`Doga/Sehir/Yapi`) ve eski bitkiler APK'ya girmez (`export_presets.cfg` → `exclude_filter`; yeniden kullanılacak model önce oradan çıkarılmalı). Yüksek kademede 9 m'den uzak çimen parçası kıvrımsız yaprakla çizilir (`Cimen.cs`). APK 626 yerine 601 MB.
- **Bütün haritalar Agora yükünde (0.263.0, Yavuz 25.12.2026, yalnız istemci):** Agora telefonda kasmıyor, öbür haritalar onunla kıyaslandı (`--oto-test --harita-yuku`, `HaritaYukuTest.cs`: her yaratık yerinde oyuncu, üç yoldaş ve çevredeki yaratıklarla çizim çağrısı, üçgen, kare süresi; `--headless` ile işlemci süresi). (1) Huş ve koru kartlarının _a, _b, _c çeşidi tek MultiMesh'te (`Nature.KartAgac`, `toon_kart.gdshader` → `cesit`), dörtgenleri ağacın dış çizgisine kırpık (`tools/meshy/kart_kirp.py`). (2) Orman ve Bataklık'ta mantar, çiçek ve eğreltinin 64 m'lik parça başına tek çeşidi olur. (3) Orman'da 20 × 20 m'de en çok 6 kart ağaç (`Theme.KartSinir`). (4) Kanyon kaya oluşumları 256 yerine 96 m'lik parçalarda. (5) 3 m'den kısa yaratık Düşük ve Orta'da 26 m'den uzakta güneş gölgesi düşürmez (`Profil.YaratikGolge`). Yeni harita ya da süs eklenince bu ölçüm koşulur; ağır %5'lik bakış Agora'nınkini (yaklaşık 800 bin üçgen, 190 çizim) aşmasın. Telefonda ölçülmedi.
- **Hafif uzak anıt (0.258.0, 25.12.2026, Yavuz'un onayıyla, yalnız istemci):** Agora meydanındaki anıt (80 bin üçgen) 55 m'den uzakta 34 bin üçgenlik kopyasıyla çizilir (`Harita/vadi_anit_uzak.glb`, `Island.AnitUzak`, araç `tools/meshy/anit_sade.py`). Yakında özgün model kalır, gölge ve yürünebilir alan değişmez. Doğuş noktasından bakışta 505 yerine 459 bin üçgen. Telefonda ölçülmedi.
- **Seri basma sınırı ve combo (0.244.0, 0.246.0; Yavuz 24.12.2026):** sürekli (ana) skill'lerin (Güçlü Darbe, Tekli Ok, Ateş Topu, Kutsal Işık) kendi beklemesi 0,1 sn'dir, düğmede süre saymaz. Yalnız tuşa basan oyuncu animasyon kilidini (1 sn, `dovus.ortak_bekleme`) bekler; çarpanlar buna göredir. Combo (`genel.yaml` → `dovus.combo`, `server/internal/game/combo.go`): dururken basılan skill'den en az 0,1 sn sonra başlayan 0,3 m'lik adım kilidi keser, skill hemen yeniden basılır (iki skill arası en az 0,3 sn; ok ve vuruş ~0,24 sn'de çıkar) ve ana skill yarı mana harcar. Okçu adımdan sonra durmalı, ama `yay.durma_suresi` beklemez. Yürürken basılan ok reddedilmez, Okçu durunca kendiliğinden atılır (0.264.0, `okBekle`; deneme `--kombo --sinif=2`). Koşarken basılan skill combo olmaz. Deneme: `--kombo --isim=Yavuz --sinif=1` (`KomboTest.cs`). Ölçüm: `PVP_SIM=1 PVP_SIM_SADECE=1v1 PVP_SIM_YOLLAR=1 PVP_SIM_TIK_MS=50 PVP_SIM_KOMBO=1`, `DPS_OLCUM_KOMBO=1`; `COMBO_ADIM_SN=0.35` insan hızı, yazılmazsa kusursuz el.
- **Hiçbir sınıf koşarken saldırı skill'i atamaz (0.298.0, Yavuz 26.12.2026):** Okçu ve Büyücü'deki kural artık Savaşçı, Hançer Çevik ve Sağlıkçı'da da var (`durmali`, `durmaSuresi`): hasar ve zayıflatma skill'leri dururken çıkar, koşarken basılan durunca kendiliğinden atılır. Uzaktan atılanlar 0,3 sn (`dovus.durma_suresi`), yakın dövüş skill'leri 0,1 sn sonra (`dovus.yakin_durma_suresi`; 0,3 iken kaçan Büyücü Hançer'i %93 yeniyordu). Combo artık her sınıfta adımdan sonra durunca olur. Atılım, Arkadan Vuruş, Kaçış Atışı, Işınlanma, güçlendirme, iyileştirme, normal vuruş ve düello maçı serbest. 1'e 1 (60. seviye, eşleşme başına 30 dövüş, uzaktan vuranlar kaçarken): Şifa Sağlıkçı %64 → %27, Savaşçı %52 → %65, Hançer %32 → %44, Atak Sağlıkçı %44 → %57, Büyücü %68 ve Okçu %40 aynı.
- **Büyücü koşarken büyü atamaz (0.296.0, Yavuz 26.12.2026):** Büyücü'nün hasar ve zayıflatma skill'leri, Okçu'nun okları gibi yalnız dururken atılır (son adımdan 0,3 sn sonra; `genel.yaml` → `dovus.durma_suresi`, 0: kural yok; sunucu `durmali`, `kosarkenOlmaz`). Koşarken basılan büyü kaybolmaz, 1 sn içinde durunca kendiliğinden atılır; koşmaya devam edene nedeni söylenir. Combo adımından sonra duran 0,3 sn beklemez. Işınlanma, Mana Kalkanı, normal vuruş ve düello maçı serbest. 1'e 1 ölçümü (kaçarak oynayan Büyücü, ayna hariç, eşleşme başına 40 dövüş): 60. seviyede %82 → %67, 35. seviyede %76 → %52; durarak oynayan %44 → %46. Deneme: `--kombo --sinif=3`.
- **Denge denetimi (25.12.2026, gece çalışması, yalnız sunucu):** (1) 1'e 1: öbür ırktan oyuncuya büyü vuran 1,2 sn %45 yavaş yürür (`genel.yaml` → `pvp.buyu_yavaslama`), çünkü koşarak büyü atan Büyücü yakın dövüşçüye hiç yenilmiyordu; `pvp_carpan` değerleri yeniden ayarlandı. Büyücü'nün oyunculara büyüsü 60'ın altında seviye başına %1 zayıflar (`pvp.buyu_seviye_azalma`). (2) Hançer Çevik'in ana skill'i olmadığı için combo'su bekleyen hasar skill'lerini 0,5 sn kısaltır (`dovus.combo.kisalma`). (3) Kutsal Işık canavara × 0,85 (Şifa Sağlıkçı 60. seviyede tek başına kasılamıyordu). (4) Harita bossları 7. dakikada öfkelenir (`bosslar.yaml` → `ofke`): Sağlıkçı uzun sürede tek başına kesemez. 25+ bossların XP ve Gold'u arttı. (5) Kutu ve giriş ödülü Gold'u açanın seviyesiyle büyür (`seviye_gold`). (6) Haftalık PvP Gold'unun tamamı 500 puan ister (`pvp.tam_odul_puani`). Ölçümler sahte saatle birkaç saniyede biter (`sim_saat_test.go`; `SIM_VERI=klasör` ile denenen veri): `PVP_SIM_KACAN=1` büyücü kaçarak, `PVP_SIM_KOMBO=hepsi` iki taraf combo'lu, `PVP_SIM_SEVIYE`, `PVP_SIM_ESYA`, `PVP_SIM_ARTI`. Üçüncü tur: Canavar Dalgaları katılanların ortalama seviyesi 18'i aşınca aradaki fark kadar güçlenir (`etkinlikler.yaml` → `seviye_taban`, önce hep 10-18. seviye; can, saldırı, XP ve Gold birlikte artar) ve Yüksek parşömen 1.500.000 yerine 750.000 Gold. Ölçüm: `DALGA_SIM=1 go test ./internal/game -run TestDalgaSim -v`. Okçu'nun yay skill'leri oyuncuya karşı 60'ın altındaki her seviye için %0,5 güçlenir (`pvp.yay_seviye_artis`; 35. seviyede galibiyet %25 → %42).
  o sürüm kurulmadan oynanmaz. Oyun açılışta (port 7000, `/surum`) kapatılamayan güncelleme ekranını açar; APK oyunun içinde iner.
  Login ve oyun sunucusu eski uygulamayı içeri almaz (`app_code`, `server/internal/apk`), oyundakini 1 dakika uyarıp çıkarır
  (`server/internal/game/surum.go`). Deneme: `--guncelleme-test --eski-surum` (`EskiSurumTest.cs`).
  APK depoda tutulmaz (GitHub 100 MB sınırı): PR main'e birleşince GitHub Actions APK'yı derleyip GitHub Releases'e ekler,
  sunucunun otomatik güncelleme betiği oradan kendisi indirir. Ayrıntı: [server/guncelleme/OKU.md](server/guncelleme/OKU.md).
- **Oyun verisi `server/data/*.yaml`:** sınıflar, skill'ler, canavarlar, bölgeler, bosslar, eşyalar, XP tablosu ve genel
  kurallar kodda değil bu dosyalarda. Değiştirip oyun sunucusunu yeniden başlatmak yeterli; yazım hatası varsa sunucu
  açılmaz ve hangi dosyanın hangi satırı olduğunu Türkçe söyler. Açmadan denetlemek için:
  `.\bin\gameserver.exe -config config.yaml -check-data`. Ayrıntılar: [server/data/README.md](server/data/README.md).

Kod Windows ve Linux'ta değişiklik gerekmeden çalışır.

---

## 2. Windows VPS kurulumu (adım adım)

Komutlar **PowerShell**'de çalıştırılır (Başlat → "PowerShell" → sağ tık → Yönetici olarak çalıştır).

### 2.1 Go
1. https://go.dev/dl/ adresinden **Windows amd64 .msi** (Go 1.26.x veya daha yeni) indir, kur.
2. Yeni bir PowerShell aç: `go version` → `go version go1.26...` yazmalı.

### 2.2 Git
https://git-scm.com/download/win → varsayılan ayarlarla kur. `git --version` ile kontrol et.

### 2.3 PostgreSQL

**Önerilen (VPS'te Docker genelde çalışmaz, çünkü iç içe sanallaştırma gerekir): doğrudan kurulum**
1. https://www.postgresql.org/download/windows/ → "Download the installer" → **PostgreSQL 17**.
2. Kurulumda `postgres` kullanıcısı için bir şifre belirle, port 5432 kalsın. Stack Builder'a gerek yok.
3. Başlat menüsünden **SQL Shell (psql)**'i aç, Enter'larla varsayılanları geç, postgres şifresini gir, sonra:
   ```sql
   CREATE USER mmo WITH PASSWORD 'buraya-guclu-bir-sifre';
   CREATE DATABASE mmo OWNER mmo;
   \q
   ```
   Tabloları sunucu ilk açılışta kendisi oluşturur.

**Alternatif (Docker çalışıyorsa):** `server\deploy` klasöründe `docker compose up -d`
(PostgreSQL + Redis birlikte gelir; şifre `mmo_dev_sifre`).

### 2.4 Redis (Windows için)

Redis'in resmî Windows sürümü yok. İki iyi seçenek:

- **Garnet** (Microsoft'un açık kaynak, Redis uyumlu sunucusu — önerilen):
  1. https://dotnet.microsoft.com/download → **.NET 8 SDK** kur.
  2. `dotnet tool install -g garnet-server`
  3. Yeni PowerShell'de: `garnet-server --port 6379`
  (Belgeler: https://microsoft.github.io/garnet/docs/getting-started)
- **Memurai** (Redis'in Windows'a uyarlanmış hali, Developer sürümü ücretsiz): https://www.memurai.com/

Sunucumuz sadece temel komutları (SET/GET/DEL/INCR/EXPIRE, MULTI) kullanır; ikisi de yeterli.

### 2.5 Projeyi derle

```powershell
cd C:\oyun                      # depoyu nereye klonladıysan
cd server
copy config.example.yaml config.yaml
notepad config.yaml             # aşağıdaki ayarları düzenle
.\scripts\build.ps1
```
PowerShell betik çalıştırmaya izin vermezse bir kez: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`

`config.yaml` içinde değiştirilecekler:
- `database.url` → şifreyi PostgreSQL'de verdiğin şifre yap.
- `login.game_public_host` → **VPS'in genel IP adresi** (telefon buna bağlanacak).
  Sadece VPS'in içinde bot testi yapacaksan `127.0.0.1` kalabilir.

### 2.6 Çalıştır

İki ayrı PowerShell penceresinde (`server` klasöründeyken):
```powershell
.\bin\loginserver.exe -config config.yaml
.\bin\gameserver.exe  -config config.yaml
```
"login sunucusu hazır" ve "oyun sunucusu hazır" yazılarını görmelisin. Kapatmak için Ctrl+C
(oyun sunucusu kapanırken herkesi kaydeder).

### 2.7 Güvenlik duvarı

Telefonların bağlanabilmesi için 7000 ve 7100 TCP portlarını aç:
```powershell
New-NetFirewallRule -DisplayName "MMO Login" -Direction Inbound -Protocol TCP -LocalPort 7000 -Action Allow
New-NetFirewallRule -DisplayName "MMO Game"  -Direction Inbound -Protocol TCP -LocalPort 7100 -Action Allow
```
VPS sağlayıcının panelinde ayrıca bir güvenlik duvarı varsa orada da aç.
**5432 (PostgreSQL), 6379 (Redis) ve 7199 (izleme) portlarını dışarı AÇMA.**

### 2.8 Botlarla test

`config.yaml` içinde `max_registrations_per_hour: 0` yap (yoksa aynı IP'den 20 hesaptan sonra kayıt kesilir),
sunucuları yeniden başlat, sonra üçüncü bir pencerede:
```powershell
.\bin\bot.exe -n 50                       # 50 bot
.\bin\bot.exe -n 50 -fight=false          # sadece dolaşıp sohbet etsinler (varsayılan: canavar keser, skill/iksir kullanır)
.\bin\bot.exe -n 300 -spread 60 -chaos 30s  # 300 bot, dar alanda, arada bağlantı koparıp geri gelir
```
Her 5 saniyede bir özet yazar (çevrimiçi, hata, ping...). `.\bin\bot.exe -h` tüm seçenekleri gösterir.
Sunucu durumunu VPS içinde tarayıcıdan izle: http://127.0.0.1:7199/debug/vars
(`players`, `tick_micros` = bir tick'in mikrosaniye cinsinden süresi; 100.000'i geçerse sunucu yetişemiyor demektir).

### 2.9 Kalıcı Windows servisi olarak çalıştırma

Sunucuların pencere açık tutmadan, VPS açılınca kendiliğinden başlaması ve çökünce yeniden başlaması için:
```powershell
cd C:\oyun\server
.\scripts\install-services.ps1
```
Betik şunları yapar: elle açılmış sunucu/Garnet pencerelerini kapatır, WinSW servis aracını indirir (SHA256 ile doğrular),
Garnet'i `C:\oyun\tools\garnet` klasörüne kurar, üç servis oluşturur ve başlatır:

| Servis | Ne | Bağımlı olduğu |
|---|---|---|
| `mmo-garnet` | Redis yerine Garnet (sadece 127.0.0.1:6379) | — |
| `mmo-login` | Login sunucusu | postgresql-17, mmo-garnet |
| `mmo-game` | Oyun sunucusu (durdururken herkesi kaydeder) | postgresql-17, mmo-garnet |

Servisler yetkisi kısıtlı `LocalService` hesabıyla çalışır. Loglar: `C:\oyun\services\logs`
(`mmo-game.out.log` vb.; 10 MB'ta yeni dosyaya geçer).

Günlük kullanım:
```powershell
Get-Service mmo-*                 # durum
Restart-Service mmo-game          # yeniden başlat
.\scripts\update.ps1              # git pull + derle + servisleri yeniden başlat
.\scripts\uninstall-services.ps1  # servisleri kaldır (kod, veri ve loglar silinmez)
```
PostgreSQL servisinin adı farklıysa: `.\scripts\install-services.ps1 -PostgresService "servis-adi"`.

### 2.10 Otomatik güncelleme

GitHub'da `main` dalına yeni kod birleşince VPS'in birkaç dakika içinde kendini güncellemesi için (bir kez):
```powershell
cd C:\oyun\server
.\scripts\install-auto-update.ps1
```
Her 3 dakikada bir (ve VPS açılışında) SYSTEM hesabıyla çalışan bir zamanlanmış görev kurulur. Yeni commit varsa:
0. Commit telefon sürümünü de yükseltiyorsa APK'sı GitHub'da hazır olana kadar bekler (en çok 30 dakika), sunucu ve APK birlikte yenilenir.
1. Kodu ayrı bir klasörde (`C:\oyun-build`) derler ve testleri çalıştırır. **Başarısızsa çalışan sunucuya dokunmaz.**
2. Başarılıysa servisleri durdurur (oyuncular kaydedilir), `C:\oyun`'u yeni sürüme ilerletir, yeni `.exe`'leri koyar
   (eskileri `bin\prev`'e yedekler) ve servisleri başlatır.
3. Servisler 30 sn içinde ayağa kalkmazsa eski `.exe`'lere geri döner.

İlk çalıştırmada (hangi sürümün çalıştığı henüz kayıtlı olmadığı için) bir kez derleyip yeniden başlatır.
Başarısız bir commit tekrar tekrar denenmez; `main`'e yeni commit gelince yeniden denenir.
Log: `C:\oyun\services\logs\auto-update.log` (canlı izleme: `Get-Content C:\oyun\services\logs\auto-update.log -Wait -Tail 30`).
Elle hemen güncellemek için: `.\scripts\update.ps1`. Kaldırmak için: `.\scripts\uninstall-auto-update.ps1`.
Güncelleme takılırsa (`/durum` "güncelleme yapılamadı" diyorsa) Yönetici PowerShell'de: `irm https://raw.githubusercontent.com/neodijital/mmorpg/main/server/scripts/onar.ps1 | iex` (önce teşhis yazar, sonra yalnız yeniden üretilebilen dosyaları temizleyip günceller).
Disk dolmasın diye güncelleyici her çalışmada eski ve yarım APK'ları, yarıda kesilen derlemelerin artıklarını siler; Go önbelleğini 3 GB'ı geçince ya da boş yer 5 GB'ın altına inince boşaltır.
Boş yer yine de 2 GB'ın altındaysa güncelleme durur (kalan yer veritabanına kalır). `/durum` boş diski de yazar, azalınca "UYARI" der.
`C:\oyun` içinde git'in takip ettiği dosyaları elle değiştirme: güncelleme o zaman durur ve logda yazar
(`config.yaml` takip edilmez, onu değiştirebilirsin).

---

## 3. İstemci (Godot)

İstemci **Godot 4.8 (.NET / C#)** ile yazılıyor; hesap veya lisans gerekmez. `client-godot/` klasörü doğrudan Godot projesidir. Kısaca:

1. .NET 10 SDK'yı kur, Godot'nun **.NET** sürümünü zip'ten `C:\Godot`'ya çıkar.
2. Godot → İçe Aktar → `C:\oyun\client-godot\project.godot` → F5.
3. Kayıt ol → karakter oluştur → oyuna gir. Joystick/WASD ile yürü, sohbet sol üstte.

Ayrıntılı adımlar, Android'e çıktı alma ve karakter modeli ekleme: **[client-godot/README.md](client-godot/README.md)**.

(`client-unity/` eski Unity denemesidir; artık kullanılmıyor.)

---

## 4. Protokol değişikliği

Tüm mesajlar `server/proto/game.proto` dosyasında. Değiştirince `server\scripts\gen-proto.ps1`
çalıştırılır (protoc gerekir). Üretilmiş Go ve C# kodu depoda olduğu için normal derleme için protoc gerekmez.

## 5. Sıradaki işler

- 2. aşamanın kalanı: karakter ve canavar modelleri, animasyonlar (Asset Store + Mixamo), ardından 50–100 kişilik ilk test.
- Dövüş ve ekonomi sayılarının dengelenmesi (`server/data` dosyalarından, kod değişmeden).
- Kalabalık bölgeler için görülen oyuncu sayısına üst sınır (en yakın N oyuncu) — 7. aşamadaki yük testlerinde ayarlanacak.
