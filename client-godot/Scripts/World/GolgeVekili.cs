// Gölge vekili: ayrıntılı modelin gölgesini aynı modelin sade kademesi (LOD) düşürür. Modelin kendi gölgesi kapanır, altına
// aynı örgüyü kullanan ama yalnız gölgeye çizilen (ShadowsOnly) ve LodBias'ı düşük bir kopya konur. Yeni dosya ya da bellek
// istemez; gölge haritası zaten kaba olduğu için aradaki fark seçilmez. Örgünün LOD'u yoksa (generate_lods=false) işe yaramaz.
using Godot;

public static class GolgeVekili
{
    const int EnAzUcgen = 800;     // bundan küçük modelde ek düğüme değmez

    /// sadelik: LodBias; 1 modelin kendisi kadar ayrıntılı, 0,1 on kat daha hoşgörülü.
    /// golge: elle hazırlanmış sade örgü (kale); kamera parçanın içindeyken LOD tam ayrıntıya döndüğü için kalede LOD yetmez.
    public static void Kur(GeometryInstance3D gi, float sadelik = 0.1f, Mesh golge = null)
    {
        GeometryInstance3D v;
        if (gi is MultiMeshInstance3D mm)
        {
            if (Ucgen(mm.Multimesh?.Mesh) < EnAzUcgen) return;
            v = new MultiMeshInstance3D { Multimesh = mm.Multimesh };
        }
        else if (gi is MeshInstance3D mi)
        {
            if (Ucgen(mi.Mesh) < EnAzUcgen) return;
            var k = new MeshInstance3D { Mesh = golge ?? mi.Mesh };
            if (golge != null) sadelik = 1f;   // zaten sade
            else for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++) k.SetSurfaceOverrideMaterial(s, mi.GetSurfaceOverrideMaterial(s));
            v = k;
        }
        else return;
        v.Name = "Golge";
        v.MaterialOverride = gi.MaterialOverride;
        v.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        v.LodBias = sadelik;
        v.VisibilityRangeEnd = gi.VisibilityRangeEnd;
        gi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        gi.AddChild(v);
    }

    static int Ucgen(Mesh mesh)
    {
        if (mesh is not ArrayMesh am) return 0;
        int n = 0;
        for (int s = 0; s < am.GetSurfaceCount(); s++)
        {
            int ix = am.SurfaceGetArrayIndexLen(s);
            n += (ix > 0 ? ix : am.SurfaceGetArrayLen(s)) / 3;
        }
        return n;
    }
}
