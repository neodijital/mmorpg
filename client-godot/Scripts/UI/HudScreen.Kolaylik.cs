// HudScreen'in parçası (partial): oyunu kolaylaştıran küçük parçalar: "Topla" düğmesi (düşen sandığa yürü ve hepsini al),
// öneri kartı, duyurular ve ilk adım ipuçları. Ekranın genel yerleşimi ve açıklaması: HudScreen.cs.

using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HudScreen
{
    /// "Topla" bu uzaklıktaki sandıklarda görünür (m).
    const float ToplaMenzil = 16f;

    public Kutlama Kutlama { get; private set; }
    public OneriKarti Oneri { get; private set; }
    public IlkAdimlar Ipuclari { get; private set; }
    Button _topla;
    uint _toplanan;      // "Topla"ya basılan sandık: açılınca pencere yerine hepsi alınır
    double _toplaBak;

    // İpuçlarının gösterdiği düğmeler.
    public Button GorevGit => _questTracker.IsVisibleInTree() ? _questTracker.GitDugmesi : null;
    public Control SaldirDugmesi => _attack;
    public Button ToplaDugmesi => _topla;
    public Control IlkSkill => _slots[0].Empty || _slots[0].Locked ? null : _slots[0];
    public Control CanIksiri
    {
        get
        {
            for (int i = 0; i < SlotCount; i++)
                if (_bar[i] == PotHp && (PlayerCombat.Instance?.PotionCount(true) ?? 0) > 0) return _slots[i];
            return null;
        }
    }
    public bool PencereAcik => _windows.Exists(w => w.Visible) || _gameMenu.Visible || _worldMap.Visible || _settings.Visible ||
                               _barEditor.Visible || Popup.Visible || Chest.Visible;

    void BuildKolaylik()
    {
        // Normal / PvP seçiminin üstünde, sağ başparmağın altında.
        _topla = UiKit.Button(this, "Topla", Topla, new Color(0.62f, 0.43f, 0.1f), UiTheme.FontNormal + 2, 88);
        UiKit.Corner(_topla, 1f, 1f, new Vector2(24 + 520 + 12, 150), new Vector2(210, 88));
        _topla.Visible = false;
        _touch.Blockers.Add(_topla);

        Oneri = new OneriKarti { Name = "Oneri" };
        AddChild(Oneri);
        UiKit.Corner(Oneri, 0f, 0f, new Vector2(20, 16 + InfoH + 10 + 106 + 10), new Vector2(InfoW, 0));
        Oneri.OnStats = () => { CloseWindows(); Stats.Open(); };
        _touch.Blockers.Add(Oneri);

        Kutlama = UiKit.Fill(new Kutlama { Name = "Kutlama" });
        AddChild(Kutlama);
        Ipuclari = UiKit.Fill(new IlkAdimlar(this) { Name = "Ipuclari" });
        AddChild(Ipuclari);
        if (Olaylar.Instance is { } o) o.GorevBitti += IlkOdul;
    }

    /// "Kâhya ile Tanış" bitince giriş ödülü (içinde 7 günlük at var) penceresi kendiliğinden açılır: yeni oyuncu
    /// Kâhya'ya ayrıca dokunması gerektiğini bilmeyip ödülü almadan geçiyordu.
    async void IlkOdul(MapQuestInfo q)
    {
        if (q.Id != "aurelia_kahya" || (Client.Rewards?.LoginClaimed ?? true)) return;
        await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout);   // önce görev duyurusu görülsün
        if (IsInstanceValid(this) && !PencereAcik && !(Client.Rewards?.LoginClaimed ?? true) && (PlayerCombat.Instance?.NearNpc("kahya") ?? false))
            OpenKahya();
    }

    /// En yakın kendi sandığın (yoksa null).
    RemoteEntity YakinSandik()
    {
        var lp = LocalPlayer.Instance;
        if (lp == null || WorldView.Instance == null || (Client.Me?.Dead ?? true)) return null;
        RemoteEntity en = null;
        float enD = ToplaMenzil;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (!IsInstanceValid(e) || e.Kind != EntityKind.Chest || e.OwnerId != Client.MyEntityId) continue;
            float d = lp.GlobalPosition.DistanceTo(e.GlobalPosition);
            if (d < enD) { enD = d; en = e; }
        }
        return en;
    }

    void Topla()
    {
        var s = YakinSandik();
        if (s == null) return;
        _toplanan = s.EntityId;
        PlayerCombat.Instance?.Select(s);
    }

    void UpdateKolaylik(double delta)
    {
        _toplaBak -= delta;
        if (_toplaBak > 0) return;
        _toplaBak = 0.25;
        _topla.Visible = !Chest.Visible && YakinSandik() != null;
    }

    /// Sandığın içindekiler geldi: "Topla" ile açıldıysa hepsini al, değilse penceresini göster. Çanta doluysa sunucu
    /// kalanları yeniden yollar; o zaman pencere açılır.
    void SandikGeldi(ChestContents c)
    {
        if (!c.Closed && c.ChestId == _toplanan)
        {
            _toplanan = 0;
            Client.TakeChest(c.ChestId, -1, true);
            return;
        }
        Chest.Show(c);
    }
}
