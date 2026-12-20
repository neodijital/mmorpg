// Karakterin elindeki silah: kuşanılan silaha göre değişir (kendi karakterimizde envanterden, diğer oyuncularda
// sunucunun gönderdiği EntityInfo.weapon kodundan).
//
// - Eşyanın "model" alanı doluysa (esyalar.yaml → model: ozel_kilic) Silahlar/<model>.glb sağ ele takılır ve
//   eşyanın rengiyle boyanır: Meshy modellerindeki mavi kristaller o renge döner ve parlar, kenarlarda aynı renkte
//   hafif bir hale olur (Silahlar/silah.gdshader). Böylece aynı kılıç modeli pembe, mavi, yeşil, kırmızı, bordo olur.
//   Bu boyama yalnız "ozel_*" modellerde; kilic_*, hancer_*, asa_*, topuz_*, balta_*, pala kendi renkleriyle görünür
//   (WeaponTinted), parlak/doygun kısımları hafifçe ışır, nadir/unique eşyada kenarda eşyanın rengi belirir.
// - Model yoksa sınıfın standart silahı (karakter .glb'sindeki "Silah") kalır, eşyanın rengine doğru hafifçe boyanır
//   (gümüş, altın kakmalı, mithril, nadir mavi...).
//
// - Yükseltme ışıltısı (WeaponAura, Yavuz kararı 16.12.2026): silahın etrafında artıya göre renkli bir parıltı ve hale.
//   Unique silah +0'da bile beyaz-altın hafif ışır, +1'den itibaren kendi renginde; nadir silah +8'den itibaren kendi
//   renginde; diğerleri yüksek kademede +7'den itibaren kendi renginde, orta ve hafif kademede +8'den itibaren pembe.
//   Artı arttıkça güçlenir (+10 en parlak). İki parça: Silahlar/isilti.gdshader silahın yüzeyinde parıltı, akan ışık ve
//   yıldızlar (özel modelde her yüzeyin malzemesine ek geçiş, standart silahta deri bağsız bir kopya); isilti_hale.gdshader
//   silahın etrafında, kalınlığını izleyen yumuşak bir ışık şeridi (AuraHalo).
//   Başkalarının silahının artısı sunucudan EntityInfo.weapon_plus ile gelir.
//
// Silahlar/<model>.glb biçimi (tools/meshy/silah_hazirla.py): uzun eksen +Y, sap ucu y=0, baş/uç y=1 (boy 1 birim),
// bıçağın geniş yüzü X ekseninde. Elde tutulan yer GripAt tablosunda (boyun oranı).
// Yeni modelin yeri, karakterdeki standart silahtan ölçülür: onun uzun ekseni, el kemiğine yakın ucu ve geniş yüzü.

using System.Collections.Generic;
using Godot;

public partial class CharacterView
{
    public const string WeaponDir = "res://Silahlar/";

