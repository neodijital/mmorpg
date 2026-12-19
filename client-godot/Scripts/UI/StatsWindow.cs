using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Karakter penceresi: üstte ad/sınıf/seviye, XP ve Gold; en solda ekipman (ortada karakterin 3B modeli, takılı eşya
/// yuvaları vücuttaki yerlerinde: EquipDoll), ortada dağıtılan özellikler (+ butonları), sağda savaş değerleri ve takılı eşyalardan gelen bonuslar (özellikler, dirençler, savunmalar) ile etkin etkiler.
/// İki sütun da kendi içinde kayar; pencere hiçbir ekranda taşmaz.
public partial class StatsWindow : GameWindow
{
    const string Good = "#7ee07e";
    const string Dim = "#a0a4ad";
    const string Head = "#e0a838";

    RichTextLabel _info;
    RichTextLabel _side;
    Label _free;
    readonly Dictionary<StatType, RichTextLabel> _values = new Dictionary<StatType, RichTextLabel>();
    readonly Dictionary<StatType, Button> _plus = new Dictionary<StatType, Button>();
    readonly Dictionary<StatType, Label> _hints = new Dictionary<StatType, Label>();
    readonly Dictionary<StatType, string> _hintText = new Dictionary<StatType, string>();
    EquipDoll _doll;

    public StatsWindow() : base("Karakter", new Vector2(1880, 840))
    {
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 4);
        Body.AddChild(_info);

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 24);
        Body.AddChild(cols);

        // En sol: ekipman (karakter ve takılı eşyalar)
        _doll = new EquipDoll();
        cols.AddChild(_doll);

        // Orta: özellikler
        var left = Column(cols, 0.72f);
        _free = UiKit.Label(left, "", UiTheme.FontSmall + 2, UiTheme.Accent);
        AddStatRow(left, StatType.StatStr, "Güç", "Savaşçı ve Çevik vuruşu");
        AddStatRow(left, StatType.StatDex, "Çeviklik", "Kritik ve isabet");
        AddStatRow(left, StatType.StatInt, "Zekâ", "Büyü gücü ve MP");
        AddStatRow(left, StatType.StatVit, "Dayanıklılık", "HP ve defans");

        // Sağ: savaş değerleri ve bonuslar
        var right = Column(cols, 1f);
        _side = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        // Sol tarafta ekipman bölümü de olduğu için bu sütun biraz dar: yazı bir boy küçük (adlar tek satıra sığsın).
        _side.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        _side.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 2);
        _side.AddThemeConstantOverride("table_h_separation", 12);
        _side.AddThemeConstantOverride("table_v_separation", 4);
        right.AddChild(_side);
    }

    /// Koyu zeminli, kendi içinde dikey kayan bir sütun.
    VBoxContainer Column(Control parent, float ratio)
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio,
        };
        var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.22f) };
        sb.SetCornerRadiusAll(14);
        sb.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel", sb);
        parent.AddChild(panel);
        var sc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(sc);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 10);
        sc.AddChild(list);
        return list;
    }

    void AddStatRow(Control parent, StatType st, string name, string hint)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        parent.AddChild(row);
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 0);
        row.AddChild(col);
        var top = new HBoxContainer();
        col.AddChild(top);
        var l = UiKit.Label(top, name, UiTheme.FontNormal);
        l.CustomMinimumSize = new Vector2(170, 0);
        l.AutowrapMode = TextServer.AutowrapMode.Off;
        var val = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        val.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontNormal);
        val.AddThemeColorOverride("default_color", UiTheme.Accent);
        top.AddChild(val);
        _hints[st] = UiKit.Label(col, hint, UiTheme.FontSmall - 4, UiTheme.TextDim);
        _hintText[st] = hint;
        var b = UiKit.Button(row, "+", () => Client.AddStat(st, 1), UiTheme.AccentDark, UiTheme.FontLarge, 76);
        b.CustomMinimumSize = new Vector2(84, 76);
        b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _values[st] = val;
        _plus[st] = b;
    }

    /// Takılı eşyalardan gelen toplam bonuslar.
    struct Gear
    {
        public int Str, Dex, Int, Vit, Atk, Def, Fire, Ice, Lightning, Sword, Dagger;
    }

    Gear SumGear()
    {
        var g = new Gear();
        var inv = Client.Inventory;
        if (inv == null) return g;
        foreach (var e in inv.Equipped)
        {
            if (string.IsNullOrEmpty(e.ItemId)) continue;
            var it = GameDB.Item(e.ItemId);
            if (it == null) continue;
            var (a, d) = GameDB.Power(it, e.Plus);
            g.Atk += a; g.Def += d;
            g.Str += it.Str; g.Dex += it.Dex; g.Int += it.Int; g.Vit += it.Vit;
            g.Fire += it.FireResist; g.Ice += it.IceResist; g.Lightning += it.LightningResist;
            g.Sword += it.SwordDefense; g.Dagger += it.DaggerDefense;
        }
        return g;
    }

    static string Cell(string a, string b) => $"[cell]{a}[/cell][cell padding=0,0,18,0]{b}[/cell]";
    static string Bonus(int v, string prefix = "+", string suffix = "") =>
        v > 0 ? $"[color={Good}]{prefix}{v}{suffix}[/color]" : v < 0 ? $"[color=#e06060]{v}{suffix}[/color]" : $"[color={Dim}]—[/color]";

    /// 1 puanın etkisi: "Saldırı +2, Kritik +%0,1" (değişmeyenler yazılmaz).
    static string PreviewText(StatInfo i)
    {
        var parts = new List<string>();
        if (i.DAttack != 0) parts.Add($"Saldırı {i.DAttack:+0;-0}");
        if (i.DArmor != 0) parts.Add($"Defans {i.DArmor:+0;-0}");
        if (i.DMaxHp != 0) parts.Add($"Can {i.DMaxHp:+0;-0}");
        if (i.DMaxMp != 0) parts.Add($"Mana {i.DMaxMp:+0;-0}");
        if (Mathf.Abs(i.DCrit) >= 0.0005f) parts.Add(($"Kritik +%{i.DCrit * 100:0.0}").Replace('.', ','));
        return string.Join(", ", parts);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var me = Client.Me;
        var c = Client.World?.Character;
        if (me == null || c == null) return;
        _doll.Refresh();
        var g = SumGear();

        string xp = me.ExpNext > 0 ? $"{me.Exp:N0} / {me.ExpNext:N0}" : "en üst seviye";
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]  ·  {GameTexts.ClassName(c.Class)}  ·  Seviye {me.Level}\n" +
                     $"[color={Dim}]XP[/color] {xp}     [color={Head}]{Gold(me.Gold)}[/color]";

        // Stat kuralı (kurgu 2): her stat "taban (+eşya)"; taban = otomatik + serbest (sınıra sayılan), eşya ve buff ayrı.
        // "+" basmadan önce 1 puanın etkisi önizlenir (sunucu hesaplar); stat sınıra gelince "+" kapanır.
        bool duel = Client.InDuel; // maçta sunucu turnuva değerlerini yollar: eşyadan gelen yok sayılır
        int cap = me.StatCap;
        StatType[] order = { StatType.StatStr, StatType.StatDex, StatType.StatInt, StatType.StatVit };
        int[] totals = { me.Str, me.Dex, me.Int, me.Vit };
        for (int i = 0; i < order.Length; i++)
        {
            var st = order[i];
            var info = !duel && i < me.StatInfo.Count ? me.StatInfo[i] : null;
            int baseV = info?.Base ?? totals[i];
            int bonus = totals[i] - baseV;
            bool atCap = info != null && cap > 0 && baseV >= cap;
            string capTxt = atCap ? $"  [color=#e0a838][font_size={UiTheme.FontSmall - 2}]sınırda ({cap})[/font_size][/color]" : "";
            _values[st].Text = (bonus > 0 ? $"{baseV}  [color={Good}][font_size={UiTheme.FontSmall - 2}](+{bonus})[/font_size][/color]"
                : bonus < 0 ? $"{baseV}  [color=#e06060][font_size={UiTheme.FontSmall - 2}]({bonus})[/font_size][/color]"
                : baseV.ToString()) + capTxt;
            string preview = info == null || atCap ? "" : PreviewText(info);
            _hints[st].Text = preview != "" ? $"{_hintText[st]}  ·  +1 puan: {preview}" : _hintText[st];
            _plus[st].Disabled = me.FreePoints <= 0 || atCap;
            _plus[st].Visible = !duel;
        }
        _free.Text = duel ? "Düello maçı: herkesin puanı eşit dağıtılmış, puan dağıtılmaz"
            : (me.FreePoints > 0 ? $"Dağıtılacak puan: {me.FreePoints}" : "Dağıtılacak puan yok (her seviyede gelir)")
              + (cap > 0 ? $"  ·  bir stat en çok {cap} (eşya hariç)" : "");

        var sb = new System.Text.StringBuilder();
        sb.Append($"[b][color={Head}]Savaş Değerleri[/color][/b]\n[table=4]");
        sb.Append(Cell("Can (HP)", $"{me.Hp} / {me.MaxHp}"));
        sb.Append(Cell("Mana (MP)", $"{me.Mp} / {me.MaxMp}"));
        sb.Append(Cell("Saldırı", me.Attack.ToString()));
        sb.Append(Cell("Defans", me.Armor.ToString()));
        sb.Append(Cell("Kritik", $"%{me.CritChance * 100:0}"));
        // Şifa gücü (Sağlıkçı): şifa ve kalkanlar bununla (eşya saldırısı + Zekâ × 2), Güç topuzunda da.
        sb.Append(c.Class == CharacterClass.ClassPriest && me.HealPower > 0 ? Cell("Şifa gücü", me.HealPower.ToString()) : Cell("", ""));
        sb.Append("[/table]\n\n");
        // Takılı silahın stat şartı tutmuyorsa (ör. puan sıfırlandı) saldırısı sayılmaz: uyar.
        var inv = Client.Inventory;
        if (!duel && inv != null)
            foreach (var e in inv.Equipped)
                if (e.Slot == EquipSlot.EquipWeapon && GameDB.Item(e.ItemId) is ItemDef w && !GameDB.MeetsStatReq(w))
                    sb.Append($"[color=#ff6b6b]⚠ {UiKit.EscapeBb(w.Name)} için {w.ReqValue} {GameDB.StatName(w.ReqStat)} gerekli: " +
                              "silahın saldırısı sayılmıyor.[/color]\n\n");

        sb.Append($"[b][color={Head}]Bonus Statlar[/color][/b]  [color={Dim}](takılı eşyalardan)[/color]\n[table=4]");
        sb.Append(Cell("Saldırı", Bonus(g.Atk)));
        sb.Append(Cell("Defans", Bonus(g.Def)));
        sb.Append(Cell("Güç", Bonus(g.Str)));
        sb.Append(Cell("Çeviklik", Bonus(g.Dex)));
        sb.Append(Cell("Zekâ", Bonus(g.Int)));
        sb.Append(Cell("Dayanıklılık", Bonus(g.Vit)));
        sb.Append(Cell("Alev Direnci", Bonus(g.Fire)));
        sb.Append(Cell("Buz Direnci", Bonus(g.Ice)));
        sb.Append(Cell("Yıldırım Direnci", Bonus(g.Lightning)));
        sb.Append(Cell("Kılıç Savunması", Bonus(g.Sword, "%")));
        sb.Append(Cell("Hançer Savunması", Bonus(g.Dagger, "%")));
        sb.Append(Cell("", ""));
        sb.Append("[/table]");

        if (me.Effects.Count > 0)
        {
            var names = new List<string>();
            foreach (var e in me.Effects) names.Add(GameTexts.EffectName(e));
            sb.Append($"\n\n[b][color={Head}]Etkin Etkiler[/color][/b]\n{string.Join(", ", names)}");
        }
        _side.Text = sb.ToString();
    }
}
