// Büyücü ve kutsal aile efektleri (animasyon ve efekt yol haritası 4. aşama, 0.120.0).
//   - Hazırlık: Büyücü ve Sağlıkçı büyüsünü söylerken ellerinde büyünün renginde toplanan ışık (klibin vuruş anına
//     kadar), vuruş anında kısa bir parlamayla söner. Ateş turuncu, buz camgöbeği, yıldırım mor, kutsal altın,
//     iyileştirme yeşil, Mana Kalkanı mavi, zayıflatma morumsu.
//   - Kutsal Işık: hedefin üstüne gökten inen altın ışın, ayağında altın halka ve yükselen parıltılar (mor yıldırım
//     yerine; oyundaki elementi yine yıldırım, yalnız görünüşü kutsal).
//   - Mana Kalkanı: karakteri saran mavi küre bir an parlar, kısa sürede saydamlaşır.
//   - Işınlanma: çıkılan yerde mor-mavi ışık sütunu ve içe çöken parçacıklar, varılan yerde dışa açılan halka.
//   - Zayıflatma damgası (Zırh Eritme, Lanet, Halsizlik, Büyü Bozma): hedefte yukarıdan inip daralan halka; Zırh
//     Eritme'de turuncu, akan erimiş damlalar.
// Telefon bütçesi: her biri bir-iki pano ve en çok 24 parçacık; ElementFx.Cizilsin sınırından geçer.

using System;
using Godot;
using Mmo.Net.Proto;

public static partial class ElementFx
{
    public static readonly Color KutsalRenk = new(1f, 0.84f, 0.42f);
    public static readonly Color ManaRenk = new(0.38f, 0.62f, 1f);
    public static readonly Color ZayiflatmaRenk = new(0.72f, 0.42f, 0.95f);
    public static readonly Color ErimeRenk = new(1f, 0.45f, 0.12f);
    static readonly Color SifaRenk = new(0.4f, 1f, 0.5f);

    /// Skill'in büyü rengi (hazırlık ve damga): elementli büyüde elementin rengi; Sağlıkçının hasar büyüsü (Kutsal Işık)
    /// altın; iyileştirme yeşil; güçlendirme altın (Sağlıkçı) ya da mavi (Büyücü, Mana Kalkanı); zayıflatma morumsu,
    /// Zırh Eritme turuncu.
    public static Color BuyuRengi(SkillDef sk, bool kutsal)
    {
        if (sk == null) return KutsalRenk;
        if (sk.Id == "zirh_eritme") return ErimeRenk;
        if (kutsal && sk.Kind == "hasar") return KutsalRenk;
        var e = Element.Parse(sk.Element);
        if (e != Elem.Yok) return Element.Renk(e);
        return sk.Kind switch
        {
            "iyilestirme" => SifaRenk,
            "diriltme" => KutsalRenk,
            "zayiflatma" => ZayiflatmaRenk,
            "guclendirme" => kutsal ? KutsalRenk : ManaRenk,
            "hareket" => ZayiflatmaRenk,
            _ => KutsalRenk,
        };
    }

