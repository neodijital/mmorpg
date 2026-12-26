// Sunucunun girişte gönderdiği oyun verisine (GameData) kolay erişim: eşya, skill, canavar isimleri.
// Bütün sayılar ve isimler sunucudaki server/data/*.yaml dosyalarından gelir; istemcide tekrar yazılmaz.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public static class GameDB
{
    static GameData _src;
    static readonly Dictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>();
    static readonly Dictionary<string, SkillDef> Skills = new Dictionary<string, SkillDef>();
    static readonly Dictionary<string, MonsterDef> Monsters = new Dictionary<string, MonsterDef>();
    static readonly Dictionary<CharacterClass, ClassDef> Classes = new Dictionary<CharacterClass, ClassDef>();
    static readonly Dictionary<string, MountDef> Mounts = new Dictionary<string, MountDef>();
    static readonly Dictionary<string, CompanionDef> Companions = new Dictionary<string, CompanionDef>();

    /// Giriş ekranının arkasındaki dünya için önbellekten okunan oyun verisi (DunyaOnbellek.cs). Sunucudan veri
    /// gelince (oyuna girişte) o geçerli olur; bu yalnız sunucu verisi yokken kullanılır.
    public static GameData Onizleme;

    /// Sunucudan gelen veri yok, dünya önbellekteki veriyle mi kuruluyor? (Giriş ekranı)
    public static bool OnizlemeVerisi => NetworkManager.Instance?.Client?.Data == null && Onizleme != null;

    /// Başlangıç şehrinin tanımı (pazar, şehir süsleri).
    public static CityDef City => Data?.City;
    /// Şehirdeki NPC'nin yeri (dünya x, z); eski sunucu göndermezse null.
    public static Vector2? HizmetYeri(string tur)
    {
        if (City != null)
            foreach (var h in City.Npcs) if (h.Type == tur) return new Vector2(h.Pos.X, h.Pos.Z);
        return null;
    }

    static GameData Data
    {
        get
        {
            var d = NetworkManager.Instance?.Client?.Data ?? Onizleme;
            if (d != _src)
            {
                // Tablolar yalnız ana iş parçacığında kurulur (zırh hazırlığı ayrı iş parçacığından okur).
                if (OS.GetThreadCallerId() != OS.GetMainThreadId()) return _src;
                Rebuild(d);
            }
            return d;
        }
    }

    /// Oyunun hikâyesi (hikaye.yaml, 0.250.0+ sunucu); eski sunucuda null.
    public static Story Hikaye => Data?.Story;

    /// Karakter hareketleri, başarımlar ve şu günlerin mevsimi (0.274.0+ sunucu); eski sunucuda boş.
    public static IReadOnlyList<EmoteDef> Hareketler => (IReadOnlyList<EmoteDef>)Data?.Emotes ?? System.Array.Empty<EmoteDef>();
    public static IReadOnlyList<AchievementDef> Basarimlar => (IReadOnlyList<AchievementDef>)Data?.Achievements ?? System.Array.Empty<AchievementDef>();
    public static Season Mevsim => Data?.Season;

    public static EmoteDef Hareket(string id)
    {
        foreach (var h in Hareketler) if (h.Id == id) return h;
        return null;
    }

    public static AchievementDef Basarim(string id)
    {
        foreach (var b in Basarimlar) if (b.Id == id) return b;
        return null;
    }

    /// Hikâyede konuşan kişi; yoksa null.
    public static StoryPerson Kisi(string id)
    {
        if (Hikaye is { } h)
            foreach (var k in h.People) if (k.Id == id) return k;
        return null;
    }

    /// Hikâyedeki kişinin kodu, adından; tanınmıyorsa "".
    public static string KisiKodu(string ad)
    {
        if (Hikaye is { } h && !string.IsNullOrEmpty(ad))
            foreach (var k in h.People) if (k.Name == ad) return k.Id;
        return "";
    }

    static void Rebuild(GameData d)
    {
        _src = d;
        Items.Clear(); Skills.Clear(); Monsters.Clear(); Classes.Clear(); Mounts.Clear(); Companions.Clear();
        if (d == null) return;
        foreach (var i in d.Items) Items[i.Id] = i;
        foreach (var s in d.Skills) Skills[s.Id] = s;
        foreach (var m in d.Monsters) Monsters[m.Id] = m;
        foreach (var c in d.Classes) Classes[c.Class] = c;
        foreach (var m in d.Mounts) Mounts[m.Id] = m;
        foreach (var c in d.Companions) Companions[c.Id] = c;
    }

    /// Binek türü (binekler.yaml); yoksa null.
    public static MountDef Mount(string id) => Data != null && !string.IsNullOrEmpty(id) && Mounts.TryGetValue(id, out var m) ? m : null;
    /// Bütün binekler, verideki sırayla.
    public static IEnumerable<MountDef> AllMounts => (IEnumerable<MountDef>)Data?.Mounts ?? System.Array.Empty<MountDef>();
    /// Yardımcı türü (peri; binekler.yaml → yardimcilar); yoksa null.
    public static CompanionDef Companion(string id) => Data != null && !string.IsNullOrEmpty(id) && Companions.TryGetValue(id, out var c) ? c : null;
    public static IEnumerable<CompanionDef> AllCompanions => (IEnumerable<CompanionDef>)Data?.Companions ?? System.Array.Empty<CompanionDef>();

    /// Süreli sahipliğin son aktif anı (günlük giriş ödülünden gelen binek/yardımcı); süreli değilse null.
    public static System.DateTimeOffset? TimedUntil(MountState st, string kind, string id)
    {
        if (st == null) return null;
        foreach (var t in st.Timed)
            if (t.Kind == kind && t.Id == id) return System.DateTimeOffset.FromUnixTimeMilliseconds(t.ExpiresMs).ToLocalTime();
        return null;
    }

    /// "24.12.2026 01:30 (6 gün 23 saat kaldı)"
    public static string UntilText(System.DateTimeOffset until)
    {
        var left = until - System.DateTimeOffset.Now;
        string rest = left.TotalSeconds <= 0 ? "süresi doldu"
            : left.TotalDays >= 1 ? $"{(int)left.TotalDays} gün {left.Hours} saat kaldı"
            : left.TotalHours >= 1 ? $"{(int)left.TotalHours} saat {left.Minutes} dk kaldı"
            : $"{System.Math.Max(1, (int)left.TotalMinutes)} dk kaldı";
        return $"{until:dd.MM.yyyy HH:mm} ({rest})";
    }

    public static bool Ready => Data != null;

    // ---- Haritalar (bölgeler): dünyada X ekseninde yan yana dizilir ----

    public static IEnumerable<MapDef> Maps => (IEnumerable<MapDef>)Data?.Maps ?? System.Array.Empty<MapDef>();

    /// Dünya koordinatının bulunduğu harita (haritalar arasındaki boşlukta null).
    public static MapDef MapAt(float x, float z)
    {
        if (Data == null) return null;
        foreach (var m in Data.Maps)
            if (x >= m.Min.X && x <= m.Max.X && z >= m.Min.Z && z <= m.Max.Z) return m;
        return null;
    }

    public static ItemDef Item(string id) => Data != null && id != null && Items.TryGetValue(id, out var i) ? i : null;
    public static SkillDef Skill(string id) => Data != null && id != null && Skills.TryGetValue(id, out var s) ? s : null;
    public static MonsterDef Monster(string id) => Data != null && id != null && Monsters.TryGetValue(id, out var m) ? m : null;
    public static ClassDef Class(CharacterClass c) => Data != null && Classes.TryGetValue(c, out var x) ? x : null;

    public static string ItemName(string id) => Item(id)?.Name ?? id;

    /// Artılı eşya adı: "+5 Gladrix".
    public static string ItemName(string id, int plus) => plus > 0 ? $"+{plus} {ItemName(id)}" : ItemName(id);

    // Ad renkleri (kurgu belgesi 10.5): normal beyaz, nadir mavi, unique altın.
    public static readonly Color NormalColor = new Color(0.95f, 0.95f, 0.95f);
    public static readonly Color RareColor = new Color(0.4f, 0.65f, 1f);
    public static readonly Color UniqueColor = new Color(1f, 0.78f, 0.2f);

    public static Color NameColor(ItemDef it) =>
        it == null ? Colors.Gray : it.Unique ? UniqueColor : it.Rare ? RareColor : NormalColor;

    /// Adı nadirliğinin renginde BBCode olarak verir.
    public static string ColoredName(string id, int plus = 0) =>
        $"[color=#{NameColor(Item(id)).ToHtml(false)}]{UiKit.EscapeBb(ItemName(id, plus))}[/color]";


    // ---- Yükseltme (Demirci), kurgu belgesi 10.4 ----

    public static UpgradeConfig Upgrade => Data?.Upgrade;

    public static bool Upgradable(ItemDef it) => it != null && !string.IsNullOrEmpty(it.Tier) && Upgrade != null;

    public static UpgradeTier TierOf(ItemDef it)
    {
        if (!Upgradable(it)) return null;
        foreach (var t in Upgrade.Tiers) if (t.Id == it.Tier) return t;
        return null;
    }

    /// target artısına çıkmak için gereken parşömenin kodu.
    public static string ScrollFor(ItemDef it, int target)
    {
        var t = TierOf(it);
        return t != null && target >= 1 && target <= t.Scrolls.Count ? t.Scrolls[target - 1] : null;
    }

    public static int SuccessPercent(int target) =>
        Upgrade != null && target >= 1 && target <= Upgrade.SuccessPercent.Count ? Upgrade.SuccessPercent[target - 1] : 0;

    /// Koruma Tılsımı takılıyken başarı şansı (sunucu ek şansı ekleyip yollar).
    public static int CharmSuccessPercent(int target) =>
        Upgrade != null && target >= 1 && target <= Upgrade.CharmSuccessPercent.Count ? Upgrade.CharmSuccessPercent[target - 1] : SuccessPercent(target);

    public static long UpgradeFee(ItemDef it, int target) =>
        Upgrade == null || it == null ? 0 : (long)System.Math.Round(it.Price * Upgrade.FeeRatio * target, System.MidpointRounding.AwayFromZero);

    // ---- Tamir (çanta penceresinden, her yerde; genel.yaml → tamir) ----

    public static RepairConfig Repair => Data?.Repair is { Enabled: true } r ? r : null;

    /// Tek eşyanın tamir ücreti; sunucudaki TamirKurali.RepairFee ile aynı formül.
    public static long RepairFee(ItemDef it, int plus, int wear)
    {
        var r = Repair;
        if (r == null || it == null || wear <= 0 || r.MaxWear <= 0) return 0;
        wear = System.Math.Min(wear, r.MaxWear);
        double f = it.Price * r.FeeRatio * (1 + r.PlusFactor * plus) * wear / r.MaxWear;
        return System.Math.Max(1, (long)System.Math.Ceiling(f - 1e-9));
    }

    /// Giyilen ve çantadaki bütün aşınmış eşyaların toplam tamir ücreti ve sayısı.
    public static (long cost, int count) RepairQuote()
    {
        var inv = NetworkManager.Instance?.Client?.Inventory;
        long cost = 0;
        int n = 0;
        if (inv == null || Repair == null) return (0, 0);
        foreach (var e in inv.Equipped)
            if (e.Wear > 0 && !string.IsNullOrEmpty(e.ItemId)) { cost += RepairFee(Item(e.ItemId), e.Plus, e.Wear); n++; }
        foreach (var s in inv.Items)
            if (s.Wear > 0 && !string.IsNullOrEmpty(s.ItemId)) { cost += RepairFee(Item(s.ItemId), s.Plus, s.Wear); n++; }
        return (cost, n);
    }

    /// Bilgi kartındaki sağlamlık satırı (BBCode); aşınmayan ya da hiç aşınmamış eşyada boş.
    public static string WearLine(int wear)
    {
        var r = Repair;
        if (r == null || wear <= 0 || r.MaxWear <= 0) return "";
        if (wear >= r.MaxWear) return $"[color={Bad}]Kırık: saldırısı ve defansı sayılmıyor. Çantandan tamir et.[/color]";
        int left = System.Math.Max(1, (int)System.Math.Floor(100.0 * (r.MaxWear - wear) / r.MaxWear));
        string c = r.WarnWear > 0 && wear >= r.WarnWear ? Bad : Dim;
        return $"[color={c}]Sağlamlık: %{left}[/color]";
    }

    /// Artının taban saldırıya/zırha eklediği toplam yüzde.
    public static int PlusBonus(int plus)
    {
        int sum = 0;
        if (Upgrade == null) return 0;
        for (int i = 0; i < plus && i < Upgrade.BonusPercent.Count; i++) sum += Upgrade.BonusPercent[i];
        return sum;
    }

    public static int WithPlus(int baseValue, int plus) =>
        plus <= 0 ? baseValue : (int)System.Math.Round(baseValue * (1 + PlusBonus(plus) / 100.0), System.MidpointRounding.AwayFromZero);

    // ---- Takı birleştirme (Demirci, birlestirme.yaml; sunucu: gamedata/birlestirme.go) ----

    public static MergeConfig Merge => Data?.Merge;

    /// Birleştirilebilen takı mı (nadir ya da unique yüzük, küpe, kolye, kemer).
    public static bool Mergeable(ItemDef it) =>
        it != null && Merge != null && (it.Rare || it.Unique) && Merge.Types_.Contains(it.Type);

    /// Takının birleştirmeyle çıkabileceği en yüksek artı (birleşemiyorsa 0).
    public static int MergeMax(ItemDef it) => !Mergeable(it) ? 0 : it.Unique ? Merge.UniqueMax : Merge.RareMax;

    public static bool IsMergeScroll(string id) => Merge != null && !string.IsNullOrEmpty(id) && id == Merge.ScrollItem;

    /// v'nin +plus hali: tam sayıyla yarım yukarı, sıfır olmayan değer her artıda en az 1 artar (sunucu: MergeScale).
    public static int MergeScale(int v, IList<int> pcts, int plus)
    {
        if (v == 0 || plus <= 0 || pcts == null || pcts.Count == 0) return v;
        long p = pcts[System.Math.Min(plus, pcts.Count) - 1];
        long a = System.Math.Abs((long)v);
        long r = System.Math.Max((a * (100 + p) * 2 + 100) / 200, a + plus);
        return (int)(v < 0 ? -r : r);
    }

    /// Takının değerleri artısıyla (birleşemeyen takıda artı işlemez).
    public static int AccStat(ItemDef it, int v, int plus) => Mergeable(it) ? MergeScale(v, Merge.StatPercent, plus) : v;
    public static int AccElem(ItemDef it, int v, int plus) => Mergeable(it) ? MergeScale(v, Merge.ElementPercent, plus) : v;
    public static int AccDef(ItemDef it, int v, int plus) => Mergeable(it) ? MergeScale(v, Merge.DefensePercent, plus) : v;

    /// NPC'ye satış fiyatı: birleştirilmiş takıda değer × çarpan^artı × satış oranı; diğer eşyalarda artı değiştirmez.
    public static long SellPrice(ItemDef it, int plus)
    {
        if (it == null) return 0;
        if (plus <= 0 || !Mergeable(it) || it.Price <= 0 || it.SellPrice <= 0) return it.SellPrice;
        long v = it.Price;
        for (int i = 0; i < plus; i++) v *= Merge.SellMultiplier;
        return (long)System.Math.Floor(v * ((double)it.SellPrice / it.Price) + 1e-9);
    }

    // ---- Set bonusu (setler.yaml) ----

    /// Eşyanın ait olduğu set (yoksa null).
    public static ItemSetDef SetOf(string id)
    {
        if (Data == null || string.IsNullOrEmpty(id)) return null;
        foreach (var s in Data.Sets) if (s.Items.Contains(id)) return s;
        return null;
    }

    /// Setin giyili farklı parça sayısı (iki aynı küpe 1 sayılır).
    public static int SetWorn(ItemSetDef set)
    {
        var inv = NetworkManager.Instance?.Client?.Inventory;
        if (set == null || inv == null) return 0;
        int n = 0;
        foreach (var id in set.Items)
            foreach (var e in inv.Equipped)
                if (e.ItemId == id) { n++; break; }
        return n;
    }

    /// Setin parça sayısı: farklı eşya türlerinin sayısı. Bir yuvanın alternatifleri (Çevik setinde hançer ya da Okçu
    /// yayı, ikisi de silah) tek parçadır; listede ikisi de olduğu için kod sayısı değil tür sayısı.
    public static int SetSize(ItemSetDef set)
    {
        var types = new HashSet<string>();
        foreach (var id in set.Items) types.Add(Item(id)?.Type ?? id);
        return types.Count;
    }

    static string MainStatName(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => "Güç", CharacterClass.ClassRogue => "Çeviklik", _ => "Zekâ",
    };

    /// Eşya kartındaki set bölümü: set adı, giyili parça sayısı, basamaklar (kazanılanlar yeşil, diğerleri gri).
    public static string DescribeSet(ItemDef it)
    {
        var set = SetOf(it?.Id);
        if (set == null) return "";
        int worn = SetWorn(set);
        var sb = new System.Text.StringBuilder();
        sb.Append($"[color=#{UniqueColor.ToHtml(false)}]{UiKit.EscapeBb(set.Name)} ({worn}/{SetSize(set)} giyili)[/color]\n");
        // Set tek sınıfındır; başka sınıfın oyuncusu bakarken de setin sınıfının statı yazılır.
        string main = MainStatName(it.Classes.Count == 1 ? it.Classes[0] : Me.Class);
        foreach (var t in set.Tiers)
        {
            var parts = new List<string>();
            if (t.Vit != 0) parts.Add($"Dayanıklılık +{t.Vit}");
            if (t.MainStat != 0) parts.Add($"{main} +{t.MainStat}");
            if (t.Resist != 0) parts.Add($"bütün dirençler +{t.Resist}");
            if (t.Attack != 0) parts.Add($"Saldırı +{t.Attack}");
            if (t.DefensePercent != 0) parts.Add($"Kılıç/Hançer Savunması +%{t.DefensePercent}");
            bool got = worn >= t.Pieces;
            sb.Append($"[color={(got ? Good : Dim)}]{(got ? "✔" : "·")} {t.Pieces} parça: {string.Join(", ", parts)}[/color]\n");
        }
        return sb.ToString();
    }

    public static IEnumerable<string> ShopItems => Data?.ShopItems ?? (IEnumerable<string>)new string[0];
    public static float ShopRange => Data?.ShopRange > 0 ? Data.ShopRange : 8f;

    public static List<SkillDef> SkillsOf(CharacterClass c)
    {
        var list = new List<SkillDef>();
        if (Data == null) return list;
        foreach (var s in Data.Skills) if (s.Class == c) list.Add(s);
        list.Sort((a, b) => a.Level.CompareTo(b.Level));
        return list;
    }

    public static Color ParseColor(string hex, Color fallback)
    {
        if (string.IsNullOrEmpty(hex)) return fallback;
        try { return Color.FromHtml(hex); } catch { return fallback; }
    }

    public static Color ItemColor(ItemDef it) => it == null ? Colors.Gray : ParseColor(it.Color, Colors.Gray);

    // ---- Eşya ikonları: client-godot/Esya/Ikon/<kod>.png (tools/esya-ikonlari ile üretilir) ----

    static readonly Dictionary<string, Texture2D> Icons = new Dictionary<string, Texture2D>();

    /// Eşyanın ikonu; dosyası yoksa null (o zaman renkli kutu ve ad çizilir).
    public static Texture2D ItemIcon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (Icons.TryGetValue(id, out var tex)) return tex;
        string path = $"res://Esya/Ikon/{id}.png";
        tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        // Aynı kostümün, bineğin başka süreli olanı (warie_kaski_30, doru_at_7) kardeşinin ikonunu kullanır.
        if (tex == null && Item(id) is { Costume: not null } k)
            foreach (var o in Data.Items)
                if (o.Model == k.Model && o.Id != id && ResourceLoader.Exists($"res://Esya/Ikon/{o.Id}.png")) { tex = ItemIcon(o.Id); break; }
        if (tex == null && Item(id) is { Timed: not null } s)
            foreach (var o in Data.Items)
                if (o.Timed?.Id == s.Timed.Id && o.Id != id && ResourceLoader.Exists($"res://Esya/Ikon/{o.Id}.png")) { tex = ItemIcon(o.Id); break; }
        Icons[id] = tex;
        return tex;
    }

    public static string TypeName(string t)
    {
        switch (t)
        {
            case "iksir": return "İksir";
            case "silah": return "Silah";
            case "zirh": return "Zırh";
            case "kask": return "Kask";
            case "eldiven": return "Eldiven";
            case "cizme": return "Çizme";
            case "yuzuk": return "Yüzük";
            case "kupe": return "Küpe";
            case "kemer": return "Kemer";
            case "kolye": return "Kolye";
            case "parsomen": return "Scroll";
            case "kutu": return "Kutu";
            case "sc": return "Buff Scroll";
            case "kostum": return "Kostüm";
            case "sureli": return "Binek ve Yardımcı";
            default: return "Eşya";
        }
    }

    public static string SlotName(EquipSlot s)
    {
        switch (s)
        {
            case EquipSlot.EquipWeapon: return "Silah";
            case EquipSlot.EquipArmor: return "Zırh";
            case EquipSlot.EquipHelmet: return "Kask";
            case EquipSlot.EquipGloves: return "Eldiven";
            case EquipSlot.EquipBoots: return "Çizme";
            case EquipSlot.EquipRing1: case EquipSlot.EquipRing2: return "Yüzük";
            case EquipSlot.EquipEarring1: case EquipSlot.EquipEarring2: return "Küpe";
            case EquipSlot.EquipBelt: return "Kemer";
            case EquipSlot.EquipNecklace: return "Kolye";
            case EquipSlot.EquipCostumeHelmet: return "Kostüm Kask";
            case EquipSlot.EquipCostumeArmor: return "Kostüm Zırh";
            default: return "";
        }
    }

    const string Dim = "#a0a4ad";
    const string Good = "#7ee07e";
    const string Bad = "#ff6b6b";

    static NetworkClientView Me => new NetworkClientView();

    /// Takılı eşyanın yükseltme artısıyla saldırısı ve defansı.
    public static (int atk, int def) Power(ItemDef it, int plus)
    {
        if (it == null) return (0, 0);
        if (Mergeable(it)) return (AccStat(it, it.Attack, plus), AccStat(it, it.Armor, plus)); // takı: birleştirme artısı
        bool weapon = it.Type == "silah";
        return (weapon ? WithPlus(it.Attack, plus) : it.Attack, weapon ? it.Armor : WithPlus(it.Armor, plus));
    }

    /// Eşyanın bilgi kartı (BBCode): tür, nadirlik, gereken stat/sınıf (karşılanmıyorsa kırmızı), saldırı, defans,
    /// ek özellikler, iksirin doldurduğu, açıklama. Dükkânda, çantada ve pazarda aynı kart görünür.
    public static string Describe(ItemDef it, int plus = 0)
    {
        if (it == null) return "";
        var sb = new System.Text.StringBuilder();
        sb.Append($"[color={Dim}]{TypeName(it.Type)}");
        if (it.Unique) sb.Append($"[/color] · [color=#{UniqueColor.ToHtml(false)}]Unique[/color][color={Dim}]");
        else if (it.Rare) sb.Append($"[/color] · [color=#{RareColor.ToHtml(false)}]Nadir[/color][color={Dim}]");
        var tier = TierOf(it);
        if (tier != null) sb.Append($" · {tier.Name} kademe");
        sb.Append("[/color]\n");
        // Yay (Okçu yolu): uzaktan vurur; yay skill'leri yalnız yayla, hançer skill'leri yalnız hançerle.
        if (IsBow(it) && Data != null)
            sb.Append($"[color={Dim}]Yay · {Data.BowRange:0} m menzil[/color]\n");
        // Özel silah: renk tonu ve nereden çıktığı (esyalar.yaml → kaynak).
        if (it.Source == "boss" || it.Source == "kutu" || it.Source == "cark" || it.Source == "zindan")
        {
            string where = it.Source == "boss" ? "Sadece bosslardan düşer" : it.Source == "cark" ? "Sadece Şans Çarkı'ndan çıkar" : it.Source == "zindan" ? "Sadece zindan ödülünden çıkar" : it.Type == "silah" ? "Sadece kutulardan ve Jungle Taşları'ndan çıkar" : "Sadece kutulardan çıkar";
            sb.Append($"[color=#{ItemColor(it).Lightened(0.25f).ToHtml(false)}]◆ {(it.Timed != null ? "Süreli binek" : it.Costume != null ? "Özel kostüm" : it.Type == "silah" ? "Özel silah" : "Özel takı")} · {where}[/color]\n");
        }

        var me = Me;
        // Gerekenler. Hiçbir eşyada seviye şartı yok; silah ve zırhta karakterin kendi statı (eşya ve buff hariç) şartı tutmalı.
        if (!string.IsNullOrEmpty(it.ReqStat) && it.ReqValue > 0)
        {
            string Sart(string stat, int gerek)
            {
                int own = OwnStat(stat);
                bool ok = own < 0 || own >= gerek;
                return $"[color={(ok ? Dim : Bad)}]Gereken: {gerek} {StatName(stat)}" + (ok ? "" : $" (sen {own})") + "[/color]\n";
            }
            sb.Append(Sart(it.ReqStat, it.ReqValue));
            if (it.ReqVit > 0) sb.Append(Sart("day", it.ReqVit));
        }
        if (it.Classes.Count > 0)
        {
            var names = new List<string>();
            foreach (var c in it.Classes) names.Add(GameTexts.ClassName(c));
            bool ok = me.Class == CharacterClass.ClassNone || it.Classes.Contains(me.Class);
            sb.Append($"[color={(ok ? Dim : Bad)}]Sınıf: {string.Join(", ", names)}" + (ok ? "" : " (senin sınıfın değil)") + "[/color]\n");
        }

        // Özellikler
        var stats = new List<string>();
        if (it.HealHp > 0) stats.Add($"Can (HP) +{it.HealHp} doldurur");
        if (it.HealMp > 0) stats.Add($"Mana (MP) +{it.HealMp} doldurur");
        var (atk, def) = Power(it, plus);
        bool weapon = it.Type == "silah";
        bool acc = Mergeable(it) && plus > 0; // birleştirilmiş takı: değerler artısıyla, tabanı gri
        string Base(int b) => acc ? $" [color={Dim}](taban {b})[/color]" : "";
        if (atk > 0) stats.Add($"Saldırı +{atk}" + (weapon && plus > 0 ? $" [color={Dim}](taban {it.Attack}, +%{PlusBonus(plus)})[/color]" : Base(it.Attack)));
        if (def > 0) stats.Add($"Defans +{def}" + (!weapon && !acc && plus > 0 ? $" [color={Dim}](taban {it.Armor}, +%{PlusBonus(plus)})[/color]" : Base(it.Armor)));
        if (it.Str > 0) stats.Add($"Güç +{AccStat(it, it.Str, plus)}" + Base(it.Str));
        if (it.Dex > 0) stats.Add($"Çeviklik +{AccStat(it, it.Dex, plus)}" + Base(it.Dex));
        if (it.Int > 0) stats.Add($"Zekâ +{AccStat(it, it.Int, plus)}" + Base(it.Int));
        if (it.Vit > 0) stats.Add($"Dayanıklılık +{AccStat(it, it.Vit, plus)}" + Base(it.Vit));
        // Takı dirençleri (kurgu 3.4)
        if (it.FireResist > 0) stats.Add($"Alev Direnci +{AccElem(it, it.FireResist, plus)}" + Base(it.FireResist));
        if (it.IceResist > 0) stats.Add($"Buz Direnci +{AccElem(it, it.IceResist, plus)}" + Base(it.IceResist));
        if (it.LightningResist > 0) stats.Add($"Yıldırım Direnci +{AccElem(it, it.LightningResist, plus)}" + Base(it.LightningResist));
        if (it.SwordDefense > 0) stats.Add($"Kılıç Savunması %{AccDef(it, it.SwordDefense, plus)}" + Base(it.SwordDefense));
        if (it.DaggerDefense > 0) stats.Add($"Hançer Savunması %{AccDef(it, it.DaggerDefense, plus)}" + Base(it.DaggerDefense));
        stats.AddRange(it.BonusTexts); // zindan eşyalarının özel bonusları (sunucu: ozel_bonus.go)
        if (it.Costume != null)
        {
            var b = new List<string>();
            foreach (var k in CostumeBonuses) b.Add(CostumeBonusText(it.Costume, k));
            stats.Add("Bonusu (biri seçilir): " + string.Join(" · ", b));
        }
        foreach (var st in stats) sb.Append($"[color={Good}]• {st}[/color]\n");
        if (it.Bound) sb.Append($"[color={Dim}]Karakterine bağlı: takas edilemez, satılamaz.[/color]\n");
        if (stats.Count == 0 && IsMergeScroll(it.Id)) sb.Append($"[color={Good}]• Demirci'de takı birleştirmekte kullanılır[/color]\n");
        else if (stats.Count == 0 && it.Type == "parsomen") sb.Append($"[color={Good}]• Demirci'de eşya yükseltmekte kullanılır[/color]\n");
        int mx = MergeMax(it);
        if (mx > 0) sb.Append($"[color={Dim}]Demirci'de 3 aynısı birleşir: en fazla +{mx}[/color]\n");
        sb.Append(DescribeSet(it));
        if (!string.IsNullOrEmpty(it.Description)) sb.Append($"[i][color={Dim}]{it.Description}[/color][/i]\n");
        return sb.ToString().TrimEnd();
    }

    // ---- Süreli kostüm (sunucu: kostumler.yaml, costume.go) ----

    /// Seçilebilen bonuslar, düğme sırasıyla.
    public static readonly string[] CostumeBonuses = { "can", "defans", "atak" };

    /// "Can +200": bonusun yazısı (her seviyede aynı).
    public static string CostumeBonusText(CostumeDef c, string bonus)
    {
        return bonus switch
        {
            "can" => $"Can +{c.Hp}",
            "defans" => $"Defans +{c.Armor}",
            "atak" => $"Atak +%{(c.AttackPermille / 10f).ToString("0.#", new System.Globalization.CultureInfo("tr-TR"))}",
            _ => "",
        };
    }

    /// Bonusu seçilmiş kostümün bilgi satırları (üstünde ya da çıkarılmış hâlde çantada, bankada).
    public static string CostumeStateText(string itemId, string bonus, long expiresMs)
    {
        var def = Item(itemId)?.Costume;
        var until = System.DateTimeOffset.FromUnixTimeMilliseconds(expiresMs).ToLocalTime();
        return $"[color=#7ee07e]Seçilen bonus: {(def == null ? "" : CostumeBonusText(def, bonus))}[/color]\n" +
               $"[color=#ffd27a]Son aktif: {UntilText(until)}[/color]" +
               (Item(itemId)?.Bound == false ? $"\n[color={Dim}]Süresi başladı: artık satılamaz, takas edilemez.[/color]" : "");
    }

    /// Çantada ya da bankada duran çıkarılmış kostümün bilgi satırları; başka eşyada null (kart kendi alt satırını yazar).
    public static string StoredCostumeText(IEnumerable<ItemStack> items, int slot)
    {
        if (items != null)
            foreach (var st in items)
                if (st.Slot == slot) return st.ExpiresMs > 0 ? CostumeStateText(st.ItemId, st.Bonus, st.ExpiresMs) : null;
        return null;
    }

    /// Üstündeki kostüm (bu yuvadaki); yoksa null.
    public static CostumeState CostumeOn(InventoryState inv, EquipSlot slot)
    {
        if (inv != null)
            foreach (var c in inv.Costumes)
                if (c.Slot == slot) return c;
        return null;
    }

    /// Kendi karakterimizde görünen eşyalar: takılılar ve gizlenmemiş kostümler (başkalarında EntityInfo.gear).
    public static List<EquippedItem> VisibleGear(InventoryState inv)
    {
        var list = new List<EquippedItem>();
        if (inv == null) return list;
        list.AddRange(inv.Equipped);
        foreach (var c in inv.Costumes)
            if (!c.Hidden) list.Add(new EquippedItem { Slot = c.Slot, ItemId = c.ItemId });
        return list;
    }

    /// Eşyanın sayısal değerleri (ad, değer, yüzde mi), artısı işlenmiş; sıfırlar da var (karşılaştırma için sıra hep aynı).
    static (string ad, int deger, bool yuzde)[] Degerler(ItemDef it, int plus)
    {
        if (it == null) return System.Array.Empty<(string, int, bool)>();
        var (atk, def) = Power(it, plus);
        return new[]
        {
            ("Saldırı", atk, false), ("Defans", def, false),
            ("Güç", AccStat(it, it.Str, plus), false), ("Çeviklik", AccStat(it, it.Dex, plus), false),
            ("Zekâ", AccStat(it, it.Int, plus), false), ("Dayanıklılık", AccStat(it, it.Vit, plus), false),
            ("Alev Direnci", AccElem(it, it.FireResist, plus), false), ("Buz Direnci", AccElem(it, it.IceResist, plus), false),
            ("Yıldırım Direnci", AccElem(it, it.LightningResist, plus), false),
            ("Kılıç Savunması", AccDef(it, it.SwordDefense, plus), true), ("Hançer Savunması", AccDef(it, it.DaggerDefense, plus), true),
        };
    }

    /// Takılıyla karşılaştırma tablosu (BBCode): takılı → bu, farkı yeşil/kırmızı. Takılmayan eşyada ya da yuva boşsa takili null.
    public static (EquippedItem takili, string tablo) Karsilastir(ItemDef it, int plus = 0)
    {
        if (it == null || it.EquipSlot == EquipSlot.EquipNone) return (null, "");
        // Sınıfına uymayan eşya takılamaz: karşılaştırmak yanıltır.
        if (Me.Class != CharacterClass.ClassNone && it.Classes.Count > 0 && !it.Classes.Contains(Me.Class)) return (null, "");
        var inv = NetworkManager.Instance?.Client?.Inventory;
        if (inv == null) return (null, "");
        var (emptySlot, worn) = WornFor(it, inv);
        if (emptySlot || worn == null) return (null, $"[color={Dim}]Bu yuvada takılı eşyan yok.[/color]");
        var yeni = Degerler(it, plus);
        var eski = Degerler(Item(worn.ItemId), worn.Plus);
        var sb = new System.Text.StringBuilder("[table=3]");
        bool fark = false;
        for (int i = 0; i < yeni.Length; i++)
        {
            var (ad, n, yuzde) = yeni[i];
            int o = i < eski.Length ? eski[i].deger : 0;
            if (n == 0 && o == 0) continue;
            string on = yuzde ? "%" : "";
            int d = n - o;
            fark |= d != 0;
            string f = d == 0 ? $"[color={Dim}]=[/color]" : d > 0 ? $"[color={Good}]▲ {on}{d}[/color]" : $"[color={Bad}]▼ {on}{-d}[/color]";
            sb.Append($"[cell padding=0,2,14,2][color={Dim}]{ad}[/color][/cell][cell padding=0,2,14,2]{on}{o} → {on}{n}[/cell][cell padding=0,2,0,2]{f}[/cell]");
        }
        sb.Append("[/table]");
        return (worn, fark ? sb.ToString() : $"[color={Dim}]Takılıyla aynı güçte.[/color]");
    }

    /// Bu eşyanın yerini alacağı takılı eşya. Yüzük ve küpede iki yuva da doluysa zayıf olanı:
    /// karşılaştırma da "Tak" da onunla (GameClient.Equip yuvayı sunucuya söyler). Boş yuva varsa bos.
    public static (bool bos, EquippedItem takili) WornFor(ItemDef it, InventoryState inv)
    {
        EquippedItem worn = null;
        bool emptySlot = false;
        foreach (var s in SameSlots(it.EquipSlot))
        {
            EquippedItem e = null;
            foreach (var x in inv.Equipped) if (x.Slot == s && !string.IsNullOrEmpty(x.ItemId)) e = x;
            if (e == null) emptySlot = true;
            else if (worn == null || OneriKarti.Puan(e) < OneriKarti.Puan(worn)) worn = e;
        }
        return (emptySlot, worn);
    }

    /// Aynı tür eşyanın gidebildiği yuvalar; hangisine takılacağını WornFor söyler.
    public static EquipSlot[] SameSlots(EquipSlot s)
    {
        switch (s)
        {
            case EquipSlot.EquipRing1: case EquipSlot.EquipRing2: return new[] { EquipSlot.EquipRing1, EquipSlot.EquipRing2 };
            case EquipSlot.EquipEarring1: case EquipSlot.EquipEarring2: return new[] { EquipSlot.EquipEarring1, EquipSlot.EquipEarring2 };
            default: return new[] { s };
        }
    }

    // ---- Silah ve zırhın stat şartı (sunucu: gamedata.Item.MeetsStatReq) ----

    static readonly string[] ReqStatKeys = { "guc", "cev", "zeka", "day" }; // StatInfo sırası

    public static string StatName(string key) => key switch
    {
        "guc" => "Güç", "cev" => "Çeviklik", "zeka" => "Zekâ", "day" => "Dayanıklılık", "zeka_guc" => "Zekâ ya da Güç", _ => key,
    };

    /// Karakterin kendi statı (başlangıç + seviye + dağıtılan puan; eşya ve buff hariç). Bilinmiyorsa (düello maçı,
    /// henüz gelmedi) -1.
    public static int OwnStat(string key)
    {
        if (key == "zeka_guc") return System.Math.Max(OwnStat("zeka"), OwnStat("guc")); // Sağlıkçı zırhı: yüksek olan
        var me = NetworkManager.Instance?.Client?.Me;
        int i = System.Array.IndexOf(ReqStatKeys, key);
        if (me == null || i < 0 || i >= me.StatInfo.Count) return -1;
        return me.StatInfo[i].Base;
    }

    /// Eşyanın stat şartı tutuyor mu (şart yoksa ya da stat bilinmiyorsa evet). Kırmızı göstermek içindir; asıl
    /// denetim sunucuda.
    public static bool MeetsStatReq(ItemDef it)
    {
        if (it == null || string.IsNullOrEmpty(it.ReqStat)) return true;
        int own = OwnStat(it.ReqStat), day = OwnStat("day");
        return (own < 0 || own >= it.ReqValue) && (day < 0 || day >= it.ReqVit);
    }

    /// "200 Güç ve 100 Dayanıklılık": eşyanın stat şartı.
    public static string StatReqText(ItemDef it) =>
        $"{it.ReqValue} {StatName(it.ReqStat)}" + (it.ReqVit > 0 ? $" ve {it.ReqVit} {StatName("day")}" : "");

    /// Takılı ve stat şartı tutan silah (saldırısı sayılan); yoksa null.
    public static ItemDef ActiveWeapon()
    {
        var inv = NetworkManager.Instance?.Client?.Inventory;
        if (inv == null) return null;
        foreach (var e in inv.Equipped)
            if (e.Slot == EquipSlot.EquipWeapon && Item(e.ItemId) is ItemDef w && MeetsStatReq(w)) return w;
        return null;
    }

    /// Eşya yay mı (Çevik'in Okçu yolu; ItemDef.weapon_kind).
    public static bool IsBow(ItemDef it) => it != null && it.WeaponKind == "yay";

    /// Ortak bekleme (sn; genel.yaml → dovus.ortak_bekleme). Eski sunucu göndermiyorsa 0,8.
    public static float GlobalCooldown => Data != null && Data.GlobalCooldownMs > 0 ? Data.GlobalCooldownMs / 1000f : 1f;

    /// Normal vuruşun menzili: sınıfın menzili; yay takılıyken GameData.bow_range; Güç şartlı silahla Sağlıkçı yakın dövüşür (ClassDef.str_weapon_range).
    public static float AttackRange(CharacterClass c)
    {
        var cd = Class(c);
        if (cd == null) return 2.5f;
        if (IsBow(ActiveWeapon()) && Data != null && Data.BowRange > 0) return Data.BowRange; // Okçu yolu
        if (cd.StrWeaponRange > 0 && ActiveWeapon()?.ReqStat == "guc") return cd.StrWeaponRange;
        return cd.AttackRange;
    }

    /// Skill neden kullanılamıyor (sunucudaki denetimin aynısı; asıl denetim sunucuda): kısa yazı (yuva rozeti) ve
    /// uzun yazı (bilgi kutusu, uyarı). Kullanılabiliyorsa ikisi de boş.
    public static (string badge, string text) SkillLock(SkillDef sk, int level)
    {
        switch (LockReason(sk, level, out int need, out int own))
        {
            case SkillLockKind.Level: return ($"Sv {sk.Level}", $"Seviye {sk.Level}'de açılır");
            case SkillLockKind.WeaponStat:
            {
                string w = WeaponStatName(sk);
                return (w, $"{w} takılıyken kullanılır");
            }
            case SkillLockKind.Bow: return ("Yay", "Yay takılıyken kullanılır");
            case SkillLockKind.Dagger: return ("Hançer", "Hançer takılıyken kullanılır");
            case SkillLockKind.Int: return ($"Zekâ {need}", $"Zekâ {need} gerekli (sen {own})");
            default: return ("", "");
        }
    }

    /// SkillLock'un yalnız kısa yazısı (yuva rozeti), metinler önbellekten: HUD her karede çağırır,
    /// her karede yeni yazı üretmesin. Kullanılabiliyorsa boş.
    /// Skill'in bu basıştaki MP'si: yüzdeyle harcayanda (yetenekler.yaml → mp_yuzde; ana skill'ler ve hançer
    /// skill'leri) azami MP'nin o yüzdesi, değilse sabit mp. Sunucu küsuratı biriktirir; bu yuvarlanmış yaklaşık değer.
    public static int SkillMp(SkillDef sk)
    {
        if (sk == null) return 0;
        if (sk.MpPercent <= 0) return sk.Mp;
        int max = NetworkManager.Instance?.Client?.Me?.MaxMp ?? 0;
        return System.Math.Max(sk.Mp, (int)System.Math.Round(max * sk.MpPercent / 100.0));
    }

    public static string SkillLockBadge(SkillDef sk, int level)
    {
        switch (LockReason(sk, level, out int need, out _))
        {
            case SkillLockKind.Level: return Cached(LevelBadges, sk.Level, "Sv ");
            case SkillLockKind.WeaponStat: return WeaponStatName(sk);
            case SkillLockKind.Bow: return "Yay";
            case SkillLockKind.Dagger: return "Hançer";
            case SkillLockKind.Int: return Cached(IntBadges, need, "Zekâ ");
            default: return "";
        }
    }

    enum SkillLockKind { None, Level, WeaponStat, Bow, Dagger, Int }

    /// Skill neden kilitli (sunucudaki denetimin aynısı). Int'de need gereken, own oyuncunun Zekâsı.
    static SkillLockKind LockReason(SkillDef sk, int level, out int need, out int own)
    {
        need = own = 0;
        if (sk == null) return SkillLockKind.None;
        if (level < sk.Level) return SkillLockKind.Level;
        if (sk.Duel) return SkillLockKind.None;
        if (!string.IsNullOrEmpty(sk.WeaponStat) && ActiveWeapon()?.ReqStat != sk.WeaponStat) return SkillLockKind.WeaponStat;
        if (sk.WeaponKind == "yay" && !IsBow(ActiveWeapon())) return SkillLockKind.Bow;
        if (sk.WeaponKind == "hancer" && (ActiveWeapon() == null || IsBow(ActiveWeapon()))) return SkillLockKind.Dagger;
        if (sk.IntReq && Data != null)
        {
            need = Mathf.CeilToInt(level * Data.IntReqPerLevel - 0.0001f);
            own = OwnStat("zeka");
            if (own >= 0 && own < need) return SkillLockKind.Int;
        }
        return SkillLockKind.None;
    }

    static readonly Dictionary<int, string> LevelBadges = new(), IntBadges = new();
    static readonly Dictionary<string, string> WeaponNames = new();

    static string Cached(Dictionary<int, string> cache, int n, string prefix)
    {
        if (!cache.TryGetValue(n, out var s)) cache[n] = s = prefix + n;
        return s;
    }

    static string WeaponStatName(SkillDef sk)
    {
        if (sk.WeaponStat == "guc" && sk.Class == CharacterClass.ClassPriest) return "Güç topuzu";
        if (!WeaponNames.TryGetValue(sk.WeaponStat, out var s)) WeaponNames[sk.WeaponStat] = s = $"{StatName(sk.WeaponStat)} silahı";
        return s;
    }

    /// Oyuncunun seviyesi ve sınıfı (bilgi kartındaki "gereken" satırları için).
    struct NetworkClientView
    {
        public int Level => NetworkManager.Instance?.Client?.Me?.Level ?? 0;
        public CharacterClass Class => NetworkManager.Instance?.Client?.World?.Character?.Class ?? CharacterClass.ClassNone;
    }

    // ---- Tüccarlar (şehirde ve bölge girişlerinde) ----

    /// Konumdaki tüccarın tanımı (sattığı türler). Bulunamazsa null: o zaman dükkândaki her şey gösterilir.
    public static MapShop ShopAt(float x, float z)
    {
        if (Data == null) return null;
        MapShop best = null;
        float bd = 4f;
        foreach (var m in Data.Maps)
            foreach (var s in m.Shops)
            {
                float d = new Vector2(s.Pos.X - x, s.Pos.Z - z).Length();
                if (d < bd) { bd = d; best = s; }
            }
        return best;
    }

    public static bool ShopSells(MapShop shop, ItemDef it) => it != null && (shop == null || shop.Types_.Count == 0 || shop.Types_.Contains(it.Type));
}
