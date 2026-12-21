// Buff/debuff işaretleri ve özel saldırı efektleri (animasyon ve efekt yol haritası 5. aşama, 0.121.0).
//
// İşaretler: etki sürdükçe karakterin (ya da canavarın) üstünde kalan küçük, sakin efektler; etki bitince kalkar
// (DurumIsaretleri, RemoteEntity/LocalPlayer etki listesi değişince çağırır). Adın üstündeki simge ve süre yine durur;
// işaret, simgeyi okumadan da ne olduğunu gösterir.
//   Debuff (baş hizası ya da ayak):
//     sersem: başın üstünde dönen üç sarı yıldız      kor: başın çevresinde mor duman
//     susturma: başın üstünde dönen kırmızı halka      yavas: ayakta yavaş dönen gri-mavi halka
//     kok: ayakta yeşil-kahve halka                    iyilestirme_azaltma (zehir): yükselen yeşil kabarcıklar
//     zirh (Zırh Eritme, Zayıflatan Kesik): gövdeden damlayan turuncu erimiş damlalar
//   Buff (bel ya da ayak):
//     saldiri (Savaş Narası): ayakta nabız gibi atan kırmızı-turuncu halka
//     alinan_hasar (Kalkan Duruşu): belde dönen çelik grisi halka
//     kalkan (Işık Kalkanı): belde dönen altın halka     mana_kalkani: belde dönen mavi halka
//     sifaci_can, sifaci_defans, dayaniklilik (Sağlıkçı buff'ları): çevresinde yavaşça yükselen altın parıltılar
//     kontrol_bagisikligi (Demir İrade): ayakta gümüş halka
//     gorunmez (Gölgeye Karış): ayağında koyu duman
// Bütçe: kişi başına en çok 4 işaret (önce kontrol etkileri), her biri 1-3 pano ya da en çok 8 parçacık; kameradan
// 30 m'den uzakta gizlenir. Don (buz kabuğu) ayrı: ElementFx.DonKabugu.
//
// Özel saldırılar (vuruş anında, yakın dövüş ışıltısının yerine):
//   Atılım: hedefin ayağında şok dalgası ve toz.   Yer Sarsıntısı: savaşçının çevresinde 5 m'lik toz ve çatlak halkası.
//   Arkadan Vuruş: kızıl hilal kesik.               Gölge Vuruşu: mor-siyah hilal ve duman.
//   Kör Eden Toz: hedefin başında sarımsı toz bulutu.

using System;
using System.Collections.Generic;
using Godot;

/// Süren bir işaretin düğümü (FxOmur gibi ama süresiz; efekt bütçesine sayılmaz).
public partial class IsaretNode : Node3D
{
    public Action<IsaretNode, float> Tik;
    float _t;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        Tik?.Invoke(this, _t);
    }
}

/// Bir varlığın üstündeki buff/debuff işaretleri. Uygula: etki listesi değişince çağrılır.
public partial class DurumIsaretleri : Node3D
{
    public const int Azami = 4;
    public const float UzakSinir = 30f;
    readonly Dictionary<string, Node3D> _var = new();
    float _boy;
    double _bak;

    /// Sahibin "Durumlar" çocuğunu (yoksa kurar) etki listesine göre günceller. olu: hepsi kalkar.
    public static void Uygula(Node3D sahip, IEnumerable<string> fx, float boy, bool olu)
    {
        if (!GodotObject.IsInstanceValid(sahip)) return;
        var d = sahip.GetNodeOrNull<DurumIsaretleri>("Durumlar");
        if (d == null)
        {
            if (olu || fx == null) return;
            d = new DurumIsaretleri { Name = "Durumlar" };
            sahip.AddChild(d);
        }
        d.Guncelle(olu ? null : fx, boy);
    }

    /// Ekrandaki işaretlerin kodları (deneme için).
    public IEnumerable<string> Kodlar => _var.Keys;

    void Guncelle(IEnumerable<string> fx, float boy)
    {
        var istenen = new List<string>();
        if (fx != null)
            foreach (var k in ElementFx.IsaretSirasi)
                foreach (var f in fx)
                    if (f == k && istenen.Count < Azami && !istenen.Contains(k)) istenen.Add(k);
        if (Mathf.Abs(boy - _boy) > 0.2f)
        {
            foreach (var n in _var.Values) n.QueueFree();
            _var.Clear();
            _boy = boy;
        }
        foreach (var k in new List<string>(_var.Keys))
            if (!istenen.Contains(k))
            {
                _var[k].QueueFree();
                _var.Remove(k);
            }
        foreach (var k in istenen)
        {
            if (_var.ContainsKey(k)) continue;
            var n = ElementFx.Isaret(k, _boy);
            if (n == null) continue;
            AddChild(n);
            _var[k] = n;
        }
    }

