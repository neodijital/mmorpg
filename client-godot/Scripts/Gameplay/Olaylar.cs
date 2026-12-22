// Oyuncunun başına gelen iyi (ve kötü) şeyler: seviye atlama, görev bitmesi, yeni skill, çantaya giren eşya, Gold,
// can azalması, ölüm. Sunucu bunları ayrı ayrı bildirmez, yalnız son durumu yollar; burada eski durumla karşılaştırılıp
// tek yerden duyurulur. Dinleyenler: Ses.cs (ses), UI/Kutlama.cs (duyuru), UI/OneriKarti.cs (eşya ve puan önerisi).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class Olaylar : Node
{
    public static Olaylar Instance { get; private set; }

    /// Yeni seviye ve o seviyede açılan skill'ler.
    public event Action<int, List<SkillDef>> SeviyeAtladi;
    /// Bir harita görevi bitti (ödülü verildi).
    public event Action<MapQuestInfo> GorevBitti;
    /// Günlük görev tamam, Kâhya'dan ödülü alınabilir.
    public event Action<QuestInfo> GunlukHazir;
    /// Bu eşyadan yenisi geldi (çanta + takılı toplamı arttı): kod, adet.
    public event Action<string, int> EsyaGeldi;
    public event Action<long> GoldGeldi;
    /// true: can tehlikeli azaldı; false: düzeldi (ya da öldü).
    public event Action<bool> CanAzaldi;
    public event Action Oldu;

    /// Can bu oranın altına inince tehlike; üstüne çıkınca (biraz payla) biter.
    public const float TehlikeOrani = 0.3f;
    public bool Tehlikede { get; private set; }

    PlayerState _son;
    Dictionary<string, int> _esya;
    List<MapQuestInfo> _gorev;
    readonly HashSet<string> _hazir = new();
    bool _gorevVar;

    static GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree()
    {
        Instance = this;
        Client.OnGameData += Sifirla;
        Client.OnPlayerState += Durum;
        Client.OnInventory += Canta;
        Client.OnRewardState += Gorevler;
        Client.OnStateChanged += Baglanti;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (NetworkManager.Instance == null) return;
        Client.OnGameData -= Sifirla;
        Client.OnPlayerState -= Durum;
        Client.OnInventory -= Canta;
        Client.OnRewardState -= Gorevler;
        Client.OnStateChanged -= Baglanti;
    }

    // Oyuna (yeniden) girince ilk gelen durum başlangıçtır, olay sayılmaz.
    void Sifirla(GameData _)
    {
        _son = null;
        _esya = null;
        _gorev = null;
        _gorevVar = false;
        _hazir.Clear();
        TehlikeYaz(false);
    }

    void Baglanti(ClientState s)
    {
        if (s != ClientState.InWorld) TehlikeYaz(false);
    }

    void Durum(PlayerState ps)
    {
        var eski = _son;
        _son = ps.Clone();
        // Düello maçında sunucu turnuva değerlerini yollar: seviye ve Gold farkı gerçek kazanç değildir.
        if (eski != null && !Client.InDuel)
        {
            if (ps.Level > eski.Level && eski.Level > 0)
            {
                var acilan = new List<SkillDef>();
                var sinif = Client.World?.Character?.Class ?? CharacterClass.ClassNone;
                foreach (var sk in GameDB.SkillsOf(sinif))
                    if (sk.Level > eski.Level && sk.Level <= ps.Level) acilan.Add(sk);
                SeviyeAtladi?.Invoke(ps.Level, acilan);
            }
            if (ps.Gold > eski.Gold) GoldGeldi?.Invoke(ps.Gold - eski.Gold);
        }
        if (eski != null && ps.Dead && !eski.Dead) Oldu?.Invoke();
        float oran = ps.MaxHp > 0 ? (float)ps.Hp / ps.MaxHp : 1f;
        TehlikeYaz(!ps.Dead && oran < (Tehlikede ? TehlikeOrani + 0.08f : TehlikeOrani));
    }

    void TehlikeYaz(bool t)
    {
        if (t == Tehlikede) return;
        Tehlikede = t;
        CanAzaldi?.Invoke(t);
    }

    void Canta(InventoryState inv)
    {
        // Takılılar da sayılır: eşya takmak, çıkarmak ve yer değiştirmek "yeni eşya" değildir.
        var yeni = new Dictionary<string, int>();
        foreach (var it in inv.Items)
            if (!string.IsNullOrEmpty(it.ItemId)) yeni[it.ItemId] = yeni.GetValueOrDefault(it.ItemId) + it.Count;
        foreach (var e in inv.Equipped)
            if (!string.IsNullOrEmpty(e.ItemId)) yeni[e.ItemId] = yeni.GetValueOrDefault(e.ItemId) + 1;
        var eski = _esya;
        _esya = yeni;
        if (eski == null || Client.InDuel) return;
        foreach (var (id, n) in yeni)
        {
            int fark = n - eski.GetValueOrDefault(id);
            if (fark > 0) EsyaGeldi?.Invoke(id, fark);
        }
    }

    void Gorevler(RewardState st)
    {
        var eski = _gorev;
        _gorev = new List<MapQuestInfo>(st.MapQuests);
        bool ilk = !_gorevVar;
        _gorevVar = true;
        if (eski != null)
            foreach (var e in eski)
            {
                if (e.Done) continue;
                foreach (var y in st.MapQuests)
                    if (y.ChainId == e.ChainId && (y.Done || y.Step > e.Step)) { GorevBitti?.Invoke(e); break; }
            }
        foreach (var q in st.Quests)
        {
            if (q.Claimed || q.Have < q.Need) _hazir.Remove(q.Id);
            else if (_hazir.Add(q.Id) && !ilk) GunlukHazir?.Invoke(q);
        }
    }
}
