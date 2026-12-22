// Tanıtım videosu çekimi (sunucusuz, yalnız geliştirme): oyunun kendi haritaları, karakterleri, yaratıkları ve
// efektleriyle sinematik çekimler. Her çekim (TanitimSahneleri.cs) sabit 1/30 sn adımla kare kare çizilir; bu yüzden
// yavaş bilgisayarda da akıcı çıkar. Kurgu, yazı ve ses: tools/tanitim/ (OKU.md).
//   godot --path client-godot --fixed-fps 30 --resolution 1920x1080 -- --oto-test --tanitim --cikti=KLASOR
//     [--cekim=ad1,ad2]   yalnız bu çekimler
//     [--onizle=N]        her N karede bir kare (hızlı deneme; öbür kareler çizilmeden atlanır)
//     [--msaa]            4x kenar yumuşatma (son çekim)
// Çıktı: <KLASOR>/<cekim>/k_00000.jpg ... ve <KLASOR>/<cekim>/sesler.csv (saniye, ses adı, güç).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

/// Bir çekimin sahnesi: oyuncular, kamera, zaman çizelgesi. Koordinatlar haritanın kendi koordinatı (0..1024),
/// yükseklikler yerden; yon: derece, 0 = +Z'ye bakar, 90 = +X'e.
public sealed class TanitimSahnesi
{
    public Node3D Kok;
    public Camera3D Kamera;
    public float OX, OZ;
    /// Çekim saati (video saniyesi) ve sahne saati (ağır çekimde daha yavaş ilerler). Hazırlıkta eksi.
    public float T, S;
    public float Olcek = 1f;
    readonly List<(float t, Action is_)> _olaylar = new();
    readonly List<(float s, Action is_)> _sahneIsleri = new();
    readonly List<Action> _herKare = new();
    readonly List<(float t, Vector3 yer, Vector3 bak, float fov)> _kam = new();
    readonly List<(float t, float guc, float sure)> _sarsinti = new();
    readonly List<(float t, float olcek)> _zaman = new();
    public readonly List<(float t, string ad, float guc)> Sesler = new();
    public readonly RandomNumberGenerator Rng = new() { Seed = 7 };
    /// Kameranın izlediği düğüm varsa bakış ve yer ona göre kaymış olur (kamera noktaları 0,0'a göre verilir).
    public Node3D Izle;
    /// Çimenin merkezi (yoksa kameranın baktığı yer).
    public Vector3? CimenYeri;

    public Vector3 Y(float x, float z, float h = 0f) => new(OX + x, WorldBuilder.GroundHeight(OX + x, OZ + z) + h, OZ + z);
    public static Vector3 Yon(float derece) => new(Mathf.Sin(Mathf.DegToRad(derece)), 0, Mathf.Cos(Mathf.DegToRad(derece)));

    public void An(float t, Action a) => _olaylar.Add((t, a));
    /// Şimdiden s sahne saniyesi sonra.
    public void Sonra(float s, Action a) => _sahneIsleri.Add((S + s, a));
    public void HerKare(Action a) => _herKare.Add(a);
    public void Ses(float t, string ad, float guc = 1f) => Sesler.Add((t, ad, guc));
    public void SesSimdi(string ad, float guc = 1f) => Sesler.Add((T, ad, guc));
    public void Zaman(float t, float olcek) => _zaman.Add((t, olcek));
    public void Sars(float t, float guc, float sure = 0.6f) => _sarsinti.Add((t, guc, sure));
    public void SarsSimdi(float guc, float sure = 0.6f) => _sarsinti.Add((T, guc, sure));

    /// Kamera noktası: x, z, yükseklik; bakılan x, z, yükseklik; görüş açısı.
    public void Kam(float t, float x, float z, float h, float bx, float bz, float bh, float fov = 45f)
    {
        if (Izle != null) _kam.Add((t, new Vector3(x, h, z), new Vector3(bx, bh, bz), fov));
        else _kam.Add((t, Y(x, z, h), Y(bx, bz, bh), fov));
    }

    // ------------------------------------------------------------ oyuncular

    static readonly Dictionary<CharacterClass, string> Kod = new()
    {
        [CharacterClass.ClassWarrior] = "alp", [CharacterClass.ClassRogue] = "akinci", [CharacterClass.ClassMage] = "kam", [CharacterClass.ClassPriest] = "otaci",
    };