    public override void _Process(double delta)
    {
        _bak -= delta;
        if (_bak > 0) return;
        _bak = 0.5;
        var cam = GetViewport()?.GetCamera3D();
        Visible = cam == null || cam.GlobalPosition.DistanceTo(GlobalPosition) < UzakSinir;
    }
}

public static partial class ElementFx
{
    /// İşaretlerin önceliği (en çok DurumIsaretleri.Azami tanesi görünür): önce kontrol etkileri, sonra debuff, sonra buff.
    public static readonly string[] IsaretSirasi =
    {
        "sersem", "susturma", "kor", "kok", "yavas", "iyilestirme_azaltma", "zirh",
        "kalkan", "mana_kalkani", "alinan_hasar", "saldiri", "kontrol_bagisikligi", "gorunmez",
        "sifaci_can", "sifaci_defans", "dayaniklilik",
    };

    static readonly Color SersemRenk = new(1f, 0.86f, 0.3f);
    static readonly Color KorRenk = new(0.45f, 0.3f, 0.6f);
    static readonly Color SusturmaRenk = new(1f, 0.38f, 0.32f);
    static readonly Color YavasRenk = new(0.62f, 0.75f, 0.95f);
    static readonly Color KokRenk = new(0.55f, 0.75f, 0.3f);
    static readonly Color ZehirRenk = new(0.45f, 0.95f, 0.3f);
    static readonly Color NaraRenk = new(1f, 0.4f, 0.18f);
    static readonly Color CelikRenk = new(0.78f, 0.82f, 0.88f);
    static readonly Color GumusRenk = new(0.9f, 0.92f, 1f);

    /// Etkinin işareti (sahibin ayak noktasına göre; boy: baş tepesi yüksekliği). İşareti yoksa null.
    public static IsaretNode Isaret(string kod, float boy)
    {
        var o = new IsaretNode { Name = "Isaret_" + kod };
        switch (kod)
        {
            case "sersem": Yildizlar(o, boy); break;
            case "susturma": DonenHalka(o, boy + 0.25f, 0.45f, SusturmaRenk, 2.2f, egik: true); break;
            case "kor": Duman(o, boy - 0.15f, KorRenk, 0.35f); break;
            case "kok": DonenHalka(o, 0.06f, 1.0f, KokRenk, 0.4f); break;
            case "yavas": DonenHalka(o, 0.06f, 1.1f, YavasRenk, 0.5f); break;
            case "iyilestirme_azaltma": Kabarcik(o, boy, ZehirRenk); break;
            case "zirh": Damla(o, boy, ErimeRenk); break;
            case "saldiri": Nabiz(o, NaraRenk); break;
            case "alinan_hasar": DonenHalka(o, boy * 0.5f, 0.8f, CelikRenk, 1.2f); break;
            case "kalkan": DonenHalka(o, boy * 0.5f, 0.85f, KutsalRenk, 1.4f); break;
            case "mana_kalkani": DonenHalka(o, boy * 0.5f, 0.85f, ManaRenk, -1.4f); break;
            case "kontrol_bagisikligi": DonenHalka(o, 0.06f, 0.95f, GumusRenk, 0.8f); break;
            case "gorunmez": Duman(o, 0.25f, new Color(0.15f, 0.12f, 0.2f), 0.45f); break;
            case "sifaci_can":
            case "sifaci_defans":
            case "dayaniklilik": Parilti(o, boy, KutsalRenk); break;
            default:
                o.Free();
                return null;
        }
        return o;
    }

    /// Yerel parçacık yayıcı, süren (işaretler için).
    static CpuParticles3D SurenParcacik(Node3D o, int n, float omur, float boyut, Color bas, Color son, bool add = true)
    {
        var p = Parcacik(o, n, omur, boyut, bas, son, tekSefer: false, yerel: true, add: add);
        p.Explosiveness = 0f;
        return p;
    }

