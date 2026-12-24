// Skill'e özel efektler (0.200.0): normal vuruş ve ana skill küçük ışıltıda kalır; ağır, alan ve kontrol skill'leri
// tek bakışta tanınan kendi işaretini alır. Biçim skill'in işini anlatır: savurma yayı kaç metreye vurduğunu,
// yarılan kalkan zırhın düştüğünü, çapraz çizgili halka susturmayı gösterir.
//   - SkillAni: klibin vuruş anında, kullananın çevresinde ya da hedefte (WorldView.OzelSkill; hasarsız skill'ler de).
//   - OzelVurus (ElementFx.Durum.cs): vuruş değince hedefte.
// Ortak parçalar: Savurma, Sutun, Simge, IzSeridi, Muhur (Stil/efekt_*.gdshader, GroundDisc.Tur 4-5). Her efekt en çok
// 40 parçacık ve üç-dört panodur; ElementFx.Cizilsin sınırından geçer.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public static partial class ElementFx
{
    static readonly Color AltinRenk = new(1f, 0.76f, 0.3f);
    static readonly Color KanRenk = new(1f, 0.1f, 0.12f);
    static readonly Color BuyuKesenRenk = new(0.5f, 0.55f, 1f);

    /// Efekti klibin vuruş anında başlayan (hedefe değmesi beklenmeyen) skill mi.
    public static bool SkillAniVar(string id) => CharacterView.DuelloEsi(id) is "yer_sarsintisi" or "kor_eden_toz" or "yarma" or "savas_narasi"
        or "demir_irade" or "kalkan_durusu" or "golgeye_karis" or "nisanci_atisi"
        or "toplu_sifa" or "kutsal_alan" or "kutsama" or "koruma_duasi" or "isik_kalkani" or "arindirma" or "lanet"
        or "halsizlik" or "zirh_eritme" or "buyu_bozma";

    /// k: kullananın gövdesi, boy: baş tepesi, h: hedefin gövdesi (yoksa null), renk: silahın rengi.
    public static void SkillAni(Node parent, SkillDef sk, Node3D k, float boy, Node3D h, float hboy, Color renk)
    {
        var ayak = k.GlobalPosition;
        float r = sk.Radius > 0 ? sk.Radius : 3f;
        if (KutsalAni(parent, sk, k, boy, h, hboy)) return;
        switch (CharacterView.DuelloEsi(sk.Id))
        {
            case "yer_sarsintisi": YerSarsintisi(parent, ayak, r); break;
            case "kor_eden_toz": if (h != null) TozAt(parent, k, boy, h, hboy); break;
            case "yarma": Savurma(k, boy * 0.52f, r, renk); break;
            case "savas_narasi": Nara(parent, k, ayak, boy, r); break;
            case "demir_irade": DemirIrade(k, boy); break;
            case "kalkan_durusu": KalkanDurusu(k, boy); break;
            case "golgeye_karis": GolgeDumani(parent, ayak, boy); break;
            case "nisanci_atisi": if (h != null) Simge(h, hboy * 0.6f, 1.3f, 2, new Color(1f, 0.35f, 0.25f), 0.75f); break;
        }
    }

    // ------------------------------------------------------------ ortak parçalar

    /// Noktanın kameraya doğru m metre önü: duman ve kıvılcım iri gövdenin içinde kaybolmasın.
    static Vector3 Onu(Node parent, Vector3 yer, float m = 0.45f)
    {
        var cam = parent.GetViewport()?.GetCamera3D();
        return cam == null ? yer : yer + (cam.GlobalPosition - yer).Normalized() * m;
    }

    static CylinderMesh _sutunAg;

    /// Işık sütunu: o'nun ayağında r yarıçaplı, h boyunda; ilerleme Tik'te verilir. iner: gökten iner.
    static (MeshInstance3D, ShaderMaterial) Sutun(Node3D o, float r, float h, Color c, bool iner = false)
    {
        _sutunAg ??= new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = 24, Rings = 3, CapTop = false, CapBottom = false };
        var m = new ShaderMaterial { Shader = Golgelendirici("efekt_sutun"), RenderPriority = Ustte };
        c = c.SrgbToLinear();
        m.SetShaderParameter("renk", new Vector3(c.R, c.G, c.B));
        m.SetShaderParameter("yon", iner ? -1f : 1f);
        m.SetShaderParameter("tohum", GD.Randf() * 20f);
        var mi = Cisim(_sutunAg, m);
        mi.Scale = new Vector3(r, h, r);
        mi.Position = new Vector3(0, h * 0.5f, 0);
        o.AddChild(mi);
        return (mi, m);
    }

    /// Simge: hedefle birlikte yürüyen, sure saniyede parlayıp sönen işaret (sekil: Stil/efekt_simge.gdshader).
    static FxOmur Simge(Node3D sahip, float y, float boy, int sekil, Color c, float sure)
    {
        var o = Kok(sahip, new Vector3(0, y, 0), sure, "Simge", topLevel: false);
        var (mi, m) = GolgePano(o, "efekt_simge", boy, c);
        m.SetShaderParameter("sekil", sekil);
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            m.SetShaderParameter("ilerleme", a);
            // Hızla büyür, hafifçe geri oturur.
            mi.Scale = Vector3.One * boy * (a < 0.18f ? Mathf.Lerp(0.5f, 1.12f, a / 0.18f) : Mathf.Lerp(1.12f, 1f, Mathf.Min((a - 0.18f) / 0.15f, 1f)));
        };
        return o;
    }

    /// Yerde beliren mühür (araziyi izler). tur 4: kutsal, 5: lanet. Kenardan içe çizilir, sonunda söner.
    static void Muhur(Node parent, Vector3 merkez, float r, Color c, float sure, int tur = 4)
    {
        var o = Kok(parent, merkez, sure, "Muhur");
        var d = new GroundDisc { Marker = false, Fill = 0.1f, Edge = 0.04f, Tur = tur };
        o.AddChild(d);
        d.Set(merkez, r, c);
        float soluk = DaireSolukluk;
        o.Tik = (k, t) =>
        {
            float a = Mathf.Clamp(t / 0.22f, 0f, 1f);
            d.SetAlpha(soluk * a * (1f - Mathf.SmoothStep(sure - Mathf.Min(0.6f, sure * 0.5f), sure, t)));
        };
    }

    /// Yerde hızla açılan dalga (Stil/efekt_dalga), r metreye.
    static void Dalga(Node parent, Vector3 ayak, float r, Color c, float sure = 0.45f)
    {
        var o = Kok(parent, ayak + Vector3.Up * 0.12f, sure, "Dalga");
        var (h, m) = GolgePano(o, "efekt_dalga", r * 2f, c);
        h.RotationDegrees = new Vector3(-90, 0, 0);
        o.Tik = (k, t) => m.SetShaderParameter("ilerleme", Mathf.Clamp(t / sure, 0f, 1f));
    }

    /// Kıvılcım saçılması; yon verilirse o yöne.
    static CpuParticles3D Kivilcim(Node3D o, int n, Color c, float hiz, float boy = 0.09f, float omur = 0.35f, Vector3 yon = default)
    {
        var p = Parcacik(o, N(n), omur, boy, c.Lightened(0.5f), c with { A = 0.8f }, add: true);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.1f;
        p.Spread = yon == default ? 180f : 40f;
        if (yon != default) p.Direction = yon;
        p.InitialVelocityMin = hiz * 0.5f;
        p.InitialVelocityMax = hiz;
        p.DampingMin = p.DampingMax = hiz;
        p.Gravity = new Vector3(0, -6f, 0);
        return p;
    }

    /// Ayaktan yukarı süzülen parıltılar.
    static CpuParticles3D Yukselen(Node3D o, int n, Color c, float r, float hiz, float omur = 0.9f, float boy = 0.09f)
    {
        var p = Parcacik(o, N(n), omur, boy, c.Lightened(0.5f), c with { A = 0.7f }, yerel: true, add: true);
        p.Position = new Vector3(0, 0.1f, 0);
        p.Explosiveness = 0.45f;
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = r;
        p.EmissionRingInnerRadius = r * 0.5f;
        p.EmissionRingHeight = 0.1f;
        p.Direction = Vector3.Up;
        p.Spread = 6f;
        p.InitialVelocityMin = hiz * 0.5f;
        p.InitialVelocityMax = hiz;
        p.Gravity = Vector3.Zero;
        return p;
    }

    /// Düğümün arkasında uzayan ışık şeridi: son geçtiği noktalar tutulur, ağ her kare yeniden kurulur.
    sealed class IzSeridi
    {
        readonly List<(Vector3 yer, float an)> _nokta = new();
        readonly MeshInstance3D _mi;
        readonly ShaderMaterial _m;
        readonly float _en, _omur;
        const int AzamiNokta = 24;
        readonly ArrayMesh _ag = new();
        readonly Vector3[] _kose = new Vector3[AzamiNokta * 2], _yon = new Vector3[AzamiNokta * 2];
        readonly Vector2[] _uv = new Vector2[AzamiNokta * 2], _uv2 = new Vector2[AzamiNokta * 2];
        readonly Godot.Collections.Array _dizi = new();

        public IzSeridi(FxOmur o, float en, float omur, Color c, bool ates = false, float lif = 1f)
        {
            _en = en;
            _omur = omur;
            _m = new ShaderMaterial { Shader = Golgelendirici("efekt_iz"), RenderPriority = Ustte };
            var l = c.SrgbToLinear();
            _m.SetShaderParameter("renk", new Vector3(l.R, l.G, l.B));
            _m.SetShaderParameter("ates", ates ? 1f : 0f);
            _m.SetShaderParameter("lif", lif);
            _dizi.Resize((int)Mesh.ArrayType.Max);
            _mi = Cisim(_ag, _m);
            _mi.TopLevel = true;
            _mi.ExtraCullMargin = en;
            o.AddChild(_mi);
            _mi.GlobalTransform = Transform3D.Identity;
        }

        /// yer: düğümün şu anki yeri; bitti ise yeni nokta eklenmez, kalan şerit söner.
        public void Guncelle(Vector3 yer, float t, bool bitti = false)
        {
            if (!bitti && (_nokta.Count == 0 || _nokta[0].yer.DistanceSquaredTo(yer) > 0.0025f)) _nokta.Insert(0, (yer, t));
            while (_nokta.Count > 0 && (t - _nokta[^1].an > _omur || _nokta.Count > AzamiNokta)) _nokta.RemoveAt(_nokta.Count - 1);
            _mi.Visible = _nokta.Count >= 2;
            if (!_mi.Visible) return;
            // Her kare kurulur: SurfaceTool yerine doğrudan diziler (motorla konuşma nokta başına değil, bir kez).
            int n = _nokta.Count;
            for (int s = 0; s < AzamiNokta; s++)
            {
                int i = Math.Min(s, n - 1);   // kalan köşeler son noktada üst üste: diziler yeniden ayrılmaz
                float a = (float)i / (n - 1);
                var yon = (_nokta[Math.Min(i + 1, n - 1)].yer - _nokta[Math.Max(i - 1, 0)].yer).Normalized();
                int k = s * 2;
                _kose[k] = _kose[k + 1] = _nokta[i].yer;
                _yon[k] = _yon[k + 1] = yon;
                _uv[k] = new Vector2(0, a);
                _uv[k + 1] = new Vector2(1, a);
                _uv2[k] = _uv2[k + 1] = new Vector2(_en * (1f - 0.8f * a), 1f - a);
            }
            _dizi[(int)Mesh.ArrayType.Vertex] = _kose;
            _dizi[(int)Mesh.ArrayType.Normal] = _yon;
            _dizi[(int)Mesh.ArrayType.TexUV] = _uv;
            _dizi[(int)Mesh.ArrayType.TexUV2] = _uv2;
            _ag.ClearSurfaces();
            _ag.AddSurfaceFromArrays(Mesh.PrimitiveType.TriangleStrip, _dizi);
            _m.SetShaderParameter("guc", 1f - 0.8f * Mathf.Clamp((t - _nokta[0].an) / _omur, 0f, 1f));
        }
    }

    // ------------------------------------------------------------ Savaşçı

    /// Yarma: savaşçının çevresini dolanan savuruş yayı; yarıçapı skill'in menzilidir.
    static void Savurma(Node3D k, float y, float r, Color renk)
    {
        var o = Kok(k, new Vector3(0, y, 0), 0.5f, "Savurma", topLevel: false);
        var c = renk.S < 0.15f ? new Color(0.92f, 0.94f, 1f) : renk.Lightened(0.35f);
        var (mi, m) = GolgePano(o, "efekt_savurma", r * 2f, c);
        mi.RotationDegrees = new Vector3(-84, 0, 0);   // hafif yatık: yandan bakınca da yay görünsün
        m.SetShaderParameter("bas", 0.55f);
        var p = Kivilcim(o, 14, c, 5f);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        p.EmissionRingAxis = Vector3.Up;
        p.EmissionRingRadius = r * 0.85f;
        p.EmissionRingInnerRadius = r * 0.6f;
        p.EmissionRingHeight = 0.1f;
        o.Tik = (n, t) => { float a = Mathf.Clamp(t / 0.42f, 0f, 1f); m.SetShaderParameter("ilerleme", a); mi.Visible = a < 1f; };
    }

    /// Savaş Narası: göğüsten çıkan sıcak dalga r metreye açılır, savaşçının çevresinde kısa bir kor sütunu.
    static void Nara(Node parent, Node3D k, Vector3 ayak, float boy, float r)
    {
        Halka(parent, ayak, r * 0.55f, NaraRenk, 0.55f, 0.8f);
        Dalga(parent, ayak, r, new Color(1f, 0.62f, 0.35f), 0.6f);
        var o = Kok(k, Vector3.Zero, 1.1f, "Nara", topLevel: false);
        var (s, sm) = Sutun(o, 0.75f, boy + 0.8f, NaraRenk);
        Yukselen(o, 16, NaraRenk, 0.6f, 3f);
        o.Tik = (n, t) => { float a = Mathf.Clamp(t / 0.8f, 0f, 1f); sm.SetShaderParameter("ilerleme", a); s.Visible = a < 1f; };
    }

    /// Demir İrade: gövdeyi alttan yukarı saran çelik kabuk, zincirler kırılmış gibi saçılan kıvılcım.
    static void DemirIrade(Node3D k, float boy)
    {
        var o = Kok(k, new Vector3(0, boy * 0.5f, 0), 1.1f, "DemirIrade", topLevel: false);
        var km = new ShaderMaterial { Shader = Golgelendirici("efekt_kalkan"), RenderPriority = Ustte };
        km.SetShaderParameter("renk", new Color(0.86f, 0.88f, 0.95f));
        var kure = Cisim(KalkanKure, km);
        o.AddChild(kure);
        float r = Mathf.Max(0.8f, boy * 0.6f);
        Kivilcim(o, 18, GumusRenk, 6f, 0.1f, 0.45f);
        Yukselen(o, 10, GumusRenk, 0.55f, 2.5f).Position = new Vector3(0, -boy * 0.45f, 0);
        o.Tik = (n, t) =>
        {
            float a = Mathf.Clamp(t / 0.95f, 0f, 1f);
            kure.Scale = new Vector3(0.78f, 1f, 0.78f) * r * (t < 0.12f ? Mathf.Lerp(1.35f, 0.95f, t / 0.12f) : 0.95f);
            km.SetShaderParameter("acilis", Mathf.Clamp(t / 0.3f, 0f, 1f));
            km.SetShaderParameter("guc", 1f - Mathf.SmoothStep(0.4f, 1f, a));
        };
    }

    /// Kalkan Duruşu: göğsün önünde parlayıp oturan çelik kalkan.
    static void KalkanDurusu(Node3D k, float boy)
    {
        Simge(k, boy * 0.55f, 1.35f, 0, new Color(0.62f, 0.74f, 0.95f), 0.95f);
        var o = Kok(k, new Vector3(0, boy * 0.55f, 0), 0.5f, "KalkanDurusu", topLevel: false);
        Kivilcim(o, 10, CelikRenk, 4.5f);
    }

    /// Kahraman Vuruşu: yukarıdan inen altın kesik, ayakta açılan dalga ve yukarı fışkıran kıvılcım.
    static void Kahraman(Node parent, Vector3 ayak, Vector3 gogus, bool kritik)
    {
        float k = kritik ? 1.25f : 1f;
        Kesik(parent, gogus, AltinRenk, 2.3f * k, 1.45f, 0.34f);
        Dalga(parent, ayak, 2.2f * k, new Color(1f, 0.85f, 0.55f), 0.5f);
        var o = Kok(parent, ayak + Vector3.Up * 0.3f, 0.7f, "Kahraman");
        Kivilcim(o, 22, AltinRenk, 9f * k, 0.12f, 0.5f, Vector3.Up);
        Parla(o, Vector3.Up * 0.7f, AltinRenk, 1.9f * k, 0.18f);
    }

    /// Sersemletme Darbesi: başta patlayan sarı yıldız ve halka.
    static void Sersemletme(Node parent, Node3D h, float boy, bool kritik)
    {
        float k = kritik ? 1.25f : 1f;
        var bas = h.GlobalPosition + Vector3.Up * boy * 0.85f;
        var o = Kok(parent, Onu(parent, bas), 0.6f, "Sersemletme");
        Parla(o, Vector3.Zero, SersemRenk, 1.5f * k, 0.2f);
        var (halka, hm) = Pano(o, Vector2.One * 1.5f * k, SersemRenk, doku: HalkaDoku());
        var kollar = new List<(MeshInstance3D mi, StandardMaterial3D m)>();
        for (int i = 0; i < 4; i++)
        {
            var (y, ym) = Pano(o, i % 2 == 0 ? new Vector2(1.7f * k, 0.09f) : new Vector2(0.09f, 1.7f * k), SersemRenk.Lightened(0.3f));
            if (i > 1) y.Scale = Vector3.One * 0.6f;
            kollar.Add((y, ym));
        }
        Kivilcim(o, 12, SersemRenk, 6f * k);
        o.Tik = (n, t) =>
        {
            float a = Mathf.Clamp(t / 0.32f, 0f, 1f);
            halka.Scale = Vector3.One * Mathf.Lerp(0.3f, 1.25f, Mathf.Sqrt(a));
            hm.AlbedoColor = hm.AlbedoColor with { A = 1f - a * a };
            foreach (var (mi, m) in kollar) { m.AlbedoColor = m.AlbedoColor with { A = 1f - a }; mi.Visible = a < 1f; }
            halka.Visible = a < 1f;
        };
    }

    // ------------------------------------------------------------ Çevik

    /// Tek hilal kesik: aci radyan (0 yatay), boy m.
    static void Kesik(Node parent, Vector3 pos, Color c, float boy, float aci, float sure = 0.3f)
    {
        var o = Kok(parent, pos, sure, "Kesik");
        var (_, m) = GolgePano(o, "efekt_kesik", boy, c);
        m.SetShaderParameter("aci", aci);
        o.Tik = (n, t) => m.SetShaderParameter("ilerleme", Mathf.Clamp(t / sure, 0f, 1f));
    }

    /// Kısa, büyüyüp sönen parlama.
    static void Parla(FxOmur o, Vector3 yer, Color c, float boy, float sure)
    {
        var p = Kok(o, yer, sure, "Parla", topLevel: false);
        var (mi, m) = Pano(p, Vector2.One * boy, c);
        p.Tik = (n, t) =>
        {
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            mi.Scale = Vector3.One * Mathf.Lerp(0.5f, 1.2f, a);
            m.AlbedoColor = m.AlbedoColor with { A = (1f - a) * 0.85f };
        };
    }

    /// Zehirli Hançer: yeşil kesik, yaradan sıçrayan damlalar ve kabaran zehir dumanı.
    static void Zehir(Node parent, Vector3 gogus, bool kritik)
    {
        float k = kritik ? 1.25f : 1f;
        Kesik(parent, gogus, ZehirRenk, 1.45f * k, GD.Randf() < 0.5f ? 0.6f : -0.7f);
        var o = Kok(parent, Onu(parent, gogus), 1f, "Zehir");
        var d = Obek(Parcacik(o, N(9), 0.85f, 0.5f * k, new Color(0.45f, 0.85f, 0.25f, 0.7f), new Color(0.15f, 0.35f, 0.08f, 0.35f)), kabar: true);
        d.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        d.EmissionSphereRadius = 0.2f;
        d.Spread = 180f;
        d.InitialVelocityMin = 0.3f;
        d.InitialVelocityMax = 0.9f;
        d.Gravity = new Vector3(0, 0.8f, 0);
        var p = Kivilcim(o, 12, ZehirRenk, 4.5f, 0.1f, 0.5f);
        p.Gravity = new Vector3(0, -9f, 0);
    }

    /// Zayıflatan Kesik: ağır çapraz kesik ve hedefin önünde ikiye yarılan kalkan (zırhı düştü).
    static void Zayiflatan(Node parent, Node3D h, float boy, Vector3 gogus, bool kritik)
    {
        Kesik(parent, gogus, new Color(1f, 0.5f, 0.2f), kritik ? 2f : 1.6f, 0.75f);
        Simge(h, boy * 0.62f, 1.05f, 3, new Color(1f, 0.52f, 0.2f), 0.85f);
        Kivilcim(Kok(parent, Onu(parent, gogus), 0.5f, "Zayiflatan"), 10, new Color(1f, 0.6f, 0.3f), 5f);
    }

    /// Büyü Kesen Vuruş: mavi-mor kesik, hedefin başında çapraz çizgili halka (susturma) ve dağılan büyü kırıntıları.
    static void BuyuKesen(Node parent, Node3D h, float boy, Vector3 gogus, bool kritik)
    {
        Kesik(parent, gogus, BuyuKesenRenk, kritik ? 1.9f : 1.55f, -0.7f);
        Simge(h, boy + 0.3f, 0.7f, 4, new Color(1f, 0.32f, 0.34f), 0.9f);
        var p = Kivilcim(Kok(parent, Onu(parent, gogus), 0.7f, "BuyuKesen"), 16, BuyuKesenRenk, 5f, 0.11f, 0.6f);
        p.Gravity = new Vector3(0, 1.5f, 0);
    }

    /// Ölüm Darbesi: çapraz iki kızıl kesik art arda, göğüste karanlık patlama.
    static void OlumDarbesi(Node parent, Vector3 gogus, bool kritik)
    {
        float k = kritik ? 1.25f : 1f;
        Kesik(parent, gogus, KanRenk, 2.1f * k, 0.78f, 0.34f);
        var tree = parent.GetTree();
        if (tree != null)
            tree.CreateTimer(0.08).Timeout += () => { if (GodotObject.IsInstanceValid(parent)) Kesik(parent, gogus, KanRenk, 2.1f * k, -0.78f, 0.36f); };
        var o = Kok(parent, Onu(parent, gogus), 0.9f, "OlumDarbesi");
        Parla(o, Vector3.Zero, KanRenk, 1.7f * k, 0.2f);
        var d = Obek(Parcacik(o, N(9), 0.7f, 0.6f * k, new Color(0.35f, 0.02f, 0.05f, 0.8f), new Color(0.05f, 0.02f, 0.03f, 0.4f)), kabar: true);
        d.Spread = 180f;
        d.InitialVelocityMin = 0.8f;
        d.InitialVelocityMax = 2f;
        d.DampingMin = d.DampingMax = 3f;
        d.Gravity = new Vector3(0, 0.5f, 0);
        var p = Kivilcim(o, 16, KanRenk, 6.5f * k, 0.1f, 0.45f);
        p.Gravity = new Vector3(0, -9f, 0);
    }

    /// Gölgeye Karış: yerden kabarıp karakteri yutan karanlık duman, içine çöken mor kıvılcımlar.
    static void GolgeDumani(Node parent, Vector3 ayak, float boy)
    {
        var o = Kok(parent, ayak, 1.3f, "GolgeDumani");
        var d = Obek(Parcacik(o, N(20), 1.0f, 1.15f, new Color(0.2f, 0.13f, 0.3f, 0.85f), new Color(0.06f, 0.04f, 0.1f, 0.5f)), kabar: true);
        d.Position = new Vector3(0, boy * 0.4f, 0);
        d.Explosiveness = 0.7f;
        d.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        d.EmissionBoxExtents = new Vector3(0.35f, boy * 0.4f, 0.35f);
        d.Spread = 180f;
        d.InitialVelocityMin = 0.4f;
        d.InitialVelocityMax = 1.2f;
        d.DampingMin = d.DampingMax = 1.5f;
        d.Gravity = new Vector3(0, 0.5f, 0);
        var p = Parcacik(o, N(14), 0.45f, 0.1f, new Color(0.85f, 0.6f, 1f), GolgeRenk, add: true);
        p.Position = new Vector3(0, boy * 0.5f, 0);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 1.1f;
        p.InitialVelocityMin = p.InitialVelocityMax = 0f;
        p.RadialAccelMin = p.RadialAccelMax = -9f;
        p.Gravity = Vector3.Zero;
    }

    /// Sıçrayışın kalktığı yerde toz (Atılım, Geri Sıçrama, Kaçış Atışı).
    public static void Kalkis(Node parent, Vector3 ayak)
    {
        var o = Kok(parent, ayak + Vector3.Up * 0.06f, 1f, "Kalkis");
        TozHalkasi(o, 0.3f, 14, 1f);
        Dalga(parent, ayak, 1.5f, TozRenk.Lightened(0.2f), 0.4f);
    }

    /// Atılmada (CharacterView.Atilma.cs) gövdenin arkasında kalan iz: Atılım silah renginde, Arkadan Vuruş gölge
    /// moru, Geri Sıçrama ve Kaçış Atışı soluk rüzgâr. sure: kaymanın süresi.
    public static void AtilmaIzi(Node3D govde, string kod, float boy, Color silah, float sure)
    {
        if (!Cizilsin(false, govde.GlobalPosition)) return;
        var (c, en) = kod switch
        {
            "atilim" => (silah.S < 0.15f ? new Color(0.95f, 0.93f, 0.85f) : silah.Lightened(0.3f), 0.32f),
            "arkadan_vurus" => (new Color(0.55f, 0.25f, 0.95f), 0.3f),
            _ => (new Color(0.8f, 0.92f, 1f), 0.16f),
        };
        const float Omur = 0.28f;
        var o = Kok(govde.GetParent(), govde.GlobalPosition, sure + Omur + 0.1f, "AtilmaIzi");
        var iz = new[] { new IzSeridi(o, en, Omur, c), new IzSeridi(o, en * 0.7f, Omur, c) };
        o.Tik = (n, t) =>
        {
            if (!GodotObject.IsInstanceValid(govde)) return;
            bool bitti = t > sure;
            for (int i = 0; i < 2; i++) iz[i].Guncelle(govde.GlobalPosition + Vector3.Up * boy * (i == 0 ? 0.6f : 0.28f), t, bitti);
        };
        if (kod != "arkadan_vurus") Kalkis(govde.GetParent(), govde.GlobalPosition);
    }
}
