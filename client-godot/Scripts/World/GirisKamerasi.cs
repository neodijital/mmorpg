// Giriş ve karakter seçme ekranının arkasında dünyanın üzerinde alçaktan, yavaşça dolaşan kamera (tanıtım ve mağaza
// görselleri için de). Rotalar koddan ayrı: res://Harita/giris_rotalari.json. Her rota bir haritada birkaç noktadan
// geçer; kamera bunların arasında yumuşak bir eğriyle sabit hızda ilerler, rotalar rastgele sırayla (aynısı üst üste
// gelmez) kısa bir karartmayla değişir. Rotanın haritası kurulmadıysa (arazi arka planda hesaplanıyor) beklenir.
//
// Dünya giriş ekranında önbellekteki oyun verisiyle kurulur (DunyaOnbellek.cs); veri yoksa ekranın düz arka planı kalır.
// Oyuna girince oyun kamerası (CameraRig) yeniden etkin olur; CameraRig'e dokunulmaz.
// Menüde kayıtlı grafik kademesi kullanılır, kare hızı en çok 30 (telefon ısınmasın).
// Deneme: --oto-test --giris-kamera (her rotadan kareler; DevAutomation → GirisKameraTest).

using System.Collections.Generic;
using Godot;
using Mmo.Net;

public partial class GirisKamerasi : Node3D
{
    public static GirisKamerasi Instance { get; private set; }

    const string RotaYolu = "res://Harita/giris_rotalari.json";
    /// Arka planın en saydam hâli: kartlar ve yazılar okunsun diye dünyanın üstünde hafif karartma kalır.
    const float EnAzPerde = 0.22f;
    /// Rotanın başında açılma, sonunda kararma süresi (sn).
    const float Gecis = 1.5f;
    const int MenuFps = 30;

    /// Otomatik testlerde kapalı (--giris-kamera açar), testlerin ekran görüntülerine karışmasın.
    public static bool Kapali;

    public sealed class Nokta
    {
        /// Haritanın kendi koordinatında x, z; y: yerden yükseklik.
        public Vector3 Konum, Bakis;
    }

    public sealed class Rota
    {
        public string Ad;
        public int Harita;
        public float Sure;
        public float Fov = 55f;
        public List<Nokta> Noktalar = new();
    }

    Camera3D _cam;
    readonly List<Rota> _rotalar = new();
    readonly RandomNumberGenerator _rng = new();
    Rota _rota;
    Rota _son;
    float _gecen;
    bool _etkin;
    string _sabitBolge;
    // Rotanın dünya koordinatındaki eğrisi: yay uzunluğuna göre örnekler (sabit hız için).
    readonly List<Vector3> _yol = new(), _bak = new();
    readonly List<float> _uzunluk = new();

    /// Test için: rastgele değil, bu rota (ad) seçilsin; null = rastgele.
    public string Zorla;
    /// Test için: rotanın şu oranına (0..1) git ve dur.
    public float? Sabitle;

    public IReadOnlyList<Rota> Rotalar => _rotalar;
    public Rota Simdiki => _rota;
    public static bool Etkin => Instance != null && Instance._etkin;
    /// Kamera bir rotanın içinde, perde açık mı? (Test.)
    public bool Gorunuyor => _etkin && _rota != null;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    public override void _Ready()
    {
        _cam = new Camera3D { Name = "Kamera", Far = 600f, Fov = 55f, Current = false };
        AddChild(_cam);
        _rng.Randomize();
        RotalariOku();
    }

