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

    public static ItemDef Item(string id) => Data != null && id != null && Items.TryGetValue(id, out var i) ? i : null;
    public static SkillDef Skill(string id) => Data != null && id != null && Skills.TryGetValue(id, out var s) ? s : null;
    public static MonsterDef Monster(string id) => Data != null && id != null && Monsters.TryGetValue(id, out var m) ? m : null;
    public static ClassDef Class(CharacterClass c) => Data != null && Classes.TryGetValue(c, out var x) ? x : null;

    public static string ItemName(string id) => Item(id)?.Name ?? id;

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
    public static string Describe(ItemDef it)
    {
        if (it == null) return "";
        var sb = new System.Text.StringBuilder();
        sb.Append(TypeName(it.Type));
        if (it.Rare) sb.Append(" · [color=#ffb347]Nadir[/color]");
        sb.Append($" · Seviye {it.Level}\n");
        if (it.Classes.Count > 0)
        {
            var names = new List<string>();
            foreach (var c in it.Classes) names.Add(GameTexts.ClassName(c));
            sb.Append("Sınıf: " + string.Join(", ", names) + "\n");
        }
        if (it.HealHp > 0) sb.Append($"+{it.HealHp} HP doldurur\n");
        if (it.HealMp > 0) sb.Append($"+{it.HealMp} MP doldurur\n");
        if (it.Attack > 0) sb.Append($"Saldırı +{it.Attack}\n");
        if (it.Armor > 0) sb.Append($"Zırh +{it.Armor}\n");
        if (it.Str > 0) sb.Append($"Güç +{it.Str}  ");
        if (it.Dex > 0) sb.Append($"Çeviklik +{it.Dex}  ");
        if (it.Int > 0) sb.Append($"Zekâ +{it.Int}  ");
        if (it.Vit > 0) sb.Append($"Dayanıklılık +{it.Vit}");
        if (!string.IsNullOrEmpty(it.Description)) sb.Append("\n[color=#a0a4ad]" + it.Description + "[/color]");
        return sb.ToString().TrimEnd();
    }
}