    /// Modelin elde tutulduğu yer (sap ucundan boyun oranı), standart silaha göre boy çarpanı ve başı yukarı mı
    /// (asa/topuz ortasından tutulur: baş, dinlenme pozunda yukarı bakan uçtur; kılıç/hançerde baş, elden uzak uçtur).
    static readonly Dictionary<string, (float grip, float scale, bool headUp)> WeaponFit = new Dictionary<string, (float, float, bool)>
    {
        { "ozel_kilic", (0.11f, 1.15f, false) },
        { "ozel_hancer", (0.14f, 1.2f, false) },
        { "ozel_asa", (0.40f, 1.05f, true) },
        { "ozel_topuz", (0.30f, 1.0f, true) },
        // Güç topuzları ve gürzler (0.81.0): cekic_safir'in kopyası, safir başı eşyanın rengine boyanır (Zekâ topuzundan ayrı görünsün).
        { "ozel_gurz", (0.22f, 0.72f, true) },
        // Kendi renkleriyle gelen modeller (Aralık 2026, Meshy): boyanmaz, eşyanın rengi yalnız kenar halesinde görünür.
        { "kilic_celik", (0.10f, 1.1f, false) },
        { "kilic_kizil", (0.14f, 1.15f, false) },
        { "kilic_mor", (0.14f, 1.15f, false) },
        { "kilic_pembe", (0.12f, 1.15f, false) },
        { "kilic_sovalye", (0.17f, 1.2f, false) },
        { "kilic_suvari", (0.30f, 1.45f, false) }, // uzun saplı pala (Doomthorn Reaver): sapın ortasından tutulur
        { "pala", (0.14f, 1.1f, false) },
        { "balta_demir", (0.12f, 1.1f, false) },
        { "balta_buz", (0.12f, 1.1f, false) },
        { "hancer_celik", (0.17f, 1.2f, false) },
        { "hancer_buz", (0.20f, 1.25f, false) },
        { "hancer_kizil", (0.14f, 1.2f, false) },
        { "hancer_kukri", (0.14f, 1.2f, false) },
        { "hancer_mor", (0.17f, 1.2f, false) },
        { "hancer_pembe", (0.20f, 1.25f, false) },
        { "asa_mese", (0.40f, 1.05f, true) },
        { "asa_demir", (0.40f, 1.05f, true) },
        { "asa_buz", (0.40f, 1.05f, true) },
        { "asa_kizil", (0.40f, 1.05f, true) },
        { "asa_mor", (0.40f, 1.05f, true) },
        { "asa_pembe", (0.40f, 1.05f, true) },
        { "asa_ulu_agac", (0.40f, 1.05f, true) },
        { "asa_basbuyucu", (0.40f, 1.05f, true) },
        { "topuz_buz", (0.30f, 1.0f, true) },
        { "topuz_kizil", (0.30f, 1.0f, true) },
        // Aralık 2026, Yavuz'un Tripo silahları (fantasy weapon sayfasından ayrıldı, çevik silah):
        { "kilic_runlu", (0.15f, 1.15f, false) },
        { "balta_kizil", (0.12f, 1.1f, false) },
        { "hancer_yesil", (0.20f, 1.2f, false) },
        { "hancer_kor", (0.14f, 1.3f, false) },
        { "cekic_safir", (0.30f, 1.0f, true) },
        { "topuz_altin", (0.30f, 1.0f, true) },
        { "asa_yesil", (0.40f, 1.05f, true) },
        // Okçu yolu (18.12.2026): yer tutucu yay (tools/meshy/yay_yer_tutucu.py), ortasından tutulur.
        { "yay_yer_tutucu", (0.50f, 1.3f, true) },
        { "topuz_valor", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "hancer_valor", (0.17f, 1.2f, false) }, // silah_ekle.py, hançer varsayılanı
        { "kilic_titan", (0.12f, 1.15f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "hancer_titan", (0.17f, 1.2f, false) }, // silah_ekle.py, hançer varsayılanı
        { "asa_titan", (0.40f, 1.05f, true) }, // silah_ekle.py, asa varsayılanı
        { "topuz_titan", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
        { "kilic_dragonlord", (0.12f, 1.15f, false) }, // silah_ekle.py, kılıç varsayılanı
        { "asa_dragonlord", (0.40f, 1.05f, true) }, // silah_ekle.py, asa varsayılanı
        { "topuz_dragonlord", (0.30f, 1.0f, true) }, // silah_ekle.py, Zekâ topuzu varsayılanı
    };

    /// Model eşyanın rengine boyanır mı: yalnız eski "ozel_*" modeller (mavi kristalleri eşyanın rengine döner).
    /// Diğerleri Meshy'de kendi renkleriyle üretildi (kızıl, buz, pembe, mor...), dokuları olduğu gibi kalır.
    public static bool WeaponTinted(string model) => model != null && model.StartsWith("ozel_");

    static Shader _weaponShader;

    string _weaponId = "";
    Node3D _weaponNode;      // takılan özel model (BoneAttachment3D)
    MeshInstance3D _stdWeapon;
    Material _stdWeaponMat;  // standart silahın kendi malzemesi (boyamadan önce)
    bool _fitReady;
    Transform3D _fitBind;    // el kemiğinin bind pozu (mesh uzayı → kemik uzayı)
    Vector3 _fitHand, _fitAxis, _fitWide; // standart silahın elde tutulduğu nokta, uç yönü, geniş yüzü (mesh uzayı)
    float _fitLen;
    string _fitBone;

    /// Elde görünecek silahı ayarlar (eşya kodu; boşsa sınıfın standart silahı) ve yükseltme artısı (ışıltı için).
    public void SetWeapon(string itemId, int plus = 0)
    {
        itemId ??= "";
        if (itemId == _weaponId && plus == _weaponPlus) return;
        _weaponId = itemId;
        _weaponPlus = plus;
        var item = GameDB.Item(itemId);
        if (item == null) SetWeaponLook("", null, false);
        else SetWeaponLook(item.Model, GameDB.ItemColor(item), item.Unique || item.Rare, WeaponAura(item, plus));
    }

    int _weaponPlus;
    string _wModel = "";
    Color? _wColor;
    bool _wGlow;
    (Color color, float power)? _wAura;

    /// Görünüşü doğrudan ayarlar: model (Silahlar/<model>.glb, boşsa standart silah), renk (null: boyasız),
    /// ışıltı (null: yok; WeaponAura).
    public void SetWeaponLook(string model, Color? color, bool glow, (Color color, float power)? aura = null)
    {
        _wModel = model ?? "";
        _wColor = color;
        _wGlow = glow;
        _wAura = aura;
        ApplyWeapon();
    }

    // ------------------------------------------------------------ yükseltme ışıltısı

    /// Orta ve hafif kademe silahların +8'den itibaren ışıltısı.
    public static readonly Color AuraPink = new Color(1f, 0.42f, 0.78f);
    /// Unique silahın +0'daki ışıltısı (kendi rengi +1'den itibaren).
    public static readonly Color AuraUniqueBase = new Color(1f, 0.93f, 0.78f);

    /// Silahın yükseltme ışıltısı (renk, güç 0..1); ışımıyorsa null. Kurallar dosyanın başında.
    public static (Color color, float power)? WeaponAura(Mmo.Net.Proto.ItemDef it, int plus)
    {
        if (it == null || it.Type != "silah") return null;
        plus = Mathf.Clamp(plus, 0, 10);
        if (it.Unique)
        {
            if (plus == 0) return (AuraUniqueBase, 0.32f);
            return (AuraColor(GameDB.ItemColor(it)), 0.45f + 0.055f * plus); // +1: 0.5 … +10: 1.0
        }
        if (it.Rare)
            return plus >= 8 ? (AuraColor(GameDB.ItemColor(it)), 0.6f + 0.2f * (plus - 8)) : null;
        if (it.Tier == "yuksek")
            return plus >= 7 ? (AuraColor(GameDB.ItemColor(it)), 0.5f + 0.5f / 3f * (plus - 7)) : null;
        return plus >= 8 ? (AuraPink, 0.6f + 0.2f * (plus - 8)) : null;
    }

    /// Eşya rengini ışıltıya uygun yapar: soluk/gri renkler biraz doygunlaşır, koyu renkler aydınlanır
    /// (toplamalı ışıkta koyu renk görünmez).
    static Color AuraColor(Color c)
    {
        float s = Mathf.Max(c.S, 0.35f);
        return Color.FromHsv(c.H, s, Mathf.Max(c.V, 0.95f));
    }

    static Shader _auraShader, _haloShader;
    MeshInstance3D _auraStd; // standart silahta ışıltı kopyası

    /// Yüzey ışıltısının malzemesi (silah malzemesinin ek geçişi). Eksen model uzayında.
    static ShaderMaterial AuraMaterial((Color color, float power) aura, Vector3 origin, Vector3 dir, float len)
    {
        _auraShader ??= ResourceLoader.Load<Shader>(WeaponDir + "isilti.gdshader");
        if (_auraShader == null) return null;
        var col = new Vector3(aura.color.R, aura.color.G, aura.color.B);
        var m = new ShaderMaterial { Shader = _auraShader };
        m.SetShaderParameter("aura_color", col);
        m.SetShaderParameter("power", aura.power);
        m.SetShaderParameter("axis_origin", origin);
        m.SetShaderParameter("axis_dir", dir);
        m.SetShaderParameter("axis_len", len);
        return m;
    }

    static ArrayMesh _haloMesh;
    const int HaloBins = 12;

    /// Dış hale: silahın ekseni boyunca kameraya dönen şerit. parent'ın uzayı = silahın model uzayı; meshes o uzayda
    /// (köşe, dönüşüm) ölçülür: eksendeki uzunluk ve sapdan uca 12 noktada kalınlık (şerit bu profili izler).
    static MeshInstance3D AuraHalo((Color color, float power) aura, Vector3 origin, Vector3 dir, float len,
        List<(Vector3[] verts, Transform3D xf)> meshes)
    {
        _haloShader ??= ResourceLoader.Load<Shader>(WeaponDir + "isilti_hale.gdshader");
        if (_haloShader == null || meshes.Count == 0) return null;
        float tMin = float.MaxValue, tMax = float.MinValue;
        foreach (var (verts, xf) in meshes)
            foreach (var v0 in verts)
            {
                float t = (xf * v0 - origin).Dot(dir);
                tMin = Mathf.Min(tMin, t);
                tMax = Mathf.Max(tMax, t);
            }
        if (tMax - tMin < 1e-4f) return null;
        var prof = new float[HaloBins];
        foreach (var (verts, xf) in meshes)
            foreach (var v0 in verts)
            {
                var v = xf * v0 - origin;
                float t = v.Dot(dir);
                float r = (v - dir * t).Length();
                int b = Mathf.Clamp((int)((t - tMin) / (tMax - tMin) * HaloBins), 0, HaloBins - 1);
                prof[b] = Mathf.Max(prof[b], r);
            }
        // Kalınlığın tamamı değil, ~%70'i: ince uçlar/çıkıntılar haleyi şişirmesin.
        for (int i = 0; i < HaloBins; i++) prof[i] *= 0.7f;

        if (_haloMesh == null)
        {
            const int n = 24;
            var vs = new Vector3[(n + 1) * 2];
            var idx = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                vs[i * 2] = new Vector3(-1, (float)i / n, 0);
                vs[i * 2 + 1] = new Vector3(1, (float)i / n, 0);
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 2;
                idx[i * 6] = a; idx[i * 6 + 1] = a + 2; idx[i * 6 + 2] = a + 1;
                idx[i * 6 + 3] = a + 1; idx[i * 6 + 4] = a + 2; idx[i * 6 + 5] = a + 3;
            }
            var arr = new Godot.Collections.Array();
            arr.Resize((int)Mesh.ArrayType.Max);
            arr[(int)Mesh.ArrayType.Vertex] = vs;
            arr[(int)Mesh.ArrayType.Index] = idx;
            _haloMesh = new ArrayMesh();
            _haloMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        }
        float grow = (0.05f + 0.07f * aura.power) * len;
        var m = new ShaderMaterial { Shader = _haloShader };
        m.SetShaderParameter("aura_color", new Vector3(aura.color.R, aura.color.G, aura.color.B));
        m.SetShaderParameter("power", aura.power);
        m.SetShaderParameter("axis_origin", origin);
        m.SetShaderParameter("axis_dir", dir);
        m.SetShaderParameter("t_min", tMin);
        m.SetShaderParameter("t_max", tMax);
        m.SetShaderParameter("grow_abs", grow);
        m.SetShaderParameter("prof", prof);
        float maxR = 0;
        foreach (var p in prof) maxR = Mathf.Max(maxR, p);
        float ext = Mathf.Max(maxR + grow, (tMax - tMin) * 0.5f + grow);
        var mid = origin + dir * ((tMin + tMax) * 0.5f);
        return new MeshInstance3D
        {
            Name = "Hale", Mesh = _haloMesh, MaterialOverride = m,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(mid - Vector3.One * ext, Vector3.One * ext * 2),
        };
    }

    /// node altındaki mesh'lerin köşeleri ve root'a göre dönüşümleri (hale ölçüsü için).
    static void CollectMeshes(Node n, Transform3D xf, List<(Vector3[] verts, Transform3D xf)> list)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                list.Add((mi.Mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array(), xf));
        foreach (var c in n.GetChildren())
            if (c is Node3D c3) CollectMeshes(c3, xf * c3.Transform, list);
    }

