// Hikâyenin istemci tarafı: yazılar sunucudan gelir (server/data/hikaye.yaml → GameData.story), ne zaman söyleneceğine
// görev ilerlemesine bakılarak burada karar verilir.
//   - Açılış: yeni karakterin ilk girişinde bir kez, resimli (UI/HikayeAnlatim.cs).
//   - Bölüm girişi: bölümün ilk görevi önüne gelince; görev bitince o görevin sözü (UI/HikayeKutusu.cs).
//   - Son: sekiz Mühür parçası tamamlanınca bir kez.
//   - Selam: yanından geçerken NPC'nin başının üstünde kısa bir söz.
// Görülenler sunucuda, karakterle saklanır (RewardState.story_seen).

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class Hikaye : Node
{
    public const string Acilis = "acilis", Son = "son";
    /// Selam bu uzaklıkta verilir (m); aynı NPC bu kadar saniye sonra yeniden selam verir.
    const float SelamMenzil = 13f;
    const double SelamAra = 90;

    public static Hikaye Instance { get; private set; }

    /// Otomatik denemeler yeni karakterle başlar: açılış yalnız istenirse (--hikaye) oynar, yoksa her denemeyi bekletirdi.
    static readonly bool AcilisKapali = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--oto-test") >= 0 &&
                                        System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--hikaye") < 0;

    readonly HudScreen _hud;
    readonly HashSet<string> _gorulen = new();   // sunucunun yanıtını beklemeden ikinci kez oynamasın
    readonly Dictionary<uint, double> _selam = new();
    double _bak;

    static GameClient Client => NetworkManager.Instance.Client;
    static HikayeAnlatim Anlatim => GameUI.Instance?.Anlatim;

    /// Şu an konuşan ya da konuşmayı bekleyen biri var mı.
    public bool Mesgul => _hud.Konusma.Dolu || (Anlatim?.Visible ?? false);
    /// Son selamı veren NPC ve sözünün biteceği an (NpcPrompt düğmesini balonun üstüne kaldırır).
    public uint SelamVeren { get; private set; }
    double _selamBiter;

    public Hikaye(HudScreen hud) => _hud = hud;
    public Hikaye() { }

    static double Simdi => Time.GetTicksMsec() / 1000.0;

    public override void _Ready()
    {
        Instance = this;
        Client.OnGameData += Sifirla;
        if (Olaylar.Instance is { } o) o.GorevBitti += GorevBitti;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (Olaylar.Instance is { } o) o.GorevBitti -= GorevBitti;
        if (NetworkManager.Instance != null) Client.OnGameData -= Sifirla;
    }

    void Sifirla(GameData _)
    {
        _gorulen.Clear();
        _selam.Clear();
        _hud.Konusma.Temizle();
        Anlatim?.Kapat();
    }

    // ---------------- Bilgi ----------------

    /// Yazıdaki {ad} ve {irk} yerine oyuncunun adı ve ırkı.
    public static string Yaz(string s)
    {
        var c = Client.World?.Character;
        return s.Replace("{ad}", c?.Name ?? "").Replace("{irk}", c?.Faction == Faction.Second ? "elf" : "insan");
    }

    static MapQuestInfo Durum(string bolum)
    {
        if (Client.Rewards != null)
            foreach (var q in Client.Rewards.MapQuests) if (q.ChainId == bolum) return q;
        return null;
    }

    /// Bölümün bitirilen görev sayısı.
    public static int Biten(StoryChapter b) => Durum(b.ChainId) is { } q ? (q.Done ? b.Quests.Count : q.Step - 1) : 0;

    /// Güneş Mührü'nün parçaları, sırasıyla: alındı mı.
    public static List<bool> Parcalar()
    {
        var l = new List<bool>();
        if (GameDB.Hikaye is not { } h) return l;
        var biten = new HashSet<string>();
        foreach (var b in h.Chapters)
            for (int i = 0; i < Biten(b); i++) biten.Add(b.Quests[i].Id);
        foreach (var p in h.ShardQuests) l.Add(biten.Contains(p));
        return l;
    }

    public static int ParcaSayisi() => Parcalar().FindAll(p => p).Count;

    bool Goruldu(string id) => _gorulen.Contains(id) || (Client.Rewards?.StorySeen.Contains(id) ?? true);

    void Gor(string id)
    {
        _gorulen.Add(id);
        Client.StorySeen(id);
    }

    // ---------------- Olaylar ----------------

    void GorevBitti(MapQuestInfo q)
    {
        if (GameDB.Hikaye is not { } h) return;
        foreach (var b in h.Chapters)
            foreach (var g in b.Quests)
                if (g.Id == q.Id) { _hud.Konusma.Ekle(g.Lines, g.Scene); return; }
    }

    public override void _Process(double delta)
    {
        _bak -= delta;
        if (_bak > 0) return;
        _bak = 0.3;
        var h = GameDB.Hikaye;
        var lp = LocalPlayer.Instance;
        if (h == null || Client.Me is not { Dead: false } me || Client.Rewards is not { } st || lp is not { Active: true } ||
            WorldBuilder.YuklemeEkraniAcik || Client.InDuel || Client.InCastle) return;
        Selam(h, lp);
        if (Mesgul || _hud.PencereAcik || (GameUI.Instance?.ModalOpen ?? true)) return;

        if (me.Level == 1 && !AcilisKapali && !Goruldu(Acilis) && YeniKarakter(st))
        {
            Gor(Acilis);
            Anlatim.Ac(h.Opening);
            return;
        }
        if (!Goruldu(Son) && Parcalar() is { Count: > 0 } p && !p.Contains(false))
        {
            Gor(Son);
            Anlatim.Ac(h.Ending);
            return;
        }
        BolumGirisi(h, st, me.Level, GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z));
    }

    static bool YeniKarakter(RewardState st)
    {
        foreach (var q in st.MapQuests) if (q.Done || q.Step > 1 || q.Have > 0) return false;
        return true;
    }

    /// Takipçinin gösterdiği görev bir bölümün ilk göreviyse bölüm açılır. Başlamış bölümün girişi söylenmez: hikâyeden
    /// önce oynanmış karakterlere geçmiş bölümler art arda anlatılmasın (Görevler → Hikâye'de okunabilir).
    void BolumGirisi(Story h, RewardState st, int seviye, MapDef burasi)
    {
        var q = QuestLogWindow.Current(st, seviye, burasi);
        if (q == null)   // yalnız boss bölümü kaldı (Eski Devler)
            foreach (var m in st.MapQuests) if (m.Guardian && m.Step == 1 && QuestLogWindow.IsOpen(m, seviye)) { q = m; break; }
        if (q == null || q.Step != 1 || Goruldu(q.ChainId)) return;
        foreach (var b in h.Chapters)
        {
            if (b.ChainId != q.ChainId) continue;
            Gor(b.ChainId);
            // "3. Bölüm · Sisin İçindeki Ses": numarası altta küçük yazılır.
            int ayrac = b.Title.IndexOf(" · ", System.StringComparison.Ordinal);
            if (ayrac < 0) _hud.Kutlama.Duyur(b.Title, "", HudArt.Gold);
            else _hud.Kutlama.Duyur(b.Title[(ayrac + 3)..], b.Title[..ayrac], HudArt.Gold);
            _hud.Konusma.Ekle(b.Intro, true);
            return;
        }
    }

    // ---------------- Selam ----------------

    /// Oyuncu yanından geçerken şehir NPC'sinin kısa sözü. Sözler toplanan parça sayısıyla değişir.
    void Selam(Story h, LocalPlayer lp)
    {
        if (Simdi > _selamBiter) SelamVeren = 0;
        if (SelamVeren != 0 || Mesgul || WorldView.Instance == null) return;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (!IsInstanceValid(e) || e.Kind != EntityKind.Npc || e.Tag == null) continue;
            if (lp.GlobalPosition.DistanceTo(e.GlobalPosition) > SelamMenzil) continue;
            if (_selam.TryGetValue(e.EntityId, out var son) && Simdi - son < SelamAra) continue;
            _selam[e.EntityId] = Simdi;
            if (SelamSozu(h, e.DisplayName) is not { } soz) continue;
            e.Tag.ShowChat(soz, 4.5);
            SelamVeren = e.EntityId;
            _selamBiter = Simdi + 4.5;
            return;
        }
    }

    /// Bölge tüccarları şehirdekiyle aynı türdendir (tuccar): kimin konuştuğu adından bulunur.
    static string SelamSozu(Story h, string ad)
    {
        string kod = null;
        foreach (var k in h.People) if (k.Name == ad) { kod = k.Id; break; }
        if (kod == null) return null;
        int parca = ParcaSayisi(), en = -1;
        var uygun = new List<string>();
        foreach (var s in h.Greetings)
        {
            if (s.Npc != kod || s.Shards > parca || s.Shards < en) continue;
            if (s.Shards > en) { en = s.Shards; uygun.Clear(); }
            uygun.Add(s.Text);
        }
        return uygun.Count == 0 ? null : Yaz(uygun[(int)(GD.Randi() % (uint)uygun.Count)]);
    }
}
