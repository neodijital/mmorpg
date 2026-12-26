// "Nasıl yapılır?": oyuncunun en çok takıldığı soruların kısa cevapları (Menü → Nasıl Yapılır). Solda konular, sağda adımlar;
// altta adımı hemen yaptıran düğmeler ("Demirci'ye git", "Haritayı aç"). Oran, vergi gibi sayılar sunucunun verisinden okunur;
// yalnız verisi istemciye gelmeyen birkaç sayı burada yazılıdır (kaynağı yanında).

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mmo.Net.Proto;

public partial class RehberWindow : GameWindow
{
    public record Konu(string Kod, string Simge, string Baslik, string Ozet, Func<string[]> Adimlar, params (string Yazi, Action Yap)[] Dugmeler);

    readonly List<Konu> _konular;
    readonly List<Button> _satirlar = new();
    VBoxContainer _sag;
    HBoxContainer _dugmeler;
    ScrollContainer _sagKaydir;
    int _secili;

    static HudScreen Hud => GameUI.Instance.Hud;
    static OtoYuruyus Yol => OtoYuruyus.Instance;

    /// Denemeler için.
    public int KonuSayisi => _konular.Count;
    public string KonuKodu(int i) => _konular[i].Kod;

    public RehberWindow() : base("Nasıl Yapılır?", new Vector2(1560, 880))
    {
        _konular = Konular();
        var h = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 24);
        Body.AddChild(h);