    /// set: "efsane" (Dragonlord), "kahraman" (Titan) ya da "" (kendi giysisi).
    public CharacterView Kisi(CharacterClass cls, Faction irk, float x, float z, float yon, string set = "efsane", bool yay = true, int arti = 9, bool kask = true)
    {
        var v = new CharacterView { Name = "Kisi", Yuruyus = CharacterView.YuruyusTuru.Kendi };
        Kok.AddChild(v);
        v.GlobalPosition = Y(x, z);
        v.RotationDegrees = new Vector3(0, yon, 0);
        v.Setup(cls, irk);
        if (set != "")
        {
            string k = set + "_" + Kod[cls] + "_";
            string kaskAdi = cls == CharacterClass.ClassWarrior ? "migferi" : cls == CharacterClass.ClassMage ? "sapkasi" : "basligi";
            v.SetWeapon(k + (cls == CharacterClass.ClassRogue && yay ? "yayi" : "silahi"), arti);
            var g = new List<EquippedItem>
            {
                new() { Slot = EquipSlot.EquipArmor, ItemId = k + "zirhi", Plus = arti },
                new() { Slot = EquipSlot.EquipGloves, ItemId = k + "eldiveni", Plus = arti },
                new() { Slot = EquipSlot.EquipBoots, ItemId = k + "cizmesi", Plus = arti },
            };
            if (kask) g.Add(new EquippedItem { Slot = EquipSlot.EquipHelmet, ItemId = k + kaskAdi, Plus = arti });
            foreach (var e in g) if (GameDB.Item(e.ItemId) == null) GD.PrintErr("[Tanıtım] eşya yok: " + e.ItemId);
            v.SetGear(g);
        }
        return v;
    }

    public MonsterView Yaratik(string id, float x, float z, float yon, float carpan = 1f)
    {
        MonsterDef d = null;
        foreach (var m in GameDB.Onizleme.Monsters) if (m.Id == id) d = m;
        if (d == null) throw new Exception("canavar yok: " + id);
        d = d.Clone();
        d.Scale = (d.Scale > 0 ? d.Scale : 1f) * carpan;
        var v = new MonsterView { Name = "Yaratik" };
        Kok.AddChild(v);
        v.GlobalPosition = Y(x, z);
        v.RotationDegrees = new Vector3(0, yon, 0);
        v.Setup(d);
        YerindeYuru(v);
        return v;
    }

    /// Tripo'nun yürüme ve koşu klipleri kalçayı ileri taşıyor, döngü başa sarınca yaratık geri sıçrıyordu:
    /// konumu Git verdiği için klipteki birikmiş kayma kareler boyunca çıkarılır.
    static void YerindeYuru(Node kok)
    {
        foreach (var n in kok.FindChildren("*", "AnimationPlayer", true, false))
        {
            var ap = (AnimationPlayer)n;
            foreach (var ad in ap.GetAnimationList())
            {
                var kucuk = ad.ToLowerInvariant();
                if (!kucuk.Contains("walk") && !kucuk.Contains("run")) continue;
                var an = ap.GetAnimation(ad);
                for (int iz = 0; iz < an.GetTrackCount(); iz++)
                {
                    int son = an.TrackGetKeyCount(iz) - 1;
                    if (an.TrackGetType(iz) != Animation.TrackType.Position3D || son < 1) continue;
                    var ilk = an.TrackGetKeyValue(iz, 0).AsVector3();
                    var kayma = an.TrackGetKeyValue(iz, son).AsVector3() - ilk;
                    if (kayma.Length() < 0.05f) continue;
                    double t0 = an.TrackGetKeyTime(iz, 0), uz = an.TrackGetKeyTime(iz, son) - t0;
                    for (int k = 1; k <= son; k++)
                        an.TrackSetKeyValue(iz, k, an.TrackGetKeyValue(iz, k).AsVector3() - kayma * (float)((an.TrackGetKeyTime(iz, k) - t0) / uz));
                }
            }
        }
    }

