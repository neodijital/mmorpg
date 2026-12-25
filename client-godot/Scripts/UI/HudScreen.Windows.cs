// HudScreen'in parçası (partial): Pencereler: açma/kapama, NPC pencereleri, ödül kutusu.
// Ekranın genel yerleşimi ve açıklaması: HudScreen.cs.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HudScreen
{
    /// NPC'ye varınca türüne göre penceresini aç (PlayerCombat.NpcInteracted).
    void OnNpcInteracted(RemoteEntity e)
    {
        if (!IsInstanceValid(e)) return;
        if (e.Kind == EntityKind.Stall) OpenStall(e.DisplayName, e.Title);
        else if (e.TypeId == "tuccar") OpenShop();
        else if (e.TypeId == "hazinedar") OpenTreasury();
        else if (e.TypeId == "tellal") OpenMarket();
        else if (e.TypeId == "demirci") OpenSmith();
        else if (e.TypeId == GateView.TypeId) OpenGates();
        else if (e.TypeId == "pvp_tuccar") OpenPvp();
        else if (e.TypeId == "bankaci") OpenBank();
        else if (e.TypeId == "kahya") OpenKahya();
    }

    // ---------------- Pencereler ----------------

    void Toggle(GameWindow w)
    {
        if (w.Visible) w.Close();
        else
        {
            CloseWindows(w == Inventory ? null : Inventory);
            w.Open();
        }
    }

    public void CloseWindows(GameWindow except = null)
    {
        foreach (var w in _windows) if (w != except) w.Close();
        SlotDrag.Instance?.Cancel();
        Popup.Visible = false;
        if (except == null) Chest.Close();
    }

    void OzelMesajDegisti()
    {
        var (ad, soz) = Ozel.SonOkunmamis;
        // Okunmamış yoksa küçültülmüş pencere aynı satırda bekler.
        if (ad == "" && Ozel.Kucuk) (ad, soz) = (Ozel.Kiminle == "" ? "Yeni mesaj" : Ozel.Kiminle, "Açmak için dokun");
        _ozelHaber.Goster(ad, soz, Ozel.Okunmamis);
        if (_gameMenu.Visible) _gameMenu.Refresh();
    }

    public void OpenShop()
    {
        CloseWindows();
        Shop.Open();
    }

    /// Demirci (eşya yükseltme): yuvalı pencere ve yanında çanta. slot ≥ 0 ise o eşya Eşya yuvasına konmuş açılır.
    public void OpenSmith(int slot = -1)
    {
        if (Smith.Busy) return;
        CloseWindows();
        Smith.Select(slot);
        Smith.Open();
    }

    /// Ortak banka (Bankacı'ya dokununca).
    public void OpenBank()
    {
        CloseWindows();
        Bank.Open();
    }

    /// Kâhya: giriş ödülü ve günlük görevler.
    public void OpenKahya()
    {
        CloseWindows();
        Kahya.Open();
    }

    bool _rewardHinted;

    void OnRewards(RewardState st)
    {
        Kahya.Yenile();
        Quests.Yenile();
        // Teslime hazır görev varsa Menü butonunda nokta.
        UpdateMenuDot();
        if (_gameMenu.Visible) _gameMenu.Refresh();
        // Girişte bir kez: alınacak ödül varsa hatırlat.
        // İlk seviyede görev takipçisi zaten Kâhya'yı gösterir; bildirim açılış anlatımının üstüne çıkardı.
        if (_rewardHinted || Client.Me is not { Level: > 1 }) return;
        _rewardHinted = true;
        bool questReady = false;
        foreach (var q in st.Quests) if (!q.Claimed && q.Have >= q.Need) questReady = true;
        if (!st.LoginClaimed || questReady)
            Ui.Toast("Şehirde seni bekleyen bir ödül var (Ödüller ve Görevler)", 5);
    }

    void OnBoxError(ErrorResponse e) => RevealFx.Instance?.CancelBox();

    void OnBoxOpened(BoxOpened b)
    {
        // Hazinedar'da açıldıysa sonucu efekt gösterir.
        if (RevealFx.Instance?.ResolveBox(b) ?? false) return;
        var parts = new List<string>();
        if (b.Gold > 0) parts.Add($"{b.Gold} Gold");
        bool special = false;
        foreach (var it in b.Items)
        {
            var def = GameDB.Item(it.ItemId);
            if (def != null && (def.Rare || def.Unique)) special = true;
            parts.Add(GameDB.ItemName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : ""));
        }
        Ui.Toast($"{GameDB.ItemName(b.BoxId)}: " + string.Join(", ", parts), special ? 6 : 3.5);
    }

    public void OpenMarket()
    {
        CloseWindows();
        Market.Open();
        Market.OnOpened();
    }

    /// Meydandaki bir tezgâha dokunuldu: o satıcının malları.
    public void OpenStall(string seller, string title)
    {
        CloseWindows();
        Market.OpenStall(seller, title);
    }

    /// Geçit taşı: gidilebilecek haritaların listesi.
    public void OpenGates()
    {
        CloseWindows();
        Gates.Request();
    }

    /// PvP tüccarı: sıralama, puanım ve puanla alınan mallar.
    public void OpenPvp()
    {
        CloseWindows();
        Pvp.Request();
    }

    /// Hazinedar: kutuları/ödülleri açma.
    public void OpenTreasury()
    {
        CloseWindows();
        Treasury.Open();
        Treasury.Refresh();
    }

    (int, long, int, int, int, int, int, bool, long, long) _pencereDurumu;

    /// Oyuncu durumu can ya da mana dolarken her saniye gelir. Pencereler yalnız gösterdikleri bir şey (seviye, Gold,
    /// puan, stat) değişince yenilenir: her yenileme liste düğmelerini baştan kurar, o anda basılan düğme çalışmazdı.
    void DurumGeldi(PlayerState ps)
    {
        var d = (ps.Level, ps.Gold, ps.FreePoints, ps.Str, ps.Dex, ps.Int, ps.Vit, ps.Dead, ps.PvpTotal, ps.StatResetPrice);
        if (d != _pencereDurumu)
        {
            _pencereDurumu = d;
            RefreshPanels();
        }
        else Stats.Yenile();
    }

    void RefreshPanels()
    {
        foreach (var w in _windows) w.Yenile();
    }
}
