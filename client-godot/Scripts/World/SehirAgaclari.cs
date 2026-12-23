// Şehrin ağaç ve çalıları (0.149.0): kalenin kendi kabuk ağaçları silindi (tools/meshy/kale_agac.py), yerlerine gerçek
// dallı, yaprak kartlı hafif modeller (Doga/Agac, tools/meshy/agac_uret.py). Tür ve 48 m'lik küme başına bir
// MultiMesh, gölgesi ayrı sade örgüden.
// Çiçek açmış ağaçlar (0.179.0, kiraz_a..b, tools/meshy/kiraz_uret.py): aynı düzen, yaprak yerine çiçek kartı. Yerleri ve
// hangi yeşil ağacın çiçekliye döneceği Harita/<ad>_sus.json'da (SehirSusleri.cs).

using System.Collections.Generic;
using Godot;

public static class SehirAgaclari
{
    const string Klasor = "res://Doga/Agac/";
    const float Kume = 48f;        // küme kenarı (m)

    /// liste: [[x, y, z, tür, ölçek, yön derece], ...] (Harita/<ad>_agac.json). ek: aynı biçimde yeni ağaçlar.
    /// cicekli: [[x, z], ...]; bu noktalara en yakın ağaç (3 m içinde) çiçek açmış olanla değişir.
    public static void Kur(Node3D parent, string liste, Godot.Collections.Array ek = null, Godot.Collections.Array cicekli = null)
    {
        if (!FileAccess.FileExists(liste)) return;
        var veri = Json.ParseString(FileAccess.GetFileAsString(liste)).AsGodotArray();
        foreach (var c in cicekli ?? new()) CicekliYap(veri, c.AsGodotArray());
        if (ek != null) veri.AddRange(ek);
        var turler = new Dictionary<string, List<Transform3D>>();
        foreach (var v in veri)
        {
            var e = v.AsGodotArray();
            string tur = e[3].AsString();
            if (!turler.TryGetValue(tur, out var l)) turler[tur] = l = new List<Transform3D>();
            float o = (float)e[4].AsDouble();
            var b = new Basis(Vector3.Up, Mathf.DegToRad((float)e[5].AsDouble())).Scaled(new Vector3(o, o, o));
            l.Add(new Transform3D(b, new Vector3((float)e[0].AsDouble(), (float)e[1].AsDouble(), (float)e[2].AsDouble())));
        }
        var kabuk = Stil.Cevir(new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>(Klasor + "kabuk.jpg"), Roughness = 1f }, Stil.Tur.Doga);
        var koyuKabuk = Stil.Cevir(new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>(Klasor + "kabuk.jpg"), AlbedoColor = new Color(0.76f, 0.62f, 0.57f), Roughness = 1f }, Stil.Tur.Doga);
        var yaprakDoku = GD.Load<Texture2D>(Klasor + "yaprak.png");
        var cicekDoku = GD.Load<Texture2D>(Klasor + "cicek.png");
        var golgelendirici = GD.Load<Shader>(Klasor + "agac_yaprak.gdshader");
        foreach (var (tur, yerler) in turler)
        {
            if (!ResourceLoader.Exists(Klasor + tur + ".glb")) { GD.PushError($"[Şehir] ağaç modeli yok: {tur}"); continue; }
            var tmp = GD.Load<PackedScene>(Klasor + tur + ".glb").Instantiate<Node3D>();
            var mi = tmp as MeshInstance3D ?? tmp.FindChildren("*", "MeshInstance3D", true, false)[0] as MeshInstance3D;
            var mesh = (Mesh)mi!.Mesh.Duplicate();
            tmp.Free();
            bool cicek = tur.StartsWith("kiraz");
            var yaprak = new ShaderMaterial { Shader = golgelendirici };
            yaprak.SetShaderParameter("albedo_tex", cicek ? cicekDoku : yaprakDoku);
            if (cicek) yaprak.SetShaderParameter("ton", new Color(0.86f, 0.81f, 0.83f));   // güneşte glow eşiğini (1,0) aşmasın
            yaprak.SetShaderParameter("boy", mesh.GetAabb().End.Y);
            yaprak.SetShaderParameter("ruzgar", cicek || tur.StartsWith("agac") ? 1f : 0.4f);
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                mesh.SurfaceSetMaterial(s, s == mesh.GetSurfaceCount() - 1 ? yaprak : cicek ? koyuKabuk : kabuk);
            // Kümeler: görünmeyen ağaç çizilmez. Gölge ayrı ve sade: yaprak kartlarının yarısı, ince dallar yok.
            var sade = GolgeOrgusu(mesh);
            var kumeler = new Dictionary<Vector2I, List<Transform3D>>();
            foreach (var t in yerler)
            {
                var k = new Vector2I(Mathf.FloorToInt(t.Origin.X / Kume), Mathf.FloorToInt(t.Origin.Z / Kume));
                if (!kumeler.TryGetValue(k, out var l)) kumeler[k] = l = new List<Transform3D>();
                l.Add(t);
            }
            foreach (var (k, l) in kumeler)
            {
                parent.AddChild(Coklu($"Sehir_{tur}_{k.X}_{k.Y}", mesh, l, GeometryInstance3D.ShadowCastingSetting.Off));
                parent.AddChild(Coklu($"Sehir_{tur}_{k.X}_{k.Y}_golge", sade, l, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly));
            }
        }
        GD.Print($"[Şehir] {veri.Count} ağaç ve çalı, {turler.Count} tür");
    }

    static void CicekliYap(Godot.Collections.Array veri, Godot.Collections.Array yer)
    {
        float x = (float)yer[0].AsDouble(), z = (float)yer[1].AsDouble(), enYakin = 3f;
        Godot.Collections.Array secilen = null;
        foreach (var v in veri)
        {
            var e = v.AsGodotArray();
            float d = new Vector2((float)e[0].AsDouble() - x, (float)e[2].AsDouble() - z).Length();
            if (d < enYakin && e[3].AsString().StartsWith("agac")) { enYakin = d; secilen = e; }
        }
        if (secilen == null) { GD.PushWarning($"[Şehir] çiçekliye dönecek ağaç yok: {x}, {z}"); return; }
        secilen[3] = secilen[3].AsString() == "agac_c" ? "kiraz_b" : "kiraz_a";
    }

    static MultiMeshInstance3D Coklu(string ad, Mesh mesh, List<Transform3D> yerler, GeometryInstance3D.ShadowCastingSetting golge)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = yerler.Count };
        for (int i = 0; i < yerler.Count; i++) mm.SetInstanceTransform(i, yerler[i]);
        return new MultiMeshInstance3D { Name = ad, Multimesh = mm, VisibilityRangeEnd = 420f, CastShadow = golge };
    }

    /// Yalnız gölgeye çizilen sade kopya. Yaprak kartı 5 köşe, 4 üçgen (agac_uret.py kart()): iki karttan biri kalır, 1,35 kat
    /// büyür ve düzleşir (2 üçgen). Kabukta yalnız gövde kalır (ilk tüp: 7 halka, 8 kenar).
    static ArrayMesh GolgeOrgusu(Mesh asil)
    {
        const int KartKose = 5, GovdeIndis = 6 * 8 * 6;
        var sonuc = new ArrayMesh();
        int son = asil.GetSurfaceCount() - 1;
        for (int s = 0; s <= son; s++)
        {
            var d = asil.SurfaceGetArrays(s);
            if (s < son)
            {
                var ix = d[(int)Mesh.ArrayType.Index].AsInt32Array();
                d[(int)Mesh.ArrayType.Index] = ix[..Mathf.Min(GovdeIndis, ix.Length)];
            }
            else
            {
                var p = d[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var ix = new List<int>();
                for (int k = 0; k + KartKose <= p.Length; k += KartKose * 2)
                {
                    var orta = (p[k] + p[k + 1] + p[k + 2] + p[k + 3]) / 4f;
                    for (int i = 0; i < 4; i++) p[k + i] = orta + (p[k + i] - orta) * 1.35f;
                    ix.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
                d[(int)Mesh.ArrayType.Vertex] = p;
                d[(int)Mesh.ArrayType.Index] = ix.ToArray();
            }
            sonuc.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, d);
            sonuc.SurfaceSetMaterial(s, asil.SurfaceGetMaterial(s));
        }
        return sonuc;
    }
}
