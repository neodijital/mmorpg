// Şehrin ağaç ve çalıları (0.149.0): kalenin kendi kabuk ağaçları silindi (tools/meshy/kale_agac.py), yerlerine gerçek
// dallı, yaprak kartlı hafif modeller (Doga/Agac, tools/meshy/agac_uret.py). Tür başına tek MultiMesh.

using System.Collections.Generic;
using Godot;

public static class SehirAgaclari
{
    const string Klasor = "res://Doga/Agac/";

    /// liste: [[x, y, z, tür, ölçek, yön derece], ...] (Harita/<ad>_agac.json).
    public static void Kur(Node3D parent, string liste)
    {
        if (!FileAccess.FileExists(liste)) return;
        var veri = Json.ParseString(FileAccess.GetFileAsString(liste)).AsGodotArray();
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
        var yaprakDoku = GD.Load<Texture2D>(Klasor + "yaprak.png");
        var golgelendirici = GD.Load<Shader>(Klasor + "agac_yaprak.gdshader");
        foreach (var (tur, yerler) in turler)
        {
            if (!ResourceLoader.Exists(Klasor + tur + ".glb")) { GD.PushError($"[Şehir] ağaç modeli yok: {tur}"); continue; }
            var tmp = GD.Load<PackedScene>(Klasor + tur + ".glb").Instantiate<Node3D>();
            var mi = tmp as MeshInstance3D ?? tmp.FindChildren("*", "MeshInstance3D", true, false)[0] as MeshInstance3D;
            var mesh = (Mesh)mi!.Mesh.Duplicate();
            tmp.Free();
            var yaprak = new ShaderMaterial { Shader = golgelendirici };
            yaprak.SetShaderParameter("albedo_tex", yaprakDoku);
            yaprak.SetShaderParameter("boy", mesh.GetAabb().End.Y);
            yaprak.SetShaderParameter("ruzgar", tur.StartsWith("agac") ? 1f : 0.4f);
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                mesh.SurfaceSetMaterial(s, s == mesh.GetSurfaceCount() - 1 ? yaprak : kabuk);
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = yerler.Count };
            for (int i = 0; i < yerler.Count; i++) mm.SetInstanceTransform(i, yerler[i]);
            parent.AddChild(new MultiMeshInstance3D { Name = "Sehir_" + tur, Multimesh = mm, VisibilityRangeEnd = 420f });
        }
        GD.Print($"[Şehir] {veri.Count} ağaç ve çalı, {turler.Count} tür");
    }
}