    /// Düğümü sahne saatiyle bas anından başlayarak hedefe yürütür (m/sn); yere basar, gittiği yöne döner.
    public void Git(Node3D n, float bas, float x, float z, float hiz, Action varinca = null)
    {
        Vector3? kalkis = null;
        bool bitti = false;
        _herKare.Add(() =>
        {
            if (bitti || S < bas || !GodotObject.IsInstanceValid(n)) return;
            kalkis ??= n.GlobalPosition;
            var a = kalkis.Value;
            var b = Y(x, z);
            var d = new Vector3(b.X - a.X, 0, b.Z - a.Z);
            float uz = d.Length(), g = (S - bas) * hiz;
            if (n is MonsterView mv) mv.DemoWalk = g < uz;
            if (g >= uz) { bitti = true; g = uz; }
            if (uz > 0.01f)
            {
                var p = a + d / uz * g;
                p.Y = WorldBuilder.GroundHeight(p.X, p.Z);
                n.GlobalPosition = p;
                float hedef = Mathf.Atan2(d.X, d.Z);
                n.Rotation = new Vector3(0, Mathf.LerpAngle(n.Rotation.Y, hedef, 0.2f), 0);
            }
            if (bitti) varinca?.Invoke();
        });
    }

    // ------------------------------------------------------------ dövüş (oyundaki sıra: WorldView)

    static float Boy(Node3D h) => h is MonsterView m ? m.Height : 1.9f;
    static Vector3 Govde(Node3D h, float k) => h.GlobalPosition + Vector3.Up * Boy(h) * k;

    /// v, t anında (video saniyesi) hedefe skill kullanır; efekt klibin vuruş anında çıkar.
    public void Kullan(float t, CharacterView v, string skill, Node3D hedef, bool oldur = false, float guc = 1f)
    {
        An(t, () =>
        {
            v.PlaySkill(skill);
            double at = v.VurusAni(skill);
            float gec = at > 0 ? (float)(at - CharacterView.Saat) : 0.35f;
            var sk = GameDB.Skill(skill);
            bool buyucu = v.Class is CharacterClass.ClassMage or CharacterClass.ClassPriest;
            if (buyucu)
            {
                var renk = ElementFx.BuyuRengi(sk, v.Class == CharacterClass.ClassPriest);
                ElementFx.Hazirlik(v.ElNoktasi(false), renk, gec);
                ElementFx.Hazirlik(v.ElNoktasi(true), renk, gec);
            }
            SesSimdi(v.YayTutuyor ? "yay" : buyucu ? "buyu" : "savurma", 0.6f * guc);
            Sonra(gec, () => Vur(v, skill, hedef, oldur, guc));
        });
    }