    /// Başın üstünde dönen üç yıldız (sersem).
    static void Yildizlar(IsaretNode o, float boy)
    {
        var halka = new Node3D { Position = new Vector3(0, boy + 0.18f, 0) };
        o.AddChild(halka);
        for (int i = 0; i < 3; i++)
        {
            var yildiz = new Node3D();
            halka.AddChild(yildiz);
            float a = i * Mathf.Tau / 3f;
            yildiz.Position = new Vector3(Mathf.Cos(a) * 0.32f, 0, Mathf.Sin(a) * 0.32f);
            var (y1, _) = Pano(yildiz, new Vector2(0.2f, 0.05f), SersemRenk);
            var (y2, _) = Pano(yildiz, new Vector2(0.05f, 0.2f), SersemRenk);
            Pano(yildiz, Vector2.One * 0.14f, SersemRenk with { A = 0.7f });
        }
        o.Tik = (r, t) =>
        {
            halka.Rotation = new Vector3(0, t * 3.2f, 0);
            halka.Position = new Vector3(0, boy + 0.18f + 0.04f * Mathf.Sin(t * 5f), 0);
        };
    }

    /// Yatay (egik: biraz yatık) dönen halka; hiz radyan/sn (eksi: ters yön). Hafif nabız.
    static void DonenHalka(IsaretNode o, float y, float cap, Color c, float hiz, bool egik = false)
    {
        var (h, m) = Pano(o, Vector2.One * cap, c, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        h.Position = new Vector3(0, y, 0);
        float yatik = egik ? 0.35f : 0f;
        o.Tik = (r, t) =>
        {
            h.Rotation = new Vector3(-Mathf.Pi / 2 + yatik, t * hiz, 0);
            m.AlbedoColor = m.AlbedoColor with { A = 0.55f + 0.2f * Mathf.Sin(t * 3f) };
        };
    }

    /// Ayakta nabız gibi büyüyüp sönen halka (Savaş Narası).
    static void Nabiz(IsaretNode o, Color c)
    {
        var (h, m) = Pano(o, Vector2.One * 1.2f, c, BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        h.Position = new Vector3(0, 0.07f, 0);
        h.RotationDegrees = new Vector3(-90, 0, 0);
        var p = SurenParcacik(o, N(6), 0.8f, 0.08f, c.Lightened(0.3f), c with { A = 0.5f });
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = 0.45f;
        p.EmissionRingInnerRadius = 0.3f;
        p.EmissionRingHeight = 0.05f;
        p.Direction = Vector3.Up;
        p.Spread = 10f;
        p.InitialVelocityMin = 0.6f;
        p.InitialVelocityMax = 1.2f;
        p.Gravity = Vector3.Zero;
        o.Tik = (r, t) =>
        {
            float a = Mathf.PosMod(t, 1.1f) / 1.1f;
            h.Scale = Vector3.One * Mathf.Lerp(0.6f, 1.2f, a);
            m.AlbedoColor = m.AlbedoColor with { A = 0.8f * (1f - a) };
        };
    }

    /// Yavaşça dönen duman (körlük başta, görünmezlik ayakta).
    static void Duman(IsaretNode o, float y, Color c, float r)
    {
        var p = SurenParcacik(o, N(8), 1.2f, 0.32f, c with { A = 0.55f }, c with { A = 0.25f }, add: false);
        p.Position = new Vector3(0, y, 0);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = r;
        p.Spread = 180f;
        p.InitialVelocityMin = 0.05f;
        p.InitialVelocityMax = 0.2f;
        p.TangentialAccelMin = p.TangentialAccelMax = 0.8f;
        p.Gravity = new Vector3(0, 0.15f, 0);
    }

    /// Yükselen kabarcıklar (zehir).
    static void Kabarcik(IsaretNode o, float boy, Color c)
    {
        var p = SurenParcacik(o, N(7), 1.1f, 0.07f, c.Lightened(0.2f), c with { A = 0.4f });
        p.Position = new Vector3(0, boy * 0.35f, 0);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = new Vector3(0.25f, boy * 0.25f, 0.25f);
        p.Direction = Vector3.Up;
        p.Spread = 15f;
        p.InitialVelocityMin = 0.3f;
        p.InitialVelocityMax = 0.6f;
        p.Gravity = Vector3.Zero;
    }

    /// Gövdeden damlayan erimiş damlalar (zırh zayıflaması).
    static void Damla(IsaretNode o, float boy, Color c)
    {
        var p = SurenParcacik(o, N(6), 0.7f, 0.07f, new Color(1f, 0.8f, 0.35f), new Color(0.6f, 0.15f, 0.03f, 0.8f), add: false);
        p.Position = new Vector3(0, boy * 0.6f, 0);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = new Vector3(0.22f, boy * 0.18f, 0.22f);
        p.Direction = Vector3.Down;
        p.Spread = 5f;
        p.InitialVelocityMin = 0.1f;
        p.InitialVelocityMax = 0.3f;
        p.Gravity = new Vector3(0, -4f, 0);
    }

    /// Çevresinde yavaşça yükselen altın parıltılar (Sağlıkçı buff'ları).
    static void Parilti(IsaretNode o, float boy, Color c)
    {
        var p = SurenParcacik(o, N(6), 1.6f, 0.06f, c.Lightened(0.35f), c with { A = 0.5f });
        p.Position = new Vector3(0, 0.2f, 0);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = 0.5f;
        p.EmissionRingInnerRadius = 0.35f;
        p.EmissionRingHeight = boy * 0.6f;
        p.Direction = Vector3.Up;
        p.Spread = 5f;
        p.InitialVelocityMin = 0.25f;
        p.InitialVelocityMax = 0.45f;
        p.Gravity = Vector3.Zero;
    }

    // ------------------------------------------------------------ özel saldırılar

    static readonly Color ArkadanRenk = new(0.9f, 0.12f, 0.15f);
    static readonly Color GolgeRenk = new(0.42f, 0.2f, 0.6f);
    static readonly Color TozRenk = new(0.82f, 0.74f, 0.52f);

    /// Vuruş anında yakın dövüş ışıltısının yerine geçen özel efekt; skill özel değilse false (ışıltı çizilsin).
    public static bool OzelVurus(Node parent, string skillId, Node3D hedef, float boy, bool kritik)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return false;
        var gogus = hedef.GlobalPosition + Vector3.Up * boy * 0.6f;
        switch (skillId)
        {
            case "atilim": Sok(parent, hedef.GlobalPosition, kritik); return true;
            case "arkadan_vurus": Hilal(parent, gogus, ArkadanRenk, kritik, false); return true;
            case "golge_vurusu": Hilal(parent, gogus, GolgeRenk, kritik, true); return true;
            default: return false;
        }
    }

    /// Hilal kesik: hedefin göğsünde çapraz uzanan, hızla açılıp sönen yay; golge: arkasında mor-siyah duman.
    static void Hilal(Node parent, Vector3 pos, Color c, bool kritik, bool golge)
    {
        float k = kritik ? 1.35f : 1f;
        var o = Kok(parent, pos, 0.6f, "Hilal");
        var kol = new Node3D();
        o.AddChild(kol);
        var (h, m) = Pano(kol, new Vector2(1.1f, 0.7f) * k, c, BaseMaterial3D.BillboardModeEnum.Enabled, HalkaDoku());
        h.Position = new Vector3(0, -0.15f, 0);
        var (cizgi, cm) = Pano(kol, new Vector2(1.0f * k, 0.06f), c.Lightened(0.45f));
        float aci = (float)GD.RandRange(-0.9, -0.4);
        h.Rotation = cizgi.Rotation = new Vector3(0, 0, aci);
        if (golge)
        {
            var d = Parcacik(o, N(10), 0.6f, 0.3f, c with { A = 0.6f }, new Color(0.08f, 0.05f, 0.1f, 0.4f));
            d.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
            d.EmissionSphereRadius = 0.25f;
            d.Spread = 180f;
            d.InitialVelocityMin = 0.4f;
            d.InitialVelocityMax = 1.2f;
            d.DampingMin = d.DampingMax = 2f;
            d.Gravity = new Vector3(0, 0.4f, 0);
        }
        var p = Parcacik(o, N(10), 0.3f, 0.08f, c.Lightened(0.4f), c with { A = 0.8f }, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.1f;
        p.Spread = 180f;
        p.InitialVelocityMin = 2f;
        p.InitialVelocityMax = 4f;
        p.DampingMin = p.DampingMax = 7f;
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.25f, 0f, 1f);
            kol.Scale = new Vector3(Mathf.Lerp(0.4f, 1.15f, Mathf.Sqrt(a)), 1f, 1f);
            m.AlbedoColor = m.AlbedoColor with { A = 0.9f * (1f - a * a) };
            cm.AlbedoColor = cm.AlbedoColor with { A = 1f - a };
            h.Visible = cizgi.Visible = a < 1f;
        };
    }

