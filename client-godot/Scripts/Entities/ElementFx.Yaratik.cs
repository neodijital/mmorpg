// Yaratık saldırılarının görünüşü (0.207.0): menzilli yaratık ok, ateş ya da büyü topu atar; vuruş mermi değince olur.
// Yakın dövüşen yaratığın vuruşunda oyuncularınki gibi küçük ışıltı, bossun vuruşunda ayrıca yere yayılan darbe.
// Yalnız görseldir: hasar, menzil ve saldırı hızı sunucudadır (WorldView.ShowCombat çağırır).

using System;
using Godot;

public static partial class ElementFx
{
    public enum YaratikAtisi { Yok, Ok, Ates, Buyu }

    /// Yaratığın uzaktan saldırısının türü ve rengi (server/data/canavarlar.yaml'da menzili 8 m ve üstü olanlar).
    public static (YaratikAtisi tur, Color renk) YaratikAtis(string id) => id switch
    {
        "goblin_okcusu" or "ork_okcusu" or "kabile_okcusu" => (YaratikAtisi.Ok, new Color(1f, 0.9f, 0.7f)),
        "ates_elementali" or "alev_cini" or "kor_lordu" or "kor_bekcisi" => (YaratikAtisi.Ates, Element.Renk(Elem.Alev)),
        "goblin_samani" => (YaratikAtisi.Buyu, new Color(0.55f, 1f, 0.35f)),
        "bataklik_cadisi" => (YaratikAtisi.Buyu, new Color(0.45f, 0.95f, 0.3f)),
        "sis_cadisi" => (YaratikAtisi.Buyu, new Color(0.6f, 0.9f, 1f)),
        "ork_buyucusu" => (YaratikAtisi.Buyu, new Color(0.7f, 0.4f, 1f)),
        "kul_cadisi" => (YaratikAtisi.Buyu, new Color(1f, 0.55f, 0.25f)),
        "iblis_okcusu" => (YaratikAtisi.Buyu, new Color(1f, 0.2f, 0.25f)),
        "ruh_yakan" => (YaratikAtisi.Buyu, new Color(0.35f, 0.6f, 1f)),
        _ => (YaratikAtisi.Yok, Colors.White),
    };

    /// Atılan merminin uçuş süresi (sn).
    public static float YaratikUcus(YaratikAtisi tur, float mesafe) => tur == YaratikAtisi.Ok ? OkUcus(mesafe) : MermiUcus(mesafe);

    /// Yaratığın mermisi: from'dan hedefin göğsüne uçar, hedef kaçarsa izler. isabet: ıskaladıysa mermi sönüp gider.
    public static void YaratikMermisi(Node parent, YaratikAtisi tur, Color renk, Vector3 from, Node3D hedef, float boy, bool isabet, bool kritik)
    {
        if (tur == YaratikAtisi.Yok || !GodotObject.IsInstanceValid(hedef)) return;
        // Iska: merminin yolu hedefin yanından geçer.
        var kay = isabet ? Vector3.Zero : (hedef.GlobalPosition - from).Cross(Vector3.Up).Normalized() * 0.8f;
        var son = hedef.GlobalPosition + Vector3.Up * boy * 0.55f + kay;
        Vector3 Hedef() => GodotObject.IsInstanceValid(hedef) && hedef.IsInsideTree() ? son = hedef.GlobalPosition + Vector3.Up * boy * 0.55f + kay : son;
        if (tur == YaratikAtisi.Ok) { Ok(parent, from, Hedef, isabet ? hedef : null, renk); return; }
        if (tur == YaratikAtisi.Ates)
        {
            Mermi(parent, from, Hedef, Elem.Alev, () => { if (isabet) Carpma(parent, Hedef(), Elem.Alev, sonuk: true, kritik); });
            return;
        }
        BuyuTopu(parent, from, Hedef, renk, () => { if (isabet) BuyuCarpma(parent, Hedef(), renk, kritik); });
    }