    /// Standart silaha ışıltı: silahın deri bağlı mesh'inin sabit bir kopyası el kemiğine takılır (dinlenme pozunda
    /// model uzayı sabit kalsın, yıldızlar ve dalga animasyonla kaymasın), yalnız ışıltı malzemesiyle çizilir.
    void AttachStdAura((Color color, float power) aura)
    {
        var skel = _stdWeapon.GetNodeOrNull<Skeleton3D>(_stdWeapon.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skel == null || _stdWeapon.Mesh == null) return;
        var mat = AuraMaterial(aura, _fitHand, _fitAxis, _fitLen);
        if (mat == null) return;
        var att = new BoneAttachment3D { Name = "SilahIsilti", BoneName = _fitBone };
        skel.AddChild(att);
        _auraStd = new MeshInstance3D
        {
            Mesh = _stdWeapon.Mesh, MaterialOverride = mat, Transform = _fitBind,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        att.AddChild(_auraStd);
        var meshes = new List<(Vector3[] verts, Transform3D xf)>();
        CollectMeshes(_auraStd, Transform3D.Identity, meshes);
        var halo = AuraHalo(aura, _fitHand, _fitAxis, _fitLen, meshes);
        if (halo != null) _auraStd.AddChild(halo);
    }

    /// Model kurulunca (Setup) çağrılır: standart silahı bul, ölç, seçili silahı tak.
    void InitWeapon()
    {
        _weaponNode = null; // eski model Model ile birlikte silindi
        _auraStd = null;
        _stdWeapon = null;
        _stdWeaponMat = null;
        _fitReady = false;
        if (Model == null) return;
        _stdWeapon = FindWeaponMesh(Model);
        if (_stdWeapon != null)
        {
            _stdWeaponMat = _stdWeapon.GetActiveMaterial(0);
            _fitReady = MeasureStdWeapon();
        }
        ApplyWeapon();
    }

    static MeshInstance3D FindWeaponMesh(Node n)
    {
        if (n is MeshInstance3D mi && mi.Name == "Silah") return mi;
        foreach (var c in n.GetChildren())
        {
            var r = FindWeaponMesh(c);
            if (r != null) return r;
        }
        return null;
    }

    void ApplyWeapon()
    {
        if (_weaponNode != null && IsInstanceValid(_weaponNode))
        {
            _weaponNode.GetParent()?.RemoveChild(_weaponNode);
            _weaponNode.QueueFree();
        }
        _weaponNode = null;
        if (_auraStd != null && IsInstanceValid(_auraStd))
        {
            var att = _auraStd.GetParent();
            att?.GetParent()?.RemoveChild(att);
            att?.QueueFree();
        }
        _auraStd = null;
        if (_stdWeapon == null) return;

        if (_wModel != "" && _fitReady && AttachModel(_wModel, _wColor ?? Colors.White, _wGlow, _wAura))
        {
            _stdWeapon.Visible = false;
            return;
        }
        _stdWeapon.Visible = true;
        TintStd(_wColor);
        if (_wAura != null && _fitReady) AttachStdAura(_wAura.Value);
    }

    // ------------------------------------------------------------ standart silah

    void TintStd(Color? c)
    {
        if (c == null || _stdWeaponMat is not BaseMaterial3D src)
        {
            _stdWeapon.MaterialOverride = null;
            return;
        }
        var m = (BaseMaterial3D)src.Duplicate();
        // Rengine doğru hafif ton: gri/gümüş silah neredeyse aynı kalır, altın ve nadir mavi belli olur.
        m.AlbedoColor = src.AlbedoColor * Colors.White.Lerp(c.Value.Lightened(0.15f), 0.55f);
        _stdWeapon.MaterialOverride = m;
    }

    /// Standart silahın mesh uzayındaki ekseni, eli ve boyu. Silah tek kemiğe (sağ el) deri bağlıdır.
    bool MeasureStdWeapon()
    {
        var mi = _stdWeapon;
        var skin = mi.Skin;
        var skel = mi.GetNodeOrNull<Skeleton3D>(mi.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skin == null || skel == null || mi.Mesh == null) return false;
        var arrays = mi.Mesh.SurfaceGetArrays(0);
        var verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if (verts.Length < 8) return false;

        // Hangi kemiğe bağlı: ilk köşenin en ağır kemiği (skin bind sırası).
        int bindIdx = 0;
        var bones = arrays[(int)Mesh.ArrayType.Bones];
        var weights = arrays[(int)Mesh.ArrayType.Weights];
        if (bones.VariantType == Variant.Type.PackedInt32Array && weights.VariantType == Variant.Type.PackedFloat32Array)
        {
            var b = bones.AsInt32Array();
            var w = weights.AsFloat32Array();
            int per = b.Length / verts.Length;
            if (per > 0)
            {
                int best = 0;
                for (int k = 1; k < per; k++) if (w[k] > w[best]) best = k;
                bindIdx = b[best];
            }
        }
        if (bindIdx < 0 || bindIdx >= skin.GetBindCount()) return false;
        _fitBind = skin.GetBindPose(bindIdx);
        int boneIdx = skin.GetBindBone(bindIdx);
        string boneName = skin.GetBindName(bindIdx);
        if (string.IsNullOrEmpty(boneName) && boneIdx >= 0) boneName = skel.GetBoneName(boneIdx);
        if (string.IsNullOrEmpty(boneName)) return false;
        _fitBone = boneName;

        // Ana eksenler (kovaryansın en büyük iki özvektörü, kuvvet yöntemi).
        var c = Vector3.Zero;
        foreach (var v in verts) c += v;
        c /= verts.Length;
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var v0 in verts)
        {
            var v = v0 - c;
            xx += v.X * v.X; xy += v.X * v.Y; xz += v.X * v.Z;
            yy += v.Y * v.Y; yz += v.Y * v.Z; zz += v.Z * v.Z;
        }
        var cov = new Basis(new Vector3(xx, xy, xz), new Vector3(xy, yy, yz), new Vector3(xz, yz, zz));
        var a = PowerIter(cov, new Vector3(0.3f, 0.9f, 0.4f));
        float la = a.Dot(cov * a);
        var deflated = new Basis(
            cov.Column0 - a * (la * a.X),
            cov.Column1 - a * (la * a.Y),
            cov.Column2 - a * (la * a.Z));
        var wide = PowerIter(deflated, a.Cross(Vector3.Up).LengthSquared() > 0.01f ? a.Cross(Vector3.Up) : a.Cross(Vector3.Right));
        wide = (wide - a * wide.Dot(a)).Normalized();

        float min = float.MaxValue, max = float.MinValue;
        foreach (var v in verts)
        {
            float s = (v - c).Dot(a);
            if (s < min) min = s;
            if (s > max) max = s;
        }
        var hand = _fitBind.AffineInverse().Origin; // kemiğin dinlenme pozundaki yeri (mesh uzayı)
        float sh = (hand - c).Dot(a);
        // El, silahın sap ucuna yakın: eksen sap ucundan başa doğru baksın.
        if (Mathf.Abs(sh - min) > Mathf.Abs(sh - max))
        {
            a = -a;
            (min, max) = (-max, -min);
            sh = -sh;
        }
        sh = Mathf.Clamp(sh, min, max);
        _fitAxis = a;
        _fitWide = wide;
        _fitLen = max - min;
        _fitHand = c + a * sh;
        return _fitLen > 0.05f;
    }

