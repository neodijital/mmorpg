// Diğer varlıkların hareket akıcılığı ölçümü (DevAutomation): --oto-test --akicilik
//   Oyuna girer, görüş alanındaki yürüyen oyuncu ve canavarların çizilen konumunu her karede kaydeder (--sure=sn,
//   varsayılan 30). Her varlık için kare başına hızı (yatay) alır; yürüdüğü karelerde:
//     oynaklık  = ardışık iki kare hızı farkının ortalaması / ortanca hız (düz yürüyüşte 0'a yakın olmalı)
//     sıçrama   = hızı ortancanın 2,5 katını aşan kare oranı
//     takılma   = yürürken hızı ortancanın %25'inin altına düşen kare oranı
//   Ölçerken 3B çizim kapanır (--cizimli ile açık kalır), FPS sınırı 60.
//   Sonuç: <cikti>/akicilik.csv (varlık başına) ve [OTO-TEST] akicilik özeti.
// Ağ taklidi (her oto-testte geçerli): --ag-gecikme=ms --ag-oynama=ms --ag-kayip=yüzde (GameClient.AgTaklidi).
// Karşılaştırma: --eski-yumusatma (0.101.0'daki üstel yumuşatma), --ara-gecikme=ms (çizim gecikmesi, varsayılan 200).
// Sunucu ve yürüyen botlar gerekir: bot -n 6 -spread 15 -fight=false (canavarlar da kendiliğinden dolaşır).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    /// Ağ taklidi ve çizim seçenekleri: oto-testin en başında okunur.
    static void AgSecenekleri()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--ag-gecikme=") && int.TryParse(a.Substring(13), out int g)) AgTaklidi.GecikmeMs = g;
            else if (a.StartsWith("--ag-oynama=") && int.TryParse(a.Substring(12), out int o)) AgTaklidi.OynamaMs = o;
            else if (a.StartsWith("--ag-kayip=") && float.TryParse(a.Substring(11), NumberStyles.Float, CultureInfo.InvariantCulture, out float k))
                AgTaklidi.KayipYuzde = k;
            else if (a.StartsWith("--ara-gecikme=") && float.TryParse(a.Substring(14), NumberStyles.Float, CultureInfo.InvariantCulture, out float ms))
                AgSaati.AraGecikmeMs = ms;
            else if (a == "--eski-yumusatma") AgSaati.EskiYumusatma = true;
        }
        if (AgTaklidi.Acik || AgSaati.EskiYumusatma)
            GD.Print($"[OTO-TEST] ag: gecikme {AgTaklidi.GecikmeMs} ms, oynama {AgTaklidi.OynamaMs} ms, kayip %{AgTaklidi.KayipYuzde}, " +
                     $"cizim {(AgSaati.EskiYumusatma ? "eski yumusatma" : $"tampon {AgSaati.AraGecikmeMs} ms")}");
    }

    sealed class AkisKaydi
    {
        public string Ad;
        public readonly List<float> Hiz = new();
        public readonly List<bool> Yuruyor = new();
        public Vector3 Son;
        public bool Var;
    }

    /// Arayüzün çizim çağrıları: her parça sırayla gizlenir, fark yazılır.
    async Task ArayuzDokumu()
    {
        var vp = GetTree().Root.GetViewportRid();
        async Task<long> Cagri()
        {
            for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return (long)RenderingServer.ViewportGetRenderInfo(vp, RenderingServer.ViewportRenderInfoType.Canvas, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
        }
        GD.Print($"[DÖKÜM] arayüz toplam {await Cagri()} çağrı");
        async Task Gez(Node n, string yol, int derin)
        {
            foreach (var c in n.GetChildren())
            {
                if (c is not CanvasItem { Visible: true } ci) continue;
                long once = await Cagri();
                ci.Visible = false;
                long fark = once - await Cagri();
                ci.Visible = true;
                if (fark < 8) continue;
                GD.Print($"[DÖKÜM] {yol}/{c.Name} ({c.GetType().Name}): {fark} çağrı");
                if (derin < 3) await Gez(c, yol + "/" + c.Name, derin + 1);
            }
        }
        await Gez(GameUI.Instance, "UI", 0);
    }

    /// Kameranın gördüğü düğümler türüne göre: kaç düğüm, kaç yüzey (çizim çağrısı), en ayrıntılı halinde kaç üçgen.
    void CizimDokumu()
    {
        var cam = GetViewport().GetCamera3D();
        var toplam = new Dictionary<string, (int dugum, int yuzey, long ucgen)>();
        void Gez(Node n, string sahip)
        {
            if (n is Node3D g && !g.Visible) return;
            if (n is RemoteEntity re) sahip = re.Kind.ToString();
            else if (n is LocalPlayer) sahip = "Kendi";
            else if (sahip == "" && n.GetParent()?.Name.ToString().StartsWith("Harita") == true) sahip = n.Name;
            if (n is GeometryInstance3D gi)
            {
                var kutu = gi.GlobalTransform * gi.GetAabb();
                float uzak = cam.GlobalPosition.DistanceTo(kutu.GetCenter());
                bool gorunur = gi.VisibilityRangeEnd <= 0 || uzak <= gi.VisibilityRangeEnd;
                foreach (var d in cam.GetFrustum()) if (d.IsPointOver(kutu.GetSupport(-d.Normal))) { gorunur = false; break; }
                if (gorunur)
                {
                    Mesh m = gi is MeshInstance3D mi ? mi.Mesh : gi is MultiMeshInstance3D mm ? mm.Multimesh?.Mesh : null;
                    long uc = 0;
                    int adet = gi is MultiMeshInstance3D m2 ? (m2.Multimesh?.VisibleInstanceCount is int v and >= 0 ? v : m2.Multimesh?.InstanceCount ?? 0) : 1;
                    for (int s = 0; s < (m?.GetSurfaceCount() ?? 0); s++) if (m is ArrayMesh am) uc += am.SurfaceGetArrayIndexLen(s) / 3;
                    string ad = $"{sahip}/{gi.GetType().Name}{(gi is MeshInstance3D && sahip is "Player" or "Kendi" ? ":" + gi.Name : "")}";
                    toplam.TryGetValue(ad, out var t);
                    toplam[ad] = (t.dugum + 1, t.yuzey + Math.Max(1, m?.GetSurfaceCount() ?? 1), t.ucgen + uc * adet);
                }
            }
            foreach (var c in n.GetChildren()) Gez(c, sahip);
        }
        Gez(GetTree().Root, "");
        foreach (var (ad, t) in toplam.OrderByDescending(x => x.Value.yuzey).Take(45))
            GD.Print($"[DÖKÜM] {ad}: {t.dugum} düğüm, {t.yuzey} yüzey, {t.ucgen} üçgen");
    }

    async Task AkicilikTest()
    {
        double sure = 30;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--sure=") && double.TryParse(a.Substring(7), NumberStyles.Float, CultureInfo.InvariantCulture, out double s)) sure = s;
        for (int i = 0; i < 1800 && !WorldBuilder.TumuKuruldu; i++) await Wait(0.1);
        await Wait(3.0);
        // Bulutta yazılımsal çizim 2 fps veriyor: ölçüm yalnız düğüm konumlarına baktığı için 3B çizimi kapatılır,
        // kare hızı telefondakine yaklaşır (kareler arası konum değişimi ölçülür, görüntü değil).
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--cizimli") < 0) GetTree().Root.Disable3D = true;
        Engine.MaxFps = 60;
        var w = WorldView.Instance ?? throw new Exception("WorldView yok");
        var kayit = new Dictionary<uint, AkisKaydi>();
        var lp = LocalPlayer.Instance;
        double basla = Time.GetTicksUsec() / 1e6, onceki = basla;
        int kare = 0;
        while (Time.GetTicksUsec() / 1e6 - basla < sure)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double simdi = Time.GetTicksUsec() / 1e6;
            float dt = (float)(simdi - onceki);
            onceki = simdi;
            kare++;
            if (dt <= 0) continue;
            foreach (var e in w.Entities)
            {
                if (!GodotObject.IsInstanceValid(e) || e.Dead) continue;
                if (e.Kind != EntityKind.Player && e.Kind != EntityKind.Monster) continue;
                if (lp != null && e.GlobalPosition.DistanceTo(lp.GlobalPosition) > 60) continue;
                if (!kayit.TryGetValue(e.EntityId, out var k)) kayit[e.EntityId] = k = new AkisKaydi { Ad = e.DisplayName };
                var p = e.GlobalPosition;
                p.Y = 0;
                if (k.Var)
                {
                    k.Hiz.Add(p.DistanceTo(k.Son) / dt);
                    k.Yuruyor.Add(e.Moving);
                }
                k.Son = p;
                k.Var = true;
            }
        }
        double fps = kare / sure;

        var csv = new StringBuilder("varlik,kare,yuruyen_kare,ortanca_hiz,oynaklik,sicrama_orani,takilma_orani\n");
        double topOyn = 0, topSic = 0, topTak = 0;
        int n = 0;
        foreach (var (id, k) in kayit)
        {
            var yur = new List<float>();
            var fark = new List<float>();
            for (int i = 0; i < k.Hiz.Count; i++)
            {
                if (!k.Yuruyor[i]) continue;
                yur.Add(k.Hiz[i]);
                if (i > 0 && k.Yuruyor[i - 1]) fark.Add(Mathf.Abs(k.Hiz[i] - k.Hiz[i - 1]));
            }
            if (yur.Count < 20) continue;   // az yürüyeni sayma
            var sirali = yur.OrderBy(x => x).ToList();
            float ort = sirali[sirali.Count / 2];
            if (ort < 0.3f) continue;
            double oyn = fark.Count > 0 ? fark.Average() / ort : 0;
            double sic = yur.Count(x => x > 2.5f * ort) / (double)yur.Count;
            double tak = yur.Count(x => x < 0.25f * ort) / (double)yur.Count;
            csv.Append(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3:F2},{4:F3},{5:F3},{6:F3}\n",
                k.Ad.Replace(',', ' '), k.Hiz.Count, yur.Count, ort, oyn, sic, tak));
            topOyn += oyn; topSic += sic; topTak += tak; n++;
        }
        var yol = _out.TrimEnd('/') + "/akicilik.csv";
        using (var f = FileAccess.Open(yol, FileAccess.ModeFlags.Write)) f?.StoreString(csv.ToString());
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--dokum") >= 0) { await Shot("arayuz"); CizimDokumu(); await ArayuzDokumu(); }
        if (n == 0) throw new Exception("yürüyen varlık bulunamadı (botlar -fight=false ile çalışıyor mu?)");
        GD.Print(string.Format(CultureInfo.InvariantCulture,
            "[OTO-TEST] akicilik: {0} varlik, {1:F1} fps, oynaklik {2:F3}, sicrama %{3:F2}, takilma %{4:F2} ({5})",
            n, fps, topOyn / n, 100 * topSic / n, 100 * topTak / n, yol));
    }
}