    void Vur(CharacterView v, string skill, Node3D hedef, bool oldur, float guc)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        float boy = Boy(hedef);
        var elem = Element.OfSkill(skill);
        var yon = hedef.GlobalPosition - v.GlobalPosition;
        void Isabet()
        {
            if (hedef is MonsterView m) { m.PlayHit(yon, 1f, 0.05f); if (oldur) m.SetDead(true); }
            else if (hedef is CharacterView c) { if (oldur) c.SetDead(true); else c.PlayHit(v.GlobalPosition, 1f); }
        }
        if (skill == "kutsal_isik")
        {
            ElementFx.KutsalIsik(hedef, boy, false, true);
            Isik(Govde(hedef, 0.6f), ElementFx.KutsalRenk, 6f, 9f, 0.5f);
            SesSimdi("kutsal", guc); Isabet();
        }
        else if (v.YayTutuyor)
        {
            int n = skill == "besli_ok" ? 5 : skill == "uclu_ok" ? 3 : 1;
            for (int i = 0; i < n; i++)
            {
                var sap = new Vector3((i - (n - 1) / 2f) * 0.35f, Rng.RandfRange(-0.15f, 0.2f), 0) * Mathf.Min(1.5f, boy * 0.4f);
                var from = v.GlobalPosition + Vector3.Up * 1.45f + yon.Normalized() * 0.6f;
                ElementFx.Ok(Kok, from, () => GodotObject.IsInstanceValid(hedef) ? Govde(hedef, 0.6f) + sap : from + yon, hedef, v.VurusRengi);
            }
            float u = ElementFx.OkUcus(yon.Length());
            Sonra(u, () => { SesSimdi("ok_isabet", guc); Isabet(); });
        }
        else if (elem != Elem.Yok)
        {
            float u = elem == Elem.Yildirim ? 0f : Mathf.Clamp(yon.Length() / 24f, 0.12f, 0.8f);
            ElementFx.Vurus(Kok, () => v.GlobalPosition + Vector3.Up * 1.4f, hedef, boy, elem, true, false, true);
            Sonra(u, () =>
            {
                Isik(Govde(hedef, 0.6f), Element.Renk(elem), 7f, 10f, 0.4f);
                SesSimdi(elem == Elem.Alev ? "ates" : elem == Elem.Buz ? "buz" : "simsek", guc); Isabet();
            });
        }
        else
        {
            if (!ElementFx.OzelVurus(Kok, skill, hedef, boy, true)) ElementFx.Isilti(Kok, Govde(hedef, 0.55f), v.VurusRengi, true, yon);
            Isik(Govde(hedef, 0.55f), v.VurusRengi, 3f, 5f, 0.2f);
            v.Durakla(0.06f);
            SesSimdi("kilic", guc); Isabet();
        }
    }

    /// Kısa parlayan ışık (patlama, büyü).
    public void Isik(Vector3 yer, Color renk, float guc, float menzil, float sure)
    {
        var l = new OmniLight3D { LightColor = renk, LightEnergy = guc, OmniRange = menzil, ShadowEnabled = false };
        Kok.AddChild(l);
        l.GlobalPosition = yer;
        float b = S;
        _herKare.Add(() =>
        {
            if (!GodotObject.IsInstanceValid(l)) return;
            float a = (S - b) / sure;
            if (a >= 1f) { l.QueueFree(); return; }
            l.LightEnergy = guc * (1f - a) * (1f - a);
        });
    }

    public OmniLight3D SabitIsik(Vector3 yer, Color renk, float guc, float menzil)
    {
        var l = new OmniLight3D { LightColor = renk, LightEnergy = guc, OmniRange = menzil };
        Kok.AddChild(l);
        l.GlobalPosition = yer;
        return l;
    }

    /// Yere meteor: düşer, patlar, sarsar.
    public void Meteor(float t, float x, float z, float kx, float kz, float r = 5f, params MonsterView[] olenler) => An(t, () =>
    {
        ElementFx.TanitimMeteor(Kok, Y(x, z), Y(kx, kz), r);
        SesSimdi("meteor_dus", 0.8f);
        Sonra(0.6f, () =>
        {
            SesSimdi("patlama", 1f);
            SarsSimdi(0.35f, 0.7f);
            ElementFx.BuyukPatlama(Kok, Y(x, z), r * 0.85f);
            Isik(Y(x, z, 2f), new Color(1f, 0.55f, 0.2f), 14f, r * 4f, 0.8f);
            foreach (var m in olenler) m.SetDead(true);
        });
    });

    // ------------------------------------------------------------ her kare

    public void Ilerle(float dt)
    {
        T += dt;
        float ol = 1f;
        for (int i = 0; i < _zaman.Count; i++)
        {
            if (T < _zaman[i].t) break;
            float once = i > 0 ? _zaman[i - 1].olcek : 1f;
            ol = Mathf.Lerp(once, _zaman[i].olcek, Mathf.Clamp((T - _zaman[i].t) / 0.12f, 0f, 1f));
        }
        Olcek = ol;
        Engine.TimeScale = ol;
        S += dt * ol;
        CharacterView.DevSaat = 1000 + S;
        for (int i = 0; i < _olaylar.Count; i++)
            if (T >= _olaylar[i].t) { var a = _olaylar[i].is_; _olaylar.RemoveAt(i--); a(); }
        for (int i = 0; i < _sahneIsleri.Count; i++)
            if (S >= _sahneIsleri[i].s) { var a = _sahneIsleri[i].is_; _sahneIsleri.RemoveAt(i--); a(); }
        foreach (var a in _herKare.ToArray()) a();
        KameraYerles();
    }

    void KameraYerles()
    {
        if (_kam.Count == 0) return;
        int n = _kam.Count - 1, i = 0;
        while (i < n - 1 && T >= _kam[i + 1].t) i++;
        var (yer, bak, fov) = (_kam[0].yer, _kam[0].bak, _kam[0].fov);
        if (n > 0)
        {
            float u = Mathf.Clamp((T - _kam[i].t) / Mathf.Max(_kam[i + 1].t - _kam[i].t, 0.001f), 0f, 1f);
            // İki noktalı çekim sabit hızla kayar (kesmede durup kalkmaz); çok noktalıda ara noktalardan yumuşak geçer.
            Vector3 E(Func<int, Vector3> p)
            {
                var a = p(Mathf.Max(i - 1, 0)); var b = p(i); var c = p(i + 1); var d = p(Mathf.Min(i + 2, n));
                float u2 = u * u, u3 = u2 * u;
                return 0.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u2 + (3f * b - a - 3f * c + d) * u3);
            }
            if (n == 1) { yer = _kam[0].yer.Lerp(_kam[1].yer, u); bak = _kam[0].bak.Lerp(_kam[1].bak, u); }
            else { yer = E(k => _kam[k].yer); bak = E(k => _kam[k].bak); }
            fov = Mathf.Lerp(_kam[i].fov, _kam[i + 1].fov, u);
        }
        if (Izle != null) { yer += Izle.GlobalPosition; bak += Izle.GlobalPosition; }
        float zemin = WorldBuilder.GroundHeight(yer.X, yer.Z) + 0.25f;
        if (yer.Y < zemin) yer.Y = zemin;
        Vector3 k2 = default;
        foreach (var (t, guc, sure) in _sarsinti)
        {
            float a = (T - t) / sure;
            if (a < 0 || a >= 1) continue;
            float g = guc * (1f - a) * (1f - a);
            k2 += new Vector3(Mathf.Sin(T * 71f), Mathf.Sin(T * 83f + 1f), Mathf.Sin(T * 59f + 2f)) * g;
        }
        // Elde kamera hissi: çok hafif salınım.
        k2 += new Vector3(Mathf.Sin(T * 1.7f), Mathf.Sin(T * 2.3f + 1f), 0) * 0.012f;
        Kamera.GlobalPosition = yer + k2 * 0.5f;
        if (yer.DistanceSquaredTo(bak) > 0.01f) Kamera.LookAt(bak + k2, Vector3.Up);
        Kamera.Fov = fov;
        if (CameraRig.Instance?.Target is { } h) h.GlobalPosition = CimenYeri ?? yer.Lerp(bak, Mathf.Clamp(9f / Mathf.Max(yer.DistanceTo(bak), 0.1f), 0f, 1f));
    }
}