        var kaydir = new ScrollContainer { CustomMinimumSize = new Vector2(540, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, ScrollDeadzone = 20 };
        h.AddChild(kaydir);
        var liste = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        liste.AddThemeConstantOverride("separation", 8);
        kaydir.AddChild(liste);
        for (int i = 0; i < _konular.Count; i++)
        {
            int no = i;
            var b = new HaritaSatiri(_konular[i].Simge, _konular[i].Baslik, _konular[i].Ozet, HudArt.Gold);
            b.Pressed += () => Sec(no);
            liste.AddChild(b);
            _satirlar.Add(b);
        }

        _sagKaydir = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, ScrollDeadzone = 20 };
        var sagSutun = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sagSutun.AddThemeConstantOverride("separation", 14);
        h.AddChild(sagSutun);
        sagSutun.AddChild(_sagKaydir);
        _dugmeler = new HBoxContainer();   // kaydırmanın dışında: uzun konuda da hep görünür
        _dugmeler.AddThemeConstantOverride("separation", 14);
        sagSutun.AddChild(_dugmeler);
        _sag = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _sag.AddThemeConstantOverride("separation", 18);
        _sagKaydir.AddChild(_sag);
    }

    /// Pencereyi bu konuda açar (ör. "yukseltme").
    public void Ac(string kod)
    {
        int i = _konular.FindIndex(k => k.Kod == kod);
        if (i >= 0) _secili = i;
        Open();
    }

    public void Sec(int i)
    {
        _secili = i;
        _sagKaydir.ScrollVertical = 0;
        Refresh();
    }

    public override void Refresh()
    {
        for (int i = 0; i < _satirlar.Count; i++) _satirlar[i].SelfModulate = i == _secili ? new Color(1.7f, 1.55f, 1.2f) : Colors.White;
        foreach (var c in _sag.GetChildren()) { _sag.RemoveChild(c); c.QueueFree(); }
        var k = _konular[_secili];
        UiKit.Baslik(UiKit.Label(_sag, k.Baslik, UiTheme.FontLarge, HudArt.Gold));
        int no = 0;
        foreach (string adim in k.Adimlar())
        {
            if (string.IsNullOrEmpty(adim)) continue;
            var satir = new HBoxContainer();
            satir.AddThemeConstantOverride("separation", 14);
            _sag.AddChild(satir);
            var n = UiKit.Label(satir, $"{++no}", UiTheme.FontNormal + 2, HudArt.Gold, HorizontalAlignment.Right);
            n.CustomMinimumSize = new Vector2(34, 0);
            n.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            UiKit.Label(satir, adim, UiTheme.FontNormal, UiTheme.Text).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        foreach (var c in _dugmeler.GetChildren()) { _dugmeler.RemoveChild(c); c.QueueFree(); }
        foreach (var (yazi, yap) in k.Dugmeler)
        {
            var b = UiKit.Button(_dugmeler, yazi, () => { Close(); yap(); }, UiTheme.AccentDark, UiTheme.FontNormal, 88);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
    }

    static void Git(string npc) => Yol?.NpcyeGit(npc, $"{GameTexts.KisiIsi(npc)} şehirde");

    /// Kesin olmayan yükseltme basamakları: "+4 %80, +5 %65…".
    static string Sanslar()
    {
        var u = GameDB.Upgrade;
        if (u == null) return "";
        return "Başarı şansı: " + SansListesi(u, GameDB.SuccessPercent) + ".";
    }

    static string SansListesi(UpgradeConfig u, Func<int, int> sans) => string.Join(", ",
        Enumerable.Range(1, u.MaxPlus).Where(p => sans(p) < 100).Select(p => $"+{p}\u00a0%{sans(p)}"));

    /// Elvoras Grace'in kesin tutturduğu basamak ve sonrasındaki şanslar.
    static string TilsimSanslari()
    {
        var u = GameDB.Upgrade;
        if (u == null || u.CharmItem == "") return "";
        int garanti = Enumerable.Range(1, u.MaxPlus).TakeWhile(p => GameDB.CharmSuccessPercent(p) >= 100).Count();
        return $"Elvoras Grace takarsan +{garanti} basamağına kadar her deneme tutar. Sonrasında şansın artar: " +
               SansListesi(u, GameDB.CharmSuccessPercent) + ".";
    }

    static List<Konu> Konular()
    {
        var d = NetworkManager.Instance?.Client;
        return new List<Konu>
        {
            new("basla", "gorev", "Nereden başlayayım?", "Şimdi ne yapmalıyım", () => new[]
            {
                "Ekrandaki görev kartında sıradaki işin yazar. \"Git\" düğmesi seni oraya yürütür.",
                "Altın renkli ! işareti görevin yerini gösterir, yanındaki sayı kaç metre kaldığıdır.",
                "Yaratığa dokun, sonra Saldır'a bas. Yetenekler büyük düğmenin çevresindedir.",
                "Ölen yaratıktan düşen sandığa dokunup içindekileri al.",
                "Her gün Kâhya'ya uğra: giriş ödülü ve günlük görevler orada.",
            }, ("Görevlerim", () => Hud.Quests.OpenMap()), ("Kâhya'ya git", () => Yol?.KahyayaGit())),

            new("guc", "yildiz", "Nasıl güçlenirim?", "Yaratıklar beni öldürüyor", () => new[]
            {
                "Kendi seviyendeki yaratıkları kes. Harita penceresindeki \"Canavarlar\" listesi seviyelerini gösterir.",
                "Yeni silah ve zırh al: çantada güçlü olan eşyanın üstünde yukarı ok çıkar.",
                "Boşta stat puanın varsa Karakter penceresinden dağıt.",
                "Silahını Demirci'de yükselt, zırhını ihmal etme.",
                "Zorlanırsan parti kur ya da Gold'la kiralık yardımcı al (Menü → Parti).",
            }, ("Haritayı aç", () => Hud.ToggleWorldMap()), ("Karakterim", () => Hud.Stats.Open())),

            new("yukseltme", "ors", "Eşyamı nasıl yükseltirim?", "+1, +2, +3… Demirci", () => new[]
            {
                "Demirci'ye git ve çantandaki silahı ya da zırhı seç. Üstündeki eşyayı önce çıkar.",
                "Her basamak bir parşömen ve biraz Gold ister. Gereken parşömen pencerede yazar.",
                GameDB.Upgrade is { } u ? $"+{u.BurnFrom - 1} basamağına kadar her deneme tutar. +{u.BurnFrom} ve sonrasında tutmazsa eşya yanar, yani silinir." : "",
                Sanslar(),
                TilsimSanslari(),
                "Elvoras Grace eşyayı yanmaktan korumaz: +6 ve sonrasında tutmazsa eşya yine yanar. +4 ve sonrasında her denemede harcanır.",
            }, ("Demirci'ye git", () => Git("demirci"))),

            new("hazine", "harita", "Hazine Haritası nedir?", "İpucu, pusula, kazı", () => new[]
            {
                "10. seviyeden sonra yaratık keserken arada bir hazine haritası bulursun. Çantada yer tutmaz, ipucu sol üstte görünür.",
                "\"Git\" seni arama çemberine götürür. İpucuna dokununca çember büyük haritada açılır.",
                "Çemberin içinde pusulayı izle: soğuk, ılık, sıcak. Üstüne gelince yerde kırmızı çarpı çıkar.",
                "KAZ'a bas ve kıpırdama. Toprağın altından nöbetçiler çıkar; hepsini yenince sandık açılır.",
                "Sandığın dibinden bazen yeni bir harita çıkar. Yolun son durağı Kadim Hazine'dir: reisi güçlü, ödülü büyüktür.",
                "Yenilirsen ya da oyundan çıkarsan haritan kaybolmaz, sonra yeniden kazarsın.",
            }, ("Haritayı aç", () => Hud.ToggleWorldMap())),

            new("gold", "altin", "Gold'u nasıl kazanırım?", "Satış, görev, pazar", () => new[]
            {
                "Yaratıkların sandığından Gold ve eşya çıkar.",
                "İşine yaramayan eşyayı Tüccar'a sat. \"Gereksizleri Sat\" hepsini birden satar.",
                "Nadir eşyayı ve parşömeni Tüccar'a verme, pazarda oyunculara sat: çok daha fazla eder.",
                "Kâhya'nın günlük görevlerini her gün bitir.",
            }, ("Tüccara git", () => Yol?.TuccaraGit()), ("Pazarı aç", () => Hud.OpenMarket())),

            new("pazar", "pazar", "Pazarda nasıl satarım?", "Oyunculardan al, onlara sat", () => new[]
            {
                "Menü → Pazar her yerden açılır. \"Sat\" bölümünden eşyanı seç, fiyatını yaz.",
                d?.Data != null ? $"Aynı anda en çok {d.Data.MarketMaxListings} ilan verebilirsin. Satılınca pazar %{d.Data.MarketTaxPercent} pay alır." : "",
                "Oyundan çıksan da ilanın kalır.",   // genel.yaml → pazar
                "Aşınmış eşya pazara konmaz, önce tamir et.",
            }, ("Pazarı aç", () => Hud.OpenMarket())),

            new("takilmiyor", "kilit", "Eşyayı neden takamıyorum?", "Kırmızı yazan şart", () => new[]
            {
                "Eşyaya dokun: kartında kırmızı yazan şart sende eksik demektir.",
                "Şart çoğunlukla bir stattır (Güç, Çeviklik, Zekâ ya da Dayanıklılık). Seviye atladıkça puanını ona ver.",
                "Silahlar sınıfa göre ayrılır, başka sınıfın silahı takılmaz. Onu pazarda satabilirsin.",
            }, ("Çantayı aç", () => Hud.Inventory.Open()), ("Karakterim", () => Hud.Stats.Open())),

            new("stat", "kisi", "Puanımı neye vereyim?", "Güç, Çeviklik, Zekâ…", () => new[]
            {
                "Kararsızsan Karakter penceresindeki \"Önerilen dağılım\" düğmesine bas.",
                "Savaşçı Güç'e, Çevik Çeviklik'e, Büyücü Zekâ'ya ağırlık verir. Sağlıkçı şifa ve büyü için Zekâ, topuzla dövüşmek için Güç seçer.",
                "Her üç puandan birini Dayanıklılık'a ver: canını artırır, zırhlar da onu ister.",
                "Yanlış dağıttıysan Kâhya'da Gold karşılığı sıfırlarsın.",
            }, ("Karakterim", () => Hud.Stats.Open()), ("Kâhya'ya git", () => Yol?.KahyayaGit())),

            new("can", "iksir_can", "Canım azalıyor, ne yapayım?", "İksir ve dinlenme", () => new[]
            {
                "Ekrandaki kırmızı iksir can, mavi iksir mana doldurur. İki iksir arasında kısa bir bekleme vardır.",
                "Dövüşmediğin zaman can ve mana kendiliğinden dolar.",
                "İksiri Tüccar'dan al. Uzak bölgelerin girişinde de iksir satan bir tüccar durur.",
            }, ("Tüccara git", () => Yol?.TuccaraGit())),

            new("harita", "harita", "Başka bölgeye nasıl giderim?", "Geçit taşı ve harita", () => new[]
            {
                "Haritayı aç, üstten bölgeyi seç, gitmek istediğin yerin \"Git\" düğmesine bas.",
                "Karakterin geçit taşına yürür. Orada bölgeyi seçip geçersin, yol öbür tarafta kendiliğinden sürer.",
                "Haritada boş bir yere dokunursan oraya yürürsün. İki parmakla yakınlaştır.",
                "Menü → Dönüş seni bölgenin girişine ışınlar. Dövüşürken çalışmaz.",
            }, ("Haritayı aç", () => Hud.ToggleWorldMap())),

            new("sehir", "sehir", "Şehirde kim ne yapar?", "Demirci, Banka, Kâhya…", () =>
                new[] { "kahya", "tuccar", "demirci", "bankaci", "hazinedar", "tellal", "pvp_tuccar" }
                    .Select(t => $"{GameTexts.KisiIsi(t)}: {GameTexts.KisiNeYapar(t)}.").ToArray(),
                ("Yerleri haritada göster", () => { Hud.CloseWindows(); Hud.WorldMap.OpenYerler(); })),

            new("kutu", "store", "Kutuları nerede açarım?", "Bronz, Gümüş, Altın", () => new[]
            {
                "Kutular şehirdeki Hazinedar'da açılır.",
                "Kutu giriş ödülünden, etkinliklerden ve zindandan gelir.",
            }, ("Hazinedar'a git", () => Yol?.HazinedaraGit())),

            new("parti", "parti", "Nasıl parti kurarım?", "Birlikte daha çok XP", () => new[]
            {
                "Oyuncuya dokun, üstteki kutusuna basıp \"Partiye davet\"i seç. Yalnız kendi ırkından oyuncular katılır.",
                "Menü → Parti'de parti arayanları görür, kendini de listeye yazarsın.",
                "Birlikte kestikçe toplam XP artar. Pay almak için birbirinize yakın durun.",
                "Kimse yoksa aynı pencereden Gold'la kiralık yardımcı alabilirsin.",
            }, ("Partiyi aç", () => Hud.Party.Open())),

            new("etkinlik", "etkinlik", "Etkinlikler ve zindan", "Ne zaman, nasıl girilir", () => new[]
            {
                "Etkinliklerin saatleri Menü → Etkinlikler'de yazar. Saati gelince ekranda davet çıkar, Kabul'e bas.",
                "Etkinlik bitince geldiğin yere dönersin. Ortasında çıkan ödül alamaz.",
                d?.Data?.Dungeon is { } z ? $"{z.Name} her saat açıktır: {z.MinLevel}. seviyeden sonra, en çok {z.MaxPlayers} kişi. Günde {z.DailyRewards} kez ödül verir." : "",
            }, ("Etkinlikleri aç", () => Hud.Events.Request())),

            new("olum", "darbe", "Ölünce ne kaybederim?", "XP ve aşınma", () => new[]
            {
                "Gold'un ve eşyaların sende kalır.",
                "İlk seviyelerde hiçbir kaybın olmaz. 6. seviyeden sonra küçük bir XP payı gider, seviyen düşmez.",   // genel.yaml → olum
                GameDB.Repair != null ? "Silahın ve zırhın biraz aşınır. Tamamen kırılan eşyanın gücü sayılmaz: Demirci'nin yanında çantadan tamir et." : "",
            }, ("Demirci'ye git", () => Git("demirci"))),

            new("klan", "klan", "Klan ne işe yarar?", "Birlikte savaş ve dükkân", () => new[]
            {
                "Klanın kendi sohbeti ve klan parasıyla alışveriş yapılan dükkânı vardır.",
                "Klan parasını bağış yaparak kazanırsın.",
                "Klanlar Kale Savaşı'nda kale için dövüşür.",
            }, ("Klanı aç", () => Hud.Clan.Request())),

            new("pvp", "kilic", "Oyuncularla nasıl dövüşürüm?", "Savaş Ovası ve düello", () => new[]
            {
                "Öbür ırktan oyunculara yalnız savaş haritalarında saldırılır. Şehir ve av bölgeleri güvenlidir.",
                "Savaş Ovası'na geçit taşından girilir. Orada kazandığın puanı PvP Tüccarı'nda harcarsın.",
                "Düello Sezonu eşit güçte bire bir dövüştür: eşyan değil, becerin sayılır.",
            }, ("Etkinlikleri aç", () => Hud.Events.Request()), ("PvP Tüccarı'na git", () => Git("pvp_tuccar"))),

            new("telefon", "ayarlar", "Telefonum ısınıyor, takılıyor", "Grafik ve düğmelerin yeri", () => new[]
            {
                "Ayarlar'dan grafik kalitesini Orta ya da Düşük yap.",
                "\"Isınınca, kasınca hafiflet\" açık olsun: oyun kendini telefonuna göre ayarlar.",
                "Düğmeler elini zorluyorsa Ayarlar → Ekran düzeni'nden yerini ve boyunu değiştir. Solak düzeni de orada.",
            }, ("Ayarları aç", () => Hud.OpenSettings())),
        };
    }
}
