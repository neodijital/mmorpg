// Görevler penceresi (Menü → Görevler): altı sekme. Haftalık (QuestLogWindow.Haftalik.cs): haftanın hedefleri. Hikâye (QuestLogWindow.Hikaye.cs): Güneş Mührü ve bölümler;
//   Yaratıklar (QuestLogWindow.Yaratiklar.cs): defter; Başarımlar (QuestLogWindow.Basarimlar.cs): puan ve unvanlar.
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
    enum Sekme { Harita, Gunluk, Haftalik, Hikaye, Yaratiklar, Basarimlar }
    readonly Button[] _tabs = new Button[6];
    Sekme _sekme;
    bool _daily => _sekme == Sekme.Gunluk;

    static readonly Color Done = new Color(0.55f, 0.85f, 0.55f);
    static readonly Color Ready = new Color(0.95f, 0.78f, 0.3f);

    public QuestLogWindow() : base("Görevler", new Vector2(1500, 900))
    {
        var tabs = new HBoxContainer();
        Body.AddChild(tabs);
        string[] names = { "Harita", "Günlük", "Haftalık", "Hikâye", "Yaratıklar", "Başarımlar" };
        for (int i = 0; i < _tabs.Length; i++)
        {
            var s = (Sekme)i;
            _tabs[i] = UiKit.Button(tabs, names[i], () => { if (s == Sekme.Yaratiklar) OpenBeasts(); else if (s == Sekme.Basarimlar) OpenAchievements(); else if (s == Sekme.Haftalik) OpenWeekly(); else { _sekme = s; Refresh(); } }, null, UiTheme.FontNormal, 76);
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
        _sekme = Sekme.Harita;
        Open();
    }

    /// Günlük Görevler sekmesiyle aç.
    public void OpenDaily()
    {
        _sekme = Sekme.Gunluk;
        Open();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var st = Client.Rewards;
        bool defter = GameDB.Hikaye?.Beasts.Count > 0;   // eski sunucuda yok
        if ((_sekme == Sekme.Hikaye && GameDB.Hikaye == null) || (_sekme == Sekme.Yaratiklar && !defter) || (_sekme == Sekme.Basarimlar && GameDB.Basarimlar.Count == 0)) _sekme = Sekme.Harita;
        _summary.Visible = _reset.Visible = true;
        ClearChildren(_list);
        for (int i = 0; i < _tabs.Length; i++) UiKit.SetButtonColor(_tabs[i], i == (int)_sekme ? UiTheme.AccentDark : UiTheme.Button);
        _tabs[3].Visible = GameDB.Hikaye != null;   // eski sunucu
        _tabs[4].Visible = defter;
        _tabs[5].Visible = GameDB.Basarimlar.Count > 0;
        if (st == null)
        {
            _summary.Text = "";
            _reset.Text = "";
            UiKit.Label(_list, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        if (_sekme == Sekme.Hikaye)
        {
            RefreshStory(st);
            return;
        }
        if (_sekme == Sekme.Yaratiklar)
        {
            RefreshBeasts();
            return;
        }
        if (_sekme == Sekme.Basarimlar)
        {
            RefreshAchievements();
            return;
        }
        if (_sekme == Sekme.Haftalik)
        {
            RefreshWeekly();
            return;
        }
        if (_sekme == Sekme.Harita)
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
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(isReady ? new Color(0.24f, 0.19f, 0.07f, 0.97f) : UiTheme.PanelLight, 20);
        sb.BorderColor = q.Claimed ? new Color(Done, 0.6f) : isReady ? UiTheme.Accent : new Color(0.3f, 0.32f, 0.38f);
        sb.SetBorderWidthAll(isReady ? 3 : 2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        card.AddChild(row);

        if (YuvarlakResim.Gorev(q.MonsterId, 0) is { } resim) row.AddChild(resim);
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
        HedefSatiri(v, $"{monster} kes: {q.Have}/{q.Need}", isReady || q.Claimed ? "" : where, isReady || q.Claimed ? Done : UiTheme.Text);

        v.AddChild(Bar(q.Need > 0 ? (float)q.Have / q.Need : 1f, q.Claimed ? Done : isReady ? Ready : UiTheme.Accent));

        OdulSeridi.Yap(v, q.RewardGold, q.RewardXp, OdulSeridi.Esyalar(q));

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
            else GitButonu(row, "Kâhya'ya Git", () => OtoYuruyus.Instance?.KahyayaGit());
        }
        else if (!q.Claimed)
        {
            string canavar = q.MonsterId, id = q.Id;
            GitButonu(row, "Git", () => OtoYuruyus.Instance?.CanavaraGit(canavar, 0, id));
        }
        return card;
    }

    /// Solda hedef, sağda nerede olduğu (tek satır; sığmayan yer adı "…" ile kısalır).
    static void HedefSatiri(Node v, string hedef, string nerede, Color renk)
    {
        var h = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        h.AddThemeConstantOverride("separation", 20);
        UiKit.Label(h, hedef, UiTheme.FontSmall + 2, renk).AutowrapMode = TextServer.AutowrapMode.Off;
        if (nerede == "") return;
        var y = UiKit.Label(h, nerede, UiTheme.FontSmall - 2, UiTheme.TextDim, HorizontalAlignment.Right);
        y.AutowrapMode = TextServer.AutowrapMode.Off;
        y.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        y.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        y.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    /// Kartın sağındaki "Git": pencereyi kapatıp karakteri hedefe yürütür.
    void GitButonu(Control row, string yazi, Action git)
    {
        var b = SmallButton(row, yazi, () => { Close(); OtoYuruyus.Instance?.Birak(); git(); }, UiTheme.AccentDark);
        b.CustomMinimumSize = new Vector2(220, 80);
        b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        b.MouseFilter = MouseFilterEnum.Pass;   // parmakla kaydırınca liste kaysın
    }

    // ---- Harita görevleri ----

    /// Oyuncunun seviyesinde yapılabilen (kilitli değil, bitmemiş) görev mi.
    public static bool IsOpen(MapQuestInfo q, int level) => !q.Done && level >= q.MinLevel;

    /// Ekrandaki görev takipçisi için: bulunduğun haritadaki açık görev, yoksa seviyene uyan ilk açık görev. Bölge bekçisi
    /// görevi sayılmaz (bekçi günde en çok 3 kez, belirsiz saatte çıkar; oyuncuyu bekletmesin), yalnız bekçi görünürse sayılır.
    public static MapQuestInfo Current(RewardState st, int level, MapDef here)
    {
        if (st == null) return null;
        MapQuestInfo first = null;
        foreach (var q in st.MapQuests)
        {
            if (!IsOpen(q, level)) continue;
            if (q.Guardian)
            {
                if (PlayerCombat.Instance?.EnYakinTur(q.MonsterId, 60f) != null) return q;
                continue;
            }
            if (first != null && (here == null || first.MapId == here.Id)) continue;
            if (here != null && q.MapId == here.Id) { first = q; continue; }
            first ??= q;
        }
        return first;
    }

    /// Hedefi haftalık programla çıkan dünya bossu mu (bölge bekçisinden farkı: hiçbir bölgede kendiliğinden doğmaz).
    public static bool BossGorevi(MapQuestInfo q)
    {
        if (!q.Guardian) return false;
        foreach (var m in GameDB.Maps)
            foreach (var s in m.Spawns) if (s.MonsterId == q.MonsterId) return false;
        return true;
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
        _summary.Text = $"{open} görev sürüyor · {locked} kilitli · {done} bölüm bitti. Ödül görev bitince hemen verilir.";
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
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(UiTheme.PanelLight, 20);
        sb.BorderColor = isLocked ? new Color(0.3f, 0.32f, 0.38f) : UiTheme.Accent;
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);
        if (isLocked) card.Modulate = new Color(1, 1, 1, 0.6f);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 20);
        card.AddChild(row);
        if (YuvarlakResim.Gorev(q.MonsterId, q.MapId, isLocked ? 84 : 140) is { } resim) row.AddChild(resim);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 6);
        row.AddChild(v);
        if (!isLocked) GitButonu(row, "Git", () => OtoYuruyus.Instance?.GoreveGit(q));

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

        HedefSatiri(v, GoalText(q), q.MonsterId != "" ? WhereText(q.MonsterId) : "", UiTheme.Text);
        if (q.MonsterId != "")
            v.AddChild(Bar(q.Need > 0 ? (float)q.Have / q.Need : 0f, UiTheme.Accent));

        OdulSeridi.Yap(v, q.RewardGold, q.RewardXp);
        return card;
    }

    public static ProgressBar Bar(float frac, Color fill)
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

/// Sol üstte, oyuncu kutusunun altında: sıradaki görev ve "Git" düğmesi. Sıra: bulunduğun haritanın görevi, seviyene
/// uyan başka harita görevi, teslime hazır günlük görev, süren günlük görev; hiçbiri yoksa sıradaki görevin açılacağı
/// seviyeye kadar seviyene uygun canavar, o da yoksa kalan bölge bekçisi.
/// Yazıya dokununca Görevler penceresi açılır; "Git" karakteri hedefe yürütür (OtoYuruyus.cs), yürürken "Dur" olur.
public partial class QuestTracker : PanelContainer
{
    public Action OnOpen;
    /// Yerinde hazine göstergesi var (HazineGostergesi.cs).
    public bool Kapali;
    Label _head, _goal;
    Button _git;
    ProgressBar _bar;
    double _since = 1;
    string _shown = "";
    Action _yuru;
    string _yuruId = "";
    bool _dur;

    /// Denemeler için: "Git" düğmesi (gizliyse null).
    public Button GitDugmesi => _git.Visible ? _git : null;

    public QuestTracker()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var sb = UiTheme.Box(new Color(0.03f, 0.04f, 0.06f, 0.62f), 10);
        sb.BorderColor = new Color(HudArt.Gold, 0.55f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        AddThemeStyleboxOverride("panel", sb);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 10);
        AddChild(h);
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", 2);
        h.AddChild(v);
        _head = UiKit.Label(v, "", UiTheme.FontSmall - 6, HudArt.Gold);
        _goal = UiKit.Label(v, "", UiTheme.FontSmall - 2, UiTheme.Text);
        _head.AutowrapMode = _goal.AutowrapMode = TextServer.AutowrapMode.Off;
        _head.ClipText = _goal.ClipText = true;
        _head.TextOverrunBehavior = _goal.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _bar = QuestLogWindow.Bar(0, HudArt.Gold);
        _bar.CustomMinimumSize = new Vector2(0, 8);
        v.AddChild(_bar);
        _git = UiKit.Button(h, "Git", () => { _yuru?.Invoke(); _since = 1; }, UiTheme.AccentDark, UiTheme.FontNormal, 80);
        _git.CustomMinimumSize = new Vector2(116, 80);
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
        if (Kapali) { Visible = false; _shown = ""; _since = 1; return; }
        _since += delta;
        if (_since < 0.5) return;
        _since = 0;
        var client = NetworkManager.Instance?.Client;
        if (client?.InCastle ?? false) { Visible = false; _shown = ""; return; }   // savaşta yol gösterilmez
        var lp = LocalPlayer.Instance;
        var here = lp != null ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z) : null;
        var st = client?.Rewards;
        int level = client?.Me?.Level ?? 1;
        var (bas, hedef, oran) = Sec(st, level, here);
        var y = OtoYuruyus.Instance;
        bool dur = _yuru != null && y != null && y.Aktif && y.GorevId == _yuruId;
        if (dur != _dur)
        {
            _dur = dur;
            _git.Text = dur ? "Dur" : "Git";
            UiKit.SetButtonColor(_git, dur ? UiTheme.Danger : UiTheme.AccentDark);
        }
        if (dur && y.Kalan > 0) bas = $"{y.Kalan:0} m · {bas}";   // nereye yürüdüğü altta yazmaya devam eder
        bool mac = client?.InDuel ?? false;
        string text = $"{bas}|{hedef}|{oran}|{_yuru != null}|{mac}";
        if (text == _shown) return;
        _shown = text;
        Visible = bas != "" && !mac;
        _head.Text = bas;
        _goal.Text = hedef;
        _bar.Visible = oran >= 0;
        _bar.Value = Mathf.Max(0, oran);
        _git.Visible = _yuru != null;
    }

    /// Gösterilecek görev: başlık, hedef satırı, ilerleme (0..1; -1 çubuk yok). _yuru / _yuruId'yi de ayarlar.
    (string, string, float) Sec(RewardState st, int level, MapDef here)
    {
        _yuru = null;
        _yuruId = "";
        if (st == null) return ("", "", -1);
        static OtoYuruyus Y() => OtoYuruyus.Instance;
        var q = QuestLogWindow.Current(st, level, here);
        if (q != null)
        {
            _yuru = () => Y()?.GoreveGit(q);
            _yuruId = q.Id;
            bool kes = q.MonsterId != "";
            return ($"{q.ChainName}  {q.Step}/{q.Steps}", kes ? QuestLogWindow.GoalText(q) : q.Name, kes && q.Need > 0 ? (float)q.Have / q.Need : -1);
        }
        foreach (var d in st.Quests)
            if (!d.Claimed && d.Have >= d.Need)
            {
                _yuru = () => Y()?.KahyayaGit();
                _yuruId = "kahya";
                return ("Günlük görev hazır!", $"{d.Name}: ödülü Kâhya'dan al", 1);
            }
        foreach (var d in st.Quests)
            if (!d.Claimed)
            {
                _yuru = () => Y()?.CanavaraGit(d.MonsterId, 0, d.Id);
                _yuruId = d.Id;
                return ("Günlük görev", $"{GameDB.Monster(d.MonsterId)?.Name ?? d.Name} kes: {d.Have}/{d.Need}", d.Need > 0 ? (float)d.Have / d.Need : -1);
            }
        MapQuestInfo sonra = null, bekci = null;
        foreach (var m in st.MapQuests)
            if (m.Done) continue;
            else if (m.Guardian && level >= m.MinLevel) bekci ??= m;
            else if (sonra == null || m.MinLevel < sonra.MinLevel) sonra = m;
        var me = NetworkManager.Instance.Client.Me;
        if ((sonra != null || (me?.ExpNext ?? 0) > 0) && OtoYuruyus.UygunCanavar(level) is var (harita, canavar))
        {
            _yuru = () => Y()?.CanavaraGit(canavar, harita, KasId);
            _yuruId = KasId;
            string ad = GameDB.Monster(canavar)?.Name ?? canavar;
            float oran = me != null && me.ExpNext > 0 ? (float)me.Exp / me.ExpNext : -1;
            return (sonra != null ? $"{sonra.MinLevel}. seviyede yeni görev" : "Seviye atla", $"Sana uygun: {ad}", oran);
        }
        if (bekci != null)
        {
            _yuru = () => Y()?.GoreveGit(bekci);
            _yuruId = bekci.Id;
            return QuestLogWindow.BossGorevi(bekci)
                ? ("Dünya bossu", $"{GameDB.Monster(bekci.MonsterId)?.Name}: çıkınca duyurulur", -1)
                : ("Bölge bekçisi", $"{bekci.Name}: belirsiz saatte çıkar", -1);
        }
        return sonra == null ? ("", "", -1) : ("Sıradaki görev", $"{sonra.Name}: {sonra.MinLevel}. seviyede açılır", -1);
    }

    const string KasId = "kas";
}