public partial class WorldBuilder
{
    /// Tanıtım çekimi: bu haritayı kur (oyundaki yükleme yolu; bellekte tek harita kalır).
    public static async Task DevYukle(int id)
    {
        if (_instance._aktif == id) return;
        while (_instance._yukleniyor) await _instance.Kare();
        await _instance.Yukle(Tanim(id));
    }
}

public static partial class ElementFx
{
    /// Gökten çapraz inen, arkasında alev ve duman bırakan meteor (0,6 sn'de yere değer; patlamayı sahne verir).
    public static void TanitimMeteor(Node parent, Vector3 m, Vector3 kaynak, float r)
    {
        const float Dusme = 0.6f;
        var ileri = ((m - kaynak) with { Y = 0 }).Normalized();
        var bas = m + ileri * 9f + ileri.Cross(Vector3.Up) * 9f + Vector3.Up * 13f;   // karede görünsün diye hedefin arkasından gelir
        var o = Kok(parent, bas, Dusme + 1.6f, "Meteor");
        var top = new Node3D();
        o.AddChild(top);
        float b = r * 0.13f;
        top.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = b * 0.6f, Height = b * 1.2f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.09f, 0.05f), EmissionEnabled = true, Emission = new Color(1f, 0.72f, 0.35f), EmissionEnergyMultiplier = 4f },
        });
        top.AddChild(new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.2f), LightEnergy = 7f, OmniRange = 14f });
        CpuParticles3D P(int n, float omur, float boy, Color x, Color y, bool add)
        {
            var q = Parcacik(top, n, omur, boy, x, y, tekSefer: false, add: add);
            q.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
            q.EmissionSphereRadius = 0.65f;   // bir karede ~1 m düşer: iz boncuk boncuk kalmasın
            q.Spread = 180f;
            q.InitialVelocityMax = 1.2f;
            q.Gravity = new Vector3(0, 1.5f, 0);
            q.FixedFps = 0;
            return q;
        }
        var iz = new[]
        {
            P(90, 0.9f, b * 2.4f, new Color(0.2f, 0.14f, 0.11f, 0.55f), new Color(0.12f, 0.1f, 0.1f, 0.3f), false),
            P(320, 0.5f, b * 2.4f, new Color(1f, 0.55f, 0.14f, 0.9f), new Color(0.75f, 0.14f, 0.02f, 0.6f), false),
            P(260, 0.28f, b * 2f, new Color(1f, 0.85f, 0.45f, 0.9f), new Color(1f, 0.4f, 0.08f, 0.6f), true),
        };
        o.Tik = (k, t) =>
        {
            float a = Mathf.Clamp(t / Dusme, 0f, 1f);
            top.GlobalPosition = bas.Lerp(m + Vector3.Up * 0.3f, a * (0.55f + 0.45f * a));
            if (a < 1f) return;
            foreach (var q in iz) q.Emitting = false;
            foreach (var c in top.GetChildren()) if (c is MeshInstance3D or OmniLight3D) ((Node3D)c).Visible = false;
        };
    }

    /// Her yöne saçılıp düşen kıvılcımlar.
    public static void Kivilcim(Node parent, Vector3 yer, Color c, int adet, float hiz)
    {
        var o = Kok(parent, yer, 1.6f, "Kivilcim");
        var p = Parcacik(o, adet, 1.1f, 0.09f, c.Lightened(0.5f), c, add: true);
        p.Direction = Vector3.Up;
        p.Spread = 80f;
        p.InitialVelocityMin = hiz * 0.4f;
        p.InitialVelocityMax = hiz;
        p.Gravity = new Vector3(0, -12f, 0);
        p.DampingMin = p.DampingMax = 1f;
    }

    /// Sinema patlaması: parlak çekirdek, kabaran alev topu, koyu duman ve kıvılcımlar. r: yarıçap (m).
    public static void BuyukPatlama(Node parent, Vector3 yer, float r)
    {
        var o = Kok(parent, yer + Vector3.Up * r * 0.35f, 2.6f, "BuyukPatlama");
        var buyu = new Curve { MaxValue = 3f };
        buyu.AddPoint(new Vector2(0, 0.5f));
        buyu.AddPoint(new Vector2(0.25f, 1.5f));
        buyu.AddPoint(new Vector2(1, 2.1f));
        void P(int n, float omur, float boy, Color a, Color b, bool add, float hiz, float yukari)
        {
            var p = Parcacik(o, n, omur, boy, a, b, add: add);
            p.ScaleAmountCurve = buyu;
            p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
            p.EmissionSphereRadius = r * 0.3f;
            p.Direction = Vector3.Up;
            p.Spread = 85f;
            p.InitialVelocityMin = hiz * 0.35f;
            p.InitialVelocityMax = hiz;
            p.DampingMin = p.DampingMax = hiz * 1.1f;
            p.Gravity = new Vector3(0, yukari, 0);
        }
        P(34, 2.3f, r * 0.5f, new Color(0.16f, 0.12f, 0.1f, 0.6f), new Color(0.1f, 0.08f, 0.08f, 0.35f), false, r * 2.4f, 1.6f);
        P(46, 0.8f, r * 0.42f, new Color(1f, 0.55f, 0.14f, 0.9f), new Color(0.6f, 0.12f, 0.02f, 0.6f), false, r * 3.2f, 2.5f);
        P(26, 0.4f, r * 0.4f, new Color(1f, 0.85f, 0.5f, 0.9f), new Color(1f, 0.45f, 0.1f, 0.6f), true, r * 2.6f, 1f);
        Kivilcim(parent, yer + Vector3.Up * 0.4f, new Color(1f, 0.6f, 0.2f), 70, r * 4f);
    }

    /// Ejder nefesi: ağızdan yon() yönüne sure saniye akan alev.
    public static void AtesNefesi(Node parent, Func<Vector3> agiz, Func<Vector3> yon, float sure, float hiz = 16f)
    {
        var o = Kok(parent, agiz(), sure + 1.2f, "AtesNefesi");
        var buyu = new Curve();
        buyu.MaxValue = 4f;
        buyu.AddPoint(new Vector2(0, 0.15f));
        buyu.AddPoint(new Vector2(0.6f, 2.4f));
        buyu.AddPoint(new Vector2(1, 3.2f));
        CpuParticles3D P(int n, float omur, float boy, Color a, Color b, bool add)
        {
            var p = Parcacik(o, n, omur, boy, a, b, tekSefer: false, add: add);
            p.ScaleAmountCurve = buyu;
            p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
            p.EmissionSphereRadius = 0.15f;
            p.Spread = 9f;
            p.InitialVelocityMin = hiz * 0.8f;
            p.InitialVelocityMax = hiz * 1.2f;
            p.Gravity = new Vector3(0, 1.5f, 0);
            return p;
        }
        var ps = new[]
        {
            P(260, 0.75f, 0.55f, new Color(1f, 0.55f, 0.12f, 0.85f), new Color(0.7f, 0.12f, 0.02f, 0.55f), false),
            P(180, 0.5f, 0.32f, new Color(1f, 0.8f, 0.35f, 0.8f), new Color(1f, 0.35f, 0.05f, 0.5f), true),
            P(40, 1.1f, 0.1f, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.4f, 0.1f), true),
        };
        var isik = new OmniLight3D { LightColor = new Color(1f, 0.5f, 0.18f), LightEnergy = 9f, OmniRange = 18f };
        o.AddChild(isik);
        o.Tik = (k, t) =>
        {
            o.GlobalPosition = agiz();
            var d = yon().Normalized();
            foreach (var p in ps) { p.Direction = d; p.Emitting = t < sure; }
            isik.Position = d * 4f;
            isik.LightEnergy = t < sure ? 8f + 2f * Mathf.Sin(t * 40f) : Mathf.Max(0f, 8f * (1f - (t - sure) / 0.4f));
        };
    }

    /// Havada süzülen kor parçaları (kameranın önünde bir kutuda).
    public static void Korlar(Node3D parent, Vector3 orta, Vector3 kutu, int adet, float boy = 0.05f, Color? renk = null)
    {
        var c = renk ?? new Color(1f, 0.55f, 0.15f);
        var p = Parcacik(parent, adet, 3.5f, boy, c.Lightened(0.3f), c, tekSefer: false, add: true);
        p.GlobalPosition = orta;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = kutu;
        p.Direction = new Vector3(0.6f, 1f, 0.1f);
        p.Spread = 40f;
        p.InitialVelocityMin = 0.4f;
        p.InitialVelocityMax = 1.6f;
        p.Gravity = new Vector3(0.3f, 0.35f, 0);
        p.Preprocess = 3f;
    }

    /// Yerden kalkan toz (dev adımı, nal, çöken gövde).
    public static void Toz(Node parent, Vector3 yer, float yaricap, Color renk, int adet = 26, float boy = 1.1f, float saydam = 0.42f)
    {
        var o = Kok(parent, yer + Vector3.Up * 0.2f, 2.2f, "Toz");
        var p = Parcacik(o, adet, 1.6f, boy, renk with { A = saydam }, renk with { A = saydam * 0.5f });
        var buyu = new Curve { MaxValue = 3f };
        buyu.AddPoint(new Vector2(0, 0.6f));
        buyu.AddPoint(new Vector2(1, 2.4f));
        p.ScaleAmountCurve = buyu;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = yaricap;
        p.EmissionRingInnerRadius = yaricap * 0.3f;
        p.EmissionRingHeight = 0.2f;
        p.Direction = Vector3.Up;
        p.Spread = 80f;
        p.InitialVelocityMin = 0.6f;
        p.InitialVelocityMax = 2.4f;
        p.DampingMin = p.DampingMax = 1.5f;
        p.Gravity = new Vector3(0, 0.3f, 0);
    }
}