    void RotalariOku()
    {
        string yol = RotaYolu;
#if DEV_ARACLARI
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--rota-dosyasi=")) yol = a.Substring(15);
#endif
        if (!FileAccess.FileExists(yol)) { GD.PushWarning("[Giriş] rota dosyası yok: " + yol); return; }
        var j = Json.ParseString(FileAccess.GetFileAsString(yol));
        if (j.VariantType != Variant.Type.Dictionary) { GD.PushWarning("[Giriş] rota dosyası okunamadı"); return; }
        foreach (var rv in j.AsGodotDictionary()["rotalar"].AsGodotArray())
        {
            var r = rv.AsGodotDictionary();
            var rota = new Rota
            {
                Ad = r["ad"].AsString(),
                Harita = r["harita"].AsInt32(),
                Sure = r.TryGetValue("sure", out var s) ? (float)s.AsDouble() : 45f,
                Fov = r.TryGetValue("fov", out var f) ? (float)f.AsDouble() : 55f,
            };
            foreach (var nv in r["noktalar"].AsGodotArray())
            {
                var n = nv.AsGodotArray();   // [x, z, yükseklik, bakış x, bakış z, bakış yüksekliği]
                rota.Noktalar.Add(new Nokta
                {
                    Konum = new Vector3((float)n[0].AsDouble(), (float)n[2].AsDouble(), (float)n[1].AsDouble()),
                    Bakis = new Vector3((float)n[3].AsDouble(), (float)n[5].AsDouble(), (float)n[4].AsDouble()),
                });
            }
            if (rota.Noktalar.Count >= 2) _rotalar.Add(rota);
        }
        GD.Print($"[Giriş] {_rotalar.Count} kamera rotası");
    }

    bool Istenir()
    {
        if (Kapali || _rotalar.Count == 0 || !GameDB.Ready) return false;
        var ui = GameUI.Instance;
        if (ui == null || ui.InGame) return false;
        var c = NetworkManager.Instance?.Client;
        return c == null || c.State != ClientState.InWorld;
    }

    public override void _Process(double delta)
    {
        if (!Istenir())
        {
            if (_etkin) Birak();
            return;
        }
        if (_rota == null || _gecen >= _rota.Sure)
        {
            if (_rota != null) _son = _rota;
            _rota = Sec();
            _gecen = 0f;
            if (_rota == null)
            {
                // Rotaların haritaları henüz kurulmadı: düz arka plan.
                GameUI.Instance.ArkaPlanPerdesi(1f);
                return;
            }
            Kur(_rota);
            if (!_etkin) Basla();
        }

        if (Sabitle.HasValue) _gecen = Mathf.Clamp(Sabitle.Value, 0f, 1f) * _rota.Sure;
        else _gecen += (float)delta;
        Yerles(_gecen / _rota.Sure);

        // Rotanın başında açıl, sonunda kararıp yenisine geç.
        float acik = Sabitle.HasValue ? 1f : Mathf.Clamp(Mathf.Min(_gecen, _rota.Sure - _gecen) / Gecis, 0f, 1f);
        acik = acik * acik * (3f - 2f * acik);
        GameUI.Instance.ArkaPlanPerdesi(Mathf.Lerp(1f, EnAzPerde, acik));
    }

    Rota Sec()
    {
        var aday = new List<Rota>();
        foreach (var r in _rotalar)
        {
            if (Zorla != null && r.Ad != Zorla) continue;
            if (!Hazir(r)) continue;
            aday.Add(r);
        }
        if (aday.Count > 1 && _son != null) aday.Remove(_son);
        return aday.Count == 0 ? null : aday[_rng.RandiRange(0, aday.Count - 1)];
    }

    static bool Hazir(Rota r)
    {
        if (!WorldBuilder.Kuruldu(r.Harita)) return false;
        var t = Terrain.ForMap(r.Harita);
        return t == null || t.Ready;
    }

    /// Bu haritada dolaşan kameranın rotası var mı? (Giriş ekranında hangi harita yüklensin: HaritaYukleyici.cs.)
    public static bool RotaVar(int harita)
    {
        if (Instance != null) foreach (var r in Instance._rotalar) if (r.Harita == harita) return true;
        return false;
    }

