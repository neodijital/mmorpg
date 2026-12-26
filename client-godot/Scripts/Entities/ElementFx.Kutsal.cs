// Sağlıkçı'nın özel efektleri (0.200.0). İyileştirme yeşil, güçlendirme altın, zayıflatma mor/gri: renk işi, biçim skill'i
// anlatır (haç can, kalkan savunma, mühür alan, yarılan kalkan bozulan buff). Parçalar ElementFx.Ozel.cs'te.

using System;
using Godot;
using Mmo.Net.Proto;

public static partial class ElementFx
{
    static readonly Color SifaKoyu = new(0.25f, 0.95f, 0.45f);
    static readonly Color HalsizRenk = new(0.5f, 0.66f, 1f);

    /// Kutsal Alan'ın yerde kaldığı süre (sn): yetenekler.yaml → kutsal_alan.sure ile aynı.
    const float KutsalAlanSuresi = 10f;

    /// Kullananın çevresindeki ya da dostun üstündeki kutsal skill; değilse false.
    static bool KutsalAni(Node parent, SkillDef sk, Node3D k, float boy, Node3D h, float hboy)
    {
        var kisi = h ?? k;
        float b = h != null ? hboy : boy;
        switch (sk.Id)
        {
            case "toplu_sifa":
                Muhur(parent, k.GlobalPosition, sk.Radius, SifaKoyu, 1.3f);
                Dalga(parent, k.GlobalPosition, sk.Radius, new Color(0.62f, 1f, 0.7f), 0.6f);
                return true;
            case "kutsal_alan": Muhur(parent, k.GlobalPosition, sk.Radius, new Color(1f, 0.72f, 0.22f), KutsalAlanSuresi); return true;
            case "kutsama": Destek(kisi, b, AltinRenk, 1); return true;
            case "koruma_duasi": Destek(kisi, b, AltinRenk, 0); return true;
            case "isik_kalkani": IsikKalkani(kisi, b); return true;
            case "arindirma": Arindirma(kisi, b); return true;
            case "lanet": Muhur(parent, kisi.GlobalPosition, 1.5f, new Color(0.75f, 0.25f, 1f), 1.1f, 5); return true;
            case "halsizlik": Muhur(parent, kisi.GlobalPosition, 1.5f, HalsizRenk, 1.1f, 5); return true;
            case "zirh_eritme": Simge(kisi, b * 0.62f, 1.05f, 3, ErimeRenk, 0.9f); return true;
            case "buyu_bozma": Simge(kisi, b * 0.62f, 1.1f, 3, ZayiflatmaRenk, 0.9f); return true;
            default: return false;
        }
    }

    /// Dosta güçlendirme: ayaktan yükselen altın sütun ve başın üstünde simge (haç: can, kalkan: savunma).
    static void Destek(Node3D kisi, float boy, Color c, int sekil)
    {
        IsikSutunu(kisi, 0.62f, boy + 0.7f, c, 0.95f);
        Simge(kisi, boy + 0.45f, 0.62f, sekil, c, 1.1f);
    }

    static void IsikSutunu(Node3D kisi, float r, float h, Color c, float sure, bool iner = false)
    {
        if (!GodotObject.IsInstanceValid(kisi)) return;
        var o = Kok(kisi, Vector3.Zero, sure + 0.3f, "IsikSutunu", topLevel: false);
        var (mi, m) = Sutun(o, r, h, c, iner);
        var (halka, hm) = Pano(o, Vector2.One * r * 3.2f, c, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        halka.RotationDegrees = new Vector3(-90, 0, 0);
        halka.Position = new Vector3(0, 0.12f, 0);
        Yukselen(o, 12, c, r * 0.9f, 2.2f, sure);
        o.Tik = (n, t) =>
        {
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            m.SetShaderParameter("ilerleme", a);
            halka.Scale = Vector3.One * Mathf.Lerp(0.5f, 1.15f, Mathf.Sqrt(a));
            hm.AlbedoColor = hm.AlbedoColor with { A = 1f - a * a };
            mi.Visible = halka.Visible = a < 1f;
        };
    }

    /// İyileştirme hedefe ulaştı: ayaktan yükselen yeşil sütun, halka ve başın üstünde küçük haç. diriltme: gökten inen
    /// altın sütun, yerde mühür.
    public static void Sifa(Node3D hedef, float boy, bool diriltme)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        if (diriltme)
        {
            IsikSutunu(hedef, 0.95f, 5.5f, AltinRenk, 1.4f, iner: true);
            Muhur(hedef.GetParent(), hedef.GlobalPosition, 1.8f, AltinRenk, 1.8f);
            return;
        }
        IsikSutunu(hedef, 0.55f, boy + 0.5f, SifaKoyu, 0.75f);
        Aydinlat(hedef.GlobalPosition + Vector3.Up * 1.2f, SifaKoyu, 5f, 0.8f, 3f);
        Simge(hedef, boy + 0.4f, 0.5f, 1, SifaKoyu, 0.8f);
    }