public partial class DevAutomation
{
    async Task TanitimCekimi()
    {
        string sec = null;
        int onizle = 1;
        bool msaa = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--cekim=")) sec = a["--cekim=".Length..];
            else if (a.StartsWith("--onizle=")) onizle = int.Parse(a["--onizle=".Length..]);
            else if (a == "--msaa") msaa = true;
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);   // kök düğüm hâlâ kuruluyor olmasın
        GameUI.Instance.Visible = false;
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        // Yüksek kademe, telefonun bütçesi olmadan: gölge uzağa, süsler daha uzakta, efektler dolu.
        var pr = GraphicsQuality.Profiller[(int)GraphicsQuality.Level.Yuksek];
        pr.GolgeMesafe = 95f;
        pr.SusKucuk = 260f; pr.SusAgac = 520f; pr.SusKenar = 260f;
        pr.CimenMesafe = 40f;
        pr.Efekt = 1.8f;
        pr.HavaParcacik = 70;
        GraphicsQuality.Apply(GraphicsQuality.Level.Yuksek, false);
        Engine.MaxFps = 0;
        GetTree().Root.Msaa3D = msaa ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Msaa2X;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.Visible = false;
        var odak = new Node3D { Name = "TanitimOdak" };
        GetTree().Root.AddChild(odak);
        CameraRig.Instance.Target = odak;
        CameraRig.Instance.ProcessMode = ProcessModeEnum.Disabled;

