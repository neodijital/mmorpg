// Yürüyüş katmanı denemesi (DevAutomation): --oto-test --hareket (sunucusuz, --fixed-fps 60 ile çalıştır)
//   Eğimli zeminde duruş, yürüyüş, koşu, dönüş, kalkış ve duruş (AyakZemin). Ayakların yere gömülmesi ve havada kalması
//   katman kapalıyken ve açıkken ölçülür. --sinif-kodu=0..3: sınıf, --elf: elf modeli.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task HareketTest()
    {
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var sinif = CharacterClass.ClassWarrior;
        var irk = Faction.First;
        string bolum = "";   // boş: hepsi; 1 duruş, 2 yürüyüş ve koşu, 3 dönüş, kalkış, ölüm (ayrı ayrı aynı anda çalıştırılabilir)
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--sinif-kodu=")) sinif = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest }[int.Parse(a["--sinif-kodu=".Length..])];
            if (a.StartsWith("--bolum=")) bolum = a["--bolum=".Length..];
            if (a == "--elf") irk = Faction.Second;
        }
        // Zemin: x boyunca 20 derecelik yamaç, üstünde hafif dalga.
        const float Taban = 400f;
        static float H(float x, float z) => Taban + 0.364f * x + 0.12f * Mathf.Sin(x * 1.1f) * Mathf.Cos(z * 0.9f);
        AyakZemin.DevZemin = H;
        var sahne = new Node3D { Name = "Vitrin" };
        GetTree().Root.AddChild(sahne);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float A = 0.25f;
        for (float x = -20; x < 20; x += A)
            for (float z = -20; z < 20; z += A)
                foreach (var (dx, dz) in new[] { (0f, 0f), (A, 0f), (A, A), (0f, 0f), (A, A), (0f, A) })
                {
                    st.SetColor(((int)Mathf.Floor(x + 100) + (int)Mathf.Floor(z + 100)) % 2 == 0 ? new Color(0.10f, 0.13f, 0.06f) : new Color(0.15f, 0.18f, 0.09f));
                    st.AddVertex(new Vector3(x + dx, H(x + dx, z + dz), z + dz));
                }
        st.GenerateNormals();
        sahne.AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true } });
        var cam = new Camera3D { Fov = 36 };
        sahne.AddChild(cam);
        cam.MakeCurrent();

        var v = new CharacterView { Name = "hareket", Yuruyus = CharacterView.YuruyusTuru.Kendi };
        sahne.AddChild(v);
        v.Setup(sinif, irk);
        var sk = (Skeleton3D)v.FindChildren("*", "Skeleton3D", true, false)[0];
        int[] ayak = { sk.FindBone("LeftFoot"), sk.FindBone("RightFoot") };
        int[] uyluk = { sk.FindBone("LeftUpLeg"), sk.FindBone("RightUpLeg") };
        int[] parmak = { sk.FindBone("LeftToeBase"), sk.FindBone("RightToeBase") };
        float bilek = sk.GetBoneGlobalRest(ayak[0]).Origin.Y, parmakY = sk.GetBoneGlobalRest(parmak[0]).Origin.Y;
        int hata = 0;
        void Bak(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "tamam" : "HATA")}: {ne}");
            if (!ok) hata++;
        }
        // Kare sonunda, iskelet katmanları uygulanınca iki ayağın yerle farkı (+ havada, - gömülü).
        var olcum = new List<float>();
        float oncekiKalca = 0, enSicrama = 0;
        bool olc = false;
        float govde = 0;   // yalnız katman sırasında okunur; sonrasında iskelet klipteki poza döner
        int kalca = sk.FindBone("Hips");
        sk.SkeletonUpdated += () =>
        {
            for (int i = 0; i < 2; i++)
            {
                var p = sk.GlobalTransform * sk.GetBoneGlobalPose(ayak[i]).Origin;
                var q = sk.GlobalTransform * sk.GetBoneGlobalPose(parmak[i]).Origin;
                if (olc) olcum.Add(Mathf.Min(p.Y - H(p.X, p.Z) - bilek, q.Y - H(q.X, q.Z) - parmakY));
            }
            var sol = sk.GlobalTransform * sk.GetBoneGlobalPose(uyluk[0]).Origin - sk.GlobalTransform * sk.GetBoneGlobalPose(uyluk[1]).Origin;
            govde = Mathf.Atan2(-sol.Z, sol.X);
            float k = sk.GetBonePosePosition(kalca).Y;
            if (olc) enSicrama = Mathf.Max(enSicrama, Mathf.Abs(k - oncekiKalca));
            oncekiKalca = k;
        };
        Vector3 yuru = Vector3.Zero;
        float yon = 0, camAci = 60f;
        async Task Kare(int n)
        {
            for (int i = 0; i < n; i++)
            {
                var p = v.Position + yuru / 60f;
                v.Position = new Vector3(p.X, H(p.X, p.Z), p.Z);
                if (yuru.LengthSquared() > 0.01f) yon = Mathf.Atan2(yuru.X, yuru.Z);
                v.Rotation = new Vector3(0, Mathf.LerpAngle(v.Rotation.Y, yon, 1f - Mathf.Exp(-20f / 60f)), 0);
                var b = new Vector3(Mathf.Sin(Mathf.DegToRad(camAci)), 0.12f, Mathf.Cos(Mathf.DegToRad(camAci))) * 4.6f;
                cam.Position = v.Position + b + Vector3.Up * 0.6f;
                cam.LookAt(v.Position + Vector3.Up * 0.75f);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        async Task<(float gomulu, float havada)> Olc(int n)
        {
            olcum.Clear(); enSicrama = 0; olc = true;
            await Kare(n);
            olc = false;
            float alt = 0, ust = 0;
            foreach (float f in olcum) { alt = Mathf.Min(alt, f); ust = Mathf.Max(ust, f); }
            return (-alt, ust);
        }
        await Kare(10);
        // 1) Duruş: dört yöne bakarak. Bir ayak havada, öbürü gömülü kalmamalı.
        float kapali = 0, acik = 0;
        if (bolum is "" or "1") for (int i = 0; i < 4; i++)
        {
            yon = i * Mathf.Pi / 2f;
            foreach (bool kap in new[] { true, false })
            {
                AyakZemin.DevKapali = kap;
                camAci = 0f;
                await Kare(60);
                var (g, h) = await Olc(20);
                if (kap) kapali = Mathf.Max(kapali, Mathf.Max(g, h)); else acik = Mathf.Max(acik, Mathf.Max(g, h));
                if (i < 2) await Shot($"durus_{i}_{(kap ? "once" : "sonra")}");
            }
        }
        if (bolum is "" or "1") Bak(acik < 0.06f && acik < kapali * 0.6f, $"duruşta ayak-yer farkı en çok {kapali * 100:0} cm → {acik * 100:0} cm");
        // 2) Yürüyüş ve koşu: yamaç yukarı, aşağı ve yanlamasına en çok gömülme.
        if (bolum is "" or "2") foreach (var (hiz, ad) in new[] { (1.6f, "yuruyus"), (4.75f, "kosu") })
        {
            float gk = 0, ga = 0, sicra = 0;
            foreach (bool kap in new[] { true, false })
            {
                AyakZemin.DevKapali = kap;
                for (int i = 0; i < 4; i++)
                {
                    v.Position = Vector3.Zero;
                    yuru = new Vector3(Mathf.Sin(i * Mathf.Pi / 2f), 0, Mathf.Cos(i * Mathf.Pi / 2f)) * hiz;
                    camAci = i * 90f - 90f;
                    await Kare(40);
                    var (g, _) = await Olc(70);
                    if (kap) gk = Mathf.Max(gk, g); else { ga = Mathf.Max(ga, g); sicra = Mathf.Max(sicra, enSicrama); }
                    if (i == 1) await Shot($"{ad}_yukari_{(kap ? "once" : "sonra")}");
                }
            }
            Bak(ga < 0.10f && ga <= gk, $"{ad}: en çok gömülme {gk * 100:0} cm → {ga * 100:0} cm");
            Bak(sicra < 0.05f, $"{ad}: kalça bir karede en çok {sicra * 100:0.0} cm oynadı");
        }
        if (bolum is "" or "3")
        {
            // 3) Dönüş: koşarken 180 derece; gövde en çok 0,45 sn'de yetişmeli.
            v.Position = Vector3.Zero;
            camAci = 0f;
            yuru = new Vector3(4.75f, 0, 0);
            await Kare(50);
            yuru = new Vector3(-4.75f, 0, 0.01f);
            int kare = 0;
            for (; kare < 60; kare++)
            {
                await Kare(1);
                if (kare % 5 == 0 && kare <= 30) await Shot($"donus_{kare / 5}");
                if (kare > 5 && Mathf.Abs(Mathf.AngleDifference(govde, yon)) < 0.5f) break;
            }
            Bak(kare is > 6 and < 27, $"geri dönüş {kare / 60f:0.00} sn sürdü");
            // 4) Duruş ve kalkış.
            await Kare(30);
            yuru = Vector3.Zero;
            for (int i = 0; i < 5; i++) { await Kare(4); await Shot($"dur_{i}"); }
            await Kare(40);
            yuru = new Vector3(-4.75f, 0, 0);
            for (int i = 0; i < 5; i++) { await Kare(4); await Shot($"kalk_{i}"); }
            // 5) Yerinde dönüş ve yamaçta ölüm.
            yuru = Vector3.Zero;
            await Kare(60);
            yon += Mathf.Pi * 0.6f;
            for (int i = 0; i < 5; i++) { await Kare(4); await Shot($"yerinde_{i}"); }
            await Kare(20);
            v.SetDead(true);
            await Kare(170);
            await Shot("olum");
            AyakZemin.DevKapali = true;
            await Kare(2);
            await Shot("olum_once");
            AyakZemin.DevKapali = false;
        }
        AyakZemin.DevZemin = null;
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA ({hata})");
    }
}
