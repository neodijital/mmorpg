// Otomatik yürüyüş: görev takipçisindeki "Git", Görevler penceresindeki "Git" ve büyük haritada bir yere dokunmak
// karakteri oraya yürütür (yol: World/YolBul.cs). Yalnız yürütür; saldırmaz, konuşmaz.
//   - Joystick'e dokunmak, saldırmak, bir şeye dokunup ona yürümek, ölmek ya da harita değişmek yürüyüşü bitirir.
//   - Kesme görevinde canavarın en yakın bölgesine gider, varınca o canavardan birini seçer (saldırıyı oyuncu başlatır).
//   - Hedef başka haritadaysa en yakın geçit taşına gider ve geçit listesini açar; oyuncu o haritaya geçince yürüyüş
//     kendiliğinden hedefe sürer (_devam).

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class OtoYuruyus : Node
{
    public static OtoYuruyus Instance { get; private set; }

    /// Yürüyor mu (ya da yolu hesaplanıyor).
    public bool Aktif { get; private set; }
    /// Yürüyüşü başlatan görevin kodu (haritadan yürünüyorsa boş).
    public string GorevId { get; private set; } = "";
    /// Haritada gösterilecek kalan yol (dünya x, z).
    public IReadOnlyList<Vector2> Yol => _yol;
    /// Hedefe kalan yol (m).
    public float Kalan { get; private set; }
    /// Yürünen yer (dünya x, z).
    public Vector2 Hedef => _hedef;
    /// Gidilecek başka harita: geçit penceresi o satırı öne çıkarır (0: yok).
    public int GecitHedefi { get; private set; }

    public void GecitUnut() => GecitHedefi = 0;

    List<Vector2> _yol = new();
    Vector2 _hedef;
    float _dur;          // hedefe bu kadar kala biter
    Action _varinca;
    int _harita, _istek;
    Vector2 _sonYer;
    double _takili;
    bool _yenidenDenendi;
    Vector2 _takilmaYeri;      // son takılınan yer: buradan uzaklaşınca yeni takılma için bir hak daha
    bool _donus;
    double _sonDonus = -100;
    double _sonDovus = -100;
    int _sonCan;

    // Geçitten sonra sürecek yürüyüş: oyuncu bu haritaya geçince çalışır. Başka bir yürüyüş ya da süre silinir.
    (int Harita, Action Is, double Bitis)? _devam;
    const double DevamSuresi = 120;   // geçit listesinde oyalanma ve yükleme payı (sn)

    static double Simdi => Time.GetTicksMsec() / 1000.0;
    /// Son vuruştan ya da son alınan hasardan beri geçen süre (sn).
    public double DovussuzSure => Simdi - _sonDovus;

    static GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    static Vector2 Duz(Vector3 v) => new(v.X, v.Z);

    // ---------------- Başlatma ----------------

    /// Bulunulan haritada bir noktaya yürü. donus: hedef şehirde ve yol uzunsa "Dönüş"le kısaltılır (Dönüş düğmesinin
    /// aynısı; sunucu dövüşten 10 sn sonra ve 30 sn'de bir izin verir, o ana kadar yürünür).
    public void Git(Vector2 hedef, float dur = 1f, Action varinca = null, string gorev = "", bool donus = false)
    {
        var lp = LocalPlayer.Instance;
        if (lp == null || !lp.Active || (Client.Me?.Dead ?? true)) return;
        PlayerCombat.Instance?.YuruyusBasliyor();
        Birak();
        _devam = null;
        GorevId = gorev;
        _hedef = hedef;
        _dur = dur;
        _varinca = varinca;
        _harita = GameDB.MapAt(lp.Position.X, lp.Position.Z)?.Id ?? 0;
        _yenidenDenendi = false;
        _donus = donus;
        Aktif = true;
        Hesapla();
    }

    async void Hesapla()
    {
        int istek = ++_istek;
        var from = Duz(LocalPlayer.Instance.Position);
        var t = Terrain.At(from.X, from.Y);
        var hedef = _hedef;
        _yol = new();
        _takili = 0;
        _sonYer = from;
        List<Vector2> yol;
        try { yol = await Task.Run(() => YolBul.Bul(t, from, hedef)); }
        catch (Exception e) { GD.PushWarning("[Yol] " + e); yol = new(); }
        if (!IsInstanceValid(this) || istek != _istek || !Aktif) return;
        if (yol.Count == 0)
        {
            Birak();
            GameUI.Instance?.Toast("Oraya yürünecek yol bulunamadı");
            return;
        }
        _yol = yol;
    }

    public void Birak()
    {
        Aktif = false;
        GorevId = "";
        _yol = new();
        _varinca = null;
        _istek++;
        Kalan = 0;
    }

    // ---------------- Görev ----------------

    /// Harita görevinin hedefine yürü. Zaten o göreve yürünüyorsa durdurur.
    public void GoreveGit(MapQuestInfo q)
    {
        if (q == null) return;
        if (Aktif && GorevId == q.Id) { Birak(); return; }
        if (q.HasTarget && q.Target != null)   // dünya bossunun da yeri bellidir, ama çoğu zaman orada değildir
            NoktayaGit(q.MapId, new Vector2(q.Target.X, q.Target.Z), q.MonsterId != "" ? 12f : 2.5f, q.Id, q.MonsterId);
        else if (q.MonsterId != "") CanavaraGit(q.MonsterId, q.MapId, q.Id);
        else HaritayaGit(q.MapId, q.Id);
    }

    void NoktayaGit(int harita, Vector2 p, float dur, string id, string canavar = "")
    {
        if (Burasi()?.Id == harita) Git(p, dur, canavar != "" ? () => CanavarSec(canavar) : null, id);
        else HaritayaGit(harita, id, () => NoktayaGit(harita, p, dur, id, canavar));
    }

    /// Haritadaki bir yere (dünya x, z) yürü; başka haritadaysa geçit üzerinden.
    public void YereGit(int harita, Vector2 p, float dur, string id = "") => NoktayaGit(harita, p, dur, id);

    /// Görevin bu haritadaki yeri: gidilecek nokta ya da canavarın oyuncuya en yakın bölgesi; başka haritadaysa null.
    public static Vector2? GorevYeri(MapQuestInfo q, MapDef harita)
    {
        if (harita == null) return null;
        if (q.HasTarget && q.Target != null)
            return q.Target.X >= harita.Min.X && q.Target.X <= harita.Max.X && q.Target.Z >= harita.Min.Z && q.Target.Z <= harita.Max.Z
                ? new Vector2(q.Target.X, q.Target.Z) : null;
        if (q.MonsterId == "" || q.MapId != harita.Id || LocalPlayer.Instance is not { } lp) return null;
        var ben = Duz(lp.Position);
        Vector2? en = null;
        foreach (var s in harita.Spawns)
        {
            if (s.MonsterId != q.MonsterId) continue;
            var c = new Vector2(s.Center.X, s.Center.Z);
            if (en == null || ben.DistanceTo(c) < ben.DistanceTo(en.Value)) en = c;
        }
        return en;
    }

    static MapDef Burasi()
    {
        var lp = LocalPlayer.Instance;
        return lp == null ? null : GameDB.MapAt(lp.Position.X, lp.Position.Z);
    }

    /// Canavarın en yakın bölgesine yürü; harita 0 ise canavarın doğduğu ilk harita (günlük görev). Aynı düğmeye
    /// ikinci basış durdurur.
    public void CanavaraGit(string canavar, int harita, string id)
    {
        if (Aktif && GorevId == id) { Birak(); return; }
        var burasi = Burasi();
        var lp = LocalPlayer.Instance;
        if (burasi == null || lp == null) return;
        var ben = Duz(lp.Position);
        if (harita == 0 || harita == burasi.Id)
        {
            // Zaten görünen biri varsa ona, yoksa en yakın bölgesine.
            if (PlayerCombat.Instance?.EnYakinTur(canavar, 25f, true) is RemoteEntity e)
            {
                PlayerCombat.Instance.Select(e);
                Git(Duz(e.GlobalPosition), 8f, () => CanavarSec(canavar), id);
                return;
            }
            MapSpawn en = null, bos = null;
            float enUzak = float.MaxValue, enPuan = float.MaxValue;
            foreach (var s in burasi.Spawns)
            {
                if (s.MonsterId != canavar) continue;
                float d = ben.DistanceTo(new Vector2(s.Center.X, s.Center.Z));
                // Bu bölgede boşta canavar kalmamış.
                if (d < s.Radius + 5 && PlayerCombat.Instance?.EnYakinTur(canavar, 40f, true) == null) { bos ??= s; continue; }
                if (_bosalan.TryGetValue(s, out var ne) && Simdi - ne < BosBekleme) continue;   // az önce boş bulundu
                // Tek canavarlık yakın yer yerine biraz uzaktaki kalabalık paket: canavar başına yol.
                float puan = (d + 30) / Mathf.Max(1, s.Count);
                if (puan < enPuan) (enPuan, enUzak, en) = (puan, d, s);
            }
            // Boş bölgede yenisi 20-30 saniyede doğar: öbür bölge yakınsa hemen, uzaksa ancak o kadar bekleyince gidilir.
            if (bos != null)
            {
                if (!_bosalan.TryGetValue(bos, out var ilk) || Simdi - ilk > 3 * BosBekleme) _bosalan[bos] = ilk = Simdi;
                if (enUzak > YakinBolge && Simdi - ilk < BosBekleme) en = bos;
            }
            en ??= bos;
            if (en != null)
            {
                Git(new Vector2(en.Center.X, en.Center.Z), Mathf.Clamp(en.Radius * 0.4f, 3f, 12f), () => CanavarSec(canavar), id);
                return;
            }
        }
        if (harita == 0)
            foreach (var m in GameDB.Maps)
                foreach (var s in m.Spawns)
                    if (harita == 0 && s.MonsterId == canavar) harita = m.Id;
        if (harita != 0 && harita != burasi.Id) HaritayaGit(harita, id, () => CanavaraGit(canavar, harita, id));
    }

    /// Hazır günlük görevi teslim etmek ya da giriş ödülünü almak için Kâhya'ya yürü ve penceresini aç.
    public void KahyayaGit() => NpcyeGit("kahya", "Kâhya şehirde, çeşmeli binanın önünde");
    /// Kutuları açmak için Hazinedar'a.
    public void HazinedaraGit() => NpcyeGit("hazinedar", "Hazinedar şehirde, anıtın merdiveninin dibinde");

    /// Şehirdeki bir NPC'ye yürü ve penceresini aç. Görünmüyorsa önce şehrin ortasına (başka haritadaysa geçide).
    public void NpcyeGit(string npc, string bulunamadi, bool tekrar = true)
    {
        if (Aktif && GorevId == npc) { Birak(); return; }
        var burasi = Burasi();
        if (burasi == null) return;
        if (burasi.City == null || burasi.CityRadius <= 0)
        {
            foreach (var m in GameDB.Maps)
                if (m.City != null && m.CityRadius > 0) { HaritayaGit(m.Id, npc, () => NpcyeGit(npc, bulunamadi)); return; }
            return;
        }
        foreach (var e in WorldView.Instance.Entities)
        {
            if (!IsInstanceValid(e) || e.Kind != EntityKind.Npc || e.TypeId != npc) continue;
            Git(Duz(e.GlobalPosition), GameDB.ShopRange - 2f, () => { if (IsInstanceValid(e)) PlayerCombat.Instance?.Select(e); }, npc, donus: true);
            return;
        }
        // Görüş alanında değil: sunucunun bildirdiği yerine yürü, varınca seç.
        if (tekrar && GameDB.HizmetYeri(npc) is Vector2 yer)
        {
            Git(yer, GameDB.ShopRange - 2f, () => NpcyeGit(npc, bulunamadi, false), npc, donus: true);
            return;
        }
        if (tekrar) Git(new Vector2(burasi.City.X, burasi.City.Z), 6f, () => NpcyeGit(npc, bulunamadi, false), npc, donus: true);
        else GameUI.Instance?.Toast(bulunamadi);
    }

    /// Bu haritadaki en yakın tüccarın yeri (yoksa null). silahli: yalnız iksir satanlar sayılmaz.
    public static Vector2? YakinTuccar(bool silahli = false)
    {
        var burasi = Burasi();
        if (burasi == null) return null;
        var ben = Duz(LocalPlayer.Instance.Position);
        Vector2? en = null;
        foreach (var t in burasi.Shops)
        {
            if (silahli && t.Types_.Count > 0 && !t.Types_.Contains("silah")) continue;   // yalnız iksir satan gezgin tüccar
            var p = new Vector2(t.Pos.X, t.Pos.Z);
            if (en == null || ben.DistanceTo(p) < ben.DistanceTo(en.Value)) en = p;
        }
        return en;
    }

    static bool BossMu(string canavar)
    {
        if (Client.Rewards != null)
            foreach (var q in Client.Rewards.MapQuests) if (q.MonsterId == canavar && QuestLogWindow.BossGorevi(q)) return true;
        return false;
    }

    static bool Bekci(string canavar)
    {
        if (Client.Rewards != null)
            foreach (var q in Client.Rewards.MapQuests) if (q.Guardian && q.MonsterId == canavar) return true;
        return false;
    }

    /// Oyuncunun seviyesine en uygun canavar ve haritası: seviyesini geçmeyen en güçlüsü; eşitse bulunduğu harita.
    /// Tek başına doğanlar (elit, bekçi) ve PvP haritaları önerilmez.
    public static (int Harita, string Canavar)? UygunCanavar(int seviye)
    {
        int burasi = Burasi()?.Id ?? 0;
        (int, string)? en = null;
        int enPuan = int.MinValue;
        foreach (var m in GameDB.Maps)
        {
            if (m.Pvp) continue;
            foreach (var s in m.Spawns)
            {
                if (s.Count < 2 || s.MinLevel <= 0 || s.MinLevel > seviye) continue;
                int puan = s.MinLevel * 2 + (m.Id == burasi ? 1 : 0);
                if (puan > enPuan) { enPuan = puan; en = (m.Id, s.MonsterId); }
            }
        }
        return en;
    }

    const string TuccarId = "tuccar";

    /// En yakın tüccara yürü ve dükkânını aç.
    public void TuccaraGit(bool silahli = false)
    {
        if (Aktif && GorevId == TuccarId) { Birak(); return; }
        if (YakinTuccar(silahli) is not Vector2 p) return;
        Git(p, GameDB.ShopRange - 2f, () =>
        {
            RemoteEntity en = null;
            foreach (var e in WorldView.Instance.Entities)
                if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == TuccarId &&
                    (en == null || Duz(e.GlobalPosition).DistanceTo(p) < Duz(en.GlobalPosition).DistanceTo(p))) en = e;
            if (en != null) PlayerCombat.Instance?.Select(en);
        }, TuccarId, donus: true);
    }

    /// Boş bölgede bu kadar beklendikten sonra "Git" öbür bölgeye götürür (sn).
    const double BosBekleme = 20;
    const float YakinBolge = 110;
    readonly Dictionary<MapSpawn, double> _bosalan = new();   // bölge → boş bulunduğu an

    static void CanavarSec(string canavar)
    {
        var pc = PlayerCombat.Instance;
        var e = pc?.EnYakinTur(canavar, 40f);
        if (e != null) pc.Select(e);
        GameUI.Instance?.Toast(e != null
            ? $"{e.DisplayName} seçildi. Saldır'a bas!"
            : BossMu(canavar) ? $"{GameDB.Monster(canavar)?.Name} şu an burada değil. Çıkacağı saat bütün Elvoras'a duyurulur"
            : Bekci(canavar) ? $"{GameDB.Monster(canavar)?.Name} şu an yok. Günde en çok 3 kez, belirsiz bir saatte çıkar"
            : $"{GameDB.Monster(canavar)?.Name} buralarda doğar, birazdan çıkar");
    }

    /// Başka haritaya: en yakın geçit taşına yürü, varınca geçit listesini aç. devam: o haritaya geçilince yapılacak iş.
    public void HaritayaGit(int harita, string id, Action devam = null)
    {
        var burasi = Burasi();
        var lp = LocalPlayer.Instance;
        if (burasi == null || lp == null) return;
        MapGate en = null;
        float enUzak = float.MaxValue;
        var ben = Duz(lp.Position);
        foreach (var g in burasi.Gates)
        {
            float d = ben.DistanceTo(new Vector2(g.Pos.X, g.Pos.Z));
            if (d < enUzak) { enUzak = d; en = g; }
        }
        if (en == null)
        {
            GameUI.Instance?.Toast("Bu haritada geçit taşı yok; Dönüş düğmesini kullan");
            return;
        }
        string ad = "";
        foreach (var m in GameDB.Maps) if (m.Id == harita) ad = m.Name;
        Git(new Vector2(en.Pos.X, en.Pos.Z), 3f, () =>
        {
            GecitHedefi = harita;
            if (devam != null) _devam = (harita, devam, Simdi + DevamSuresi);
            GameUI.Instance?.Hud?.OpenGates();
        }, id);
        GameUI.Instance?.Toast($"{ad} için geçit taşına gidiliyor");
    }

    // ---------------- Her kare ----------------

    /// LocalPlayer sorar: şu an yürünecek nokta (yoksa null). Varılan noktaları kendisi geçer.
    public Vector2? SiradakiNokta(Vector2 ben)
    {
        if (!Aktif) return null;
        while (_yol.Count > 1 && ben.DistanceTo(_yol[0]) < 0.8f) _yol.RemoveAt(0);
        if (_yol.Count == 0) return null;
        return _yol[0];
    }

    double _varisSonra;

    /// Geçitten geçildi: harita kurulup oyuncu yerine oturunca kalan yola başla.
    void DevamEt(double delta)
    {
        if (_devam is not { } d) return;
        if (Simdi > d.Bitis) { _devam = null; return; }
        var lp = LocalPlayer.Instance;
        if (GameUI.Instance?.Hud?.Joystick?.Engaged ?? false) { _devam = null; return; }   // oyuncu kendisi yürüyor
        if (WorldBuilder.YuklemeEkraniAcik || Client.State != ClientState.InWorld || lp is not { Active: true } || (Client.Me?.Dead ?? true) || Burasi()?.Id != d.Harita)
        {
            _varisSonra = 0;
            return;
        }
        if ((_varisSonra += delta) < 1) return;
        _varisSonra = 0;
        _devam = null;
        if (!Aktif) d.Is();
    }

    /// Uzun yolda "Dönüş": şehir merkezinden hedefe kalan yol belirgin kısaysa. Bir yürüyüşte bir kez.
    void DonusDene(Vector2 ben)
    {
        if (!_donus || DovussuzSure < 10.5 || Simdi - _sonDonus < 31) return;
        var sehir = Burasi()?.City;
        if (sehir == null) return;
        var merkez = new Vector2(sehir.X, sehir.Z);
        if (merkez.DistanceTo(_hedef) + 100 > Kalan || ben.DistanceTo(merkez) < 60) return;
        _donus = false;
        _sonDonus = Simdi;
        Client.SendChat(ChatChannel.ChatLocal, "/sehir");
    }

    public override void _Process(double delta)
    {
        var can = Client.Me?.Hp ?? 0;
        if ((PlayerCombat.Instance?.Attacking ?? false) || can < _sonCan) _sonDovus = Simdi;
        _sonCan = can;
        DevamEt(delta);
        if (!Aktif) return;
        var lp = LocalPlayer.Instance;
        if (Client.State != ClientState.InWorld || lp == null || (Client.Me?.Dead ?? true) ||
            (Burasi()?.Id ?? 0) != _harita) { Birak(); return; }
        if (_yol.Count == 0) return;   // hesaplanıyor
        var ben = Duz(lp.Position);
        Kalan = YolBul.Uzunluk(ben, _yol);
        if (Kalan <= _dur || (_yol.Count == 1 && ben.DistanceTo(_yol[0]) < 0.5f))
        {
            var v = _varinca;
            Birak();
            v?.Invoke();
            return;
        }
        // Işınlandı (Dönüş): yolu yeni yerden hesapla.
        if (ben.DistanceTo(_sonYer) > 25) { Hesapla(); return; }
        DonusDene(ben);
        // Takılınca (hareket eden engel, sunucunun geri çekmesi) yolu bir kez yeniden hesapla, yine olmazsa bırak.
        if (ben.DistanceTo(_sonYer) > 0.7f)
        {
            _sonYer = ben;
            _takili = 0;
            if (_yenidenDenendi && ben.DistanceTo(_takilmaYeri) > 10) _yenidenDenendi = false;
            return;
        }
        if (GameTexts.Immobile(Client.Me?.Effects)) return;
        _takili += delta;
        if (_takili < 1.5) return;
        if (_yenidenDenendi) { Birak(); GameUI.Instance?.Toast("Yol kapandı, biraz elle yürü"); return; }
        _yenidenDenendi = true;
        _takilmaYeri = ben;
        Hesapla();
    }
}