    /// Büyü hazırlığı: elde (el: el kemiğine bağlı düğüm) büyüyen ışık topu, içe dönen parçacıklar; sure saniye sonra
    /// (klibin vuruş anı) kısa parlayıp söner.
    public static void Hazirlik(Node3D el, Color c, float sure)
    {
        if (!GodotObject.IsInstanceValid(el)) return;
        sure = Mathf.Clamp(sure, 0.2f, 0.9f);
        var o = Kok(el, Vector3.Zero, sure + 0.18f, "Hazirlik", topLevel: false);
        bool alev = c == Element.Alev, buz = c == Element.Buz, yildirim = c == Element.Yildirim;
        var (top, tm) = Pano(o, Vector2.One * (alev || buz || yildirim ? 0.24f : 0.32f), c.Lightened(0.25f));
        // Elementin kendisi elde toplanır: avuçta alev, dönen buz kristali ya da parmaklar arasında arklar.
        MeshInstance3D oz = alev ? Alev(0.1f, 0f, 1.6f, 2.5f) : buz ? Cisim(Kristal(1, true), Buz(0.8f)) : null;
        if (oz != null) o.AddChild(oz);
        float sonArk = 0f;
        var (hale, hm) = Pano(o, Vector2.One * 0.45f, c, BaseMaterial3D.BillboardModeEnum.Enabled, HalkaDoku());
        hale.Visible = oz == null && !yildirim;
        var p = Parcacik(o, N(14), 0.35f, 0.06f, c.Lightened(0.4f), c with { A = 0.8f }, tekSefer: false, yerel: true, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.28f;
        p.Spread = 180f;
        p.InitialVelocityMin = p.InitialVelocityMax = 0f;
        p.RadialAccelMin = p.RadialAccelMax = -5f;   // içe toplanır
        p.TangentialAccelMin = p.TangentialAccelMax = 3f;
        p.Gravity = Vector3.Zero;
        o.Tik = (r, t) =>
        {
            if (oz != null)
            {
                float b0 = t < sure ? Mathf.SmoothStep(0f, 1f, t / sure) : 1f - Mathf.Clamp((t - sure) / 0.14f, 0f, 1f);
                oz.Scale = Vector3.One * Mathf.Max(b0, 0.01f) * (alev ? 0.15f : 0.26f);
                if (buz) oz.Rotation = new Vector3(0.4f, t * 7f, 0);
            }
            if (yildirim && t < sure && t >= sonArk)
            {
                sonArk = t + 0.09f;
                Vector3 Uc() => r.GlobalPosition + new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, GD.Randf() - 0.5f).Normalized() * 0.24f;
                Simsek(r, Uc(), Uc(), false, 0.22f);
            }
            if (t < sure)
            {
                float a = t / sure;
                float nabiz = 1f + 0.08f * Mathf.Sin(t * 28f);
                top.Scale = Vector3.One * Mathf.Lerp(0.3f, 1f, a) * nabiz;
                tm.AlbedoColor = tm.AlbedoColor with { A = Mathf.Lerp(0.35f, 0.85f, a) };
                hale.Scale = Vector3.One * Mathf.Lerp(1.3f, 0.6f, a);
                hm.AlbedoColor = hm.AlbedoColor with { A = 0.5f * a };
                return;
            }
            // Bırakma: kısa parlama.
            p.Emitting = false;
            float b = Mathf.Clamp((t - sure) / 0.16f, 0f, 1f);
            top.Scale = Vector3.One * Mathf.Lerp(1f, 1.9f, b);
            tm.AlbedoColor = tm.AlbedoColor with { A = 0.85f * (1f - b) };
            hale.Scale = Vector3.One * Mathf.Lerp(0.6f, 1.6f, b);
            hm.AlbedoColor = hm.AlbedoColor with { A = 0.5f * (1f - b) };
            top.Visible = b < 1f;
            hale.Visible &= b < 1f;
        };
    }

    /// Kutsal Işık: hedefe gökten inen altın ışın (0,5 sn), ayağında altın halka, yükselen parıltılar.
    /// sonuk: hedef dirençli (soluk ve küçük).
    public static void KutsalIsik(Node3D hedef, float boy, bool sonuk, bool kritik)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        var c = Sonuk(KutsalRenk, sonuk);
        float k = (sonuk ? 0.7f : 1f) * (kritik ? 1.3f : 1f);
        var o = Kok(hedef, Vector3.Zero, 0.75f, "KutsalIsik", topLevel: false);
        float h = boy + 6f;
        // Katkılı karışımda açık gökte beyaza kaçmasın diye ışın doygun turuncu-altın, çekirdek açık altın.
        var (isin, im) = Pano(o, new Vector2(1.1f * k, h), Sonuk(new Color(1f, 0.68f, 0.18f), sonuk), BaseMaterial3D.BillboardModeEnum.FixedY);
        isin.Position = new Vector3(0, h * 0.5f, 0);
        var (ic, icm) = Pano(o, new Vector2(0.32f * k, h), Sonuk(new Color(1f, 0.9f, 0.55f), sonuk), BaseMaterial3D.BillboardModeEnum.FixedY);
        ic.Position = isin.Position;
        var (halka, hm) = Pano(o, Vector2.One * 1.6f * k, c, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        halka.RotationDegrees = new Vector3(-90, 0, 0);
        halka.Position = new Vector3(0, 0.06f, 0);
        var p = Parcacik(o, N(sonuk ? 10 : 20), 0.6f, 0.1f, new Color(1f, 1f, 0.85f), c with { A = 0.7f }, tekSefer: true, yerel: true, add: true);
        p.Position = new Vector3(0, 0.1f, 0);
        p.Explosiveness = 0.6f;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = 0.5f * k;
        p.EmissionRingInnerRadius = 0.2f;
        p.EmissionRingHeight = 0.1f;
        p.Direction = Vector3.Up;
        p.Spread = 10f;
        p.InitialVelocityMin = 1.5f;
        p.InitialVelocityMax = 3f;
        p.Gravity = Vector3.Zero;
        o.Tik = (r, t) =>
        {
            // İnen ışın: ilk 0,08 sn'de genişler, 0,5 sn'de incelip söner.
            float a = Mathf.Clamp(t / 0.5f, 0f, 1f);
            float gen = t < 0.08f ? t / 0.08f : 1f - a * 0.6f;
            isin.Scale = new Vector3(gen, 1f, 1f);
            ic.Scale = new Vector3(gen, 1f, 1f);
            im.AlbedoColor = im.AlbedoColor with { A = (1f - a) * 0.5f };
            icm.AlbedoColor = icm.AlbedoColor with { A = (1f - a) * 0.65f };
            isin.Visible = ic.Visible = a < 1f;
            float b = Mathf.Clamp(t / 0.6f, 0f, 1f);
            halka.Scale = Vector3.One * Mathf.Lerp(0.4f, 1.2f, Mathf.Sqrt(b));
            hm.AlbedoColor = hm.AlbedoColor with { A = 1f - b * b };
            halka.Visible = b < 1f;
        };
    }

