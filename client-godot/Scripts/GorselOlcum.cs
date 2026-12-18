// Geliştirici aracı: görsel ölçüm düzeneği (--oto-test --gorsel-olcum). Normal oyunda çalışmaz.
// Görsel iyileştirmelerden (ışık, sis, çimen, zemin...) önce ve sonra aynı kareleri ve aynı sayıları almak için:
// her kalite kademesinde (GraphicsQuality), her bölgenin sabit noktalarında (Araclar/gorsel_olcum_noktalari.json)
// kamerayı oyunun varsayılan açısıyla noktaya getirir, ekran görüntüsü alır ve 10 sn boyunca FPS, kare süresi,
// çizim çağrısı, üçgen ve nesne sayısını ölçüp olcum.csv'ye yazar.
//
// Karakter yürümez: oyuna girdikten sonra kamera bir işaretçiye bağlanır ve noktadan noktaya taşınır (istemci bütün
// haritaları zaten kurar; arazi ve doğa kameraya göre görünür). Işık ve sis o noktanın bölgesine sabitlenir
// (StilOrtam.ZorlaBolge). Arayüz, oyuncular, canavarlar ve NPC'ler ölçüm boyunca gizlidir: kareler her çalıştırmada
// aynı olsun diye. Bu yüzden sayılar kalabalık bir sahnenin yükünü değil, dünyanın (zemin, çimen, ağaç, kaya, yapı,
// gökyüzü, sis) yükünü gösterir.
//
// Kullanım (sunucular açıkken, diğer --oto-test modları gibi):
//   godot --path client-godot -- --oto-test --gorsel-olcum --cikti=C:\olcum\once [--sunucu=127.0.0.1]
//     --kademe=pil|dengeli|yuksek   yalnız bu kademe(ler) (virgülle birden fazla)
//     --bolge=cayirlar|orman|bataklik|kanyon|kul   yalnız bu bölge(ler) (virgülle)
//     --sure=10                    her noktada ölçüm süresi (sn)
//     --kilitsiz                   FPS sınırı (30/60) ve dikey eşitleme kapalı: bilgisayarda kademeler arasındaki
//                                  farkı görmek için. Telefondaki gerçek his için sınırlı (varsayılan) ölçüm.
// Çıktı: <cikti>/<kademe>_<bolge>_<nokta>.png ve <cikti>/olcum.csv. İki çalıştırmayı yan yana koymak için:
//   python tools/gorsel-olcum/karsilastir.py C:\olcum\once C:\olcum\sonra

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

public class GorselOlcum
{
    public const string NoktaDosyasi = "res://Araclar/gorsel_olcum_noktalari.json";

    static readonly (GraphicsQuality.Level lv, string kod)[] Kademeler =
    {
        (GraphicsQuality.Level.PilTasarrufu, "pil"),
        (GraphicsQuality.Level.Dengeli, "dengeli"),
        (GraphicsQuality.Level.Yuksek, "yuksek"),
    };

    class Nokta
    {
        public string Bolge, BolgeAdi, Ad;
        public int Harita;
        public float X, Z, Yon;
        public Vector3 Dunya;   // kaydırılmış, dünya koordinatı
    }

    readonly Node _host;
    readonly string _out;
    readonly GameUI _ui;
    float _egim = 45f, _uzaklik = 15f;
    double _sure = 10.0;
    bool _kilitsiz;

    public GorselOlcum(Node host, GameUI ui, string outDir)
    {
        _host = host;
        _ui = ui;
        _out = outDir;
    }

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static void Log(string s) => GD.Print("[GORSEL-OLCUM] " + s);

    async Task Wait(double s) =>
        await _host.ToSignal(_host.GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);