    static Vector3 PowerIter(Basis m, Vector3 v)
    {
        v = v.Normalized();
        for (int i = 0; i < 40; i++)
        {
            var n = m * v;
            if (n.LengthSquared() < 1e-12f) break;
            v = n.Normalized();
        }
        return v;
    }

    // ------------------------------------------------------------ özel model

    bool AttachModel(string model, Color color, bool glowing, (Color color, float power)? aura)
    {
        var scene = LoadFirst(WeaponDir + model);
        if (scene == null) return false;
        var skel = _stdWeapon.GetNodeOrNull<Skeleton3D>(_stdWeapon.Skeleton) ?? FindNode<Skeleton3D>(Model);
        if (skel == null) return false;

        var fit = WeaponFit.TryGetValue(model, out var f) ? f : (0.15f, 1f, false);
        float len = _fitLen * fit.Item2;
        var axis = _fitAxis;
        if (fit.Item3 && axis.Y < 0) axis = -axis;
        var y = axis * len;
        var x = _fitWide * len;
        var z = _fitWide.Cross(axis).Normalized() * len;
        var origin = _fitHand - axis * (fit.Item1 * len);
        var meshXf = new Transform3D(new Basis(x, y, z), origin);

        var att = new BoneAttachment3D { Name = "OzelSilah", BoneName = _fitBone };
        skel.AddChild(att);
        var inst = scene.Instantiate<Node3D>();
        inst.Transform = _fitBind * meshXf;
        att.AddChild(inst);
        // Meshy modeli: sap y=0, uç y=1, boy 1 birim.
        var auraMat = aura == null ? null : AuraMaterial(aura.Value, Vector3.Zero, Vector3.Up, 1f);
        PaintWeapon(inst, color, glowing ? 1.6f : 1.0f, WeaponTinted(model), auraMat);
        if (aura != null)
        {
            var meshes = new List<(Vector3[] verts, Transform3D xf)>();
            CollectMeshes(inst, Transform3D.Identity, meshes);
            var halo = AuraHalo(aura.Value, Vector3.Zero, Vector3.Up, 1f, meshes);
            if (halo != null) inst.AddChild(halo);
        }
        _weaponNode = att;
        return true;
    }

    /// Geliştirici aracı (ikon çizimi) için: bir silah modelini eşya rengiyle boyar.
    public static void PaintWeaponNode(Node n, string model, Color color, float glow) => PaintWeapon(n, color, glow, WeaponTinted(model), null);

    static void PaintWeapon(Node n, Color color, float glow, bool tinted, Material aura)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++)
            {
                var tex = (mi.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D)?.AlbedoTexture;
                _weaponShader ??= ResourceLoader.Load<Shader>(WeaponDir + "silah.gdshader");
                if (_weaponShader == null) return;
                var m = new ShaderMaterial { Shader = _weaponShader };
                if (tex != null) m.SetShaderParameter("albedo_tex", tex);
                m.SetShaderParameter("tint", color);
                m.SetShaderParameter("glow", glow);
                m.SetShaderParameter("tint_mix", tinted ? 1.0f : 0.0f);
                if (aura != null) m.NextPass = aura;
                mi.SetSurfaceOverrideMaterial(i, m);
            }
        }
        foreach (var c in n.GetChildren()) PaintWeapon(c, color, glow, tinted, aura);
    }
}
