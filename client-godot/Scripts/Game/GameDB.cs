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

    static GameData Data
    {
        get
        {
            var d = NetworkManager.Instance?.Client?.Data;
            if (d != _src) Rebuild(d);
            return d;
        }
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

    public static long UpgradeFee(ItemDef it, int target) =>
        Upgrade == null || it == null ? 0 : (long)System.Math.Round(it.Price * Upgrade.FeeRatio * target, System.MidpointRounding.AwayFromZero);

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
            case "parsomen": return "Parşömen";
            case "kutu": return "Kutu";
            case "binek": return "Binek Mührü";
            case "sc": return "Buff Parşömeni";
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
        bool weapon = it.Type == "silah";
        return (weapon ? WithPlus(it.Attack, plus) : it.Attack, weapon ? it.Armor : WithPlus(it.Armor, plus));
    }

    /// Eşyanın bilgi kartı (BBCode): tür, nadirlik, gereken seviye/sınıf (karşılanmıyorsa kırmızı), saldırı, defans,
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
            sb.Append($"[color={Dim}]Yay · {Data.BowRange:0} m menzil · {Data.BowAttackIntervalMs / 1000f:0.0} sn'de bir vuruş[/color]\n");
        // Özel silah: renk tonu ve nereden çıktığı (esyalar.yaml → kaynak).
        if (it.Source == "boss" || it.Source == "kutu")
        {
            string where = it.Source == "boss" ? "Sadece bosslardan düşer" : "Sadece kutulardan çıkar";
            sb.Append($"[color=#{ItemColor(it).Lightened(0.25f).ToHtml(false)}]◆ Özel silah · {where}[/color]\n");
        }

        var me = Me;
        // Gerekenler. Silahta seviye şartı yok: karakterin kendi statı (eşya ve buff hariç) silahın stat şartını tutmalı.
        if (!string.IsNullOrEmpty(it.ReqStat))
        {
            int own = OwnStat(it.ReqStat);
            bool ok = own < 0 || own >= it.ReqValue;
            sb.Append($"[color={(ok ? Dim : Bad)}]Gereken: {it.ReqValue} {StatName(it.ReqStat)}" + (ok ? "" : $" (sen {own})") + "[/color]\n");
            sb.Append($"[color={Dim}]Eşya seviyesi: {it.Level}[/color]\n");
        }
        else if (it.Level > 1 || it.EquipSlot != EquipSlot.EquipNone)
        {
            bool ok = me.Level <= 0 || me.Level >= it.Level;
            sb.Append($"[color={(ok ? Dim : Bad)}]Gereken seviye: {it.Level}" + (ok ? "" : $" (sen {me.Level})") + "[/color]\n");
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
        if (atk > 0) stats.Add($"Saldırı +{atk}" + (weapon && plus > 0 ? $" [color={Dim}](taban {it.Attack}, +%{PlusBonus(plus)})[/color]" : ""));
        if (def > 0) stats.Add($"Defans +{def}" + (!weapon && plus > 0 ? $" [color={Dim}](taban {it.Armor}, +%{PlusBonus(plus)})[/color]" : ""));
        if (it.Str > 0) stats.Add($"Güç +{it.Str}");
        if (it.Dex > 0) stats.Add($"Çeviklik +{it.Dex}");
        if (it.Int > 0) stats.Add($"Zekâ +{it.Int}");
        if (it.Vit > 0) stats.Add($"Dayanıklılık +{it.Vit}");
        // Takı dirençleri (kurgu 3.4)
        if (it.FireResist > 0) stats.Add($"Alev Direnci +{it.FireResist}");
        if (it.IceResist > 0) stats.Add($"Buz Direnci +{it.IceResist}");
        if (it.LightningResist > 0) stats.Add($"Yıldırım Direnci +{it.LightningResist}");
        if (it.SwordDefense > 0) stats.Add($"Kılıç Savunması %{it.SwordDefense}");
        if (it.DaggerDefense > 0) stats.Add($"Hançer Savunması %{it.DaggerDefense}");
        foreach (var st in stats) sb.Append($"[color={Good}]• {st}[/color]\n");
        if (stats.Count == 0 && it.Type == "parsomen") sb.Append($"[color={Good}]• Demirci'de eşya yükseltmekte kullanılır[/color]\n");
        if (!string.IsNullOrEmpty(it.Description)) sb.Append($"[i][color={Dim}]{it.Description}[/color][/i]\n");
        return sb.ToString().TrimEnd();
    }

    /// Giyilebilir eşyayı, aynı yuvada şu an takılı olanla karşılaştırır ("Takılı: Deri Zırh  Defans +4 ▲").
    /// Giyilemeyen eşyada boş döner.
    public static string CompareEquipped(ItemDef it, int plus = 0)
    {
        if (it == null || it.EquipSlot == EquipSlot.EquipNone) return "";
        var inv = NetworkManager.Instance?.Client?.Inventory;
        if (inv == null) return "";
        // Aynı yuvaya giden takılı eşyalar (yüzük/küpe ikişer): en zayıfıyla karşılaştır.
        EquippedItem worn = null;
        int wornScore = int.MaxValue;
        bool emptySlot = false;
        var slots = SameSlots(it.EquipSlot);
        foreach (var s in slots)
        {
            EquippedItem e = null;
            foreach (var x in inv.Equipped) if (x.Slot == s && !string.IsNullOrEmpty(x.ItemId)) e = x;
            if (e == null) { emptySlot = true; continue; }
            var (a, d) = Power(Item(e.ItemId), e.Plus);
            if (a + d < wornScore) { wornScore = a + d; worn = e; }
        }
        if (emptySlot || worn == null) return $"[color={Dim}]Bu yuvada takılı eşyan yok.[/color]";
        var w = Item(worn.ItemId);
        var (na, nd) = Power(it, plus);
        var (oa, od) = Power(w, worn.Plus);
        var parts = new List<string>();
        void Diff(string name, int n, int o)
        {
            int d = n - o;
            if (d > 0) parts.Add($"[color={Good}]{name} +{d} ▲[/color]");
            else if (d < 0) parts.Add($"[color={Bad}]{name} {d} ▼[/color]");
        }
        Diff("Saldırı", na, oa);
        Diff("Defans", nd, od);
        Diff("Güç", it.Str, w?.Str ?? 0);
        Diff("Çeviklik", it.Dex, w?.Dex ?? 0);
        Diff("Zekâ", it.Int, w?.Int ?? 0);
        Diff("Dayanıklılık", it.Vit, w?.Vit ?? 0);
        Diff("Alev Direnci", it.FireResist, w?.FireResist ?? 0);
        Diff("Buz Direnci", it.IceResist, w?.IceResist ?? 0);
        Diff("Yıldırım Direnci", it.LightningResist, w?.LightningResist ?? 0);
        Diff("Kılıç Savunması", it.SwordDefense, w?.SwordDefense ?? 0);
        Diff("Hançer Savunması", it.DaggerDefense, w?.DaggerDefense ?? 0);
        string diff = parts.Count == 0 ? $"[color={Dim}]aynı güçte[/color]" : string.Join("  ", parts);
        return $"[color={Dim}]Takılıya göre ({UiKit.EscapeBb(ItemName(worn.ItemId, worn.Plus))}):[/color] {diff}";
    }

    static EquipSlot[] SameSlots(EquipSlot s)
    {
        switch (s)
        {
            case EquipSlot.EquipRing1: case EquipSlot.EquipRing2: return new[] { EquipSlot.EquipRing1, EquipSlot.EquipRing2 };
            case EquipSlot.EquipEarring1: case EquipSlot.EquipEarring2: return new[] { EquipSlot.EquipEarring1, EquipSlot.EquipEarring2 };
            default: return new[] { s };
        }
    }

    // ---- Silahın stat şartı (sunucu: gamedata.Item.MeetsStatReq) ----

    static readonly string[] ReqStatKeys = { "guc", "cev", "zeka", "day" }; // StatInfo sırası

    public static string StatName(string key) => key switch
    {
        "guc" => "Güç", "cev" => "Çeviklik", "zeka" => "Zekâ", "day" => "Dayanıklılık", _ => key,
    };

    /// Karakterin kendi statı (başlangıç + seviye + dağıtılan puan; eşya ve buff hariç). Bilinmiyorsa (düello maçı,
    /// henüz gelmedi) -1.
    public static int OwnStat(string key)
    {
        var me = NetworkManager.Instance?.Client?.Me;
        int i = System.Array.IndexOf(ReqStatKeys, key);
        if (me == null || i < 0 || i >= me.StatInfo.Count) return -1;
        return me.StatInfo[i].Base;
    }

    /// Silahın stat şartı tutuyor mu (şart yoksa ya da stat bilinmiyorsa evet). Kırmızı göstermek içindir; asıl
    /// denetim sunucuda.
    public static bool MeetsStatReq(ItemDef it)
    {
        if (it == null || string.IsNullOrEmpty(it.ReqStat)) return true;
        int own = OwnStat(it.ReqStat);
        return own < 0 || own >= it.ReqValue;
    }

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
        if (sk == null) return ("", "");
        if (level < sk.Level) return ($"Sv {sk.Level}", $"Seviye {sk.Level}'de açılır");
        if (sk.Duel) return ("", "");
        if (!string.IsNullOrEmpty(sk.WeaponStat) && ActiveWeapon()?.ReqStat != sk.WeaponStat)
        {
            string w = sk.WeaponStat == "guc" && sk.Class == CharacterClass.ClassPriest ? "Güç topuzu" : $"{StatName(sk.WeaponStat)} silahı";
            return (w, $"{w} takılıyken kullanılır");
        }
        if (sk.WeaponKind == "yay" && !IsBow(ActiveWeapon())) return ("Yay", "Yay takılıyken kullanılır");
        if (sk.WeaponKind == "hancer" && (ActiveWeapon() == null || IsBow(ActiveWeapon())))
            return ("Hançer", "Hançer takılıyken kullanılır");
        if (sk.IntReq && Data != null)
        {
            int need = Mathf.CeilToInt(level * Data.IntReqPerLevel - 0.0001f);
            int own = OwnStat("zeka");
            if (own >= 0 && own < need) return ($"Zekâ {need}", $"Zekâ {need} gerekli (sen {own})");
        }
        return ("", "");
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
