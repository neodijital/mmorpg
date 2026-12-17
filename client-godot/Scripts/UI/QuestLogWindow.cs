// Görevler penceresi (Menü → Görevler): iki sekme.
//   Harita Görevleri: her haritanın tek seferlik görev zinciri (bölüm). Her bölümün sıradaki görevi, ipucu,
//     ilerleme ve ödül; bitince ödül kendiliğinden verilir. Seviye yetmeyen görev kilitli görünür.
//   Günlük Görevler: kaç canavar kesildi, kaç tane kaldı, canavar hangi bölgede, ödül ne; tamamlanan görev Kâhya'ya teslim edilir.
// Veri sunucudaki RewardState'ten gelir (her kesişte güncellenir); burada yalnızca gösterilir.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class QuestLogWindow : GameWindow
{
    Label _summary;
    VBoxContainer _list;
    Label _reset;
    bool _near;
    readonly Button[] _tabs = new Button[2];
    bool _daily; // false: Harita Görevleri, true: Günlük Görevler

    static readonly Color Done = new Color(0.55f, 0.85f, 0.55f);
    static readonly Color Ready = new Color(0.95f, 0.78f, 0.3f);

    public QuestLogWindow() : base("Görevler", new Vector2(1500, 900))
    {
        var tabs = new HBoxContainer();
        Body.AddChild(tabs);
        string[] names = { "Harita Görevleri", "Günlük Görevler" };
        for (int i = 0; i < 2; i++)
        {
            bool daily = i == 1;
            _tabs[i] = UiKit.Button(tabs, names[i], () => { _daily = daily; Refresh(); }, null, UiTheme.FontNormal, 76);
            _tabs[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        _summary = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _list = Scroll(Body, 520);
        _list.AddThemeConstantOverride("separation", 14);
        _reset = UiKit.Label(Body, "", UiTheme.FontSmall - 4, UiTheme.TextDim);
    }

    /// Menü kutucuğunda ve Menü butonunda gösterilecek kısa durum: teslim edilecek görev sayısı.
    public static int ReadyCount(RewardState st)
    {
        int n = 0;
        if (st != null)
            foreach (var q in st.Quests)
                if (!q.Claimed && q.Have >= q.Need) n++;
        return n;
    }

    /// "1/3" gibi: teslim edilen / toplam.
    public static string Summary(RewardState st)
    {
        if (st == null || st.Quests.Count == 0) return "";
        int done = 0;
        foreach (var q in st.Quests) if (q.Claimed) done++;
        return $"{done}/{st.Quests.Count}";
    }

    /// Harita Görevleri sekmesiyle aç.
    public void OpenMap()
    {
        _daily = false;
        Open();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var st = Client.Rewards;
        ClearChildren(_list);
        for (int i = 0; i < 2; i++) UiKit.SetButtonColor(_tabs[i], (i == 1) == _daily ? UiTheme.AccentDark : UiTheme.Button);
        if (st == null)
        {
            _summary.Text = "";
            _reset.Text = "";
            UiKit.Label(_list, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        if (!_daily)
        {
            RefreshMap(st);
            return;
        }

        bool nearKahya = _near = PlayerCombat.Instance?.NearNpc("kahya") ?? false;
        int ready = ReadyCount(st), claimed = 0;
        foreach (var q in st.Quests) if (q.Claimed) claimed++;
        int open = st.Quests.Count - ready - claimed;
        if (st.Quests.Count == 0)
            _summary.Text = "Bugün seviyene uygun günlük görev yok.";
        else
            _summary.Text = $"Günlük görevler · {open} devam ediyor · {ready} teslime hazır · {claimed} teslim edildi"
                + (ready > 0 && !nearKahya ? "\nHazır görevlerin ödülünü şehirdeki Kâhya'dan al." : "");

        foreach (var q in st.Quests) _list.AddChild(QuestCard(q, nearKahya));

        var reset = DateTimeOffset.FromUnixTimeMilliseconds(st.NextResetMs).ToLocalTime();
        _reset.Text = $"Görevler her gün {reset:HH:mm}'de yenilenir. Sayaç, ganimeti alan oyuncu için ilerler.";
    }

    /// Oyuncu Kâhya'ya yaklaşınca/uzaklaşınca "Teslim Et" butonu görünsün diye (HUD her karede çağırır).
    public void CheckNear()
    {
        if (Visible && _daily && (PlayerCombat.Instance?.NearNpc("kahya") ?? false) != _near) Refresh();
    }

    Control QuestCard(QuestInfo q, bool nearKahya)
    {
        bool isReady = !q.Claimed && q.Have >= q.Need;
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(isReady ? new Color(0.24f, 0.19f, 0.07f, 0.97f) : UiTheme.PanelLight, 20);
        sb.BorderColor = q.Claimed ? new Color(Done, 0.6f) : isReady ? UiTheme.Accent : new Color(0.3f, 0.32f, 0.38f);
        sb.SetBorderWidthAll(isReady ? 3 : 2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        card.AddChild(row);

        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 8);
        row.AddChild(v);

        // Başlık ve durum.
        var head = new HBoxContainer();
        v.AddChild(head);
        var name = UiKit.Label(head, q.Name, UiTheme.FontNormal, q.Claimed ? UiTheme.TextDim : UiTheme.Text);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        string state = q.Claimed ? "✓ Teslim edildi" : isReady ? "Tamamlandı · teslime hazır" : "Devam ediyor";
        var stateLabel = UiKit.Label(head, state, UiTheme.FontSmall, q.Claimed ? Done : isReady ? Ready : UiTheme.TextDim);
        stateLabel.AutowrapMode = TextServer.AutowrapMode.Off;

        // Hedef: canavar, bölge, kalan sayı.
        var mon = GameDB.Monster(q.MonsterId);
        string monster = mon?.Name ?? q.MonsterId;
        string where = WhereText(q.MonsterId);
        int left = Math.Max(0, q.Need - q.Have);
        string goal = $"{monster} kes: {q.Have}/{q.Need}";
        if (!q.Claimed && left > 0) goal += $"  ·  {left} tane kaldı";
        UiKit.Label(v, goal, UiTheme.FontSmall + 2, isReady || q.Claimed ? Done : UiTheme.Text);
        if (where != "" && !q.Claimed && left > 0)
            UiKit.Label(v, where, UiTheme.FontSmall - 4, UiTheme.TextDim);

        v.AddChild(Bar(q.Need > 0 ? (float)q.Have / q.Need : 1f, q.Claimed ? Done : isReady ? Ready : UiTheme.Accent));

        // Ödül.
        var txt = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        txt.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        string reward = "";
        if (q.RewardGold > 0) reward += $"[color=#e0a838]{q.RewardGold} Gold[/color]";
        if (q.RewardXp > 0) reward += (reward != "" ? " · " : "") + $"{q.RewardXp} XP";
        foreach (var it in q.RewardItems)
            reward += (reward != "" ? " · " : "") + GameDB.ColoredName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : "");
        txt.Text = $"[color=#a0a4ad]Ödül:[/color] {reward}";
        v.AddChild(txt);

        // Sağda: Kâhya'nın yanındaysan teslim et, değilsen nereye gideceğini söyle.
        if (isReady)
        {
            if (nearKahya)
            {
                string id = q.Id;
                var b = SmallButton(row, "Teslim Et", () => Client.ClaimQuest(id), UiTheme.AccentDark);
                b.CustomMinimumSize = new Vector2(220, 80);
                b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            }
            else
            {
                var hint = UiKit.Label(row, "Kâhya'ya\nteslim et", UiTheme.FontSmall - 2, Ready, HorizontalAlignment.Center);
                hint.AutowrapMode = TextServer.AutowrapMode.Off;
                hint.CustomMinimumSize = new Vector2(220, 0);
                hint.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            }
        }
        return card;
    }

    // ---- Harita görevleri ----

    /// Oyuncunun seviyesinde yapılabilen (kilitli değil, bitmemiş) görev mi.
    public static bool IsOpen(MapQuestInfo q, int level) => !q.Done && level >= q.MinLevel;

    /// Ekrandaki görev takipçisi için: bulunduğun haritadaki açık görev, yoksa seviyene uyan ilk açık görev.
    public static MapQuestInfo Current(RewardState st, int level, MapDef here)
    {
        if (st == null) return null;
        MapQuestInfo first = null;
        foreach (var q in st.MapQuests)
        {
            if (!IsOpen(q, level)) continue;
            if (here != null && q.MapId == here.Id) return q;
            first ??= q;
        }
        return first;
    }

    static string MapName(int id)
    {
        foreach (var m in GameDB.Maps) if (m.Id == id) return m.Name;
        return "";
    }

    /// Görevin hedefi tek satırda: "Orman Goblini kes: 7/20", "Hedefe git", "Fısıldayan Orman'a geç".
    public static string GoalText(MapQuestInfo q)
    {
        if (q.MonsterId != "") return $"{GameDB.Monster(q.MonsterId)?.Name ?? q.MonsterId} kes: {q.Have}/{q.Need}";
        if (q.HasTarget) return "Hedefe git (haritada altın ! ile işaretli)";
        return $"Geçit taşından {MapName(q.MapId)} haritasına geç";
    }

    void RefreshMap(RewardState st)
    {
        int level = Client.Me?.Level ?? 1;
        int open = 0, locked = 0, done = 0;
        foreach (var q in st.MapQuests)
        {
            if (q.Done) done++;
            else if (level < q.MinLevel) locked++;
            else open++;
        }
        if (st.MapQuests.Count == 0)
        {
            _summary.Text = "Harita görevi yok (sunucu eski olabilir).";
            _reset.Text = "";
            return;
        }
        _summary.Text = $"Her haritanın tek seferlik görevleri · {open} sürüyor · {locked} kilitli · {done} bölüm bitti\n" +
                        "Görev bitince ödülü hemen verilir, Kâhya'ya gitmen gerekmez.";
        // Önce açık görevler, sonra kilitliler (seviyeye göre), en sonda biten bölümler.
        foreach (var q in st.MapQuests) if (IsOpen(q, level)) _list.AddChild(MapQuestCard(q, level));
        var lockedList = new List<MapQuestInfo>();
        foreach (var q in st.MapQuests) if (!q.Done && level < q.MinLevel) lockedList.Add(q);
        lockedList.Sort((a, b) => a.MinLevel.CompareTo(b.MinLevel));
        foreach (var q in lockedList) _list.AddChild(MapQuestCard(q, level));
        foreach (var q in st.MapQuests)
            if (q.Done) UiKit.Label(_list, $"✓ {q.ChainName}: {q.Steps} görevin hepsi bitti", UiTheme.FontSmall - 2, Done);
        _reset.Text = "Kesme görevlerinde ganimeti alan oyuncu (partide payı olan herkes) sayılır.";
    }

    Control MapQuestCard(MapQuestInfo q, int level)
    {
        bool isLocked = level < q.MinLevel;
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(UiTheme.PanelLight, 20);
        sb.BorderColor = isLocked ? new Color(0.3f, 0.32f, 0.38f) : UiTheme.Accent;
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);
        if (isLocked) card.Modulate = new Color(1, 1, 1, 0.6f);

        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 6);
        card.AddChild(v);

        var head = new HBoxContainer();
        v.AddChild(head);
        var chain = UiKit.Label(head, q.ChainName, UiTheme.FontSmall - 2, UiTheme.Accent);
        chain.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var step = UiKit.Label(head, isLocked ? $"{q.MinLevel}. seviyede açılır" : $"Görev {q.Step}/{q.Steps}",
            UiTheme.FontSmall - 2, isLocked ? new Color(0.95f, 0.5f, 0.4f) : UiTheme.TextDim);
        step.AutowrapMode = TextServer.AutowrapMode.Off;

        UiKit.Label(v, q.Name, UiTheme.FontNormal, UiTheme.Text);
        if (isLocked) return card; // kilitli görev kısa: bölüm, ad ve açılacağı seviye
        if (q.Description != "") UiKit.Label(v, q.Description, UiTheme.FontSmall - 4, UiTheme.TextDim);

        UiKit.Label(v, GoalText(q), UiTheme.FontSmall + 2, UiTheme.Text);
        if (q.MonsterId != "")
        {
            string where = WhereText(q.MonsterId);
            if (where != "") UiKit.Label(v, where, UiTheme.FontSmall - 4, UiTheme.TextDim);
            v.AddChild(Bar(q.Need > 0 ? (float)q.Have / q.Need : 0f, UiTheme.Accent));
        }

        var txt = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        txt.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        var tr = new System.Globalization.CultureInfo("tr-TR");
        string reward = q.RewardXp > 0 ? q.RewardXp.ToString("N0", tr) + " XP" : "";
        if (q.RewardGold > 0) reward += (reward != "" ? " · " : "") + $"[color=#e0a838]{Gold(q.RewardGold)}[/color]";
        txt.Text = $"[color=#a0a4ad]Ödül:[/color] {reward}";
        v.AddChild(txt);
        return card;
    }

    static Control Bar(float frac, Color fill)
    {
        frac = Mathf.Clamp(frac, 0, 1);
        var bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 1, Step = 0, Value = frac, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 22), MouseFilter = MouseFilterEnum.Ignore,
        };
        var bg = new StyleBoxFlat { BgColor = new Color(0.05f, 0.06f, 0.08f, 0.9f) };
        bg.SetCornerRadiusAll(11);
        var fg = new StyleBoxFlat { BgColor = fill };
        fg.SetCornerRadiusAll(11);
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        return bar;
    }

    /// Canavarın sürekli doğduğu bölgeler: "Nerede: Orman (Sv 8-12), Kanyon".
    static string WhereText(string monsterId)
    {
        var names = new List<string>();
        foreach (var m in GameDB.Maps)
            foreach (var s in m.Spawns)
                if (s.MonsterId == monsterId)
                {
                    string lv = s.MinLevel > 0 ? (s.MaxLevel > s.MinLevel ? $" (Sv {s.MinLevel}-{s.MaxLevel})" : $" (Sv {s.MinLevel})") : "";
                    string n = m.Name + lv;
                    if (!names.Contains(n)) names.Add(n);
                    break;
                }
        return names.Count == 0 ? "" : "Nerede: " + string.Join(", ", names);
    }
}