    /// Mana Kalkanı: karakteri saran mavi küre (Stil/efekt_kalkan.gdshader) aşağıdan yukarı kurulur, bir an parlar, 0,9 sn'de söner.
    public static void ManaKalkani(Node3D govde, float boy)
    {
        if (!GodotObject.IsInstanceValid(govde)) return;
        var o = Kok(govde, new Vector3(0, boy * 0.5f, 0), 1f, "ManaKalkani", topLevel: false);
        float r = Mathf.Max(0.8f, boy * 0.62f);
        var km = new ShaderMaterial { Shader = Golgelendirici("efekt_kalkan"), RenderPriority = Ustte };
        km.SetShaderParameter("renk", ManaRenk with { A = 1f });
        var kure = Cisim(KalkanKure, km);
        o.AddChild(kure);
        var p = Parcacik(o, N(16), 0.5f, 0.08f, ManaRenk.Lightened(0.5f), ManaRenk with { A = 0.6f }, tekSefer: true, yerel: true, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.SphereSurface;
        p.EmissionSphereRadius = r;
        p.Spread = 180f;
        p.InitialVelocityMin = p.InitialVelocityMax = 0.3f;
        p.Gravity = Vector3.Zero;
        o.Tik = (rr, t) =>
        {
            float a = Mathf.Clamp(t / 0.9f, 0f, 1f);
            float s = t < 0.15f ? Mathf.Lerp(0.6f, 1.05f, t / 0.15f) : 1.05f - 0.05f * a;
            kure.Scale = new Vector3(0.82f, 1f, 0.82f) * r * s;
            km.SetShaderParameter("acilis", Mathf.Clamp(t / 0.25f, 0f, 1f));
            km.SetShaderParameter("guc", t < 0.3f ? 1f : 1f - (a - 0.33f) / 0.67f);
            kure.Visible = a < 1f;
        };
    }

    static readonly Color IsinlanmaRenk = new(0.62f, 0.5f, 1f);

    /// Işınlanma: çıkılan yerde (cikis, dünyada) yükselen ışık sütunu ve içe çöken parçacıklar; varan: varılan yerde
    /// karakterin ayağında dışa açılan halka ve parıltı (gecikme sonra; sunucu konumu taşıdıktan sonra).
    public static void Isinlanma(Node parent, Vector3 cikis, Node3D varan, float boy, float gecikme)
    {
        var o = Kok(parent, cikis, 0.7f, "IsinlanmaCikis");
        float h = boy + 1.2f;
        var (sutun, sm) = Pano(o, new Vector2(0.9f, h), IsinlanmaRenk, BaseMaterial3D.BillboardModeEnum.FixedY);
        sutun.Position = new Vector3(0, h * 0.5f, 0);
        var p = Parcacik(o, N(20), 0.45f, 0.1f, new Color(0.9f, 0.85f, 1f), IsinlanmaRenk with { A = 0.7f }, add: true);
        p.Position = new Vector3(0, boy * 0.5f, 0);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.7f;
        p.Spread = 180f;
        p.InitialVelocityMin = p.InitialVelocityMax = 0f;
        p.RadialAccelMin = p.RadialAccelMax = -9f;
        p.Gravity = new Vector3(0, 1.5f, 0);
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.45f, 0f, 1f);
            sutun.Scale = new Vector3(1f - a * 0.85f, 1f + a * 0.4f, 1f);
            sm.AlbedoColor = sm.AlbedoColor with { A = 0.75f * (1f - a) };
            sutun.Visible = a < 1f;
        };
        if (!GodotObject.IsInstanceValid(varan)) return;
        var tree = varan.GetTree();
        if (tree == null) return;
        tree.CreateTimer(gecikme).Timeout += () =>
        {
            if (!GodotObject.IsInstanceValid(varan)) return;
            var v = Kok(varan, new Vector3(0, 0.06f, 0), 0.6f, "IsinlanmaVaris", topLevel: false);
            var (halka, hm) = Pano(v, Vector2.One * 1.8f, IsinlanmaRenk, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
            halka.RotationDegrees = new Vector3(-90, 0, 0);
            var (parla, pm) = Pano(v, new Vector2(0.9f, h), IsinlanmaRenk.Lightened(0.3f), BaseMaterial3D.BillboardModeEnum.FixedY);
            parla.Position = new Vector3(0, h * 0.5f, 0);
            var q = Parcacik(v, N(14), 0.4f, 0.09f, new Color(0.9f, 0.85f, 1f), IsinlanmaRenk with { A = 0.6f }, yerel: true, add: true);
            q.Position = new Vector3(0, boy * 0.5f, 0);
            q.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
            q.EmissionSphereRadius = 0.2f;
            q.Spread = 180f;
            q.InitialVelocityMin = 2f;
            q.InitialVelocityMax = 3.5f;
            q.DampingMin = q.DampingMax = 5f;
            q.Gravity = Vector3.Zero;
            v.Tik = (r, t) =>
            {
                float a = Mathf.Clamp(t / 0.5f, 0f, 1f);
                halka.Scale = Vector3.One * Mathf.Lerp(0.3f, 1.3f, Mathf.Sqrt(a));
                hm.AlbedoColor = hm.AlbedoColor with { A = 1f - a * a };
                parla.Scale = new Vector3(1f - a, 1f, 1f);
                pm.AlbedoColor = pm.AlbedoColor with { A = 0.7f * (1f - a) };
                halka.Visible = parla.Visible = a < 1f;
            };
        };
    }

