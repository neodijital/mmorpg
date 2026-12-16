// Görevler penceresi (Menü → Görevler): günlük görevlerin durumu her yerden görülür.
// Kaç canavar kesildi, kaç tane kaldı, canavar hangi bölgede, ödül ne; tamamlanan görev Kâhya'ya teslim edilir.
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

    static readonly Color Done = new Color(0.55f, 0.85f, 0.55f);
    static readonly Color Ready = new Color(0.95f, 0.78f, 0.3f);

    public QuestLogWindow() : base("Görevler", new Vector2(1500, 900))
    {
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

    public override void Refresh()
    {
        if (!Visible) return;
        var st = Client.Rewards;
        ClearChildren(_list);
        if (st == null)
        {
            _summary.Text = "";
            _reset.Text = "";
            UiKit.Label(_list, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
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
        if (Visible && (PlayerCombat.Instance?.NearNpc("kahya") ?? false) != _near) Refresh();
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
