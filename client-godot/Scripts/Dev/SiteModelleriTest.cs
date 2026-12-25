// Resmî sitenin sınıf resimleri için kaynak (yalnız geliştirme): karakteri oyundaki hâliyle (zırh, kask, silah, cüsse) bir pozda
// dondurur ve üçgenlerini diske yazar. Resmi tools/site/karakter_ciz.py (Blender Cycles) çizer.
//   godot --path client-godot -- --oto-test --sinif-pozlari=<ırk>_<sınıf>     bütün kliplerden örnek kareler (poz seçmek için)
//   godot --path client-godot -- --oto-test --sinif-modelleri                 PozListesi'ndeki sekiz karakter
// Pencere gerekir (xvfb-run): --headless iskelet pozunu hesaplamaz.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    /// Irk, sınıf, klip ("" = bekleme duruşu), klibin saniyesi, yüzün gövdeye göre yönü (derece, + karakterin solu), yay mı, kask var mı.
    static readonly (Faction irk, CharacterClass sinif, string klip, float an, float bakis, bool yay, bool kask)[] PozListesi =
    {
        (Faction.First, CharacterClass.ClassWarrior, "guclenme", 0.71f, 0f, false, true),
        (Faction.First, CharacterClass.ClassRogue, "donus", 1.88f, 0f, false, true),
        (Faction.First, CharacterClass.ClassMage, "tek_el", 1.73f, 0f, false, true),
        (Faction.First, CharacterClass.ClassPriest, "sifa", 1.70f, 0f, false, true),
        (Faction.Second, CharacterClass.ClassWarrior, "guclenme", 2.13f, 0f, false, false),
        (Faction.Second, CharacterClass.ClassRogue, "yay_dur", 0.42f, 0f, true, false),
        (Faction.Second, CharacterClass.ClassMage, "isinlanma", 1.73f, 0f, false, false),
        (Faction.Second, CharacterClass.ClassPriest, "savurma", 2.20f, 0f, false, false),
    };

    static string SinifAdi(Faction irk, CharacterClass sinif) =>
        (irk == Faction.First ? "insan_" : "elf_") + sinif.ToString().Replace("Class", "").ToLowerInvariant();

    async Task<(SubViewport vp, TanitimSahnesi sahne, Camera3D kam)> SiteSahnesi(Vector2I boy)
    {
        await Wait(0.5);
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        AyakZemin.DevKapali = true;   // sahnede arazi yok: katman ayakları olmayan yamaca çevirir (DurusDuzelt yerine geçer)
        GetViewport().Disable3D = true;
        GameUI.Instance.Visible = false;
        var vp = new SubViewport { Size = boy, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        GetTree().Root.AddChild(vp);
        var kok = new Node3D();
        vp.AddChild(kok);
        kok.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.35f, 0.35f, 0.4f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.9f,
            },
        });
        kok.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), LightEnergy = 1.4f });
        var kam = new Camera3D { Fov = 26 };
        kok.AddChild(kam);
        kam.Position = new Vector3(0, 1.3f, 6.6f);
        kam.LookAt(new Vector3(0, 1.1f, 0));
        kam.Current = true;
        return (vp, new TanitimSahnesi { Kok = kok }, kam);
    }

    async Task SinifPozlari(string kim)
    {
        var (vp, t, _) = await SiteSahnesi(new Vector2I(420, 420));
        foreach (var p in PozListesi)
        {
            string ad = SinifAdi(p.irk, p.sinif);
            if (kim != "hepsi" && ad != kim) continue;
            var v = t.Kisi(p.sinif, p.irk, 0, 0, 20, yay: p.yay, kask: p.kask);
            v.GlobalPosition = Vector3.Zero;
            await Wait(2.0);
            var kareler = new List<Image>();
            async Task Cek(string yazi)
            {
                for (int i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                kareler.Add(vp.GetTexture().GetImage());
                GD.Print($"[OTO-TEST] {ad} {kareler.Count - 1}: {yazi}");
            }
            await Cek("bekleme");
            foreach (var klip in v.SkillClips())
            {
                if (klip.StartsWith("kos") || klip.Contains("olum")) continue;
                float sure = v.DevPlayClipRaw(klip);
                for (int i = 0; i < 6; i++)
                {
                    float an = sure * (i + 0.5f) / 6f;
                    v.DevPlayClipRaw(klip, an);
                    await Cek($"{klip} {an:0.00}");
                }
            }
            const int Sutun = 6;
            var tablo = Image.CreateEmpty(420 * Sutun, 420 * ((kareler.Count + Sutun - 1) / Sutun), false, kareler[0].GetFormat());
            for (int i = 0; i < kareler.Count; i++)
                tablo.BlitRect(kareler[i], new Rect2I(0, 0, 420, 420), new Vector2I(i % Sutun * 420, i / Sutun * 420));
            tablo.SavePng($"{_out}/poz_{ad}.png");
            v.Free();
        }
        GetTree().Quit();
    }

    /// deneme: "" ya da "<ırk>_<sınıf>:klip:an,..." (PozListesi yerine; çıktı klasörü <ırk>_<sınıf>_<klip>_<an>).
    async Task SinifModelleri(string deneme)
    {
        var (_, t, _) = await SiteSahnesi(new Vector2I(420, 420));
        var isler = new List<(int no, string klip, float an, string klasor)>();
        for (int i = 0; i < PozListesi.Length; i++)
            if (deneme == "") isler.Add((i, PozListesi[i].klip, PozListesi[i].an, SinifAdi(PozListesi[i].irk, PozListesi[i].sinif)));
            else
                foreach (var d in deneme.Split(','))
                    if (d.Split(':') is { Length: 3 } q && q[0] == SinifAdi(PozListesi[i].irk, PozListesi[i].sinif))
                        isler.Add((i, q[1], q[2].ToFloat(), d.Replace(':', '_')));
        foreach (var (no, klip, an, ad) in isler)
        {
            var p = PozListesi[no];
            var v = t.Kisi(p.sinif, p.irk, 0, 0, 0, yay: p.yay, kask: p.kask);
            v.GlobalPosition = Vector3.Zero;
            await Wait(2.0);
            IskeletBul(v)?.AddChild(new DurusDuzelt { Bakis = Mathf.DegToRad(p.bakis) });
            if (klip != "") v.DevPlayClipRaw(klip, an);
            for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            string dizin = $"{_out}/{ad}";
            DirAccess.MakeDirRecursiveAbsolute(dizin);
            var liste = new Godot.Collections.Array();
            MeshleriYaz(v, dizin, liste);
            using var f = FileAccess.Open(dizin + "/model.json", FileAccess.ModeFlags.Write);
            f.StoreString(Json.Stringify(liste, " "));
            GD.Print($"[OTO-TEST] {ad}: {liste.Count} parça");
            v.Free();
        }
        GetTree().Quit();
    }

    static Skeleton3D IskeletBul(Node n)
    {
        if (n is Skeleton3D sk && sk.FindBone("LeftToeBase") >= 0) return sk;
        foreach (var c in n.GetChildren()) if (IskeletBul(c) is { } b) return b;
        return null;
    }

    /// Klip karesini poza çevirir: ayak tabanları yere tam basar (diz bükülmesi buna göre ayarlanır), yüz verilen yöne bakar.
    partial class DurusDuzelt : SkeletonModifier3D
    {
        public float Bakis;

        static void Koy(Skeleton3D sk, int kemik, Basis b) =>
            sk.SetBoneGlobalPose(kemik, new Transform3D(b, sk.GetBoneGlobalPose(kemik).Origin));

        static float Yon(Vector3 v) => Mathf.Atan2(v.X, v.Z);

        public override void _ProcessModificationWithDelta(double delta)
        {
            var sk = GetSkeleton();
            if (sk == null) return;
            var hedef = new Vector3[2];
            int kalca = sk.FindBone("Hips");
            float indir = 0f;
            for (int i = 0; i < 2; i++)
            {
                string t = i == 0 ? "Left" : "Right";
                int ayak = sk.FindBone(t + "Foot"), diz = sk.FindBone(t + "Leg"), uyluk = sk.FindBone(t + "UpLeg");
                var p = sk.GetBoneGlobalPose(ayak).Origin;
                hedef[i] = new Vector3(p.X, sk.GetBoneGlobalRest(ayak).Origin.Y, p.Z);
                float boy = (sk.GetBonePosePosition(diz).Length() + sk.GetBonePosePosition(ayak).Length()) * 0.995f;
                var u = sk.GetBoneGlobalPose(uyluk).Origin;
                float yatay = new Vector2(u.X - p.X, u.Z - p.Z).Length();
                indir = Mathf.Max(indir, u.Y - hedef[i].Y - Mathf.Sqrt(Mathf.Max(boy * boy - yatay * yatay, 0f)));
            }
            var kp = sk.GetBoneGlobalPose(kalca);
            sk.SetBoneGlobalPose(kalca, new Transform3D(kp.Basis, kp.Origin + Vector3.Down * indir));
            for (int i = 0; i < 2; i++)
            {
                string t = i == 0 ? "Left" : "Right";
                int ayak = sk.FindBone(t + "Foot"), diz = sk.FindBone(t + "Leg"), uyluk = sk.FindBone(t + "UpLeg"), parmak = sk.FindBone(t + "ToeBase");
                var U = sk.GetBoneGlobalPose(uyluk);
                var D = sk.GetBoneGlobalPose(diz);
                var A = sk.GetBoneGlobalPose(ayak);
                float donus = Yon(sk.GetBoneGlobalPose(parmak).Origin - A.Origin) - Yon(sk.GetBoneGlobalRest(parmak).Origin - sk.GetBoneGlobalRest(ayak).Origin);
                float a = (D.Origin - U.Origin).Length(), b = (A.Origin - D.Origin).Length();
                var yol = hedef[i] - U.Origin;
                float d = Mathf.Clamp(yol.Length(), Mathf.Abs(a - b) + 0.01f, (a + b) * 0.999f);
                var eksen = yol.Normalized();
                var one = D.Origin - U.Origin;
                one -= eksen * one.Dot(eksen);
                if (one.Length() < 0.02f) one = Vector3.Back - eksen * eksen.Z;
                float boyuna = (a * a - b * b + d * d) / (2f * d);
                var yeniDiz = U.Origin + eksen * boyuna + one.Normalized() * Mathf.Sqrt(Mathf.Max(a * a - boyuna * boyuna, 0f));
                Koy(sk, uyluk, new Basis(new Quaternion((D.Origin - U.Origin).Normalized(), (yeniDiz - U.Origin).Normalized())) * U.Basis);
                D = sk.GetBoneGlobalPose(diz);
                A = sk.GetBoneGlobalPose(ayak);
                Koy(sk, diz, new Basis(new Quaternion((A.Origin - D.Origin).Normalized(), (U.Origin + eksen * d - D.Origin).Normalized())) * D.Basis);
                var y = new Basis(Vector3.Up, donus);
                Koy(sk, ayak, y * sk.GetBoneGlobalRest(ayak).Basis);
                Koy(sk, parmak, y * sk.GetBoneGlobalRest(parmak).Basis);
            }
            var yuz = new Basis(Vector3.Up, Bakis);
            foreach (var (ad, oran) in new[] { ("neck", 0.45f), ("Head", 0.9f) })
            {
                int k = sk.FindBone(ad);
                var simdi = sk.GetBoneGlobalPose(k).Basis.Orthonormalized().GetRotationQuaternion();
                var istenen = (yuz * sk.GetBoneGlobalRest(k).Basis).Orthonormalized().GetRotationQuaternion();
                Koy(sk, k, new Basis(simdi.Slerp(istenen, oran)));
            }
        }
    }

    /// Görünen her yüzeyi dünya uzayında yazar: <n>.bin (köşe başına 8 float: konum, normal, uv; ardından int32 üçgenler).
    static void MeshleriYaz(Node n, string dizin, Godot.Collections.Array liste)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null && mi.IsVisibleInTree())
        {
            Mesh mesh = mi.Skin != null && mi.GetNodeOrNull(mi.Skeleton) is Skeleton3D ? mi.BakeMeshFromCurrentSkeletonPose() : mi.Mesh;
            var don = mi.GlobalTransform;
            var nor = don.Basis.Inverse().Transposed();
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                if (mi.GetActiveMaterial(s) is not { } mat) continue;
                var dokular = new Godot.Collections.Dictionary();
                if (mat is ShaderMaterial sm)
                    foreach (var ad in new[] { "albedo_tex", "normal_tex", "orm_tex" }) DokuYaz(sm.GetShaderParameter(ad).As<Texture2D>(), ad, dizin, dokular);
                // Dokusuz düz malzeme yalnız ince eldivendir (IncEldiven); gölge diski ve ışıltı katmanı resimde yok.
                if (!dokular.ContainsKey("albedo_tex") && mi.Mesh.SurfaceGetMaterial(s) != global::IncEldiven.Malzeme) continue;
                var a = mesh.SurfaceGetArrays(s);
                var kose = a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var norm = a[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var uv = a[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var ucgen = a[(int)Mesh.ArrayType.Index].AsInt32Array();
                if (ucgen.Length == 0) { ucgen = new int[kose.Length]; for (int i = 0; i < ucgen.Length; i++) ucgen[i] = i; }
                using var f = FileAccess.Open($"{dizin}/{liste.Count}.bin", FileAccess.ModeFlags.Write);
                for (int i = 0; i < kose.Length; i++)
                {
                    var k = don * kose[i];
                    var m = (nor * norm[i]).Normalized();
                    foreach (var x in new[] { k.X, k.Y, k.Z, m.X, m.Y, m.Z, uv[i].X, uv[i].Y }) f.StoreFloat(x);
                }
                foreach (var i in ucgen) f.Store32((uint)i);
                liste.Add(new Godot.Collections.Dictionary
                {
                    ["ad"] = mi.Name.ToString(), ["yol"] = mi.GetPath().ToString(), ["kose"] = kose.Length, ["ucgen"] = ucgen.Length / 3, ["yuzey"] = dokular.Count == 0 ? "eldiven" : "", ["doku"] = dokular,
                });
            }
        }
        foreach (var c in n.GetChildren()) MeshleriYaz(c, dizin, liste);
    }

    static void DokuYaz(Texture2D doku, string ad, string dizin, Godot.Collections.Dictionary dokular)
    {
        if (doku == null) return;
        // Dışarı çıkarılmış doku deposundaki özgün dosya sıkıştırılmamış hâlidir; onu kullan.
        string yol = ProjectSettings.GlobalizePath(doku.ResourcePath);
        if (!FileAccess.FileExists(yol))
        {
            yol = $"{dizin}/{ad}_{doku.GetInstanceId()}.png";
            var im = doku.GetImage();
            if (im.IsCompressed()) im.Decompress();
            im.SavePng(yol);
        }
        dokular[ad] = yol;
    }
}
