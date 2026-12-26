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
    Label _xpYazi;
    ProgressBar _xpCubuk;
    Label _free;
    readonly Dictionary<StatType, RichTextLabel> _values = new Dictionary<StatType, RichTextLabel>();
    readonly Dictionary<StatType, Button> _plus = new Dictionary<StatType, Button>();
    readonly Dictionary<StatType, Label> _hints = new Dictionary<StatType, Label>();
    readonly Dictionary<StatType, string> _hintText = new Dictionary<StatType, string>();
    EquipDoll _doll;
    Button _adimBtn, _onerBtn;
    int _adim = 1;

    /// + düğmesi: seçili adım kadar, ama kalan puanı ve stat sınırını aşmadan.
    void PuanVer(StatType st)
    {
        var me = Client.Me;
        if (me == null) return;
        int n = Math.Min(_adim, me.FreePoints);
        int i = Array.IndexOf(Sira, st);
        if (me.StatCap > 0 && i >= 0 && i < me.StatInfo.Count) n = Math.Min(n, me.StatCap - me.StatInfo[i].Base);
        if (n > 0) Client.AddStat(st, n);
    }

    /// Puanların önerilen dağılımı: üçte ikisi ana stata (saldırı ve silah şartı), kalanı Dayanıklılık'a (can ve zırh şartı).
    /// Denge ölçümlerindeki botlarla aynı (server/internal/game/testbots.go → outfitBot): her kademenin eşyası giyilebilir.
    /// Sağlıkçı hangi yola (Zekâ ya da Güç) daha çok puan verdiyse o yolda sürer.
    static (StatType ana, int anaPuan, int day) Onerilen(PlayerState me, CharacterClass sinif)
    {
        if (me == null || me.FreePoints <= 0 || me.StatInfo.Count < 4) return (StatType.StatStr, 0, 0);
        int Taban(StatType t) => me.StatInfo[Array.IndexOf(Sira, t)].Base;
        int Yer(StatType t) => me.StatCap > 0 ? Math.Max(0, me.StatCap - Taban(t)) : int.MaxValue;
        var ana = sinif switch
        {
            CharacterClass.ClassWarrior => StatType.StatStr,
            CharacterClass.ClassRogue => StatType.StatDex,
            CharacterClass.ClassMage => StatType.StatInt,
            _ => Taban(StatType.StatStr) > Taban(StatType.StatInt) ? StatType.StatStr : StatType.StatInt,
        };
        int a = Math.Min((me.FreePoints * 2 + 2) / 3, Yer(ana));
        int d = Math.Min(me.FreePoints - a, Yer(StatType.StatVit));
        a = Math.Min(me.FreePoints - d, Yer(ana));   // Dayanıklılık sınırdaysa artan ana stata
        return (ana, a, d);
    }

    void OnerilenDagit()
    {
        var (ana, a, d) = Onerilen(Client.Me, Client.World?.Character?.Class ?? CharacterClass.ClassWarrior);
        if (a + d <= 0) return;
        string anaAd = GameDB.StatName(ana == StatType.StatStr ? "guc" : ana == StatType.StatDex ? "cev" : "zeka");
        string dagilim = (a > 0 ? $"{anaAd} +{a}" : "") + (a > 0 && d > 0 ? "   ·   " : "") + (d > 0 ? $"Dayanıklılık +{d}" : "");
        GameUI.Instance?.ShowConfirm("Önerilen dağılım",
            $"{dagilim}\n\n{anaAd} saldırını büyütür ve yeni silahları taktırır. Dayanıklılık canını ve defansını artırır.\nSonradan Kâhya'da Gold karşılığı sıfırlayabilirsin.",
            "Dağıt", () =>
            {
                if (a > 0) Client.AddStat(ana, a);
                if (d > 0) Client.AddStat(StatType.StatVit, d);
            });
    }

    static readonly StatType[] Sira = { StatType.StatStr, StatType.StatDex, StatType.StatInt, StatType.StatVit };

    public StatsWindow() : base("Karakter", new Vector2(1880, 880))
    {
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 4);
        var ust0 = new HBoxContainer();
        ust0.AddThemeConstantOverride("separation", 24);
        Body.AddChild(ust0);
        _info.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ust0.AddChild(_info);
        // Seviye ilerlemesi: sayının yanında çubuk (bir bakışta ne kadar kaldığı görünür).
        var xpKutu = new VBoxContainer { CustomMinimumSize = new Vector2(620, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        xpKutu.AddThemeConstantOverride("separation", 6);
        ust0.AddChild(xpKutu);
        _xpYazi = UiKit.Label(xpKutu, "", UiTheme.FontSmall - 2, UiTheme.TextDim, HorizontalAlignment.Right);
        _xpCubuk = QuestLogWindow.Bar(0, UiTheme.Accent);
        xpKutu.AddChild(_xpCubuk);

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 24);
        Body.AddChild(cols);

        // En sol: ekipman (karakter ve takılı eşyalar)
        _doll = new EquipDoll();
        cols.AddChild(_doll);

        // Orta: özellikler
        var left = Column(cols, 0.72f);
        var ust = new HBoxContainer();
        left.AddChild(ust);
        _free = UiKit.Label(ust, "", UiTheme.FontSmall + 2, UiTheme.Accent);
        _free.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        // Çok puan birikince tek tek basılmasın: + bir basışta 1, 10 ya da 50 puan verir.
        _adimBtn = UiKit.Button(ust, "+1", () => { _adim = _adim == 1 ? 10 : _adim == 10 ? 50 : 1; Refresh(); }, null, UiTheme.FontSmall, 66);
        _adimBtn.CustomMinimumSize = new Vector2(100, 66);
        _adimBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddStatRow(left, StatType.StatStr, "Güç", "Savaşçı ve Çevik vuruşu");
        AddStatRow(left, StatType.StatDex, "Çeviklik", "Kritik ve isabet");
        AddStatRow(left, StatType.StatInt, "Zekâ", "Büyü gücü ve MP");
        AddStatRow(left, StatType.StatVit, "Dayanıklılık", "HP ve defans");

        _onerBtn = UiKit.Button(left, "Önerilen dağılım", OnerilenDagit, new Color(0.18f, 0.45f, 0.2f), UiTheme.FontSmall, 70);

        // Sağ: savaş değerleri ve bonuslar
        var right = Column(cols, 1f);
        _side = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _side.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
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
        var b = UiKit.Button(row, "+", () => PuanVer(st), UiTheme.AccentDark, UiTheme.FontLarge, 76);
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
            // Kırık eşyanın saldırısı ve defansı sayılmaz (sunucudaki gibi); birleştirilmiş takının değerleri artısıyla.
            if (GameDB.Repair is not { MaxWear: > 0 } tamir || e.Wear < tamir.MaxWear)
            {
                var (a, d) = GameDB.Power(it, e.Plus);
                g.Atk += a; g.Def += d;
            }
            g.Str += GameDB.AccStat(it, it.Str, e.Plus); g.Dex += GameDB.AccStat(it, it.Dex, e.Plus);
            g.Int += GameDB.AccStat(it, it.Int, e.Plus); g.Vit += GameDB.AccStat(it, it.Vit, e.Plus);
            g.Fire += GameDB.AccElem(it, it.FireResist, e.Plus); g.Ice += GameDB.AccElem(it, it.IceResist, e.Plus);
            g.Lightning += GameDB.AccElem(it, it.LightningResist, e.Plus);
            g.Sword += GameDB.AccDef(it, it.SwordDefense, e.Plus); g.Dagger += GameDB.AccDef(it, it.DaggerDefense, e.Plus);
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

        float oran = me.ExpNext > 0 ? Mathf.Clamp((float)((double)me.Exp / me.ExpNext), 0, 1) : 1;
        _xpYazi.Text = me.ExpNext > 0 ? $"XP {UiKit.Sayi(me.Exp)} / {UiKit.Sayi(me.ExpNext)}  ·  %{(oran * 100).ToString("0.0", UiKit.Tr)}" : "En üst seviye";
        _xpCubuk.Value = oran * _xpCubuk.MaxValue;
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]  ·  {GameTexts.ClassName(c.Class)}  ·  Seviye {me.Level}\n" +
                     $"[color={Head}]{Gold(me.Gold)}[/color]";

        // Stat kuralı (kurgu 2): her stat "taban (+eşya)"; taban = otomatik + serbest (sınıra sayılan), eşya ve buff ayrı.
        // "+" basmadan önce 1 puanın etkisi önizlenir (sunucu hesaplar); stat sınıra gelince "+" kapanır.
        bool duel = Client.InDuel; // maçta sunucu turnuva değerlerini yollar: eşyadan gelen yok sayılır
        int cap = me.StatCap;
        var order = Sira;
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
            _hints[st].Text = preview != "" && me.FreePoints > 0 ? $"+1 puan: {preview}" : _hintText[st];
            _plus[st].Disabled = me.FreePoints <= 0 || atCap;
            _plus[st].Visible = !duel;
        }
        _adimBtn.Visible = !duel && me.FreePoints >= 10;
        if (!_adimBtn.Visible) _adim = 1;
        var (_, onA, onD) = Onerilen(me, c.Class);
        _onerBtn.Visible = !duel && onA + onD > 0;
        _adimBtn.Text = "+" + _adim;
        _free.Text = duel ? "Düello maçı: herkesin puanı eşit dağıtılmış, puan dağıtılmaz"
            : (me.FreePoints > 0 ? $"Puan: {me.FreePoints}" : "Puan yok") + (cap > 0 ? $"  ·  sınır {cap}" : "");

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
        // Takılı silah ya da zırhın stat şartı tutmuyorsa (ör. puan sıfırlandı) değeri sayılmaz: uyar.
        var inv = Client.Inventory;
        if (!duel && inv != null)
            foreach (var e in inv.Equipped)
                if (GameDB.Item(e.ItemId) is ItemDef w && !GameDB.MeetsStatReq(w))
                    sb.Append($"[color=#ff6b6b]⚠ {UiKit.EscapeBb(w.Name)} için {GameDB.StatReqText(w)} gerekli: " +
                              (w.Type == "silah" ? "silahın saldırısı" : "parçanın zırhı") + " sayılmıyor.[/color]\n\n");

        // Yalnız olan bonuslar yazılır; boş satırlar ("—") tabloyu okunmaz yapıyordu.
        sb.Append($"[b][color={Head}]Eşya Bonusları[/color][/b]\n");
        var bonuslar = new List<string>();
        void Ekle(string ad, int v, string on = "+") { if (v != 0) bonuslar.Add(Cell(ad, Bonus(v, on))); }
        Ekle("Saldırı", g.Atk);
        Ekle("Defans", g.Def);
        Ekle("Güç", g.Str);
        Ekle("Çeviklik", g.Dex);
        Ekle("Zekâ", g.Int);
        Ekle("Dayanıklılık", g.Vit);
        Ekle("Alev Direnci", g.Fire);
        Ekle("Buz Direnci", g.Ice);
        Ekle("Yıldırım Direnci", g.Lightning);
        Ekle("Kılıç Savunması", g.Sword, "%");
        Ekle("Hançer Savunması", g.Dagger, "%");
        if (bonuslar.Count == 0) sb.Append($"[color={Dim}]Takılı eşyalarından bonus gelmiyor.[/color]");
        else
        {
            if (bonuslar.Count % 2 == 1) bonuslar.Add(Cell("", ""));
            sb.Append("[table=4]" + string.Concat(bonuslar) + "[/table]");
        }

        if (me.Effects.Count > 0)
        {
            var names = new List<string>();
            foreach (var e in me.Effects) names.Add(GameTexts.EffectName(e));
            sb.Append($"\n\n[b][color={Head}]Etkin Etkiler[/color][/b]\n{string.Join(", ", names)}");
        }
        _side.Text = sb.ToString();
    }
}
