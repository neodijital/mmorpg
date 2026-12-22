// Yakın dövüş, iksir ve iyileştirme efektleri (animasyon ve efekt yol haritası 2. aşama, 0.116.0).
//   - Işıltı: Savaşçı, Hançer Çevik ve Sağlıkçının elementsiz vuruşunda hedefte silahın renginde küçük parlama, ince
//     yıldız çizgisi ve birkaç kıvılcım (~0,25 sn). Normal saldırı ve sıradan skill'lerde hep aynı (Yavuz kararı
//     21.12.2026); kritikte biraz büyük. Büyücü ve Okçu bunu almaz (kendi efektleri var).
//   - İksir: ayağın altında büyüyüp sönen halka ve yukarı çıkan parçacıklar; can yeşil, mana mavi, biçim aynı.
//   - İyileştirme: hedefe yukarıdan inen yumuşak ışık sütunu ve süzülen parıltılar; Diriltme altın ve büyük.
// Hepsi telefon bütçesinde: parlama + en çok 16 parçacık, dosyasız doku.

using Godot;

public static partial class ElementFx
{
    static Texture2D _halka;

    /// İçi boş yumuşak halka dokusu (iksir halkası).
    static Texture2D HalkaDoku()
    {
        if (_halka != null) return _halka;
        var g = new Gradient
        {
            Offsets = new[] { 0f, 0.5f, 0.72f, 0.88f, 1f },
            Colors = new[] { new Color(1, 1, 1, 0), new Color(1, 1, 1, 0.12f), new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.5f), new Color(1, 1, 1, 0) },
        };
        _halka = new GradientTexture2D
        {
            Gradient = g, Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f),
        };
        return _halka;
    }

    /// Kameraya dönen, rengi ve saydamlığı Tik'te değişen düz parça.
    static (MeshInstance3D, StandardMaterial3D) Pano(Node3D o, Vector2 boyut, Color c,
        BaseMaterial3D.BillboardModeEnum bb = BaseMaterial3D.BillboardModeEnum.Enabled, Texture2D doku = null)
    {
        var m = (StandardMaterial3D)ParcaMat(true).Duplicate();
        m.BillboardMode = bb;
        m.VertexColorUseAsAlbedo = false;
        m.AlbedoColor = c;
        if (doku != null) m.AlbedoTexture = doku;
        var mi = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = boyut },
            MaterialOverride = m,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        o.AddChild(mi);
        return (mi, m);
    }

    /// Yakın dövüş vuruşunun ışıltısı: hedefin gövdesinde silah renginde (renk) kısa parlama, çapraz yıldız çizgisi ve
    /// kıvılcımlar. Kritikte 1,5 kat ve biraz daha çok kıvılcım. yon: darbenin gittiği yön; kıvılcımlar hedefin arkasına
    /// doğru saçılır (sıfırsa her yöne).
    public static void Isilti(Node parent, Vector3 pos, Color renk, bool kritik, Vector3 yon = default)
    {
        float k = kritik ? 1.5f : 1f;
        // Gri/beyaz silahta ışıltı sıcak beyaz olsun; renkli silahta rengi doygun kalsın.
        var c = renk.S < 0.15f ? new Color(1f, 0.95f, 0.82f) : renk.Lightened(0.15f);
        var o = Kok(parent, pos, 0.45f, "Isilti");
        var (parla, pm) = Pano(o, Vector2.One * 0.45f, c);
        // Yıldız: dönük iki ince çizgi (dört kollu parıltı).
        var cizgi = new Node3D();
        o.AddChild(cizgi);
        var (y1, m1) = Pano(cizgi, new Vector2(0.6f, 0.05f), c);
        var (y2, m2) = Pano(cizgi, new Vector2(0.05f, 0.6f), c);
        float aci = (float)GD.RandRange(-0.6, 0.6);
        m1.BillboardMode = m2.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        y1.Rotation = y2.Rotation = new Vector3(0, 0, aci);

        var p = Parcacik(o, N(kritik ? 16 : 10), 0.28f, 0.09f * k, c.Lightened(0.3f), c with { A = 0.8f }, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.08f;
        p.Spread = 180f;
        p.InitialVelocityMin = 2.5f * k;
        p.InitialVelocityMax = 4.5f * k;
        p.DampingMin = p.DampingMax = 8f;
        p.Gravity = new Vector3(0, -3f, 0);
        yon.Y = 0;
        if (yon.LengthSquared() > 1e-6f)
        {
            p.Direction = (yon.Normalized() + Vector3.Up * 0.35f).Normalized();
            p.Spread = 50f;
            p.InitialVelocityMin = 3.5f * k;
            p.InitialVelocityMax = 7f * k;
            p.Gravity = new Vector3(0, -7f, 0);
        }
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.22f, 0f, 1f);
            float s = Mathf.Lerp(0.5f, 1.1f, Mathf.Sqrt(a)) * k;
            parla.Scale = Vector3.One * s;
            cizgi.Scale = new Vector3(s, s, 1f);
            float al = 1f - a * a;
            pm.AlbedoColor = pm.AlbedoColor with { A = al * 0.7f };
            m1.AlbedoColor = m1.AlbedoColor with { A = al };
            m2.AlbedoColor = m2.AlbedoColor with { A = al };
            parla.Visible = cizgi.Visible = a < 1f;
        };
    }

    static readonly Color IksirCan = new(0.35f, 1f, 0.45f);
    static readonly Color IksirMana = new(0.35f, 0.62f, 1f);
    static readonly Color ScRengi = new(1f, 0.74f, 0.3f);

    /// Eşya kullanıldı (iksir ya da SC): içenin ayağının altında büyüyüp sönen halka, yukarı süzülen parçacıklar
    /// (0,7 sn). Karakterle yürür. Animasyon yok, yalnız bu ışıma (Yavuz, 21.12). Renk: can iksiri yeşil, mana iksiri
    /// mavi, SC altın.
    public static void Iksir(Node3D icen, bool mana, bool sc = false)
    {
        if (!GodotObject.IsInstanceValid(icen)) return;
        var c = sc ? ScRengi : mana ? IksirMana : IksirCan;
        var o = Kok(icen, new Vector3(0, 0.06f, 0), 0.9f, "Iksir", topLevel: false);
        var (halka, hm) = Pano(o, Vector2.One, c, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        halka.RotationDegrees = new Vector3(-90, 0, 0);   // yere yatık
        var p = Parcacik(o, N(16), 0.7f, 0.13f, c.Lightened(0.35f), c with { A = 0.7f }, tekSefer: true, yerel: true, add: true);
        p.Explosiveness = 0.35f;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = 0.45f;
        p.EmissionRingInnerRadius = 0.25f;
        p.EmissionRingHeight = 0.05f;
        p.Direction = Vector3.Up;
        p.Spread = 8f;
        p.InitialVelocityMin = 1.2f;
        p.InitialVelocityMax = 2.2f;
        p.Gravity = Vector3.Zero;
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.65f, 0f, 1f);
            halka.Scale = Vector3.One * Mathf.Lerp(0.6f, 1.6f, Mathf.Sqrt(a));
            hm.AlbedoColor = hm.AlbedoColor with { A = 1f - a * a };
            halka.Visible = a < 1f;
        };
    }

    /// İyileştirme hedefe ulaştı: yukarıdan inen yumuşak ışık sütunu ve süzülen parıltılar (0,6 sn), hedefle yürür.
    /// diriltme: altın ve daha uzun.
    public static void Sifa(Node3D hedef, float boy, bool diriltme)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        var c = diriltme ? new Color(1f, 0.85f, 0.4f) : IksirCan;
        float sure = diriltme ? 1.1f : 0.6f;
        var o = Kok(hedef, Vector3.Zero, sure + 0.5f, "Sifa", topLevel: false);
        float h = boy + 0.9f;
        var (sutun, sm) = Pano(o, new Vector2(diriltme ? 1.1f : 0.8f, h), c, BaseMaterial3D.BillboardModeEnum.FixedY);
        sutun.Position = new Vector3(0, h * 0.5f, 0);
        var p = Parcacik(o, N(diriltme ? 16 : 12), 0.8f, 0.1f, c.Lightened(0.4f), c with { A = 0.6f }, tekSefer: true, yerel: true, add: true);
        p.Position = new Vector3(0, h, 0);
        p.Explosiveness = 0.5f;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = new Vector3(0.35f, 0.1f, 0.35f);
        p.Direction = Vector3.Down;
        p.Spread = 10f;
        p.InitialVelocityMin = 1.5f;
        p.InitialVelocityMax = 2.5f;
        p.Gravity = Vector3.Zero;
        o.Tik = (r, t) =>
        {
            // Sütun yukarıdan aşağı uzanır, sonra söner.
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            float in_ = Mathf.Clamp(a / 0.3f, 0f, 1f);
            sutun.Scale = new Vector3(1f - 0.4f * a, in_, 1f);
            sutun.Position = new Vector3(0, h - h * 0.5f * in_, 0);
            sm.AlbedoColor = sm.AlbedoColor with { A = (a < 0.3f ? 0.85f : 0.85f * (1f - (a - 0.3f) / 0.7f)) };
            sutun.Visible = a < 1f;
        };
    }
}