    /// Zayıflatma damgası: hedefin üstünden inip ayağına doğru daralan halka (0,6 sn) ve birkaç parıltı. eritme (Zırh
    /// Eritme): turuncu, gövdeden aşağı akan erimiş damlalar.
    public static void Damga(Node3D hedef, float boy, Color c, bool eritme)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        var o = Kok(hedef, Vector3.Zero, 0.95f, "Damga", topLevel: false);
        var (halka, hm) = Pano(o, Vector2.One * 1.5f, c, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        halka.RotationDegrees = new Vector3(-90, 0, 0);
        var p = Parcacik(o, N(eritme ? 22 : 12), eritme ? 0.7f : 0.5f, eritme ? 0.11f : 0.08f,
            eritme ? new Color(1f, 0.85f, 0.35f) : c.Lightened(0.35f), eritme ? new Color(0.6f, 0.12f, 0.02f, 0.9f) : c with { A = 0.6f },
            tekSefer: true, yerel: true, add: !eritme);
        p.Position = new Vector3(0, boy * 0.65f, 0);
        p.Explosiveness = eritme ? 0.3f : 0.7f;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = new Vector3(0.25f, boy * 0.25f, 0.25f);
        p.Spread = eritme ? 5f : 180f;
        p.Direction = Vector3.Down;
        p.InitialVelocityMin = eritme ? 0.2f : 0.5f;
        p.InitialVelocityMax = eritme ? 0.6f : 1.5f;
        p.Gravity = eritme ? new Vector3(0, -5f, 0) : Vector3.Zero;
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.6f, 0f, 1f);
            halka.Position = new Vector3(0, Mathf.Lerp(boy + 0.3f, 0.08f, a * a), 0);
            halka.Scale = Vector3.One * Mathf.Lerp(1.1f, 0.55f, a);
            hm.AlbedoColor = hm.AlbedoColor with { A = a < 0.8f ? 0.9f : 0.9f * (1f - a) / 0.2f };
            halka.Visible = a < 1f;
        };
    }
}