    /// Şok dalgası (Atılım): hedefin ayağında hızla açılan toz halkası ve yere savrulan toz.
    static void Sok(Node parent, Vector3 ayak, bool kritik)
    {
        float k = kritik ? 1.3f : 1f;
        var o = Kok(parent, ayak + Vector3.Up * 0.06f, 0.7f, "Sok");
        var (h, m) = Pano(o, Vector2.One * 2.2f * k, new Color(1f, 0.9f, 0.7f), BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        h.RotationDegrees = new Vector3(-90, 0, 0);
        TozHalkasi(o, 0.4f, 12, k);
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.35f, 0f, 1f);
            h.Scale = Vector3.One * Mathf.Lerp(0.2f, 1f, Mathf.Sqrt(a));
            m.AlbedoColor = m.AlbedoColor with { A = 0.85f * (1f - a) };
            h.Visible = a < 1f;
        };
    }

    /// Yerden dışa savrulan toz (r: başlangıç yarıçapı).
    static void TozHalkasi(Node3D o, float r, int n, float k)
    {
        var p = Parcacik(o, N(n), 0.7f, 0.35f * k, TozRenk with { A = 0.7f }, TozRenk.Darkened(0.3f) with { A = 0.3f });
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = r;
        p.EmissionRingInnerRadius = r * 0.7f;
        p.EmissionRingHeight = 0.05f;
        p.Direction = new Vector3(0, 0.3f, 0);
        p.Spread = 80f;
        p.RadialAccelMin = p.RadialAccelMax = 6f * k;
        p.InitialVelocityMin = 0.5f;
        p.InitialVelocityMax = 1.2f;
        p.DampingMin = p.DampingMax = 3f;
        p.Gravity = new Vector3(0, -1f, 0);
    }

    /// Yer Sarsıntısı: savaşçının çevresinde (yaricap m) açılan çatlak halkası, dalga ve toz.
    public static void YerSarsintisi(Node parent, Vector3 merkez, float yaricap)
    {
        var o = Kok(parent, merkez + Vector3.Up * 0.06f, 0.9f, "YerSarsintisi");
        var (dalga, dm) = Pano(o, Vector2.One * yaricap * 2f, new Color(1f, 0.85f, 0.6f), BaseMaterial3D.BillboardModeEnum.Disabled, HalkaDoku());
        dalga.RotationDegrees = new Vector3(-90, 0, 0);
        // Çatlaklar: merkezden dışa uzanan koyu ince çizgiler.
        var catlak = new Node3D();
        o.AddChild(catlak);
        var cms = new List<StandardMaterial3D>();
        for (int i = 0; i < 7; i++)
        {
            var (c, cm) = Pano(catlak, new Vector2(0.08f, yaricap * 0.8f), new Color(0.2f, 0.12f, 0.06f, 0.85f),
                BaseMaterial3D.BillboardModeEnum.Disabled);
            cm.BlendMode = BaseMaterial3D.BlendModeEnum.Mix;
            float a = i * Mathf.Tau / 7f + (float)GD.RandRange(-0.2, 0.2);
            c.Rotation = new Vector3(-Mathf.Pi / 2, a, 0);
            c.Position = new Vector3(Mathf.Sin(a), 0.01f, Mathf.Cos(a)) * yaricap * 0.45f;
            cms.Add(cm);
        }
        TozHalkasi(o, 0.8f, 20, 1.3f);
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.4f, 0f, 1f);
            dalga.Scale = Vector3.One * Mathf.Lerp(0.15f, 1f, Mathf.Sqrt(a));
            dm.AlbedoColor = dm.AlbedoColor with { A = 0.8f * (1f - a) };
            dalga.Visible = a < 1f;
            catlak.Scale = Vector3.One * Mathf.Clamp(t / 0.12f, 0f, 1f);
            float b = Mathf.Clamp((t - 0.45f) / 0.4f, 0f, 1f);
            foreach (var cm in cms) cm.AlbedoColor = cm.AlbedoColor with { A = 0.85f * (1f - b) };
        };
    }

    /// Kör Eden Toz: hedefin başında patlayan sarımsı toz bulutu.
    public static void TozBulutu(Node3D hedef, float boy)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        var o = Kok(hedef, new Vector3(0, boy - 0.1f, 0), 1.1f, "TozBulutu", topLevel: false);
        var p = Parcacik(o, N(16), 0.9f, 0.4f, TozRenk with { A = 0.75f }, TozRenk.Darkened(0.2f) with { A = 0.3f }, yerel: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.15f;
        p.Spread = 180f;
        p.InitialVelocityMin = 1f;
        p.InitialVelocityMax = 2f;
        p.DampingMin = p.DampingMax = 4f;
        p.Gravity = new Vector3(0, -0.3f, 0);
    }
}
