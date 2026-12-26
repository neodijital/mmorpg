// Uçan bineğin efekti (MountView.Ucus.cs): iki kanat ucunda ışık izi, arkada savrulan kıvılcım. Işık kullanılmaz.

using Godot;

public static partial class ElementFx
{
    /// Binek havada kaldıkça sürer, konunca söner ve kendini siler.
    public static Node3D UcusIzi(MountView b)
    {
        const float omur = 0.42f;
        var c = b.IzRengi;
        var o = Kok(b, b.GlobalPosition, float.MaxValue, "UcusIzi");
        var sol = new IzSeridi(o, 0.1f, omur, c, lif: 0.25f);
        var sag = new IzSeridi(o, 0.1f, omur, c, lif: 0.25f);
        var p = Parcacik(o, N(20), 0.9f, 0.1f, c.Lightened(0.5f), c with { A = 0f }, tekSefer: false, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = new Vector3(0.7f, 0.3f, 0.7f);
        p.Direction = Vector3.Up;
        p.Spread = 180f;
        p.InitialVelocityMin = 0.2f;
        p.InitialVelocityMax = 0.7f;
        p.Gravity = new Vector3(0, -0.5f, 0);
        var son = b.GlobalPosition;
        float bitis = -1f;
        o.Tik = (r, t) =>
        {
            if (r.Sure < float.MaxValue) return;
            var yer = b.GlobalPosition;
            if (son.DistanceSquaredTo(yer) > 16f) { r.Sure = t; return; }   // ışınlanma: iz haritayı boydan boya çizmesin
            son = yer;
            bool bitti = !b.Havada;
            if (bitti && bitis < 0f) { bitis = t; p.Emitting = false; }
            else if (!bitti && bitis >= 0f) { bitis = -1f; p.Emitting = true; }
            r.GlobalPosition = (b.KanatUcu(true) + b.KanatUcu(false)) * 0.5f;
            sol.Guncelle(b.KanatUcu(true), t, bitti);
            sag.Guncelle(b.KanatUcu(false), t, bitti);
            if (bitti && t - bitis > 1f) r.Sure = t;
        };
        return o;
    }
}