        var hepsi = TanitimSahneleri.Hepsi();
        var istenen = sec == null ? hepsi : sec.Split(',').Select(ad => hepsi.First(c => c.Ad == ad)).ToArray();
        // Aynı haritanın çekimleri ard arda: harita bir kez yüklensin.
        foreach (var c in istenen.OrderBy(c => c.Harita)) await Cek(c, onizle);
    }

    async Task Cek(TanitimSahneleri.Cekim c, int onizle)
    {
        var saat = System.Diagnostics.Stopwatch.StartNew();
        Engine.TimeScale = 1;
        RenderingServer.RenderLoopEnabled = false;   // yüklerken boşuna çizilmesin
        await WorldBuilder.DevYukle(c.Harita);
        string anahtar = c.Harita.ToString();
        var paletler = StilOrtam.Yukle();
        var asil = StilOrtam.Palet(anahtar);
        paletler[anahtar] = c.Palet != null ? c.Palet(asil) : asil;
        StilOrtam.SabitBolge = anahtar;
        StilOrtam.Instance.Gec(anahtar, true);

        var kok = new Node3D { Name = "Tanitim" };
        GetTree().Root.AddChild(kok);
        MapDef m = null;
        foreach (var x in GameDB.Maps) if (x.Id == c.Harita) m = x;
        var s = new TanitimSahnesi { Kok = kok, OX = m.Min.X, OZ = m.Min.Z, Kamera = new Camera3D { Far = 1200f, Near = 0.08f } };
        kok.AddChild(s.Kamera);
        s.Kamera.MakeCurrent();
        const float Dt = 1f / 30f, Hazirlik = 2f;
        s.T = s.S = -Hazirlik;
        CharacterView.DevSaat = 1000 + s.S;
        GD.Seed(12345);
        c.Kur(s);

        string dir = $"{ProjectSettings.GlobalizePath(_out)}/{c.Ad}";
        System.IO.Directory.CreateDirectory(dir);
        foreach (var f in System.IO.Directory.GetFiles(dir, "k_*.jpg")) System.IO.File.Delete(f);
        int kare = 0, n = Mathf.RoundToInt(c.Sure / Dt);
        RenderingServer.RenderLoopEnabled = false;
        while (kare < n)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            s.Ilerle(Dt);
            if (s.T < -Dt * 0.5f) { RenderingServer.RenderLoopEnabled = s.T > -Dt * 9f; continue; }   // ısınma: son kareler çizilir
            bool al = kare % onizle == onizle / 2;
            RenderingServer.RenderLoopEnabled = al;
            if (al)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SaveJpg($"{dir}/k_{kare:00000}.jpg", 0.95f);
            }
            kare++;
        }
        RenderingServer.RenderLoopEnabled = true;
        var inv = CultureInfo.InvariantCulture;
        System.IO.File.WriteAllLines($"{dir}/sesler.csv", s.Sesler.OrderBy(x => x.t).Select(x => string.Format(inv, "{0:0.000},{1},{2:0.00}", x.t, x.ad, x.guc)));
        paletler[anahtar] = asil;
        kok.QueueFree();
        Engine.TimeScale = 1;
        CharacterView.DevSaat = null;
        GD.Print($"[OTO-TEST] çekim {c.Ad}: {n / onizle} kare, {saat.Elapsed.TotalSeconds:0} sn");
    }
}
