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
    public YolOku YolOku { get; private set; }
    public IlkAdimlar Ipuclari { get; private set; }
    /// Hikâyenin konuşma kutusu (ne zaman konuşulacağına Hikaye.cs karar verir).
    public HikayeKutusu Konusma { get; private set; }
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
                               _barEditor.Visible || _duzen.Visible || Popup.Visible || Chest.Visible;

    void BuildKolaylik()
    {
        // Normal / PvP seçiminin üstünde, sağ başparmağın altında.
        _topla = UiKit.Button(_gBeceri, "Topla", Topla, new Color(0.62f, 0.43f, 0.1f), UiTheme.FontNormal + 2, 88);
        UiKit.Corner(_topla, 1f, 1f, new Vector2(24 + 520 + 12, 150), new Vector2(210, 88));
        _topla.Visible = false;
        _touch.Blockers.Add(_topla);

        YolOku = new YolOku(this) { Name = "YolOku" };
        AddChild(YolOku);

        Oneri = new OneriKarti { Name = "Oneri" };
        _gOyuncu.AddChild(Oneri);
        UiKit.Corner(Oneri, 0f, 0f, new Vector2(20, 16 + InfoH + 10 + 106 + 10), new Vector2(InfoW, 0));
        Oneri.OnCark = () => { CloseWindows(); Wheel.Request(); };
        Oneri.OnStats = () => { CloseWindows(); Stats.Open(); };
        Oneri.OnKule = () => KuleWin.Request();
        _touch.Blockers.Add(Oneri);

        HazineKur();

        AddChild(new YuzPortre { Name = "YuzPortre" });
        Kutlama = UiKit.Fill(new Kutlama { Name = "Kutlama" });
        AddChild(Kutlama);
        Ipuclari = UiKit.Fill(new IlkAdimlar(this) { Name = "Ipuclari" });
        AddChild(Ipuclari);
        if (Olaylar.Instance is { } o) o.GorevBitti += IlkOdul;

        // Sohbetin ve dövüş kaydının üstü: başparmakların çalıştığı yerler açık kalır.
        Konusma = new HikayeKutusu { Name = "Konusma" };
        AddChild(Konusma);
        UiKit.Corner(Konusma, 0f, 1f, new Vector2(20, ChatBottom), new Vector2(ChatW + 10 + LogW, ChatH));
        _touch.Blockers.Add(Konusma);
        AddChild(new Hikaye(this) { Name = "Hikaye" });
    }

    /// "Kâhya ile Tanış" bitince giriş ödülü (içinde at denemesi var) penceresi kendiliğinden açılır: yeni oyuncu
    /// Kâhya'ya ayrıca dokunması gerektiğini bilmeyip ödülü almadan geçiyordu.
    async void IlkOdul(MapQuestInfo q)
    {
        if (q.Id != "aurelia_kahya" || (Client.Rewards?.LoginClaimed ?? true)) return;
        await ToSignal(GetTree().CreateTimer(1.6), SceneTreeTimer.SignalName.Timeout);   // önce görev duyurusu görülsün
        for (int i = 0; i < 300 && IsInstanceValid(this) && (Hikaye.Instance?.Mesgul ?? false); i++)   // önce Kâhya'nın sözü bitsin
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
        if (IsInstanceValid(this) && !PencereAcik && !(Client.Rewards?.LoginClaimed ?? true) && (PlayerCombat.Instance?.NearNpc("kahya") ?? false))
            OpenKahya();
    }

    // ---------------- Ölüm ekranı ----------------

    long _canliExp;
    int _canliSeviye;
    string _olumOgudu;   // ölüm anında bir kez seçilir

    ulong _olumMs;       // ne zaman öldün (0: yaşıyorsun)
    string _dirilYazi;

    /// Kale Savaşı'nda bekleme süresi sayılır, sonra kampta (tahtı tutan klan iç avluda) dirilinir; kayıp yoktur.
    void OlumEkrani(PlayerState me)
    {
        if (_olumMs == 0) _olumMs = Time.GetTicksMsec();
        string dugme = "Dönüş Noktasında Diril";
        bool hazir = true;
        if (Client.InCastle && Kale.Yer is { } yer)
        {
            bool icerde = Kale.Takim(Kale.Takimim)?.Base == 0;
            double kalan = (icerde ? yer.RespawnOwnerSec : yer.RespawnSec) - (Time.GetTicksMsec() - _olumMs) / 1000.0;
            hazir = kalan <= 0;
            dugme = hazir ? icerde ? "İç avluda diril" : "Kampta diril" : $"{Mathf.CeilToInt(kalan)} sn sonra dirilebilirsin";
            _deathText.Text = "Savaşta ölünce bir şey kaybetmezsin." +
                (icerde ? " Taht sizde: iç avluda, dolu canla doğarsın." : " Kampında, dolu canla doğarsın.");
        }
        else _deathText.Text = OlumYazisi(me);
        if (_dirilYazi == dugme) return;
        _dirilYazi = _dirilBtn.Text = dugme;
        _dirilBtn.Disabled = !hazir;
    }

    /// Ne kaybettin, nerede dirileceksin ve bir dahakine ne işe yarar.
    string OlumYazisi(PlayerState me)
    {
        long kayip = me.Level == _canliSeviye ? _canliExp - me.Exp : 0;
        _olumOgudu ??= OlumOgudu(me);
        return (kayip > 0 ? $"{UiKit.Sayi(kayip)} XP kaybettin." : "XP kaybetmedin.") +
               " Bulunduğun bölgenin girişinde dirilirsin (şehirdeysen şehirde).\n\n" + _olumOgudu;
    }

    string OlumOgudu(PlayerState me)
    {
        if (me.FreePoints > 0) return $"{me.FreePoints} stat puanın duruyor. Karakter penceresinden dağıtınca güçlenirsin.";
        if ((PlayerCombat.Instance?.PotionCount(true) ?? 0) == 0) return "Can iksirin kalmamıştı. Tüccardan al, canın azalınca kırmızı iksire bas.";
        var inv = Client.Inventory;
        if (PlayerCombat.IksirGucu(inv, true) < me.MaxHp / 2) return "Can iksirin çok az. Tüccardan canına uyan iksirden bolca al.";
        if (OneriKarti.DukkandaIyi(inv, me.Gold, null, out _) is { } al) return $"Gold'un {al.Name} almaya yetiyor. Tüccara uğra, daha güçlü dön.";
        var t = PlayerCombat.Instance?.Target;
        if (t != null && t.Kind == EntityKind.Monster && t.Level > me.Level) return $"{t.DisplayName} senden güçlü (Sv {t.Level}). Partiyle dene ya da biraz seviye atla.";
        return "Kalabalığa dalma, canavarları teker teker çek. Demirci'de eşyanı yükseltmek de işe yarar.";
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
