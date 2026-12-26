// Oyuncunun kendi yüzü: sol üstteki kutuda ve menüde sınıf simgesinin yerine karakterin 3B modelinden çekilmiş portre
// durur (kaskıyla, ırkıyla). Model küçük bir sahnede bir kez çizilir, resmi alınır ve sahne silinir: oyun sürerken
// ikinci bir karakter çizilmez. Görünen eşya değişince (kask, zırh, kostüm) kısa süre sonra yeniden çekilir.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class YuzPortre : Node
{
    /// Son çekilen portre (saydam zeminli kare); henüz yoksa null.
    public static Texture2D Resim { get; private set; }
    public static event Action Degisti;

    const int Boy = 256;
    /// Eşya değişince bu kadar bekle: art arda takılan parçalar tek çekimde görünsün.
    const double Bekle = 1.2;

    string _cekilen = "", _istenen = "";
    double _kalan;
    bool _cekiyor;

    static GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree() => Client.OnStateChanged += Durum;

    public override void _ExitTree()
    {
        if (NetworkManager.Instance != null) Client.OnStateChanged -= Durum;
    }

    /// Karakter değiştirilince eski yüz görünmesin.
    void Durum(ClientState s)
    {
        if (s == ClientState.InWorld || Resim == null || Anahtar() == _cekilen) return;
        Resim = null;
        _cekilen = "";
        Degisti?.Invoke();
    }

    /// Yüzü etkileyen her şey: karakter, sınıf, ırk, baştaki ve gövdedeki eşya.
    static string Anahtar()
    {
        var c = Client.World?.Character;
        if (c == null) return "";
        string k = $"{c.Id}/{c.Class}/{c.Faction}";
        foreach (var e in GameDB.VisibleGear(Client.Inventory))
            if (e.Slot is EquipSlot.EquipHelmet or EquipSlot.EquipArmor or EquipSlot.EquipCostumeHelmet or EquipSlot.EquipCostumeArmor) k += $"/{e.Slot}:{e.ItemId}";
        return k;
    }

    double _bak;

    public override void _Process(double delta)
    {
        if ((_bak -= delta) > 0 || _cekiyor) return;
        _bak = 0.4;
        if (DisplayServer.GetName() == "headless" || Client.Inventory == null || !GameDB.Ready || WorldBuilder.YuklemeEkraniAcik) return;
        string k = Anahtar();
        if (k == "" || k == _cekilen) { _istenen = ""; return; }
        if (k != _istenen) { _istenen = k; _kalan = Bekle; return; }
        if ((_kalan -= 0.4) > 0) return;
        Cek(k);
    }

    async void Cek(string anahtar)
    {
        _cekiyor = true;
        _cekilen = anahtar;
        var c = Client.World.Character;
        try
        {
            var esya = new List<EquippedItem>();
            foreach (var e in GameDB.VisibleGear(Client.Inventory)) if (e.Slot != EquipSlot.EquipWeapon) esya.Add(e);
            if (await YuzuCek(this, c.Class, c.Faction, esya) is not { } resim) return;
            Resim = resim;
            Degisti?.Invoke();
        }
        finally { _cekiyor = false; }
    }

    /// Bir karakterin yüzünü çeker (saydam zeminli kare); sahip bu sırada silinirse ya da çizim yoksa null.
    public static async Task<Texture2D> YuzuCek(Node sahip, CharacterClass sinif, Faction irk, IEnumerable<EquippedItem> esyalar)
    {
        if (DisplayServer.GetName() == "headless") return null;
        var esya = new List<EquippedItem>();
        foreach (var e in esyalar) if (e.Slot != EquipSlot.EquipWeapon) esya.Add(e);
        var agac = sahip.GetTree();
        var vitrin = new KarakterVitrin { Size = new Vector2(Boy, Boy), Position = new Vector2(-4 * Boy, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        sahip.AddChild(vitrin);
        try
        {
            vitrin.Goster(sinif, irk, esya);
            vitrin.Duzelt(-22);
            var vp = vitrin.GetChild<SubViewport>(0);
            vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            // Bekleme duruşu otursun, sonra başın olduğu yere bak.
            await agac.ToSignal(agac.CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(vitrin)) return null;
            vitrin.YuzeBak();
            vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            for (int i = 0; i < 2; i++) await agac.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!IsInstanceValid(vitrin)) return null;
            var img = vp.GetTexture().GetImage();
            if (img == null || img.IsEmpty()) return null;
            img.GenerateMipmaps();
            return ImageTexture.CreateFromImage(img);
        }
        finally
        {
            if (IsInstanceValid(vitrin)) vitrin.QueueFree();
        }
    }
}