    /// Kutsal Alan'ın iki saniyede bir gelen iyileştirmesi: yalnız yükselen parıltı.
    public static void SifaTik(Node3D hedef)
    {
        if (GodotObject.IsInstanceValid(hedef)) Yukselen(Kok(hedef, Vector3.Zero, 1f, "SifaTik", topLevel: false), 9, SifaKoyu, 0.5f, 2.2f);
    }

    /// Işık Kalkanı: dostu saran altın kabuk ve göğüste kalkan simgesi.
    static void IsikKalkani(Node3D kisi, float boy)
    {
        Kabuk(kisi, boy, new Color(1f, 0.8f, 0.36f), 1f);
        Simge(kisi, boy * 0.6f, 0.85f, 0, AltinRenk, 1f);
    }

    /// Arındırma: ayaktan başa çıkan beyaz halka, ardında dökülen kir gibi koyu duman.
    static void Arindirma(Node3D kisi, float boy)
    {
        var beyaz = new Color(0.8f, 0.97f, 1f);
        var o = Kok(kisi, Vector3.Zero, 1.1f, "Arindirma", topLevel: false);
        var (halka, hm) = Pano(o, Vector2.One * 1.7f, beyaz, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        halka.RotationDegrees = new Vector3(-90, 0, 0);
        var (mi, m) = Sutun(o, 0.6f, boy + 0.6f, beyaz);
        Yukselen(o, 14, beyaz, 0.55f, 3f, 0.8f);
        o.Tik = (n, t) =>
        {
            float a = Mathf.Clamp(t / 0.7f, 0f, 1f);
            halka.Position = new Vector3(0, Mathf.Lerp(0.1f, boy + 0.25f, a), 0);
            hm.AlbedoColor = hm.AlbedoColor with { A = 1f - a * a * a };
            m.SetShaderParameter("ilerleme", Mathf.Clamp(t / 0.9f, 0f, 1f));
            halka.Visible = a < 1f;
            mi.Visible = t < 0.9f;
        };
    }

    /// Kutsal Darbe: topuzun indiği yerde altın kesik, ışık patlaması ve kısa sütun. arindiran: yatay savuruş, daha küçük.
    static void KutsalVurus(Node parent, Vector3 ayak, Vector3 gogus, bool kritik, bool arindiran)
    {
        float k = (kritik ? 1.25f : 1f) * (arindiran ? 0.85f : 1f);
        Kesik(parent, gogus, AltinRenk, 1.9f * k, arindiran ? 0.15f : 1.4f);
        var o = Kok(parent, Onu(parent, gogus), 0.6f, "KutsalVurus");
        Parla(o, Vector3.Zero, AltinRenk, 1.5f * k, 0.18f);
        Aydinlat(gogus, AltinRenk, 5f, 0.4f, 4f);
        Kivilcim(o, 14, AltinRenk, 6f * k, 0.11f, 0.45f);
        if (!arindiran) Dalga(parent, ayak, 1.7f * k, KutsalRenk, 0.42f);
    }

    /// Seviye atlama (0.211.0): altın sütun, yerde mühür, dışa açılan dalga ve uzun süre yükselen ışıltılar.
    public static void SeviyeAtladi(Node3D kisi, float boy)
    {
        if (!GodotObject.IsInstanceValid(kisi) || !kisi.IsInsideTree()) return;
        IsikSutunu(kisi, 0.85f, boy + 2.6f, AltinRenk, 1.6f);
        Muhur(kisi.GetParent(), kisi.GlobalPosition, 2.2f, AltinRenk, 2f);
        Dalga(kisi.GetParent(), kisi.GlobalPosition, 3.5f, new Color(1f, 0.85f, 0.5f), 0.7f);
        var o = Kok(kisi, Vector3.Zero, 2.4f, "SeviyeAtladi", topLevel: false);
        Parla(o, new Vector3(0, boy * 0.6f, 0), AltinRenk, 3f, 0.45f);
        Aydinlat(kisi.GlobalPosition + Vector3.Up * 1.8f, AltinRenk, 11f, 1.8f, 6f);
        Yukselen(o, 26, AltinRenk, 1.1f, 2.4f, 1.8f, 0.12f);
    }
}