    static Mmo.Net.Proto.MapDef Harita(int id)
    {
        foreach (var m in GameDB.Maps) if (m.Id == id) return m;
        return null;
    }

    /// Rotanın noktalarını dünya koordinatına çevirip yay uzunluğuyla örnekler.
    void Kur(Rota r)
    {
        var m = Harita(r.Harita);
        float ox = m?.Min.X ?? 0f, oz = m?.Min.Z ?? 0f;
        var p = new List<Vector3>();
        var b = new List<Vector3>();
        foreach (var n in r.Noktalar)
        {
            float x = ox + n.Konum.X, z = oz + n.Konum.Z;
            p.Add(new Vector3(x, WorldBuilder.GroundHeight(x, z) + n.Konum.Y, z));
            float bx = ox + n.Bakis.X, bz = oz + n.Bakis.Z;
            b.Add(new Vector3(bx, WorldBuilder.GroundHeight(bx, bz) + n.Bakis.Y, bz));
        }
        _yol.Clear(); _bak.Clear(); _uzunluk.Clear();
        const int Ornek = 240;
        float toplam = 0f;
        for (int i = 0; i <= Ornek; i++)
        {
            float u = (float)i / Ornek;
            var q = Egri(p, u);
            if (i > 0) toplam += q.DistanceTo(_yol[i - 1]);
            _yol.Add(q);
            _bak.Add(Egri(b, u));
            _uzunluk.Add(toplam);
        }
        _cam.Fov = r.Fov;
        _sabitBolge = r.Harita.ToString();
        StilOrtam.SabitBolge = _sabitBolge;
    }

    /// Catmull-Rom eğrisi: u (0..1) bütün noktalar boyunca.
    static Vector3 Egri(List<Vector3> p, float u)
    {
        int n = p.Count - 1;
        float f = Mathf.Clamp(u, 0f, 1f) * n;
        int i = Mathf.Min((int)f, n - 1);
        float t = f - i;
        var p0 = p[Mathf.Max(i - 1, 0)];
        var p1 = p[i];
        var p2 = p[i + 1];
        var p3 = p[Mathf.Min(i + 2, n)];
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    /// Rotanın k oranındaki (yay uzunluğuyla, 0..1) yere kamerayı koy.
    void Yerles(float k)
    {
        if (_yol.Count < 2) return;
        float hedef = Mathf.Clamp(k, 0f, 1f) * _uzunluk[^1];
        int i = 1;
        while (i < _uzunluk.Count - 1 && _uzunluk[i] < hedef) i++;
        float a = _uzunluk[i - 1], b = _uzunluk[i];
        float t = b > a ? (hedef - a) / (b - a) : 0f;
        var pos = _yol[i - 1].Lerp(_yol[i], t);
        var bak = _bak[i - 1].Lerp(_bak[i], t);
        // Tepeye/yamaca gömülmesin.
        float yer = WorldBuilder.GroundHeight(pos.X, pos.Z) + 0.8f;
        if (pos.Y < yer) pos.Y = yer;
        _cam.GlobalPosition = pos;
        if (pos.DistanceSquaredTo(bak) > 0.01f) _cam.LookAt(bak, Vector3.Up);
    }

    void Basla()
    {
        _etkin = true;
        _cam.MakeCurrent();
        Engine.MaxFps = Mathf.Min(MenuFps, GraphicsQuality.EtkinFps);
        GD.Print("[Giriş] dolaşan kamera başladı: " + _rota?.Ad);
    }

    void Birak()
    {
        _etkin = false;
        _rota = null;
        _cam.Current = false;
        CameraRig.Instance?.MakeCurrent();
        Engine.MaxFps = GraphicsQuality.EtkinFps;
        if (_sabitBolge != null && StilOrtam.SabitBolge == _sabitBolge) StilOrtam.SabitBolge = null;
        _sabitBolge = null;
        GameUI.Instance?.ArkaPlanPerdesi(1f);
    }
}