    /// Şaman, cadı ve büyücü yaratığın büyü topu: parlak çekirdek, çevresinde renkli ışıma ve arkasında şerit iz.
    static void BuyuTopu(Node parent, Vector3 from, Func<Vector3> to, Color c, Action bitti)
    {
        float sure = MermiUcus(from.DistanceTo(to()));
        var o = Kok(parent, from, sure + 0.35f, "BuyuTopu");
        var top = new Node3D();
        o.AddChild(top);
        var (isima, im) = Pano(top, Vector2.One * 0.85f, c with { A = 0.6f });
        var (cekirdek, _) = Pano(top, Vector2.One * 0.32f, c.Lightened(0.65f));
        var iz = new IzSeridi(o, 0.16f, 0.24f, c, lif: 0.8f);
        var p = Parcacik(top, N(10), 0.35f, 0.09f, c.Lightened(0.3f), c with { A = 0.7f }, tekSefer: false, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.12f;
        p.Spread = 180f;
        p.InitialVelocityMin = 0.2f;
        p.InitialVelocityMax = 0.7f;
        p.Gravity = Vector3.Zero;
        bool vardi = false;
        o.Tik = (k, t) =>
        {
            if (vardi) { iz.Guncelle(default, t, bitti: true); return; }
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            var yer = from.Lerp(to(), a) + Vector3.Up * Mathf.Sin(a * Mathf.Pi) * 0.3f;
            top.GlobalPosition = yer;
            iz.Guncelle(yer, t);
            isima.Scale = Vector3.One * (1f + 0.15f * Mathf.Sin(t * 38f));
            if (a < 1f) return;
            vardi = true;
            isima.Visible = cekirdek.Visible = false;
            p.Emitting = false;
            bitti?.Invoke();
        };
    }

    static void BuyuCarpma(Node parent, Vector3 yer, Color c, bool kritik)
    {
        float k = kritik ? 1.35f : 1f;
        var o = Kok(parent, Onu(parent, yer, 0.3f), 0.6f, "BuyuCarpma");
        Parla(o, Vector3.Zero, c, 1.3f * k, 0.25f);
        Kivilcim(o, 16, c, 3.2f * k);
    }

    /// Yakın dövüşen yaratığın vuruşu: hedefte küçük ışıltı; bossta ayağının altından yayılan darbe ve toz.
    public static void YaratikVurusu(Node parent, Vector3 gogus, Vector3 ayak, Vector3 yon, bool boss, bool kritik)
    {
        Isilti(parent, gogus, boss ? new Color(1f, 0.6f, 0.3f) : new Color(1f, 0.8f, 0.62f), kritik || boss, yon);
        if (!boss) return;
        Dalga(parent, ayak, 2.4f, TozRenk.Lightened(0.15f), 0.45f);
        Toz(parent, ayak + Vector3.Up * 0.06f, 0.7f);
    }

    /// Boss yere yıkıldı (0.215.0): gövdesinden yükselen ışık, geniş dalga ve toz. Ganimeti kesenler uzaktan da görsün.
    public static void BossOlumu(Node3D boss, float boy)
    {
        if (!GodotObject.IsInstanceValid(boss) || !boss.IsInsideTree()) return;
        var parent = boss.GetParent();
        var yer = boss.GlobalPosition;
        float r = Mathf.Clamp(boy * 0.5f, 1.2f, 3.8f);
        var o = Kok(parent, yer, 2.6f, "BossOlumu");
        var (s, sm) = Sutun(o, r * 0.8f, boy + 3f, AltinRenk);
        Yukselen(o, 34, AltinRenk, r, 3.2f, 1.9f, 0.16f);
        Parla(o, new Vector3(0, boy * 0.4f, 0), AltinRenk, boy * 1.6f, 0.5f);
        Aydinlat(yer + Vector3.Up * boy * 0.6f, AltinRenk, 16f, 2.2f, 7f);
        Dalga(parent, yer, 7f, new Color(1f, 0.82f, 0.5f), 0.9f);
        TozHalkasi(o, r, 26, 1.6f);
        o.Tik = (n, t) => { float a = Mathf.Clamp((t - 0.1f) / 1.8f, 0f, 1f); sm.SetShaderParameter("ilerleme", a); s.Visible = a < 1f; };
    }
}
