// Yürüyüş katmanı denemesi (DevAutomation): --oto-test --hareket (sunucusuz, --fixed-fps 60 ile çalıştır)
//   Eğimli zeminde duruş, yürüyüş, koşu, dönüş, kalkış ve duruş (AyakZemin). Ayakların yere gömülmesi ve havada kalması
//   katman kapalıyken ve açıkken ölçülür. --sinif-kodu=0..3: sınıf, --elf: elf modeli, --yay: yaylı çevik.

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
        bool yay = false;
        float filmHiz = 4.75f;   // 5. bölümün hızı (m/sn)
        string bolum = "";   // boş: hepsi; 1 duruş, 2 yürüyüş ve koşu, 3 dönüş, kalkış, ölüm, 4 düz yerde kalkış ve duruş (0.157.0 ile karşılaştırma) 5 düz yerde koşunun bir turu yandan ve arkadan ve önden, ayak kayması (yalnız istenince; --hiz=) (ayrı ayrı aynı anda çalıştırılabilir)
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--sinif-kodu=")) sinif = new[] { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest }[int.Parse(a["--sinif-kodu=".Length..])];
            if (a.StartsWith("--bolum=")) bolum = a["--bolum=".Length..];
            if (a.StartsWith("--hiz=")) filmHiz = a["--hiz=".Length..].ToFloat();
            if (a == "--elf") irk = Faction.Second;
            if (a == "--yay") (sinif, yay) = (CharacterClass.ClassRogue, true);
        }
        // Zemin: x boyunca 20 derecelik yamaç, üstünde hafif dalga.
        const float Taban = 400f;
        bool duz = false;
        float H(float x, float z) => duz ? Taban : Taban + 0.364f * x + 0.12f * Mathf.Sin(x * 1.1f) * Mathf.Cos(z * 0.9f);
        AyakZemin.DevZemin = H;
        var sahne = new Node3D { Name = "Vitrin" };
        GetTree().Root.AddChild(sahne);
        MeshInstance3D zemin = null;
        void ZeminKur()
        {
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
            zemin?.QueueFree();
            sahne.AddChild(zemin = new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true } });
        }
        ZeminKur();
        var cam = new Camera3D { Fov = 36 };
        sahne.AddChild(cam);
        cam.MakeCurrent();

        var v = new CharacterView { Name = "hareket", Yuruyus = CharacterView.YuruyusTuru.Kendi };
        var yer = new Node3D { Name = "yer" };   // oyundaki LocalPlayer: görünüm bunun gerisinden gelir (Kosu.cs)
        sahne.AddChild(yer);
        yer.AddChild(v);
        v.Kayar = true;
        v.Setup(sinif, irk);
        if (yay)
        {
            var veri = new GameData();
            veri.Items.Add(new ItemDef { Id = "akinci_yayi", Type = "silah", WeaponKind = "yay", Model = "yay_valor", Color = "#d4a017" });
            GameDB.Onizleme = veri;
            v.SetWeapon("akinci_yayi");
        }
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
        // Duruşta kayma: öne atılan ayağın yerdeyken yatay yolu (arkadakinin ucu klipte de sürünür).
        bool kaymaOlc = false;
        float basanKayma = 0, kaymaEski = 0;
        bool kosuOlc = false;                    // koşuda yere basan (parmağı yerden en çok 3 cm yukarıda) ayakların yolu
        float kosuYol = 0;
        int kosuKare = 0;
        var ayakOnce = new Vector3[2];
        var ayakYol = new float[2];
        sk.SkeletonUpdated += () =>
        {
            for (int i = 0; i < 2; i++)
            {
                var p = sk.GlobalTransform * sk.GetBoneGlobalPose(ayak[i]).Origin;
                var q = sk.GlobalTransform * sk.GetBoneGlobalPose(parmak[i]).Origin;
                if (olc) olcum.Add(Mathf.Min(p.Y - H(p.X, p.Z) - bilek, q.Y - H(q.X, q.Z) - parmakY));
            }
            int one = 0;
            for (int i = 0; i < 2; i++)
            {
                var p = sk.GlobalTransform * sk.GetBoneGlobalPose(parmak[i]).Origin;
                (ayakOnce[i], ayakYol[i]) = (p, new Vector2(p.X - ayakOnce[i].X, p.Z - ayakOnce[i].Z).Length());
                if (p.X > ayakOnce[one].X) one = i;
                if (kosuOlc && p.Y - H(p.X, p.Z) - parmakY < 0.03f) { kosuYol += ayakYol[i]; kosuKare++; }
            }
            if (kaymaOlc && ayakOnce[one].Y - H(ayakOnce[one].X, ayakOnce[one].Z) - parmakY < 0.03f) basanKayma += ayakYol[one];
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
                var p = yer.Position + yuru / 60f;
                yer.Position = new Vector3(p.X, H(p.X, p.Z), p.Z);
                if (yuru.LengthSquared() > 0.01f) yon = Mathf.Atan2(yuru.X, yuru.Z);
                yer.Rotation = new Vector3(0, Mathf.LerpAngle(yer.Rotation.Y, yon, 1f - Mathf.Exp(-20f / 60f)), 0);
                var b = new Vector3(Mathf.Sin(Mathf.DegToRad(camAci)), 0.12f, Mathf.Cos(Mathf.DegToRad(camAci))) * 4.6f;
                cam.Position = yer.Position + b + Vector3.Up * 0.6f;
                cam.LookAt(yer.Position + Vector3.Up * 0.75f);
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
                    yer.Position = Vector3.Zero;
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
            yer.Position = Vector3.Zero;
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
        if (bolum is "" or "4")
        {
            // 6) Düz yerde kalkış ve duruş: basan ayak ne kadar kayıyor? Koşunun sekiz ayrı evresinde durulur.
            duz = true;
            ZeminKur();
            const float Hiz = 4.75f;
            // Ekransız (--headless) yalnız ölçer, hızlıdır. Ekranlıda yalnız iki evre çekilir, aradaki kareler çizilmez.
            bool ekran = DisplayServer.GetName() != "headless";
            async Task Cek(string ad)
            {
                if (!ekran) return;
                RenderingServer.RenderLoopEnabled = true;
                await Shot(ad);
                RenderingServer.RenderLoopEnabled = false;
            }
            RenderingServer.RenderLoopEnabled = false;
            foreach (bool eski in new[] { true, false })
            {
                CharacterView.DevEskiKosu = eski;
                string ek = eski ? "once" : "sonra";
                float kayma = 0;
                for (int e = 0; e < 8; e++)
                {
                    if (ekran && e is not (0 or 3)) continue;
                    yer.Position = Vector3.Zero;
                    camAci = 0f;
                    yuru = Vector3.Zero;
                    yon = Mathf.Pi / 2f;
                    await Kare(70);
                    yuru = new Vector3(Hiz, 0, 0);
                    if (e == 0) for (int i = 0; i < 8; i++) { await Kare(3); await Cek($"kalkis_{ek}_{i}"); }
                    await Kare(40 + e * 5);
                    yuru = Vector3.Zero;
                    basanKayma = 0; kaymaOlc = true;
                    for (int i = 0; i < 14; i++) { await Kare(4); if (e is 0 or 3) await Cek($"durus{e}_{ek}_{i:00}"); }
                    kaymaOlc = false;
                    GD.Print($"[OTO-TEST] duruş evresi {e} ({ek}): basan ayak {basanKayma * 100:0} cm kaydı");
                    kayma += basanKayma / (ekran ? 2f : 8f);
                }
                if (eski) kaymaEski = kayma;
                else Bak(kayma < kaymaEski, $"duruşta basan ayak ortalama {kaymaEski * 100:0} cm → {kayma * 100:0} cm kaydı");
            }
            CharacterView.DevEskiKosu = false;
            RenderingServer.RenderLoopEnabled = true;
            duz = false;
            ZeminKur();
        }
        if (bolum == "5")
        {
            // 7) Düz yerde koşu: bir turdan uzun film ve yere basan ayağın kayması (koşu klibini değerlendirmek için).
            duz = true;
            ZeminKur();
            foreach (var (aci, ad) in new[] { (0f, "yan"), (-90f, "arka"), (90f, "on") })
            {
                yer.Position = new Vector3(-9f, Taban, 0);
                camAci = aci;
                yuru = new Vector3(filmHiz, 0, 0);
                await Kare(50);
                kosuYol = 0; kosuKare = 0; kosuOlc = true;
                await Kare(60);
                kosuOlc = false;
                GD.Print($"[OTO-TEST] koşu ({ad}): basan ayak saniyede {(kosuKare > 0 ? kosuYol / kosuKare * 60f : 0f):0.00} m kayıyor, klip hızı {((AnimationPlayer)v.FindChildren("*", "AnimationPlayer", true, false)[0]).SpeedScale:0.00}x");
                yer.Position = new Vector3(-3f, Taban, 0);
                await Kare(20);
                for (int i = 0; i < 24; i++) { await Kare(2); await Shot($"kosu_{ad}_{i:00}"); }
            }
            duz = false;
            ZeminKur();
        }
        AyakZemin.DevZemin = null;
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA ({hata})");
    }
}
