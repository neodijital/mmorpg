// Geliştirici aracı: oyunu kendi kendine oynatıp ekran görüntüsü alır (normal oyunda çalışmaz).
// Kullanım (sunucular açıkken):
//   godot --path client-godot -- --oto-test --cikti=/tmp/ekranlar [--sunucu=127.0.0.1] [--sinif=1..4] [--irk=1|2]
//   --gecit: yalnızca geçit testi (geçitten geç, öbür haritada yürü, Dönüş tuşu bölgenin girişine getirmeli)
//   --akicilik: diğer oyuncu/canavar hareketinin akıcılık ölçümü (AkicilikTest.cs); her testte ağ taklidi:
//               --ag-gecikme=ms --ag-oynama=ms --ag-kayip=yüzde, karşılaştırma için --eski-yumusatma, --ara-gecikme=ms
//   --esya-kutulari: GM ile her dereceden eşya (Gümüş, Altın Kakmalı, Mithril, nadir, Valor/Titan/Dragonlord) verir;
//                    çantanın ve Dragonlord bilgi kartının görüntüsü (kutu zemini + sınıf simgesi)
//   --banka: Bankacı'ya git, bankayı aç, çantada ve bankaya sürükle bırak
//   --vitrin=<kullanıcı>: var olan hesabın ilk karakteriyle girip çantanın ve eşya detayının ve Karakter penceresinin
//                         görüntüsünü alır (şifre sifre123)
//   --tezgah-vitrin: GM ile /ver ... x30, 4 mal pazara, tezgâh vitrini uzak/yakın ve tüccarın adet kutusu
//   --pazar-sat: GM ile /ver iksir; Pazar → Sat: adet + tane fiyatı formu, ilana koyma, Ara'da tane fiyatı
//   --pazar-al: başka karakterle; Ara'daki ilk yabancı ilandan adet kutusuyla 3 tane alır (kısmi alım)
//   --pazar: pazar meydanı turu (meydan, tezgâhlar, tezgâha dokunma, Pazar sohbeti, tabela, Hazinedar, menü)
//   --manzara: her bölgenin zemin ve ağaçlarının ekran görüntüsü (şehir + her geçitten bir bölge)
//   --karakterler: sunucusuz; 4 sınıf × 2 ırk karakter modelini yan yana dizip durma, saldırı, büyü ve ölüm
//                  anlarının ekran görüntüsünü alır
//   --canavarlar: sunucusuz; 3B modelli canavarları ve ganimet sandığını dizip durma, yürüme, saldırı, darbe ve
//                 ölüm anlarının ekran görüntüsünü alır
//   --canavarlar2: aynısı, ikinci model paketiyle (ork, trol, harpi/akbaba, akrepler, semenderler, alev kartalı)
//   --canavarlar5: sunucusuz; 0.69.0 Tripo canavarları (taş golem tonları, ogre/Kül Devi, kobra/Su Yılanı)
//   --ciftlik: Çayırlar'daki çiftlik avlularına (Kumeler.cs) kamerayla bakar: her avlu yakından ve kuş bakışı
//   --isaretler: her işaret yapısına (Isaretler.cs; haritalar.yaml → isaretler) yakından ve uzaktan bakar
//   --kumeler: her ortam kümesi çeşidinden (Doga/kumeler.json) en çok iki tanesine, her bölgede, yakından ve kuş bakışı
//   --dekor-yeni: sunucusuz; 0.69.0 Tripo süsleri (kadim ağaç, ağaç kemer, totem) tema malzemesiyle, gerçek boylarında
//   --model-vitrin=Gecit/gecit,NPC/demirci,Kit_Kuyu: sunucusuz; verilen modeller tek tek, oyundaki malzemesiyle yakından
//   --elementler: sunucusuz; ateş/buz/yıldırım mermi, çarpma, durum, dirençli çarpma, Alev Yağmuru, Meteor, Buz Kafesi
//   --canavarlar3: animasyonlu hazır modeller (haydutlar, iskeletler) ve karşılaştırma için iki eski model
//   --kaya: Kızıl Kanyon'un Meshy kumtaşı sütunları ve kayaları (RockFormations.cs): beş oluşuma oyun kamerası yüksekliğinden
//   --silahlar: sunucusuz; 4 sınıf × 2 ırk karakterin elinde geçici modelli silahlar (ozel_*, eşyanın rengine boyalı):
//               durma, saldırı, yakın planlar ve standart silahın boyanmış hali
//   --yaylar: sunucusuz; Okçu yolunun 13 Tripo yayı (0.132.5) ve kıyas için yer tutucu, Çeviklerin elinde
//   --tripo-silahlar [--sira=0..8]: sunucusuz; 0.154.0'da gelen 30, 0.156.0'da gelen 21 (sıra 5-8) Tripo silahı sınıfların elinde (kılıç, hançer, asa, topuz, gürz)
//   --yeni-silahlar: sunucusuz; kendi renkli Meshy silahları (kilic_*, hancer_*, asa_*, topuz_*, balta_*, pala) sınıfların elinde
//   --skill-zamanlama: sunucusuz; skill klibinin vuruş anı (CharacterView.VurusAni), aynı kullanımda tekrar istenince
//                (tuş, "skill başladı" haberi, vuruş) klibin baştan başlamaması, Kalkan Duruşu blok klibi (0.122.0),
//                eskiden hiç oynamayan buff/hareket kliplerinin oynaması (0.115.0; 0.122.0: Işınlanma, Arındıran Vuruş, Kaçış Atışı yeni klipleri)
//   --olum: sunucusuz; bütün canavarlar ölünce yere yatıyor mu, cesetteki etki bitince ayağa kalkan var mı (OlumTest.cs).
//   --canavar-yuruyus: sunucusuz; bütün canavarlar yerinde yürür, klip döngüsünde geri sıçrayan var mı (CanavarYuruyusTest.cs).
//   --yakin-efekt: sunucusuz; yakın dövüş ışıltısı (gri, altın, pembe ışıltılı silah, kritik), can/mana iksiri,
//                  Şifa ve Diriltme ışığı; kare kare (0.116.0)
//   --okcu: sunucusuz; yay tutan Çevik (insan, elf) Longbow klipleriyle durur, yürür, koşar, hançere geçince kendi
//           kliplerine döner; değen ok hedefe saplanıp onunla yürür, ucunda yayın renginde ışıltı (0.119.0)
//   --buyu: sunucusuz; Büyücü/Sağlıkçı ellerinde hazırlık ışığı (ateş, buz, yıldırım, kutsal), Kutsal Işık altın ışını,
//           Mana Kalkanı, Işınlanma, Zırh Eritme ve Lanet damgası; kare kare (0.120.0)
//   --durum: sunucusuz; buff/debuff işaretleri (sersem, kor, susturma, yavaş, kafes, zehir, zırh, Nara, kalkanlar,
//            Sağlıkçı buff'ları, görünmez), 4 işaret sınırı, kalkma; Atılım, Arkadan Vuruş, Gölge Vuruşu, Yer Sarsıntısı,
//            Kör Eden Toz (0.121.0)
//   --skill-animasyon: sunucusuz; 4 sınıf × insan/elf, yetenekler.yaml → anim: yazılı her klip (Animasyonlar/*.glb)
//                vuruş anında donmuş: önden, yandan ve üst gövde yakın planı; --sinif=savasci,cevik ile daralt
//   --silah-ikon: sunucusuz; server/data/esyalar.yaml'daki "model:" yazılı her eşyanın ikonunu 3B modelinden
//                 (eşyanın rengiyle) çizer: Esya/Ikon/<kod>.png, 128 px, şeffaf, köşegene oturur, ince koyu dış çizgili;
//                 --sadece=model1,model2 yalnız bu modelleri kullananları çizer; yay_yer_tutucu atlanır (sembol ikonu kalır)
//   --zirh-ikon: sunucusuz; modelli zırh/miğfer/eldiven/çizmenin ikonunu 3B modelinden çizer (silah ikonu kuralları; tam
//                zırhta miğfer/eldiven/çizme bölgesi ayrı kadraj); --sadece=kod_veya_model,...; --ikon-dizini=DIR denemede
//   --kul: Kül Dağları turu: şehirdeki dördüncü geçitten geçer, yol boyunca dört kuşağı (Kül Etekleri, Kara Cam Sırtları,
//          İblis Kapısı, Kor Zirvesi) yürür ve her birinde oyuncu gözünden ve havadan görüntü alır. Karakter GM olmalı
//          (genel.yaml → gm.karakterler, --isim=) yoksa yoldaki canavarlar onu öldürür.
//   --yayla: yaylaların (Plateaus.cs, Meshy platosu) Çayırlar ve Kızıl Kanyon'dan ekran görüntüsü
//   --ada: şehrin adası (Island.cs): şehirde oyuncu gözünden, kuş bakışı, adanın havadan görünüşü, kapıdan çıkış, büyük harita
//   --sil=<kullanıcı>: var olan hesabın ilk karakteriyle girer; çantadaki ilk eşyayı çöp kutusuna sürükler (kutu kızarır),
//                onay penceresi çıkar, "Sil"e basınca eşya çantadan gider (şifre sifre123)
//   --binek=<kullanıcı>: var olan hesabın ilk karakteriyle girer; çantadaki binek mühürlerini öğrenir, Menü → Binek,
//                bine, koş (hız ölçülür), bineği yuvaya koy ve yuvadan in (şifre sifre123)
//   --binekler: sunucusuz; at ve kartala binmiş karakterler: durma, yürüme, dörtnala (yandan ve arkadan)
//   --halka: sunucusuz; seçim halkası renkleri: canavar, boss, düşman ırk, parti arkadaşı, dost oyuncu, NPC, tezgâh
//   --efekt: sunucusuz; Hazinedar'da kutu açma ve Demirci'de yükseltme (başarılı / yandı) efektinin karelerini alır
//   --cark: sunucusuz; Şans Çarkı penceresi (sahte veriyle): boşta dönüş, çevirme, sonuç ve Gold'lu hak
//   --bak=x,y,z:x,y,z;...: serbest kamera; her çiftte ilk noktadan ikinciye bakıp görüntü alır (arayüzsüz)
//   --kale-kamera [--arena]: şehirde (ya da düello arenasında) duvar dibinde kamera (KameraEngel): yürünen yerlerde sekiz yöne bakıp araya giren var mı ölçer
//   --kale: hazır kale (vadi_kale.glb): doğuş, havadan kale/anıt/Agora/kapı, her NPC'nin yanında "Aç" düğmesi, düğmeyle
//           dükkânı açma, güney kapısının dışı, büyük harita
//   --meydan: kalenin ortasındaki açık meydan ve pazar (kale_meydan.py): havadan, kuş bakışı, pazarın içinden, doğuş, büyük harita
//   --yuvalar: skill/iksir yuvalarını sürükle-bırak ile düzenleme ve Saldır/Durdur butonu
//   --yuva-modu: skill barının sol altındaki Normal / PvP seçimi; iki modun yuva dizilişi ayrı saklanır
//   --gorevler: Menü → Görevler penceresi; bir yaban domuzu kesip görev sayacının ilerlediğini gösterir
//   --pvp: PvP haritası (Savaş Ovası, Harita/savas.glb): şehirdeki geçitten Savaş Ovası'na geçer, kampta oyuncu gözünden,
//          kamptan çıkış, havadan ada, iki kamp ve büyük harita. Karakter genel.yaml → pvp.min_seviye'de olmalı.
//   --kopru: nehrin köprüleri (Bridges.cs, Harita/vadi_kopru.json): her köprü havadan, sonra batı kapısından çıkıp
//            Batı köprüsünden yürüyerek karşıya geçer (oyuncu gözünden). --isim=<GM karakter> ile (yoldaki canavarlar)
//   --tanitim: sunucusuz; tanıtım videosunun sinematik çekimleri, kare kare (TanitimCekimi.cs, TanitimSahneleri.cs)
//   --hikaye: açılış, konuşma kutusu, Görevler → Hikâye (HikayeTest.cs)
//   --yaratik-resimleri: Yaratık Defteri'nin resimleri (HikayeResimleriTest.cs)
//   --kisi-portreleri, --hikaye-resimleri: konuşma kutusunun portreleri, açılış ve son resimleri (HikayeResimleriTest.cs)
//   --giris-kamera, --giris-verisi-yaz, --foto: giriş ekranının dolaşan kamerası ve fotoğraf modu (GirisFotoTest.cs)
//   --pil-ekrani: boşta pil ekranı açılma/kapanma ve engelleri (PilEkraniTest.cs)
//   --gorsel-olcum: görsel iyileştirmelerden önce/sonra ölçüm (Scripts/Dev/GorselOlcum.cs). Oyuna girer; her kalite kademesinde
//            5 bölgenin sabit noktalarında (tools/gorsel-olcum/noktalar.json) kamerayı işaretçiyle taşır, arayüz ve varlıklar
//            gizliyken <kademe>_<bolge>_<nokta>.png alır, --sure sn ölçüp olcum.csv'ye FPS, kare süresi, çizim/üçgen/nesne yazar.
//            Seçenekler: --kademe=pil,dengeli,yuksek --bolge=cayirlar,orman,bataklik,kanyon,kul --sure=10 --kilitsiz
//            (FPS sınırı ve dikey eşitleme kapalı) --noktalar=DOSYA. Karşılaştırma: tools/gorsel-olcum/karsilastir.py
// Akış: giriş → kayıt → karakter oluştur → karakter seç → oyuna gir → sohbet → joystick ile yürü → kamera döndür.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation : Node
{
    string _out = "user://ekranlar";
    int _shot;
    string _myName = "";

    public static bool Requested(out string outDir, out string host)
    {
        outDir = null;
        host = null;
        bool on = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--oto-test") on = true;
            else if (a.StartsWith("--cikti=")) outDir = a.Substring(8);
            else if (a.StartsWith("--sunucu=")) host = a.Substring(9);
        }
        return on;
    }

    /// Günün saatini ve havayı sabitler: "21.5", "12:yagmur", "canli".
    static void AnSabitle(string an)
    {
        var p = an.Split(':');
        GunDongusu.SabitSaat = an == "canli" ? null : float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
        if (an == "canli") { HavaDurumu.Sabit = null; return; }
        var d = new HavaDurumu.Durum();
        Hava.Dev = p.Length > 1 && p[1] == "kar" ? Hava.Yagis.Kar : null;
        if (p.Length > 1 && p[1] == "gokkusagi") { d.Gokkusagi = 1f; d.Islak = 0.6f; }
        else if (p.Length > 1 && Hava.Dev == null)
        {
            d.Tur = Enum.Parse<HavaDurumu.Turu>(p[1], true);
            d.Siddet = 1f;
            d.Islak = d.Yagmurlu ? 1f : 0f;
        }
        HavaDurumu.Sabit = d;
    }

    public override async void _Ready()
    {
        Requested(out var dir, out var host);
        if (!string.IsNullOrEmpty(dir)) _out = dir;
        DirAccess.MakeDirRecursiveAbsolute(_out);
        // Denemeler hep aynı ışıkta: öğlen ve açık hava (--an=21.5:firtina başkasını, --an=canli gerçek saati seçer).
        AnSabitle(OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--an="))?[5..] ?? "12");
        try
        {
            await Run(host);
            GD.Print("[OTO-TEST] BAŞARILI");
        }
        catch (Exception e)
        {
            GD.PrintErr("[OTO-TEST] HATA: " + e);
            await Shot("hata");
        }
        GetTree().Quit();
    }

    async Task Run(string host)
    {
        var ui = GameUI.Instance;
        var client = NetworkManager.Instance.Client;
        if (!string.IsNullOrEmpty(host)) client.LoginHost = host;
        AgSecenekleri();   // --ag-gecikme / --ag-oynama / --ag-kayip / --eski-yumusatma (AkicilikTest.cs)
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--uzun-kare") >= 0) _uzunKare = new UzunKare(GetTree());   // BastanOynaTest.cs
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--karakterler") { await CharacterLineup(); return; }
            if (a == "--giyim-soket") { await GearSocketLineup(); return; }
            if (a == "--cusse") { await CusseTest(); return; }   // CusseTest.cs
            if (a == "--odunc-parca") { await OduncParcaTest(); return; }   // OduncParcaTest.cs
            if (a == "--kasklar") { await KaskTest(); return; }   // KaskTest.cs
            if (a == "--yuzler") { await YuzTest(); return; }   // YuzTest.cs
            if (a == "--zirh-turu") { await ZirhTuruTest(); return; }   // ZirhTuruTest.cs
            if (a == "--silah-turu") { await SilahTuruTest(); return; }   // SilahTuruTest.cs
            if (a == "--giyim-suresi") { await GiyimSuresiTest(); return; }   // GiyimSuresiTest.cs
            if (a == "--kalabalik-olcum") { await KalabalikOlcum(); return; }   // KalabalikOlcum.cs
            // --cusse-yok: Savaşçı iri yapısı olmadan (önce/sonra karşılaştırması)
            if (a == "--cusse-yok") CharacterView.DevCusseKapali = true;
            // --giyim-vitrin=[sinif:cevik,]kask:model,zirh:model,eldiven:model,cizme:model (Giyim/<model>.glb, sunucusuz)
            if (a.StartsWith("--giyim-vitrin=")) { await GearSetLineup(a.Substring(15)); return; }
            if (a == "--canavarlar") { await MonsterLineup(false); return; }
            if (a == "--canavarlar2") { await MonsterLineup(true); return; }
            if (a == "--canavarlar3") { await MonsterLineup(false, true); return; }
            if (a == "--canavarlar4") { await MonsterLineup(false, false, true); return; }   // 0.61.0 modelleri
            if (a == "--canavarlar5") { await MonsterLineup(false, false, false, true); return; }   // 0.69.0 modelleri
            // 0.99.0 Tripo modelleri: --canavar-dizisi=kod:boyut,kod:boyut,... (yakın plan ilk 4'ü)
            if (a.StartsWith("--canavar-dizisi=")) { _dizi = a.Substring(17); await MonsterLineup(false); return; }
            if (a == "--dekor-yeni") { await DecorLineup(); return; }
            if (a.StartsWith("--model-vitrin=")) { await ModelLineup(a.Substring(15).Split(',')); return; }
            if (a == "--binekler") { await MountLineup(); return; }
            if (a == "--silahlar") { await WeaponLineup(); return; }
            if (a == "--yeni-silahlar") { await NewWeaponLineup(); return; }
            if (a == "--unique-silahlar") { await UniqueWeaponLineup(); return; }
            if (a == "--tripo-silahlar") { await TripoWeaponLineup(); return; }
            if (a == "--yaylar") { await BowLineup(); return; }
            if (a == "--silah-ikon") { await WeaponIcons(); return; }
            if (a == "--zirh-ikon") { await ArmorIcons(); return; }
            if (a == "--skill-animasyon") { await SkillAnimTest(); return; }
            if (a == "--kalabalik-efekt") { await KalabalikEfektTest(); return; }   // KalabalikEfektTest.cs
            if (a == "--serit") { await SeritTest(); return; }   // SeritTest.cs
            if (a == "--vurus-hissi") { await VurusTest(); return; }   // VurusTest.cs
            if (a == "--skill-zamanlama") { await SkillZamanlamaTest(); return; }
            if (a == "--yakin-efekt") { await YakinEfektVitrini(); return; }
            if (a == "--olum") { await OlumTest(); return; }
            if (a == "--canavar-yuruyus") { await CanavarYuruyusTest(); return; }
            if (a == "--okcu") { await OkcuTest(); return; }
            if (a == "--buyu") { await BuyuVitrini(); return; }
            if (a == "--durum") { await DurumVitrini(); return; }
            if (a == "--isilti") { await AuraLineup(); return; }
            if (a == "--isilti-kademe") { await AuraLevels(); return; }
            if (a == "--efekt") { await RevealShowcase(); return; }
            if (a == "--cark") { await WheelShowcase(); return; }
            if (a == "--halka") { await RingLineup(); return; }
            if (a == "--okunurluk") { await ReadabilityShowcase(); return; }
            if (a == "--efekt-yuku") { await EfektYukuTest(); return; }   // EfektYukuTest.cs
            if (a == "--hareket") { await HareketTest(); return; }   // HareketTest.cs
            if (a == "--bekleme") { await BeklemeTest(); return; }   // BeklemeTest.cs
            if (a == "--karakter-isigi") { await KarakterIsigiTest(); return; }   // KarakterIsigiTest.cs
            if (a == "--elementler") { await ElementShowcase(); return; }
            if (a == "--tanitim") { await TanitimCekimi(); return; }   // TanitimCekimi.cs
            if (a == "--yaratik-resimleri") { await YaratikResimleri(); return; }   // HikayeResimleriTest.cs
            if (a == "--kisi-portreleri") { await KisiPortreleri(); return; }   // HikayeResimleriTest.cs
            if (a.StartsWith("--sinif-pozlari=")) { await SinifPozlari(a.Substring(16)); return; }   // SiteModelleriTest.cs
            if (a.StartsWith("--sinif-modelleri")) { await SinifModelleri(a.Contains('=') ? a.Substring(a.IndexOf('=') + 1) : ""); return; }   // SiteModelleriTest.cs
            if (a == "--giris-kamera") { await GirisKameraTest(); return; }   // GirisFotoTest.cs
        }
        await Wait(1.0);
        await Shot("giris");

        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--eski-surum") >= 0) { await EskiSurumTest(ui, client); return; }   // EskiSurumTest.cs

        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--guncelleme-test") >= 0)
        {
            // Yerel login sunucusunun update_dir klasöründe daha yeni kodlu bir APK olmalı; --eski-apk= ile kurulu sayılacak APK.
            await Wait(2.0);
            await Shot("guncelleme_soru");
            GD.Print("[OTO-TEST] güncelleme ekranı: " + ui.Guncelleme.Yazi.Replace('\n', ' '));
            ui.Guncelleme.Bas();
            await Wait(0.3);
            await Shot("guncelleme_iniyor");
            await Wait(20);
            await Shot("guncelleme_hazir");
            return;
        }

        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--vitrin=")) { await Showcase(ui, client, a.Substring(9)); return; }
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--sil=")) { await DeleteTest(ui, client, a.Substring(6)); return; }
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--binek=")) { await MountTest(ui, client, a.Substring(8)); return; }

        ui.Show(ui.Register);
        await Wait(0.3);
        await Shot("kayit");

        string user = "test" + (DateTime.UtcNow.Ticks % 1000000);
        await client.RegisterAsync(user, "sifre123");
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.3);
        await Shot("karakter_olustur");

        var cls = CharacterClass.ClassMage;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--sinif=") && int.TryParse(a.Substring(8), out int n)) cls = (CharacterClass)n; // 1 savaşçı, 2 çevik, 3 büyücü, 4 rahip
        _myName = "Deneme" + (DateTime.UtcNow.Ticks % 10000);
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--isim=")) _myName = a.Substring(7); // parti denemesinde botlar bu ismi davet eder
        var race = Faction.First;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--irk=") && int.TryParse(a.Substring(6), out int r)) race = (Faction)r; // 1 insan, 2 elf
        var c = await client.CreateCharacterAsync(_myName, cls, race);
        ui.SelectedCharacterId = c.Id;
        await ui.RefreshCharactersAsync();
        ui.Show(ui.CharacterSelect);
        await Wait(1.6);
        await Shot("karakter_sec");   // kartın yüzü çekilsin
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--giris") >= 0) { await GirisTest(ui, client); return; }   // GirisTest.cs

        ui.EnterWorld(c.Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        if (client.State != ClientState.InWorld) throw new Exception("dünyaya girilemedi");
        await Wait(2.0);
        for (int i = 0; i < 600 && WorldBuilder.YuklemeEkraniAcik; i++) await Wait(0.1); // yazılım çiziminde yükleme uzun sürer
        await Shot("oyun");
        // --hizli: buradan sonra 3B dünya çizilmez, yalnız arayüz (yazılımsal çizimde kat kat hızlı). Arayüz ve NPC turları
        // kendi HUD görüntülerinden sonra kapatır.
        var tumu = OS.GetCmdlineUserArgs();
        if (Array.IndexOf(tumu, "--hizli") >= 0 && Array.IndexOf(tumu, "--arayuz") < 0 && Array.IndexOf(tumu, "--npc-turu") < 0)
            GetViewport().Disable3D = true;
        if (Array.IndexOf(tumu, "--etkinlik") >= 0)
        {
            for (int i = 0; i < 50 && !ui.Hud.Ticker.Visible; i++) await Wait(0.1);
            if (ui.Hud.Ticker.Visible) await Shot("etkinlik_uyari");
        }
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a == "--gecit") { await Gate(ui, client); return; }
            else if (a == "--banka") { await BankTest(ui, client, user); return; }
            else if (a == "--dukkan") { await ShopTour(ui, client); return; }
            else if (a.StartsWith("--manzara")) { await Scenery(ui, client); return; }
            else if (a == "--ciftlik") { await HomesteadTour(ui, "ciftlik", 3); return; }
            else if (a == "--kumeler") { await HomesteadTour(ui, null, 2); return; }
            else if (a == "--isaretler") { await IsaretTour(ui); return; }
            else if (a.StartsWith("--canavar-yerinde=")) { await CanavarYerinde(ui, a["--canavar-yerinde=".Length..]); return; }
            else if (a == "--jungle") { await JungleTour(ui); return; }   // Jungle'ın aşamaları (etkinlik başlamadan)
            else if (a == "--pazar") { await BazaarTour(ui, client); return; }
            else if (a == "--pazar-al") { await MarketPartialBuyTest(ui, client); return; }
            else if (a == "--pazar-sat") { await MarketSellTest(ui, client); return; }
            else if (a == "--tezgah-vitrin") { await StallShowcaseTest(ui, client); return; }
            else if (a == "--yuvalar") { await ActionBarTest(ui, client); return; }
            else if (a == "--yuva-modu") { await BarModeTest(ui, client); return; }
            else if (a == "--yer-buyu") { await GroundSpellTest(ui, client); return; }
            else if (a == "--alan-efekt") { await AreaFxTest(ui, client); return; }
            else if (a == "--gorevler") { await QuestLogTest(ui, client); return; }
            else if (a == "--kahya") { await KahyaTest(ui, client); return; }   // KahyaTest.cs
            else if (a == "--kiralik") { await KiralikTest(ui, client); return; }   // KiralikTest.cs
            else if (a == "--zindan") { await ZindanTest(ui, client); return; }   // ZindanTest.cs
            else if (a == "--kule") { await KuleTest(ui, client); return; }   // KuleTest.cs
            else if (a == "--hazine") { await HazineTest(ui, client); return; }   // HazineTest.cs
            else if (a == "--kuslar") { await KusTest(ui, client); return; }   // KusTest.cs
            else if (a == "--inis") { await InisTest(ui, client); return; }   // InisTest.cs
            else if (a == "--kostum") { await KostumTest(ui, client); return; }   // KostumTest.cs
            else if (a == "--bolge-tuccarlari") { await BolgeTuccarlari(client); return; }   // HikayeTest.cs
            else if (a == "--harita-deneme") { await HaritaDeneme(ui, client); return; }   // HaritaDeneme.cs
            else if (a == "--oto-yuru") { await OtoYuruTest(ui, client); return; }   // OtoYuruTest.cs
            else if (a == "--ilk-adim") { await IlkAdimTest(ui, client); return; }   // IlkAdimTest.cs
            else if (a == "--klavye") { await KlavyeTuru(ui, client); return; }   // ArayuzTuru.cs
            else if (a == "--hikaye") { await HikayeTest(ui, client); return; }   // HikayeTest.cs
            else if (a == "--npc-turu") { await NpcTuru(ui, client); return; }   // ArayuzTuru.cs
            else if (a == "--duzen") { await DuzenTest(ui, client); return; }   // DuzenTest.cs
            else if (a == "--yol-oneri") { await YolOneriTest(ui, client); return; }   // YolOneriTest.cs
            else if (a == "--bastan-oyna") { await BastanOynaTest(ui, client, OS.GetCmdlineUserArgs()); return; }   // BastanOynaTest.cs
            else if (a == "--kalabalik-sehir") { await KalabalikSehirTest(ui); return; }   // KalabalikSehirTest.cs
            else if (a == "--cop-olcumu") { await CopOlcumTest(ui, client); return; }   // CopOlcumTest.cs
            else if (a == "--pencere-dokunus") { await PencereDokunusTest(ui, client); return; }   // PencereDokunusTest.cs
            else if (a == "--rastgele-dokunus") { await RastgeleDokunusTest(ui, client); return; }   // RastgeleDokunusTest.cs
            else if (a == "--arayuz") { await ArayuzTuru(ui, client); return; }   // ArayuzTuru.cs
            else if (a == "--peri") { await PeriTest(ui, client); return; }
            else if (a == "--harita-gorevleri") { await MapQuestTest(ui, client); return; }
            else if (a == "--ayarlar") { await GraphicsTest(ui); return; }
            else if (a == "--grafik-ayrinti") { await GrafikAyrintiTest(ui); return; }   // GrafikAyrintiTest.cs
            else if (a == "--akici-koruma") { await AkiciKorumaTest(ui); return; }   // AkiciKorumaTest.cs
            else if (a == "--grafik-oto") { await GrafikOtoTest(ui); return; }
            else if (a == "--parti") { await PartyTest(ui, client); return; }
            else if (a == "--sosyal") { await SocialTest(ui, client); return; }   // SosyalTest.cs
            else if (a == "--ozel-mesaj") { await OzelMesajTest(ui, client); return; }   // OzelMesajTest.cs
            else if (a == "--basarim") { await BasarimTest(ui, client); return; }   // BasarimTest.cs
            else if (a == "--parti-ara") { await PartiAraTest(ui, client); return; }   // PartiAraTest.cs
            else if (a == "--hesap") { await HesapTest(ui, client); return; }   // HesapTest.cs
            else if (a == "--sikayet") { await SikayetTest(ui, client); return; }   // SikayetTest.cs
            else if (a == "--esya-guven") { await EsyaGuvenTest(ui, client); return; }   // EsyaGuvenTest.cs
            else if (a == "--yayla") { await PlateauTour(); return; }
            else if (a == "--kul") { await AshTour(ui); return; }
            else if (a == "--kaya") { await RockTour(); return; }
            else if (a == "--ada") { await IslandTour(ui); return; }
            else if (a == "--agac-arkasi") { await AgacArkasi(ui); return; }
            else if (a.StartsWith("--bak=")) { await Bak(ui, a["--bak=".Length..]); return; }
            else if (a == "--kale-kamera") { await KaleKameraTest(ui); return; }   // VurusTest.cs
            else if (a == "--kale") { await CitadelTour(ui); return; }
            else if (a == "--meydan") { await PlazaTour(ui); return; }
            else if (a == "--kopru") { await BridgeTour(ui); return; }
            else if (a == "--pvp") { await PvpTour(ui, client); return; }
            else if (a == "--pvp-arayuz") { await PvpHudTest(ui, client); return; }
            else if (a.StartsWith("--duyuru=")) { await AnnounceTest(ui, client, a.Substring(9)); return; }
            else if (a == "--demirci") { await SmithTest(ui, client); return; }
            else if (a == "--esya-kutulari") { await ItemGradeTest(ui, client); return; }
            else if (a == "--birlestir") { await SmithMergeTest(ui, client); return; }
            else if (a == "--skill-ikon") { await SkillIconTest(ui, client); return; }
            else if (a == "--store") { await StoreMenuTest(ui); return; }
            else if (a == "--duello") { await DuelTest(ui, client); return; }
            else if (a == "--gorsel-olcum") { await VisualBenchmark(ui); return; }
            else if (a == "--harita-yuku") { await HaritaYukuTest(ui); return; }   // HaritaYukuTest.cs
            else if (a == "--giris-verisi-yaz") { await GirisVerisiYaz(); return; }   // GirisFotoTest.cs
            else if (a == "--foto") { await FotoTest(ui); return; }
            else if (a == "--pil-ekrani") { await PilEkraniTest(ui, client); return; }   // PilEkraniTest.cs
            else if (a == "--baglanti") { await BaglantiTest(ui, client); return; }   // BaglantiTest.cs
            else if (a == "--kopma-saldiri") { await KopmaSaldiriTest(client); return; }   // BaglantiTest.cs
            else if (a == "--kale-savasi") { await KaleTest(ui, client); return; }   // KaleTest.cs
            else if (a == "--klan") { await KlanTest(ui, client); return; }   // KlanTest.cs
            else if (a == "--akicilik") { await AkicilikTest(); return; }   // AkicilikTest.cs
            else if (a == "--kombo") { await KomboTest(); return; }   // KomboTest.cs
            else if (a == "--atilma") { await AtilmaTest(); return; }   // AtilmaTest.cs
            else if (a == "--savas") { await SavasTest(client); return; }   // VurusTest.cs
            else if (a == "--harita-gecis") { await HaritaGecisTest(client); return; }   // HaritaGecisTest.cs
            else if (a == "--yontu-yuruyus") { await YontuYuruyusTest(client); return; }   // YontuYuruyusTest.cs

        client.SendChat(ChatChannel.ChatLocal, "Merhaba, burası yakın sohbet!");
        await Wait(1.2); // sunucudaki sohbet bekleme süresi (chat_cooldown) 700 ms
        client.SendChat(ChatChannel.ChatGlobal, "Herkese selam (genel)");
        await Wait(1.0);
        await Shot("sohbet");

        // Joystick: dairesinin ortasına dokun (altında sohbet var), yukarı sürükle, 2 sn tut.
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.53f);
        var startPos = LocalPlayer.Instance.Position;
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++)
        {
            Drag(0, start + new Vector2(0, -win.Y * 0.03f * i), new Vector2(0, -win.Y * 0.03f));
            await Wait(0.05);
        }
        await Wait(2.0);
        await Shot("joystick");
        Touch(0, start + new Vector2(0, -win.Y * 0.15f), false);
        await Wait(0.3);
        float moved = LocalPlayer.Instance.Position.DistanceTo(startPos);
        GD.Print($"[OTO-TEST] joystick ile yürünen mesafe: {moved:0.0} m");
        if (moved < 3f) throw new Exception("joystick karakteri yürütmedi");

        // Kamera: sağ tarafta sürükle.
        var cstart = new Vector2(win.X * 0.7f, win.Y * 0.5f);
        float yaw0 = CameraRig.Instance.Yaw;
        Touch(1, cstart, true);
        for (int i = 1; i <= 10; i++)
        {
            Drag(1, cstart + new Vector2(win.X * 0.02f * i, 0), new Vector2(win.X * 0.02f, 0));
            await Wait(0.03);
        }
        Touch(1, cstart + new Vector2(win.X * 0.2f, 0), false);
        await Wait(0.8);
        GD.Print($"[OTO-TEST] kamera dönüşü: {Mathf.Abs(CameraRig.Instance.Yaw - yaw0):0} derece");
        await Shot("kamera");

        ui.Hud.Ozel.Ac("biri");
        await Wait(0.3);
        await Shot("ozel_mesaj");
        ui.Hud.Ozel.Kapat();
        ui.GetViewport().GuiReleaseFocus();

        await Combat(ui, client);
    }

    /// Dövüş ve ekonomi: canavara saldır, sandığı aç, çanta/karakter, tüccar ve pazar pencereleri.
    async Task Combat(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        if (client.Me == null) throw new Exception("karakter durumu (PlayerState) gelmedi");

        ui.Hud.Inventory.Open();
        await Wait(0.4);
        await Shot("canta");
        ui.Hud.Popup.Visible = false;
        ui.Hud.Inventory.Close();
        ui.Hud.Stats.Open();
        await Wait(0.4);
        await Shot("karakter");
        ui.Hud.Stats.Close();
        ui.Hud.ToggleMenu();
        await Wait(0.4);
        await Shot("menu");
        ui.Hud.ToggleMenu();
        ui.Hud.ToggleWorldMap();
        await Wait(0.4);
        await Shot("harita");
        ui.Hud.ToggleWorldMap();

        // Tüccar ve Hazinedar şehir merkezinde: yürü ve konuş.
        if (await GoTo(pc, "tuccar"))
        {
            await Wait(0.6);
            await Shot("tuccar");
            client.ShopBuy("kucuk_can_iksiri", 5);
            await Wait(0.5);
            ui.Hud.Shop.Close();
        }
        if (await GoTo(pc, "hazinedar"))
        {
            await Wait(1.0);
            await Shot("hazinedar");
            ui.Hud.Treasury.Close();
        }
        // Pazar menüden her yerden açılır.
        ui.Hud.OpenMarket();
        await Wait(1.0);
        await Shot("pazar");
        ui.Hud.Market.Close();
        if (await GoTo(pc, "kahya"))
        {
            for (int i = 0; i < 30 && client.Rewards == null; i++) await Wait(0.1);
            await Wait(0.6);
            await Shot("kahya");
            long g0 = client.Me.Gold;
            client.ClaimLoginReward();
            for (int i = 0; i < 30 && !(client.Rewards?.LoginClaimed ?? false); i++) await Wait(0.1);
            await Wait(0.4);
            await Shot("kahya_alindi");
            GD.Print($"[OTO-TEST] giriş ödülü: {g0} → {client.Me.Gold} Gold, alındı={client.Rewards?.LoginClaimed}");
            if (!(client.Rewards?.LoginClaimed ?? false)) throw new Exception("giriş ödülü alınamadı");
            ui.Hud.Kahya.Close();
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--etkinlik") >= 0) await TimedEvent(ui);

        // En yakın canavara saldır, ölene kadar bekle.
        long exp0 = client.Me.Exp;
        int kills = 0;
        for (int round = 0; round < 6 && kills < 2; round++)
        {
            var m = Nearest(EntityKind.Monster, null);
            // Görünürde canavar yoksa kapılardan birinden kalenin dışına yürü (şehir 128 m'lik surla çevrili).
            var dirs = new Vector3[] { new(1, 0, 0), new(0, 0, 1), new(-1, 0, 0), new(0, 0, -1) };
            for (int dir = 0; m == null && dir < 4; dir++)
            {
                await WalkTo(City(), 3);
                for (int step = 1; m == null && step <= 6; step++)
                {
                    var before = LocalPlayer.Instance.GlobalPosition;
                    await WalkTo(City() + dirs[dir] * (step * 30), 4);
                    m = Nearest(EntityKind.Monster, null);
                    if (LocalPlayer.Instance.GlobalPosition.DistanceTo(before) < 2) break; // takıldı: başka kapı
                }
            }
            if (m == null) break;
            // Uzaktaysa önce o yöne yürü (canavar görüş alanının kenarındaysa kaybolabilir).
            if (m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) > 25)
            {
                var mark = new Node3D { Name = "Hedefe" };
                AddChild(mark);
                mark.GlobalPosition = m.GlobalPosition;
                LocalPlayer.Instance.AutoTarget = mark;
                LocalPlayer.Instance.AutoStop = 12;
                for (int i = 0; i < 150 && mark.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) > 14; i++) await Wait(0.1);
                LocalPlayer.Instance.AutoTarget = null;
                mark.QueueFree();
                m = Nearest(EntityKind.Monster, null);
                if (m == null) continue;
            }
            long expM = client.Me.Exp;
            GD.Print($"[OTO-TEST] hedef: {m.DisplayName} ({m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition):0} m)");
            pc.Select(m);
            if (!pc.Attacking) pc.AttackButton(); // dokunmak yalnız seçer
            bool shot = false;
            for (int i = 0; i < 400; i++)
            {
                await Wait(0.1);
                if (!shot && pc.Target != null && m.Hp < m.MaxHp)
                {
                    pc.UseSkill(GameDB.SkillsOf(client.World.Character.Class)[0]);
                    await Wait(0.5);
                    await Shot("dovus");
                    shot = true;
                }
                if (client.Me.Hp < client.Me.MaxHp / 3) pc.DrinkPotion(true);
                if (!IsInstanceValid(m) || m.Dead || client.Me.Dead || client.Me.Exp > expM) break;
            }
            if (client.Me.Dead)
            {
                await Shot("oldun");
                client.Revive();
                await Wait(1.5);
                continue;
            }
            if ((IsInstanceValid(m) && m.Dead) || client.Me.Exp > expM) kills++; // ölen canavarın düğümü kaldırılmış olabilir
        }
        GD.Print($"[OTO-TEST] öldürülen: {kills}, kazanılan XP: {client.Me.Exp - exp0}, Gold: {client.Me.Gold}");

        // Düşen sandığı aç.
        await Wait(1.0);
        var chest = Nearest(EntityKind.Chest, e => e.OwnerId == client.MyEntityId);
        if (chest != null)
        {
            pc.Select(chest);
            for (int i = 0; i < 100 && !ui.Hud.Chest.Visible; i++) await Wait(0.1);
            await Wait(0.3);
            await Shot("sandik");
            client.TakeChest(ui.Hud.Chest.ChestId, -1, true);
            await Wait(0.8);
        }
        else GD.Print("[OTO-TEST] sandık bulunamadı");
        ui.Hud.Inventory.Open();
        await Wait(0.4);
        await Shot("canta_sonra");
        ui.Hud.Inventory.Close();
        if (kills == 0) throw new Exception("hiç canavar öldürülemedi");
    }

    /// Saatli etkinlik: sunucu ELVORAS_ETKINLIK_TEST ile başlatılır; davet gelince kabul et, etkinlik haritasına geç.
    async Task TimedEvent(GameUI ui)
    {
        // Sunucu: ELVORAS_ETKINLIK_TEST=kod ELVORAS_ETKINLIK_TEST_SN=90 (uyarı hemen, davet 90 sn sonra gelir).
        GD.Print("[OTO-TEST] etkinlik bekleniyor");
        NetworkManager.Instance.Client.OnEventInvite += inv => GD.Print("[OTO-TEST] davet geldi: " + inv.Name);
        for (int i = 0; i < 1200 && ui.Hud.EventJoin.Count == 0; i++) await Wait(0.1);
        if (ui.Hud.EventJoin.Count == 0) throw new Exception("etkinlik daveti gelmedi");
        await Wait(0.5);
        await Shot("etkinlik_davet");
        var x0 = LocalPlayer.Instance.Position.X;
        foreach (var id in new[] { "canavar_dalgalari", "hazine_avi", "jungle" }) ui.Hud.EventJoin.Join(id);
        for (int i = 0; i < 100 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("etkinlik haritasına geçilemedi");
        // Kabul süresi (denemede 15 sn) bitince etkinlik başlar.
        await Wait(17);
        await Shot("etkinlik_basladi");
        var chest = Nearest(EntityKind.Npc, x => x.TypeId == "hazine");
        if (chest != null)
        {
            PlayerCombat.Instance.Select(chest);
            await Wait(6);
            await Shot("hazine_toplandi");
        }
        GD.Print($"[OTO-TEST] etkinlik: {LocalPlayer.Instance.Position}, şerit={ui.Hud.EventBanner.Visible}");
    }

    /// Geçit: taşa dokun, öbür haritaya geç, sonra joystick'le yürü (geçitten sonra takılma hatası için).
    async Task Gate(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        var g = Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId);
        if (g == null) throw new Exception("geçit görünmüyor");
        GD.Print($"[OTO-TEST] geçit: {g.DisplayName} ({g.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition):0} m)");
        float x0 = LocalPlayer.Instance.Position.X;
        pc.Select(g);
        for (int i = 0; i < 200 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("geçitten geçilemedi");
        GD.Print($"[OTO-TEST] geçildi: {LocalPlayer.Instance.Position}");
        var arrived = LocalPlayer.Instance.Position;
        for (int i = 0; i < 10; i++) { await Wait(0.3); GD.Print($"[OTO-TEST] boşta {i}: {LocalPlayer.Instance.Position} auto={(LocalPlayer.Instance.AutoTarget != null)}"); }
        await Shot("gecit_sonrasi");
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.53f);
        var startPos = LocalPlayer.Instance.Position;
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++)
        {
            Drag(0, start + new Vector2(0, -win.Y * 0.03f * i), new Vector2(0, -win.Y * 0.03f));
            await Wait(0.05);
        }
        await Wait(2.0);
        Touch(0, start + new Vector2(0, -win.Y * 0.15f), false);
        await Wait(1.0);
        float moved = LocalPlayer.Instance.Position.DistanceTo(startPos);
        GD.Print($"[OTO-TEST] geçitten sonra joystick ile yürünen: {moved:0.0} m, konum {LocalPlayer.Instance.Position}");
        await Shot("gecit_yuru");
        if (moved < 3f) throw new Exception("geçitten sonra yürünemedi");

        // Dönüş tuşu (sağ üstteki ilk buton): şehre değil, bu bölgenin girişine götürmeli.
        ui.Hud.PressReturnToCity();
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
        for (int i = 0; i < 30 && Flat(LocalPlayer.Instance.Position, arrived) > 6; i++) await Wait(0.1);
        GD.Print($"[OTO-TEST] dönüş sonrası konum: {LocalPlayer.Instance.Position} (giriş {arrived})");
        await Wait(1.0);
        await Shot("donus");
        if (Flat(LocalPlayer.Instance.Position, arrived) > 6) throw new Exception("bölgenin girişine dönülmedi");
    }

    /// Parmakla basılı tutup sürükleme (eşya karesinden başka bir kareye).
    async Task HoldDrag(Control from, Control to)
    {
        Vector2 Center(Control c) => c.GetScreenTransform() * (c.Size / 2)
            * ((Vector2)DisplayServer.WindowGetSize() / GetViewport().GetVisibleRect().Size); // pencere pikseli (Tap gibi)
        var a = Center(from);
        var b = Center(to);
        GD.Print($"[OTO-TEST] sürükle {(from as ItemSlot)?.Group}:{(from as ItemSlot)?.Index} {a} -> {(to as ItemSlot)?.Group}:{(to as ItemSlot)?.Index} {b}");
        Touch(0, a, true);
        await Wait(0.5); // basılı tut
        for (int i = 1; i <= 10; i++)
        {
            Drag(0, a + (b - a) * i / 10f, (b - a) / 10f);
            await Wait(0.03);
        }
        await Wait(0.15);
        Touch(0, b, false);
        await Wait(0.8); // sunucunun yanıtı
    }

    static int SlotWith(Google.Protobuf.Collections.RepeatedField<ItemStack> items, int slot)
    {
        foreach (var st in items) if (st.Slot == slot) return st.Count;
        return 0;
    }

    /// Banka: Bankacı'ya yürü, bankayı aç, çantadan bankaya ve çanta içinde sürükle bırak; sonra aynı hesabın
    /// ikinci karakteriyle girip aynı eşyayı bankada gör.
    async Task BankTest(GameUI ui, GameClient client, string user)
    {
        for (int i = 0; i < 50 && client.Inventory == null; i++) await Wait(0.1);
        var npc = Nearest(EntityKind.Npc, x => x.TypeId == "bankaci");
        if (npc == null) throw new Exception("Bankacı görünmüyor");
        await WalkTo(npc.GlobalPosition, 3f);
        await Wait(1.0);
        await Shot("bankaci");
        ui.Hud.OpenBank();
        for (int i = 0; i < 30 && client.Bank == null; i++) await Wait(0.1);
        if (client.Bank == null) throw new Exception("banka açılmadı");
        await Wait(0.5);
        await Shot("banka_acik");

        var bank = ui.Hud.Bank;
        ItemSlot Slot(string g, int idx)
        {
            foreach (var n in ItemSlot.DropTargets)
                if (n.Group == g && n.Index == idx && n.IsVisibleInTree()) return n;
            return null;
        }
        // Yeni karakterin çantasında tek yığın olabilir: GM (--isim=Yavuz) ikinci eşyayı kendi verir.
        if (client.Inventory.Items.Count < 2)
        {
            client.SendChat(ChatChannel.ChatLocal, "/ver kucuk_mana_iksiri 10");
            await Wait(0.8);
            client.SendChat(ChatChannel.ChatLocal, "/ver egitim_kilici");
            for (int i = 0; i < 30 && client.Inventory.Items.Count < 2; i++) await Wait(0.1);
        }
        var inv = client.Inventory;
        if (inv.Items.Count < 2) throw new Exception("çantada en az iki eşya olmalı");
        int s0 = inv.Items[0].Slot, s1 = inv.Items[1].Slot;
        string id0 = inv.Items[0].ItemId;
        GD.Print($"[OTO-TEST] çanta: {inv.Items.Count} eşya, ilk {id0} yuva {s0}");

        // Çantadan bankanın 3. yuvasına.
        await HoldDrag(Slot("canta", s0), Slot("banka", 2));
        if (client.Bank.Items.Count != 1 || client.Bank.Items[0].ItemId != id0 || client.Bank.Items[0].Slot != 2)
            throw new Exception("eşya bankaya konmadı: " + client.Bank);
        // Çantanın içinde: ikinci eşyayı en alt yuvaya.
        int last = client.Inventory.Size - 1;
        await HoldDrag(Slot("canta", s1), Slot("canta", last));
        if (SlotWith(client.Inventory.Items, last) == 0) throw new Exception("çantada yer değiştirilmedi");
        // Bankanın içinde.
        await HoldDrag(Slot("banka", 2), Slot("banka", 9));
        if (client.Bank.Items[0].Slot != 9) throw new Exception("bankada yer değiştirilmedi");
        await Shot("banka_surukle");

        // Sayfalar arası: eşyayı 3. sayfa düğmesinin üstünde beklet, sayfa açılınca 5. kareye bırak (yuva 74).
        {
            var from = Slot("banka", 9);
            Vector2 Center(Control c) => c.GetScreenTransform() * (c.Size / 2)
                * ((Vector2)DisplayServer.WindowGetSize() / GetViewport().GetVisibleRect().Size);
            var a = Center(from);
            var pb = Center(bank.PageButtons[2]);
            Touch(0, a, true);
            await Wait(0.5);
            for (int i = 1; i <= 10; i++) { Drag(0, a + (pb - a) * i / 10f, (pb - a) / 10f); await Wait(0.03); }
            for (int i = 0; i < 30 && bank.Page != 2; i++) { Drag(0, pb, Vector2.Zero); await Wait(0.05); }
            if (bank.Page != 2) throw new Exception("sürüklerken sayfa düğmesi sayfayı açmadı");
            await Shot("banka_sayfa_cevir");
            var b = Center(Slot("banka", 2 * BankWindow.PerPage + 4));
            for (int i = 1; i <= 10; i++) { Drag(0, pb + (b - pb) * i / 10f, (b - pb) / 10f); await Wait(0.03); }
            await Wait(0.15);
            Touch(0, b, false);
            await Wait(0.8);
            if (client.Bank.Items[0].Slot != 2 * BankWindow.PerPage + 4) throw new Exception("başka sayfaya taşınmadı: " + client.Bank);
            await Shot("banka_sayfa3");
            client.BankMove(2 * BankWindow.PerPage + 4, 9); // geri; kalan adımlar ilk sayfada
            bank.ShowPage(0);
            await Wait(0.8);
            if (client.Bank.Items[0].Slot != 9) throw new Exception("geri taşınmadı");
        }

        // Çanta penceresinde sürükle bırak.
        ui.Hud.Bank.Close();
        ui.Hud.Inventory.Open();
        await Wait(0.4);
        await HoldDrag(Slot("canta", last), Slot("canta", 0));
        if (SlotWith(client.Inventory.Items, 0) == 0) throw new Exception("çanta penceresinde taşınmadı");
        await Shot("canta_surukle");
        ui.Hud.Inventory.Close();

        // Aynı hesabın ikinci karakteri aynı bankayı görür.
        ui.BackToCharacterSelect();
        for (int i = 0; i < 50 && client.State == ClientState.InWorld; i++) await Wait(0.1);
        await Wait(1.5);
        var c2 = await client.CreateCharacterAsync("Ikinci" + (DateTime.UtcNow.Ticks % 10000), CharacterClass.ClassWarrior, Faction.First);
        ui.EnterWorld(c2.Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        for (int i = 0; i < 50 && client.Inventory == null; i++) await Wait(0.1);
        await Wait(1.5);
        npc = Nearest(EntityKind.Npc, x => x.TypeId == "bankaci");
        await WalkTo(npc.GlobalPosition, 3f);
        ui.Hud.OpenBank();
        for (int i = 0; i < 30 && client.Bank == null; i++) await Wait(0.1);
        await Wait(0.6);
        await Shot("banka_ikinci_karakter");
        if (client.Bank == null || client.Bank.Items.Count != 1 || client.Bank.Items[0].ItemId != id0)
            throw new Exception("ikinci karakter ortak bankayı görmedi");
        await HoldDrag(Slot("banka", 9), Slot("canta", client.Inventory.Size - 1));
        if (client.Bank.Items.Count != 0) throw new Exception("ikinci karakter bankadan alamadı");
        await Shot("banka_ikinci_aldi");
    }

    /// Kısmi alım: başkasının çok adetli ilanından 3 tane; ilanda kalan adet listede görünür.
    async Task MarketPartialBuyTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        ui.Hud.OpenMarket();
        await Wait(1.5);
        await Shot("pazar_al_liste");
        if (!ui.Hud.Market.DevBuyFirst()) throw new Exception("başkasının ilanı yok");
        await Wait(0.6);
        ui.Hud.Popup.DevSetCount(3);
        await Wait(0.4);
        await Shot("pazar_al_adet");
        long g0 = client.Me?.Gold ?? 0;
        ui.Hud.Popup.DevPressBuy();
        await Wait(1.5);
        GD.Print($"[OTO-TEST] Gold {g0} → {client.Me?.Gold}");
        await Shot("pazar_al_sonra");
        ui.Hud.Market.Close();
    }

    /// Pazar satış formu (GM ile): adet + tane fiyatı, toplamı oyun hesaplar; ilan Ara'da tanesiyle görünür.
    async Task MarketSellTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        client.SendChat(ChatChannel.ChatLocal, "/temizle");
        await Wait(0.8);
        client.SendChat(ChatChannel.ChatLocal, "/ver dev can iksiri x92");
        await Wait(1.0);
        int slot = -1;
        foreach (var it in client.Inventory.Items) if (it.Count > 1) { slot = it.Slot; break; }
        if (slot < 0) throw new Exception("yığılan eşya yok");
        ui.Hud.Market.StartSell(slot);
        await Wait(1.0);
        await Shot("pazar_sat_bos");
        ui.Hud.Market.DevFillSell(10, 12);
        await Wait(0.6);
        await Shot("pazar_sat_dolu");
        ui.Hud.Market.DevListNow();
        await Wait(1.5);
        ui.Hud.Market.Close();
        ui.Hud.OpenMarket();
        await Wait(1.5);
        await Shot("pazar_ara_tanesi");
        // GM (--isim=Yavuz, 60. seviye Savaşçı): iki silah daha koy; tür düğmesi ve "Bana uygun" doğru süzüyor mu?
        foreach (var kod in new[] { "kristal_asa", "alp_kilici" })
        {
            client.SendChat(ChatChannel.ChatLocal, "/ver " + kod);
            int yer = -1;
            for (int i = 0; i < 40 && yer < 0; i++)
            {
                await Wait(0.1);
                foreach (var it in client.Inventory.Items) if (it.ItemId == kod) yer = it.Slot;
            }
            if (yer < 0) throw new Exception($"/ver {kod} gelmedi");
            ui.Hud.Market.StartSell(yer);
            await Wait(0.3);
            ui.Hud.Market.DevFillSell(1, 5000);
            ui.Hud.Market.DevListNow();
            await Wait(1.0);
        }
        ui.Hud.Market.Close();
        ui.Hud.OpenMarket();
        await Wait(1.0);
        async Task Beklenen(string ne, Action bas, Func<string, bool> dogru)
        {
            bas();
            await Wait(1.0);
            string var = ui.Hud.Market.DevIlanlar();
            GD.Print($"[OTO-TEST] pazar süzgeci {ne}: {var}");
            if (!dogru(var)) throw new Exception($"pazar süzgeci {ne} yanlış: {var}");
        }
        await Beklenen("silah", () => ui.Hud.Market.DevTur("silah"), v => v.Contains("kristal_asa") && v.Contains("alp_kilici") && !v.Contains("iksir"));
        await Shot("pazar_silah");
        await Beklenen("silah, bana uygun", ui.Hud.Market.DevUygun, v => !v.Contains("kristal_asa") && !v.Contains("iksir"));
        await Beklenen("hızlı iki basış", () => { ui.Hud.Market.DevTur("silah"); ui.Hud.Market.DevTur("iksir"); }, v => v.Contains("iksir") && !v.Contains("kilic"));
        ui.Hud.Market.Close();
    }

    /// Tezgâh vitrini ve adetli alım (GM ile): /ver tılsım x30, 4 mal pazara konur, kendi tezgâhına
    /// uzaktan ve yakından bakılır (vitrin yaklaşınca belirir), sonra tüccarın adet kutusu.
    async Task StallShowcaseTest(GameUI ui, GameClient client)
    {
        var cam = CameraRig.Instance;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        client.SendChat(ChatChannel.ChatLocal, "/temizle");
        await Wait(0.8);
        client.SendChat(ChatChannel.ChatLocal, "/ver koruma tilsimi x30");
        await Wait(0.8);
        int tilsim = 0;
        foreach (var it in client.Inventory.Items) if (it.ItemId == "koruma_tilsimi") tilsim += it.Count;
        GD.Print($"[OTO-TEST] /ver koruma tilsimi x30 → çantada {tilsim} tılsım");
        client.SendChat(ChatChannel.ChatLocal, "/ver parsomen x20");
        await Wait(0.8);
        client.SendChat(ChatChannel.ChatLocal, "/ver ejder");
        await Wait(1.0);
        int listed = 0;
        var used = new System.Collections.Generic.HashSet<string>();
        var stock = new System.Collections.Generic.List<ItemStack>(client.Inventory.Items);
        // İkonu olanlar önce (vitrinde görünsün), ilk mal tılsım kalsın.
        stock.Sort((a, b) => (a.ItemId == "koruma_tilsimi" ? 0 : GameDB.ItemIcon(a.ItemId) != null ? 1 : 2)
            .CompareTo(b.ItemId == "koruma_tilsimi" ? 0 : GameDB.ItemIcon(b.ItemId) != null ? 1 : 2));
        foreach (var it in stock)
        {
            if (listed == 4 || !used.Add(it.ItemId)) continue;
            var r = await client.MarketListAsync(it.Slot, Math.Min(it.Count, 10), 1000 + listed * 2500);
            GD.Print($"[OTO-TEST] ilan {it.ItemId} x{Math.Min(it.Count, 10)}: {r.Result} {r.Message}");
            if (r.Result == ResultCode.Ok) listed++;
            await Wait(0.3);
        }
        var tr = await client.StallTitleAsync("Parşömen burada");
        GD.Print("[OTO-TEST] tabela: " + tr.Message);
        await Wait(2.5);
        await Shot("pazar_duyurusu");
        RemoteEntity mine = null;
        for (int i = 0; i < 30 && mine == null; i++) { mine = Nearest(EntityKind.Stall, x => x.DisplayName == _myName); await Wait(0.2); }
        if (mine == null) throw new Exception("kendi tezgâhı bulunamadı");
        var front = mine.GlobalTransform.Basis.Z;
        // Uzaktan: vitrin görünmemeli.
        await WalkTo(mine.GlobalPosition + front * 24f, 1f);
        GD.Print($"[OTO-TEST] tezgâh {mine.GlobalPosition}, önü {front}");
        // Kamera oyuncunun arkasında, tezgâha bakar.
        cam.Yaw = Mathf.RadToDeg(Mathf.Atan2(front.X, front.Z));
        cam.Distance = 12f; cam.Pitch = 18f;
        await Wait(2.0);
        await Shot("tezgah_uzak");
        // 12 m: vitrin hâlâ görünmemeli.
        await WalkTo(mine.GlobalPosition + front * 12f, 0.8f);
        await Wait(1.5);
        await Shot("tezgah_12m");
        // Önüne gel: vitrin belirir.
        await WalkTo(mine.GlobalPosition + front * 4f, 0.8f);
        cam.Yaw = Mathf.RadToDeg(Mathf.Atan2(front.X, front.Z));
        await Wait(2.0);
        await Shot("tezgah_yakin");
        cam.Distance = 9f; cam.Pitch = 14f;
        await Wait(1.0);
        await Shot("tezgah_vitrin_yakin");
        // Yeni masa modeli: kamera tezgâhın kendisine, çapraz önden.
        {
            var me = LocalPlayer.Instance;
            var keep = cam.Target;
            var focus = new Node3D();
            mine.AddChild(focus);
            focus.Position = new Vector3(0, 0, 0.5f);
            cam.Target = focus;
            float y0 = cam.Yaw;
            cam.Yaw = Mathf.RadToDeg(Mathf.Atan2(front.X, front.Z)) + 30f;
            cam.Distance = 5.5f; cam.Pitch = 22f;
            ui.Hud.Visible = false;
            await Wait(1.5);
            await Shot("tezgah_model");
            ui.Hud.Visible = true;
            cam.Target = keep; cam.Yaw = y0; cam.Distance = 9f; cam.Pitch = 14f;
            focus.QueueFree();
            await Wait(0.5);
        }
        // Vitrindeki ikona dokun: pazar açılmadan eşyanın kartı çıkmalı. İkonu ekranda tarayarak bul (2. ikon).
        {
            var c3 = GetViewport().GetCamera3D();
            var vs = GetViewport().GetVisibleRect().Size;
            StallShowcase sc = StallShowcase.Shown.Count > 0 ? StallShowcase.Shown[0] : null;
            Vector2? hit = null;
            int seen = 0;
            for (float y = 0; y < vs.Y * 0.6f && sc != null; y += 4)
                for (float x = 0; x < vs.X; x += 4)
                    if (sc.HitWare(c3, new Vector2(x, y)) is StallWare w && w.ItemId != "koruma_tilsimi" && seen++ > 20) { hit = new Vector2(x, y); goto found; }
            found:
            GD.Print($"[OTO-TEST] vitrin sayısı {StallShowcase.Shown.Count}, dokunulacak nokta {hit}");
            if (hit is Vector2 hp)
            {
                PlayerCombat.Instance.TapAt(hp);
                await Wait(0.6);
                GD.Print($"[OTO-TEST] kart açık: {ui.Hud.Popup.Visible}, pazar açık: {ui.Hud.Market.Visible}");
                await Shot("vitrin_dokun_kart");
                ui.Hud.Popup.Visible = false;
            }
        }
        // Tüccarın adet kutusu (yığılan eşyada).
        ui.Hud.Popup.ShowCount("kucuk_can_iksiri", 25, client.Me?.Gold ?? 0, "Gold", 1000, n => client.ShopBuy("kucuk_can_iksiri", n));
        await Wait(0.6);
        await Shot("adet_kutusu");
        ui.Hud.Popup.ShowCount("koruma_tilsimi", 60, 1500, "puan", 100, _ => { });
        await Wait(0.6);
        await Shot("adet_kutusu_pvp");
        ui.Hud.Popup.Visible = false;
    }

    /// Pazar meydanı turu.
    async Task BazaarTour(GameUI ui, GameClient client)
    {
        var cam = CameraRig.Instance;
        var pc = PlayerCombat.Instance;
        var city = client.Data.City;
        float bx = city.BazaarCenter.X, bz = city.BazaarCenter.Z;
        // Meydanın girişine (kuzey kenarı, kemerin altı) yürü.
        await WalkTo(new Vector3(bx, 0, bz + city.BazaarDepth / 2 + 4), 1.5f);
        await Wait(1.5);
        await Shot("meydan_giris");
        float d0 = cam.Distance, p0 = cam.Pitch, y0 = cam.Yaw;
        ui.Hud.Visible = false;
        cam.Distance = 30f; cam.Pitch = 30f;
        await Wait(1.5);
        await Shot("meydan_genis");
        cam.Distance = 60f; cam.Pitch = 48f;
        await Wait(1.5);
        await Shot("meydan_kus");
        cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;
        ui.Hud.Visible = true;
        // Koridorda yürü, tezgâhlar iki yanda.
        await WalkTo(new Vector3(bx - 14, 0, bz - 4), 1.5f);
        cam.Distance = 14f; cam.Pitch = 22f;
        await Wait(1.5);
        await Shot("koridor");
        // En yakın tezgâha dokun.
        var st = Nearest(EntityKind.Stall, _ => true);
        if (st != null)
        {
            pc.Select(st);
            for (int i = 0; i < 100 && !ui.Hud.Market.Visible; i++) await Wait(0.1);
            await Wait(1.2);
            await Shot("tezgah_mallari");
            ui.Hud.Market.Close();
        }
        // Pazar sohbeti
        client.SendChat(ChatChannel.ChatTrade, "SAT: +5 Valor Blade, teklif bekliyorum!");
        await Wait(1.2);
        client.SendChat(ChatChannel.ChatTrade, "AL: 50 orta can iksiri, tezgâhıma uğrayın");
        await Wait(1.0);
        // Kendi tezgâhı: başlangıç iksirini pazara koy, tabela as.
        int slot = -1;
        foreach (var it in client.Inventory.Items)
            if (GameDB.Item(it.ItemId)?.Type == "iksir") { slot = it.Slot; break; }
        if (slot >= 0)
        {
            var r = await client.MarketListAsync(slot, 1, 25);
            GD.Print("[OTO-TEST] ilan: " + r.Result + " " + r.Message);
            var t = await client.StallTitleAsync("Ucuz iksir, buyrun!");
            GD.Print("[OTO-TEST] tabela: " + t.Result + " " + t.Message);
        }
        await Wait(2.0);
        await Shot("pazar_sohbeti");
        ui.Hud.OpenMarket();
        await Wait(0.5);
        ui.Hud.Market.ShowMine();
        await Wait(1.2);
        await Shot("ilanlarim_tabela");
        ui.Hud.Market.Close();
        // Kendi tezgâhımızı bul ve bak.
        var mine = Nearest(EntityKind.Stall, x => x.DisplayName == _myName);
        if (mine != null)
        {
            await WalkTo(mine.GlobalPosition + mine.GlobalTransform.Basis.Z * 5f, 1f);
            cam.Distance = 10f; cam.Pitch = 18f;
            await Wait(2.0);
            await Shot("kendi_tezgahim");
        }
        // Tellal'ın yanından geç, sonra Hazinedar.
        await Wait(1.0);
        if (await GoTo(pc, "hazinedar"))
        {
            await Wait(1.0);
            await Shot("hazinedar");
            ui.Hud.Treasury.Close();
        }
        ui.Hud.ToggleWorldMap();
        await Wait(1.2);
        await Shot("buyuk_harita");
    }

    /// Dükkân turu: şehirdeki Tüccar (sekmeler, eşya bilgi kartı), sonra geçitle Orman'a geçip girişteki Gezgin Tüccar.
    async Task ShopTour(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        var hud = ui.Hud;
        if (!await GoTo(pc, "tuccar")) throw new Exception("tüccara varılamadı");
        await Wait(0.8);
        await Shot("tuccar_iksir");
        hud.Shop.DevTap(0);
        await Wait(0.4);
        await Shot("tuccar_iksir_bilgi");
        hud.Popup.Visible = false;
        hud.Shop.DevSelect(false, "silah");
        await Wait(0.4);
        await Shot("tuccar_silah");
        hud.Shop.DevTap(1);
        await Wait(0.4);
        await Shot("tuccar_silah_bilgi");
        hud.Popup.Visible = false;
        hud.Shop.DevSelect(false, "zirh");
        await Wait(0.4);
        hud.Shop.DevTap(2);
        await Wait(0.4);
        await Shot("tuccar_zirh_bilgi");
        hud.Popup.Visible = false;
        hud.Shop.DevSelect(true, null);
        await Wait(0.4);
        hud.Shop.DevTap(0);
        await Wait(0.4);
        await Shot("tuccar_sat_bilgi");
        hud.Popup.Visible = false;
        hud.Shop.DevSelect(false, "iksir");
        hud.Shop.Close();

        // Geçitle Orman'a.
        var g = Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId && x.DisplayName.Contains("Orman"));
        g ??= Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId);
        if (g == null) throw new Exception("geçit görünmüyor");
        float x0 = LocalPlayer.Instance.Position.X;
        pc.Select(g);
        for (int i = 0; i < 300 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("geçitten geçilemedi");
        await Wait(2.5);
        await Shot("bolge_giris");
        var t = Nearest(EntityKind.Npc, x => x.TypeId == "tuccar");
        if (t == null) throw new Exception("bölgede tüccar görünmüyor");
        GD.Print($"[OTO-TEST] bölge tüccarı: {t.DisplayName} {FlatDist(t.GlobalPosition, LocalPlayer.Instance.GlobalPosition):0} m");
        if (!await GoTo(pc, "tuccar")) throw new Exception("bölge tüccarına varılamadı");
        await Wait(0.8);
        await Shot("bolge_tuccar");
        hud.Shop.DevTap(3);
        await Wait(0.4);
        await Shot("bolge_tuccar_bilgi");
        long g0 = client.Me.Gold;
        client.ShopBuy("kucuk_mana_iksiri", 2);
        await Wait(0.8);
        GD.Print($"[OTO-TEST] bölge tüccarından alış: gold {g0} -> {client.Me.Gold}");
        if (client.Me.Gold != g0 - 30) throw new Exception("bölge tüccarından iksir alınamadı");
        hud.Popup.Visible = false;
        hud.Shop.Close();
        hud.ToggleWorldMap();
        await Wait(0.5);
        await Shot("bolge_harita");
        hud.ToggleWorldMap();
        GD.Print("[OTO-TEST] dükkân turu tamam");
    }

    /// Parti: sunucuda botlar (bot -n 3 -irk 1 -parti <isim>) davet eder. Davet ekranı, kabul, HUD'daki parti listesi,
    /// parti penceresi, parti sohbeti; sonra birlikte canavar kesilir ve ganimetin çantalara sırayla düştüğü görülür.
    async Task PartyTest(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        // Bir bota dokun: hedef kutusunda üç nokta çıkar, "Partiye davet" oradaki menüde.
        RemoteEntity bot = null;
        for (int i = 0; i < 150 && bot == null; i++)
        {
            await Wait(0.2);
            bot = Nearest(EntityKind.Player, e => e.Faction == client.World.Character.Faction);
        }
        if (bot != null && !hud.PartyInvite.Visible)
        {
            pc.Select(bot);
            await Wait(0.5);
            await Shot("parti_oyuncu_hedef");
            pc.ClearTarget();
        }
        for (int i = 0; i < 300 && !hud.PartyInvite.Visible; i++) await Wait(0.1);
        if (!hud.PartyInvite.Visible) throw new Exception("parti daveti gelmedi");
        await Wait(0.3);
        await Shot("parti_davet");
        hud.PartyInvite.Reply(true);
        for (int i = 0; i < 100 && !(client.InParty && client.Party.Members.Count >= 2); i++) await Wait(0.1);
        if (!client.InParty) throw new Exception("partiye girilemedi");
        await Wait(3.0); // diğer botlar da katılsın, peşimizden gelsin
        GD.Print($"[OTO-TEST] parti: {client.Party.Members.Count} kişi");
        client.SendChat(ChatChannel.ChatParty, "Selam parti, hadi canavar kesmeye!");
        await Wait(1.0);
        await Shot("parti_hud");
        hud.Party.Open();
        await Wait(0.5);
        await Shot("parti_pencere");
        hud.Party.Close();
        hud.ToggleMenu();
        await Wait(0.4);
        await Shot("parti_menu");
        hud.ToggleMenu();

        client.OnChat += m =>
        {
            if (m.Channel == ChatChannel.ChatSystem && (m.Text.Contains("parti") || m.Text.Contains(" aldı: ") || m.Text.Contains("Gold")))
                GD.Print("[OTO-TEST] sohbet: " + m.Text);
        };
        // Birlikte canavar kes: kapıdan çık, en yakın canavara saldır.
        int items0 = client.Inventory?.Items.Count ?? 0;
        long gold0 = client.Me.Gold;
        int kills = 0;
        var dirs = new Vector3[] { new(1, 0, 0), new(0, 0, 1), new(-1, 0, 0), new(0, 0, -1) };
        for (int round = 0; round < 10 && kills < 3; round++)
        {
            var m = Nearest(EntityKind.Monster, e => !e.Dead);
            for (int dir = 0; m == null && dir < 4; dir++)
            {
                await WalkTo(City(), 3);
                for (int step = 1; m == null && step <= 6; step++)
                {
                    var before = LocalPlayer.Instance.GlobalPosition;
                    await WalkTo(City() + dirs[dir] * (step * 30), 4);
                    m = Nearest(EntityKind.Monster, e => !e.Dead);
                    if (LocalPlayer.Instance.GlobalPosition.DistanceTo(before) < 2) break;
                }
            }
            if (m == null) break;
            pc.Select(m);
            if (!pc.Attacking) pc.AttackButton(); // dokunmak yalnız seçer
            for (int i = 0; i < 400; i++)
            {
                await Wait(0.1);
                if (client.Me.Hp < client.Me.MaxHp / 3) pc.DrinkPotion(true);
                if (!IsInstanceValid(m) || m.Dead || client.Me.Dead) break;
            }
            if (client.Me.Dead)
            {
                client.Revive();
                await Wait(1.5);
                continue;
            }
            if (IsInstanceValid(m) && m.Dead) kills++;
            await Wait(1.0);
            if (kills == 1) await Shot("parti_dovus");
        }
        await Wait(1.0);
        await Shot("parti_ganimet");
        var chest = Nearest(EntityKind.Chest, e => e.OwnerId == client.MyEntityId);
        GD.Print($"[OTO-TEST] parti: öldürülen {kills}, çanta {items0} → {client.Inventory?.Items.Count}, Gold {gold0} → {client.Me.Gold}, sandık={(chest != null)}");
        hud.Inventory.Open();
        await Wait(0.4);
        await Shot("parti_canta");
        hud.Inventory.Close();
        if (kills == 0) throw new Exception("partiyle canavar kesilemedi");
        if (chest != null) throw new Exception("partideyken sandık düşmemeli");
        client.PartyLeave();
        for (int i = 0; i < 30 && client.InParty; i++) await Wait(0.1);
        await Wait(0.5);
        await Shot("parti_ayrildi");
        if (client.InParty) throw new Exception("partiden ayrılınamadı");
        // Partide değilken kendi ırkından bir oyuncuya dokun: hedef kutusunda üç nokta çıkar.
        var mate = Nearest(EntityKind.Player, e => e.Faction == client.World.Character.Faction);
        if (mate != null)
        {
            hud.PartyInvite.Reply(false);
            pc.Select(mate);
            await Wait(0.5);
            await Shot("parti_oyuncu_hedef");
        }
    }

    /// Şehrin dirilme noktası (sunucudan; genel.yaml → sehir).
    static Vector3 City()
    {
        var c = NetworkManager.Instance?.Client?.Data?.City?.Center;
        return c != null ? new Vector3(c.X, 0, c.Z) : new Vector3(560, 0, 640);
    }

    async Task WalkTo(Vector3 target, float stop)
    {
        var mark = new Node3D { Name = "Yuru" };
        AddChild(mark);
        mark.GlobalPosition = target;
        LocalPlayer.Instance.AutoTarget = mark;
        LocalPlayer.Instance.AutoStop = stop;
        for (int i = 0; i < 300 && FlatDist(mark.GlobalPosition, LocalPlayer.Instance.GlobalPosition) > stop + 2; i++) await Wait(0.1);
        LocalPlayer.Instance.AutoTarget = null;
        mark.QueueFree();
        GD.Print($"[OTO-TEST] yürüme hedefi {target}, varılan {LocalPlayer.Instance.GlobalPosition}");
    }

    static float FlatDist(Vector3 a, Vector3 b)
    {
        a.Y = b.Y = 0;
        return a.DistanceTo(b);
    }

    /// Kül Dağları turu (--kul): şehirden geçitle Kül Dağları'na gidip yol boyunca her kuşağı çeker.
    async Task AshTour(GameUI ui)
    {
        var cam = CameraRig.Instance;
        // Geçit taşları Agora'nın kuzeyinde yan yana; Kül Dağları'nınki en doğuda. Yanına git (görüş alanına girsin).
        await WalkTo(City() + new Vector3(5, 0, 13), 2f);
        await WalkTo(City() + new Vector3(62, 0, 40), 2f);
        RemoteEntity gate = null;
        for (int i = 0; i < 50 && gate == null; i++)
        {
            await Wait(0.2);
            foreach (var e in WorldView.Instance.Entities)
                if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == GateView.TypeId
                    && (e.DisplayName ?? "").Contains("Kül")) gate = e;
        }
        if (gate == null) throw new Exception("şehirde geçit yok");
        float x0 = LocalPlayer.Instance.Position.X;
        PlayerCombat.Instance.Select(gate);
        for (int i = 0; i < 300 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 1000; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 1000) throw new Exception("Kül Dağları'na geçilemedi");
        await Wait(4.0);
        var p0 = LocalPlayer.Instance.Position;
        // Yolun (haritanın ortası) kendisinde kuşakların elitleri duruyor (bolgeler.yaml); onlara takılmamak için yolun 63 m doğusundan.
        float rx = p0.X + 63f;
        await WalkTo(new Vector3(rx, 0, p0.Z + 30), 2f);
        async Task Views(string tag, float yaw)
        {
            float d0 = cam.Distance, pi0 = cam.Pitch, y0 = cam.Yaw;
            ui.Hud.Visible = false;
            cam.Yaw = yaw;
            cam.Distance = 24f; cam.Pitch = 22f;
            await Wait(1.5);
            await Shot(tag + "_yakin");
            cam.Distance = 70f; cam.Pitch = 34f;
            await Wait(1.5);
            await Shot(tag + "_genis");
            cam.Distance = 150f; cam.Pitch = 48f;
            await Wait(2.0);
            await Shot(tag + "_kus");
            cam.Distance = d0; cam.Pitch = pi0; cam.Yaw = y0;
            ui.Hud.Visible = true;
            await Wait(0.5);
        }
        await Shot("kul_giris");
        await Views("kul_0_giris", 180f);
        var stops = new (float z, string tag)[] { (230, "kul_1_etekler"), (430, "kul_2_karacam"), (620, "kul_3_iblis"), (820, "kul_4_zirve") };
        foreach (var (z, tag) in stops)
        {
            for (int k = 0; k < 6 && LocalPlayer.Instance.Position.Z < z - 6; k++)
                await WalkTo(new Vector3(rx, 0, Mathf.Min(z, LocalPlayer.Instance.Position.Z + 150)), 2f);
            await Wait(1.0);
            await Shot(tag);
            await Views(tag, 180f + 35f);
        }
    }

    /// Manzara turu: şehirde ve her geçidin götürdüğü bölgede, arayüz gizli ve açık birer görüntü.
    /// Ortam kümeleri (Kumeler.cs): kamera kümenin merkezine taşınır (oyuncu yürümez), yakından ve kuş bakışı.
    /// tur null ise her çeşitten, her haritada en çok "enCok" tane.
    /// İşaret yapılarının vitrini (Isaretler.cs): her yapıya uzaktan ve yakından bakar; palet yapının bölgesinin.
    async Task IsaretTour(GameUI ui)
    {
        var cam = CameraRig.Instance;
        await Wait(2.0);
        for (int i = 0; i < 60 && Kumeler.Ozet.Count < 5; i++) await Wait(1.0);
        GD.Print($"[İşaret] vitrin: {Isaretler.Konanlar.Count} yapı; modeli eksik: {string.Join(", ", Isaretler.Eksik)}");
        var isaret = new Node3D { Name = "IsaretHedef" };
        GetTree().Root.AddChild(isaret);
        cam.Target = isaret;
        ui.Hud.Visible = false;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.Visible = false;
        int n = 0;
        foreach (var (harita, yapi, taban, boy) in Isaretler.Konanlar.ToArray())
        {
            StilOrtam.SabitBolge = harita.ToString();
            StilOrtam.Instance?.Gec(StilOrtam.SabitBolge, true);
            isaret.GlobalPosition = taban + new Vector3(0, boy * 0.35f, 0);
            cam.Distance = boy * 2.4f; cam.Pitch = 14f; cam.Yaw = 20f + n * 65f;
            await Wait(2.5);
            await Shot($"isaret_{harita}_{yapi}_{n}");
            cam.Distance = boy * 4.5f; cam.Pitch = 22f;
            await Wait(2.0);
            await Shot($"isaret_{harita}_{yapi}_{n}_uzak");
            n++;
        }
        StilOrtam.SabitBolge = null;
        GetTree().Quit();
    }

    /// --agac-arkasi: karakter bir kart ağacın (huş) hemen arkasında; ağaç seyrelmeden ve seyrelince (toon_kart.gdshader); sonra ganimet ışığı.
    async Task AgacArkasi(GameUI ui)
    {
        for (int i = 0; i < 200 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        ui.Hud.Visible = false;
        var ben = LocalPlayer.Instance.GlobalPosition;
        Vector3? yer = null;
        foreach (var n in GetTree().Root.FindChildren("*", "MultiMeshInstance3D", true, false))
        {
            var mmi = (MultiMeshInstance3D)n;
            var mat = mmi.MaterialOverride ?? mmi.Multimesh?.Mesh?.SurfaceGetMaterial(0);
            if (mat is not ShaderMaterial sm || sm.Shader?.ResourcePath != Stil.KartPath) continue;
            for (int i = 0; i < mmi.Multimesh.InstanceCount; i++)
            {
                var p = mmi.GlobalTransform * mmi.Multimesh.GetInstanceTransform(i).Origin;
                if (yer == null || p.DistanceSquaredTo(ben) < yer.Value.DistanceSquaredTo(ben)) yer = p;
            }
        }
        if (yer == null) throw new System.Exception("kart ağaç yok");
        var cam = CameraRig.Instance;
        var hedef = new CharacterView { Yuruyus = CharacterView.YuruyusTuru.Kendi };
        GetTree().Root.AddChild(hedef);
        hedef.Setup(CharacterClass.ClassWarrior, Faction.First);
        var h = yer.Value + new Vector3(0.2f, 0, -2.6f);
        hedef.Position = h with { Y = WorldBuilder.GroundHeight(h.X, h.Z) };
        cam.Target = hedef;
        cam.SnapBehind(Mathf.Pi);
        await Wait(1.5);
        await Shot("agac_seyrek");
        cam.SetProcess(false);
        RenderingServer.GlobalShaderParameterSet("stil_oyuncu", Vector4.Zero);
        await Wait(0.5);
        await Shot("agac_dolu");
        // Ganimet sandığı: sıradan ve nadir, karakterin iki yanında.
        for (int i = -1; i <= 1; i += 2)
        {
            var s = new ChestView();
            GetTree().Root.AddChild(s);
            var y = hedef.Position + new Vector3(i * 1.3f, 0, -1.5f);
            s.Position = y with { Y = WorldBuilder.GroundHeight(y.X, y.Z) };
            s.Setup(true, i > 0);
        }
        cam.SetProcess(true);
        await Wait(1.5);
        await Shot("agac_sandik");
        // Sınır Savaşı bayrağı: sahipsiz ve iki ırkın.
        for (int i = 0; i < 3; i++)
        {
            var b = new FlagView();
            GetTree().Root.AddChild(b);
            var y = hedef.Position + new Vector3(-4.5f + i * 4.2f, 0, -7f);
            b.Position = y with { Y = WorldBuilder.GroundHeight(y.X, y.Z) };
            b.SetOwner(i == 0 ? default : i == 1 ? Faction.First : Faction.Second);
        }
        await Wait(1.0);
        await Shot("agac_bayrak");
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit(0);
    }

    /// Jungle'ın dört aşaması ve arenası (JungleDekor.cs): her birinin girişinden oyun kamerası gibi ve yukarıdan.
    /// --canavar-yerinde=kod:boyut:harita:x:z[:su|yamac],... — bir savaşçı ve canavarın iki kopyası, bölgenin kendi ışığında
    /// (sunucu canavarı değil). su: verilen yere en yakın su kıyısı; yamac: en yakın dik yamacın dibi.
    async Task CanavarYerinde(GameUI ui, string ayar)
    {
        ui.Hud.Visible = false;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.Visible = false;
        var cam = CameraRig.Instance;
        foreach (var tek in ayar.Split(','))
        {
            var p = tek.Split(':');
            float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            int harita = int.Parse(p[2]);
            for (int i = 0; i < 90 && !WorldBuilder.Kuruldu(harita); i++) await Wait(0.5);
            float x = Terrain.ForMap(harita).OffX + F(3), z = F(4), yaw = 180f;
            string ara = p.Length > 5 ? p[5] : "";
            for (int n = 0; ara != "" && n < 6000; n++)
            {
                float a = n * 2.4f, r = 1.6f * Mathf.Sqrt(n), px = x + Mathf.Cos(a) * r, pz = z + Mathf.Sin(a) * r;
                float h = WorldBuilder.GroundHeight(px, pz);
                bool bu = ara == "su" ? Mathf.Abs(Nature.SuAlani(new Vector2(px, pz), h) - 0.70f) < 0.004f
                    : Mathf.Abs(WorldBuilder.GroundHeight(px, pz - 5f) - h) < 1.2f && WorldBuilder.GroundHeight(px, pz - 11f) - h > 6f;
                if (!bu) continue;
                (x, z) = (px, pz);
                GD.Print($"[OTO-TEST] {ara}: {px:0} {pz:0}");
                break;
            }
            Vector3 Yer(float dx, float dz) => new(x + dx, WorldBuilder.GroundHeight(x + dx, z + dz), z + dz);
            var sahne = new Node3D { Name = "Yerinde" };
            GetTree().Root.AddChild(sahne);
            var oyuncu = new CharacterView { Yuruyus = CharacterView.YuruyusTuru.Kendi };
            sahne.AddChild(oyuncu);
            oyuncu.Setup(CharacterClass.ClassWarrior, Faction.First);
            oyuncu.Position = Yer(0, 1.5f);
            for (int i = -1; i <= 1; i += 2)
            {
                var v = new MonsterView { Position = Yer(i * 3.4f, 0f), RotationDegrees = new Vector3(0, 180 - i * 25, 0) };
                sahne.AddChild(v);
                v.Setup(new MonsterDef { Id = p[0], Scale = F(1) });
            }
            var hedef = new Node3D { Position = Yer(0, 0) + Vector3.Up };
            sahne.AddChild(hedef);
            cam.Target = hedef; cam.Yaw = yaw;
            foreach (var (ad, uzak, egim) in new[] { ("yakin", 5.5f, 24f), ("uzak", 14f, 20f) })
            {
                cam.Distance = uzak; cam.Pitch = egim;
                await Wait(2);
                await Shot($"harita{harita}{ara}_{ad}");
            }
            cam.Target = LocalPlayer.Instance;
            sahne.QueueFree();
        }
        GetTree().Quit();
    }

    async Task JungleTour(GameUI ui)
    {
        var cam = CameraRig.Instance;
        await Wait(1.0);
        for (int i = 0; i < 90 && !WorldBuilder.Kuruldu(JungleDekor.MapId); i++) await Wait(0.5);
        var t = Terrain.ForMap(JungleDekor.MapId);
        var hedef = new Node3D { Name = "JungleHedef" };
        GetTree().Root.AddChild(hedef);
        cam.Target = hedef;
        ui.Hud.Visible = false;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.Visible = false;
        // Canavarlar sunucusuz, yalnız görüntü için (canavarlar.yaml boyutlarıyla).
        void Canavar(string id, float boyut, float dx, float z, float yaw)
        {
            var v = new MonsterView { Name = id, Position = new Vector3(t.OffX + 512f + dx, WorldBuilder.GroundHeight(t.OffX + 512f + dx, z), z), RotationDegrees = new Vector3(0, yaw, 0) };
            GetTree().Root.AddChild(v);
            v.Setup(new MonsterDef { Id = id, Scale = boyut });
        }
        Canavar("jungle_kertenkele", 1.3f, -4, 192, 170); Canavar("jungle_orumcek", 1.3f, 5, 195, 200);
        Canavar("jungle_trol", 1.5f, -5, 259, 160); Canavar("jungle_akrep", 1.3f, 4, 257, 200);
        Canavar("jungle_tas_muhafiz", 1.5f, 4, 341, 190); Canavar("jungle_harpi", 1.2f, -4, 338, 170);
        Canavar("kabile_savascisi", 1.3f, -4, 416, 170); Canavar("kabile_sefi", 1.7f, 4, 419, 195);
        Canavar("jungle_fat_warrior", 3.2f, 0, 512, 180);
        string yalniz = "";
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--asama=")) yalniz = a["--asama=".Length..];
        // Kapalı aşama kapısı yakından ve uzaktan; --kapi: yalnız o.
        var kapi = new JungleGateView { Name = "Kapi", Position = new Vector3(t.OffX + 512f, WorldBuilder.GroundHeight(t.OffX + 512f, 232f), 232f) };
        kapi.Setup(80);
        GetTree().Root.AddChild(kapi);
        StilOrtam.SabitBolge = JungleDekor.PaletAnahtari(225f);
        StilOrtam.Instance?.Gec(StilOrtam.SabitBolge, true);
        foreach (var (dz, uzak, egim) in new[] { (5f, 5f, 8f), (14f, 14f, 16f) })
        {
            hedef.GlobalPosition = new Vector3(t.OffX + 512f, WorldBuilder.GroundHeight(t.OffX + 512f, 232f - dz) + 1.2f, 232f - dz);
            cam.Yaw = 180f; cam.Distance = uzak; cam.Pitch = egim;
            await Wait(1.5);
            await Shot("jungle_kapi");
        }
        kapi.QueueFree();
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--kapi") >= 0) { GD.Print("[OTO-TEST] BAŞARILI"); GetTree().Quit(); return; }
        foreach (var (ad, z) in new[] { ("0_giris", 90f), ("1_sarmasik", 182f), ("2_batak", 248f), ("3_tapinak", 328f), ("4_kabile", 406f), ("5_arena", 490f), ("6_kuzey_tapinak", 1024f - 328f) })
        {
            if (yalniz != "" && !ad.Contains(yalniz)) continue;   // --jungle --asama=batak
            StilOrtam.SabitBolge = JungleDekor.PaletAnahtari(z);
            StilOrtam.Instance?.Gec(StilOrtam.SabitBolge, true);
            hedef.GlobalPosition = new Vector3(t.OffX + 512f, WorldBuilder.GroundHeight(t.OffX + 512f, z) + 1f, z);
            cam.Yaw = z < 512f ? 180f : 0f;
            cam.Distance = 14f; cam.Pitch = 16f;
            await Wait(1.5);
            await Shot($"jungle_{ad}");
            GD.Print($"[Jungle] {ad}: {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame) / 1000:0} bin üçgen, {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} çizim");
            if (ad == "5_arena") { cam.Distance = 9f; cam.Pitch = 8f; hedef.GlobalPosition = new Vector3(t.OffX + 512f, WorldBuilder.GroundHeight(t.OffX + 512f, 504f) + 2.5f, 504f); await Wait(1.0); await Shot("jungle_5_boss"); }
            cam.Distance = 42f; cam.Pitch = 38f;
            await Wait(1.0);
            await Shot($"jungle_{ad}_genis");
        }
        StilOrtam.SabitBolge = null;
        GetTree().Quit();
    }

    async Task HomesteadTour(GameUI ui, string tur, int enCok)
    {
        var cam = CameraRig.Instance;
        await Wait(2.0);
        // Bütün haritaların kümeleri kurulsun (arazi arka planda hesaplanır).
        for (int i = 0; i < 60 && Kumeler.Ozet.Count < 5; i++) await Wait(1.0);
        GD.Print($"[Küme] vitrin: {Kumeler.Merkezler.Count} küme");
        var isaret = new Node3D { Name = "KumeIsaret" };
        GetTree().Root.AddChild(isaret);
        cam.Target = isaret;
        ui.Hud.Visible = false;
        var sayac = new System.Collections.Generic.Dictionary<string, int>();
        int n = 0;
        foreach (var (kume, harita, merkez) in Kumeler.Merkezler.ToArray())
        {
            if (tur != null && kume != tur) continue;
            string k = kume + "_" + harita;
            sayac[k] = sayac.TryGetValue(k, out var c) ? c + 1 : 1;
            if (sayac[k] > enCok) continue;
            isaret.GlobalPosition = merkez;
            cam.Distance = kume == "ciftlik" ? 20f : 14f; cam.Pitch = 30f; cam.Yaw = 30f + n * 70f;
            await Wait(2.5);
            await Shot($"{k}_{sayac[k]}");
            cam.Distance = kume == "ciftlik" ? 55f : 36f; cam.Pitch = 50f;
            await Wait(2.0);
            await Shot($"{k}_{sayac[k]}_kus");
            n++;
        }
        GetTree().Quit();
    }

    async Task Scenery(GameUI ui, GameClient client)
    {
        var cam = CameraRig.Instance;
        async Task Views(string tag)
        {
            float d0 = cam.Distance, p0 = cam.Pitch, y0 = cam.Yaw;
            await Shot(tag);
            ui.Hud.Visible = false;
            cam.Distance = 26f; cam.Pitch = 28f;
            await Wait(1.2);
            await Shot(tag + "_genis");
            cam.Yaw = y0 + 150f;
            await Wait(1.2);
            await Shot(tag + "_genis2");
            // Kuş bakışı: dağlar, tepeler ve (şehirde) kale.
            cam.Distance = 95f; cam.Pitch = 38f; cam.Yaw = y0 + 20f;
            await Wait(1.5);
            await Shot(tag + "_kus");
            cam.Yaw = y0 + 200f;
            await Wait(1.5);
            await Shot(tag + "_kus2");
            cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;
            ui.Hud.Visible = true;
            await Wait(0.8);
        }
        await Views("sehir");
        // Kalenin doğu kapısından çıkıp ilk canavar bölgesine yürü (seyrek canavarlar).
        // Kalenin merkezi şehrin dirilme noktasıdır (genel.yaml → sehir); doğu kapısı merkezle aynı z'de.
        await WalkTo(City(), 2f);
        await WalkTo(City() + new Vector3(78, 0, 0), 2f);
        await WalkTo(City() + new Vector3(125, 0, -25), 3f);
        await Wait(1.0);
        {
            float d0 = cam.Distance, p0 = cam.Pitch;
            ui.Hud.Visible = false;
            cam.Distance = 40f; cam.Pitch = 42f;
            await Wait(1.5);
            await Shot("sehir_canavarlar");
            cam.Distance = d0; cam.Pitch = p0;
            ui.Hud.Visible = true;
        }
        await WalkTo(City() + new Vector3(78, 0, 0), 2f);
        await WalkTo(City() + new Vector3(5, 0, 13), 2f);
        var pc = PlayerCombat.Instance;
        var gates = new System.Collections.Generic.List<RemoteEntity>();
        foreach (var e in WorldView.Instance.Entities)
            if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == GateView.TypeId) gates.Add(e);
        gates.Sort((a, b) => a.GlobalPosition.X.CompareTo(b.GlobalPosition.X));
        var names = new[] { "orman", "bataklik", "kanyon" };
        string only = null;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--manzara=")) only = a.Substring(10);
        for (int k = 0; k < gates.Count && k < names.Length; k++)
        {
            if (only != null && names[k] != only) continue;
            float x0 = LocalPlayer.Instance.Position.X;
            var g = gates[k];
            pc.Select(g);
            for (int i = 0; i < 200 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
            if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("geçitten geçilemedi: " + names[k]);
            await Wait(2.5);
            // Biraz içeri yürü (giriş yolu ağaçsız).
            var win = (Vector2)DisplayServer.WindowGetSize();
            var start = new Vector2(win.X * 0.15f, win.Y * 0.53f);
            Touch(0, start, true);
            Drag(0, start + new Vector2(win.X * 0.05f, -win.Y * 0.12f), new Vector2(win.X * 0.05f, -win.Y * 0.12f));
            await Wait(4.0);
            Touch(0, start, false);
            await Wait(1.5);
            await Views(names[k]);
            ui.Hud.PressReturnToCity();
            for (int i = 0; i < 40 && LocalPlayer.Instance.Position.X > 1100; i++) await Wait(0.1);
            for (int i = 0; i < 50; i++)
            {
                await Wait(0.2);
                gates.Clear();
                foreach (var e in WorldView.Instance.Entities)
                    if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == GateView.TypeId) gates.Add(e);
                if (gates.Count >= names.Length) break;
            }
            GD.Print($"[OTO-TEST] şehirde görünen geçit: {gates.Count}");
            gates.Sort((a, b) => a.GlobalPosition.X.CompareTo(b.GlobalPosition.X));
        }
    }

    RemoteEntity Nearest(EntityKind kind, Func<RemoteEntity, bool> filter)
    {
        RemoteEntity best = null;
        float bestD = float.MaxValue;
        var me = LocalPlayer.Instance.GlobalPosition;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (!IsInstanceValid(e) || e.Kind != kind || e.Dead) continue;
            if (filter != null && !filter(e)) continue;
            float d = e.GlobalPosition.DistanceTo(me);
            if (d < bestD) { best = e; bestD = d; }
        }
        return best;
    }

    async Task<bool> GoTo(PlayerCombat pc, string npc)
    {
        var e = Nearest(EntityKind.Npc, x => x.TypeId == npc);
        for (int i = 0; e == null && i < 40; i++) { await Wait(0.1); e = Nearest(EntityKind.Npc, x => x.TypeId == npc); }
        if (e == null)   // hizmetler meydana yayıldı (PR 399): görüş dışındaysa önce oyuncunun "Git"i gibi yanına yürünür
        {
            if (npc == "tuccar") OtoYuruyus.Instance.TuccaraGit(); else OtoYuruyus.Instance.NpcyeGit(npc, "");
            for (int i = 0; e == null && i < 400; i++) { await Wait(0.1); e = Nearest(EntityKind.Npc, x => x.TypeId == npc); }
        }
        if (e == null)
        {
            GD.Print("[OTO-TEST] NPC görünmüyor: " + npc);
            return false;
        }
        pc.Select(e);
        var hud = GameUI.Instance.Hud;
        for (int i = 0; i < 200; i++)
        {
            await Wait(0.1);
            if (hud.Shop.Visible || hud.Market.Visible || hud.Smith.Visible || hud.Kahya.Visible || hud.Treasury.Visible) return true;
        }
        GD.Print("[OTO-TEST] NPC'ye varılamadı: " + npc);
        return false;
    }

    static void Touch(int index, Vector2 pos, bool pressed) =>
        Input.ParseInputEvent(new InputEventScreenTouch { Index = index, Position = pos, Pressed = pressed });

    /// Parmakla dokunma (ilk parmak: Godot bunu fareye de çevirir, butonlar basılır).
    /// pos: arayüz (viewport) koordinatı; pencere pikseline çevrilir.
    async Task Tap(Vector2 pos)
    {
        pos *= (Vector2)DisplayServer.WindowGetSize() / GetViewport().GetVisibleRect().Size;
        Touch(0, pos, true);
        await Wait(0.08);
        Touch(0, pos, false);
        await Wait(0.1);
    }

    static void Drag(int index, Vector2 pos, Vector2 rel) =>
        Input.ParseInputEvent(new InputEventScreenDrag { Index = index, Position = pos, Relative = rel });

    /// --yuvalar: yuva düzenleyicide sürükle-bırak, Saldır/Durdur butonu.
    async Task ActionBarTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        GD.Print("[OTO-TEST] ilk diziliş: " + string.Join(",", hud.ActionBar));
        hud.OpenActionEditor();
        await Wait(0.5);
        await Shot("yuva_duzenle");

        async Task DragTo(Vector2 from, Vector2 to)
        {
            Touch(3, from, true);
            await Wait(0.05);
            for (int i = 1; i <= 10; i++)
            {
                Drag(3, from.Lerp(to, i / 10f), (to - from) / 10f);
                await Wait(0.03);
            }
            await Wait(0.2);
        }
        Vector2 SlotC(int i) => hud.SlotButton(i).GetGlobalRect().GetCenter();

        // Can iksirini 1. yuvaya bırak (yarıda ekran görüntüsü).
        await DragTo(hud.BarEditor.ItemCenter(HudScreen.PotHp), SlotC(0));
        await Shot("yuva_surukle");
        Touch(3, SlotC(0), false);
        await Wait(0.3);
        // 2. yuva ile 4. yuva yer değiştirsin.
        await DragTo(SlotC(1), SlotC(3));
        Touch(3, SlotC(3), false);
        await Wait(0.3);
        // 6. yuvayı (mana iksiri) dışarı at.
        await DragTo(SlotC(5), new Vector2(900, 500));
        Touch(3, new Vector2(900, 500), false);
        await Wait(0.3);
        GD.Print("[OTO-TEST] yeni diziliş: " + string.Join(",", hud.ActionBar));
        await Shot("yuva_sonra");
        if (hud.ActionBar[0] != HudScreen.PotHp || hud.ActionBar[5] != "") throw new Exception("sürükle-bırak çalışmadı");
        hud.BarEditor.Close();
        await Wait(0.3);
        await Shot("yuva_hud");

        // Saldır / Durdur.
        RemoteEntity m = Nearest(EntityKind.Monster, null);
        // Şehrin doğusundaki yaban domuzu bölgesine yürü.
        foreach (var wp in new[] { new Vector3(554, 0, 520), new Vector3(560, 0, 540), new Vector3(561, 0, 555), new Vector3(540, 0, 560) })
        {
            if (m != null) break;
            await WalkTo(wp, 4);
            for (int k = 0; k < 25 && m == null; k++) { await Wait(0.2); m = Nearest(EntityKind.Monster, null); }
        }
        if (m == null) throw new Exception("canavar bulunamadı");
        GD.Print($"[OTO-TEST] canavar: {m.DisplayName} {m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition):0} m, ölü={m.Dead}");
        pc.Select(m);
        pc.StopAttack();
        pc.AttackButton();
        await Wait(0.6); // canavara doğru yürümeye başladı
        GD.Print($"[OTO-TEST] saldır'a basıldı: Attacking={pc.Attacking}");
        await Shot("saldiriyor_durdur_butonu");
        if (!pc.Attacking) throw new Exception("saldırı başlamadı");
        pc.AttackButton();
        await Wait(0.3);
        if (pc.Attacking) throw new Exception("durdur çalışmadı");
        // Joystick ile geri çekil; bırakınca canavara geri dönmemeli.
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.53f);
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++) { Drag(0, start + new Vector2(0, win.Y * 0.03f * i), new Vector2(0, win.Y * 0.03f)); await Wait(0.05); }
        await Wait(1.5);
        Touch(0, start + new Vector2(0, win.Y * 0.15f), false);
        float d0 = IsInstanceValid(m) ? m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) : 0;
        await Wait(2.0);
        float d1 = IsInstanceValid(m) ? m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) : 0;
        GD.Print($"[OTO-TEST] durdurduktan sonra uzaklık: {d0:0.0} m → 2 sn sonra {d1:0.0} m, AutoTarget={(LocalPlayer.Instance.AutoTarget != null)}");
        await Shot("durduruldu_saldir_butonu");
        if (LocalPlayer.Instance.AutoTarget != null) throw new Exception("durdurunca hâlâ canavara yürüyor");
    }

    /// --yuva-modu: Normal / PvP seçimi. PvP'de dizilişi değiştir, Normal'e dön: Normal'inki aynı kalmalı;
    /// tekrar PvP'ye geçince PvP dizilişi geri gelmeli. Seçim ve dizilişler kayıttan da aynı yüklenmeli.
    async Task BarModeTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        async Task Tap(Control c)
        {
            var p = c.GetGlobalRect().GetCenter();
            Touch(4, p, true);
            await Wait(0.08);
            Touch(4, p, false);
            await Wait(0.4);
        }
        if (hud.PvpMode) { hud.SetPvpMode(false, false); await Wait(0.3); }
        var normal = (string[])hud.ActionBar.Clone();
        GD.Print("[OTO-TEST] Normal diziliş: " + string.Join(",", normal));
        await Shot("mod_normal");

        await Tap(hud.ModeSwitchButton);
        GD.Print($"[OTO-TEST] dokunuştan sonra PvP={hud.PvpMode}");
        if (!hud.PvpMode) throw new Exception("seçime dokununca PvP'ye geçmedi");
        await Shot("mod_pvp_ilk");

        // PvP dizilişini yetenekler penceresinde değiştir: 1. ve 3. yuva yer değiştirsin, 4. yuva boşalsın.
        hud.OpenActionEditor();
        await Wait(0.5);
        await Shot("mod_pvp_duzenle");
        var bar = (string[])hud.ActionBar.Clone();
        (bar[0], bar[2]) = (bar[2], bar[0]);
        bar[3] = "";
        hud.BarEditor.SetBar(bar);
        await Wait(0.2);
        // Penceredeki seçimle Normal'e dön, sonra tekrar PvP.
        await Tap(hud.BarEditor.ModeButton);
        if (hud.PvpMode) throw new Exception("penceredeki seçim Normal'e geçirmedi");
        if (string.Join(",", hud.ActionBar) != string.Join(",", normal)) throw new Exception("Normal diziliş PvP'deki değişiklikten etkilendi");
        await Shot("mod_duzenle_normal");
        await Tap(hud.BarEditor.ModeButton);
        hud.BarEditor.Close();
        await Wait(0.3);
        var pvp = (string[])hud.ActionBar.Clone();
        GD.Print("[OTO-TEST] PvP diziliş: " + string.Join(",", pvp));
        if (string.Join(",", pvp) != string.Join(",", bar)) throw new Exception("PvP dizilişi saklanmadı");
        await Shot("mod_pvp_sonra");

        // Kayıttan okuma: Settings'te iki ayrı anahtar ve son mod.
        long id = client.World.Character.Id;
        if (string.Join(",", Settings.GetActionBar(id, true)) != string.Join(",", bar)) throw new Exception("PvP kaydı yanlış");
        if (Settings.GetActionBar(id, false) is string[] sn && string.Join(",", sn) != string.Join(",", normal)) throw new Exception("Normal kaydı yanlış");
        if (!Settings.GetPvpMode(id)) throw new Exception("mod kaydedilmedi");

        await Tap(hud.ModeSwitchButton);
        if (hud.PvpMode || string.Join(",", hud.ActionBar) != string.Join(",", normal)) throw new Exception("Normal'e dönüş yanlış");
        await Shot("mod_normal_geri");
        GD.Print("[OTO-TEST] yuva modu testi tamam");
    }

    /// --yer-buyu (büyücü, GM ile en üst seviye: --isim=<genel.yaml → gm>): yetenekler penceresi ekrana sığar ve
    /// kayar, dokununca bilgi kartı; Meteor'da yere daire, menzil dışına atılmaz, içine atılınca canavar vurulur.
    async Task GroundSpellTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        GD.Print($"[OTO-TEST] seviye {client.Me?.Level}");

        hud.OpenActionEditor();
        await Wait(0.5);
        await Shot("yetenekler_pencere");
        var ed = hud.BarEditor;
        // Gerçek dokunuşla bilgi kartı.
        var at = ed.ItemCenter(HudScreen.SkillAction("ates_topu"));
        Touch(4, at, true);
        await Wait(0.05);
        Touch(4, at, false);
        await Wait(0.3);
        await Shot("yetenek_bilgi_ates_topu");
        ed.SelectAction(HudScreen.SkillAction("meteor"));
        await Wait(0.2);
        await Shot("yetenek_bilgi_meteor");
        // Parmakla yukarı kaydır.
        var top = ed.ItemCenter(HudScreen.SkillAction("ates_topu"));
        var from = top + new Vector2(0, 300);
        Touch(4, from, true);
        for (int i = 1; i <= 8; i++) { Drag(4, from - new Vector2(0, 40 * i), new Vector2(0, -40)); await Wait(0.03); }
        Touch(4, from - new Vector2(0, 320), false);
        await Wait(0.3);
        var top2 = ed.ItemCenter(HudScreen.SkillAction("ates_topu"));
        GD.Print($"[OTO-TEST] kaydırma: ilk yuvarlak {top.Y:0} → {top2.Y:0}");
        await Shot("yetenekler_kaydirildi");
        ed.SelectAction(HudScreen.PotHp);
        await Wait(0.2);
        await Shot("yetenek_bilgi_iksir");

        // Meteor'u parmakla 1. yuvaya sürükle.
        ed.ScrollTo(false);
        await Wait(0.2);
        var mFrom = ed.ItemCenter(HudScreen.SkillAction("meteor"));
        var mTo = hud.SlotButton(0).GetGlobalRect().GetCenter();
        Touch(4, mFrom, true);
        await Wait(0.05);
        for (int i = 1; i <= 10; i++) { Drag(4, mFrom.Lerp(mTo, i / 10f), (mTo - mFrom) / 10f); await Wait(0.03); }
        Touch(4, mTo, false);
        await Wait(0.3);
        GD.Print("[OTO-TEST] diziliş: " + string.Join(",", hud.ActionBar));
        if (hud.ActionBar[0] != HudScreen.SkillAction("meteor")) throw new Exception("meteor yuvaya sürüklenemedi");
        ed.Close();
        await Wait(0.3);

        // Şehrin dışında boş yerde dene (canavara vuruşu sunucu testi denetler: TestGroundSkill).
        var sk = GameDB.Skill("meteor");
        var me = LocalPlayer.Instance;
        var cam = GetViewport().GetCamera3D();
        Vector2 SlotC(int i) => hud.SlotButton(i).GetGlobalRect().GetCenter();
        async Task Press(int i) { Touch(5, SlotC(i), true); await Wait(0.05); Touch(5, SlotC(i), false); await Wait(0.3); }
        Vector2 Ahead(float dist)
        {
            var f = -cam.GlobalBasis.Z; f.Y = 0; f = f.Normalized();
            var w = me.GlobalPosition + f * dist;
            w.Y = WorldBuilder.GroundHeight(w.X, w.Z);
            return cam.UnprojectPosition(w);
        }
        CameraRig.Instance?.Zoom(8); // menzil halkası tümüyle görünsün

        await Press(0);
        if (pc.Aiming?.Id != "meteor") throw new Exception("meteor nişanı açılmadı");
        await Wait(0.5);
        await Shot("meteor_nisan");

        // Daireyi parmakla menzilin dışına sürükle.
        var a0 = Ahead(6);
        var a1 = Ahead(sk.Range + 6);
        Touch(6, a0, true);
        await Wait(0.05);
        for (int i = 1; i <= 8; i++) { Drag(6, a0.Lerp(a1, i / 8f), (a1 - a0) / 8f); await Wait(0.05); }
        await Wait(0.3);
        Touch(6, a1, false);
        GD.Print($"[OTO-TEST] uzak nokta: {FlatDist(pc.AimPoint, me.GlobalPosition):0.0} m, menzilde={pc.AimInRange}");
        await Shot("meteor_menzil_disi");
        if (pc.AimInRange) throw new Exception("uzak nokta menzilde sayıldı");
        await Press(0);
        await Wait(0.8);
        await Shot("meteor_atilamadi");
        if (pc.Aiming == null || pc.CooldownLeft("meteor") > 0) throw new Exception("menzil dışına atıldı");

        // Menzilin içine dokun ve at.
        var a2 = Ahead(sk.Range * 0.6f);
        Touch(6, a2, true);
        await Wait(0.05);
        Touch(6, a2, false);
        await Wait(0.3);
        GD.Print($"[OTO-TEST] yakın nokta: {FlatDist(pc.AimPoint, me.GlobalPosition):0.0} m, menzilde={pc.AimInRange}");
        await Shot("meteor_menzilde");
        int mp0 = client.Me.Mp;
        await Press(0);
        for (int i = 0; i < 30 && pc.CooldownLeft("meteor") <= 0; i++) await Wait(0.1);
        await Shot("meteor_atildi");
        GD.Print($"[OTO-TEST] atıldı: bekleme {pc.CooldownLeft("meteor"):0.0} sn, nişan={(pc.Aiming != null)}");
        if (pc.CooldownLeft("meteor") <= 0 || pc.Aiming != null) throw new Exception("meteor atılmadı");
        // Sunucu alan olayını (WorldUpdate.areas) gönderir; meteor efekti dünyada çizilir (ElementFx).
        bool efekt = false;
        for (int i = 0; i < 20 && !efekt; i++)
        {
            foreach (var n in WorldView.Instance.GetChildren())
                if (n.Name.ToString().StartsWith("Meteor")) efekt = true;
            if (!efekt) await Wait(0.05);
        }
        GD.Print($"[OTO-TEST] meteor efekti: {efekt}");
        if (!efekt) throw new Exception("meteor efekti çizilmedi (WorldUpdate.areas)");
        await Wait(0.4);
        await Shot("meteor_efekt");

        // Ortak bekleme (1 sn) sürerken atılan yer büyüsü kaybolmamalı: nişan açık kalır, kilit bitince kendiliğinden atılır.
        await Wait(1.5);
        client.UseSkillAt("buz_kafesi", me.GlobalPosition.X + 3, me.GlobalPosition.Z);
        for (int i = 0; i < 20 && pc.CooldownLeft("buz_kafesi") <= 0; i++) await Wait(0.05);
        if (pc.CooldownLeft("buz_kafesi") <= 0) throw new Exception("buz kafesi atılmadı");
        var yagmur = GameDB.Skill("alev_yagmuru");
        pc.UseSkill(yagmur);
        pc.UseSkill(yagmur);
        if (pc.Aiming == null) throw new Exception("kilit sürerken nişan kapandı: atış boşa gitti");
        for (int i = 0; i < 40 && pc.CooldownLeft("alev_yagmuru") <= 0; i++) await Wait(0.05);
        GD.Print($"[OTO-TEST] kilit bitince atıldı: bekleme {pc.CooldownLeft("alev_yagmuru"):0.0} sn, nişan={(pc.Aiming != null)}");
        if (pc.CooldownLeft("alev_yagmuru") <= 0 || pc.Aiming != null) throw new Exception("kilit bitince atılmadı");
    }

    /// --alan-efekt (büyücü, LEVEL=60): Meteor, Alev Yağmuru, Buz Kafesi sunucuya gerçekten atılır; sunucunun alan olayı
    /// (WorldUpdate.areas) gelince element efekti dünyada çizilmeli. Yakındaki canavara Ateş Topu/Buz Mızrağı/Yıldırım.
    async Task AreaFxTest(GameUI ui, GameClient client)
    {
        ui.Hud.Visible = false;
        var me = LocalPlayer.Instance;
        CameraRig.Instance?.Zoom(7);
        await Wait(1.5);
        var cam = GetViewport().GetCamera3D();
        Vector3 Ahead(float dist)
        {
            var f = -cam.GlobalBasis.Z; f.Y = 0; f = f.Normalized();
            return me.GlobalPosition + f * dist;
        }
        bool Var(string ad)
        {
            foreach (var n in WorldView.Instance.GetChildren())
                if (n.Name.ToString().StartsWith(ad)) return true;
            return false;
        }
        // Tek hedef: her büyü başka bir canlı canavara (önce, alan büyüleri onları öldürmeden).
        var vurulan = new System.Collections.Generic.HashSet<uint>();
        float menzil = GameDB.Skill("ates_topu")?.Range ?? 15f;
        for (int i = 0; i < 80; i++)
        {
            bool yakin = false;
            foreach (var e in WorldView.Instance.Entities)
                if (e.Kind == EntityKind.Monster && !e.Dead && FlatDist(e.GlobalPosition, me.GlobalPosition) < menzil) yakin = true;
            if (yakin) break;
            await Wait(0.1);
        }
        foreach (var skill in new[] { "ates_topu", "buz_mizragi", "yildirim_carpmasi" })
        {
            RemoteEntity hedef = null;
            float best = 40f;
            foreach (var e in WorldView.Instance.Entities)
                if (e.Kind == EntityKind.Monster && !e.Dead && !vurulan.Contains(e.EntityId)
                    && FlatDist(e.GlobalPosition, me.GlobalPosition) < best)
                { best = FlatDist(e.GlobalPosition, me.GlobalPosition); hedef = e; }
            if (hedef == null) { GD.Print("[OTO-TEST] yakında canavar yok: " + skill + " atlandı"); continue; }
            vurulan.Add(hedef.EntityId);
            if (best > menzil - 2f) await WalkTo(hedef.GlobalPosition, menzil - 4f);   // menzile yürü
            me.FaceTowards(hedef.GlobalPosition);
            client.UseSkill(skill, hedef.EntityId);
            await Wait(skill == "yildirim_carpmasi" ? 0.12 : 0.22);
            await Shot("tek_" + skill);
            await Wait(1.6);
        }
        foreach (var (skill, node, bekle) in new[] { ("meteor", "Meteor", 0.75), ("alev_yagmuru", "AlevYagmuru", 0.7), ("buz_kafesi", "BuzKafesi", 0.8) })
        {
            var p = Ahead(8f);
            client.UseSkillAt(skill, p.X, p.Z);
            bool ok = false;
            for (int i = 0; i < 20 && !ok; i++) { ok = Var(node); if (!ok) await Wait(0.05); }
            GD.Print($"[OTO-TEST] {skill} efekti: {ok}");
            if (!ok) throw new Exception(skill + " efekti çizilmedi (WorldUpdate.areas)");
            await Wait(bekle);
            await Shot("alan_" + skill);
            await Wait(2.5);
        }
    }

    /// --harita-gorevleri: ekrandaki görev takipçisi, Görevler → Harita Görevleri sekmesi, büyük haritadaki "!"
    /// işaretleri; Kâhya'ya yürüyünce ilk görev kendiliğinden bitmeli ve sıradaki açılmalı.
    async Task MapQuestTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && (client.Rewards == null || client.Rewards.MapQuests.Count == 0); i++) await Wait(0.1);
        if (client.Rewards == null || client.Rewards.MapQuests.Count == 0) throw new Exception("harita görevleri gelmedi");
        await Wait(1.0);
        await Shot("hg_takipci");
        hud.Quests.OpenMap();
        await Wait(0.5);
        await Shot("hg_pencere");
        hud.Quests.Close();
        hud.ToggleWorldMap();
        await Wait(0.8);
        await Shot("hg_buyuk_harita");
        hud.ToggleWorldMap();

        var first = client.Rewards.MapQuests[0];
        string firstId = first.Id;
        GD.Print($"[OTO-TEST] ilk görev: {first.ChainName} {first.Step}/{first.Steps} {first.Name}");
        if (!first.HasTarget) throw new Exception("ilk görevin hedefi yok");
        await WalkTo(new Vector3(first.Target.X, 0, first.Target.Z), 3);
        for (int i = 0; i < 40 && client.Rewards.MapQuests[0].Id == firstId; i++) await Wait(0.1);
        var next = client.Rewards.MapQuests[0];
        GD.Print($"[OTO-TEST] sıradaki: {next.Step}/{next.Steps} {next.Name}");
        if (next.Id == firstId) throw new Exception("görev bitmedi");
        await Wait(1.0);
        await Shot("hg_bitti");
        hud.Quests.OpenMap();
        await Wait(0.5);
        await Shot("hg_pencere_sonra");
        hud.Quests.Close();
    }

    /// --peri (GM adıyla: --isim=Yavuz): Kâhya'dan 1. günün ödülü (at + peri denemesi), Binek penceresinde son aktif
    /// tarih, periyi çağır, /sandik ile düşen sandıkları perinin toplaması, binekte peri.
    async Task PeriTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && (client.Rewards == null || client.Mounts == null); i++) await Wait(0.1);
        if (!await GoTo(pc, "kahya")) throw new Exception("Kâhya'ya varılamadı");
        await Wait(0.8);
        await Shot("kahya_once");
        client.ClaimLoginReward();
        for (int i = 0; i < 30 && client.Mounts.Timed.Count == 0; i++) await Wait(0.1);
        await Wait(0.6);
        await Shot("kahya_alindi");
        GD.Print($"[OTO-TEST] süreli: {string.Join(", ", client.Mounts.Timed)}");
        if (!client.Mounts.Companions.Contains("peri") || !client.Mounts.Owned.Contains("at")) throw new Exception("binek ve peri denemesi gelmedi");
        hud.Kahya.Close();

        hud.Mounts.Open();
        await Wait(0.5);
        await Shot("binek_penceresi");
        hud.Mounts.ShowUntil("binek", "at");
        hud.Mounts.ShowUntil("yardimci", "peri");
        await Wait(0.4);
        await Shot("binek_penceresi_son_aktif");
        hud.Mounts.Close();

        client.ToggleCompanion("peri");
        for (int i = 0; i < 30 && client.Mounts.Companion != "peri"; i++) await Wait(0.1);
        if (client.Mounts.Companion != "peri") throw new Exception("peri çağrılamadı");
        var cam = CameraRig.Instance;
        float d0 = cam.Distance;
        cam.Distance = cam.MinDistance;
        await Wait(2.0);
        await Shot("peri_yaninda");
        cam.Yaw += 140;
        await Wait(1.5);
        await Shot("peri_yaninda_2");
        cam.Yaw -= 140;

        // GM ise önüne sandık düşür: peri uçup toplar.
        client.SendChat(ChatChannel.ChatLocal, "/sandik");
        await Wait(0.75);
        await Shot("peri_sandikta");
        await Wait(1.5);
        await Shot("peri_topladi");

        cam.Distance = d0;
        client.ToggleMount("at");
        for (int i = 0; i < 30 && client.Mounts.Active != "at"; i++) await Wait(0.1);
        await Wait(1.2);
        await Shot("binekte_peri");
        var (dist, time) = await JoystickRun("binekte_peri_kosu");
        GD.Print($"[OTO-TEST] binekte peri ile {dist:0.0} m / {time:0.0} sn");
    }

    /// --gorevler: menüdeki Görevler kutucuğu ve penceresi; canavar kesince sayaç ilerlemeli.
    /// Menüde Demirci yerine Store (YAKINDA) kutucuğu: menüyü aç, Store'a bas, "yakında" bildirimini çek.
    async Task StoreMenuTest(GameUI ui)
    {
        ui.Hud.ToggleMenu();
        await Wait(0.5);
        await Shot("menu_store");
        MenuTile store = null, smith = null;
        foreach (var n in ui.Hud.FindChildren("*", "", true, false))
            if (n is MenuTile t) { if (t.Caption == "Store") store = t; else if (t.Caption == "Demirci") smith = t; }
        if (store == null) throw new Exception("menüde Store yok");
        if (smith != null) throw new Exception("menüde hâlâ Demirci var");
        if (!store.Soon) throw new Exception("Store YAKINDA değil");
        store.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.4);
        await Shot("menu_store_yakinda");
    }

    // Düello Sezonu: menü → Etkinlikler → Düello penceresi → kayıt → davet → arena (geri sayım, dövüş, sonuç).
    // Sunucu ELVORAS_DUELLO_TEST=1 ile, rakip `bot -duello` ile çalışmalı.
    async Task DuelTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        bool invited = false;
        client.OnEventInvite += inv => { if (inv.EventId == "duello") invited = true; };
        hud.ToggleMenu();
        await Wait(0.5);
        await Shot("menu_etkinlikler");
        MenuTile tile = null;
        foreach (var n in hud.FindChildren("*", "", true, false))
            if (n is MenuTile t && t.Caption == "Etkinlikler") tile = t;
        if (tile == null) throw new Exception("menüde Etkinlikler yok");
        tile.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(1.5);
        await Shot("etkinlikler_once");
        hud.Events.OnOpenDuel();
        await Wait(1.5);
        await Shot("duello_kayit_once");
        client.DuelRegister();
        await Wait(1.5);
        await Shot("duello_kayitli");
        hud.DuelWin.Close();
        hud.Events.Request();
        await Wait(1.5);
        await Shot("etkinlikler_katildim");
        hud.Events.Close();

        for (int i = 0; i < 3000 && !invited; i++) await Wait(0.1);
        if (!invited) throw new Exception("düello daveti gelmedi");
        await Wait(1.0);
        await Shot("duello_davet");
        if (!hud.EventJoin.Join("duello")) client.ReplyEvent("duello", true);
        for (int i = 0; i < 100 && !client.InDuel; i++) await Wait(0.1);
        if (!client.InDuel) throw new Exception("arenaya girilemedi");
        await Wait(2.0);
        await Shot("duello_arena_bekleme");
        for (int i = 0; i < 600 && client.Duel.Phase != "geri_sayim" && client.Duel.Phase != "dovus"; i++) await Wait(0.1);
        await Shot("duello_geri_sayim");
        for (int i = 0; i < 300 && client.Duel.Phase != "dovus"; i++) await Wait(0.1);
        await Wait(4.0);
        await Shot("duello_dovus");
        // Rakibe yürü ve skill barındaki düello skill'lerini sırayla kullan.
        var pc = PlayerCombat.Instance;
        var foe = Nearest(EntityKind.Player, e => e.EntityId == client.Duel.OpponentId);
        if (foe != null) { pc.Select(foe); pc.AttackButton(); }
        for (int k = 0; k < 40 && client.InDuel && client.Duel.Phase == "dovus"; k++)
        {
            var sk = GameDB.Skill(client.Duel.Skills[k % client.Duel.Skills.Count]);
            if (sk != null) pc.UseSkill(sk);
            await Wait(0.5);
            if (k == 8) await Shot("duello_dovus_2");
            if (k == 10)
            {
                // Maç iksiri (herkese eşit sayıda) ve maçtaki karakter değerleri (puanlar eşit, dağıtılamaz).
                int before = client.Duel.HpPotions;
                pc.DrinkPotion(true);
                await Wait(1.0);
                GD.Print($"[OTO-TEST] maç can iksiri {before} -> {client.Duel.HpPotions}, mana iksiri {client.Duel.MpPotions}");
                hud.Stats.Open();
                await Wait(1.0);
                await Shot("duello_karakter");
                hud.Stats.Close();
            }
        }
        for (int i = 0; i < 2400 && client.InDuel && client.Duel.Phase != "sonuc"; i++) await Wait(0.1);
        await Shot("duello_sonuc");
        for (int i = 0; i < 300 && client.InDuel; i++) await Wait(0.1);
        await Wait(2.0);
        await Shot("duello_sonrasi");
        hud.DuelWin.Request();
        await Wait(1.5);
        await Shot("duello_pencere_sonrasi");
    }

    async Task QuestLogTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && client.Rewards == null; i++) await Wait(0.1);
        if (client.Rewards == null) throw new Exception("görev durumu gelmedi");
        hud.ToggleMenu();
        await Wait(0.5);
        await Shot("menu_gorevler");
        hud.ToggleMenu();
        hud.Quests.Open();
        await Wait(0.5);
        await Shot("gorevler_once");
        hud.Quests.Close();

        string target = null;
        foreach (var q in client.Rewards.Quests) if (!q.Claimed && q.Have < q.Need) { target = q.MonsterId; break; }
        if (target == null) throw new Exception("açık görev yok");
        int Have() { int n = 0; foreach (var q in client.Rewards.Quests) if (q.MonsterId == target) n += q.Have; return n; }
        int before = Have();
        GD.Print($"[OTO-TEST] görev canavarı: {target}, sayaç {before}");

        RemoteEntity m = Nearest(EntityKind.Monster, e => e.TypeId == target && !e.Dead);
        if (m == null)   // sürülerin yeri değişebilir: oyuncunun "Git" düğmesiyle gidilir
        {
            OtoYuruyus.Instance.CanavaraGit(target, 0, "deneme");
            for (int k = 0; k < 900 && OtoYuruyus.Instance.Aktif; k++) await Wait(0.1);
            for (int k = 0; k < 25 && m == null; k++) { await Wait(0.2); m = Nearest(EntityKind.Monster, e => e.TypeId == target && !e.Dead); }
        }
        if (m == null) throw new Exception("görev canavarı bulunamadı");
        for (int tries = 0; tries < 3 && Have() == before; tries++)
        {
            if (!IsInstanceValid(m) || m.Dead) m = Nearest(EntityKind.Monster, e => e.TypeId == target && !e.Dead);
            if (m == null) break;
            pc.Select(m);
            if (!pc.Attacking) pc.AttackButton();
            for (int i = 0; i < 300 && Have() == before; i++) await Wait(0.1);
        }
        await Wait(0.5);
        GD.Print($"[OTO-TEST] görev sayacı: {before} → {Have()}");
        if (Have() <= before) throw new Exception("görev sayacı ilerlemedi");
        pc.StopAttack();
        hud.ToggleMenu();
        await Wait(0.5);
        await Shot("menu_gorevler_sonra");
        hud.ToggleMenu();
        hud.Quests.Open();
        await Wait(0.5);
        await Shot("gorevler_sonra");
    }

    /// Şans Çarkı penceresi, sunucusuz: cark.yaml'daki dilimler sahte veriyle; dönüş kare kare.
    async Task WheelShowcase()
    {
        var data = new GameData();
        void Item(string id, string name, string type, string color, bool unique = false) =>
            data.Items.Add(new ItemDef { Id = id, Name = name, Type = type, Color = color, Unique = unique, Source = unique ? "cark" : "" });
        Item("dev_can_iksiri", "Dev Can İksiri", "iksir", "#6a0000");
        Item("can_sc", "Can SC", "sc", "#40c050");
        Item("defans_sc", "Defans SC", "sc", "#e0b030");
        Item("atak_sc", "Atak SC", "sc", "#e04040");
        Item("gumus_kutu", "Gümüş Kutu", "kutu", "#c0c0c0");
        Item("altin_kutu", "Altın Kutu", "kutu", "#ffd700");
        Item("orta_parsomen", "Middle Class Upgrade Scroll", "parsomen", "#6fa8dc");
        Item("yuksek_parsomen", "High Class Upgrade Scroll", "parsomen", "#c27ba0");
        Item("koruma_tilsimi", "Koruma Tılsımı", "diger", "#7fe0d0");
        foreach (var (id, name) in new[] { ("cark_kilici", "Fortune Blade"), ("cark_hanceri", "Fortune Fang"), ("cark_yayi", "Fortune Bow"),
                     ("cark_asasi", "Fortune Staff"), ("cark_topuzu", "Fortune Scepter"), ("cark_gurzu", "Fortune Mace") })
            Item(id, name, "silah", "#b45aff", true);
        var client = NetworkManager.Instance.Client;
        client.GetType().GetProperty("Data").GetSetMethod(true).Invoke(client, new object[] { data });
        client.GetType().GetProperty("Me").GetSetMethod(true).Invoke(client, new object[] { new PlayerState { Level = 60, Gold = 3_250_000 } });
        var ui = GameUI.Instance;
        ui.Show(null);

        var st = new WheelState { Enabled = true, MinLevel = 10, FreeLeft = 1, FreeDaily = 1, GoldLeft = 5, GoldDaily = 5, GoldCost = 1_000_000,
            NextResetMs = DateTimeOffset.UtcNow.AddHours(3).ToUnixTimeMilliseconds() };
        void Slice(double chance, long gold, params (string id, int n)[] items)
        {
            var s = new WheelSlice { Gold = gold }; _ = chance; // şanslar istemciye gelmez
            foreach (var (id, n) in items) s.Items.Add(new ItemStack { ItemId = id, Count = n });
            st.Slices.Add(s);
        }
        Slice(14.5, 0, ("dev_can_iksiri", 30));
        Slice(0.05, 0, ("cark_kilici", 1));
        Slice(15, 100000);
        Slice(2.5, 0, ("can_sc", 10));
        Slice(14, 0, ("gumus_kutu", 1));
        Slice(8, 0, ("atak_sc", 1));
        Slice(0.05, 0, ("cark_hanceri", 1), ("cark_yayi", 1));
        Slice(10, 0, ("orta_parsomen", 1));
        Slice(2.5, 0, ("defans_sc", 10));
        Slice(8, 0, ("can_sc", 1));
        Slice(0.05, 0, ("cark_asasi", 1));
        Slice(8, 0, ("defans_sc", 1));
        Slice(0.8, 0, ("koruma_tilsimi", 3));
        Slice(6, 0, ("koruma_tilsimi", 1));
        Slice(0.05, 0, ("cark_topuzu", 1), ("cark_gurzu", 1));
        Slice(2.5, 0, ("atak_sc", 10));
        Slice(5, 0, ("altin_kutu", 1));
        Slice(3, 0, ("yuksek_parsomen", 1));

        var w = new WheelWindow { Name = "SansCarki" };
        ui.AddChild(w);
        w.Open();
        w.SetState(st);
        await Wait(0.4);
        UiKit.CenterAt(w, 0.5f, 0.5f);
        await Wait(0.4);
        await Shot("cark_1_bedava");

        var after = st.Clone();
        after.FreeLeft = 0;
        var r = new WheelSpinResponse { Result = ResultCode.Ok, Slice = 1, State = after };
        r.Items.Add(new ItemStack { ItemId = "cark_kilici", Count = 1 });
        if (OS.GetCmdlineUserArgs().Contains("--kareler"))
            for (int i = 0; i < 10; i++) { await Wait(0.2); await Shot($"cark_bos_{i:00}"); } // boşta dönüş ve ışıklar
        w.SetState(after);
        w.StartSpin(r);
        await Wait(1.0);
        await Shot("cark_2_donuyor");
        if (OS.GetCmdlineUserArgs().Contains("--kareler"))
            for (int i = 0; i < 18; i++) { await Wait(0.2); await Shot($"cark_don_{i:00}"); }
        else await Wait(4.0);
        await Shot("cark_3_sonuc");
        if (OS.GetCmdlineUserArgs().Contains("--kareler"))
            for (int i = 0; i < 8; i++) { await Wait(0.15); await Shot($"cark_kutlama_{i:00}"); }
    }

    /// Kutu açma ve yükseltme efekti (RevealFx), sunucusuz: sahte oyun verisiyle kare kare.
    async Task RevealShowcase()
    {
        var data = new GameData();
        data.Items.Add(new ItemDef { Id = "altin_kutu", Name = "Altın Kutu", Type = "kutu", Color = "#ffd700" });
        data.Items.Add(new ItemDef { Id = "orta_can_iksiri", Name = "Orta Can İksiri", Type = "iksir", Color = "#b01e1e" });
        data.Items.Add(new ItemDef { Id = "gulyabani_pencesi", Name = "Ghoulfang", Type = "silah", Rare = true, Attack = 30 });
        data.Items.Add(new ItemDef { Id = "suvari_kilici", Name = "Gladrix", Type = "silah", Attack = 25, Tier = "hafif" });
        var client = NetworkManager.Instance.Client;
        client.GetType().GetProperty("Data").GetSetMethod(true).Invoke(client, new object[] { data });
        var ui = GameUI.Instance;
        ui.Show(null);
        var fx = RevealFx.Instance;

        fx.PlayBox("altin_kutu");
        await Wait(0.15);
        var box = new BoxOpened { BoxId = "altin_kutu", Gold = 1250 };
        box.Items.Add(new ItemStack { ItemId = "orta_can_iksiri", Count = 10 });
        box.Items.Add(new ItemStack { ItemId = "gulyabani_pencesi", Count = 1 });
        fx.ResolveBox(box);
        await Wait(0.25);
        await Shot("kutu_1_titriyor");
        await Wait(0.45);
        await Shot("kutu_2_isik_topluyor");
        await Wait(0.5);
        await Shot("kutu_3_patlama");
        await Wait(0.9);
        await Shot("kutu_4_sonuc");
        fx.Cancel();

        foreach (var burn in new[] { false, true })
        {
            var t = fx.PlayUpgrade("suvari_kilici", burn ? 5 : 3, async () =>
            {
                await Wait(0.3);
                return new UpgradeResponse { Result = ResultCode.Ok, Success = !burn, Burned = burn, Plus = burn ? 0 : 4 };
            });
            string n = burn ? "yanma" : "basari";
            await Wait(0.2);
            await Shot($"yukselt_{n}_1_cekic_kalkik");
            await Wait(0.02);
            await Shot($"yukselt_{n}_2_vurus");
            await Wait(1.3);
            await Shot($"yukselt_{n}_3_sonuc");
            await t;
            await Wait(0.8);
            await Shot($"yukselt_{n}_4_sonuc");
            fx.Cancel();
        }
    }

    /// --skill-ikon (Yavuz isteği 17.12.2026): GM karakteriyle (60. seviye) girer. Önce bütün sınıfların skill
    /// ikonları vitrini (eski yuvarlak ikonlar / yeni şablon, 64 ve 48 px), sonra kendi sınıfının HUD'u: SC'ler
    /// okunmuş (Şifacı kendine Kutsama ve Koruma Duası da atar) buff çubuğu, bekleme göstergesi, uzun basma kutusu.
    async Task SkillIconTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        await Wait(1.0);

        // 1) Vitrin.
        var layer = new CanvasLayer { Layer = 90 };
        AddChild(layer);
        var bg = UiKit.Fill(new ColorRect { Color = new Color(0.1f, 0.11f, 0.15f) });
        layer.AddChild(bg);
        var board = UiKit.Fill(new SkillBoard());
        layer.AddChild(board);
        foreach (var mode in new[] { SkillBoard.Mode.Old, SkillBoard.Mode.New, SkillBoard.Mode.Legend })
        {
            board.Show = mode;
            board.QueueRedraw();
            await Wait(0.3);
            await Shot(mode switch { SkillBoard.Mode.Old => "ikon_once", SkillBoard.Mode.New => "ikon_sonra", _ => "ikon_aciklama" });
        }
        layer.QueueFree();
        await Wait(0.3);

        // 2) HUD: buff'lar.
        client.SendChat(ChatChannel.ChatLocal, "/ver sc 3");
        for (int i = 0; i < 30; i++)
        {
            await Wait(0.2);
            if (client.Inventory != null && client.Inventory.Items.Any(it => GameDB.Item(it.ItemId)?.Type == "sc")) break;
        }
        if (client.Inventory != null)
            foreach (var it in client.Inventory.Items.Where(it => GameDB.Item(it.ItemId)?.Type == "sc").ToList())
            {
                client.UseItem(it.Slot);
                await Wait(0.4);
            }
        var me = client.Me;
        if (client.World.Character.Class == CharacterClass.ClassPriest && me != null)
        {
            client.UseSkill("koruma_duasi", client.MyEntityId);
            await Wait(1.6);
            client.UseSkill("kutsama", client.MyEntityId);
            await Wait(1.6);
        }
        await Wait(1.0);
        await Shot("hud_buffli");

        // 3) Bekleme göstergesi: hedef gerekmeyen bir skill kullan (kendine / çevresine).
        var cd = GameDB.SkillsOf(client.World.Character.Class)
            .FirstOrDefault(sk => sk.Level <= (me?.Level ?? 1) && sk.CooldownMs >= 8000 && (sk.Target == "kendi" || sk.Area == "kendi_cevresi"));
        if (cd != null)
        {
            PlayerCombat.Instance?.UseSkill(cd);
            await Wait(1.5);
            await Shot("hud_bekleme");
        }

        // 4) Uzun basma: 1. yuvaya basılı tut.
        var c0 = hud.SlotButton(0).GetGlobalRect().GetCenter();
        Touch(5, c0, true);
        await Wait(0.8);
        await Shot("hud_uzun_basma");
        Touch(5, c0, false);
        await Wait(0.3);
    }

    /// Oyun saati (_Process delta toplamı): yazılımsal çizimde duvar saatinden yavaş akar; süre ölçen testler bunu kullanır.
    double _oyunSaati;
    public override void _Process(double delta) => _oyunSaati += delta;

    async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    /// Eşya ikonları vitrini: çanta, birkaç eşyanın detay kutusu.
    /// --binek=<kullanıcı>: mühürden bineği öğren, menü, bin, koş, yuvadan in.
    async Task MountTest(GameUI ui, GameClient client, string user)
    {
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.5);
        if (ui.Characters.Characters.Count == 0) throw new Exception("hesapta karakter yok");
        ui.EnterWorld(ui.Characters.Characters[0].Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        for (int i = 0; i < 50 && (client.Me == null || client.Mounts == null); i++) await Wait(0.1);
        await Wait(1.5);
        var hud = ui.Hud;

        // 1) Çantadaki mühürler: detay, sonra "Bineği Öğren".
        hud.Inventory.Open();
        await Wait(0.5);
        var seals = new System.Collections.Generic.List<int>();
        foreach (var st in client.Inventory.Items)
            if (GameDB.Item(st.ItemId)?.Type == "binek") seals.Add(st.Slot);
        GD.Print($"[OTO-TEST] mühür sayısı {seals.Count}, binekler önce: {string.Join(",", client.Mounts.Owned)}");
        if (seals.Count > 0)
        {
            hud.Inventory.SlotPressed(seals[0]);
            await Wait(0.5);
            await Shot("binek_muhur_detay");
            hud.Popup.Visible = false;
        }
        foreach (var s in seals) { client.UseItem(s); await Wait(0.4); }
        hud.Inventory.Close();
        await Wait(0.8);
        await Shot("binek_ogrenildi");
        GD.Print($"[OTO-TEST] binekler sonra: {string.Join(",", client.Mounts.Owned)}");
        if (client.Mounts.Owned.Count == 0) throw new Exception("binek öğrenilmedi");

        // 2) Menü ve Binek penceresi.
        hud.ToggleMenu();
        await Wait(0.5);
        await Shot("menu_binek");
        hud.ToggleMenu();
        hud.Mounts.Open();
        await Wait(0.5);
        await Shot("binek_penceresi");
        hud.Mounts.Close();

        // 3) Bin ve koş: hız ölçülür.
        string id = client.Mounts.Owned[0];
        client.ToggleMount(id);
        for (int i = 0; i < 30 && client.Mounts.Active != id; i++) await Wait(0.1);
        await Wait(1.0);
        await Shot("binekte");
        var (dRide, tRide) = await JoystickRun("binekte_kosu");
        await Wait(1.0);

        // 4) Bineği 4. yuvaya koy ve yuvadan in.
        hud.OpenActionEditor();
        await Wait(0.5);
        await Shot("yuva_binek_paleti");
        var bar = (string[])hud.ActionBar.Clone();
        bar[3] = HudScreen.MountAction(id);
        hud.BarEditor.SetBar(bar);
        hud.BarEditor.Close();
        await Wait(0.4);
        await Shot("yuvada_binek");
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Key4, PhysicalKeycode = Key.Key4, Pressed = true });
        for (int i = 0; i < 30 && client.Mounts.Active != ""; i++) await Wait(0.1);
        await Wait(1.0);
        await Shot("yuvadan_indi");
        GD.Print($"[OTO-TEST] indikten sonra binek: '{client.Mounts.Active}'");
        if (client.Mounts.Active != "") throw new Exception("yuvadan inilemedi");
        await Wait(2.5); // inince hız payı bitsin
        var (dWalk, tWalk) = await JoystickRun(null);
        float ratio = (dRide / tRide) / Mathf.Max(0.01f, dWalk / tWalk);
        GD.Print($"[OTO-TEST] binekte {dRide:0.0} m / {tRide:0.0} sn, yaya {dWalk:0.0} m / {tWalk:0.0} sn, oran {ratio:0.00}");
    }

    /// Joystick'i yukarı itip ~2 sn yürü: (yürünen mesafe, geçen süre).
    async Task<(float, float)> JoystickRun(string shot)
    {
        var lp = LocalPlayer.Instance;
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.53f);
        var q0 = lp.Position;
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++)
        {
            Drag(0, start + new Vector2(0, -win.Y * 0.03f * i), new Vector2(0, -win.Y * 0.03f));
            await Wait(0.05);
        }
        ulong t0 = Time.GetTicksMsec();
        await Wait(1.0);
        if (shot != null) await Shot(shot);
        await Wait(1.0);
        float secs = (Time.GetTicksMsec() - t0) / 1000f;
        float d = new Vector2(lp.Position.X - q0.X, lp.Position.Z - q0.Z).Length();
        Touch(0, start + new Vector2(0, -win.Y * 0.15f), false);
        return (d, secs);
    }

    async Task Showcase(GameUI ui, GameClient client, string user)
    {
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.5);
        if (ui.Characters.Characters.Count == 0) throw new Exception("hesapta karakter yok");
        ui.EnterWorld(ui.Characters.Characters[0].Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        await Wait(1.5);
        ui.Hud.Inventory.Open();
        await Wait(0.6);
        await Shot("vitrin_canta");
        foreach (var idx in new[] { 0, 3, 7 })
        {
            ui.Hud.Inventory.SlotPressed(idx);
            await Wait(0.4);
            await Shot("vitrin_detay" + idx);
        }
        ui.Hud.Popup.Visible = false;
        ui.Hud.Inventory.Close();
        ui.Hud.Stats.Open();
        await Wait(0.6);
        await Shot("vitrin_karakter");
        ui.Hud.Stats.Close();
    }

    /// Çantadaki çöp kutusu: ilk eşyayı kutuya sürükle, onay penceresinde Sil'e bas, eşya çantadan gitmeli.
    async Task DeleteTest(GameUI ui, GameClient client, string user)
    {
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.5);
        if (ui.Characters.Characters.Count == 0) throw new Exception("hesapta karakter yok");
        ui.EnterWorld(ui.Characters.Characters[0].Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        for (int i = 0; i < 50 && client.Inventory == null; i++) await Wait(0.1);
        for (int y = 0; y < 600 && WorldBuilder.YuklemeEkraniAcik; y++) await Wait(0.1);   // yükleme ekranı dokunmayı keser
        await Wait(1.5);
        var inv = client.Inventory;
        if (inv == null || inv.Items.Count == 0) throw new Exception("çantada eşya yok");
        int slot = inv.Items[0].Slot;
        string id = inv.Items[0].ItemId;
        int before = inv.Items.Count;
        ui.Hud.Inventory.Open();
        await Wait(0.6);
        await Shot("sil_1_canta");

        ItemSlot from = null, trash = null;
        foreach (var n in ItemSlot.DropTargets)
        {
            if (!n.IsVisibleInTree()) continue;
            if (n.Group == "canta" && n.Index == slot) from = n;
            if (n.Group == TrashSlot.GroupName) trash = n;
        }
        if (from == null || trash == null) throw new Exception("yuva ya da çöp kutusu bulunamadı");
        // Arayüz koordinatı → pencere pikseli (pencere tasarım çözünürlüğünden küçükse ölçeklenir).
        var k = (Vector2)DisplayServer.WindowGetSize() / GetViewport().GetVisibleRect().Size;
        Vector2 Center(Control c) => c.GetScreenTransform() * (c.Size / 2) * k;
        Vector2 a = Center(from), b = Center(trash);
        Touch(0, a, true);
        await Wait(0.5);
        for (int i = 1; i <= 10; i++)
        {
            Drag(0, a + (b - a) * i / 10f, (b - a) / 10f);
            await Wait(0.03);
        }
        await Wait(0.3);
        await Shot("sil_2_surukle");
        Touch(0, b, false);
        await Wait(0.5);
        await Shot("sil_3_onay");
        ui.PressMessageOk();
        await Wait(1.0);
        await Shot("sil_4_silindi");
        if (client.Inventory.Items.Count != before - 1 || SlotWith(client.Inventory.Items, slot) != 0)
            throw new Exception($"eşya silinmedi ({id}, yuva {slot})");
        GD.Print($"[OTO-TEST] silindi: {id} yuva {slot}");
    }

    // ------------------------------------------------------------ süs yaylaları

    async Task PlateauTour()
    {
        await Wait(3.0);
        var list = new System.Collections.Generic.List<Node3D>();
        void Find(Node n)
        {
            if (n.Name.ToString().StartsWith("Yayla") && n.GetParent()?.Name == "Yaylalar" && n is Node3D n3) list.Add(n3);
            foreach (var c in n.GetChildren()) Find(c);
        }
        Find(GetTree().Root);
        GD.Print($"[OTO-TEST] yayla sayısı: {list.Count}");
        if (list.Count == 0) throw new Exception("yayla yok");
        // Çayırlar'dan (x < 1536) iki, Kızıl Kanyon'dan (4. harita) iki yayla.
        var pick = new System.Collections.Generic.List<Node3D>();
        foreach (var y in list) if (y.GlobalPosition.X < 1536 && pick.Count < 2) pick.Add(y);
        foreach (var y in list) if (y.GlobalPosition.X >= 3 * 1536 && pick.Count < 4) pick.Add(y);
        var cam = new Camera3D { Fov = 55, Far = 600 };
        GetTree().Root.AddChild(cam);
        for (int k = 0; k < pick.Count; k++)
        {
            var t = pick[k].GlobalPosition;
            float mapX = Mathf.Floor(t.X / 1536f) * 1536f;
            var toMid = new Vector3(mapX + 512 - t.X, 0, 512 - t.Z).Normalized();
            // Oyuncunun göreceği yerden: yürünebilir bir noktadan, oyun kamerası yüksekliğinde.
            var eye = t + toMid * 90f;
            for (float d = 90f; d < 400f && !Terrain.Walkable(eye.X, eye.Z); d += 15f) eye = t + toMid * d;
            eye.Y = Terrain.Height(eye.X, eye.Z) + 14f;
            cam.GlobalPosition = eye;
            cam.MakeCurrent();
            float top = pick[k].GlobalPosition.Y + pick[k].Basis.Y.Length() * 0.6f;
            cam.LookAt(new Vector3(t.X, top, t.Z));
            await Wait(1.0);
            await Shot("yayla_" + k);
        }
        // Oyuncunun kamerasıyla: en yakın yaylaya dönük.
        cam.QueueFree();
        await Wait(0.5);
    }

    /// --kaya: Kızıl Kanyon'daki kaya oluşumlarına (RockFormations.cs) yürünebilir yerden, oyun kamerası yüksekliğinden bakar.
    async Task RockTour()
    {
        await Wait(3.0);
        // Kızıl Kanyon (4. harita); Er Meydanı da aynı temayı kullanır.
        var root = GetTree().Root.FindChild("Harita4", true, false)?.FindChild("KayaOlusumlari", false, false) as Node3D;
        if (root == null) throw new Exception("kaya oluşumu yok");
        var big = new System.Collections.Generic.List<Vector3>();
        foreach (var ch in root.GetChildren())
        {
            if (ch is not MultiMeshInstance3D mmi) continue;
            string n = mmi.Name;
            if (!(n.StartsWith("Kit_KizilKule") || n.StartsWith("Kit_KizilSivri"))) continue;
            for (int i = 0; i < mmi.Multimesh.InstanceCount; i++) big.Add(mmi.Multimesh.GetInstanceTransform(i).Origin);
        }
        GD.Print($"[OTO-TEST] büyük kaya oluşumu: {big.Count}");
        if (big.Count == 0) throw new Exception("büyük kaya yok");
        var cam = new Camera3D { Fov = 55, Far = 900 };
        GetTree().Root.AddChild(cam);
        GameUI.Instance.Hud.Visible = false;
        // Harita ortasına yakın, birbirinden uzak beş oluşum.
        float mapX = Mathf.Floor(big[0].X / 1536f) * 1536f;
        var mid = new Vector3(mapX + 512, 0, 512);
        big.Sort((a, b) => a.DistanceSquaredTo(mid).CompareTo(b.DistanceSquaredTo(mid)));
        var pick = new System.Collections.Generic.List<Vector3>();
        foreach (var b in big)
        {
            bool far = true;
            foreach (var q in pick) if (q.DistanceTo(b) < 140f) far = false;
            if (far) pick.Add(b);
            if (pick.Count >= 5) break;
        }
        for (int k = 0; k < pick.Count; k++)
        {
            var t = pick[k];
            var toMid = new Vector3(mid.X - t.X, 0, mid.Z - t.Z);
            if (toMid.LengthSquared() < 1f) toMid = new Vector3(0, 0, 1);
            toMid = toMid.Normalized().Rotated(Vector3.Up, 0.5f);
            var eye = t + toMid * 45f;
            for (float d = 45f; d < 300f && !Terrain.Walkable(eye.X, eye.Z); d += 10f) eye = t + toMid * d;
            eye.Y = Terrain.Height(eye.X, eye.Z) + 12f;
            cam.GlobalPosition = eye;
            cam.MakeCurrent();
            cam.LookAt(new Vector3(t.X, t.Y + 6f, t.Z));
            await Wait(1.0);
            await Shot("kaya_" + k);
        }
        cam.QueueFree();
        GameUI.Instance.Hud.Visible = true;
        await Wait(0.5);
    }

    // ------------------------------------------------------------ şehrin adası

    async Task IslandTour(GameUI ui)
    {
        var cam = CameraRig.Instance;
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(3.0);
        await Shot("ada_01_dogus");
        ui.Hud.Visible = false;
        float d0 = cam.Distance, p0 = cam.Pitch, y0 = cam.Yaw;
        cam.Distance = 30f; cam.Pitch = 30f;
        await Wait(1.2);
        await Shot("ada_02_sehir_genis");
        cam.Yaw = y0 + 180f;
        await Wait(1.2);
        await Shot("ada_03_sehir_genis2");
        cam.Distance = 110f; cam.Pitch = 40f; cam.Yaw = y0;
        await Wait(1.5);
        await Shot("ada_04_sehir_kus");
        cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;

        // Havadan: geçici kamera, uzak parçalar da çizilsin.
        var ada = GetTree().Root.FindChild("Ada", true, false);
        void Range(Node n, float end)
        {
            if (n is MeshInstance3D mi) mi.VisibilityRangeEnd = end;
            foreach (var ch in n.GetChildren()) Range(ch, end);
        }
        if (ada != null) Range(ada, 0f);
        var c = City();
        var air = new Camera3D { Fov = 55, Far = 3000 };
        GetTree().Root.AddChild(air);
        var views = new (Vector3 eye, Vector3 at)[]
        {
            (c + new Vector3(0, 70, 170), c + new Vector3(-20, 40, -250)),     // şehir ve arkasında dağ
            (new Vector3(512 + 650, 520, 512 + 760), new Vector3(512, 0, 470)), // adanın tamamı, güneydoğudan
            (new Vector3(512 - 700, 380, 512 - 520), new Vector3(512, 0, 560)), // kuzeybatıdan
            (c + new Vector3(-160, 45, 120), c),                               // şehir yakından, gölün üstünden
        };
        for (int k = 0; k < views.Length; k++)
        {
            air.GlobalPosition = views[k].eye;
            air.MakeCurrent();
            air.LookAt(views[k].at);
            await Wait(1.5);
            await Shot($"ada_{5 + k:00}_hava");
        }
        air.QueueFree();
        if (ada != null) Range(ada, 620f);
        await Wait(0.5);

        // Doğu kapısından çıkıp ilk canavarlara.
        ui.Hud.Visible = true;
        await WalkTo(c + new Vector3(78, 0, 0), 2f);
        await WalkTo(c + new Vector3(125, 0, -25), 3f);
        await Wait(1.5);
        await Shot("ada_09_kapi_disi");
        ui.Hud.Visible = false;
        cam.Distance = 40f; cam.Pitch = 35f; cam.Yaw = y0 + 90f;
        await Wait(1.5);
        await Shot("ada_10_canavarlar");
        cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;
        ui.Hud.Visible = true;
        ui.Hud.ToggleWorldMap();
        await Wait(1.0);
        await Shot("ada_11_buyuk_harita");
        ui.Hud.ToggleWorldMap();
        GD.Print("[OTO-TEST] ada turu tamam");
    }

    // ------------------------------------------------------------ PvP haritası turu (--pvp)

    async Task PvpTour(GameUI ui, GameClient client)
    {
        var cam = CameraRig.Instance;
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(2.0);
        await WalkTo(new Vector3(577, 0, 492), 3f); // Çayırlar'ın geçidi (haritalar.yaml), Agora'nın kuzeyinde
        var g = Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId);
        if (g == null) throw new Exception("geçit görünmüyor");
        await WalkTo(g.GlobalPosition, 3f);
        await Wait(0.5);
        float x0 = LocalPlayer.Instance.Position.X;
        client.GateTravel(7);
        for (int i = 0; i < 100 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("Savaş Ovası'na geçilemedi");
        for (int i = 0; i < 100 && Terrain.ForMap(7) == null; i++) await Wait(0.1);
        await Wait(3.0);
        var camp = LocalPlayer.Instance.Position;
        GD.Print($"[OTO-TEST] Savaş Ovası kampı: {camp}");
        await Shot("pvp_01_kamp");
        ui.Hud.Visible = false;
        float d0 = cam.Distance, p0 = cam.Pitch, y0 = cam.Yaw;
        cam.Distance = 32f; cam.Pitch = 28f;
        await Wait(1.2);
        await Shot("pvp_02_kamp_genis");
        cam.Yaw = y0 + 180f;
        await Wait(1.2);
        await Shot("pvp_03_kamp_genis2");
        cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;

        // Havadan: geçici kamera, uzak parçalar da çizilsin.
        var ada = GetTree().Root.FindChild("Harita7", true, false) ?? GetTree().Root;
        void Range(Node n, float end)
        {
            if (n is GeometryInstance3D gi) gi.VisibilityRangeEnd = end;
            foreach (var ch in n.GetChildren()) Range(ch, end);
        }
        Range(ada, 0f);
        float ox = (7 - 1) * 1536f; // haritanın başı (dünya koordinatı; haritalar.yaml → aralik)
        var c1 = new Vector3(ox + 326, 0, 147);
        var c2 = new Vector3(ox + 577, 0, 817);
        var air = new Camera3D { Fov = 55, Far = 3000 };
        GetTree().Root.AddChild(air);
        var views = new (Vector3 eye, Vector3 at)[]
        {
            (new Vector3(ox + 512 + 650, 520, 512 + 760), new Vector3(ox + 512, 0, 480)), // adanın tamamı, güneydoğudan
            (new Vector3(ox + 512 - 700, 380, 512 - 520), new Vector3(ox + 512, 0, 560)), // kuzeybatıdan
            (c1 + new Vector3(60, 45, 60), c1),                                            // birinci kamp ve surları
            (c2 + new Vector3(-60, 45, -60), c2),                                          // ikinci kamp ve surları
            (c1 + new Vector3(0, 6, 40), c1 + new Vector3(0, 3, 0)),                       // birinci kampın güney kapısı, yerden
            (new Vector3(ox + 450, 70, 659 + 120), new Vector3(ox + 450, 30, 560)),        // ortadaki göl ve çayır
        };
        for (int k = 0; k < views.Length; k++)
        {
            air.GlobalPosition = views[k].eye;
            air.MakeCurrent();
            air.LookAt(views[k].at);
            await Wait(1.5);
            await Shot($"pvp_{4 + k:00}_hava");
        }
        air.QueueFree();
        Range(ada, 620f);
        await Wait(0.5);

        // Kamptan güney kapısından ovaya yürü.
        ui.Hud.Visible = true;
        await WalkTo(new Vector3(c1.X, 0, c1.Z), 2f);
        await WalkTo(new Vector3(c1.X, 0, c1.Z + 32), 2f);
        await Wait(1.0);
        await Shot("pvp_10_kamptan_cikis");
        ui.Hud.ToggleWorldMap();
        await Wait(1.0);
        await Shot("pvp_11_buyuk_harita");
        ui.Hud.ToggleWorldMap();
        GD.Print("[OTO-TEST] pvp turu tamam");
    }

    // ------------------------------------------------------------ PvP arayüzü (--pvp-arayuz)

    /// PvP arayüzü (--pvp-arayuz, GM ile: --isim=Yavuz): Savaş Ovası'na geç, /bot ile 4'e 4 botlar, dövüş.
    /// Ekranlar: sol alt sohbette kim kimi yendi ve yanında dövüş kaydı, sol üst küçük oyuncu kutusu, seçilen
    /// düşmanın canı sayısız çubuk, sağda skill bölümünün üstünde parti listesi.
    async Task PvpHudTest(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        var hud = ui.Hud;
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(2.0);
        await WalkTo(new Vector3(577, 0, 492), 3f);
        var g = Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId);
        if (g == null) throw new Exception("geçit görünmüyor");
        await WalkTo(g.GlobalPosition, 3f);
        await Wait(0.5);
        float x0 = LocalPlayer.Instance.Position.X;
        client.GateTravel(7);
        for (int i = 0; i < 100 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("Savaş Ovası'na geçilemedi");
        for (int i = 0; i < 100 && Terrain.ForMap(7) == null; i++) await Wait(0.1);
        await Wait(2.0);
        var camp = LocalPlayer.Instance.Position;
        await WalkTo(new Vector3(camp.X, 0, camp.Z + 40), 2f); // kamptan ovaya
        await Wait(1.0);
        client.SendChat(ChatChannel.ChatLocal, "/bot");
        var my = client.World.Character.Faction;
        await Wait(1.0);
        client.SendChat(ChatChannel.ChatLocal, "Toplanın, düşman geliyor!");
        await Wait(4.0);
        await Shot("pvp_arayuz_00_botlar");
        // Botlar donsun: karşı ırk birbirini yenip dağılmadan hedef seçilebilsin.
        client.SendChat(ChatChannel.ChatLocal, "/bot");
        await Wait(1.5);
        client.SendChat(ChatChannel.ChatLocal, "/bot dur");
        await Wait(1.5);

        // Düşmana saldır, skill kullan: dövüş kaydı dolsun; botlar birbirini yensin: sohbete öldürme satırları düşsün.
        var skills = GameDB.SkillsOf(client.World.Character.Class);
        double end = Time.GetTicksMsec() / 1000.0 + 45;
        int shots = 0;
        while (Time.GetTicksMsec() / 1000.0 < end)
        {
            var foe = Nearest(EntityKind.Player, e => e.Faction != my && !e.Dead);
            if (foe != null && pc.Target != foe) { pc.Select(foe); pc.AttackButton(); }
            foreach (var sk in skills)
                if (sk.Level <= (client.Me?.Level ?? 1) && pc.CooldownLeft(sk.Id) <= 0) { pc.UseSkill(sk); break; }
            if ((client.Me?.Hp ?? 1) < (client.Me?.MaxHp ?? 1) / 3) pc.DrinkPotion(true);
            if (client.Me?.Dead ?? false) client.Revive();
            await Wait(0.8);
            // Karşı ırktan hedef seçiliyken iki kare: vuruşurken hedef kutusu, dövüş kaydı ve bekleme süreleri görünsün.
            if (shots < 2 && pc.Target is { Kind: EntityKind.Player, Dead: false }) { await Shot("pvp_arayuz_01_dovus"); shots++; }
        }
        // Seçili düşman: kutuda ve başının üstünde can sadece çubuk.
        var t = Nearest(EntityKind.Player, e => e.Faction != my && !e.Dead);
        if (t != null) pc.Select(t);
        await Wait(1.0);
        GD.Print($"[OTO-TEST] hedef: {t?.DisplayName} {t?.Hp}/{t?.MaxHp}");
        await Shot("pvp_arayuz_02_hedef");
        // Dost oyuncu seçilince de düğme çıkmaz; yalnız hedef kutusuna dokununca menü açılır.
        var dost = Nearest(EntityKind.Player, e => e.Faction == my && !e.Dead);
        if (dost != null)
        {
            pc.Select(dost);
            await Wait(0.6);
            if (hud.OyuncuMenu.Visible) throw new Exception("dost seçilince menü kendiliğinden açıldı");
            await Shot("pvp_arayuz_02_dost");
            await Tap(hud.HedefDugmesi.GetGlobalRect().GetCenter());
            await Wait(0.4);
            await Shot("pvp_arayuz_02_dost_menu");
        }

        // Parti listesi: botlar partiye giremez; görünüş için dost botlarla yerel bir parti durumu çizilir.
        var st = new PartyState { MaxMembers = 8 };
        var me = client.Me;
        st.Members.Add(new PartyMember { Name = client.World.Character.Name, Class = client.World.Character.Class, Level = me.Level,
            Hp = me.Hp, MaxHp = me.MaxHp, Mp = me.Mp, MaxMp = me.MaxMp, Leader = true, Online = true, EntityId = client.MyEntityId });
        foreach (var e in WorldView.Instance.Entities)
            if (e.Kind == EntityKind.Player && e.Faction == my && st.Members.Count < 4)
                st.Members.Add(new PartyMember { Name = e.DisplayName, Class = e.Class, Level = e.Level, Hp = e.Hp, MaxHp = e.MaxHp,
                    Mp = 700, MaxMp = 1000, Online = true, Dead = e.Dead, EntityId = e.EntityId });
        hud.PartyFrame.Set(st);
        pc.ClearTarget();
        await Wait(1.0);
        await Shot("pvp_arayuz_03_parti");
        GD.Print("[OTO-TEST] pvp arayüzü tamam");
    }

    // ------------------------------------------------------------ etkinlik duyurusu (--duyuru=...)

    /// Etkinlik duyurusu oyunu bölmez. Sunucu: ELVORAS_ETKINLIK_TEST=<kodlar> (virgüllü), _KABUL_SN=60, _SEVIYE.
    ///   pvp-sure : Savaş Ovası'nda botlarla dövüşürken Jungle (+ Canavar Dalgaları) duyurusu: kayan yazı sırası, sarı
    ///              sohbet satırı, kenar simgesi; ortada pencere yok, saldırı/yürüme sürer; simgeye dokunulmaz, 60 sn
    ///              sonra kaybolur ve başvurulmamış olur. Karakter GM olmalı (/bot, /etkinlik).
    ///   pvp-simge: aynı dövüşte simgeye dokunup "Jungle'a katıl" ile başvurur.
    ///   sohbet   : şehirde Canavar Dalgaları; sohbetteki [Katıl] ile başvurur.
    ///   seviye   : seviyesi yetmeyen oyuncu: kayan yazı ve sohbet satırı gelir, simge çıkmaz.
    async Task AnnounceTest(GameUI ui, GameClient client, string mode)
    {
        var pc = PlayerCombat.Instance;
        var hud = ui.Hud;
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(2.0);
        var events = new System.Collections.Generic.List<string>();
        bool applied = false;
        client.OnChat += m =>
        {
            if (m.Channel == ChatChannel.ChatEvent) { events.Add(m.Text); GD.Print("[OTO-TEST] duyuru: " + m.Text); }
            else if (m.Channel == ChatChannel.ChatSystem)
            {
                GD.Print("[OTO-TEST] sistem: " + m.Text);
                if (m.Text.Contains("başvurun alındı")) applied = true;
            }
        };
        double inviteAt = 0;
        client.OnEventInvite += inv => { if (inviteAt == 0) inviteAt = Time.GetTicksMsec() / 1000.0; GD.Print($"[OTO-TEST] davet (kenar simgesi): {inv.Name}, süre {(inv.AcceptUntilMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000} sn"); };

        // Ekranın ortasında açık bir şey var mı (pencere, davet, mesaj kutusu)?
        string CenterOpen()
        {
            if (ui.ModalOpen) return "mesaj kutusu";
            foreach (var n in hud.GetChildren())
                if (n is Control c && c.Visible && c is GameWindow) return c.Name;
            if (hud.PartyInvite.Visible) return "parti daveti";
            if (hud.TradeInvite.Visible) return "takas isteği";
            if (hud.Popup.Visible) return "eşya detayı";
            return null;
        }

        bool pvp = mode.StartsWith("pvp");
        Faction my = client.World.Character.Faction;
        if (pvp)
        {
            await WalkTo(new Vector3(577, 0, 492), 3f);
            var g = Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId);
            if (g == null) throw new Exception("geçit görünmüyor");
            await WalkTo(g.GlobalPosition, 3f);
            await Wait(0.5);
            float x0 = LocalPlayer.Instance.Position.X;
            client.GateTravel(7);
            for (int i = 0; i < 100 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
            if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("Savaş Ovası'na geçilemedi");
            for (int i = 0; i < 100 && Terrain.ForMap(7) == null; i++) await Wait(0.1);
            await Wait(2.0);
            var camp = LocalPlayer.Instance.Position;
            await WalkTo(new Vector3(camp.X, 0, camp.Z + 40), 2f);
            client.SendChat(ChatChannel.ChatLocal, "/bot");
            await Wait(1.5);
            // Botları dondur: dost botlar düşmanı hemen bitirmesin, dövüş (bizim saldırımız) uzun sürsün.
            client.SendChat(ChatChannel.ChatLocal, "/bot dur");
            await Wait(1.0);
        }

        // Dövüş: en yakın düşmana saldır, skill kullan, gerekirse iksir/diril. Duyuru gelene kadar ve sonra da sürer.
        var skills = GameDB.SkillsOf(client.World.Character.Class);
        int attacks = 0, hits = 0;
        client.OnWorldUpdate += u => { foreach (var ce in u.Combat) if (ce.AttackerId == client.MyEntityId && ce.Amount > 0) hits++; };
        void FightStep()
        {
            if (!pvp) return;
            var foe = Nearest(EntityKind.Player, e => e.Faction != my && !e.Dead);
            if (foe != null && pc.Target != foe) { pc.Select(foe); pc.AttackButton(); attacks++; }
            foreach (var sk in skills)
                if (sk.Level <= (client.Me?.Level ?? 1) && pc.CooldownLeft(sk.Id) <= 0) { pc.UseSkill(sk); break; }
            if ((client.Me?.Hp ?? 1) < (client.Me?.MaxHp ?? 1) / 3) pc.DrinkPotion(true);
            if (client.Me?.Dead ?? false) client.Revive();
        }

        // Dövüşe gir (ilk isabet), sonra GM komutuyla etkinliği başlat (seviye denemesinde sunucu kendi başlatır).
        if (pvp)
        {
            int h0 = hits;
            for (int i = 0; i < 60 && hits == h0; i++) { FightStep(); await Wait(0.5); }
            GD.Print($"[OTO-TEST] dövüşte: isabet {hits - h0}");
        }
        if (mode == "pvp-sure") { client.SendChat(ChatChannel.ChatLocal, "/etkinlik jungle 3"); await Wait(1.0); client.SendChat(ChatChannel.ChatLocal, "/etkinlik canavar_dalgalari 4"); }
        else if (mode == "pvp-simge") client.SendChat(ChatChannel.ChatLocal, "/etkinlik jungle 3");
        else if (mode == "sohbet") client.SendChat(ChatChannel.ChatLocal, "/etkinlik canavar_dalgalari 5");
        // Duyuru bekle.
        for (int i = 0; i < 200 && !hud.Ticker.Visible; i++) { FightStep(); await Wait(0.5); }
        if (!hud.Ticker.Visible) throw new Exception("kayan duyuru gelmedi");
        GD.Print($"[OTO-TEST] kayan yazı: '{hud.Ticker.Current}' sırada {hud.Ticker.Pending}");
        await Shot("duyuru_01_uyari_kayan_yazi");
        // Davet (başlangıç) bekle; seviye denemesinde gelmemeli.
        double until = Time.GetTicksMsec() / 1000.0 + 45;
        while (Time.GetTicksMsec() / 1000.0 < until && !events.Exists(t => t.Contains("başvur"))) { FightStep(); await Wait(0.5); }
        if (!events.Exists(t => t.Contains("başvur"))) throw new Exception("başlangıç duyurusu gelmedi");
        for (int i = 0; i < 10 && hud.EventJoin.Count == 0; i++) { FightStep(); await Wait(0.5); }
        if (pvp) for (int i = 0; i < 10 && !hud.EventJoin.Has("jungle"); i++) { FightStep(); await Wait(0.5); }
        GD.Print($"[OTO-TEST] simge sayısı: {hud.EventJoin.Count} (jungle={hud.EventJoin.Has("jungle")}), ortada açık: {CenterOpen() ?? "yok"}");
        if (pvp && !hud.EventJoin.Has("jungle")) throw new Exception("Jungle simgesi çıkmadı");

        if (mode == "seviye")
        {
            await Wait(2.0);
            await Shot("duyuru_02_seviye_yetmiyor");
            if (hud.EventJoin.Count != 0) throw new Exception("seviyesi yetmeyene simge çıkmamalı");
            GD.Print("[OTO-TEST] seviye: simge yok, duyuru var — tamam");
            return;
        }
        if (hud.EventJoin.Count == 0) throw new Exception("başvuru simgesi çıkmadı");

        // Dövüş sürerken kareler (kayıt): saldırı ve yürüme kesilmemeli, ortada pencere açılmamalı.
        if (pvp)
        {
            int hits0 = hits;
            var p0 = LocalPlayer.Instance.GlobalPosition;
            float moved = 0;
            var win = (Vector2)DisplayServer.WindowGetSize();
            for (int f = 0; f < 16; f++)
            {
                if (f < 8 || f >= 12) FightStep();
                if (f == 8)
                {
                    // Joystick ile yürü (duyuru ekrandayken): saldırıyı bırakıp sola-yukarı.
                    pc.ClearTarget();
                    var start = new Vector2(win.X * 0.15f, win.Y * 0.6f);
                    p0 = LocalPlayer.Instance.GlobalPosition;
                    Touch(1, start, true);
                    for (int k = 1; k <= 5; k++) { Drag(1, start + new Vector2(0, -win.Y * 0.03f * k), new Vector2(0, -win.Y * 0.03f)); await Wait(0.05); }
                }
                if (f == 12) { Touch(1, new Vector2(win.X * 0.15f, win.Y * 0.45f), false); moved = LocalPlayer.Instance.GlobalPosition.DistanceTo(p0); }
                if (f >= 8 && f < 12) { await Wait(0.35); await Shot($"kayit_{f:00}"); continue; }
                await Wait(0.35);
                await Shot($"kayit_{f:00}");
                var open = CenterOpen();
                if (open != null) throw new Exception("dövüşte ortada açıldı: " + open);
            }
            GD.Print($"[OTO-TEST] duyuru ekrandayken: isabet {hits - hits0}, saldırı komutu {attacks}, yürünen {moved:0.0} m, kayan yazı={hud.Ticker.Visible}, simge={hud.EventJoin.Count}");
            if (hits - hits0 == 0) throw new Exception("duyuru sırasında saldırı kesildi (isabet yok)");
            if (moved < 2) throw new Exception("duyuru sırasında joystick ile yürünemedi");
        }
        await Shot("duyuru_03_simge_ve_sohbet");

        if (mode == "pvp-sure")
        {
            // Simgeye dokunma: süre bitince sessizce kaybolmalı.
            double t0 = Time.GetTicksMsec() / 1000.0;
            while (hud.EventJoin.Count > 0 && Time.GetTicksMsec() / 1000.0 - t0 < 90) { FightStep(); await Wait(0.5); }
            GD.Print($"[OTO-TEST] simge davetten {Time.GetTicksMsec() / 1000.0 - inviteAt:0} sn sonra kayboldu (kalan {hud.EventJoin.Count})");
            if (hud.EventJoin.Count > 0) throw new Exception("simge süre bitince kaybolmadı");
            await Wait(1.0);
            await Shot("duyuru_04_sure_bitti_simge_yok");
            if (hud.EventBanner.Visible) throw new Exception("başvurmadan etkinliğe girilmiş");
            GD.Print($"[OTO-TEST] başvurulmadı: etkinlik şeridi={hud.EventBanner.Visible}, ortada açık: {CenterOpen() ?? "yok"}");
            return;
        }

        var before = LocalPlayer.Instance.Position;
        if (mode == "pvp-simge")
        {
            // Simgeye dokun → küçük kutu → "Jungle'a katıl".
            var icon = hud.EventJoin.IconRect(hud.EventJoin.IndexOf("jungle"));
            var c = icon.GetCenter();
            await Tap(c);
            for (int i = 0; i < 20 && !hud.EventJoin.BoxOpen; i++) await Wait(0.1);
            if (!hud.EventJoin.BoxOpen) throw new Exception("simgeye dokununca kutu açılmadı");
            FightStep();
            await Wait(0.3);
            await Shot("duyuru_05_simge_kutusu");
            var jb = hud.EventJoin.JoinButtonRect.GetCenter();
            await Tap(jb);
        }
        else
        {
            // Sohbetteki [Katıl]'a dokun.
            await Shot("duyuru_05_sohbet_katil");
            hud.Chat.ClickMeta("katil:" + hud.EventJoin.FirstId);
        }
        // Jungle: başvuru yazılır (eşleşme süre bitince); diğerleri: etkinlik haritasına ışınlanır.
        bool Applied() => applied || LocalPlayer.Instance.Position.DistanceTo(before) > 100;
        for (int i = 0; i < 100 && !Applied(); i++) await Wait(0.1);
        if (!Applied()) throw new Exception("başvuru yapılamadı");
        await Wait(2.5);
        await Shot("duyuru_06_basvuru_tamam");
        GD.Print($"[OTO-TEST] başvuru tamam: {before} → {LocalPlayer.Instance.Position}, simge={hud.EventJoin.Count}");
    }

    // ------------------------------------------------------------ hazır kale turu (--kale)

    /// Köprü turu (--kopru): köprüler havadan, sonra Batı köprüsünden yürüyerek karşıya geçiş.
    async Task BridgeTour(GameUI ui)
    {
        var cam = CameraRig.Instance;
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(3.0);
        void Range(Node n, float end)
        {
            if (n is GeometryInstance3D gi) gi.VisibilityRangeEnd = end;
            foreach (var ch in n.GetChildren()) Range(ch, end);
        }
        var harita = GetTree().Root.FindChild("Harita1", true, false);
        if (harita != null) Range(harita, 0f);
        ui.Hud.Visible = false;
        var air = new Camera3D { Fov = 55, Far = 3000 };
        GetTree().Root.AddChild(air);
        var data = Json.ParseString(FileAccess.GetFileAsString("res://Harita/vadi_kopru.json")).AsGodotArray();
        int n = 1;
        foreach (var v in data)
        {
            var e = v.AsGodotDictionary();
            var pa = e["a"].AsGodotArray(); var pb = e["b"].AsGodotArray();
            var a = new Vector3((float)pa[0], (float)pa[1], (float)pa[2]);
            var b = new Vector3((float)pb[0], (float)pb[1], (float)pb[2]);
            var mid = (a + b) / 2;
            var dir = (b - a); dir.Y = 0; dir = dir.Normalized();
            var side = new Vector3(-dir.Z, 0, dir.X);
            air.GlobalPosition = mid + side * 55 + Vector3.Up * 22 - dir * 10;
            air.MakeCurrent();
            air.LookAt(mid + Vector3.Down * 3);
            await Wait(1.5);
            await Shot($"kopru_{n:00}_{e["ad"].AsString().Split(' ')[0].ToLowerInvariant()}");
            if (n == 2)
            {
                air.GlobalPosition = a + dir * 3 + Vector3.Up * 2.6f;
                air.LookAt(b + Vector3.Up * 1);
                await Wait(1.2);
                await Shot($"kopru_{n:00}_ustu");
            }
            n++;
        }
        // Bütün nehir havadan.
        air.GlobalPosition = new Vector3(420, 330, 760);
        air.LookAt(new Vector3(230, 0, 640));
        await Wait(1.5);
        await Shot("kopru_10_nehir_hava");
        air.QueueFree();
        if (harita != null) Range(harita, 700f);
        ui.Hud.Visible = true;
        cam.Distance = 16f; cam.Pitch = 28f;
        await Wait(0.5);

        // Batı kapısından çık, Batı köprüsünden yürüyerek karşıya geç.
        var path = new[] { new Vector3(470, 0, 436), new Vector3(440, 0, 432), new Vector3(400, 0, 470), new Vector3(340, 0, 520),
                           new Vector3(311, 0, 537), new Vector3(296, 0, 543) };
        foreach (var p in path) await WalkTo(p, 1.5f);
        cam.Yaw = Mathf.RadToDeg(Mathf.Atan2(-(216.6f - 288.7f), -(566f - 545.3f)));
        await Wait(1.0);
        await Shot("kopru_11_basinda");
        await WalkTo(new Vector3(252, 0, 555.6f), 1.0f);
        await Wait(0.8);
        await Shot("kopru_12_ortasinda");
        await WalkTo(new Vector3(205, 0, 569), 1.0f);
        await Wait(0.8);
        var lp = LocalPlayer.Instance.GlobalPosition;
        GD.Print($"[OTO-TEST] köprü sonrası konum {lp} (x < 215 olmalı)");
        await Shot("kopru_13_karsi_kiyi");
        if (lp.X > 215) throw new Exception("köprüden karşıya geçilemedi");
    }

    async Task PlazaTour(GameUI ui)
    {
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(3.0);
        await Shot("meydan_01_dogus");
        var cam = CameraRig.Instance;
        float y0 = cam.Yaw;
        cam.Yaw = y0 + 120f;
        await Wait(1.0);
        await Shot("meydan_02_dogus_pazara");
        cam.Yaw = y0;
        void Range(Node n, float end)
        {
            if (n is GeometryInstance3D gi) gi.VisibilityRangeEnd = end;
            foreach (var ch in n.GetChildren()) Range(ch, end);
        }
        var harita = GetTree().Root.FindChild("Harita1", true, false);
        if (harita != null) Range(harita, 0f);
        ui.Hud.Visible = false;
        var city = NetworkManager.Instance.Client.Data.City;
        var b = new Vector3(city.BazaarCenter.X, 0, city.BazaarCenter.Z);
        var c = new Vector3(542, 0, 452);
        var air = new Camera3D { Fov = 55, Far = 3000 };
        GetTree().Root.AddChild(air);
        var views = new (string name, Vector3 eye, Vector3 at)[]
        {
            ("meydan_03_hava_guney", c + new Vector3(0, 120, 250), c + new Vector3(0, 0, -10)),
            ("meydan_04_kus_bakisi", b + new Vector3(0, 120, 45), b),
            ("meydan_05_pazar_guneyden", b + new Vector3(0, 16, 48), b + new Vector3(0, 0, -10)),
            ("meydan_06_pazar_kuzeybatidan", b + new Vector3(-40, 14, -36), b + new Vector3(5, 0, 5)),
            ("meydan_07_pazar_ici", b + new Vector3(-3, 2.2f, 22), b + new Vector3(-3, 1.6f, -10)),
        };
        foreach (var v in views)
        {
            air.GlobalPosition = v.eye;
            air.MakeCurrent();
            air.LookAt(v.at);
            await Wait(1.5);
            await Shot(v.name);
        }
        air.QueueFree();
        if (harita != null) Range(harita, 700f);
        ui.Hud.Visible = true;
        await Wait(0.5);
        await WalkTo(new Vector3(b.X - 4, 0, b.Z - city.BazaarDepth / 2 - 6), 1.5f);
        await WalkTo(new Vector3(b.X, 0, b.Z), 1.5f);
        cam.Yaw = y0 + 180f;
        await Wait(1.2);
        await Shot("meydan_08_pazarda_yuruyus");
        ui.Hud.ToggleWorldMap();
        await Wait(1.0);
        await Shot("meydan_09_buyuk_harita");
        ui.Hud.ToggleWorldMap();
    }

    async Task Bak(GameUI ui, string liste)
    {
        for (int i = 0; i < 200 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        ui.Hud.Visible = false;
        var cam = new Camera3D { Fov = 60, Far = 2000 };
        GetTree().Root.AddChild(cam);
        cam.MakeCurrent();
        static Vector3 V(string s)
        {
            var p = System.Array.ConvertAll(s.Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
            return new Vector3(p[0], p[1], p[2]);
        }
        foreach (var c in liste.Split(';'))
        {
            var u = c.Split(':');
            cam.GlobalPosition = V(u[0]);
            cam.LookAt(V(u[1]));
            await Wait(1.5);
            await Shot("bak");
        }
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit(0);
    }

    async Task CitadelTour(GameUI ui)
    {
        var cam = CameraRig.Instance;
        for (int i = 0; i < 100 && Terrain.ForMap(1) == null; i++) await Wait(0.1);
        await Wait(3.0);
        await Shot("kale_01_dogus");
        float d0 = cam.Distance, p0 = cam.Pitch, y0 = cam.Yaw;

        // Havadan: geçici kamera, uzak parçalar da çizilsin.
        void Range(Node n, float end)
        {
            if (n is GeometryInstance3D gi) gi.VisibilityRangeEnd = end;
            foreach (var ch in n.GetChildren()) Range(ch, end);
        }
        var harita = GetTree().Root.FindChild("Harita1", true, false);
        if (harita != null) Range(harita, 0f);
        ui.Hud.Visible = false;
        var c = new Vector3(542, 0, 452); // kalenin ortası (tools/meshy/vadi.json)
        var air = new Camera3D { Fov = 55, Far = 3000 };
        GetTree().Root.AddChild(air);
        var views = new (string name, Vector3 eye, Vector3 at)[]
        {
            ("kale_02_hava_guney", c + new Vector3(0, 120, 250), c + new Vector3(0, 0, -10)),
            ("kale_03_hava_vadi", c + new Vector3(-420, 330, 420), c + new Vector3(40, 0, -60)),
            ("kale_04_anit", c + new Vector3(-8, 22, -18), c + new Vector3(-30, 8, -70)),
            ("kale_05_agora", c + new Vector3(9, 30, 55), c + new Vector3(9, 0, 5)),   // şehrin ortasındaki pazar
            ("kale_06_guney_kapisi", c + new Vector3(-7, 9, 150), c + new Vector3(-7, 6, 100)),
            ("kale_07_meydan", c + new Vector3(30, 18, 20), c + new Vector3(-30, 4, -10)),
        };
        foreach (var v in views)
        {
            air.GlobalPosition = v.eye;
            air.MakeCurrent();
            air.LookAt(v.at);
            await Wait(1.5);
            await Shot(v.name);
        }
        air.QueueFree();
        if (harita != null) Range(harita, 700f);
        ui.Hud.Visible = true;
        cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;
        await Wait(0.5);

        // NPC'leri gez: yanına gelince başının üstünde "Aç" düğmesi.
        var route = new (string npc, Vector3[] path)[]
        {
            ("hazinedar", new[] { new Vector3(521, 0, 417) }),
            ("bankaci", new[] { new Vector3(527, 0, 415), new Vector3(531, 0, 411), new Vector3(539, 0, 399), new Vector3(547, 0, 391) }),
            ("tuccar", new[] { new Vector3(549, 0, 395), new Vector3(553, 0, 399), new Vector3(587, 0, 397), new Vector3(597, 0, 405), new Vector3(609, 0, 417), new Vector3(613, 0, 445) }),
            ("tellal", new[] { new Vector3(596, 0, 440), new Vector3(570, 0, 432), new Vector3(553, 0, 433) }), // Agora'nın kuzey girişi
            ("kahya", new[] { new Vector3(521, 0, 499), new Vector3(511, 0, 489), new Vector3(505, 0, 481), new Vector3(503, 0, 467) }),
            ("demirci", new[] { new Vector3(485, 0, 449) }),
        };
        int n = 8;
        foreach (var (npc, path) in route)
        {
            for (int k = 0; k < path.Length; k++) await WalkTo(path[k], k == path.Length - 1 ? 4.5f : 1.5f);
            // Kamera NPC'ye baksın (ileri = -Z, Yaw ile döner).
            var np = ui.Hud.NpcPrompt.Npc ?? Nearest(EntityKind.Npc, x => x.TypeId == npc);
            if (np != null)
            {
                var dv = np.GlobalPosition - LocalPlayer.Instance.GlobalPosition;
                cam.Yaw = Mathf.RadToDeg(Mathf.Atan2(-dv.X, -dv.Z)) + 25f;
            }
            await Wait(1.2);
            var shown = ui.Hud.NpcPrompt.Npc;
            GD.Print($"[OTO-TEST] {npc}: düğme {(ui.Hud.NpcPrompt.Visible ? "görünüyor" : "YOK")} ({shown?.TypeId})");
            await Shot($"kale_{n++:00}_npc_{npc}");
            if (npc == "tuccar")
            {
                // Düğmeye bas: dükkân açılmalı.
                ui.Hud.NpcPrompt.GetChild(0).GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
                await Wait(2.0);
                await Shot($"kale_{n++:00}_dugme_dukkan");
                ui.Hud.Shop.Close();
                await Wait(0.3);
            }
        }
        foreach (var p in new[] { new Vector3(503, 0, 479), new Vector3(535, 0, 551), new Vector3(535, 0, 573) }) await WalkTo(p, 1.5f);
        await Wait(1.0);
        cam.Yaw = y0 + 180f;
        await Wait(1.2);
        await Shot($"kale_{n++:00}_guney_kapisi_disi");
        cam.Yaw = y0;
        ui.Hud.ToggleWorldMap();
        await Wait(1.0);
        await Shot($"kale_{n++:00}_buyuk_harita");
        ui.Hud.ToggleWorldMap();
        GD.Print("[OTO-TEST] kale turu tamam");
    }

    // ------------------------------------------------------------ karakter vitrini (sunucusuz)

    async Task RingLineup()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(80, 40), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.48f, 0.27f) } },
        });
        Node3D Put(Node3D view, float x, float z, string ad, float radius, Color c, float h)
        {
            var n = new Node3D { Name = view.Name + "_yer" };   // oyundaki RemoteEntity gibi: halka görünümün kardeşi
            stage.AddChild(n);
            n.AddChild(view);
            n.Position = new Vector3(x, 0, z);
            var r = new SelectionRing { Name = "Halka" };
            n.AddChild(r);
            r.Setup(radius, c);
            n.AddChild(new Label3D
            {
                Text = ad, FontSize = 40, PixelSize = 0.006f, Position = new Vector3(0, h + 0.3f, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
            });
            return n;
        }
        var kurt = new MonsterView { Name = "kurt" };
        Put(kurt, -9f, 0, "Canavar", 0.7f, SelectionRing.Monster, 1.2f); kurt.Setup(new MonsterDef { Id = "boz_kurt", Scale = 0.9f });
        var dev = new MonsterView { Name = "dev" };
        Put(dev, -4.5f, 0, "Boss", 1.3f, SelectionRing.Boss, 2.6f); dev.Setup(new MonsterDef { Id = "tas_dev", Scale = 1.6f });
        var c1 = new CharacterView { Name = "dusman" };
        Put(c1, -0.5f, 0, "Düşman ırk", 0.75f, SelectionRing.Enemy, 2f); c1.Setup(CharacterClass.ClassWarrior, Faction.Second);
        var c2 = new CharacterView { Name = "parti" };
        Put(c2, 2.5f, 0, "Parti", 0.75f, SelectionRing.Party, 2f); c2.Setup(CharacterClass.ClassMage, Faction.First);
        var c3 = new CharacterView { Name = "dost" };
        Put(c3, 5.5f, 0, "Dost", 0.75f, SelectionRing.Friend, 2f); c3.Setup(CharacterClass.ClassPriest, Faction.First);
        var npc = new NpcView { Name = "npc" };
        Put(npc, 8.5f, 0, "NPC", 0.75f, SelectionRing.Npc, 2f); npc.Setup("tuccar");
        var cam = new Camera3D { Fov = 45 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 7.5f, 15f);
        cam.LookAt(stage.Position + new Vector3(0, 0.6f, 0));
        cam.MakeCurrent();
        await Wait(2.0);
        await Shot("halka_renkler");
        foreach (var r in stage.FindChildren("Halka", "", true, false)) ((SelectionRing)r).Pop();
        await Wait(0.05);
        await Shot("halka_secilince");
        await Wait(0.5);
        cam.Position = new Vector3(1.5f, 3.2f, 5.5f);
        cam.LookAt(stage.Position + new Vector3(1.5f, 0.8f, 0));
        await Wait(0.3);
        await Shot("halka_yakin");
    }

    /// Sunucusuz PvP okunabilirlik vitrini (Okunurluk.cs): ırk renkli adlar ve sınıf simgeleri (kendi ırkımız İnsan),
    /// PvP halkası ve omuzluklar, kontrol simgeleri ve kalan süre (başın üstünde ve HUD'da), hedef halkası renkleri
    /// (yakın / 14 m'den uzak sönük), element renkli hasar sayıları, kritik, iyileştirme, dirençli büyüde kalkan.
    async Task ReadabilityShowcase()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(120, 60), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.48f, 0.27f) } },
        });
        var me = Faction.First;
        var tags = new System.Collections.Generic.List<(NameTag tag, Node3D at)>();
        Node3D Char(CharacterClass cls, Faction race, string ad, float x, float z, string[] fx, int[] ms, Color? ring = null, bool dim = false, bool parti = false)
        {
            var n = new Node3D { Name = ad };
            stage.AddChild(n);
            n.Position = new Vector3(x, 0, z);
            var v = new CharacterView { Name = "View" };
            n.AddChild(v);
            v.Setup(cls, race);
            var tag = new NameTag { Name = "Tag" };
            n.AddChild(tag);
            tag.SetHeight(v.NameTagHeight);
            tag.Set(ad, parti ? Irk.PartiAdi : Irk.AdRengi(race, me));
            tag.SetOutline(Irk.AdCizgi(race, me));
            tag.SetClassIcon(Simge.Sinif(cls), race != me ? Irk.Ikinci(race) : new Color(0.9f, 0.9f, 0.9f));
            var sure = new EtkiSureleri();
            sure.Guncelle(new object(), fx, ms);
            tag.SetEffects(fx, sure);
            tag.SetEnemy(race != me);
            var pvp = new PvpIsaret { Name = "PvpIsaret", Zorla = true };
            n.AddChild(pvp);
            pvp.Setup(v, race);
            if (ring is Color rc)
            {
                var r = new SelectionRing { Name = "Halka" };
                n.AddChild(r);
                r.Setup(0.75f, rc);
                r.SetDim(dim);
            }
            return n;
        }
        Char(CharacterClass.ClassWarrior, Faction.First, "Arslan", -6f, 0, new[] { "don" }, new[] { 9400 }, SelectionRing.Friend);
        Char(CharacterClass.ClassMage, Faction.First, "Meltem", -2.5f, 1.5f, new string[0], new int[0], parti: true);
        Char(CharacterClass.ClassRogue, Faction.Second, "Sylvar", 1.5f, 0, new[] { "sersem", "yavas" }, new[] { 7800, 15200 }, SelectionRing.Enemy);
        Char(CharacterClass.ClassPriest, Faction.Second, "Elowen", 5f, 1.5f, new[] { "kok", "susturma" }, new[] { 8600, 12100 });
        Char(CharacterClass.ClassWarrior, Faction.Second, "Thalor", 9f, -13f, new[] { "kor" }, new[] { 9900 }, SelectionRing.Enemy, true);
        var mn = new Node3D { Name = "kurt" };
        stage.AddChild(mn);
        mn.Position = new Vector3(-10f, 0, -4f);
        var kurt = new MonsterView { Name = "Canavar" };
        mn.AddChild(kurt);
        kurt.Setup(new MonsterDef { Id = "boz_kurt", Scale = 1f });
        var mr = new SelectionRing { Name = "Halka" };
        mn.AddChild(mr);
        mr.Setup(0.9f, SelectionRing.Monster);

        // HUD'daki kontrol satırları (kendi karakterin ve hedefin).
        var layer = new CanvasLayer { Layer = 5 };
        stage.AddChild(layer);
        var hudSure = new EtkiSureleri();
        hudSure.Guncelle(new object(), new[] { "sersem", "yavas" }, new[] { 7800, 15200 });
        var myRow = new KontrolSatiri(60);
        layer.AddChild(myRow);
        UiKit.Corner(myRow, 0.5f, 0.92f, Vector2.Zero, new Vector2(520, 90));
        myRow.Set(new[] { "sersem", "yavas" }, hudSure);

        var cam = new Camera3D { Fov = 42 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 5.5f, 15f);
        cam.LookAt(stage.Position + new Vector3(0, 1.2f, -1f));
        cam.MakeCurrent();
        await Wait(2.0);
        await Shot("okunurluk_genel");

        // Hasar sayıları: kurdun üstüne art arda (kalabalıkta üst üste binmesin), element renkleri, kritik, iyileştirme.
        var head = mn.GlobalPosition + new Vector3(0, 1.8f, 0);
        var shield = Simge.Al("durum/direnc");
        FloatingText.Spawn(stage, 77, head, "124", Element.Alev);
        FloatingText.Spawn(stage, 77, head, "96", Element.Buz, 1f, shield);
        FloatingText.Spawn(stage, 77, head, "412!", Element.Yildirim.Lightened(0.15f), 1.6f);
        FloatingText.Spawn(stage, 77, head, "58", Colors.White);
        var head2 = stage.GlobalPosition + new Vector3(-6f, 2.4f, 0);
        FloatingText.Spawn(stage, 78, head2, "+230", new Color(0.4f, 1f, 0.45f));
        await Wait(0.2);
        cam.Position = new Vector3(-6f, 3.6f, 7.5f);
        cam.LookAt(stage.Position + new Vector3(-5f, 1.4f, -2f));
        await Wait(0.15);
        await Shot("okunurluk_hasar");
        cam.Position = new Vector3(3.2f, 2.6f, 5.2f);
        cam.LookAt(stage.Position + new Vector3(3.2f, 1.5f, 0.5f));
        await Wait(0.8);
        await Shot("okunurluk_yakin");
    }

    /// --elementler: sunucusuz; ateş/buz/yıldırım mermileri, çarpma ve durum efektleri, dirençli (sönük) çarpma,
    /// Alev Yağmuru, Meteor, Buz Kafesi ve donmuş hedefte buz kabuğu (ElementFx.cs).
    async Task ElementShowcase()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin" };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(120, 60), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.48f, 0.27f) } },
        });
        var buyucu = new Node3D { Name = "Buyucu", Position = new Vector3(-7f, 0, 1f) };
        stage.AddChild(buyucu);
        var bv = new CharacterView { Name = "View" };
        buyucu.AddChild(bv);
        bv.Setup(CharacterClass.ClassMage, Faction.First);
        buyucu.RotationDegrees = new Vector3(0, 90, 0);
        var hedefler = new System.Collections.Generic.List<(Node3D n, float boy)>();
        foreach (var (id, z) in new[] { ("boz_kurt", -3.5f), ("orman_goblini", 0f), ("gulyabani", 3.5f) })
        {
            var n = new Node3D { Name = id, Position = new Vector3(5f, 0, z) };
            stage.AddChild(n);
            var mv = new MonsterView { Name = "Canavar" };
            n.AddChild(mv);
            mv.Setup(new MonsterDef { Id = id, Scale = 1f });
            n.RotationDegrees = new Vector3(0, -90, 0);
            hedefler.Add((n, mv.Height));
        }
        var cam = new Camera3D { Fov = 45 };
        stage.AddChild(cam);
        cam.Position = new Vector3(-1f, 5.5f, 13f);
        cam.LookAt(new Vector3(-0.5f, 1.2f, 0f));
        cam.MakeCurrent();
        await Wait(1.5);

        var elems = new[] { Elem.Alev, Elem.Buz, Elem.Yildirim };
        Vector3 El() => buyucu.GlobalPosition + new Vector3(0.4f, bv.NameTagHeight * 0.7f, 0);
        void Atis(bool direnc)
        {
            bv.PlayAttack(true);
            for (int i = 0; i < 3; i++)
            {
                var (n, boy) = hedefler[i];
                ElementFx.Vurus(stage, El, n, boy, elems[i], true, direnc, false);
            }
        }
        Atis(false);
        await Wait(0.12);
        await Shot("element_mermi");
        await Wait(0.38);
        foreach (var (n, boy) in hedefler)
        {
            var mv = n.GetNode<MonsterView>("Canavar");
            mv.PlayHit();
        }
        await Wait(0.05);
        await Shot("element_carpma");
        await Wait(0.5);
        await Shot("element_durum");
        await Wait(1.6);

        // Dirençli hedef: sönük, küçük çarpma; sayının yanında kalkan.
        Atis(true);
        await Wait(0.5);
        var kalkan = Simge.Al("durum/direnc");
        for (int i = 0; i < 3; i++)
        {
            var (n, boy) = hedefler[i];
            FloatingText.Spawn(stage, (uint)(90 + i), n.GlobalPosition + Vector3.Up * (boy + 0.3f), (31 + i * 7).ToString(),
                Element.Renk(elems[i]), 1f, kalkan);
        }
        await Wait(0.05);
        await Shot("element_direnc");
        await Wait(2.0);

        // Alan büyüleri.
        cam.Position = new Vector3(0f, 9f, 15f);
        cam.LookAt(new Vector3(0f, 0.5f, -1f));
        ElementFx.Alan(stage, "alev_yagmuru", new Vector3(-4f, 0, -1f), buyucu.GlobalPosition);
        await Wait(0.7);
        await Shot("alev_yagmuru");
        await Wait(1.6);
        cam.Position = new Vector3(0f, 5f, 17f);
        cam.LookAt(new Vector3(0f, 4f, -2f));
        ElementFx.Alan(stage, "meteor", new Vector3(1f, 0, -2f), buyucu.GlobalPosition);
        await Wait(0.3);
        await Shot("meteor_dusus");
        await Wait(0.34);
        await Shot("meteor_patlama");
        await Wait(0.2);
        await Shot("meteor_patlama2");
        await Wait(0.6);
        await Shot("meteor_yanik");
        await Wait(1.6);
        cam.Position = new Vector3(0f, 9f, 15f);
        cam.LookAt(new Vector3(0f, 0.5f, -1f));
        ElementFx.Alan(stage, "buz_kafesi", new Vector3(5f, 0, 0f), buyucu.GlobalPosition);
        ElementFx.DonKabugu(hedefler[1].n, true, hedefler[1].boy);
        await Wait(0.8);
        await Shot("buz_kafesi");
        cam.Position = new Vector3(3f, 3.2f, 6.5f);
        cam.LookAt(new Vector3(5f, 1f, 0f));
        await Wait(0.3);
        await Shot("buz_kabugu");
        cam.Position = new Vector3(-7f, 6f, 9f);
        cam.LookAt(new Vector3(-7f, 0.5f, 1f));
        ElementFx.YerSarsintisi(stage, buyucu.GlobalPosition, 5f);
        ElementFx.ManaKalkani(buyucu, bv.NameTagHeight);
        await Wait(0.12);
        await Shot("yer_sarsintisi_1");
        await Wait(0.3);
        await Shot("yer_sarsintisi_2");
        GetTree().Quit();
    }

    string _dizi;

    async Task MonsterLineup(bool yeni, bool animli = false, bool dorduncu = false, bool besinci = false)
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        foreach (var old in GetTree().Root.GetChildren()) if (old.Name == "Vitrin") { GetTree().Root.RemoveChild(old); old.QueueFree(); }
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.55f, 0.32f) } },
        });
        // canavarlar.yaml'daki boyutlarıyla.
        var list = new (string id, string ad, float boyut)[]
        {
            ("yaban_domuzu", "Yaban Domuzu", 0.8f), ("boz_kurt", "Gri Kurt", 0.9f), ("suru_lideri_kurt", "Sürü Lideri", 1.3f),
            ("dev_orumcek", "Dev Örümcek", 1.0f), ("boz_ayi", "Boz Ayı", 1.3f), ("kara_ayi", "Kara Ayı", 1.4f),
            ("orman_goblini", "Orman Goblini", 0.8f), ("goblin_samani", "Goblin Şamanı", 0.85f), ("goblin_krali", "Goblin Kralı", 1.3f),
            ("tas_dev", "Taş Dev", 1.6f),
        };
        if (yeni) list = new (string id, string ad, float boyut)[]
        {
            ("bataklik_trolu", "Bataklık Trolü", 1.5f), ("trol_sefi", "Trol Şefi", 1.9f),
            ("ork_savascisi", "Ork Savaşçısı", 1.2f), ("ork_okcusu", "Ork Okçusu", 1.1f), ("ork_savas_beyi", "Ork Savaş Beyi", 1.5f),
            ("kanyon_akbabasi", "Kanyon Akbabası", 1.0f), ("harpi", "Harpi", 1.1f), ("alev_kartali", "Alev Kartalı", 1.3f),
            ("kum_akrebi", "Kum Akrebi", 1.0f), ("dev_akrep", "Dev Akrep", 1.8f), ("kara_cam_akrebi", "Kara Cam Akrebi", 1.1f),
            ("ates_semenderi", "Ateş Semenderi", 1.2f), ("yasli_semender", "Yaşlı Semender", 1.9f),
        };
        if (animli) list = new (string id, string ad, float boyut)[]
        {
            // Animasyonlu hazır modeller (Adım 3) ve karşılaştırma için kodla oynatılan iki eski model.
            ("haydut_ciragi", "Haydut Çırağı", 1.0f), ("haydut_reisi", "Haydut Reisi", 1.4f), ("gulyabani", "Hortlak", 1.2f),
            ("ocak_hortlagi", "Ocak Hortlağı", 1.1f), ("lanetli_ustabasi", "Lanetli Ustabaşı", 1.5f),
            ("sinsi_tilki", "Sinsi Tilki", 0.7f), ("kul_yarasasi", "Kül Yarasası", 0.9f), ("ejder_yavrusu", "Ejder Yavrusu", 1.3f),
            ("orman_goblini", "Orman Goblini", 0.8f),
        };
        if (dorduncu) list = new (string id, string ad, float boyut)[]
        {
            // 0.61.0: Tripo goblini, Corpulent Fiend (zombi), Mixamo Mutant (kara cam); karşılaştırma için eski goblin şamanı.
            ("orman_goblini", "Orman Goblini", 0.8f), ("goblin_samani", "Goblin Şamanı", 0.85f), ("curuk_zombi", "Çürük Zombi", 1.0f),
            ("kara_cam_muhafiz", "Kara Cam Muhafız", 2.0f), ("kara_cam_kolosu", "Kara Cam Kolosu", 3.2f),
        };
        if (besinci) list = new (string id, string ad, float boyut)[]
        {
            // 0.69.0: Yavuz'un Tripo taş golemi (dört tonu), ogresi ve kobrası; canavarlar.yaml boyutlarıyla.
            ("su_yilani", "Su Yılanı", 1.2f), ("komur_golemi", "Kömür Golemi", 1.5f), ("lav_golemi", "Lav Golemi", 1.6f),
            ("kul_devi", "Kül Devi", 1.9f), ("lav_devi", "Lav Devi", 2.2f), ("volkan_devi", "Volkan Devi", 2.2f),
        };
        if (_dizi != null)
        {
            var l = new System.Collections.Generic.List<(string, string, float)>();
            foreach (var p in _dizi.Split(','))
            {
                var q = p.Split(':');
                l.Add((q[0], q[0], float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture)));
            }
            list = l.ToArray();
            besinci = true;   // genişlik boyuta göre
        }
        var views = new System.Collections.Generic.List<MonsterView>();
        float x = -13f;
        foreach (var (id, ad, boyut) in list)
        {
            var v = new MonsterView { Name = id };
            stage.AddChild(v);
            v.Setup(new MonsterDef { Id = id, Scale = boyut });
            float w = _dizi != null ? 0.8f + boyut * 1.9f : besinci ? (id == "su_yilani" ? 2.2f : 3.2f + boyut * 1.2f) : id == "kara_cam_kolosu" ? 5.5f : id == "kara_cam_muhafiz" ? 3.6f : id == "tas_dev" ? 3.4f : id == "dev_orumcek" ? 2.4f : id is "trol_sefi" or "dev_akrep" ? 3.6f : 2.2f;
            x += w / 2;
            v.Position = new Vector3(x, 0, 0);
            x += w / 2 + 0.4f;
            v.AddChild(new Label3D
            {
                Text = ad, FontSize = 40, PixelSize = 0.006f, Position = new Vector3(0, v.Height + 0.3f, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
            });
            views.Add(v);
        }
        var chests = new[] { (false, false, "Sandık"), (true, false, "Senin sandığın"), (true, true, "Nadir sandık") };
        for (int i = 0; i < chests.Length && _dizi == null; i++)
        {
            var c = new ChestView { Name = "Sandik" + i };
            stage.AddChild(c);
            c.Setup(chests[i].Item1, chests[i].Item2);
            c.Position = new Vector3(-3f + i * 3f, 0, 4.5f);
            c.RotationDegrees = new Vector3(0, -15 + i * 15, 0);
        }
        float mid = (x - 0.4f - 13f) / 2f;   // dizinin ortası
        foreach (var v in views) v.Position -= new Vector3(mid, 0, 0);
        var cam = new Camera3D { Fov = 45 };
        stage.AddChild(cam);
        float camZ = Mathf.Max(19f, (x + 13f) * 0.75f);   // dizi uzunsa kamera geri çekilir
        if (_dizi != null) camZ = Mathf.Max(8f, (x + 13f) * 0.72f);   // elle verilen dizi kadraja dolsun
        cam.Position = new Vector3(0, 4.5f, camZ);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        await Shot("canavarlar_durma");

        foreach (var v in views) v.DemoWalk = true;
        await Wait(0.9);
        await Shot("canavarlar_yurume");
        foreach (var v in views) v.DemoWalk = false;
        await Wait(0.5);
        foreach (var v in views) v.PlayAttack();
        await Wait(0.33);
        await Shot("canavarlar_saldiri");
        await Wait(0.6);
        foreach (var v in views) v.PlayHit();
        await Wait(0.12);
        await Shot("canavarlar_darbe");
        await Wait(0.5);

        // Yakın planlar.
        var yakin = _dizi != null ? System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.Select(list, e => e.id), 4)) : besinci ? new[] { "su_yilani", "komur_golemi", "lav_golemi", "kul_devi" } : dorduncu ? new[] { "orman_goblini", "curuk_zombi", "kara_cam_muhafiz" } : animli ? new[] { "haydut_reisi", "gulyabani", "lanetli_ustabasi", "sinsi_tilki", "kul_yarasasi", "ejder_yavrusu" } : yeni
            ? new[] { "bataklik_trolu", "ork_savascisi", "ork_okcusu", "harpi", "alev_kartali", "kara_cam_akrebi", "ates_semenderi" }
            : new[] { "boz_kurt", "dev_orumcek", "orman_goblini", "tas_dev" };
        foreach (var id in yakin)
        {
            var v = views.Find(m => m.Name == id);
            var p = v.GlobalPosition;
            cam.GlobalPosition = p + new Vector3(0.8f, v.Height * 0.8f + 0.4f, 2.2f + v.Height * 1.2f);
            cam.LookAt(p + new Vector3(0, v.Height * 0.5f, 0));
            await Wait(0.4);
            await Shot("yakin_" + id);
        }
        if (_dizi == null)
        {
            cam.Position = new Vector3(0, 3.0f, 9.5f);
            cam.LookAt(stage.Position + new Vector3(0, 0.3f, 4.5f));
            await Wait(0.4);
            await Shot("sandiklar");
        }

        cam.Position = new Vector3(0, 4.5f, camZ);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        foreach (var v in views) v.SetDead(true);
        await Wait(0.25);
        await Shot("canavarlar_olurken");
        await Wait(0.45);
        await Shot("canavarlar_devrilirken");
        await Wait(1.7);   // en uzun ölüm klibi 2,2 sn
        await Shot("canavarlar_olu");
        GetTree().Quit();
    }

    /// --binekler: binekli karakterler (sunucusuz vitrin).
    async Task MountLineup()
    {
        FxOmur.DevSinirsiz = true;   // sahne oyuncudan uzakta kurulur
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        foreach (var old in GetTree().Root.GetChildren()) if (old.Name == "Vitrin") { GetTree().Root.RemoveChild(old); old.QueueFree(); }
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(400, 40), Material = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.55f, 0.32f) } },
            Position = new Vector3(150, 0, 0),
        });
        var riders = new[] { (CharacterClass.ClassWarrior, Faction.First, "at"), (CharacterClass.ClassMage, Faction.Second, "kartal"),
                             (CharacterClass.ClassRogue, Faction.Second, "at"), (CharacterClass.ClassPriest, Faction.First, "kartal") };
        var veri = new Mmo.Net.Proto.GameData();
        veri.Items.Add(new Mmo.Net.Proto.ItemDef { Id = "deneme_yayi", Type = "silah", WeaponKind = "yay", Model = "yay_valor", Color = "#d4a017" });
        veri.Items.Add(new Mmo.Net.Proto.ItemDef { Id = "deneme_topuzu", Type = "silah", WeaponKind = "topuz", Model = "topuz", Color = "#d4a017" });
        GameDB.Onizleme = veri;
        var views = new System.Collections.Generic.List<CharacterView>();
        for (int i = 0; i < riders.Length; i++)
        {
            var (cls, race, mount) = riders[i];
            var v = new CharacterView { Name = $"{cls}_{race}_{mount}" };
            stage.AddChild(v);
            v.Position = new Vector3(-6f + i * 4f, 0, 0);
            v.Setup(cls, race);
            v.SetWeapon(new[] { "", "", "deneme_yayi", "deneme_topuzu" }[i]);
            v.SetMount(mount);
            views.Add(v);
        }
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 3.2f, 14f);
        cam.LookAt(stage.Position + new Vector3(0, 1.4f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        GD.Print($"[OTO-TEST] binek yuksekligi {views[0].MountLift:0.00} {views[1].MountLift:0.00}");
        await Shot("binekler_durma");
        cam.Position = new Vector3(-6f + 2.6f, 2.4f, 3.2f);
        cam.LookAt(stage.Position + new Vector3(-6f, 1.7f, 0));
        await Shot("binek_yakin_at");
        cam.Position = new Vector3(-2f + 2.8f, 2.6f, 3.6f);
        cam.LookAt(stage.Position + new Vector3(-2f, 1.8f, 0));
        await Shot("binek_yakin_kartal");

        // Yürüme (2 m/sn) ve dörtnala (9,6 m/sn): sağa doğru, kamera yandan izler.
        foreach (var (speed, name) in new[] { (2f, "yurume"), (9.6f, "dortnala") })
        {
            foreach (var v in views) v.RotationDegrees = new Vector3(0, 90, 0);
            for (int f = 0; f < 90; f++)
            {
                float dt = (float)GetProcessDeltaTime();
                foreach (var v in views) v.Position += new Vector3(speed * Mathf.Max(dt, 0.016f), 0, 0);
                var mid = (views[0].Position + views[3].Position) / 2;
                cam.Position = mid + new Vector3(0, 3.2f, 14f);
                cam.LookAt(stage.ToGlobal(mid + new Vector3(0, 1.4f, 0)));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (f == 60) await Shot($"binekler_{name}");
            }
        }
        // Arkadan (oyuncunun kamerası gibi).
        var last = views[0].Position;
        for (int f = 0; f < 40; f++)
        {
            float dt = (float)GetProcessDeltaTime();
            foreach (var v in views) v.Position += new Vector3(9.6f * Mathf.Max(dt, 0.016f), 0, 0);
            cam.Position = views[0].Position + new Vector3(-7f, 3.5f, 0);
            cam.LookAt(stage.ToGlobal(views[0].Position + new Vector3(0, 1.8f, 0)));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        await Shot("binek_arkadan");
        // Dörtnalda yakından: her binici önden-yandan ve arkadan (dizgin eli, eğilme, silahın yeri, toz).
        for (int i = 0; i < views.Count; i++)
            foreach (var (yer, ad) in new[] { (new Vector3(2.6f, 2.5f, 3.4f), "on"), (new Vector3(-3.4f, 2.6f, -2.6f), "arka") })
            {
                for (int f = 0; f < 25; f++)
                {
                    float dt = (float)GetProcessDeltaTime();
                    foreach (var v in views) v.Position += new Vector3(9.6f * Mathf.Max(dt, 0.016f), 0, 0);
                    cam.Position = views[i].Position + yer;
                    cam.LookAt(stage.ToGlobal(views[i].Position + new Vector3(0, 1.7f, 0)));
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                await Shot($"dortnala_{i}_{ad}");
            }
        foreach (var v in views) v.SetMount(null);
        await Wait(0.5);
        await Shot("binekten_indi");
        cam.Position = views[0].Position + new Vector3(4.5f, 2.6f, 3f);
        cam.LookAt(stage.ToGlobal(views[0].Position + new Vector3(0, 1.2f, 0)));
        views[0].SetMount("at");
        await Wait(0.25);
        await Shot("binis_efekti");
        GetTree().Quit();
    }

    async Task CharacterLineup()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        foreach (var old in GetTree().Root.GetChildren()) if (old.Name == "Vitrin") { GetTree().Root.RemoveChild(old); old.QueueFree(); }
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.55f, 0.32f) } },
            Position = new Vector3(0, 0, -2),
        });

        var classes = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        var views = new System.Collections.Generic.List<CharacterView>();
        int i = 0;
        foreach (var race in new[] { Faction.First, Faction.Second })
        {
            foreach (var cls in classes)
            {
                var v = new CharacterView { Name = $"{cls}_{race}" };
                stage.AddChild(v);
                v.Position = new Vector3(-7f + i * 2f, 0, 0);
                v.Setup(cls, race);
                var tag = new Label3D
                {
                    Text = $"{GameTexts.ClassName(cls)}\n{GameTexts.FactionName(race)}",
                    FontSize = 40, PixelSize = 0.006f, Position = new Vector3(0, v.NameTagHeight, 0),
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
                };
                v.AddChild(tag);
                views.Add(v);
                i++;
            }
        }
        // Arkada geçit (Meshy modeli varsa o görünür).
        var gate = new GateView { Name = "Gecit" };
        stage.AddChild(gate);
        gate.Position = new Vector3(0, 0, -7f);
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 2.6f, 15f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        foreach (var v in views)
        {
            var ear = v.FindChild("Sag", true, false) as Node3D;
            var sk = v.FindChild("Skeleton3D", true, false) as Skeleton3D;
            if (ear != null && sk != null)
                GD.Print($"[OTO-TEST] kulak {v.Name}: {ear.GlobalPosition - v.GlobalPosition} bas={(sk.GlobalTransform * sk.GetBoneGlobalPose(sk.FindBone("Head"))).Origin - v.GlobalPosition} gorunur={ear.IsVisibleInTree()}");
        }
        await Shot("karakterler_durma");

        foreach (var v in views) v.PlayAttack(false);
        await Wait(0.35);
        await Shot("karakterler_saldiri");
        await Wait(1.2);
        foreach (var v in views) v.PlayAttack(true);
        await Wait(0.55);
        await Shot("karakterler_buyu");

        // Yakın plan: elf ve insan başları (kulaklar).
        cam.Position = new Vector3(-6f, 2.0f, 3.2f);
        cam.LookAt(stage.Position + new Vector3(-6f, 1.6f, 0));
        await Wait(1.4);
        await Shot("yakin_savasci");
        cam.Position = new Vector3(2.0f, 1.9f, 3.0f);
        cam.LookAt(stage.Position + new Vector3(2.0f, 1.5f, 0));
        await Shot("yakin_elf_savasci");
        cam.Position = new Vector3(4.0f, 2.1f, 4.0f);
        cam.LookAt(stage.Position + new Vector3(4.0f, 1.3f, 0));
        await Shot("yakin_elf_cevik");
        cam.Position = new Vector3(5.0f, 2.0f, 3.6f);
        cam.LookAt(stage.Position + new Vector3(5.0f, 1.4f, 0));
        await Shot("yakin_elf_buyucu_saglikci");
        cam.Position = new Vector3(-3.0f, 2.0f, 3.6f);
        cam.LookAt(stage.Position + new Vector3(-3.0f, 1.4f, 0));
        await Shot("yakin_insan_buyucu_saglikci");

        cam.Position = new Vector3(0, 2.6f, 15f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        foreach (var v in views) v.SetDead(true);
        await Wait(1.6);
        await Shot("karakterler_olum");
        foreach (var v in views) v.SetDead(false);

        // Yürüme: sağa doğru kaydır.
        for (int f = 0; f < 40; f++)
        {
            foreach (var v in views) { v.RotationDegrees = new Vector3(0, 90, 0); v.Position += new Vector3(0.05f, 0, 0); }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        await Shot("karakterler_yurume");
    }

    /// --giyim-soket: sunucusuz; 8 karakterde giyilen eşya soketlerine renkli deneme işaretleri takar (kask, küpeler,
    /// kolye, zırh, eldivenler, yüzükler, kemer, çizmeler) ve önden, yandan, yakından çeker. İşaretler yalnız bu
    /// testte var; oyunda eşyanın Giyim/<model>.glb modeli takılır.
    async Task GearSocketLineup()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.4f, 0.36f) } },
            Position = new Vector3(0, 0, -2),
        });
        PackedScene Marker(Mesh mesh, Color c, Vector3 at, Vector3 rotDeg = default)
        {
            var root = new Node3D { Name = "Isaret" };
            var mi = new MeshInstance3D
            {
                Name = "Mesh", Mesh = mesh, Position = at, RotationDegrees = rotDeg,
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = c, Transparency = c.A < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = c.A >= 1,
                },
            };
            root.AddChild(mi);
            mi.Owner = root;
            var ps = new PackedScene();
            ps.Pack(root);
            root.Free();
            return ps;
        }
        var gold = new Color(1f, 0.82f, 0.2f);
        var markers = new (EquipSlot slot, PackedScene scene)[]
        {
            (EquipSlot.EquipHelmet, Marker(new SphereMesh { Radius = 0.13f, Height = 0.2f }, new Color(0.3f, 0.6f, 1f, 0.45f), new Vector3(0, 0.05f, 0))),
            (EquipSlot.EquipEarring1, Marker(new SphereMesh { Radius = 0.018f, Height = 0.036f }, gold, Vector3.Zero)),
            (EquipSlot.EquipEarring2, Marker(new SphereMesh { Radius = 0.018f, Height = 0.036f }, gold, Vector3.Zero)),
            (EquipSlot.EquipNecklace, Marker(new TorusMesh { InnerRadius = 0.075f, OuterRadius = 0.09f }, new Color(0.9f, 0.3f, 1f), Vector3.Zero, new Vector3(-25, 0, 0))),
            (EquipSlot.EquipArmor, Marker(new BoxMesh { Size = new Vector3(0.36f, 0.32f, 0.22f) }, new Color(1f, 0.35f, 0.25f, 0.4f), Vector3.Zero)),
            (EquipSlot.EquipGloves, Marker(new SphereMesh { Radius = 0.06f, Height = 0.12f }, new Color(0.3f, 1f, 0.4f, 0.55f), Vector3.Zero)),
            (EquipSlot.EquipRing1, Marker(new TorusMesh { InnerRadius = 0.012f, OuterRadius = 0.02f }, gold, Vector3.Zero, new Vector3(0, 0, 90))),
            (EquipSlot.EquipRing2, Marker(new TorusMesh { InnerRadius = 0.012f, OuterRadius = 0.02f }, gold, Vector3.Zero, new Vector3(0, 0, 90))),
            (EquipSlot.EquipBelt, Marker(new TorusMesh { InnerRadius = 0.15f, OuterRadius = 0.17f }, new Color(0.75f, 0.45f, 0.2f), Vector3.Zero)),
            (EquipSlot.EquipBoots, Marker(new BoxMesh { Size = new Vector3(0.11f, 0.12f, 0.26f) }, new Color(0.2f, 0.9f, 1f, 0.5f), new Vector3(0, 0.06f, -0.04f))),
        };
        var classes = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        var views = new System.Collections.Generic.List<CharacterView>();
        int i = 0;
        foreach (var race in new[] { Faction.First, Faction.Second })
            foreach (var cls in classes)
            {
                var v = new CharacterView { Name = $"{cls}_{race}" };
                stage.AddChild(v);
                v.Position = new Vector3(-7f + i * 2f, 0, 0);
                v.Setup(cls, race);
                foreach (var (slot, scene) in markers) v.DevAttachGear(slot, scene);
                foreach (var (name, bone, xf) in v.DebugSockets()) GD.Print($"[OTO-TEST] soket {v.Name} {name} kemik={bone} yer={xf.Origin}");
                views.Add(v);
                i++;
            }
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 2.2f, 15f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        // Karakter kameraya (+Z) bakar: önde olan soketin z'si artı, sağ taraftakinin x'i eksi olmalı.
        foreach (var v in views)
            foreach (var c in v.FindChildren("Giyim_*", "BoneAttachment3D", true, false))
                if (c is Node3D n && n.GetChildCount() > 0 && n.GetChild(0) is Node3D m)
                    GD.Print($"[OTO-TEST] dünya {v.Name} {n.Name}: {m.GlobalPosition - v.GlobalPosition}");
        await Shot("giyim_soket_onden");
        foreach (var v in views) v.PlayAttack(false);
        await Wait(0.35);
        await Shot("giyim_soket_saldiri");
        await Wait(1.5);
        // Yakın: üç karakter önden ve yandan (yan çekimde karakter döner, komşular kadraja girmesin).
        foreach (var (idx, name) in new[] { (0, "savasci_insan"), (6, "buyucu_elf"), (3, "saglikci_insan") })
        {
            var v = views[idx];
            float x = v.Position.X;
            cam.Position = new Vector3(x, 1.3f, 2.6f);
            cam.LookAt(stage.Position + new Vector3(x, 1.0f, 0));
            await Wait(0.5);
            await Shot("giyim_soket_yakin_" + name);
            v.RotationDegrees = new Vector3(0, 90, 0);
            await Wait(0.3);
            await Shot("giyim_soket_yan_" + name);
            v.RotationDegrees = Vector3.Zero;
        }
        GetTree().Quit();
    }

    /// --giyim-vitrin=[sinif:cevik|buyucu|saglikci,]kask:m,zirh:m,eldiven:m,cizme:m: sunucusuz; Giyim/<m>.glb modellerini
    /// sınıfın (varsayılan Savaşçı) insan ve elfine giydirir (yanlarında çıplak hâlleri), önden, yakından (ön/yan/arka), saldırıda ve yürürken çeker.
    async Task GearSetLineup(string spec)
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var slotOf = new System.Collections.Generic.Dictionary<string, EquipSlot>
        {
            { "kask", EquipSlot.EquipHelmet }, { "zirh", EquipSlot.EquipArmor },
            { "eldiven", EquipSlot.EquipGloves }, { "cizme", EquipSlot.EquipBoots },
        };
        var set = new System.Collections.Generic.List<(EquipSlot, string, PackedScene)>();
        var cls = CharacterClass.ClassWarrior;
        string clsTag = "savasci";
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split(':');
            if (kv[0] == "sinif")
            {
                clsTag = kv[1];
                cls = kv[1] switch
                {
                    "cevik" => CharacterClass.ClassRogue, "buyucu" => CharacterClass.ClassMage,
                    "saglikci" => CharacterClass.ClassPriest, _ => CharacterClass.ClassWarrior,
                };
                continue;
            }
            var ps = GD.Load<PackedScene>(CharacterView.GearDir + kv[1] + ".glb");
            GD.Print($"[OTO-TEST] giyim {kv[0]} {kv[1]} {(ps != null ? "yüklendi" : "YOK")}");
            set.Add((slotOf[kv[0]], kv[1], ps)); // ortak model yoksa sınıf/ırk modeli ya da yalnız "takılı" kaydı
        }
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.4f, 0.36f) } },
            Position = new Vector3(0, 0, -2),
        });
        var views = new System.Collections.Generic.List<CharacterView>();
        int i = 0;
        foreach (var race in new[] { Faction.First, Faction.Second })
            foreach (var dressed in new[] { false, true })
            {
                var v = new CharacterView { Name = $"{clsTag}_{race}_{(dressed ? "giyik" : "ciplak")}" };
                stage.AddChild(v);
                v.Position = new Vector3(-3f + i * 2f, 0, 0);
                v.Setup(cls, race);
                if (dressed) foreach (var (slot, model, ps) in set) v.DevAttachGear(slot, v.LoadGear(model) ?? ps, model);
                views.Add(v);
                i++;
            }
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 1.6f, 8.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        await Shot("giyim_dizi");
        foreach (var idx in new[] { 1, 3 })
        {
            var v = views[idx];
            float x = v.Position.X;
            cam.Position = new Vector3(x, 1.25f, 2.9f);
            cam.LookAt(stage.Position + new Vector3(x, 0.95f, 0));
            foreach (var (deg, tag) in new[] { (0, "a"), (90, "b"), (180, "c"), (270, "d") })
            {
                v.RotationDegrees = new Vector3(0, deg, 0);
                await Wait(0.4);
                await Shot($"giyim_{v.Name}_{tag}");
            }
            v.RotationDegrees = new Vector3(0, 35, 0);
            cam.Position = new Vector3(x, 1.75f, 1.1f);
            cam.LookAt(stage.Position + new Vector3(x, 1.62f, 0));
            await Wait(0.3);
            await Shot($"giyim_{v.Name}_bas");
            v.RotationDegrees = Vector3.Zero;
        }
        cam.Position = new Vector3(0, 1.6f, 8.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        foreach (var v in views) v.PlayAttack(false);
        await Wait(0.35);
        await Shot("giyim_saldiri");
        await Wait(1.2);
        GetTree().Quit();
    }

    /// --yaylar: Okçu yolunun yayları, iki ırkın Çevik'inin elinde (durma, saldırı, yakın).
    async Task BowLineup()
    {
        var R = CharacterClass.ClassRogue;
        // 0.132.5: yer tutucunun yerine gelen 13 Tripo yayı (iki sıra, durma/saldırı/yakın).
        var H = Faction.First; var E = Faction.Second;
        await WeaponLineup(new (CharacterClass, Faction, string, string, string)[]
        {
            (R, H, "yay_egitim", "#b0b0b0", "Twigbow"), (R, E, "yay_avci", "#e0e0f0", "Huntbow"),
            (R, H, "yay_gumus", "#d0d4dc", "Ashbow"), (R, E, "yay_mithril", "#8fd0e0", "Hawkstring"),
            (R, H, "yay_runlu", "#6a8ae0", "Galebow"), (R, E, "yay_yildiz", "#b0c8ff", "Starshot"),
            (R, H, "yay_goksel", "#f0e890", "Skypiercer"),
        }, "yay1_", false);
        await WeaponLineup(new (CharacterClass, Faction, string, string, string)[]
        {
            (R, E, "yay_haydut", "#4a7ad0", "Thornshot"), (R, H, "yay_gulyabani", "#6b8e23", "Gravestring"),
            (R, E, "yay_gece", "#20203a", "Duskwing"), (R, H, "yay_akrep", "#4a7ad0", "Venomarc"),
            (R, E, "yay_kara_cam", "#4a7ad0", "Obsidarc"), (R, H, "yay_cark", "#b45aff", "Fortune Bow"),
            (R, E, "yay_yer_tutucu", "#b0b0b0", "Yer tutucu (kıyas)"),
        }, "yay2_", false);
    }

    /// --tripo-silahlar: 0.154.0'da gelen 30 Tripo silahı (kılıç, hançer, asa, Zekâ topuzu, gürz; sıra 0-4) ve 0.156.0'da gelen
    /// 21 kutu/boss/çark unique silahı (kılıç, hançer, asa, topuz + gürz; sıra 5-8). --sira=0..8: yalnız o sıra.
    async Task TripoWeaponLineup()
    {
        var W = CharacterClass.ClassWarrior; var R = CharacterClass.ClassRogue; var M = CharacterClass.ClassMage; var P = CharacterClass.ClassPriest;
        var H = Faction.First; var E = Faction.Second;
        var rows = new (string prefix, (CharacterClass, Faction, string, string, string)[] list)[]
        {
            ("tripo_kilic_", new (CharacterClass, Faction, string, string, string)[]
            {
                (W, H, "kilic_reis", "#4a7ad0", "Outrider"),
                (W, E, "kilic_gumus", "#d0d4dc", "Falcora"),
                (W, H, "kilic_kertenkele", "#4a7ad0", "Scalebiter"),
                (W, E, "kilic_mithril", "#8fd0e0", "Rapcore"),
                (W, H, "kilic_yildiz", "#b0c8ff", "Stormrend"),
            }),
            ("tripo_hancer_", new (CharacterClass, Faction, string, string, string)[]
            {
                (R, H, "hancer_keskin", "#e0e0f0", "Krisk"),
                (R, E, "hancer_gulyabani", "#6b8e23", "Ghoulfang"),
                (R, H, "hancer_gumus", "#d0d4dc", "Jamdar"),
                (R, E, "hancer_runlu", "#6a8ae0", "Cleavor"),
                (R, H, "hancer_yildiz", "#b0c8ff", "Miraje"),
            }),
            ("tripo_asa_", new (CharacterClass, Faction, string, string, string)[]
            {
                (M, H, "asa_gumus", "#d0d4dc", "Starcaller"),
                (M, E, "asa_mithril", "#8fd0e0", "Lycanis"),
                (M, H, "asa_totem", "#4a7ad0", "Totemfire"),
                (M, E, "asa_runlu", "#6a8ae0", "Salamar"),
                (M, H, "asa_yildiz", "#b0c8ff", "Elixion"),
                (M, E, "asa_ruh_atesi", "#4a7ad0", "Soulpyre"),
            }),
            ("tripo_topuz_", new (CharacterClass, Faction, string, string, string)[]
            {
                (P, H, "topuz_egitim", "#b0b0b0", "Cudgel"),
                (P, E, "topuz_kutsal", "#ffe08a", "Tusk"),
                (P, H, "topuz_dal", "#4a7ad0", "Barkmaul"),
                (P, E, "topuz_gumus", "#d0d4dc", "Lobran"),
                (P, H, "topuz_runlu", "#6a8ae0", "Totarion"),
                (P, E, "topuz_yildiz", "#b0c8ff", "Ironpact"),
                (P, H, "topuz_goksel", "#f0e890", "Hellcrush"),
                (P, E, "topuz_kor_isigi", "#4a7ad0", "Cinderlight"),
            }),
            ("tripo_gurz_", new (CharacterClass, Faction, string, string, string)[]
            {
                (P, H, "gurz_tunc", "#ffe08a", "Bruxor"),
                (P, E, "gurz_demir", "#d0d4dc", "Crushel"),
                (P, H, "gurz_trol", "#4a7ad0", "Grimmaul"),
                (P, E, "gurz_runlu", "#6a8ae0", "Thundrax"),
                (P, H, "gurz_yildiz", "#b0c8ff", "Ragnor"),
                (P, E, "gurz_goksel", "#f0e890", "Doomcrest"),
            }),
            ("unique_kilic_", new (CharacterClass, Faction, string, string, string)[]
            {
                (W, H, "kilic_safir", "#3a8dff", "Sapphire Edge"),
                (W, E, "kilic_yakut", "#e8202a", "Ruby Drake"),
                (W, H, "kilic_gul", "#ff5ab4", "Rosethorn"),
                (W, E, "kilic_firtina", "#6a0820", "Crimson Storm"),
                (W, H, "kilic_cark", "#b45aff", "Fortune Blade"),
            }),
            ("unique_hancer_", new (CharacterClass, Faction, string, string, string)[]
            {
                (R, H, "hancer_zumrut", "#2ed06a", "Emerald Fang"),
                (R, E, "hancer_gece_gulu", "#ff5ab4", "Nightrose"),
                (R, H, "hancer_buz_kesen", "#3a8dff", "Frostbite"),
                (R, E, "hancer_kan", "#6a0820", "Bloodclaw"),
                (R, H, "hancer_cark", "#b45aff", "Fortune Fang"),
            }),
            ("unique_asa_", new (CharacterClass, Faction, string, string, string)[]
            {
                (M, H, "asa_gul", "#ff5ab4", "Rose Crystal"),
                (M, E, "asa_buzul", "#3a8dff", "Glacius"),
                (M, H, "asa_alev", "#e8202a", "Flamecaller"),
                (M, E, "asa_zumrut", "#2ed06a", "Emerald Star"),
                (M, H, "asa_cark", "#b45aff", "Fortune Staff"),
            }),
            ("unique_topuz_", new (CharacterClass, Faction, string, string, string)[]
            {
                (P, H, "topuz_yaprak", "#2ed06a", "Verdant"),
                (P, E, "topuz_gul", "#ff5ab4", "Roselight"),
                (P, H, "topuz_gok", "#3a8dff", "Skyhammer"),
                (P, E, "topuz_bordo", "#6a0820", "Crimson Saint"),
                (P, H, "topuz_cark", "#b45aff", "Fortune Scepter"),
                (P, E, "gurz_cark", "#b45aff", "Fortune Mace"),
            }),
        };
        string only = OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--sira="))?.Substring(7);
        for (int i = 0; i < rows.Length; i++)
            if (only == null || only == i.ToString()) await WeaponLineup(rows[i].list, rows[i].prefix, false);
    }

    /// --yeni-silahlar: Aralık 2026'da gelen kendi renkli Meshy silahları, her biri onu kullanan sınıfın elinde
    /// (8'erli üç sıra: durma, saldırı, yakın).
    async Task NewWeaponLineup()
    {
        var W = CharacterClass.ClassWarrior; var R = CharacterClass.ClassRogue; var M = CharacterClass.ClassMage; var P = CharacterClass.ClassPriest;
        var H = Faction.First; var E = Faction.Second;
        var sets = new[]
        {
            new (CharacterClass, Faction, string, string, string)[]
            {
                (W, H, "kilic_celik", "#c8c8d0", "Shortblade"), (W, E, "pala", "#4a7ad0", "Gorehew"),
                (W, H, "balta_demir", "#c08030", "Gigaxe"), (W, E, "kilic_sovalye", "#d4a017", "Valor Blade"),
                (W, H, "kilic_mor", "#6a5a7a", "Mor kılıç (eşyasız)"), (W, E, "kilic_kizil", "#4a7ad0", "Ashreaver"),
                (W, H, "kilic_pembe", "#f0e890", "Imperax"), (W, E, "kilic_suvari", "#e0e0f0", "Gladrix"),
            },
            new (CharacterClass, Faction, string, string, string)[]
            {
                (R, H, "hancer_celik", "#c8c8d0", "Stinger"), (R, E, "hancer_kukri", "#4a7ad0", "Cutthroat"),
                (R, H, "hancer_mor", "#20203a", "Nightfangs"), (R, E, "hancer_buz", "#8fd0e0", "Shardon"),
                (R, H, "hancer_kizil", "#4a7ad0", "Obsidra"), (R, E, "hancer_pembe", "#f0e890", "Darkvein"),
                (P, H, "topuz_buz", "#8fd0e0", "Smiter"), (P, E, "topuz_kizil", "#4a7ad0", "Magmor"),
            },
            new (CharacterClass, Faction, string, string, string)[]
            {
                (M, H, "asa_mese", "#8b5a2b", "Oakwand"), (M, E, "asa_buz", "#9fe0ff", "Viperon"),
                (M, H, "asa_ulu_agac", "#4a7ad0", "Vinecaller"), (M, E, "asa_demir", "#9aa0a8", "Demir asa (eşyasız)"),
                (P, H, "asa_mor", "#40206a", "Fiendrod"), (M, E, "asa_basbuyucu", "#d4a017", "Valor Staff"),
                (M, H, "asa_kizil", "#4a7ad0", "Emberheart"), (M, E, "asa_pembe", "#f0e890", "Hysteron"),
            },
        };
        for (int i = 0; i < sets.Length; i++) await WeaponLineup(sets[i], $"yeni{i + 1}_", false);
        // 0.69.0: Yavuz'un Tripo silahları.
        await WeaponLineup(new (CharacterClass, Faction, string, string, string)[]
        {
            (W, H, "kilic_runlu", "#6a8ae0", "Glaivex"), (W, E, "balta_kizil", "#c04050", "Kızıl Balta (eşyasız)"),
            (R, H, "hancer_yesil", "#4a7ad0", "Akrep İğnesi"), (R, E, "hancer_kor", "#ff5a1a", "Efsane Suikastçı"),
            (P, H, "cekic_safir", "#4a7ad0", "Forgemaul"), (P, E, "topuz_altin", "#d4b04a", "Altın topuz (eşyasız)"),
            (M, H, "asa_yesil", "#4a7ad0", "Hexwand"), (M, E, "asa_mese", "#8b5a2b", "Oakwand (eski)"),
        }, "yeni4_", false);
    }

    /// 0.96.0: Yavuz'un Valor/Titan/Dragonlord unique silah modelleri, yeni insan sınıf modellerinin elinde (sunucusuz).
    async Task UniqueWeaponLineup()
    {
        var W = CharacterClass.ClassWarrior; var R = CharacterClass.ClassRogue; var M = CharacterClass.ClassMage; var P = CharacterClass.ClassPriest;
        var H = Faction.First;
        await WeaponLineup(new (CharacterClass, Faction, string, string, string)[]
        {
            (P, H, "topuz_valor", "#d4a017", "Valor Scepter"), (R, H, "hancer_valor", "#d4a017", "Valor Fang"),
            (W, H, "kilic_titan", "#d4a017", "Titan Blade"), (R, H, "hancer_titan", "#d4a017", "Titan Fang"),
            (M, H, "asa_titan", "#d4a017", "Titan Staff"), (P, H, "topuz_titan", "#d4a017", "Titan Scepter"),
            (W, H, "kilic_dragonlord", "#ff5a1a", "Dragonlord Blade"), (M, H, "asa_dragonlord", "#ff5a1a", "Dragonlord Staff"),
        }, "unique1_", false);
        await WeaponLineup(new (CharacterClass, Faction, string, string, string)[]
        {
            (P, H, "topuz_dragonlord", "#ff5a1a", "Dragonlord Scepter"), (R, H, "hancer_kor", "#ff5a1a", "Dragonlord Fang"),
            (W, H, "kilic_sovalye", "#d4a017", "Valor Blade"), (M, H, "asa_basbuyucu", "#d4a017", "Valor Staff"),
            (R, H, "yay_valor", "#d4a017", "Valor Bow"), (R, H, "yay_titan", "#d4a017", "Titan Bow"),
            (R, H, "yay_dragonlord", "#ff5a1a", "Dragonlord Bow"),
        }, "unique2_", false);
    }

    /// --model-vitrin=Gecit/gecit,NPC/demirci,Kit_Kuyu: sunucusuz; her modeli tek başına, oyundaki malzemesiyle yakından çeker.
    /// Yol res:// altındaki .glb (uzantısız); "Kit_" ile başlayan Doga/Bitki parçasıdır. Hepsi 2 m'lik kutuya sığdırılır.
    /// Canavarlar/boz_kurt@kul_kurdu: modeli o türün renk tonuyla çeker.
    async Task ModelLineup(string[] modeller)
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 35 };
        stage.AddChild(cam);
        cam.Position = new Vector3(2.2f, 2.0f, 3.6f);
        cam.LookAt(stage.Position + new Vector3(0, 0.85f, 0));
        cam.MakeCurrent();
        foreach (var ad in modeller)
        {
            Node3D m;
            if (ad.StartsWith("Kit_")) m = new MeshInstance3D { Mesh = Nature.Model(ad, Nature.Themes[0], null) };
            else
            {
                var parca = ad.Split('@');
                m = GD.Load<PackedScene>("res://" + parca[0] + ".glb").Instantiate<Node3D>();
                // Düello arenası oyunda kendi malzemesiyle durur (MapModels).
                if (!ad.StartsWith("Harita/")) Stil.Uygula(m, ad.StartsWith("NPC/") ? Stil.Tur.Npc : ad.StartsWith("Canavarlar/") ? Stil.Tur.Canavar : ad.StartsWith("Binekler/") ? Stil.Tur.Binek : Stil.Tur.Bina,
                    parca.Length > 1 ? MonsterView.Ton(parca[1]) : null);
            }
            stage.AddChild(m);
            Aabb kutu = default; bool ilk = true;
            foreach (var n in m.FindChildren("*", "MeshInstance3D", true, false).Append(m))
            {
                if (n is not MeshInstance3D mi || mi.Mesh == null) continue;
                var k = m.GlobalTransform.AffineInverse() * mi.GlobalTransform * mi.GetAabb();
                kutu = ilk ? k : kutu.Merge(k); ilk = false;
            }
            float o = 2f / Mathf.Max(kutu.GetLongestAxisSize(), 0.001f);
            m.Scale *= o;
            m.Position = -new Vector3(kutu.GetCenter().X, kutu.Position.Y, kutu.GetCenter().Z) * o;
            await Wait(0.5);
            await Shot("model_" + ad.Replace('/', '_'));
            m.QueueFree();
        }
        GetTree().Quit();
    }

    /// 0.69.0 Tripo süsleri, sunucusuz: Nature.Model ile (oyundaki malzeme), Decor ölçeklerinin ortasında; yanlarında 1,85 m'lik
    /// bir karakter boyunda direk ölçü için.
    async Task DecorLineup()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(120, 60), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var list = new (string model, int tema, float olcek, string ad)[]
        {
            ("Kit_KadimAgac", 1, 15f, "Kadim Ağaç (Orman)"), ("Kit_AgacKemer", 2, 10.5f, "Ağaç Kemer (Bataklık)"),
            ("Kit_Sunak", 2, 5.8f, "Totem (Bataklık)"), ("Kit_Sunak", 3, 5.8f, "Totem (Kanyon)"),
        };
        // İkinci sıra: çiftlik avlusunun parçaları (Kumeler.cs) ve yosunlu kaya, oyundaki boylarıyla.
        var ikinci = new (string model, float olcek, string ad)[]
        {
            ("Kit_Kuyu", 3.2f, "Kuyu"), ("Kit_TahtaCit", 3.0f, "Çit"), ("Kit_Fici", 1.1f, "Fıçı"), ("Kit_TasBank", 2.1f, "Taş Bank"), ("Kit_Kaya", 2.5f, "Kaya"),
        };
        for (int i = 0; i < ikinci.Length; i++)
        {
            var (model, olcek, ad) = ikinci[i];
            var mesh = Nature.Model(model, Nature.Themes[0], null);
            if (mesh == null) { GD.PrintErr("[Vitrin] yüklenemedi: " + model); continue; }
            float px = -14f + i * 7f;
            stage.AddChild(new MeshInstance3D { Mesh = mesh, Scale = Vector3.One * olcek, Position = new Vector3(px, 0, 14f) });
            stage.AddChild(new Label3D
            {
                Text = ad, FontSize = 64, PixelSize = 0.012f, Position = new Vector3(px, olcek + 0.9f, 14f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
            });
        }
        float x = -24f;
        foreach (var (model, tema, olcek, ad) in list)
        {
            var mesh = Nature.Model(model, Nature.Themes[tema], null);
            if (mesh == null) { GD.PrintErr("[Vitrin] yüklenemedi: " + model); continue; }
            var mi = new MeshInstance3D { Mesh = mesh, Scale = Vector3.One * olcek, Position = new Vector3(x, 0, 0) };
            stage.AddChild(mi);
            stage.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 1.85f },
                Position = new Vector3(x + olcek * 0.5f + 1f, 0.925f, 1.5f),
            });
            stage.AddChild(new Label3D
            {
                Text = ad, FontSize = 64, PixelSize = 0.02f, Position = new Vector3(x, olcek + 1.5f, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
            });
            x += 16f;
        }
        var cam = new Camera3D { Fov = 50 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 9f, 44f);
        cam.LookAt(stage.Position + new Vector3(0, 6f, 0));
        cam.MakeCurrent();
        await Wait(2.0);
        await Shot("dekor_hepsi");
        string[] yakinlar = { "kadim", "kemer", "totem" };
        for (int i = 0; i < 3; i++)
        {
            float px = -24f + i * 16f;
            cam.Position = new Vector3(px + 7f, 4f, 15f);
            cam.LookAt(stage.Position + new Vector3(px, i == 2 ? 2.8f : 4.5f, 0));
            await Wait(0.6);
            await Shot("dekor_" + yakinlar[i]);
        }
        cam.Position = new Vector3(0, 5.5f, 30f);
        cam.LookAt(stage.Position + new Vector3(0, 1.2f, 14f));
        await Wait(0.6);
        await Shot("dekor_ciftlik");
        GetTree().Quit();
    }

    /// Yükseltme ışıltısı vitrini (CharacterView.WeaponAura), sunucusuz: unique +0/+5/+10, nadir +8/+10,
    /// yüksek kademe +7, orta +8 (pembe), standart silah hafif +9 (pembe) ve ışımayan hafif +7.
    async Task AuraLineup()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(44, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.25f, 0.2f) } },
            Position = new Vector3(0, 0, -2),
        });
        var W = CharacterClass.ClassWarrior; var R = CharacterClass.ClassRogue; var M = CharacterClass.ClassMage; var P = CharacterClass.ClassPriest;
        var H = Faction.First; var E = Faction.Second;
        var looks = new (CharacterClass cls, Faction race, ItemDef it, int plus)[]
        {
            (W, H, new ItemDef { Name = "Valor Blade", Type = "silah", Unique = true, Model = "kilic_sovalye", Color = "#d4a017", Tier = "orta" }, 0),
            (W, E, new ItemDef { Name = "Ruby Drake", Type = "silah", Unique = true, Model = "kilic_yakut", Color = "#e8202a", Tier = "orta" }, 5),
            (R, H, new ItemDef { Name = "Nightrose", Type = "silah", Unique = true, Model = "hancer_gece_gulu", Color = "#ff5ab4", Tier = "orta" }, 10),
            (R, E, new ItemDef { Name = "Obsidra", Type = "silah", Rare = true, Model = "hancer_kizil", Color = "#4a7ad0", Tier = "orta" }, 8),
            (M, H, new ItemDef { Name = "Emberheart", Type = "silah", Rare = true, Model = "asa_kizil", Color = "#4a7ad0", Tier = "yuksek" }, 10),
            (M, E, new ItemDef { Name = "Hysteron", Type = "silah", Model = "asa_pembe", Color = "#f0e890", Tier = "yuksek" }, 7),
            (P, H, new ItemDef { Name = "Smiter", Type = "silah", Model = "topuz_buz", Color = "#8fd0e0", Tier = "orta" }, 8),
            (W, H, new ItemDef { Name = "Altın Kılıç", Type = "silah", Color = "#d4b04a", Tier = "hafif" }, 9),
            (W, E, new ItemDef { Name = "Shortblade", Type = "silah", Model = "kilic_celik", Color = "#c8c8d0", Tier = "hafif" }, 7),
        };
        var views = new System.Collections.Generic.List<CharacterView>();
        for (int i = 0; i < looks.Length; i++)
        {
            var l = looks[i];
            var v = new CharacterView { Name = $"Isilti{i}" };
            stage.AddChild(v);
            v.Position = new Vector3(-8f + i * 2f, 0, 0);
            v.Setup(l.cls, l.race);
            var aura = CharacterView.WeaponAura(l.it, l.plus);
            v.SetWeaponLook(l.it.Model, GameDB.ItemColor(l.it), l.it.Unique || l.it.Rare, aura);
            string tur = l.it.Unique ? "Unique" : l.it.Rare ? "Nadir" : l.it.Tier switch { "yuksek" => "Yüksek", "orta" => "Orta", _ => "Hafif" };
            v.AddChild(new Label3D
            {
                Text = $"{l.it.Name} +{l.plus}\n{tur}{(aura == null ? " · ışıltı yok" : "")}", FontSize = 30, PixelSize = 0.006f,
                Position = new Vector3(0, v.NameTagHeight, 0), Modulate = aura?.color ?? Colors.White,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
            });
            views.Add(v);
        }
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 2.4f, 14.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        await Shot("isilti_genel");
        for (int i = 0; i < views.Count; i++)
        {
            var p = views[i].Position;
            cam.Position = new Vector3(p.X - 0.25f, 1.45f, 2.5f);
            cam.LookAt(stage.Position + new Vector3(p.X - 0.25f, 1.0f, 0));
            await Wait(0.5);
            await Shot($"isilti_{i + 1}");
        }
        foreach (var v in views) v.PlayAttack(false);
        cam.Position = new Vector3(0, 2.4f, 14.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        await Wait(0.35);
        await Shot("isilti_saldiri");
    }

    /// Işıltı kademeleri (--isilti-kademe, sunucusuz): kılıç, yay, asa (unique) × +0/+5/+8/+10, her grafik kademesinde
    /// genel görünüş (gökyüzü ve zemin de kadrajda: bloom yalnız silaha gelmeli) ve silah başına yakın plan.
    /// Çizim çağrısı sayısı ışıltılı ve ışıltısız (+0 nadir değil) aynı sahne için yazdırılır.
    async Task AuraLevels()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 60), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
            Position = new Vector3(0, 0, -2),
        });
        var W = CharacterClass.ClassWarrior; var R = CharacterClass.ClassRogue; var M = CharacterClass.ClassMage;
        var rows = new (string ad, CharacterClass cls, ItemDef it)[]
        {
            ("kilic", W, new ItemDef { Name = "Dragonlord Blade", Type = "silah", Unique = true, Model = "kilic_dragonlord", Color = "#ff5a1a", Tier = "yuksek" }),
            ("yay", R, new ItemDef { Name = "Valor Bow", Type = "silah", Unique = true, Model = "yay_valor", Color = "#d4a017", Tier = "yuksek" }),
            ("asa", M, new ItemDef { Name = "Frost Staff", Type = "silah", Unique = true, Model = "asa_buz", Color = "#4a7ad0", Tier = "yuksek" }),
        };
        int[] pluses = { 0, 5, 8, 10 };
        var views = new System.Collections.Generic.List<CharacterView>();
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < pluses.Length; c++)
            {
                var v = new CharacterView { Name = $"Kademe{r}_{c}" };
                stage.AddChild(v);
                v.Position = new Vector3(-4.5f + c * 3f, 0, -r * 6f);
                v.Setup(rows[r].cls, Faction.First);
                var it = rows[r].it;
                v.SetWeaponLook(it.Model, GameDB.ItemColor(it), true, CharacterView.WeaponAura(it, pluses[c]));
                v.AddChild(new Label3D
                {
                    Text = $"+{pluses[c]}", FontSize = 34, PixelSize = 0.006f, Position = new Vector3(0, v.NameTagHeight, 0),
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
                });
                views.Add(v);
            }
        var cam = new Camera3D { Fov = 45 };
        stage.AddChild(cam);
        cam.MakeCurrent();
        // Duruş her çekimde aynı olsun: bekleme animasyonu aynı karede dondurulur (önce/sonra kıyası).
        await Wait(0.3);
        foreach (var v in views)
            foreach (var ap in v.FindChildren("*", "AnimationPlayer", true, false))
                if (ap is AnimationPlayer pl) { pl.Seek(0.4, true); pl.ProcessMode = ProcessModeEnum.Disabled; }
        string yalniz = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--kademe="))?.Substring(9);
        foreach (var (kod, lv) in OlcumKademeleri)
        {
            if (yalniz != null && !yalniz.Split(',').Contains(kod)) continue;
            GraphicsQuality.Apply(lv, false);
            GlowDene();
            cam.Position = new Vector3(0, 3.6f, 10.5f);
            cam.LookAt(stage.Position + new Vector3(0, 3.0f, -6f));
            await Wait(1.2);
            await Shot($"kademe_{kod}_genel");
            GD.Print($"[OTO-TEST] {kod} çizim çağrısı: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}");
            for (int i = 0; i < views.Count; i++)
            {
                // Silaha bak: eksenin ortası, karakterin önünden biraz yukarıdan (arkada zemin).
                var w = views[i].FindChild("OzelSilah", true, false) as Node3D;
                var inst = w?.GetChildOrNull<Node3D>(0);
                var a = inst?.GlobalTransform * new Vector3(0, 0.15f, 0) ?? views[i].GlobalPosition + Vector3.Up;
                var b = inst?.GlobalTransform * new Vector3(0, 0.95f, 0) ?? a + Vector3.Up;
                var mid = (a + b) * 0.5f;
                float boy = (b - a).Length();
                cam.GlobalPosition = mid + new Vector3(0.1f, 0.35f, 0.6f + 1.6f * boy);
                cam.LookAt(mid);
                await Wait(0.4);
                await Shot($"kademe_{kod}_{rows[i / pluses.Length].ad}_{pluses[i % pluses.Length]}");
            }
            cam.Position = new Vector3(0, 3.6f, 10.5f);
            cam.LookAt(stage.Position + new Vector3(0, 3.0f, -6f));
            await Wait(0.3);
        }
        // Çizim çağrısı kıyası: aynı sahne ışıltısız.
        GraphicsQuality.Apply(GraphicsQuality.Level.Yuksek, false);
        cam.Position = new Vector3(0, 3.6f, 10.5f);
        cam.LookAt(stage.Position + new Vector3(0, 3.0f, -6f));
        await Wait(0.5);
        GD.Print($"[OTO-TEST] ışıltılı çizim çağrısı: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}");
        int k = 0;
        foreach (var v in views) { var it = rows[k / pluses.Length].it; v.SetWeaponLook(it.Model, GameDB.ItemColor(it), true, null); k++; }
        await Wait(0.5);
        GD.Print($"[OTO-TEST] ışıltısız çizim çağrısı: {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}");
    }

    /// Glow ayarı denemesi: --glow-esik=, --glow-guc=, --glow-olcek= (ortamın değerlerini geçici olarak değiştirir).
    void GlowDene()
    {
        if (GetTree().Root.FindChild("Ortam", true, false) is not WorldEnvironment we || we.Environment == null) return;
        var e = we.Environment;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            float F(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture);
            if (a.StartsWith("--glow-esik=")) e.GlowHdrThreshold = F(a.Substring(12));
            if (a.StartsWith("--glow-guc=")) { e.GlowEnabled = true; e.GlowIntensity = F(a.Substring(11)); }
            if (a.StartsWith("--glow-olcek=")) e.GlowHdrScale = F(a.Substring(13));
            if (a.StartsWith("--glow-guc2=")) e.GlowStrength = F(a.Substring(12));
            if (a.StartsWith("--glow-karisim=")) e.GlowBlendMode = (Godot.Environment.GlowBlendModeEnum)int.Parse(a.Substring(15));
            if (a.StartsWith("--glow-seviye="))   // 7 değer, virgüllü
            {
                var v = a.Substring(14).Split(',');
                for (int i = 0; i < 7 && i < v.Length; i++) e.SetGlowLevel(i, F(v[i]));
            }
            if (a.StartsWith("--isilti-kazanc=")) RenderingServer.GlobalShaderParameterSet("isilti_kazanc", F(a.Substring(16)));
        }
        GD.Print($"[OTO-TEST] glow ayrıntı: karışım={e.GlowBlendMode} seviye={string.Join(",", Enumerable.Range(0, 7).Select(i => e.GetGlowLevel(i)))} şiddet={e.GlowStrength} bloom={e.GlowBloom} ton={e.TonemapMode}");
        GD.Print($"[OTO-TEST] glow: açık={e.GlowEnabled} eşik={e.GlowHdrThreshold} güç={e.GlowIntensity} ölçek={e.GlowHdrScale} kazanç={RenderingServer.GlobalShaderParameterGet("isilti_kazanc")}");
    }

    async Task WeaponLineup() => await WeaponLineup(null, "", true);

    async Task WeaponLineup((CharacterClass cls, Faction race, string model, string renk, string ad)[] custom, string prefix, bool stdShot)
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        foreach (var old in GetTree().Root.GetChildren()) if (old.Name == "Vitrin") { GetTree().Root.RemoveChild(old); old.QueueFree(); }
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 20), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
            Position = new Vector3(0, 0, -2),
        });
        var looks = new (CharacterClass cls, Faction race, string model, string renk, string ad)[]
        {
            // 0.81.0: geçici modelli silahlar (esyalar.yaml "# gecici"): her sınıfta biri normal, biri unique.
            (CharacterClass.ClassWarrior, Faction.First, "ozel_kilic", "#d0d4dc", "Falcora"),
            (CharacterClass.ClassWarrior, Faction.Second, "ozel_kilic", "#d4a017", "Titan Blade"),
            (CharacterClass.ClassRogue, Faction.First, "ozel_hancer", "#d0d4dc", "Jamdar"),
            (CharacterClass.ClassRogue, Faction.Second, "ozel_hancer", "#d4a017", "Titan Fang"),
            (CharacterClass.ClassMage, Faction.First, "ozel_asa", "#6a8ae0", "Salamar"),
            (CharacterClass.ClassMage, Faction.Second, "ozel_asa", "#ff5a1a", "Dragonlord Staff"),
            (CharacterClass.ClassPriest, Faction.First, "ozel_gurz", "#6a8ae0", "Thundrax"),
            (CharacterClass.ClassPriest, Faction.Second, "ozel_gurz", "#f0e890", "Doomcrest (Güç)"),
        };
        if (custom != null) looks = custom;
        var views = new System.Collections.Generic.List<CharacterView>();
        for (int i = 0; i < looks.Length; i++)
        {
            var l = looks[i];
            var v = new CharacterView { Name = $"{l.cls}_{l.race}" };
            stage.AddChild(v);
            v.Position = new Vector3(-7f + i * 2f, 0, 0);
            v.Setup(l.cls, l.race);
            v.SetWeaponLook(l.model, new Color(l.renk), true);
            v.AddChild(new Label3D
            {
                Text = l.ad, FontSize = 36, PixelSize = 0.006f, Position = new Vector3(0, v.NameTagHeight, 0),
                Modulate = new Color(l.renk).Lightened(0.3f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, OutlineSize = 8,
            });
            views.Add(v);
        }
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.Position = new Vector3(0, 2.4f, 13.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        cam.MakeCurrent();
        await Wait(1.5);
        await Shot(prefix + "silahlar_durma");
        if (stdShot) await WeaponPerf("sonra_gecici_modeller");
        foreach (var v in views) v.PlayAttack(false);
        await Wait(0.35);
        await Shot(prefix + "silahlar_saldiri");
        await Wait(1.2);
        for (int i = 0; i < views.Count; i += 2)
        {
            var p = views[i].Position;
            cam.Position = new Vector3(p.X + 1.0f, 1.7f, 2.6f);
            cam.LookAt(stage.Position + new Vector3(p.X + 1.0f, 1.1f, 0));
            await Wait(0.4);
            await Shot(prefix + "silahlar_yakin_" + (i / 2 + 1));
        }
        if (!stdShot) return;
        // Standart silah: özel modeli olmayan silahlar sınıfın kendi silahını rengine boyar.
        var std = new[] { "#b0b0b0", "#d4b04a", "#8fd0e0", "#4a7ad0", "#d4a017", "#9aa0a8", "#d0d4dc", "#4a7ad0" };
        for (int i = 0; i < views.Count; i++) views[i].SetWeaponLook("", new Color(std[i]), false);
        cam.Position = new Vector3(0, 2.4f, 13.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        await Wait(0.5);
        await Shot("silahlar_standart");
        // 0.80.0'a kadar modelsiz silahlar böyle görünüyordu: önce/sonra ölçümünün "önce"si.
        await WeaponPerf("once_standart_silah");
    }

    /// Silah vitrininde 2 sn kare hızı, çizim çağrısı ve üçgen sayısı ortalaması (ekrana ve <cikti>/silah_olcum.csv'ye).
    /// --gorsel-olcum arayüzü ve varlıkları gizlediği için elde tutulan silahı ölçemez; silah değişikliği burada ölçülür.
    async Task WeaponPerf(string label)
    {
        double fps = 0, draw = 0, tri = 0; int n = 0;
        for (var t0 = Time.GetTicksMsec(); Time.GetTicksMsec() - t0 < 2000; n++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            fps += Engine.GetFramesPerSecond();
            draw += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
            tri += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        }
        string line = $"{label},{fps / n:0.0},{draw / n:0},{tri / n:0}";
        GD.Print($"[OTO-TEST] silah ölçüm {line}");
        string csv = ProjectSettings.GlobalizePath(_out + "/silah_olcum.csv");
        if (!System.IO.File.Exists(csv)) System.IO.File.WriteAllText(csv, "durum,ort_fps,cizim_cagrisi,ucgen\n");
        System.IO.File.AppendAllText(csv, line + "\n");
    }

    async Task WeaponIcons()
    {
        GameUI.Instance.Visible = false;
        string yaml = ProjectSettings.GlobalizePath("res://") + "../server/data/esyalar.yaml";
        // Hem tek satırlık ({ kod: .., model: .., renk: .. }) hem çok satırlık eşyaları okur.
        var rxKod = new System.Text.RegularExpressions.Regex(@"kod:\s*(\w+)");
        var rxModel = new System.Text.RegularExpressions.Regex(@"model:\s*(\w+)");
        var rxRenk = new System.Text.RegularExpressions.Regex(@"renk:\s*""(#[0-9a-fA-F]{6})""");
        var list = new System.Collections.Generic.List<(string kod, string model, string renk)>();
        string ck = null, cm = null, cr = null;
        void Flush() { if (ck != null && cm != null && cr != null) list.Add((ck, cm, cr)); ck = cm = cr = null; }
        foreach (var line in System.IO.File.ReadAllLines(yaml))
        {
            var mk = rxKod.Match(line);
            if (mk.Success && line.TrimStart().StartsWith("- ")) { Flush(); ck = mk.Groups[1].Value; }
            var mm = rxModel.Match(line);
            if (mm.Success) cm = mm.Groups[1].Value;
            var mr = rxRenk.Match(line);
            if (mr.Success) cr = mr.Groups[1].Value;
        }
        Flush();
        string only = null;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--sadece=")) only = a.Substring(9); // virgüllü model listesi: yalnız bu modellerin ikonları
        // 0.81.0 (Yavuz): telefonda okunsun diye silah ikonun köşegenine oturur, kutusu ikonun ~%92'sini kaplar,
        // ince koyu bir dış çizgi alır. Nadirlik zemini yok: çanta/sandık yuvası nadir/unique çerçevesini zaten çiziyor.
        // Yer tutucu yay (yay_yer_tutucu) atlanır: 15 yayın hepsi aynı modelde, sembol ikonları (esleme.yaml) kalır.
        const int Big = 512, Out = 128;
        const float Fill = 0.92f;
        var vp = new SubViewport { Size = new Vector2I(Big, Big), TransparentBg = true, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        AddChild(vp);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.8f, 0.8f, 0.85f), AmbientLightEnergy = 0.6f, TonemapMode = Godot.Environment.ToneMapper.Aces };
        vp.AddChild(new WorldEnvironment { Environment = env });
        vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-40, 30, 0), LightEnergy = 1.6f });
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 1.08f, Position = new Vector3(0, 0, 3), Near = 0.01f, Far = 20f };
        vp.AddChild(cam);
        cam.MakeCurrent();
        int n = 0;
        float minFill = 1f;
        foreach (var (kod, model, renk) in list)
        {
            if (only != null && System.Array.IndexOf(only.Split(','), model) < 0) continue;
            if (model == "yay_yer_tutucu") continue;
            var scene = ResourceLoader.Load<PackedScene>(CharacterView.WeaponDir + model + ".glb");
            if (scene == null) continue;
            var w = scene.Instantiate<Node3D>();
            // Model: sap y=0, uç y=1. Çapraz koy: sap sol altta, uç sağ üstte. Kıvrık bıçakta kutu kare olmayabilir:
            // -30..-60 derece arasında kutusu en kare olan açı seçilir (ikonu en çok o doldurur).
            vp.AddChild(w);
            CharacterView.PaintWeaponNode(w, model, new Color(renk), 1.6f);
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var mi in w.FindChildren("*", "MeshInstance3D", true, false))
            {
                var m = (MeshInstance3D)mi;
                var xf = w.GlobalTransform.AffineInverse() * m.GlobalTransform;
                for (int si = 0; si < m.Mesh.GetSurfaceCount(); si++)
                    foreach (var v in (Vector3[])m.Mesh.SurfaceGetArrays(si)[(int)Mesh.ArrayType.Vertex]) pts.Add(xf * v);
            }
            Vector2 lo = default, hi = default;
            float best = -1, bestAng = -45;
            for (float ang = -30; ang >= -60; ang -= 2.5f)
            {
                var b = new Basis(Vector3.Back, Mathf.DegToRad(ang));
                var l = new Vector2(float.MaxValue, float.MaxValue); var h = -l;
                foreach (var p in pts)
                {
                    var g = b * p;
                    l = new Vector2(Mathf.Min(l.X, g.X), Mathf.Min(l.Y, g.Y));
                    h = new Vector2(Mathf.Max(h.X, g.X), Mathf.Max(h.Y, g.Y));
                }
                var sz = h - l;
                float sq = Mathf.Min(sz.X, sz.Y) / Mathf.Max(sz.X, sz.Y) - Mathf.Abs(ang + 45) * 0.002f; // eşitlikte 45°
                if (sq > best) { best = sq; bestAng = ang; lo = l; hi = h; }
            }
            w.RotationDegrees = new Vector3(0, 0, bestAng);
            var c = (lo + hi) / 2;
            cam.Position = new Vector3(c.X, c.Y, 3);
            cam.Size = Mathf.Max(hi.X - lo.X, hi.Y - lo.Y) / Fill;
            await Wait(0.4);
            var img = vp.GetTexture().GetImage();
            img.Resize(Out, Out, Image.Interpolation.Lanczos);
            float fill = IconOutline(img);
            minFill = Mathf.Min(minFill, fill);
            img.SavePng($"res://Esya/Ikon/{kod}.png");
            GD.Print($"[OTO-TEST] ikon {kod} ({model}) kutu %{fill * 100:0}");
            w.QueueFree();
            n++;
        }
        GD.Print($"[OTO-TEST] en küçük kaplama %{minFill * 100:0}");
        GD.Print($"[OTO-TEST] {n} silah ikonu");
    }

    /// --zirh-ikon (Yavuz, 21.12.2026): modelli zırh, miğfer, eldiven ve çizmenin çanta ikonu sembol yerine kendi 3B
    /// modelinden çekilir (silah ikonuyla aynı kurallar: 512→128 px, şeffaf, nadirlik zemini yok, 1 px koyu çizgi).
    /// Eşyanın ilk sınıfının insan modeli kullanılır (oyunda o sınıfın giydiği model, CharacterGear.LoadGear sırası).
    /// Tam karakter zırhında (iskeletli tek parça) miğfer = baş, eldiven = sağ el + bilek, çizme = iki ayak + baldır
    /// bölgesi ayrı kadrajlanır; zırh ikonu başsız gövdenin göğüs/omuz kısmını kadrajlar. Unique setlerin miğferi ayrı
    /// modeldir (kask_<set>_<sınıf>), o çizilir. --sadece=kod_veya_model1,... yalnız bunları çizer.
    async Task ArmorIcons()
    {
        GameUI.Instance.Visible = false;
        string yaml = ProjectSettings.GlobalizePath("res://") + "../server/data/esyalar.yaml";
        var rxKod = new System.Text.RegularExpressions.Regex(@"kod:\s*(\w+)");
        var rxTur = new System.Text.RegularExpressions.Regex(@"tur:\s*(\w+)");
        var rxModel = new System.Text.RegularExpressions.Regex(@"model:\s*(\w+)");
        var rxSinif = new System.Text.RegularExpressions.Regex(@"siniflar:\s*\[\s*(\w+)");
        var list = new System.Collections.Generic.List<(string kod, string tur, string model, string sinif)>();
        string ck = null, ct = null, cm = null, cs = null;
        void Flush()
        {
            // Süreli kostüm (tur: kostum): parçanın türü model adında; sınıfı yok, ilk modeli olan Çevik'le çizilir.
            if (ct == "kostum" && cm != null) { ct = cm.Split('_')[0]; cs = "cevik"; }
            if (ck != null && cm != null && ct is "zirh" or "kask" or "eldiven" or "cizme") list.Add((ck, ct, cm, cs ?? ""));
            ck = ct = cm = cs = null;
        }
        foreach (var raw in System.IO.File.ReadAllLines(yaml))
        {
            var line = raw.Split('#')[0];
            var mk = rxKod.Match(line);
            if (mk.Success && line.TrimStart().StartsWith("- ")) { Flush(); ck = mk.Groups[1].Value; }
            var mt = rxTur.Match(line);
            if (mt.Success) ct = mt.Groups[1].Value;
            var mm = rxModel.Match(line);
            if (mm.Success) cm = mm.Groups[1].Value;
            var ms = rxSinif.Match(line);
            if (ms.Success) cs = ms.Groups[1].Value;
        }
        Flush();
        // Modeli olmayan zırh/kask/eldiven/çizme (Yavuz, 21.12.2026: düz simgeli "basit eşya" kalmasın): esleme.yaml
        // model_ikonu bölümündeki set modelinden (taban, sınıf) çizilir ve eşyanın rengine boyanır.
        var tint = new System.Collections.Generic.Dictionary<string, Color>();
        {
            var tur = new System.Collections.Generic.Dictionary<string, string>();
            string ck2 = null;
            foreach (var raw in System.IO.File.ReadAllLines(yaml))
            {
                var line = raw.Split('#')[0];
                var mk = rxKod.Match(line);
                if (mk.Success && line.TrimStart().StartsWith("- ")) ck2 = mk.Groups[1].Value;
                var mt = rxTur.Match(line);
                if (mt.Success && ck2 != null) tur[ck2] = mt.Groups[1].Value;
            }
            string esleme = ProjectSettings.GlobalizePath("res://") + "../tools/esya-ikonlari/esleme.yaml";
            var rx = new System.Text.RegularExpressions.Regex(
                @"^\s+(\w+):\s*\{\s*taban:\s*(\w+),\s*sinif:\s*(\w+),\s*renk:\s*""(#[0-9a-fA-F]{6})""");
            bool inSec = false;
            foreach (var raw in System.IO.File.ReadAllLines(esleme))
            {
                if (raw.StartsWith("model_ikonu:")) { inSec = true; continue; }
                if (inSec && raw.Length > 0 && !char.IsWhiteSpace(raw[0]) && raw[0] != '#') inSec = false;
                if (!inSec) continue;
                var m = rx.Match(raw);
                if (!m.Success || !tur.TryGetValue(m.Groups[1].Value, out var t2)) continue;
                list.Add((m.Groups[1].Value, t2, t2 + "_" + m.Groups[2].Value, m.Groups[3].Value));
                tint[m.Groups[1].Value] = new Color(m.Groups[4].Value);
            }
        }
        string[] only = null;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--sadece=")) only = a.Substring(9).Split(',');
        string outDir = null;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--ikon-dizini=")) outDir = a.Substring(14); // deneme: Esya/Ikon yerine buraya yaz

        const int Big = 512, Out = 128;
        var vp = new SubViewport { Size = new Vector2I(Big, Big), TransparentBg = true, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        AddChild(vp);
        var env = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor, AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.8f, 0.8f, 0.85f), AmbientLightEnergy = 0.6f, TonemapMode = Godot.Environment.ToneMapper.Aces };
        vp.AddChild(new WorldEnvironment { Environment = env });
        vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 25, 0), LightEnergy = 1.4f });
        vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-10, -40, 0), LightEnergy = 0.5f });   // koyu zırh boğulmasın
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 1f, Position = new Vector3(0, 0, 5), Near = 0.01f, Far = 20f };
        vp.AddChild(cam);
        cam.MakeCurrent();

        string Resolve(string model, string cls)
        {
            foreach (var p in new[] { $"{model}_{cls}_insan", $"{model}_{cls}", $"{model}_insan", model })
                if (ResourceLoader.Exists(CharacterView.GearDir + p + ".glb")) return p;
            return null;
        }
        static bool Skinned(Node n) => n.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Any(m => m.Skin != null);

        int n = 0;
        float minFill = 1f;
        foreach (var (kod, tur, model, cls) in list)
        {
            if (only != null && !only.Contains(kod) && !only.Contains(model)) continue;
            int us = model.IndexOf('_');
            string set = model.Substring(us);                    // "_valor"
            string armorFile = Resolve("zirh" + set, cls);
            string ownFile = Resolve(model, cls);
            bool armorFull = false;
            if (armorFile != null)
            {
                var probe = ResourceLoader.Load<PackedScene>(CharacterView.GearDir + armorFile + ".glb").Instantiate();
                armorFull = Skinned(probe);
                probe.Free();
            }
            bool ownHead = CharacterView.OwnExtremities.Contains("zirh" + set);
            // Oyunda görünen: tam zırh takılıyken aynı setin miğfer/eldiven/çizmesi zırhın kendi bölgesidir
            // (unique setlerde miğfer hariç, o ayrı model).
            string src; string region;
            if (tur == "zirh") { src = armorFile; region = "zirh"; }
            else if (armorFull && !(tur == "kask" && ownHead)) { src = armorFile; region = tur; }
            else { src = ownFile; region = null; }
            if (src == null) { GD.Print($"[OTO-TEST] ikon {kod} ({model}): model yok, atlandı"); continue; }
            var root = ResourceLoader.Load<PackedScene>(CharacterView.GearDir + src + ".glb").Instantiate<Node3D>();
            vp.AddChild(root);
            // Boya (model_ikonu): gümüş tabanın açık gri dokusu eşya rengiyle çarpılır; renk biraz açılır ki koyulaşmasın.
            Color? boya = tint.TryGetValue(kod, out var tc)
                ? new Color(Mathf.Min(tc.R * 1.5f, 1f), Mathf.Min(tc.G * 1.5f, 1f), Mathf.Min(tc.B * 1.5f, 1f)) : null;
            Stil.Uygula(root, Stil.Tur.Karakter, boya);
            var holder = new Node3D();
            vp.AddChild(holder);
            // Bölge: iskeletli mesh'lerin köşeleri baskın kemiğe göre seçilir, iskeletsiz statik kopya olarak çizilir.
            var pts = new System.Collections.Generic.List<Vector3>();
            var framePts = new System.Collections.Generic.List<Vector3>();
            Vector3 toe = default, foot = default, rFoot = default, rShin = default; int nt = 0, nf = 0, nrf = 0, nrs = 0;
            // Eldiven yönü için: el, bilek (önkolun alınan ucu) ve gövde ortası (root uzayında).
            Vector3 handC = default, wristC = default, torsoC = default; int nhc = 0, nwc = 0, ntc = 0;
            int skinTris = 0;
            foreach (MeshInstance3D mi in root.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
            {
                if (mi.Mesh is not ArrayMesh am) continue;
                var xf = root.GlobalTransform.AffineInverse() * mi.GlobalTransform;
                var skel = mi.Skin != null ? mi.GetNodeOrNull<Skeleton3D>(mi.Skeleton) : null;
                var mesh = new ArrayMesh();
                for (int s = 0; s < am.GetSurfaceCount(); s++)
                {
                    var arr = am.SurfaceGetArrays(s);
                    var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var keep = new bool[verts.Length];
                    var frame = new bool[verts.Length];
                    string[] boneOf = new string[verts.Length];
                    var bv = arr[(int)Mesh.ArrayType.Bones];
                    var wv = arr[(int)Mesh.ArrayType.Weights];
                    if (mi.Skin != null && bv.VariantType == Variant.Type.PackedInt32Array && wv.VariantType == Variant.Type.PackedFloat32Array)
                    {
                        var bo = bv.AsInt32Array(); var w = wv.AsFloat32Array();
                        int per = bo.Length / System.Math.Max(verts.Length, 1);
                        for (int v = 0; v < verts.Length; v++)
                        {
                            int best = 0;
                            for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                            int bind = bo[v * per + best];
                            string name = bind >= 0 && bind < mi.Skin.GetBindCount() ? mi.Skin.GetBindName(bind) : "";
                            if (string.IsNullOrEmpty(name) && skel != null && bind >= 0 && bind < mi.Skin.GetBindCount())
                                name = skel.GetBoneName(mi.Skin.GetBindBone(bind));
                            boneOf[v] = (name ?? "").ToLowerInvariant();
                        }
                    }
                    // El bölgesinde önkolun bileğe yakın kısmı da alınsın (eldiven konçu): el kemiğine en yakın önkol köşeleri.
                    // Çizmede baldır köşeleri yalnız ayağın dikey ekseni çevresinde (cübbe/etek ucu baldıra bağlı, alınmaz).
                    // Baş/boyun ayrımı kemikten değil yükseklikten: bazı modellerde miğfer boyun kemiğine bağlı, bazılarında
                    // yüz boyuna; omuzların üstü baş sayılır.
                    Vector3 hand = default; int nh = 0;
                    Vector2 footL = default, footR = default; int nl = 0, nr = 0;
                    float shoulderTop = float.MinValue;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        string b = boneOf[v];
                        if (b == null) continue;
                        if (b == "righthand") { hand += verts[v]; nh++; }
                        if (b.Contains("foot") || b.Contains("toe"))
                        {
                            var xz = new Vector2(verts[v].X, verts[v].Z);
                            if (b.StartsWith("left")) { footL += xz; nl++; } else { footR += xz; nr++; }
                        }
                        if (b.EndsWith("shoulder") || b == "leftarm" || b == "rightarm") shoulderTop = Mathf.Max(shoulderTop, verts[v].Y);
                    }
                    if (nh > 0) hand /= nh;
                    if (nl > 0) footL /= nl;
                    if (nr > 0) footR /= nr;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        string b = boneOf[v];
                        if (b == null) { keep[v] = frame[v] = true; continue; }
                        if (b.Contains("toe")) { toe += xf * verts[v]; nt++; }
                        else if (b.Contains("foot")) { foot += xf * verts[v]; nf++; }
                        // Çizme kadrajında burun yönü: sağ ayak kütlesi baldırın önündedir.
                        if (b.StartsWith("right") && (b.Contains("toe") || b.Contains("foot"))) { rFoot += xf * verts[v]; nrf++; }
                        else if (b == "rightleg") { rShin += xf * verts[v]; nrs++; }
                        bool head = b == "head" || ((b == "neck" || b.StartsWith("spine")) && verts[v].Y > shoulderTop);
                        switch (region)
                        {
                            case "kask": keep[v] = head; break;
                            case "eldiven": keep[v] = b == "righthand" || (b == "rightforearm" && nh > 0 && verts[v].DistanceTo(hand) < 0.27f); break;
                            case "cizme":
                                bool shin = b.EndsWith("leg") && !b.Contains("up");
                                keep[v] = b.StartsWith("right") && (b.Contains("foot") || b.Contains("toe") ||
                                          (shin && new Vector2(verts[v].X, verts[v].Z).DistanceTo(footR) < 0.14f));
                                break;
                            case "zirh":
                                // Önkol ve el alınmaz: modellerin kol duruşu farklı (T/A pozu), göğüs ikonu hepsinde aynı kalsın.
                                keep[v] = !head && verts[v].Y <= shoulderTop + 0.05f && !b.Contains("forearm") && !b.Contains("hand");
                                frame[v] = keep[v] && (b.StartsWith("spine") || b == "hips" || b == "neck" || b.EndsWith("shoulder"));
                                break;
                            default: keep[v] = true; break;
                        }
                        if (region != "zirh") frame[v] = keep[v];
                        if (b == "righthand") { handC += xf * verts[v]; nhc++; }
                        else if (b == "rightforearm" && keep[v]) { wristC += xf * verts[v]; nwc++; }
                        else if (b.StartsWith("spine") || b == "hips") { torsoC += xf * verts[v]; ntc++; }
                    }
                    var idxV = arr[(int)Mesh.ArrayType.Index];
                    int[] idx = idxV.VariantType == Variant.Type.PackedInt32Array ? idxV.AsInt32Array() : null;
                    if (idx == null || idx.Length == 0) { idx = new int[verts.Length]; for (int i = 0; i < idx.Length; i++) idx[i] = i; }
                    // Miğfer bölgesinde ten rengi üçgenler (karakterin yüzü) çizilmez: ikonda yüz görünmesin (Yavuz, 0.132.2: karartma
                    // beğenilmedi, yüz tamamen çıkar).
                    // Ten: albedo dokusundan, ton 2-30°, doygunluk 0,16-0,85, parlaklık 0,28+.
                    Image alb = null; Vector2[] uv = null;
                    if ((region == "kask" || region == "eldiven") && am.SurfaceGetMaterial(s) is BaseMaterial3D bm && bm.AlbedoTexture != null
                        && arr[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.PackedVector2Array)
                    {
                        alb = bm.AlbedoTexture.GetImage();
                        if (alb != null && alb.IsCompressed()) alb.Decompress();
                        uv = arr[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    }
                    bool SkinAt(Vector2 u)
                    {
                        int px = Mathf.Clamp((int)(Mathf.PosMod(u.X, 1f) * alb.GetWidth()), 0, alb.GetWidth() - 1);
                        int py = Mathf.Clamp((int)(Mathf.PosMod(u.Y, 1f) * alb.GetHeight()), 0, alb.GetHeight() - 1);
                        var col = alb.GetPixel(px, py);
                        float hue = col.H * 360f;
                        return hue >= 2f && hue <= 30f && col.S >= 0.16f && col.S <= 0.85f && col.V >= 0.28f;
                    }
                    // Üç köşe ve orta noktadan en az ikisi ten rengindeyse (doku dikişindeki tek yanlış örnek sayılmasın).
                    bool Skin(int t)
                    {
                        if (alb == null) return false;
                        Vector2 a0 = uv[idx[t]], a1 = uv[idx[t + 1]], a2 = uv[idx[t + 2]];
                        int c = (SkinAt(a0) ? 1 : 0) + (SkinAt(a1) ? 1 : 0) + (SkinAt(a2) ? 1 : 0) + (SkinAt((a0 + a1 + a2) / 3f) ? 1 : 0);
                        return c >= 2;
                    }
                    // Yüze bitişik dudak, göz, burun deliği, boyun gölgesi: tenden başlayıp gevşek ölçüyle (koyu ya da
                    // ten tonuna yakın) komşu üçgenlere üç halka yayılır; başlığın kumaşı (doygun ya da açık renk) kalır.
                    bool LooseAt(Vector2 u)
                    {
                        int px = Mathf.Clamp((int)(Mathf.PosMod(u.X, 1f) * alb.GetWidth()), 0, alb.GetWidth() - 1);
                        int py = Mathf.Clamp((int)(Mathf.PosMod(u.Y, 1f) * alb.GetHeight()), 0, alb.GetHeight() - 1);
                        var col = alb.GetPixel(px, py);
                        float hue = col.H * 360f;
                        return col.V < 0.22f || ((hue <= 45f || hue >= 340f) && col.S >= 0.1f && col.S <= 0.7f && col.V <= 0.95f);
                    }
                    bool Loose(int t) => alb != null && (LooseAt((uv[idx[t]] + uv[idx[t + 1]] + uv[idx[t + 2]]) / 3f));
                    (int, int, int) Q(Vector3 p) => ((int)Mathf.Round(p.X * 1000), (int)Mathf.Round(p.Y * 1000), (int)Mathf.Round(p.Z * 1000));
                    var cand = new System.Collections.Generic.List<int>();
                    var bareIdx = new System.Collections.Generic.List<int>();
                    var keepForFrame = new System.Collections.Generic.List<int>();
                    var gone = new System.Collections.Generic.HashSet<(int, int, int)>();
                    for (int t = 0; t + 2 < idx.Length; t += 3)
                        if (keep[idx[t]] && keep[idx[t + 1]] && keep[idx[t + 2]])
                        {
                            if (Skin(t))
                            {
                                skinTris++;
                                if (region == "eldiven") { bareIdx.Add(idx[t]); bareIdx.Add(idx[t + 1]); bareIdx.Add(idx[t + 2]); keepForFrame.Add(t); continue; }
                                for (int k = 0; k < 3; k++) gone.Add(Q(verts[idx[t + k]]));
                                continue;
                            }
                            cand.Add(t);
                        }
                    if (region == "eldiven") gone.Clear(); // eldivende ten silinmez, yayılma yok
                    for (int ring = 0; ring < 3 && gone.Count > 0; ring++)
                    {
                        var add = new System.Collections.Generic.List<int>();
                        cand.RemoveAll(t =>
                        {
                            bool touch = gone.Contains(Q(verts[idx[t]])) || gone.Contains(Q(verts[idx[t + 1]])) || gone.Contains(Q(verts[idx[t + 2]]));
                            if (!touch || !Loose(t)) return false;
                            add.Add(t); skinTris++;
                            return true;
                        });
                        foreach (int t in add) for (int k = 0; k < 3; k++) gone.Add(Q(verts[idx[t + k]]));
                        if (add.Count == 0) break;
                    }
                    var tris = cand;
                    // Bölge sınırında kopup kalan küçük parçalar (cübbe ucu, yaka kırıntısı) atılır: köşe konumuyla birbirine
                    // değen üçgen kümeleri bulunur, bölgenin %4'ünden küçük kümeler çizilmez.
                    var parent = new int[verts.Length];
                    for (int i = 0; i < parent.Length; i++) parent[i] = i;
                    int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
                    void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }
                    var byPos = new System.Collections.Generic.Dictionary<(int, int, int), int>();
                    foreach (int t in tris)
                        for (int k = 0; k < 3; k++)
                        {
                            int vi = idx[t + k];
                            var q = ((int)Mathf.Round(verts[vi].X * 1000), (int)Mathf.Round(verts[vi].Y * 1000), (int)Mathf.Round(verts[vi].Z * 1000));
                            if (byPos.TryGetValue(q, out int o)) Union(vi, o); else byPos[q] = vi;
                            if (k > 0) Union(vi, idx[t]);
                        }
                    var size = new System.Collections.Generic.Dictionary<int, int>();
                    foreach (int t in tris) { int r = Find(idx[t]); size.TryGetValue(r, out int c0); size[r] = c0 + 1; }
                    var kept = new System.Collections.Generic.List<int>();
                    foreach (int t in tris)
                    {
                        if (region != null && size[Find(idx[t])] < tris.Count * 0.04f) continue;
                        kept.Add(idx[t]); kept.Add(idx[t + 1]); kept.Add(idx[t + 2]);
                        for (int k = 0; k < 3; k++)
                        {
                            pts.Add(xf * verts[idx[t + k]]);
                            if (frame[idx[t + k]]) framePts.Add(xf * verts[idx[t + k]]);
                        }
                    }
                    if (kept.Count == 0) { kept.Add(0); kept.Add(0); kept.Add(0); }
                    arr[(int)Mesh.ArrayType.Index] = kept.ToArray();
                    arr[(int)Mesh.ArrayType.Bones] = default;
                    arr[(int)Mesh.ArrayType.Weights] = default;
                    mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
                    mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, mi.GetActiveMaterial(s));
                    if (bareIdx.Count > 0)
                    {
                        // Çıplak el ve parmaklar ince siyah eldivenle kaplı çizilir (Yavuz, 0.132.2).
                        foreach (int tt in keepForFrame)
                            for (int k = 0; k < 3; k++) { pts.Add(xf * verts[idx[tt + k]]); framePts.Add(xf * verts[idx[tt + k]]); }
                        arr[(int)Mesh.ArrayType.Index] = bareIdx.ToArray();
                        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
                        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, IncEldiven);
                    }
                }
                holder.AddChild(new MeshInstance3D { Mesh = mesh, Transform = xf });
            }
            root.QueueFree();
            if (pts.Count == 0) { holder.QueueFree(); continue; }
            if (skinTris > 0) GD.Print($"[OTO-TEST] ikon {kod}: {skinTris} ten üçgeni çıkarıldı");
            if (framePts.Count == 0) framePts = pts;
            // Yön: ayak parmağı → ayak vektörü karakterin önü; yoksa model -Z'ye bakar (Giyim/OKU.md).
            var fwd = nt > 0 && nf > 0 ? toe / nt - foot / nf : new Vector3(0, 0, -1);
            fwd.Y = 0;
            if (fwd.LengthSquared() < 1e-6f) fwd = new Vector3(0, 0, -1);
            float face = Mathf.Atan2(fwd.X, fwd.Z);           // önü +Z'ye (kameraya) çevirir
            var (yaw, pitch) = tur switch
            {
                "kask" => (-25f, 12f),
                "eldiven" => (70f, 0f),
                "cizme" => (55f, 8f),
                _ => (-15f, 6f),
            };
            var basis = new Basis(Vector3.Right, Mathf.DegToRad(pitch)) * new Basis(Vector3.Up, Mathf.DegToRad(yaw) - face);
            // Çizmenin burnu hep sağa baksın (bazı modellerde ayak yönü ters çıkıyor): sola bakıyorsa öbür yandan bak.
            if (tur == "cizme" && nrf > 0 && nrs > 0 && (basis * (rFoot / nrf - rShin / nrs)).X < 0)
                basis = new Basis(Vector3.Right, Mathf.DegToRad(pitch)) * new Basis(Vector3.Up, -Mathf.DegToRad(yaw) - face);
            // Eldiven (0.132.1, Yavuz: "her eldiven başka açıda"): modellerin kol duruşu farklı olduğundan karakterin
            // önüne göre değil, elin kendi eksenine göre döndürülür: bilek → el ekseni ekranda yukarı, 35° sağa yatık,
            // elin sırtı (gövdeden dışa bakan yan) kameraya (0.132.2: üstten, 8°). 0.132.2: aynadaki sol eldivenle çapraz çift.
            if (region == "eldiven" && nhc > 0 && nwc > 0 && ntc > 0)
            {
                var ax = (handC / nhc - wristC / nwc).Normalized();
                var outw = handC / nhc - torsoC / ntc;
                var nrm = outw - ax * outw.Dot(ax);
                if (nrm.LengthSquared() < 0.0025f) nrm = Vector3.Up - ax * ax.Y;
                nrm = nrm.Normalized();
                var src3 = new Basis(ax, nrm, ax.Cross(nrm));
                var d = new Vector3(Mathf.Sin(Mathf.DegToRad(35)), Mathf.Cos(Mathf.DegToRad(35)), 0);
                float th = Mathf.DegToRad(8);
                var side = d.Cross(Vector3.Back);
                var toCam = Vector3.Back * Mathf.Cos(th) + side * Mathf.Sin(th);
                var dst3 = new Basis(d, toCam, d.Cross(toCam));
                basis = dst3 * src3.Inverse();
            }
            holder.Basis = basis;
            // Eldiven çift çizilir: sağ eldiven ve aynadaki sol eldiven, bileğe yakın yerden çapraz (X).
            bool pair = region == "eldiven" && nhc > 0 && nwc > 0;
            Vector3 mid = pair ? basis * (wristC / nwc + (handC / nhc - wristC / nwc) * 0.1f) : Vector3.Zero; // bileğe yakın kesişir, parmaklar ayrık
            if (pair)
            {
                holder.Position = -mid + new Vector3(0, 0, 0.3f);
                var twin = (Node3D)holder.Duplicate();
                vp.AddChild(twin);
                twin.Transform = new Transform3D(Basis.FromScale(new Vector3(-1, 1, 1)), Vector3.Zero) *
                                 new Transform3D(basis, -mid - new Vector3(0, 0, 0.3f));
                twin.AddToGroup("ikon_ikiz");
            }
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = -lo;
            foreach (var p in framePts)
            {
                var g = basis * p - mid;
                lo = new Vector2(Mathf.Min(lo.X, g.X), Mathf.Min(lo.Y, g.Y));
                hi = new Vector2(Mathf.Max(hi.X, g.X), Mathf.Max(hi.Y, g.Y));
                if (pair) { lo.X = Mathf.Min(lo.X, -g.X); hi.X = Mathf.Max(hi.X, -g.X); }
            }
            var c = (lo + hi) / 2;
            cam.Position = new Vector3(c.X, c.Y, 5);
            cam.Size = Mathf.Max(hi.X - lo.X, hi.Y - lo.Y) / (region == "zirh" ? 0.98f : 0.9f);
            await Wait(0.4);
            var img = vp.GetTexture().GetImage();
            img.Resize(Out, Out, Image.Interpolation.Lanczos);
            float fill = IconOutline(img);
            minFill = Mathf.Min(minFill, fill);
            string path = outDir != null ? $"{outDir}/{kod}.png" : $"res://Esya/Ikon/{kod}.png";
            img.SavePng(path);
            GD.Print($"[OTO-TEST] ikon {kod} ({tur}, {src}{(region != null ? " bölge " + region : "")}) kutu %{fill * 100:0}");
            holder.QueueFree();
            foreach (var tw in GetTree().GetNodesInGroup("ikon_ikiz")) tw.QueueFree();
            n++;
        }
        GD.Print($"[OTO-TEST] en küçük kaplama %{minFill * 100:0}");
        GD.Print($"[OTO-TEST] {n} zırh ikonu");
    }

    static readonly StandardMaterial3D IncEldiven = new StandardMaterial3D
    { AlbedoColor = new Color(0.07f, 0.065f, 0.075f), Roughness = 0.45f, Metallic = 0.15f };

    /// İkona ince koyu dış çizgi (1 px, yarı saydam kenarlara yumuşak) ekler; opak kısmın kutusunun ikon alanına oranını döndürür.
    static float IconOutline(Image img)
    {
        int W = img.GetWidth(), H = img.GetHeight();
        var a = new float[W, H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) a[x, y] = img.GetPixel(x, y).A;
        var line = new Color(0.07f, 0.05f, 0.04f);
        int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (a[x, y] > 0.5f) { x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y); }
                float near = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int px = x + dx, py = y + dy;
                        if (px < 0 || py < 0 || px >= W || py >= H) continue;
                        near = Mathf.Max(near, a[px, py] * (dx != 0 && dy != 0 ? 0.7f : 1f));
                    }
                float own = a[x, y];
                if (near <= own) continue;
                // Çizgi pikselin arkasına: üstteki renk kendi saydamlığıyla çizginin üstüne biner.
                var top = img.GetPixel(x, y);
                float la = near * 0.95f;
                float outA = own + la * (1 - own);
                var rgb = outA > 0 ? (new Color(top.R, top.G, top.B) * own + line * la * (1 - own)) / outA : line;
                img.SetPixel(x, y, new Color(rgb.R, rgb.G, rgb.B, outA));
            }
        if (x1 < 0) return 0;
        return (float)((x1 - x0 + 1) * (y1 - y0 + 1)) / (W * H);
    }

    /// Sunucusuz denemeler için yeteneklerin kodu, türü ve klibi (server/data/yetenekler.yaml).
    static void SahteYetenekler()
    {
        // Sahte oyun verisi: yetenekler.yaml'dan kod, sınıf, tür, anim.
        var data = new GameData { GlobalCooldownMs = 1000 };
        string yaml = ProjectSettings.GlobalizePath("res://") + "../server/data/yetenekler.yaml";
        SkillDef cur = null;
        foreach (var line in System.IO.File.ReadAllLines(yaml))
        {
            var t = line.Trim();
            string Val(string k) => t.Substring(k.Length).Split('#')[0].Trim();
            if (t.StartsWith("- kod:")) { cur = new SkillDef { Id = Val("- kod:") }; data.Skills.Add(cur); }
            else if (cur == null) continue;
            else if (t.StartsWith("tur:")) cur.Kind = Val("tur:");
            else if (t.StartsWith("anim:")) cur.Anim = Val("anim:");
        }
        data.Items.Add(new ItemDef { Id = "egitim_yayi", Type = "silah", WeaponKind = "yay", Model = "yay_yer_tutucu", Color = "#b0b0b0" });
        data.Items.Add(new ItemDef { Id = "guc_topuzu", Type = "silah", Model = "topuz_kutsal", Color = "#ffe08a", ReqStat = "guc" });
        GameDB.Onizleme = data;
    }

    /// --skill-zamanlama (0.115.0): skill klibi tuşa basınca başlar, sunucunun "skill başladı" haberi ve vuruş olayı aynı
    /// klibi yeniden başlatmaz, vuruş anı bilinir (hasar yazısı oraya ertelenir); buff/hareket klipleri oynar.
    async Task SkillZamanlamaTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        SahteYetenekler();
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(30, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40, Position = new Vector3(0, 1.2f, 5.5f) };
        stage.AddChild(cam);
        cam.LookAt(stage.Position + new Vector3(0, 1f, 0));
        cam.MakeCurrent();
        int hata = 0;
        void Bak(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "tamam" : "HATA")}: {ne}");
            if (!ok) hata++;
        }
        var v = new CharacterView { Name = "savasci" };
        stage.AddChild(v);
        v.Setup(CharacterClass.ClassWarrior, Faction.First);
        var ap = (AnimationPlayer)v.FindChildren("*", "AnimationPlayer", true, false)[0];
        await Wait(1.5);

        // 1) Yarma: tuşa basış → vuruş anı ~0,2 sn sonra; haber ve vuruş gelince klip baştan başlamaz.
        v.PlaySkill("yarma");
        double t0 = CharacterView.Saat, vur = v.VurusAni("yarma");
        Bak(ap.CurrentAnimation == "skill/yarma", $"Yarma klibi oynuyor ({ap.CurrentAnimation})");
        Bak(vur - t0 > 0.1 && vur - t0 < 0.45, $"Yarma vuruş anı basıştan {vur - t0:0.00} sn sonra (0,1-0,45)");
        await Wait(0.1);
        double pos = ap.CurrentAnimationPosition;
        v.PlaySkill("yarma");   // sunucunun "skill başladı" haberi
        v.PlaySkill("yarma");   // vuruş olayı
        Bak(ap.CurrentAnimationPosition >= pos - 0.001, $"haber ve vuruş klibi baştan başlatmadı ({pos:0.00} → {ap.CurrentAnimationPosition:0.00})");
        Bak(v.VurusAni("guclu_darbe") == 0, "başka skill'in vuruş anı yok");
        await Wait(0.5);
        Bak(v.VurusAni("yarma") == 0, "vuruş anı geçince 0");
        // Combo: adım klibin kalanını keser, yeni basış aynı klibi baştan başlatır.
        v.KomboKes();
        await Wait(0.1);
        Bak(ap.CurrentAnimation != "skill/yarma", $"combo Yarma klibini kesti ({ap.CurrentAnimation})");
        v.PlaySkill("yarma", true);
        Bak(ap.CurrentAnimation == "skill/yarma" && v.VurusAni("yarma") > CharacterView.Saat, "combo'dan sonra Yarma baştan başladı");
        await Wait(1.9);

        // 2) Savaş Narası (buff): eskiden sunucu olayı olmadığı için hiç oynamıyordu; haberle oynar.
        v.PlaySkill("savas_narasi");
        Bak(ap.CurrentAnimation == "skill/nara", $"Savaş Narası klibi oynuyor ({ap.CurrentAnimation})");
        await Wait(0.35);
        await Shot("savasci_nara");
        await Wait(1.5);

        // 3) Kalkan Duruşu: 0.122.0'dan beri kendi blok klibi (Great Sword Blocking).
        v.PlaySkill("kalkan_durusu");
        Bak(ap.CurrentAnimation == "skill/blok", $"Kalkan Duruşu blok klibi oynuyor ({ap.CurrentAnimation})");
        await Wait(0.25);
        await Shot("savasci_kalkan_durusu");
        v.QueueFree();

        // 4) Diğer sınıfların eskiden oynamayan klipleri: Gölgeye Karış, Mana Kalkanı, Işınlanma, Kutsama.
        foreach (var (cls, skill, clip, ad) in new[] {
            (CharacterClass.ClassRogue, "golgeye_karis", "comelme", "cevik_golgeye_karis"),
            (CharacterClass.ClassMage, "mana_kalkani", "kalkan", "buyucu_mana_kalkani"),
            (CharacterClass.ClassMage, "isinlanma", "isinlanma", "buyucu_isinlanma"),
            (CharacterClass.ClassPriest, "kutsama", "sifa", "saglikci_kutsama"),
            (CharacterClass.ClassPriest, "arindiran_vurus", "savurma", "saglikci_arindiran_vurus"),
            (CharacterClass.ClassRogue, "kacis_atisi", "yay_kacis", "cevik_kacis_atisi") })
        {
            var w = new CharacterView { Name = ad };
            stage.AddChild(w);
            w.Setup(cls, Faction.Second);
            if (skill == "kacis_atisi") w.SetWeapon("egitim_yayi");   // okçu skill'i: yay sol elde
            var ap2 = (AnimationPlayer)w.FindChildren("*", "AnimationPlayer", true, false)[0];
            await Wait(1.2);
            w.PlaySkill(skill);
            Bak(ap2.CurrentAnimation == "skill/" + clip, $"{skill} → skill/{clip} ({ap2.CurrentAnimation})");
            await Wait(System.Math.Max(w.VurusAni(skill) - CharacterView.Saat, 0.3));
            await Shot(ad);
            w.QueueFree();
            await Wait(0.2);
        }
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA ({hata})");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }

    /// --yakin-efekt (0.116.0): yakın dövüş ışıltısı, iksir ve iyileştirme efektleri (ElementFx.Yakin.cs) kare kare.
    async Task YakinEfektVitrini()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(30, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.MakeCurrent();
        var kisiler = new System.Collections.Generic.List<CharacterView>();
        foreach (var (cls, x) in new[] { (CharacterClass.ClassWarrior, -2.4f), (CharacterClass.ClassRogue, -0.8f),
                     (CharacterClass.ClassMage, 0.8f), (CharacterClass.ClassPriest, 2.4f) })
        {
            var v = new CharacterView();
            stage.AddChild(v);
            v.Position = new Vector3(x, 0, 0);
            v.Setup(cls, Faction.First);
            kisiler.Add(v);
        }
        cam.Position = new Vector3(0, 1.4f, 6.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        await Wait(1.5);
        Vector3 Gogus(CharacterView v) => v.GlobalPosition + new Vector3(0, 1.05f, 0.3f);
        // 1) Işıltı: gri (başlangıç kılıcı), altın (kutsal topuz), pembe ışıltılı (+8), kritik kırmızı.
        var renkler = new[] { new Color("#b0b0b0"), new Color("#ffe08a"), CharacterView.AuraPink, new Color("#ff5040") };
        for (int i = 0; i < 4; i++) ElementFx.Isilti(stage, Gogus(kisiler[i]), renkler[i], i == 3);
        await Wait(0.06);
        await Shot("isilti_1");
        await Wait(0.08);
        await Shot("isilti_2");
        await Wait(0.6);
        // Yakın plan: tek ışıltı.
        cam.Position = new Vector3(-2.4f, 1.2f, 2.2f);
        cam.LookAt(stage.Position + new Vector3(-2.4f, 1.05f, 0));
        ElementFx.Isilti(stage, Gogus(kisiler[0]), new Color("#e0e0f0"), false);
        await Wait(0.07);
        await Shot("isilti_yakin");
        await Wait(0.6);
        // 2) İksir: can (Savaşçı), mana (Büyücü). 3) Şifa (Çevik), Diriltme (Sağlıkçı).
        cam.Position = new Vector3(0, 1.8f, 6.5f);
        cam.LookAt(stage.Position + new Vector3(0, 0.9f, 0));
        ElementFx.Iksir(kisiler[0], false);
        ElementFx.Iksir(kisiler[2], true);
        ElementFx.Sifa(kisiler[1], 1.9f, false);
        ElementFx.Sifa(kisiler[3], 1.9f, true);
        await Wait(0.2);
        await Shot("iksir_sifa_1");
        await Wait(0.2);
        await Shot("iksir_sifa_2");
        await Wait(0.2);
        await Shot("iksir_sifa_3");
        await Wait(1.2);
        // 4) SC okundu (dördünde): altın halka, animasyon yok.
        foreach (var k in kisiler) ElementFx.Iksir(k, false, true);
        await Wait(0.2);
        await Shot("sc");
        await Wait(1.5);
        GD.Print($"[OTO-TEST] kalan efekt {FxOmur.Aktif}");
        GD.Print(FxOmur.Aktif == 0 ? "[OTO-TEST] BAŞARILI" : "[OTO-TEST] HATA: efektler bitmedi");
        GetTree().Quit(FxOmur.Aktif == 0 ? 0 : 1);
    }

    /// --okcu (0.119.0): yay duruşu (CharacterView.YayDurusu) ve saplanan ok + isabet ışıltısı (ElementFx.Ok).
    async Task OkcuTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var data = new GameData { GlobalCooldownMs = 1000 };
        data.Items.Add(new ItemDef { Id = "egitim_yayi", Type = "silah", WeaponKind = "yay", Model = "yay_yer_tutucu", Color = "#b0b0b0" });
        data.Items.Add(new ItemDef { Id = "akinci_yayi", Type = "silah", WeaponKind = "yay", Model = "yay_valor", Color = "#d4a017" });
        data.Items.Add(new ItemDef { Id = "hancer_celik", Type = "silah", WeaponKind = "hancer", Model = "hancer_celik", Color = "#c8c8d0" });
        GameDB.Onizleme = data;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(60, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.MakeCurrent();
        int hata = 0;
        void Bak(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "tamam" : "HATA")}: {ne}");
            if (!ok) hata++;
        }
        var R = CharacterClass.ClassRogue;
        var kisiler = new System.Collections.Generic.List<(CharacterView v, AnimationPlayer ap, string ad)>();
        foreach (var (fac, x, silah, ad) in new[] { (Faction.First, -1.6f, "egitim_yayi", "insan yay"),
                     (Faction.Second, 0f, "akinci_yayi", "elf yay"), (Faction.First, 1.6f, "hancer_celik", "insan hançer") })
        {
            var v = new CharacterView();
            stage.AddChild(v);
            v.Position = new Vector3(x, 0, 0);
            v.Setup(R, fac);
            v.SetWeapon(silah);
            kisiler.Add((v, (AnimationPlayer)v.FindChildren("*", "AnimationPlayer", true, false)[0], ad));
        }
        cam.Position = new Vector3(0, 1.3f, 6.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        await Wait(1.5);
        string Beklenen(int i, string yay, string kendi) => i < 2 ? "skill/" + yay : kendi;
        foreach (var (k, i) in kisiler.Select((k, i) => (k, i)))
            Bak(i < 2 ? k.ap.CurrentAnimation == "skill/yay_dur" : !k.ap.CurrentAnimation.ToString().StartsWith("skill/"),
                $"{k.ad} duruş: {k.ap.CurrentAnimation}");
        // Ölçüm: sol eldeki yayın ekseni (model y) bekleme pozunda dünyada nereye bakıyor.
        for (int i = 0; i < 2; i++)
        {
            if (kisiler[i].v.FindChild("OzelSilahSol", true, false) is not Node3D att || att.GetChildCount() == 0) { Bak(false, $"{kisiler[i].ad}: sol elde yay yok"); continue; }
            var g = att.GetChild<Node3D>(0).GlobalTransform;
            var gb = g.Basis.Orthonormalized();
            var rm = gb.Inverse() * new Basis(new Quaternion(gb.Y, Vector3.Up)) * gb;
            GD.Print($"[OTO-TEST] {kisiler[i].ad} yay ekseni {gb.Y:0.00} z {gb.Z:0.00}; düzeltme (model, derece) {rm.GetEuler() * (180f / Mathf.Pi):0.0}");
        }
        await Shot("durus");

        // Yürüme ve koşma: sağa doğru hareket (bakış +X), hız CharacterView'in ölçtüğü konum farkından.
        async Task Yuru(float hiz, float sure, string ad, string yay)
        {
            foreach (var k in kisiler) k.v.RotationDegrees = new Vector3(0, 90, 0);
            double bit = CharacterView.Saat + sure;
            bool cekildi = false;
            while (CharacterView.Saat < bit)
            {
                float dt = (float)GetProcessDeltaTime();
                foreach (var k in kisiler) k.v.Position += new Vector3(hiz * dt, 0, 0);
                cam.Position += new Vector3(hiz * dt, 0, 0);
                if (!cekildi && CharacterView.Saat > bit - 0.3)
                {
                    cekildi = true;
                    for (int i = 0; i < kisiler.Count; i++)
                    {
                        var c = kisiler[i].ap.CurrentAnimation.ToString();
                        Bak(i < 2 ? c == "skill/" + yay : !c.StartsWith("skill/"), $"{kisiler[i].ad} {ad}: {c} (hız {kisiler[i].ap.SpeedScale:0.00}x)");
                    }
                    await Shot(ad);
                }
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        await Yuru(1.6f, 1.6f, "yuru", "yay_yuru");
        await Yuru(4.5f, 1.6f, "kos", "yay_kos");
        foreach (var k in kisiler) k.v.RotationDegrees = Vector3.Zero;
        await Wait(0.8);
        Bak(kisiler[0].ap.CurrentAnimation == "skill/yay_dur", $"durunca yay duruşu: {kisiler[0].ap.CurrentAnimation}");
        // Hançere geç → kendi klibi; yaya dön → yay duruşu.
        kisiler[0].v.SetWeapon("hancer_celik");
        await Wait(0.4);
        Bak(!kisiler[0].ap.CurrentAnimation.ToString().StartsWith("skill/"), $"hançere geçince kendi duruşu: {kisiler[0].ap.CurrentAnimation}");
        kisiler[0].v.SetWeapon("egitim_yayi");
        await Wait(0.4);
        Bak(kisiler[0].ap.CurrentAnimation == "skill/yay_dur", $"yaya dönünce yay duruşu: {kisiler[0].ap.CurrentAnimation}");

        // Ok atma klibi (yay_atis) sol elde yayla: vuruş anında (ok çıkarken) kare.
        cam.Position = kisiler[1].v.Position + new Vector3(0, 1.3f, 6.5f);
        cam.LookAt(stage.Position + kisiler[1].v.Position + new Vector3(0, 1.0f, 0));
        await Wait(0.3);
        kisiler[0].v.PlaySkill("");
        kisiler[1].v.PlaySkill("");
        double atis = kisiler[0].v.VurusAni("");
        Bak(kisiler[0].ap.CurrentAnimation == "skill/yay_atis", $"normal saldırı yay_atis: {kisiler[0].ap.CurrentAnimation}");
        if (atis > 0) await Wait(System.Math.Max(atis - CharacterView.Saat - 0.05, 0));
        await Shot("atis");
        await Wait(1.2);

        // Ok: iki okçudan 9 m ötedeki hedefe (Savaşçı); değince saplanır, ucunda yayın renginde ışıltı, hedef yürürken
        // ok onunla gider; biri boşa gider (kaybolur).
        var merkez = kisiler[1].v.GlobalPosition;
        var hedef = new CharacterView();
        stage.AddChild(hedef);
        hedef.GlobalPosition = merkez + new Vector3(0, 0, -9f);
        hedef.Setup(CharacterClass.ClassWarrior, Faction.First);
        await Wait(1.0);
        cam.GlobalPosition = merkez + new Vector3(10f, 1.8f, -4.5f);
        cam.LookAt(merkez + new Vector3(0, 1.0f, -4.5f));
        System.Func<Vector3> Gogus = () => hedef.GlobalPosition + Vector3.Up * 1.1f;
        for (int i = 0; i < 2; i++)
        {
            var v = kisiler[i].v;
            ElementFx.Ok(stage, v.GlobalPosition + Vector3.Up * 1.3f, Gogus, hedef, v.VurusRengi);
        }
        var bos = merkez + new Vector3(3f, 1.1f, -12f);
        ElementFx.Ok(stage, kisiler[2].v.GlobalPosition + Vector3.Up * 1.3f, () => bos);
        float ucus = ElementFx.OkUcus(9f);
        await Wait(ucus * 0.5);
        await Shot("ok_ucus");
        await Wait(ucus * 0.5 + 0.03);
        Bak(FxOmur.Aktif >= 2, $"değince canlı efekt {FxOmur.Aktif} (2 saplı ok + ışıltılar)");
        await Shot("ok_isabet");
        await Wait(0.12);
        await Shot("ok_isilti");
        // Hedef sola yürür: saplı oklar onunla gider.
        double son = CharacterView.Saat + 0.4;
        while (CharacterView.Saat < son)
        {
            hedef.Position += new Vector3(-2f * (float)GetProcessDeltaTime(), 0, 0);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        await Shot("ok_sapli");
        await Wait(1.5);
        // Yakın plan: tek ok, değme anı ve saplı hali.
        cam.GlobalPosition = hedef.GlobalPosition + new Vector3(2.2f, 1.4f, 1.6f);
        cam.LookAt(hedef.GlobalPosition + new Vector3(0, 1.1f, 0));
        ElementFx.Ok(stage, hedef.GlobalPosition + new Vector3(0, 1.3f, 9f), Gogus, hedef, new Color("#d4a017"));
        await Wait(ElementFx.OkUcus(9f) + 0.02);
        await Shot("ok_yakin_isabet");
        await Wait(0.3);
        await Shot("ok_yakin_sapli");
        await Wait(1.5);
        Bak(FxOmur.Aktif == 0, $"kalan efekt {FxOmur.Aktif}");
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA: {hata} denetim tutmadı");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }

    /// --buyu (0.120.0): 4. aşama büyü efektleri (ElementFx.Buyu.cs) kare kare.
    async Task BuyuVitrini()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var data = new GameData { GlobalCooldownMs = 1000 };
        string yaml = ProjectSettings.GlobalizePath("res://") + "../server/data/yetenekler.yaml";
        SkillDef cur = null;
        foreach (var line in System.IO.File.ReadAllLines(yaml))
        {
            var t = line.Trim();
            string Val(string k) => t.Substring(k.Length).Split('#')[0].Trim();
            if (t.StartsWith("- kod:")) { cur = new SkillDef { Id = Val("- kod:") }; data.Skills.Add(cur); }
            else if (cur == null) continue;
            else if (t.StartsWith("tur:")) cur.Kind = Val("tur:");
            else if (t.StartsWith("anim:")) cur.Anim = Val("anim:");
            else if (t.StartsWith("element:")) cur.Element = Val("element:");
        }
        GameDB.Onizleme = data;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.MakeCurrent();
        CharacterView Yeni(CharacterClass cls, Faction f, Vector3 yer)
        {
            var v = new CharacterView();
            stage.AddChild(v);
            v.Position = yer;
            v.Setup(cls, f);
            return v;
        }
        var M = CharacterClass.ClassMage; var P = CharacterClass.ClassPriest;
        var buyuculer = new[]
        {
            (Yeni(M, Faction.First, new Vector3(-2.4f, 0, 0)), "ates_topu"),
            (Yeni(M, Faction.Second, new Vector3(-0.8f, 0, 0)), "buz_mizragi"),
            (Yeni(M, Faction.First, new Vector3(0.8f, 0, 0)), "yildirim_carpmasi"),
            (Yeni(P, Faction.Second, new Vector3(2.4f, 0, 0)), "kutsal_isik"),
        };
        cam.Position = new Vector3(0, 1.4f, 6.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        await Wait(1.5);
        // 1) Hazırlık: dört büyü, klibin vuruş anına kadar ellerde.
        float enUzun = 0f;
        foreach (var (v, skill) in buyuculer)
        {
            v.PlaySkill(skill);
            double at = v.VurusAni(skill);
            float sure = at > 0 ? (float)(at - CharacterView.Saat) : 0.45f;
            enUzun = Mathf.Max(enUzun, sure);
            var renk = ElementFx.BuyuRengi(GameDB.Skill(skill), v.Class == P);
            ElementFx.Hazirlik(v.ElNoktasi(false), renk, sure);
            ElementFx.Hazirlik(v.ElNoktasi(true), renk, sure);
            GD.Print($"[OTO-TEST] {skill}: hazırlık {sure:0.00} sn, el {(v.ElNoktasi(false) != null ? "var" : "YOK")}");
        }
        await Wait(0.2);
        await Shot("hazirlik_1");
        await Wait(Mathf.Max(enUzun - 0.25f, 0.05f));
        await Shot("hazirlik_2");
        await Wait(1.5);

        // 2) Kutsal Işık: hedef Savaşçı.
        var hedef = Yeni(CharacterClass.ClassWarrior, Faction.First, new Vector3(0, 0, -2.5f));
        var hedef2 = Yeni(CharacterClass.ClassRogue, Faction.Second, new Vector3(2.2f, 0, -2.5f));
        await Wait(1.0);
        cam.Position = new Vector3(0, 2.2f, 6.5f);
        cam.LookAt(stage.Position + new Vector3(0.6f, 1.4f, -1.5f));
        ElementFx.KutsalIsik(hedef, 1.9f, false, false);
        await Wait(0.06);
        await Shot("kutsal_isik_1");
        await Wait(0.2);
        await Shot("kutsal_isik_2");
        await Wait(1.0);

        // 3) Mana Kalkanı (ateş büyücüsü) ve zayıflatma damgaları (Zırh Eritme, Lanet).
        ElementFx.ManaKalkani(buyuculer[0].Item1, 1.9f);
        ElementFx.Damga(hedef, 1.9f, ElementFx.ErimeRenk, true);
        ElementFx.Damga(hedef2, 1.9f, ElementFx.BuyuRengi(GameDB.Skill("lanet"), true), false);
        await Wait(0.15);
        await Shot("kalkan_damga_1");
        await Wait(0.3);
        await Shot("kalkan_damga_2");
        await Wait(1.0);

        // 4) Işınlanma: buz büyücüsü 4 m sola sıçrar.
        var gezen = buyuculer[1].Item1;
        ElementFx.Isinlanma(stage, gezen.GlobalPosition, gezen, 1.9f, 0.3f);
        await Wait(0.1);
        await Shot("isinlanma_cikis");
        gezen.Position += new Vector3(0f, 0, 2.5f);
        await Wait(0.3);
        await Shot("isinlanma_varis");
        await Wait(1.6);
        GD.Print($"[OTO-TEST] kalan efekt {FxOmur.Aktif}");
        GD.Print(FxOmur.Aktif == 0 ? "[OTO-TEST] BAŞARILI" : "[OTO-TEST] HATA: efektler bitmedi");
        GetTree().Quit(FxOmur.Aktif == 0 ? 0 : 1);
    }

    /// --durum (0.121.0): buff/debuff işaretleri (DurumIsaretleri) ve özel saldırı efektleri (ElementFx.Durum.cs).
    async Task DurumVitrini()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.MakeCurrent();
        int hata = 0;
        void Bak(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "tamam" : "HATA")}: {ne}");
            if (!ok) hata++;
        }
        var siniflar = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        var kisiler = new System.Collections.Generic.List<CharacterView>();
        for (int i = 0; i < 5; i++)
        {
            var v = new CharacterView();
            stage.AddChild(v);
            v.Position = new Vector3(-3.2f + i * 1.6f, 0, 0);
            v.Setup(siniflar[i % 4], i % 2 == 0 ? Faction.First : Faction.Second);
            kisiler.Add(v);
        }
        cam.Position = new Vector3(0, 1.5f, 7.5f);
        cam.LookAt(stage.Position + new Vector3(0, 1.0f, 0));
        await Wait(1.5);
        const float boy = 1.9f;
        // Debuff'lar.
        var setler = new[]
        {
            new[] { "sersem" },
            new[] { "kor", "yavas" },
            new[] { "susturma", "iyilestirme_azaltma" },
            new[] { "kok", "zirh" },
            new[] { "sersem", "kor", "susturma", "yavas", "zirh", "saldiri" },   // 6 etki, 4 işaret
        };
        for (int i = 0; i < 5; i++) DurumIsaretleri.Uygula(kisiler[i], setler[i], boy, false);
        await Wait(0.6);
        await Shot("debuff");
        int Sayi(CharacterView v) => v.GetNodeOrNull<DurumIsaretleri>("Durumlar") is DurumIsaretleri d ? d.Kodlar.Count() : 0;
        Bak(Sayi(kisiler[4]) == DurumIsaretleri.Azami, $"6 etkide {Sayi(kisiler[4])} işaret (sınır {DurumIsaretleri.Azami})");
        // Buff'lar.
        var buff = new[]
        {
            new[] { "saldiri" },
            new[] { "alinan_hasar", "gorunmez" },
            new[] { "mana_kalkani" },
            new[] { "kalkan", "sifaci_can" },
            new[] { "kontrol_bagisikligi", "sifaci_defans" },
        };
        for (int i = 0; i < 5; i++) DurumIsaretleri.Uygula(kisiler[i], buff[i], boy, false);
        await Wait(0.6);
        await Shot("buff");
        Bak(Sayi(kisiler[0]) == 1 && Sayi(kisiler[1]) == 2, $"buff işaretleri {Sayi(kisiler[0])}, {Sayi(kisiler[1])}");
        // Yakın plan: sersem ve Işık Kalkanı.
        DurumIsaretleri.Uygula(kisiler[2], new[] { "sersem", "kalkan" }, boy, false);
        cam.Position = kisiler[2].Position + new Vector3(0, 1.6f, 3.2f);
        cam.LookAt(stage.Position + kisiler[2].Position + new Vector3(0, 1.2f, 0));
        await Wait(0.5);
        await Shot("yakin");
        // Kalkma: etki bitti, ölünce hepsi kalkar.
        DurumIsaretleri.Uygula(kisiler[2], new string[0], boy, false);
        DurumIsaretleri.Uygula(kisiler[3], buff[3], boy, true);
        await Wait(0.2);
        Bak(Sayi(kisiler[2]) == 0 && Sayi(kisiler[3]) == 0, $"etki bitince ve ölünce işaret kalmadı ({Sayi(kisiler[2])}, {Sayi(kisiler[3])})");
        for (int i = 0; i < 5; i++) DurumIsaretleri.Uygula(kisiler[i], null, boy, true);

        // Özel saldırılar.
        cam.Position = new Vector3(0, 2.2f, 8f);
        cam.LookAt(stage.Position + new Vector3(0, 0.8f, 0));
        await Wait(0.3);
        Bak(ElementFx.OzelVurus(stage, "atilim", kisiler[0], boy, false), "Atılım özel efekt");
        Bak(ElementFx.OzelVurus(stage, "arkadan_vurus", kisiler[1], boy, false), "Arkadan Vuruş özel efekt");
        Bak(ElementFx.OzelVurus(stage, "golge_vurusu", kisiler[2], boy, true), "Gölge Vuruşu özel efekt");
        Bak(!ElementFx.OzelVurus(stage, "yarma", kisiler[2], boy, false), "Yarma özel değil (ışıltı)");
        ElementFx.TozBulutu(kisiler[3].GetParent(), kisiler[3].GlobalPosition + new Vector3(0, boy * 0.85f, 0), boy);
        ElementFx.YerSarsintisi(stage, kisiler[4].GlobalPosition, 5f);
        await Wait(0.1);
        await Shot("ozel_1");
        await Wait(0.2);
        await Shot("ozel_2");
        await Wait(1.5);
        Bak(FxOmur.Aktif == 0, $"kalan efekt {FxOmur.Aktif}");
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA: {hata} denetim tutmadı");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }

    /// --skill-animasyon: Mixamo skill klipleri (0.82.0). Her sınıfın insan ve elf karakteri yan yana; yetenekler.yaml'da
    /// anim: yazılı her klip vuruş anında (Animasyonlar/vurus.json) dondurulur: önden, yandan, üst gövde ve ayaklar yakın.
    async Task SkillAnimTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        string yaml = ProjectSettings.GlobalizePath("res://") + "../server/data/yetenekler.yaml";
        var clips = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.List<string>>>();
        string kod = null, sinif = null;
        foreach (var line in System.IO.File.ReadAllLines(yaml))
        {
            var t = line.Trim();
            if (t.StartsWith("- kod:")) { kod = t.Substring(6).Trim(); sinif = null; }
            else if (t.StartsWith("sinif:")) sinif = t.Substring(6).Trim();
            else if (t.StartsWith("anim:") && kod != null && sinif != null)
            {
                string clip = t.Substring(5).Split('#')[0].Trim();
                if (!clips.ContainsKey(sinif)) clips[sinif] = new();
                if (!clips[sinif].ContainsKey(clip)) clips[sinif][clip] = new();
                clips[sinif][clip].Add(kod);
            }
        }
        string only = null;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--sinif=")) only = a.Substring(8);
        var stage = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(stage);
        stage.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(30, 30), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.42f, 0.30f) } },
        });
        var cam = new Camera3D { Fov = 40 };
        stage.AddChild(cam);
        cam.MakeCurrent();
        var siniflar = new[] { ("savasci", CharacterClass.ClassWarrior, "kilic_runlu", "#6a8ae0"), ("cevik", CharacterClass.ClassRogue, "hancer_kizil", "#4a7ad0"),
            ("buyucu", CharacterClass.ClassMage, "asa_kizil", "#4a7ad0"), ("saglikci", CharacterClass.ClassPriest, "topuz_kizil", "#4a7ad0") };
        int hata = 0, toplam = 0;
        foreach (var (ad, cls, silah, renk) in siniflar)
        {
            if (only != null && System.Array.IndexOf(only.Split(','), ad) < 0) continue;
            if (!clips.TryGetValue(ad, out var liste)) continue;
            var views = new System.Collections.Generic.List<CharacterView>();
            foreach (var (race, x) in new[] { (Faction.First, -0.9f), (Faction.Second, 0.9f) })
            {
                var v = new CharacterView { Name = $"{ad}_{race}" };
                stage.AddChild(v);
                v.Position = new Vector3(x, 0, 0);
                v.Setup(cls, race);
                v.SetWeaponLook(silah, new Color(renk), false);
                views.Add(v);
            }
            await Wait(0.5);
            foreach (var (clip, skills) in liste)
            {
                toplam++;
                float len = 0, at = 0;
                foreach (var v in views)
                {
                    if (!v.HasSkillClip(clip)) { GD.Print($"[OTO-TEST] HATA {v.Name}: klip yok {clip}"); hata++; continue; }
                    var tm = CharacterView.DevClipTiming(ad, clip);
                    at = tm?.vurus ?? 0;
                    len = v.DevPlayClipRaw(clip, at);
                    v.RotationDegrees = Vector3.Zero;
                }
                GD.Print($"[OTO-TEST] klip {ad}/{clip} ({string.Join(",", skills)}): {len:0.00} sn, vuruş {at:0.00} sn");
                await Wait(0.3);
                // Gövde yönü (Hips'in önü, dünya) ve sağ elin yüksekliği: iki ırkta aynı olmalı.
                foreach (var v in views)
                {
                    var sk = v.FindChildren("*", "Skeleton3D", true, false);
                    if (sk.Count == 0) continue;
                    var s3 = (Skeleton3D)sk[0];
                    var hip = s3.GlobalTransform * s3.GetBoneGlobalPose(s3.FindBone("Hips"));
                    var hand = s3.GlobalTransform * s3.GetBoneGlobalPose(s3.FindBone("RightHand"));
                    var fwd = hip.Basis.Z.Normalized();
                    GD.Print($"[OTO-TEST]   {v.Name}: kalça önü ({fwd.X:0.00},{fwd.Z:0.00}) sağ el y={hand.Origin.Y - v.GlobalPosition.Y:0.00}");
                    if (OS.GetCmdlineUserArgs().Contains("--ayrinti"))
                        foreach (var bn in new[] { "Spine02", "Spine01", "Spine", "neck", "Head", "RightArm", "RightForeArm", "LeftArm" })
                        {
                            var bp = s3.GlobalTransform * s3.GetBoneGlobalPose(s3.FindBone(bn));
                            var f = bp.Basis.Z.Normalized(); var u = bp.Basis.Y.Normalized();
                            GD.Print($"[OTO-TEST]     {bn}: z=({f.X:0.00},{f.Y:0.00},{f.Z:0.00}) y=({u.X:0.00},{u.Y:0.00},{u.Z:0.00})");
                        }
                }
                cam.Position = new Vector3(0, 1.1f, 5.2f);
                cam.LookAt(stage.Position + new Vector3(0, 0.95f, 0));
                await Shot($"{ad}_{clip}_onden");
                foreach (var v in views) v.RotationDegrees = new Vector3(0, 90, 0);
                await Wait(0.2);
                await Shot($"{ad}_{clip}_yandan");
                foreach (var v in views) v.RotationDegrees = Vector3.Zero;
                cam.Position = new Vector3(0, 1.45f, 2.5f);
                cam.LookAt(stage.Position + new Vector3(0, 1.3f, 0));
                await Wait(0.2);
                await Shot($"{ad}_{clip}_ust_govde");
                cam.Position = new Vector3(0, 0.35f, 2.4f);
                cam.LookAt(stage.Position + new Vector3(0, 0.2f, 0));
                await Wait(0.2);
                await Shot($"{ad}_{clip}_ayaklar");
            }
            foreach (var v in views) v.QueueFree();
            await Wait(0.2);
        }
        GD.Print($"[OTO-TEST] {toplam} klip, {hata} hata");
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : "[OTO-TEST] HATA");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }

    /// Menü → Ayarlar: her grafik kalitesini uygula, değerleri yaz, ekran görüntüsü al.
    async Task GraphicsTest(GameUI ui)
    {
        ui.Hud.ToggleMenu();
        await Wait(0.5);
        await Shot("menu");
        ui.Hud.OpenSettings();
        await Wait(0.5);
        await Shot("ayarlar");
        ui.Hud.SettingsView.Goster(SettingsPanel.Sayfa.Tesekkur);
        await Wait(0.3);
        await Shot("tesekkurler");
        ui.Hud.CloseSettings();
        foreach (var lv in new[] { GraphicsQuality.Level.Yuksek, GraphicsQuality.Level.Dengeli, GraphicsQuality.Level.PilTasarrufu })
        {
            GraphicsQuality.Set(lv);
            await Wait(1.0);
            var vp = GetTree().Root;
            var sun = GraphicsQuality.Sun;
            GD.Print($"[OTO-TEST] grafik {lv}: fps={Engine.MaxFps} olcek={vp.Scaling3DScale} buyutme={vp.Scaling3DMode} " +
                $"fsrKeskinlik={vp.FsrSharpness} msaa={vp.Msaa3D} golge={sun?.ShadowEnabled} mod={sun?.DirectionalShadowMode} " +
                $"keskin={GraphicsQuality.KeskinlestirmeAcik} cizici={GraphicsQuality.Cizici} fpsOlculen={Engine.GetFramesPerSecond()}");
            float beklenenOlcek = lv switch
            {
                GraphicsQuality.Level.Yuksek => 1f,
                GraphicsQuality.Level.Dengeli => 0.85f,
                _ => 0.8f,
            };
            if (!Mathf.IsEqualApprox(vp.Scaling3DScale, beklenenOlcek))
                throw new Exception($"grafik {lv}: ölçek {vp.Scaling3DScale}, beklenen {beklenenOlcek}");
            // 1'in altında Forward+'ta FSR, Mobile/OpenGL'de Bilinear + keskinleştirme (Düşük kademede yok); 1'de Bilinear, keskinleştirme yok.
            bool kucuk = beklenenOlcek < 1f;
            var beklenenMod = kucuk && GraphicsQuality.FsrVar ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
            if (vp.Scaling3DMode != beklenenMod)
                throw new Exception($"grafik {lv}: büyütme {vp.Scaling3DMode}, beklenen {beklenenMod}");
            if (GraphicsQuality.KeskinlestirmeAcik != (kucuk && lv != GraphicsQuality.Level.PilTasarrufu && !GraphicsQuality.FsrVar))
                throw new Exception($"grafik {lv}: keskinleştirme {GraphicsQuality.KeskinlestirmeAcik}");
            // Arayüz (2B) tam çözünürlükte kalır: yalnız 3B ölçek değişir.
            if (vp.ContentScaleMode != Window.ContentScaleModeEnum.CanvasItems || !Mathf.IsEqualApprox(vp.ContentScaleFactor, 1f))
                throw new Exception($"grafik {lv}: arayüz ölçeği değişti ({vp.ContentScaleMode}, {vp.ContentScaleFactor})");
            await Shot("grafik_" + lv);
        }
        GraphicsQuality.Set(GraphicsQuality.Level.Dengeli);
        if (Settings.GraphicsLevel != 1) throw new Exception("ayar kaydedilmedi");
        GD.Print("[OTO-TEST] BAŞARILI");
    }

    /// Otomatik grafik seçimi (GrafikIzleyici.cs): ilk girişteki ölçüm, düşük FPS önerisi ve ısınma önerisi.
    /// Ölçüm gerçek FPS'le yapılır; öneriler için FPS ve termal durum taklit edilir (TestFps, TestIsi).
    async Task GrafikOtoTest(GameUI ui)
    {
        var gi = GrafikIzleyici.Instance ?? throw new Exception("GrafikIzleyici yok");
        for (int i = 0; i < 1200 && gi.OlcumSuruyor; i++) await Wait(0.1);
        if (gi.OlcumSuruyor) throw new Exception("ilk giriş ölçümü bitmedi");
        GD.Print($"[OTO-TEST] otomatik seçim: {GraphicsQuality.Current}, ölçülen {Settings.GraphicsAutoFps:0.0} FPS");
        await Shot("otomatik_secim");
        ui.Hud.ToggleMenu();
        await Wait(0.3);
        ui.Hud.OpenSettings();
        await Wait(0.5);
        await Shot("ayarlar_otomatik");
        ui.Hud.CloseSettings();
        await Wait(0.3);

        async Task Soru(string ad, GraphicsQuality.Level bas, GraphicsQuality.Level beklenen)
        {
            GraphicsQuality.Set(bas);
            Settings.GraphicsAutoFps = -1;   // oyuncu seçmiş gibi: oyun seçtiyse sormadan iner
            gi.AkiciSifirla();
            gi.SoruSifirla();
            for (int i = 0; i < 900 && ui.MessageTitle == ""; i++) await Wait(0.1);
            if (ui.MessageTitle == "") throw new Exception(ad + ": soru gelmedi");
            await Shot(ad);
            ui.PressMessageOk();
            await Wait(0.5);
            GD.Print($"[OTO-TEST] {ad}: {bas} → {GraphicsQuality.Current}");
            if (GraphicsQuality.Current != beklenen) throw new Exception($"{ad}: kademe {GraphicsQuality.Current}, beklenen {beklenen}");
        }
        GrafikIzleyici.TestFps = 20f;
        await Soru("dusuk_fps_sorusu", GraphicsQuality.Level.Yuksek, GraphicsQuality.Level.Dengeli);
        GrafikIzleyici.TestFps = 60f;
        // "Isınınca otomatik düşür" kapalıyken eski davranış: soru.
        Settings.IsinmaOto = false;
        GrafikIzleyici.TestIsi = 2;
        await Soru("isinma_sorusu", GraphicsQuality.Level.Dengeli, GraphicsQuality.Level.PilTasarrufu);
        GrafikIzleyici.TestIsi = null;

        await IsinmaOtoTest(ui, gi);
        await TelefonTavanTest(gi);

        GrafikIzleyici.TestFps = null;
        GrafikIzleyici.TestIsi = null;
        GrafikIzleyici.TestIsiAralik = null;
        GraphicsQuality.Set(GraphicsQuality.Level.Dengeli);
        GD.Print("[OTO-TEST] BAŞARILI");
    }

    /// Telefonda otomatik seçim en çok Orta; eski otomatik Yüksek Orta'ya iner, oyuncunun seçtiği Yüksek kalır.
    /// Termal durum 0 iken bile headroom (TestPay) 0,85'te kısar, 1,0'da FPS 30 yapar, 0,80'de beklemede kalır.
    async Task TelefonTavanTest(GrafikIzleyici gi)
    {
        void Check(bool ok, string what)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA ")} telefon: {what} (ölçek {GraphicsQuality.EtkinOlcek:0.00}, fps {Engine.MaxFps}, kayıtlı {GraphicsQuality.Current})");
            if (!ok) throw new Exception("telefon: " + what);
        }
        float eski = Settings.GraphicsAutoFps;
        Check(GrafikIzleyici.OtoKademe(60) == GraphicsQuality.Level.Yuksek, "masaüstünde 60 FPS → Yüksek");
        GrafikIzleyici.TestTelefon = true;
        Check(GrafikIzleyici.OtoKademe(60) == GraphicsQuality.Level.Dengeli, "telefonda 60 FPS → Orta");
        Check(GrafikIzleyici.OtoKademe(20) == GraphicsQuality.Level.PilTasarrufu, "telefonda 20 FPS → Düşük");
        GraphicsQuality.Set(GraphicsQuality.Level.Yuksek);
        Settings.GraphicsAutoFps = -1;
        Check(!gi.OtoTavanUygula() && GraphicsQuality.Current == GraphicsQuality.Level.Yuksek, "oyuncunun seçtiği Yüksek kaldı");
        Settings.GraphicsAutoFps = 60;
        Check(gi.OtoTavanUygula() && GraphicsQuality.Current == GraphicsQuality.Level.Dengeli, "eski otomatik Yüksek → Orta");
        await Wait(1);
        await Shot("telefon_orta_notu");

        gi.IsiSifirla();
        GrafikIzleyici.TestIsiAralik = 1.0;
        GrafikIzleyici.TestIsi = 0;
        GrafikIzleyici.TestPay = 0.80f;
        await Wait(3);
        Check(!GrafikIzleyici.SinirVar, "headroom 0,80'de kısma yok");
        GrafikIzleyici.TestPay = 0.88f;
        for (int i = 0; i < 100 && !GrafikIzleyici.SinirVar; i++) await Wait(0.1);
        Check(GraphicsQuality.EtkinOlcek < 0.851f - 0.05f && Engine.MaxFps == 60, "durum 0, headroom 0,88 → ölçek indi");
        GrafikIzleyici.TestPay = 0.80f;
        await Wait(2);
        float olcek = GraphicsQuality.EtkinOlcek;
        await Wait(65);
        Check(Mathf.IsEqualApprox(GraphicsQuality.EtkinOlcek, olcek), "headroom 0,80'de 65 sn: ne indi ne döndü");
        GrafikIzleyici.TestPay = 1.02f;
        await Wait(3);
        Check(Engine.MaxFps == 30, "headroom 1,02 → FPS 30");
        GrafikIzleyici.TestPay = 0.5f;
        for (int i = 0; i < 900 && GrafikIzleyici.SinirVar; i++) await Wait(0.1);
        Check(!GrafikIzleyici.SinirVar && Engine.MaxFps == 60, "headroom 0,50 → Orta'ya döndü");

        GrafikIzleyici.TestPay = null;
        GrafikIzleyici.TestTelefon = false;
        Settings.GraphicsAutoFps = eski;
    }

    /// Isınınca otomatik düşür (açık): termal 2 → ölçek 0,1 adımlarla 0,6'ya, soru yok, kayıtlı kademe aynı;
    /// dipte hâlâ 2 ise ya da termal 3 → FPS 30; termal 0 → 60 sn sonra adım adım Yüksek'e dönüş. Okuma aralığı 1 sn'ye kısaltılır.
    async Task IsinmaOtoTest(GameUI ui, GrafikIzleyici gi)
    {
        var vp = GetTree().Root;
        void Check(bool ok, string what)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA ")} ısınma: {what} (ölçek {vp.Scaling3DScale:0.00}, " +
                     $"büyütme {vp.Scaling3DMode}, keskin {GraphicsQuality.KeskinlestirmeAcik}, fps {Engine.MaxFps}, kayıtlı {GraphicsQuality.Current})");
            if (!ok) throw new Exception("ısınma: " + what);
        }
        Settings.IsinmaOto = true;
        GraphicsQuality.Set(GraphicsQuality.Level.Yuksek);
        gi.SoruSifirla();
        gi.IsiSifirla();
        GrafikIzleyici.TestIsiAralik = 1.0;
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 1f) && Engine.MaxFps == 60, "başlangıç Yüksek 1,0 / 60");
        // Ölçek 1'in altında Forward+'ta FSR, Mobile/OpenGL'de Bilinear + keskinleştirme; 1'de Bilinear, keskinleştirme yok.
        // Isınma sınırı ölçeği değiştirince de aynı kural.
        var fsr = GraphicsQuality.FsrVar ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        bool keskin = !GraphicsQuality.FsrVar;
        Check(vp.Scaling3DMode == Viewport.Scaling3DModeEnum.Bilinear && !GraphicsQuality.KeskinlestirmeAcik,
            "ölçek 1,0'da Bilinear, keskinleştirme yok");

        GrafikIzleyici.TestIsi = 2;
        var adimlar = new System.Collections.Generic.List<float> { vp.Scaling3DScale };
        bool notGoruldu = false;
        for (int i = 0; i < 200 && vp.Scaling3DScale > 0.601f; i++)
        {
            await Wait(0.1);
            if (adimlar.Count == 0 || !Mathf.IsEqualApprox(adimlar[^1], vp.Scaling3DScale)) adimlar.Add(vp.Scaling3DScale);
            if (ui.ToastText == GrafikIzleyici.IsiNotu && !notGoruldu) { notGoruldu = true; await Shot("isinma_not"); }
        }
        GD.Print("[OTO-TEST] ısınma adımları: " + string.Join(" → ", adimlar.ConvertAll(a => a.ToString("0.00"))));
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.6f), "durum 2'de ölçek 0,6'ya indi");
        Check(vp.Scaling3DMode == fsr && GraphicsQuality.KeskinlestirmeAcik == keskin,
            $"ölçek 0,6'da büyütme {fsr}, keskinleştirme {keskin}");
        Check(adimlar.Count == 5, "0,1 adımlarla indi (1,0 0,9 0,8 0,7 0,6)");
        Check(notGoruldu, "ekranda ısınma notu çıktı");
        Check(ui.MessageTitle == "", "soru sorulmadı");
        Check(GraphicsQuality.Current == GraphicsQuality.Level.Yuksek && Settings.GraphicsLevel == 2, "kayıtlı kademe değişmedi");
        Check(Engine.MaxFps == 60, "ölçek 0,6'ya inene kadar FPS aynı");
        await Wait(3);
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.6f), "0,6'nın altına inmedi");
        Check(Engine.MaxFps == 30, "ölçek dipte ve hâlâ sıcakken FPS 30");

        GrafikIzleyici.TestIsi = 3;
        await Wait(2.5);
        Check(Engine.MaxFps == 30, "durum 3'te FPS 30");
        await Shot("isinma_durum3");
        // Sınır varken kademe değiştirmek sınırı bozmaz.
        GraphicsQuality.Set(GraphicsQuality.Level.Dengeli);
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.6f) && Engine.MaxFps == 30, "kademe değişince sınır sürdü");
        Check(vp.Scaling3DMode == fsr && GraphicsQuality.KeskinlestirmeAcik == keskin, "kademe değişince büyütme modu kaldı");
        GraphicsQuality.Set(GraphicsQuality.Level.Yuksek);

        GrafikIzleyici.TestIsi = 0;
        double t0 = _oyunSaati;
        await Wait(55);
        Check(Mathf.IsEqualApprox(vp.Scaling3DScale, 0.6f) && Engine.MaxFps == 30, "soğuduktan 55 sn sonra henüz dönmedi");
        adimlar.Clear();
        adimlar.Add(vp.Scaling3DScale);
        double ilkAdim = -1;
        for (int i = 0; i < 300 && GrafikIzleyici.SinirVar; i++)
        {
            await Wait(0.1);
            if (ilkAdim < 0 && vp.Scaling3DScale > 0.601f) ilkAdim = _oyunSaati - t0;
            if (adimlar.Count == 0 || !Mathf.IsEqualApprox(adimlar[^1], vp.Scaling3DScale)) adimlar.Add(vp.Scaling3DScale);
        }
        GD.Print($"[OTO-TEST] geri dönüş: ilk adım {ilkAdim:0.0} sn (oyun saati), adımlar " +
                 string.Join(" → ", adimlar.ConvertAll(a => a.ToString("0.00"))));
        Check(ilkAdim >= 59 && ilkAdim < 63, "geri dönüş 60 sn sonra başladı");
        Check(!GrafikIzleyici.SinirVar && Mathf.IsEqualApprox(vp.Scaling3DScale, 1f) && Engine.MaxFps == 60,
            "adım adım Yüksek'e döndü (1,0 / 60)");
        Check(adimlar.Count == 5, "0,1 adımlarla döndü");
        Check(vp.Scaling3DMode == Viewport.Scaling3DModeEnum.Bilinear && !GraphicsQuality.KeskinlestirmeAcik,
            "1,0'a dönünce Bilinear, keskinleştirme kapandı");
        Check(GraphicsQuality.Current == GraphicsQuality.Level.Yuksek, "kayıtlı kademe hâlâ Yüksek");

        // Anahtar kapatılınca sınır hemen kalkar.
        GrafikIzleyici.TestIsi = 3;
        for (int i = 0; i < 30 && Engine.MaxFps != 30; i++) await Wait(0.1);
        Check(GrafikIzleyici.SinirVar, "yeniden ısındı");
        GrafikIzleyici.TestIsi = null;   // kapalıyken eski soru tetiklenmesin
        Settings.IsinmaOto = false;
        await Wait(0.5);
        Check(!GrafikIzleyici.SinirVar && Mathf.IsEqualApprox(vp.Scaling3DScale, 1f) && Engine.MaxFps == 60,
            "anahtar kapanınca sınır kalktı");
        Settings.IsinmaOto = true;
        ui.Hud.ToggleMenu();
        await Wait(0.3);
        ui.Hud.OpenSettings();
        await Wait(0.5);
        await Shot("ayarlar_isinma_anahtari");
        ui.Hud.CloseSettings();
        await Wait(0.3);
    }

    // ------------------------------------------------------------ Demirci: takı birleştirme ve set kartı

    /// Takı birleştirme (birlestirme.yaml): GM karakteriyle (--isim=Yavuz) 3 Kor Kalbi Kolye + Accessory Scroll alır,
    /// Ek yuvalara koyar, Birleştir'e basar; sonra 2 Efsane parçası giyip set kartını gösterir.
    async Task SmithMergeTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Inventory == null; i++) await Wait(0.1);
        async Task Gm(string cmd) { client.SendChat(ChatChannel.ChatLocal, cmd); await Wait(1.0); }
        void Check(bool ok, string what)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA ")} {what}");
            if (!ok) throw new Exception(what);
        }
        int Bag(string id, int plus = 0)
        {
            foreach (var st in client.Inventory.Items) if (st.ItemId == id && st.Plus == plus) return st.Slot;
            return -1;
        }
        await Gm("/temizle");
        await Gm("/gold 50000000");
        for (int i = 0; i < 3; i++) await Gm("/ver kor_kalbi_kolye");
        await Gm("/ver birlestirme_parsomen 2");
        await Gm("/ver bakir_yuzuk");
        var npc = Nearest(EntityKind.Npc, x => x.TypeId == "demirci");
        if (npc == null) throw new Exception("Demirci görünmüyor");
        await WalkTo(npc.GlobalPosition, 3f);
        foreach (var dz in new[] { 24f, -24f, 40f, -40f })
        {
            if (PlayerCombat.Instance.NearNpc("demirci")) break;
            await WalkTo(LocalPlayer.Instance.GlobalPosition + new Vector3(0, 0, dz), 2f);
            await WalkTo(npc.GlobalPosition + new Vector3(0, 0, dz), 2f);
            await WalkTo(npc.GlobalPosition, 3f);
        }
        await Wait(1.0);
        ui.Hud.OpenSmith();
        var smith = ui.Hud.Smith;
        await Wait(0.6);
        if (!smith.Visible) throw new Exception("Demirci penceresi açılmadı");

        // Dükkân takısı Ek yuvaya girmez.
        smith.TapBag(Bag("bakir_yuzuk"));
        await Wait(0.3);
        Check(string.IsNullOrEmpty(smith.SlotOf(SmithWindow.SlotKind.Extra).ItemId), "Bakır Yüzük Ek yuvaya girmedi");
        if (ui.Hud.Popup != null) ui.Hud.Popup.Visible = false;
        // Üç kolye ve Accessory Scroll.
        foreach (var st in client.Inventory.Items)
            if (st.ItemId == "kor_kalbi_kolye") { smith.TapBag(st.Slot); await Wait(0.2); }
        await Wait(0.3);
        Check(smith.UpgradeButton.Disabled && smith.UpgradeButton.Text.StartsWith("Birleştir"), "Scroll yokken Birleştir kapalı");
        smith.TapBag(Bag("birlestirme_parsomen"));
        await Wait(0.4);
        Check(!smith.UpgradeButton.Disabled, $"3 kolye + Accessory Scroll ile Birleştir açık: {smith.UpgradeButton.Text}");
        await Shot("birlestir_hazir");
        smith.PressUpgrade();
        await Wait(0.5);
        while (smith.Busy) await Wait(0.1);
        await Wait(0.4);
        await Shot("birlestir_sonuc");
        Check(Bag("kor_kalbi_kolye", 1) >= 0 && Bag("kor_kalbi_kolye", 0) < 0, "çantada tek +1 Kor Kalbi Kolye kaldı");
        Check(smith.BannerText.Contains("+1") || smith.InfoText.Contains("+1 Kor Kalbi Kolye"), $"sonuç +1: {smith.InfoText}");
        smith.Close();
        await Wait(0.5);

        // +1 kolyenin kartı.
        ui.Hud.Inventory.Open();
        await Wait(0.5);
        ui.Hud.Inventory.SlotPressed(Bag("kor_kalbi_kolye", 1));
        await Wait(0.6);
        await Shot("arti1_kolye_karti");
        if (ui.Hud.Popup != null) ui.Hud.Popup.Visible = false;

        // Set kartı: 2 Efsane parçası giyili (Savaşçı: Şövalye).
        string pre = (client.World?.Character?.Class ?? CharacterClass.ClassWarrior) switch
        {
            CharacterClass.ClassRogue => "akinci", CharacterClass.ClassMage => "kam", CharacterClass.ClassPriest => "otaci", _ => "alp",
        };
        await Gm($"/ver efsane_{pre}_kemeri");
        await Gm($"/ver efsane_{pre}_kupesi");
        await Gm($"/ver efsane_{pre}_yuzugu");
        client.UseItem(Bag($"efsane_{pre}_kemeri"));
        await Wait(0.8);
        client.UseItem(Bag($"efsane_{pre}_kupesi"));
        await Wait(0.8);
        ui.Hud.Inventory.Refresh();
        await Wait(0.5);
        ui.Hud.Inventory.SlotPressed(Bag($"efsane_{pre}_yuzugu"));
        await Wait(0.6);
        await Shot("set_karti");
        ui.Hud.Popup.Visible = false;

        // İki yüzük yuvası doluyken "Tak" zayıf olanı değiştirir; yuvaya sürüklenince o yuvadaki değişir.
        string Yuva(EquipSlot y)
        {
            foreach (var e in client.Inventory.Equipped) if (e.Slot == y) return e.ItemId;
            return "";
        }
        async Task Tak(string kod)
        {
            await Gm("/ver " + kod);
            foreach (var s in client.Inventory.Items) if (s.ItemId == kod) { OneriKarti.Tak(s); break; }
            await Wait(0.8);
        }
        await Tak($"efsane_{pre}_yuzugu");
        await Tak("bakir_yuzuk");
        await Tak("yakut_platin_yuzuk");
        Check(Yuva(EquipSlot.EquipRing1) == $"efsane_{pre}_yuzugu" && Yuva(EquipSlot.EquipRing2) == "yakut_platin_yuzuk", "zayıf yüzük değişti, güçlüsü kaldı");
        client.Equip(Bag("bakir_yuzuk"), EquipSlot.EquipRing1);
        await Wait(0.8);
        Check(Yuva(EquipSlot.EquipRing1) == "bakir_yuzuk", "seçilen yuvaya takıldı");
        GD.Print("[OTO-TEST] birleştirme testi bitti");
    }

    // ------------------------------------------------------------ Demirci (yuvalı yükseltme penceresi)

    /// Demirci: GM karakteriyle (--isim=Yavuz) eşya, parşömen, tılsım ve Gold alır; yuvalara koyar; yanlış parşömen,
    /// yetersiz Gold, tılsımsız +4 onayı ve başarı/düşme/yanma sonuçlarını dener. Her basışta animasyon boyunca
    /// pencerenin hiç değişmediğini (sunucunun yeni çantası gelmiş olsa bile) denetler.
    async Task SmithTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Inventory == null; i++) await Wait(0.1);
        async Task Gm(string cmd) { client.SendChat(ChatChannel.ChatLocal, cmd); await Wait(1.0); }
        await Gm("/temizle");
        await Gm("/gold 50000000");
        for (int i = 0; i < 3; i++) await Gm("/ver suvari_kilici");
        await Gm("/ver hafif_parsomen 300");
        await Gm("/ver orta_parsomen 5");
        await Gm("/ver koruma_tilsimi 40");
        await Gm("/ver can iksiri 20");
        var npc = Nearest(EntityKind.Npc, x => x.TypeId == "demirci");
        if (npc == null) throw new Exception("Demirci görünmüyor");
        await WalkTo(npc.GlobalPosition, 3f);
        // Meydandaki çeşme yolu kesebilir: kuzeyden ya da güneyden dolaş.
        foreach (var dz in new[] { 24f, -24f, 40f, -40f })
        {
            if (PlayerCombat.Instance.NearNpc("demirci")) break;
            await WalkTo(LocalPlayer.Instance.GlobalPosition + new Vector3(0, 0, dz), 2f);
            await WalkTo(npc.GlobalPosition + new Vector3(0, 0, dz), 2f);
            await WalkTo(npc.GlobalPosition, 3f);
        }
        await Wait(1.0);
        // NPC'ye dokununca açılan yol: PlayerCombat → Hud.OpenSmith().
        ui.Hud.OpenSmith();
        var smith = ui.Hud.Smith;
        await Wait(0.6);
        if (!smith.Visible) throw new Exception("Demirci penceresi açılmadı");
        await Shot("demirci_acik");

        int Bag(string id, int minPlus = 0)
        {
            foreach (var st in client.Inventory.Items) if (st.ItemId == id && st.Plus >= minPlus) return st.Slot;
            return -1;
        }
        int Fresh()
        {
            foreach (var st in client.Inventory.Items) if (st.ItemId == "suvari_kilici" && st.Plus == 0) return st.Slot;
            return -1;
        }
        string Inv()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var st in client.Inventory.Items) sb.Append($"{st.Slot}:{st.ItemId}+{st.Plus}x{st.Count};");
            return sb.ToString();
        }
        void Check(bool ok, string what)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA ")} {what}");
            if (!ok) throw new Exception(what);
        }

        // Yanlış eşya yuvaya girmez: iksiri Eşya yuvasına sürükle.
        await HoldDrag(smith.BagSlot(Bag("kucuk_can_iksiri")), smith.SlotOf(SmithWindow.SlotKind.Item));
        Check(string.IsNullOrEmpty(smith.SlotOf(SmithWindow.SlotKind.Item).ItemId), "iksir Eşya yuvasına girmedi");
        // Kılıcı sürükle, Orta parşömeni (yanlış) Parşömen yuvasına sürükle.
        int sword = Bag("suvari_kilici");
        await HoldDrag(smith.BagSlot(sword), smith.SlotOf(SmithWindow.SlotKind.Item));
        Check(smith.SlotOf(SmithWindow.SlotKind.Item).ItemId == "suvari_kilici", "kılıç sürükleyerek Eşya yuvasına kondu");
        await HoldDrag(smith.BagSlot(Bag("orta_parsomen")), smith.SlotOf(SmithWindow.SlotKind.Scroll));
        await Wait(0.3);
        Check(smith.ScrollFrameRed && smith.Hint.Contains("Low Class") && smith.UpgradeButton.Disabled,
            $"yanlış parşömen: yuva kırmızı, yazı \"{smith.Hint}\", Yükselt kapalı");
        await Shot("yanlis_parsomen");
        // Kılıcı Parşömen yuvasına sürüklemek reddedilir.
        await HoldDrag(smith.BagSlot(Bag("koruma_tilsimi")), smith.SlotOf(SmithWindow.SlotKind.Scroll));
        Check(smith.SlotOf(SmithWindow.SlotKind.Scroll).ItemId == "orta_parsomen", "tılsım Parşömen yuvasına girmedi");
        // Ek yuvalar kilitli.
        // Doğru parşömene dokun: Parşömen yuvasındakinin yerine geçer.
        smith.TapBag(Bag("hafif_parsomen"));
        await Wait(0.3);
        Check(!smith.ScrollFrameRed && !smith.UpgradeButton.Disabled, "Hafif parşömen konunca Yükselt açık");

        // Gold yetmiyor.
        await Gm("/gold 3");
        await Wait(0.5);
        Check(smith.UpgradeButton.Disabled && smith.InfoText.Contains("Gold yetmiyor") && smith.InfoText.Contains("ff6b6b"),
            "Gold yetmeyince ücret kırmızı, Yükselt kapalı");
        await Shot("gold_yetmiyor");
        await Gm("/gold 50000000");
        await Wait(0.5);
        Check(!smith.UpgradeButton.Disabled, "Gold gelince Yükselt yeniden açık");
        await Shot("hazir");

        void Put(SmithWindow.SlotKind k, string id)
        {
            if (string.IsNullOrEmpty(smith.SlotOf(k).ItemId)) smith.TapBag(Bag(id));
        }
        var seen = new System.Collections.Generic.HashSet<string>();
        int shotsDuring = 0;

        // Bir basış: animasyon boyunca pencerenin parmak izi sabit kalmalı. Sonuç: "basari" | "dustu" | "yandi".
        async Task<string> Attempt(string tag)
        {
            string inv0 = Inv();
            var fpBefore = smith.Fingerprint();
            smith.PressUpgrade();
            await Wait(0.05);
            if (ui.MessageTitle != "")
            {
                Check(ui.MessageTitle == "Eşya yanabilir", "tılsımsız +4 ve üstünde onay soruldu");
                if (!seen.Contains("onay")) { seen.Add("onay"); await Shot("tilsimsiz_onay"); }
                ui.PressMessageOk();
                await Wait(0.05);
            }
            Check(smith.Busy, "animasyon başladı");
            string fp0 = smith.Fingerprint();
            bool serverDone = false;
            double t = 0;
            ulong t0 = Time.GetTicksMsec();
            bool shot = false;
            while (smith.Busy)
            {
                await Wait(0.1);
                t = (Time.GetTicksMsec() - t0) / 1000.0;
                if (!smith.Busy) break;
                if (Inv() != inv0) serverDone = true;
                if (smith.Fingerprint() != fp0) throw new Exception($"animasyon sırasında ({t:0.0} sn) pencere değişti");
                // Kapatma ve geri tuşu işe yaramamalı.
                smith.Close();
                ui.Hud.OnBack();
                if (!smith.Visible) throw new Exception("animasyon sırasında pencere kapandı");
                if (!shot && t >= 1.5 && shotsDuring < 3) { shot = true; shotsDuring++; await Shot($"{tag}_animasyon"); }
            }
            GD.Print($"[OTO-TEST] animasyon {smith.LastAnimSeconds:0.0} sn (gerçek {t:0.0} sn), sunucu sonucu animasyon bitmeden geldi: {serverDone}");
            Check(smith.LastAnimSeconds >= SmithWindow.AnimSeconds, $"animasyon ~3 sn sürdü ({smith.LastAnimSeconds:0.0})");
            Check(serverDone, "sunucu sonucu animasyon sırasında geldi ama pencere değişmedi");
            string b = smith.BannerText;
            string r = b.StartsWith("Başarılı") ? "basari" : b.Contains("düştü") ? "dustu" : b.Contains("yandı") ? "yandi" : "?";
            GD.Print($"[OTO-TEST] sonuç: {b}");
            return r;
        }

        // +1..+3 kesin başarı; parşömen her seferinde yeniden konur.
        for (int i = 0; i < 3; i++)
        {
            Put(SmithWindow.SlotKind.Scroll, "hafif_parsomen");
            await Wait(0.2);
            string r = await Attempt($"arti{i + 1}");
            Check(r == "basari", $"+{i + 1} kesin başarı");
            Check(smith.SlotOf(SmithWindow.SlotKind.Item).Plus == i + 1, $"eşya yuvada +{i + 1} olarak kaldı");
            Check(smith.SlotOf(SmithWindow.SlotKind.Scroll).ItemId == "hafif_parsomen", "sıradaki parşömen kendiliğinden kondu");
            if (i == 0) await Shot("sonuc_basari_arti1");
            if (i == 0 && Array.IndexOf(OS.GetCmdlineUserArgs(), "--kisa") >= 0)
            {
                GD.Print("[OTO-TEST] DEMİRCİ BAŞARILI (kısa)");
                return;
            }
        }

        // +4 ve üstü: başarı, tılsımla düşme ve yanmayı görene kadar dene.
        for (int n = 0; n < 60 && !(seen.Contains("basari4") && seen.Contains("dustu") && seen.Contains("yandi")); n++)
        {
            var item = smith.SlotOf(SmithWindow.SlotKind.Item);
            if (string.IsNullOrEmpty(item.ItemId))
            {
                // Yandı: yeni kılıç, +3'e kadar çıkar.
                if (Fresh() < 0) await Gm("/ver suvari_kilici");
                int s2 = Fresh();
                smith.TapBag(s2);
                for (int i = 0; i < 3; i++)
                {
                    Put(SmithWindow.SlotKind.Scroll, "hafif_parsomen");
                    smith.PressUpgrade();
                    while (smith.Busy) await Wait(0.1);
                }
                await Wait(0.3);
                continue;
            }
            if (item.Plus >= 7)
            {
                // +8 Orta parşömen ister ve şansı düşük: yeni kılıçla devam.
                if (Fresh() < 0) await Gm("/ver suvari_kilici");
                smith.TapBag(Fresh());
                continue;
            }
            bool charm = !seen.Contains("dustu") && (seen.Contains("yandi") || n % 2 == 1);
            Put(SmithWindow.SlotKind.Scroll, "hafif_parsomen");
            if (charm) Put(SmithWindow.SlotKind.Charm, "koruma_tilsimi");
            await Wait(0.3);
            int plus = item.Plus;
            if (charm && !seen.Contains("bilgi_tilsim")) { seen.Add("bilgi_tilsim"); await Shot("bilgi_tilsimli"); }
            if (!charm && !seen.Contains("bilgi_tilsimsiz")) { seen.Add("bilgi_tilsimsiz"); await Shot("bilgi_tilsimsiz"); }
            string r = await Attempt($"arti{plus + 1}{(charm ? "_tilsim" : "")}");
            string key = r == "basari" ? "basari4" : r;
            if (!seen.Contains(key))
            {
                seen.Add(key);
                await Shot("sonuc_" + key);
            }
            if (r == "dustu") Check(smith.SlotOf(SmithWindow.SlotKind.Item).Plus == plus - 1, $"tılsım: eşya +{plus - 1}'e düştü, yuvada kaldı");
            if (r == "yandi") Check(string.IsNullOrEmpty(smith.SlotOf(SmithWindow.SlotKind.Item).ItemId), "yanan eşya yuvadan ve çantadan gitti");
            if (r == "basari") Check(smith.SlotOf(SmithWindow.SlotKind.Item).Plus == plus + 1, $"başarı: yuvada +{plus + 1}");
            await Wait(0.4);
        }
        Check(seen.Contains("basari4") && seen.Contains("dustu") && seen.Contains("yandi") && seen.Contains("onay"), "bütün sonuçlar görüldü");
        await Wait(3.5);
        await Shot("son_durum");
        GD.Print("[OTO-TEST] DEMİRCİ BAŞARILI");
    }

    /// Kutu zemini ve sınıf simgesi (KutuZemini): her dereceden eşya çantada, bir de Dragonlord bilgi kartı.
    async Task ItemGradeTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 50 && client.Inventory == null; i++) await Wait(0.1);
        async Task Gm(string cmd) { client.SendChat(ChatChannel.ChatLocal, cmd); await Wait(0.5); }
        await Gm("/temizle");
        foreach (var kod in new[] {
            "gumus_plaka_zirh", "gumus_migfer", "altin_plaka_zirh", "altin_migfer", "mithril_plaka_zirh", "mithril_migfer",
            "gumus_kilic", "mithril_kilic", "gumus_hancer", "mithril_hancer", "gumus_cubbe", "altin_cubbe", "mithril_cubbe",
            "gumus_pullu_zirh", "mithril_topuz", "akrep_kabugu_zirh", "tepegoz_migferi", "alp_zirhi", "alp_yuzugu",
            "kahraman_alp_zirhi", "kahraman_kam_silahi", "efsane_alp_zirhi", "efsane_otaci_zirhi" })
            await Gm("/ver " + kod);
        await Gm("/ver kucuk_can_iksiri x37");
        await Wait(1.0);
        ui.Hud.Inventory.Open();
        await Wait(0.6);
        await Shot("canta");
        ui.Hud.Popup.Show("efsane_alp_zirhi", 1, new System.Collections.Generic.List<(string, Action)>(), 7);
        await Wait(0.4);
        await Shot("kart_dragonlord");
        ui.Hud.Popup.Show("altin_plaka_eldiven", 1, new System.Collections.Generic.List<(string, Action)>(), 0);
        await Wait(0.4);
        await Shot("kart_altin");
        // 0.270.0: takının şartı yok, kartta seviye yazmaz.
        ui.Hud.Popup.Show("yakut_goksel_yuzuk", 1, new System.Collections.Generic.List<(string, Action)>(), 0);
        await Wait(0.4);
        await Shot("kart_taki");
        ui.Hud.Popup.Show("efsane_otaci_zirhi", 1, new System.Collections.Generic.List<(string, Action)>(), 0);
        await Wait(0.4);
        await Shot("kart_saglikci");
        foreach (var kod in new[] { "yakut_goksel_yuzuk", "efsane_alp_zirhi", "efsane_alp_silahi", "efsane_otaci_zirhi", "gumus_migfer" })
            if (GameDB.Describe(GameDB.Item(kod)).Contains("seviye", StringComparison.OrdinalIgnoreCase)) throw new Exception(kod + " kartında seviye yazıyor");
        GD.Print("[OTO-TEST] EŞYA KUTULARI BAŞARILI");
    }

    async Task Shot(string name)
    {
        if (DisplayServer.GetName() == "headless") return;   // görüntüsüz (hızlı) koşu: --headless
        // --hizli: ekran yalnız resim çekilirken çizilir (yazılımsal çizimde işlemciyi boşa yormaz); 6 kare: SubViewport'lar da yetişsin.
        bool hizli = Array.IndexOf(OS.GetCmdlineUserArgs(), "--hizli") >= 0;
        RenderingServer.RenderLoopEnabled = true;
        for (int i = 0; i < (hizli ? 6 : 1); i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        if (hizli) RenderingServer.RenderLoopEnabled = false;
        string path = $"{_out}/{++_shot:00}_{name}.png";
        img.SavePng(path);
        GD.Print("[OTO-TEST] ekran: " + path);
    }
}


/// Skill ikonları vitrini (--skill-ikon): her sınıfın skill'leri, eski ve yeni ikonla, 64 ve 48 px.
public partial class SkillBoard : Control
{
    public enum Mode { Old, New, Legend }
    public Mode Show = Mode.New;

    /// 17.12.2026'dan önceki ikon eşlemesi (karşılaştırma görüntüsü için; oyunda kullanılmaz).
    static string OldIcon(string id) => id switch
    {
        "guclu_darbe" => "darbe", "yarma" => "yarma", "kahraman_vurusu" => "yildiz", "hizli_bicak" => "hancer",
        "zehirli_hancer" => "zehir", "golge_vurusu" => "golge", "ates_topu" => "ates", "buz_mizragi" => "buz",
        "alev_yagmuru" => "alev_yagmuru", "sifa" => "sifa", "kutsal_isik" => "kutsal", "toplu_sifa" => "toplu_sifa",
        "kalkan_durusu" => "kilit", "sersemletme_darbesi" => "darbe", "savas_narasi" => "yildiz", "atilim" => "kilic",
        "demir_irade" => "kilit", "yer_sarsintisi" => "yarma", "golgeye_karis" => "golge", "arkadan_vurus" => "hancer",
        "zayiflatan_kesik" => "zehir", "geri_sicrama" => "golge", "buyu_kesen_vurus" => "hancer", "kor_eden_toz" => "zehir",
        "olum_darbesi" => "golge", "donduran_dokunus" => "buz", "mana_kalkani" => "asa", "yildirim_carpmasi" => "kutsal",
        "isinlanma" => "asa", "zirh_eritme" => "ates", "buz_kafesi" => "buz", "meteor" => "alev_yagmuru",
        "kutsama" => "sifaci_can", "koruma_duasi" => "sifaci_defans", "isik_kalkani" => "kutsal", "lanet" => "zehir",
        "arindirma" => "sifa", "halsizlik" => "zehir", "diriltme" => "sifa", "kutsal_alan" => "toplu_sifa",
        _ => "darbe",
    };

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        if (Show == Mode.Legend)
        {
            DrawLegend(font);
            return;
        }
        HudArt.Text(this, Show == Mode.Old ? "ÖNCE: eski skill ikonları (64 px üstte, 48 px altta)" : "SONRA: yeni skill ikonları (64 px üstte, 48 px altta)",
            new Vector2(Size.X / 2, 34), 30, HudArt.Gold, 5);
        var classes = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
        float y = 80;
        foreach (var cls in classes)
        {
            var list = GameDB.SkillsOf(cls);
            DrawString(font, new Vector2(24, y + 40), GameTexts.ClassName(cls), HorizontalAlignment.Left, -1, 26, Colors.White);
            float x = 190;
            foreach (var sk in list)
            {
                float step = 150;
                var c64 = new Vector2(x + step / 2, y + 40);
                var c48 = new Vector2(x + step / 2, y + 112);
                Draw(sk, c64, 32);
                Draw(sk, c48, 24);
                string name = sk.Name;
                float w = font.GetStringSize(name, HorizontalAlignment.Left, -1, 15).X;
                DrawString(font, new Vector2(c64.X - w / 2, y + 156), name, HorizontalAlignment.Left, -1, 15, new Color(0.85f, 0.85f, 0.9f));
                x += step;
            }
            y += 245;
        }
    }

    void Draw(SkillDef sk, Vector2 c, float r)
    {
        if (Show == Mode.Old) HudArt.SlotIcon(this, OldIcon(sk.Id), c, r, false, false);
        else HudArt.SlotIcon(this, HudArt.SkillIcon(sk), c, r, false, false);
    }

    void DrawLegend(Font font)
    {
        HudArt.Text(this, "Çerçeve = tip, renk = tip, köşe = element, alt çentik = güç (sınıf içinde)", new Vector2(Size.X / 2, 34), 30, HudArt.Gold, 5);
        float x = 120;
        foreach (var t in SkillArt.Types)
        {
            SkillArt.Tile(this, new Vector2(x, 150), 48, t, "", "", 0);
            SkillArt.Tile(this, new Vector2(x, 270), 48, t, "", "", 0, dim: true); // renk görmeyen için: gri
            string n = SkillArt.TypeName(t);
            float w = font.GetStringSize(n, HorizontalAlignment.Left, -1, 20).X;
            DrawString(font, new Vector2(x - w / 2, 345), n, HorizontalAlignment.Left, -1, 20, Colors.White);
            x += 250;
        }
        DrawString(font, new Vector2(40, 400), "Üst sıra renkli, alt sıra gri (çerçeve biçimi tek başına yetiyor mu?)", HorizontalAlignment.Left, -1, 22, new Color(0.8f, 0.8f, 0.85f));
        // Element köşeleri ve güç çentikleri.
        x = 120;
        foreach (var (el, tier, label) in new[] { ("alev", 1, "Alev, güç 1"), ("buz", 2, "Buz, güç 2"), ("yildirim", 3, "Yıldırım, güç 3"), ("", 3, "Fiziksel, güç 3") })
        {
            SkillArt.Tile(this, new Vector2(x, 520), 48, "hasar", el == "alev" ? "lorc/fireball" : el == "buz" ? "lorc/ice-bolt" : el == "yildirim" ? "lorc/focused-lightning" : "lorc/battle-axe", el, tier);
            float w = font.GetStringSize(label, HorizontalAlignment.Left, -1, 20).X;
            DrawString(font, new Vector2(x - w / 2, 600), label, HorizontalAlignment.Left, -1, 20, Colors.White);
            x += 250;
        }
        // Buff simgeleri: SC'ler ve Şifacı buff'ları.
        x = 120;
        foreach (var (fx, label) in new[] { ("sc_atak", "Atak SC"), ("sc_defans", "Defans SC"), ("sc_can", "Can SC"), ("sifaci_can", "Şifacı Can"), ("sifaci_defans", "Şifacı Defans") })
        {
            DrawCircle(new Vector2(x, 740), 50, new Color(0.02f, 0.03f, 0.06f, 0.8f));
            HudArt.Icon(this, fx, new Vector2(x, 740), 96, Colors.White);
            float w = font.GetStringSize(label, HorizontalAlignment.Left, -1, 20).X;
            DrawString(font, new Vector2(x - w / 2, 820), label, HorizontalAlignment.Left, -1, 20, Colors.White);
            x += 250;
        }
    }
}
