// Haritaların telefona bindirdiği yük, Agora'ya göre (DevAutomation):
//   --oto-test --harita-yuku [--bolge=1,2,...] [--kademe=dengeli] [--atla=2] [--kare=0] [--yerler=harita:x:z:yon,...]
//   Her haritanın her yaratık yerinde gerçek oyun hali kurulur: oyuncu, zırhlı üç yoldaş ve çevredeki bütün yaratık
//   grupları; oyunun alçak kamerasıyla dört yöne bakılır. Yazılanlar: çizim çağrısı ve üçgen (hepsi, gölge, varlıkların payı).
//   Bu sayılar donanımdan bağımsızdır. --kare=N: ayrıca N karenin ortanca süresi (yalnız aynı makinede karşılaştırmak için).
//   --headless ile: çizim sayılmaz, --kare kadar karede ana iş parçacığının işlemci süresi (ms/kare) yazılır.
//   --telefon=1080: küçük pencerede çalışırken model ayrıntısı bu yükseklikteki ekranınki gibi seçilir (0: pencereninki).
//   --atla=N: N yerden biri; --yerler: yaratık yerleri yerine bu noktalar, tek yönde; --dokum: o noktada türlere göre döküm.
//   --gizle=önek,...: ayrıca adı ya da türü böyle başlayan düğümler yokken kare süresi (neyin pahalı olduğunu bulmak için).
//   Sonuç: <cikti>/harita_yuku.csv ve harita başına özet. Yerel sunucu gerekir.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    const float YukYaratikUzak = 48f;   // sunucunun gösterdiği alan: 32 m'lik kendi karesi ve çevresi

    async Task HaritaYukuTest(GameUI ui)
    {
        string Arg(string key) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(key))?[key.Length..];
        float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        var bolgeler = (Arg("--bolge=") ?? "1,2,3,4,6").Split(',').Select(int.Parse).ToList();
        string kademe = Arg("--kademe=") ?? "dengeli";
        var lv = OlcumKademeleri.First(k => k.kod == kademe).lv;
        int atla = int.Parse(Arg("--atla=") ?? "1"), kareler = int.Parse(Arg("--kare=") ?? "0");
        float telefon = F(Arg("--telefon=") ?? "0");
        var yerler = Arg("--yerler=")?.Split(',').Select(y => y.Split(':').Select(F).ToArray()).ToList();
        if (yerler != null) bolgeler = yerler.Select(y => (int)y[0]).Distinct().ToList();

        while (bolgeler.Any(id => !WorldBuilder.Kuruldu(id))) await Wait(0.5);
        await Wait(2);
        ui.Visible = false;
        LocalPlayer.Instance.Visible = false;
        WorldView.Instance.Visible = false;
        var root = GetTree().Root;
        foreach (var n in root.GetChildren()) if (n is CanvasLayer { Name: var ad } cl && ad != "Keskinlestirme") cl.Visible = false;
        float asilEsik = GraphicsQuality.Profiller[(int)lv].LodEsik;
        if (telefon > 0) GraphicsQuality.Profiller[(int)lv].LodEsik = asilEsik * DisplayServer.WindowGetSize().Y / telefon;
        GraphicsQuality.Apply(lv);
        Engine.MaxFps = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);

        var sahne = new Node3D { Name = "YukSahnesi" };
        root.AddChild(sahne);
        var isaret = new Node3D();
        root.AddChild(isaret);
        var cam = CameraRig.Instance;
        cam.Target = isaret;
        cam.Distance = CameraRig.ArkaUzaklik;
        cam.Pitch = CameraRig.ArkaEgim;

        bool cizimsiz = DisplayServer.GetName() == "headless";
        static double AnaIsMs() => long.Parse(System.IO.File.ReadAllText($"/proc/self/task/{System.Environment.ProcessId}/schedstat").Split(' ')[0]) / 1e6;
        async Task Ciz(int n)
        {
            for (int i = 0; i < n; i++)
                if (cizimsiz) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                else await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        double Bilgi(RenderingServer.ViewportRenderInfoType t, RenderingServer.ViewportRenderInfo b) => RenderingServer.ViewportGetRenderInfo(root.GetViewportRid(), t, b);
        (double cizim, double ucgen, double gCizim, double gUcgen) Oku()
        {
            double c = Bilgi(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            double u = Bilgi(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            double gc = Bilgi(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            double gu = Bilgi(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            return (c + gc, u + gu, gc, gu);
        }
        async Task<double> KareMs()
        {
            if (kareler <= 0) return 0;
            if (cizimsiz)
            {
                double b = AnaIsMs();
                await Ciz(kareler);
                return (AnaIsMs() - b) / kareler;
            }
            var l = new List<double>();
            ulong son = Time.GetTicksUsec();
            for (int i = 0; i < kareler; i++)
            {
                await Ciz(1);
                ulong t = Time.GetTicksUsec();
                l.Add((t - son) / 1000.0);
                son = t;
            }
            l.Sort();
            return l[l.Count / 2];
        }

        // Oyuncu ve üç yoldaş: dört sınıf, tam Mithril zırh.
        var yuvalar = new (EquipSlot slot, string tur)[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") };
        var giysi = yuvalar.Select(y => (y.slot, item: NetworkManager.Instance.Client.Data.Items.FirstOrDefault(i => i.Model == y.tur + "mithril"))).Where(x => x.item != null)
            .Select(x => new EquippedItem { Slot = x.slot, ItemId = x.item.Id }).ToList();
        var kisiler = new List<(CharacterView v, Vector2 yer)>();
        int sira = 0;
        foreach (var yer in new[] { new Vector2(0, 0), new Vector2(-1.8f, -1.6f), new Vector2(1.8f, -1.6f), new Vector2(0, -2.8f) })
        {
            var v = new CharacterView();
            sahne.AddChild(v);
            v.Setup((CharacterClass)(1 + sira++), Faction.First);
            v.SetGear(giysi);
            kisiler.Add((v, yer));
        }
        await Wait(5);   // giysiler arka planda hazırlanır

        string yol = ProjectSettings.GlobalizePath(_out).TrimEnd('/') + "/harita_yuku.csv";
        var csv = new StringBuilder("harita,ad,x,z,yon,yaratik,cizim,ucgen,golge_cizim,golge_ucgen,varlik_cizim,varlik_ucgen,kare_ms\n");
        var ozet = new List<(int harita, double cizim, double ucgen, double ms)>();
        var yaratiklar = new List<MonsterView>();
        foreach (int id in bolgeler)
        {
            var m = GameDB.Maps.First(x => x.Id == id);
            foreach (var n in root.FindChildren("Harita*", "Node3D", true, false))
                if (n.GetParent() is WorldBuilder && n is Node3D h) h.Visible = h.Name == "Harita" + id;
            var noktalar = yerler != null
                ? yerler.Where(y => (int)y[0] == id).Select(y => (x: m.Min.X + y[1], z: y[2], ad: "nokta", yon: y[3])).ToList()
                : m.Spawns.Where((_, i) => i % atla == 0).Select(s => (x: s.Center.X, z: s.Center.Z, ad: s.MonsterId, yon: -1f)).ToList();
            foreach (var (x, z, ad, yon) in noktalar)
            {
                StilOrtam.SabitBolge = StilOrtam.Anahtar(id, x, z, z);
                StilOrtam.Instance?.Gec(StilOrtam.SabitBolge, true);
                isaret.GlobalPosition = new Vector3(x, WorldBuilder.GroundHeight(x, z), z);
                foreach (var y in yaratiklar) y.Free();
                yaratiklar.Clear();
                foreach (var s in m.Spawns)
                {
                    var def = GameDB.Monster(s.MonsterId);
                    if (def == null || new Vector2(s.Center.X - x, s.Center.Z - z).Length() > YukYaratikUzak + s.Radius) continue;
                    for (int i = 0; i < s.Count; i++)
                    {
                        float a = 1f + i * 2.4f, r = Mathf.Max(2.5f, s.Radius * 0.8f) * Mathf.Sqrt((i + 0.5f) / s.Count);
                        float px = s.Center.X + Mathf.Cos(a) * r, pz = s.Center.Z + Mathf.Sin(a) * r;
                        if (new Vector2(px - x, pz - z).Length() > YukYaratikUzak) continue;
                        var v = new MonsterView();
                        sahne.AddChild(v);
                        v.Setup(def);
                        v.GlobalPosition = new Vector3(px, WorldBuilder.GroundHeight(px, pz), pz);
                        yaratiklar.Add(v);
                    }
                }
                await Wait(1.0);   // çimen parçaları arka planda dolar
                foreach (float yaw in yon >= 0 ? new[] { yon } : new[] { 0f, 90f, 180f, 270f })
                {
                    float bak = Mathf.DegToRad(yaw - 180f);   // karakterin baktığı yön; kamera arkasında
                    foreach (var (v, k) in kisiler)
                    {
                        var p = new Vector3(k.X, 0, k.Y).Rotated(Vector3.Up, bak) + isaret.GlobalPosition;
                        p.Y = WorldBuilder.GroundHeight(p.X, p.Z);
                        v.GlobalPosition = p;
                        v.Rotation = new Vector3(0, bak, 0);
                    }
                    cam.SnapBehind(bak);
                    await Ciz(3);
                    var t = Oku();
                    double ms = await KareMs();
                    if (yerler != null)
                    {
                        await Shot($"yuk_{id}_{x - m.Min.X:0}_{z:0}");
                        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--dokum") >= 0) CizimDokumu();
                    }
                    // --gizle=Meshy_,Cimen: adı ya da türü böyle başlayan düğümler gizlenince kare süresi kaça iner.
                    foreach (var on in (Arg("--gizle=") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var gizli = root.FindChildren("*", "Node3D", true, false).OfType<Node3D>()
                            .Where(g => g.Visible && (g.Name.ToString().StartsWith(on) || g.GetType().Name == on)).ToList();
                        foreach (var g in gizli) g.Visible = false;
                        await Ciz(2);
                        GD.Print($"[YÜK] {id} ({x - m.Min.X:0},{z:0}) yön {yaw:0}: {on} yokken {await KareMs():0} ms (hepsi {ms:0} ms), {gizli.Count} düğüm");
                        foreach (var g in gizli) g.Visible = true;
                    }
                    sahne.Visible = false;
                    await Ciz(2);
                    var b = Oku();
                    sahne.Visible = true;
                    ozet.Add((id, t.cizim, t.ucgen, ms));
                    csv.Append(string.Join(",", id, ad, Inv(x - m.Min.X, "0"), Inv(z, "0"), Inv(yaw, "0"), yaratiklar.Count, Inv(t.cizim), Inv(t.ucgen),
                        Inv(t.gCizim), Inv(t.gUcgen), Inv(t.cizim - b.cizim), Inv(t.ucgen - b.ucgen), Inv(ms))).Append('\n');
                }
                System.IO.File.WriteAllText(yol, csv.ToString(), new UTF8Encoding(false));
            }
            double Orta(IEnumerable<double> d, double q) { var l = d.OrderBy(v => v).ToList(); return l[(int)((l.Count - 1) * q)]; }
            var k2 = ozet.Where(o => o.harita == id).ToList();
            GD.Print($"[YÜK] {m.Name}: {k2.Count} bakış; çizim ortanca {Orta(k2.Select(o => o.cizim), 0.5):0}, ağır %5 {Orta(k2.Select(o => o.cizim), 0.95):0}; " +
                     $"üçgen (bin) {Orta(k2.Select(o => o.ucgen), 0.5) / 1000:0}, ağır %5 {Orta(k2.Select(o => o.ucgen), 0.95) / 1000:0}; kare {Orta(k2.Select(o => o.ms), 0.5):0.0} ms");
        }
        GraphicsQuality.Profiller[(int)lv].LodEsik = asilEsik;
        StilOrtam.SabitBolge = null;
    }
}