/// Ekranda, küçük haritanın solunda: sıradaki harita görevi ("Fısıldayan Orman 3/12 · Orman Goblini kes: 7/20").
/// Bulunduğun haritanın görevi önce gelir. Dokununca Görevler penceresi Harita Görevleri sekmesiyle açılır.
public partial class QuestTracker : PanelContainer
{
    public Action OnOpen;
    Label _head, _goal;
    double _since = 1;
    string _shown = "";

    public QuestTracker()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var sb = UiTheme.Box(new Color(0.03f, 0.04f, 0.06f, 0.62f), 12);
        sb.BorderColor = new Color(HudArt.Gold, 0.55f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 2);
        AddChild(v);
        _head = UiKit.Label(v, "", UiTheme.FontSmall - 6, HudArt.Gold);
        _goal = UiKit.Label(v, "", UiTheme.FontSmall - 4, UiTheme.Text);
        _head.AutowrapMode = _goal.AutowrapMode = TextServer.AutowrapMode.Off;
        _head.ClipText = _goal.ClipText = true;
        Visible = false;
    }

    public override void _GuiInput(InputEvent e)
    {
        if ((e is InputEventScreenTouch t && !t.Pressed) || (e is InputEventMouseButton m && !m.Pressed && m.ButtonIndex == MouseButton.Left))
        {
            OnOpen?.Invoke();
            AcceptEvent();
        }
    }

    public override void _Process(double delta)
    {
        _since += delta;
        if (_since < 0.5) return;
        _since = 0;
        var client = NetworkManager.Instance?.Client;
        var lp = LocalPlayer.Instance;
        var here = lp != null ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z) : null;
        var q = QuestLogWindow.Current(client?.Rewards, client?.Me?.Level ?? 1, here);
        string text = q == null ? "" : $"{q.ChainName}  {q.Step}/{q.Steps}\n{q.Name}: {QuestLogWindow.GoalText(q)}";
        if (text == _shown) return;
        _shown = text;
        Visible = q != null;
        if (q == null) return;
        _head.Text = $"Görev · {q.ChainName}  {q.Step}/{q.Steps}";
        _goal.Text = q.MonsterId != "" ? QuestLogWindow.GoalText(q) : q.Name;
    }
}
