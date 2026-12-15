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
        Items.Clear(); Skills.Clear(); Monsters.Clear(); Classes.Clear();
        if (d == null) return;
        foreach (var i in d.Items) Items[i.Id] = i;
        foreach (var s in d.Skills) Skills[s.Id] = s;
        foreach (var m in d.Monsters) Monsters[m.Id] = m;
        foreach (var c in d.Classes) Classes[c.Class] = c;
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

    /// Artılı eşya adı: "+5 Çelik Kılıç".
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

    /// Eşyanın özelliklerini birkaç satırda anlatır (detay penceresi için).
    public static string Describe(ItemDef it, int plus = 0)
    {
        if (it == null) return "";
        var sb = new System.Text.StringBuilder();
        sb.Append(TypeName(it.Type));
        if (it.Unique) sb.Append($" · [color=#{UniqueColor.ToHtml(false)}]Unique[/color]");
        else if (it.Rare) sb.Append($" · [color=#{RareColor.ToHtml(false)}]Nadir[/color]");
        sb.Append($" · Seviye {it.Level}");
        var tier = TierOf(it);
        if (tier != null) sb.Append($" · {tier.Name} kademe");
        sb.Append("\n");
        if (it.Classes.Count > 0)
        {
            var names = new List<string>();
            foreach (var c in it.Classes) names.Add(GameTexts.ClassName(c));
            sb.Append("Sınıf: " + string.Join(", ", names) + "\n");
        }
        if (it.HealHp > 0) sb.Append($"+{it.HealHp} HP doldurur\n");
        if (it.HealMp > 0) sb.Append($"+{it.HealMp} MP doldurur\n");
        bool weapon = it.Type == "silah";
        int atk = weapon ? WithPlus(it.Attack, plus) : it.Attack;
        int arm = weapon ? it.Armor : WithPlus(it.Armor, plus);
        if (atk > 0) sb.Append($"Saldırı +{atk}" + (weapon && plus > 0 ? $" [color=#a0a4ad](taban {it.Attack}, +%{PlusBonus(plus)})[/color]" : "") + "\n");
        if (arm > 0) sb.Append($"Zırh +{arm}" + (!weapon && plus > 0 ? $" [color=#a0a4ad](taban {it.Armor}, +%{PlusBonus(plus)})[/color]" : "") + "\n");
        if (it.Str > 0) sb.Append($"Güç +{it.Str}  ");
        if (it.Dex > 0) sb.Append($"Çeviklik +{it.Dex}  ");
        if (it.Int > 0) sb.Append($"Zekâ +{it.Int}  ");
        if (it.Vit > 0) sb.Append($"Dayanıklılık +{it.Vit}");
        if (!string.IsNullOrEmpty(it.Description)) sb.Append("\n[color=#a0a4ad]" + it.Description + "[/color]");
        return sb.ToString().TrimEnd();
    }
}
