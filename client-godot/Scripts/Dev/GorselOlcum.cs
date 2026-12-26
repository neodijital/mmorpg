// Görsel ölçüm (--oto-test --gorsel-olcum): görsel iyileştirmelerden önce ve sonra aynı yerlerin ekran görüntüsünü
// ve kare hızını ölçer. Karakter yürümez: kamera görünmez bir işaretçiye bağlanıp noktadan noktaya taşınır.
// Noktalar koddan ayrı, APK'ya girmeyen dosyada: tools/gorsel-olcum/noktalar.json (ayrıntı tools/gorsel-olcum/OKU.md).
// Her kademe (GraphicsQuality) × bölge × nokta için: <kademe>_<bolge>_<nokta>.png ve olcum.csv'ye bir satır.
// Seçenekler: --cikti=KLASÖR --kademe=pil,dengeli,yuksek --bolge=cayirlar,orman,... --sure=10 --kilitsiz
//             --kamera=arka (oyunun alçak kamerası; yazılmazsa eski 15 m, 45°)
//             --arayuz (arayüz ölçüm boyunca açık kalır)
//             --dene="ad:Alan=değer+Alan=değer;ad2:..." her kademeyi bir de bu GraphicsQuality.Profil değerleriyle ölçer
//               (ör. "keskinsiz:Keskin=false;cimensiz:CimenSiklik=0+gizle=Cimen"); gizle: bu türden düğümler çizilmez
//             --anlar="12,19,23,12:yagmur" her noktayı günün bu saatlerinde ve havalarında çeker (GunDongusu, HavaDurumu)
//             --noktalar=DOSYA (varsayılan: depodaki tools/gorsel-olcum/noktalar.json)
// İki ölçümü karşılaştırmak: python tools/gorsel-olcum/karsilastir.py ONCE SONRA -o fark.html

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    sealed class OlcumNoktasi
    {
        public string Ad;
        public float X, Z, Yon;
    }

    sealed class OlcumBolgesi
    {
        public string Kod, Ad;
        public int Harita;
        public List<OlcumNoktasi> Noktalar = new();
    }

    static readonly (string kod, GraphicsQuality.Level lv)[] OlcumKademeleri =
    {
        ("pil", GraphicsQuality.Level.PilTasarrufu),
        ("dengeli", GraphicsQuality.Level.Dengeli),
        ("yuksek", GraphicsQuality.Level.Yuksek),
    };

    const string OlcumCsvBaslik =
        "kademe,bolge,nokta,harita_x,harita_z,yon,kaydirildi,kare_sayisi,ort_fps,en_dusuk_fps,yuzde1_dusuk_fps," +
        "ort_kare_ms,en_uzun_kare_ms,cizim_cagrisi,ucgen,nesne,cozunurluk,olcek_3d,fps_siniri,goruntu,buyutme,golge_cizim,golge_ucgen";

    static string Inv(double v, string f = "0.##") => v.ToString(f, CultureInfo.InvariantCulture);

    static List<OlcumBolgesi> OlcumNoktalariniOku(string path)
    {
        if (!FileAccess.FileExists(path)) throw new Exception("nokta dosyası yok: " + path);
        var j = Json.ParseString(FileAccess.GetFileAsString(path));
        if (j.VariantType != Variant.Type.Dictionary) throw new Exception("nokta dosyası okunamadı: " + path);
        var root = j.AsGodotDictionary();
        var list = new List<OlcumBolgesi>();
        foreach (var bv in root["bolgeler"].AsGodotArray())
        {
            var b = bv.AsGodotDictionary();
            var bolge = new OlcumBolgesi
            {
                Kod = b["kod"].AsString(),
                Ad = b.TryGetValue("ad", out var ad) ? ad.AsString() : b["kod"].AsString(),
                Harita = b["harita"].AsInt32(),
            };
            foreach (var nv in b["noktalar"].AsGodotArray())
            {
                var n = nv.AsGodotDictionary();
                bolge.Noktalar.Add(new OlcumNoktasi
                {
                    Ad = n["ad"].AsString(),
                    X = (float)n["x"].AsDouble(),
                    Z = (float)n["z"].AsDouble(),
                    Yon = n.TryGetValue("yon", out var y) ? (float)y.AsDouble() : 0f,
                });
            }
            list.Add(bolge);
        }
        return list;
    }

    /// Nokta yürünemeyen yere düştüyse: 2 m adımlı halkalarda, her halkada 0°'den (doğu) başlayıp 15°'lik adımlarla
    /// aranan ilk yürünebilir yer. Aynı arazide hep aynı sonucu verir.
    static (float x, float z, bool moved) YurunebilireKaydir(TerrainMap t, float x, float z)
    {
        if (t == null || t.WalkableLocal(x, z)) return (x, z, false);
        for (int r = 2; r <= 200; r += 2)
            for (int a = 0; a < 360; a += 15)
            {
                float rad = Mathf.DegToRad(a);
                float px = x + r * Mathf.Cos(rad), pz = z + r * Mathf.Sin(rad);
                if (px < 0 || pz < 0 || px > t.Size || pz > t.Size) continue;
                if (t.WalkableLocal(px, pz)) return (px, pz, true);
            }
        return (x, z, false);
    }

    /// Kademenin kopyası, "Alan=değer" yazılanlar değişmiş; gizle=Tür o türden düğümleri gizler (gizli listesine ekler).
    GraphicsQuality.Profil ProfilFarki(GraphicsQuality.Profil asil, string[] fark, List<Node3D> gizli)
    {
        var p = asil.Kopya();
        foreach (var f in fark)
        {
            var (ad, deger) = (f[..f.IndexOf('=')], f[(f.IndexOf('=') + 1)..]);
            if (ad == "gizle")
            {
                foreach (var n in GetTree().Root.FindChildren("*", "Node3D", true, false))
                    if (n is Node3D n3 && n3.Visible && n.GetType().Name == deger) { n3.Visible = false; gizli.Add(n3); }
                continue;
            }
            var alan = typeof(GraphicsQuality.Profil).GetField(ad) ?? throw new Exception("--dene: bilinmeyen alan " + ad);
            alan.SetValue(p, Convert.ChangeType(deger, alan.FieldType, CultureInfo.InvariantCulture));
        }
        return p;
    }

    async Task VisualBenchmark(GameUI ui)
    {
        // ---- seçenekler
        var args = OS.GetCmdlineUserArgs();
        string Arg(string key) => args.FirstOrDefault(a => a.StartsWith(key))?.Substring(key.Length);
        string noktaYolu = Arg("--noktalar=")
            ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tools", "gorsel-olcum", "noktalar.json"));
        var kademeler = OlcumKademeleri.ToList();
        if (Arg("--kademe=") is { } ks)
        {
            var istek = ks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var k in istek)
                if (!OlcumKademeleri.Any(x => x.kod == k)) throw new Exception($"bilinmeyen kademe: {k} (pil, dengeli, yuksek)");
            kademeler = OlcumKademeleri.Where(x => istek.Contains(x.kod)).ToList();
        }
        var bolgeler = OlcumNoktalariniOku(noktaYolu);
        if (Arg("--bolge=") is { } bs)
        {
            var istek = bs.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var k in istek)
                if (!bolgeler.Any(b => b.Kod == k))
                    throw new Exception($"bilinmeyen bölge: {k} ({string.Join(", ", bolgeler.Select(b => b.Kod))})");
            bolgeler = bolgeler.Where(b => istek.Contains(b.Kod)).ToList();
        }
        // --dene: kademenin kendisi + üstüne yazılmış her hali ayrı satır.
        var kosular = new List<(string kod, GraphicsQuality.Level lv, string[] fark)>();
        foreach (var (kod, lv) in kademeler)
        {
            kosular.Add((kod, lv, Array.Empty<string>()));
            foreach (var d in (Arg("--dene=") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
                kosular.Add(($"{kod}-{d[..d.IndexOf(':')]}", lv, d[(d.IndexOf(':') + 1)..].Split('+')));
        }
        // --anlar: saat[:hava]; yazılmazsa denemenin sabit saati (öğlen, açık hava).
        var anlar = (Arg("--anlar=") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).DefaultIfEmpty("").ToList();
        double sure = 10;
        if (Arg("--sure=") is { } ss && !double.TryParse(ss, NumberStyles.Float, CultureInfo.InvariantCulture, out sure))
            throw new Exception("--sure sayı olmalı: " + ss);
        // Varsayılan 15 m / 45°: eski ölçümlerle karşılaştırılabilsin. --kamera=arka oyunun varsayılan alçak duruşu.
        bool arka = Arg("--kamera=") == "arka";
        float kamUzak = arka ? CameraRig.ArkaUzaklik : 15f, kamEgim = arka ? CameraRig.ArkaEgim : CameraRig.YuksekEgim;
        bool kilitsiz = args.Contains("--kilitsiz");
        GD.Print($"[OLCUM] noktalar: {noktaYolu}; kademe: {string.Join(",", kademeler.Select(k => k.kod))}; " +
            $"bölge: {string.Join(",", bolgeler.Select(b => b.Kod))}; süre {sure} sn; kilitsiz {kilitsiz}");

        string outAbs = ProjectSettings.GlobalizePath(_out);
        string csvPath = System.IO.Path.Combine(outAbs, "olcum.csv");
        var satirlar = new StringBuilder(OlcumCsvBaslik + "\n");
        System.IO.File.WriteAllText(csvPath, satirlar.ToString(), new UTF8Encoding(false));

        // ---- haritaların kurulmasını bekle (WorldBuilder: "Harita<id>" düğümü; arazi hesabı bitmiş olmalı)
        var maps = new Dictionary<int, Mmo.Net.Proto.MapDef>();
        for (int i = 0; i < 600 && !GameDB.Ready; i++) await Wait(0.1);
        foreach (var b in bolgeler)
        {
            var m = GameDB.Maps.FirstOrDefault(x => x.Id == b.Harita)
                ?? throw new Exception($"{b.Kod}: sunucuda {b.Harita} numaralı harita yok");
            maps[b.Harita] = m;
        }
        var root = GetTree().Root;
        bool Kuruldu(int id) => root.FindChild("Harita" + id, true, false) != null
            && (maps[id].Terrain == null || Terrain.ForMap(id)?.Ready == true);
        double bekle = 0;
        while (!maps.Keys.All(Kuruldu))
        {
            if (bekle > 300) throw new Exception("haritalar 300 sn'de kurulmadı: " +
                string.Join(",", maps.Keys.Where(id => !Kuruldu(id))));
            await Wait(0.5);
            bekle += 0.5;
        }
        GD.Print($"[OLCUM] haritalar kuruldu ({bekle:0.0} sn)");
        await Wait(2.0);

        // ---- eski durumu sakla, sahneyi hazırla
        var cam = CameraRig.Instance ?? throw new Exception("kamera yok");
        var oldTarget = cam.Target;
        float oldDist = cam.Distance, oldPitch = cam.Pitch, oldYaw = cam.Yaw;
        var oldVsync = DisplayServer.WindowGetVsyncMode();
        var gizlenen = new List<Node>();
        void Gizle(Node n)
        {
            if (n is CanvasLayer cl && cl.Visible) { cl.Visible = false; gizlenen.Add(cl); }
            else if (n is Node3D n3 && n3.Visible) { n3.Visible = false; gizlenen.Add(n3); }
        }
        void HepsiniGizle()
        {
            bool arayuz = args.Contains("--arayuz");
            if (ui != null && !arayuz) Gizle(ui);
            if (LocalPlayer.Instance != null) Gizle(LocalPlayer.Instance);
            if (WorldView.Instance != null) Gizle(WorldView.Instance);   // oyuncular, canavarlar, NPC'ler, sandıklar
            // Keskinleştirme (GraphicsQuality.OlcekUygula) arayüz değil, 3B görüntünün parçası: ölçülür.
            foreach (var n in root.GetChildren()) if (!arayuz && n is CanvasLayer && n.Name != "Keskinlestirme") Gizle(n);
        }
        var asil = (GraphicsQuality.Profil[])GraphicsQuality.Profiller.Clone();
        var farkGizli = new List<Node3D>();
        var isaret = new Node3D { Name = "OlcumIsaretci" };
        root.AddChild(isaret);

        try
        {
            HepsiniGizle();
            cam.Target = isaret;
            int toplam = kosular.Count * bolgeler.Sum(b => b.Noktalar.Count), sira = 0;
            toplam *= anlar.Count;
            foreach (var (kod, lv, fark) in kosular)
            {
                foreach (var n in farkGizli) if (IsInstanceValid(n)) n.Visible = true;
                farkGizli.Clear();
                GraphicsQuality.Profiller[(int)lv] = ProfilFarki(asil[(int)lv], fark, farkGizli);
                GraphicsQuality.Apply(lv);   // ayar dosyasına yazmaz
                if (kilitsiz)
                {
                    Engine.MaxFps = 0;
                    DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                }
                await Wait(1.0);
                foreach (var b in bolgeler)
                {
                    var m = maps[b.Harita];
                    var terrain = Terrain.ForMap(b.Harita);
                    foreach (var (p, an) in b.Noktalar.SelectMany(p => anlar.Select(an => (p, an))))
                    {
                        sira++;
                        if (an != "") AnSabitle(an);
                        var (lx, lz, kaydi) = YurunebilireKaydir(terrain, p.X, p.Z);
                        if (kaydi)
                            GD.Print($"[OLCUM] kaydırıldı: {b.Kod}/{p.Ad} ({p.X:0},{p.Z:0}) yürünemez → ({lx:0.#},{lz:0.#})");
                        float wx = m.Min.X + lx, wz = lz;
                        StilOrtam.SabitBolge = StilOrtam.Anahtar(b.Harita, wx, wz, lz);
                        StilOrtam.Instance?.Gec(StilOrtam.SabitBolge, true);
                        isaret.GlobalPosition = new Vector3(wx, WorldBuilder.GroundHeight(wx, wz), wz);
                        cam.Distance = kamUzak;
                        cam.Pitch = kamEgim;
                        cam.SnapBehind(Mathf.DegToRad(p.Yon - 180f));   // Yaw = yon
                        HepsiniGizle();   // arada doğan/görünür olan bir şey kalmasın
                        await Wait(2.0);  // dokular ve uzak parçalar otursun

                        string ad = $"{kod}_{b.Kod}_{p.Ad}" + (an == "" ? "" : "_" + an.Replace(':', '_'));
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        var img = GetViewport().GetTexture().GetImage();
                        img.SavePng(System.IO.Path.Combine(outAbs, ad + ".png"));
                        await Wait(0.5);  // görüntü kaydetmenin takılması ölçüme girmesin

                        // Kare kare ölç.
                        var kare = new List<double>();
                        double cizim = 0, ucgen = 0, nesne = 0, gCizim = 0, gUcgen = 0;
                        ulong t0 = Time.GetTicksUsec(), son = t0;
                        while ((son - t0) / 1e6 < sure)
                        {
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                            ulong now = Time.GetTicksUsec();
                            kare.Add((now - son) / 1000.0);
                            son = now;
                            cizim += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                            ucgen += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
                            nesne += Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame);
                            // Bunların içindeki güneş gölgesinin payı.
                            gCizim += RenderingServer.ViewportGetRenderInfo(root.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
                            gUcgen += RenderingServer.ViewportGetRenderInfo(root.GetViewportRid(), RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
                        }
                        int n = kare.Count;
                        double ortMs = kare.Average(), maxMs = kare.Max();
                        var sirali = kare.OrderByDescending(x => x).ToList();
                        int yuzde1 = Math.Max(1, n / 100);
                        double yuzde1Ms = sirali.Take(yuzde1).Average();
                        var cs = DisplayServer.WindowGetSize();   // gerçek piksel (3D bunun olcek_3d katıyla çizilir)
                        string satir = string.Join(",", kod, b.Kod, p.Ad, Inv(lx, "0.#"), Inv(lz, "0.#"), Inv(p.Yon, "0.#"),
                            kaydi ? "1" : "0", n.ToString(CultureInfo.InvariantCulture),
                            Inv(1000.0 / ortMs, "0.0"), Inv(1000.0 / maxMs, "0.0"), Inv(1000.0 / yuzde1Ms, "0.0"),
                            Inv(ortMs, "0.00"), Inv(maxMs, "0.00"),
                            Inv(cizim / n, "0"), Inv(ucgen / n, "0"), Inv(nesne / n, "0"),
                            $"{cs.X}x{cs.Y}", Inv(root.Scaling3DScale, "0.##"), Engine.MaxFps.ToString(CultureInfo.InvariantCulture),
                            ad + ".png",
                            root.Scaling3DMode.ToString().ToLowerInvariant() + (GraphicsQuality.KeskinlestirmeAcik ? "+keskin" : ""),
                            Inv(gCizim / n, "0"), Inv(gUcgen / n, "0"));
                        satirlar.Append(satir).Append('\n');
                        // Her noktadan sonra yaz: yarıda kesilirse eldekiler kaybolmasın.
                        System.IO.File.WriteAllText(csvPath, satirlar.ToString(), new UTF8Encoding(false));
                        GD.Print($"[OLCUM] {sira}/{toplam} {ad}: {1000.0 / ortMs:0.0} FPS (en düşük {1000.0 / maxMs:0.0}, %1 {1000.0 / yuzde1Ms:0.0}), " +
                            $"{cizim / n:0} çizim, {ucgen / n:0} üçgen, {nesne / n:0} nesne; gölge {gCizim / n:0} çizim, {gUcgen / n:0} üçgen");
                    }
                }
            }
            GD.Print($"[OLCUM] bitti: {csvPath}");
        }
        finally
        {
            // Her şey eski haline: kamera, görünürlük, palet, oyuncunun kalite ayarı, dikey eşitleme.
            StilOrtam.SabitBolge = null;
            cam.Target = oldTarget;
            cam.Distance = oldDist;
            cam.Pitch = oldPitch;
            cam.Yaw = oldYaw;
            foreach (var n in gizlenen)
                if (IsInstanceValid(n))
                {
                    if (n is CanvasLayer cl) cl.Visible = true;
                    else if (n is Node3D n3) n3.Visible = true;
                }
            isaret.QueueFree();
            foreach (var n in farkGizli) if (IsInstanceValid(n)) n.Visible = true;
            asil.CopyTo(GraphicsQuality.Profiller, 0);
            GraphicsQuality.Apply();
            DisplayServer.WindowSetVsyncMode(oldVsync);
        }
    }
}