    async Task NextFrame() =>
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);

    public async Task Run()
    {
        HashSet<string> kademeFiltre = null, bolgeFiltre = null;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--kademe=")) kademeFiltre = Liste(a.Substring(9));
            else if (a.StartsWith("--bolge=")) bolgeFiltre = Liste(a.Substring(8));
            else if (a.StartsWith("--sure=") && double.TryParse(a.Substring(7), NumberStyles.Float, Inv, out var s) && s > 0) _sure = s;
            else if (a == "--kilitsiz") _kilitsiz = true;
        }

        var noktalar = NoktalariOku();
        if (bolgeFiltre != null) noktalar = noktalar.Where(n => bolgeFiltre.Contains(n.Bolge)).ToList();
        if (noktalar.Count == 0) throw new Exception("ölçülecek nokta yok (--bolge= doğru mu?)");
        var kademeler = Kademeler.Where(k => kademeFiltre == null || kademeFiltre.Contains(k.kod)).ToArray();
        if (kademeler.Length == 0) throw new Exception("ölçülecek kademe yok (--kademe= pil, dengeli ya da yuksek)");

        await HaritalariBekle(noktalar.Select(n => n.Harita).Distinct());
        foreach (var n in noktalar) n.Dunya = DunyaNoktasi(n);

        var cam = CameraRig.Instance ?? throw new Exception("kamera yok");
        var eskiKademe = GraphicsQuality.Current;
        var eskiVsync = DisplayServer.WindowGetVsyncMode();
        var eskiHedef = cam.Target;
        float eskiYaw = cam.Yaw, eskiPitch = cam.Pitch, eskiUzak = cam.Distance;
        float eskiMinP = cam.MinPitch, eskiMaxP = cam.MaxPitch, eskiMinD = cam.MinDistance, eskiMaxD = cam.MaxDistance;
        var isaret = new Node3D { Name = "GorselOlcumIsaret" };
        _host.AddChild(isaret);

        var csv = new StringBuilder();
        csv.AppendLine("tarih,kademe,bolge,nokta,x,z,kilitsiz,ort_fps,en_dusuk_fps,yuzde1_dusuk_fps,ort_kare_ms,en_uzun_kare_ms," +
                       "cizim_cagrisi,ucgen,nesne,video_bellek_mb,kare_sayisi,goruntu");
        string csvYol = _out.TrimEnd('/', '\\') + "/olcum.csv";
        string tarih = DateTime.Now.ToString("yyyy-MM-dd HH:mm", Inv);

        try
        {
            Gizle(true);
            cam.MinPitch = Mathf.Min(cam.MinPitch, _egim); cam.MaxPitch = Mathf.Max(cam.MaxPitch, _egim);
            cam.MinDistance = Mathf.Min(cam.MinDistance, _uzaklik); cam.MaxDistance = Mathf.Max(cam.MaxDistance, _uzaklik);
            cam.Target = isaret;

            foreach (var (lv, kod) in kademeler)
            {
                GraphicsQuality.Set(lv);
                if (_kilitsiz)
                {
                    Engine.MaxFps = 0;
                    DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                }
                Log($"kademe {kod}: {GraphicsQuality.Names[(int)lv]}, FPS sınırı {(Engine.MaxFps == 0 ? "yok" : Engine.MaxFps.ToString())}");
                bool ilk = true;
                foreach (var n in noktalar)
                {
                    isaret.GlobalPosition = n.Dunya;
                    cam.Yaw = n.Yon;
                    cam.Pitch = _egim;
                    cam.Distance = _uzaklik;
                    StilOrtam.ZorlaBolge = n.Harita.ToString();
                    StilOrtam.Instance?.Gec(StilOrtam.ZorlaBolge, true);
                    // Kamera ve görünürlük aralıkları otursun; kademe değişince gölge atlası vb. yeniden kurulur.
                    await Wait(ilk ? 3.0 : 2.0);
                    ilk = false;

                    string ad = $"{kod}_{n.Bolge}_{n.Ad}";
                    string png = ad + ".png";
                    await _host.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    var img = _host.GetViewport().GetTexture().GetImage();
                    img.SavePng(_out.TrimEnd('/', '\\') + "/" + png);

                    var o = await Olc(_sure);
                    csv.Append(string.Join(",", new[]
                    {
                        tarih, kod, n.Bolge, n.Ad,
                        F(n.Dunya.X - HaritaBasi(n.Harita).X), F(n.Dunya.Z - HaritaBasi(n.Harita).Z),
                        _kilitsiz ? "1" : "0",
                        F(o.OrtFps), F(o.EnDusukFps), F(o.Yuzde1Fps), F(o.OrtKareMs, 2), F(o.EnUzunKareMs, 2),
                        F(o.Cizim, 0), F(o.Ucgen, 0), F(o.Nesne, 0), F(o.VideoMb), o.Kare.ToString(Inv), png,
                    }));
                    csv.AppendLine();
                    // Her noktadan sonra yaz: yarıda kesilirse eldeki satırlar kaybolmasın.
                    using (var f = FileAccess.Open(csvYol, FileAccess.ModeFlags.Write))
                        f?.StoreString(csv.ToString());
                    Log($"{ad}: ort {o.OrtFps:0.0} FPS, en düşük {o.EnDusukFps:0.0}, %1 düşük {o.Yuzde1Fps:0.0}, " +
                        $"{o.OrtKareMs:0.00} ms, çizim {o.Cizim:0}, üçgen {o.Ucgen:0}, nesne {o.Nesne:0}");
                }
            }
        }
        finally
        {
            StilOrtam.ZorlaBolge = null;
            cam.Target = eskiHedef;
            cam.Yaw = eskiYaw; cam.Pitch = eskiPitch; cam.Distance = eskiUzak;
            cam.MinPitch = eskiMinP; cam.MaxPitch = eskiMaxP; cam.MinDistance = eskiMinD; cam.MaxDistance = eskiMaxD;
            isaret.QueueFree();
            Gizle(false);
            GraphicsQuality.Set(eskiKademe);   // oyuncunun kendi ayarı geri gelsin (Settings'e de yazar)
            DisplayServer.WindowSetVsyncMode(eskiVsync);
        }
        Log($"bitti: {noktalar.Count} nokta × {kademeler.Length} kademe → {csvYol}");
    }

    struct Sonuc
    {
        public double OrtFps, EnDusukFps, Yuzde1Fps, OrtKareMs, EnUzunKareMs, Cizim, Ucgen, Nesne, VideoMb;
        public int Kare;
    }

    /// Belirtilen süre boyunca her karenin süresini ve çizim sayılarını toplar.
    async Task<Sonuc> Olc(double saniye)
    {
        var kareler = new List<double>();
        double cizim = 0, ucgen = 0, nesne = 0;
        await NextFrame();
        ulong onceki = Time.GetTicksUsec(), bas = onceki;
        while ((Time.GetTicksUsec() - bas) / 1e6 < saniye)
        {
            await NextFrame();
            ulong simdi = Time.GetTicksUsec();
            kareler.Add((simdi - onceki) / 1000.0);
            onceki = simdi;
            // Bu sayılar bir önceki çizilen kareye aittir; ortalamada fark etmez.
            cizim += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
            ucgen += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
            nesne += Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame);
        }
        int k = Math.Max(1, kareler.Count);
        double toplamMs = kareler.Sum();
        var sirali = kareler.OrderByDescending(x => x).ToList();
        double enUzun = sirali.Count > 0 ? sirali[0] : 0;
        // %1 düşük: en uzun %1'lik karelerin ortalaması (en az bir kare).
        int yuzde1 = Math.Max(1, sirali.Count / 100);
        double yuzde1Ms = sirali.Count > 0 ? sirali.Take(yuzde1).Average() : 0;
        return new Sonuc
        {
            Kare = kareler.Count,
            OrtKareMs = toplamMs / k,
            OrtFps = toplamMs > 0 ? kareler.Count * 1000.0 / toplamMs : 0,
            EnUzunKareMs = enUzun,
            EnDusukFps = enUzun > 0 ? 1000.0 / enUzun : 0,
            Yuzde1Fps = yuzde1Ms > 0 ? 1000.0 / yuzde1Ms : 0,
            Cizim = cizim / k,
            Ucgen = ucgen / k,
            Nesne = nesne / k,
            VideoMb = Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / (1024.0 * 1024.0),
        };
    }

    /// Arayüzü, kendi karakterimizi ve diğer varlıkları (oyuncular, canavarlar, NPC'ler) gizler ya da geri açar.
    void Gizle(bool gizle)
    {
        if (_ui?.Hud != null) _ui.Hud.Visible = !gizle;
        if (WorldView.Instance != null) WorldView.Instance.Visible = !gizle;
        if (LocalPlayer.Instance != null && LocalPlayer.Instance.Active) LocalPlayer.Instance.Visible = !gizle;
    }

    /// Ölçülecek haritaların arazisi hesaplanıp kurulana kadar bekler.
    async Task HaritalariBekle(IEnumerable<int> idler)
    {
        var bekle = idler.ToList();
        for (int i = 0; i < 1200; i++)
        {
            if (GameDB.Ready)
            {
                bool hepsi = true;
                foreach (int id in bekle)
                {
                    var m = GameDB.Maps.FirstOrDefault(x => x.Id == id);
                    if (m == null) throw new Exception($"sunucu {id} numaralı haritayı göndermedi");
                    bool kuruldu = _host.GetTree().Root.FindChild("Harita" + id, true, false) != null;
                    bool arazi = m.Terrain == null || Terrain.ForMap(id) != null;
                    if (!kuruldu || !arazi) { hepsi = false; break; }
                }
                if (hepsi)
                {
                    await Wait(1.0);
                    return;
                }
            }
            await Wait(0.1);
        }
        throw new Exception("haritalar 2 dakikada kurulamadı");
    }

    static Vector3 HaritaBasi(int id)
    {
        var m = GameDB.Maps.First(x => x.Id == id);
        return new Vector3(m.Min.X, 0, m.Min.Z);
    }

    /// Noktanın dünya konumu. Yürünemeyen bir yere düşerse çevresinde halka halka aranıp ilk yürünebilir yere
    /// kaydırılır (arazi her çalıştırmada aynı, kayma da aynı).
    static Vector3 DunyaNoktasi(Nokta n)
    {
        var b = HaritaBasi(n.Harita);
        float x = b.X + n.X, z = b.Z + n.Z;
        if (!Terrain.Walkable(x, z))
        {
            bool bulundu = false;
            for (int r = 8; r <= 160 && !bulundu; r += 8)
            {
                for (int a = 0; a < 16; a++)
                {
                    float ang = Mathf.Tau * a / 16f;
                    float tx = x + Mathf.Cos(ang) * r, tz = z + Mathf.Sin(ang) * r;
                    if (Terrain.Walkable(tx, tz))
                    {
                        Log($"{n.Bolge}/{n.Ad}: ({n.X}, {n.Z}) yürünemiyor, {r} m kaydırıldı → ({tx - b.X:0}, {tz - b.Z:0})");
                        x = tx; z = tz;
                        bulundu = true;
                        break;
                    }
                }
            }
            if (!bulundu) Log($"{n.Bolge}/{n.Ad}: çevrede yürünebilir yer bulunamadı, nokta olduğu gibi kullanılıyor");
        }
        return new Vector3(x, WorldBuilder.GroundHeight(x, z), z);
    }

    List<Nokta> NoktalariOku()
    {
        if (!FileAccess.FileExists(NoktaDosyasi)) throw new Exception(NoktaDosyasi + " yok");
        var kok = Json.ParseString(FileAccess.GetFileAsString(NoktaDosyasi)).AsGodotDictionary();
        if (kok.TryGetValue("kamera", out var kv))
        {
            var k = kv.AsGodotDictionary();
            if (k.TryGetValue("egim", out var e)) _egim = (float)e.AsDouble();
            if (k.TryGetValue("uzaklik", out var u)) _uzaklik = (float)u.AsDouble();
        }
        var list = new List<Nokta>();
        foreach (var bv in kok["bolgeler"].AsGodotArray())
        {
            var b = bv.AsGodotDictionary();
            foreach (var nv in b["noktalar"].AsGodotArray())
            {
                var n = nv.AsGodotDictionary();
                list.Add(new Nokta
                {
                    Bolge = b["kod"].AsString(),
                    BolgeAdi = b.TryGetValue("ad", out var ad) ? ad.AsString() : b["kod"].AsString(),
                    Harita = (int)b["harita"].AsDouble(),
                    Ad = n["ad"].AsString(),
                    X = (float)n["x"].AsDouble(),
                    Z = (float)n["z"].AsDouble(),
                    Yon = n.TryGetValue("yon", out var y) ? (float)y.AsDouble() : 180f,
                });
            }
        }
        return list;
    }

    static HashSet<string> Liste(string s) =>
        new HashSet<string>(s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    static string F(double v, int basamak = 1) => v.ToString("F" + basamak, Inv);
}
