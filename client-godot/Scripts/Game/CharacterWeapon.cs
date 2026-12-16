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
        // Kendi renkleriyle gelen modeller (Aralık 2026, Meshy): boyanmaz, eşyanın rengi yalnız kenar halesinde görünür.
        { "kilic_celik", (0.10f, 1.1f, false) },
        { "kilic_kizil", (0.14f, 1.15f, false) },
        { "kilic_mor", (0.14f, 1.15f, false) },
        { "kilic_pembe", (0.12f, 1.15f, false) },
        { "kilic_sovalye", (0.17f, 1.2f, false) },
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

    /// Elde görünecek silahı ayarlar (eşya kodu; boşsa sınıfın standart silahı).
    public void SetWeapon(string itemId)
    {
        itemId ??= "";
        if (itemId == _weaponId) return;
        _weaponId = itemId;
        var item = GameDB.Item(itemId);
        if (item == null) SetWeaponLook("", null, false);
        else SetWeaponLook(item.Model, GameDB.ItemColor(item), item.Unique || item.Rare);
    }

    string _wModel = "";
    Color? _wColor;
    bool _wGlow;

    /// Görünüşü doğrudan ayarlar: model (Silahlar/<model>.glb, boşsa standart silah), renk (null: boyasız).
    public void SetWeaponLook(string model, Color? color, bool glow)
    {
        _wModel = model ?? "";
        _wColor = color;
        _wGlow = glow;
        ApplyWeapon();
    }

    /// Model kurulunca (Setup) çağrılır: standart silahı bul, ölç, seçili silahı tak.
    void InitWeapon()
    {
        _weaponNode = null; // eski model Model ile birlikte silindi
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
        if (_stdWeapon == null) return;

        if (_wModel != "" && _fitReady && AttachModel(_wModel, _wColor ?? Colors.White, _wGlow))
        {
            _stdWeapon.Visible = false;
            return;
        }
        _stdWeapon.Visible = true;
        TintStd(_wColor);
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

    bool AttachModel(string model, Color color, bool glowing)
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
        PaintWeapon(inst, color, glowing ? 1.6f : 1.0f, WeaponTinted(model));
        _weaponNode = att;
        return true;
    }

    /// Geliştirici aracı (ikon çizimi) için: bir silah modelini eşya rengiyle boyar.
    public static void PaintWeaponNode(Node n, string model, Color color, float glow) => PaintWeapon(n, color, glow, WeaponTinted(model));

    static void PaintWeapon(Node n, Color color, float glow, bool tinted)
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
                mi.SetSurfaceOverrideMaterial(i, m);
            }
        }
        foreach (var c in n.GetChildren()) PaintWeapon(c, color, glow, tinted);
    }
}
