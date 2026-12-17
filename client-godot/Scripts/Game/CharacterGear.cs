// Karakterin üstünde görünen takılı eşyalar (silah dışında): kask, zırh, eldiven, çizme, yüzük, küpe, kemer, kolye.
// Silah ayrı sistemde (CharacterWeapon.cs). Kendi karakterimizde envanterden, diğer oyuncularda sunucunun gönderdiği
// EntityInfo.gear listesinden gelir (0.57.0+).
//
// Eşyanın "model" alanı doluysa (esyalar.yaml → model: kask_demir) Giyim/<model>.glb karakterin vücudundaki yerine
// takılır; boşsa eşya karakterde görünmez (yalnız pencerede ikonu). Yerleşim ve model biçimi: Giyim/OKU.md.
//
// Soketler (anatomiye uygun takma yerleri) her karakter modelinde kendiliğinden ölçülür: dinlenme pozunda her kemiğe
// bağlı köşelerin kutusu çıkarılır (baş, boyun, göğüs, eller, kalça, ayaklar) ve yerler bu kutulardan bulunur:
//   Kask      baş kutusunun ortası               Küpe 1 / 2  sağ / sol kulak (baş kutusunun yanları)
//   Kolye     boynun dibi, önü                    Zırh        göğsün ortası
//   Eldiven   iki el (sol el aynalanır)           Yüzük 1 / 2 sağ / sol elin parmak hizası
//   Kemer     belin ortası                        Çizme       iki ayağın tabanı (sol aynalanır)
// (1 numaralar sağ tarafta: Karakter penceresinde karakter bize bakar, sağ eli ekranın solunda; 1'li yuvalar da solda.)
// Böylece aynı yüzük modeli insan ve elf, savaşçı ve büyücü karakterlerin hepsinde parmağa denk gelir.
//
// Soket uzayı: +Y yukarı, +X karakterin sağı, +Z karakterin arkası (Godot'ta karakter -Z'ye bakar), 1 birim = 1 m,
// 1,8 m boyunda bir karaktere göre. Karakter daha kısa/uzunsa model aynı oranda küçülür/büyür.
//
// Tam zırh (giyilen gövde): Giyim/<model>.glb kendi iskeletini (karakterlerle aynı kemik adları: Hips, Spine02, Head,
// LeftHand...) ve deriye bağlı mesh'lerini içeriyorsa, mesh'ler karakterin iskeletine bağlanır ve animasyonla birlikte
// hareket eder. Zırh yuvasında böyle bir model takılınca karakterin kendi gövdesi gizlenir (Meshy'de "aynı karakter,
// başka zırhla" üretilip aynı iskelete bağlanan model). Kask/eldiven/çizmede deriye bağlı model gövdenin üstüne giyilir.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    public const string GearDir = "res://Giyim/";

    /// Soket uzayının ölçeği: modeller 1,8 m boyundaki karaktere göre yapılır.
    const float GearRefHeight = 1.8f;

    /// Silah dışında karakterde görünebilen yuvalar (Karakter penceresindeki yerleşim de bu yuvalar).
    public static readonly EquipSlot[] GearSlots =
    {
        EquipSlot.EquipHelmet, EquipSlot.EquipEarring1, EquipSlot.EquipEarring2, EquipSlot.EquipNecklace,
        EquipSlot.EquipArmor, EquipSlot.EquipGloves, EquipSlot.EquipRing1, EquipSlot.EquipRing2,
        EquipSlot.EquipBelt, EquipSlot.EquipBoots,
    };

    /// Modele özel ince ayar: soket uzayında kaydırma (m) ve boy çarpanı. Tabloda yoksa (0, 1).
    static readonly Dictionary<string, (Vector3 offset, float scale)> GearFit = new Dictionary<string, (Vector3, float)>
    {
    };

    /// Bir soket: bağlı olduğu kemik, kemiğin bind pozu (mesh uzayı → kemik uzayı) ve soketin mesh uzayındaki dönüşümü.
    struct GearSocket
    {
        public string Bone;
        public Transform3D Bind;
        public Transform3D Mesh;
    }

    /// Bir yuvadaki görünen eşya: eşya kodu, artısı ve takılan düğümler.
    class GearPiece
    {
        public string ItemId = "";
        public int Plus;
        public readonly List<Node> Nodes = new List<Node>();
    }

    readonly Dictionary<EquipSlot, (string id, int plus)> _gearWant = new Dictionary<EquipSlot, (string, int)>();
    readonly Dictionary<EquipSlot, GearPiece> _gear = new Dictionary<EquipSlot, GearPiece>();
    Dictionary<string, List<GearSocket>> _sockets; // soket adı → (eldiven/çizme gibi çiftlerde iki) soket
    Skeleton3D _gearSkel;
    readonly List<MeshInstance3D> _bodyMeshes = new List<MeshInstance3D>();
    bool _bodyHidden;

    /// Silah dışındaki takılı eşyaları ayarlar (eksik yuvalar boşalır). Kendi karakterimizde envanterden,
    /// diğer oyuncularda EntityInfo.gear'den.
    public void SetGear(IEnumerable<EquippedItem> items)
    {
        var want = new Dictionary<EquipSlot, (string, int)>();
        if (items != null)
            foreach (var e in items)
                if (e != null && e.Slot != EquipSlot.EquipWeapon && !string.IsNullOrEmpty(e.ItemId))
                    want[e.Slot] = (e.ItemId, e.Plus);
        bool same = want.Count == _gearWant.Count;
        if (same)
            foreach (var kv in want)
                if (!_gearWant.TryGetValue(kv.Key, out var o) || o != kv.Value) { same = false; break; }
        if (same) return;
        _gearWant.Clear();
        foreach (var kv in want) _gearWant[kv.Key] = kv.Value;
        ApplyGear();
    }

    /// Model kurulunca (Setup) çağrılır: soketleri ölç, takılı eşyaları yeniden tak.
    void InitGear()
    {
        _gear.Clear();      // eski düğümler eski Model ile birlikte silindi
        _sockets = null;
        _bodyMeshes.Clear();
        _bodyHidden = false;
        _gearSkel = Model == null ? null : FindNode<Skeleton3D>(Model);
        if (_gearSkel == null) return;
        CollectBodyMeshes(Model);
        _sockets = MeasureSockets();
        ApplyGear();
    }

    void CollectBodyMeshes(Node n)
    {
        if (n is MeshInstance3D mi && mi.Skin != null && mi.Name != "Silah") _bodyMeshes.Add(mi);
        foreach (var c in n.GetChildren())
            if (c is not BoneAttachment3D) CollectBodyMeshes(c);
    }

    void ApplyGear()
    {
        if (_sockets == null) return;
        // Değişen yuvaları sök.
        foreach (var slot in new List<EquipSlot>(_gear.Keys))
        {
            var p = _gear[slot];
            if (_gearWant.TryGetValue(slot, out var w) && w.id == p.ItemId && w.plus == p.Plus) continue;
            foreach (var n in p.Nodes)
                if (IsInstanceValid(n))
                {
                    n.GetParent()?.RemoveChild(n);
                    n.QueueFree();
                }
            _gear.Remove(slot);
        }
        // Yenilerini tak.
        foreach (var kv in _gearWant)
        {
            if (_gear.ContainsKey(kv.Key)) continue;
            var piece = new GearPiece { ItemId = kv.Value.id, Plus = kv.Value.plus };
            _gear[kv.Key] = piece;
            var item = GameDB.Item(kv.Value.id);
            if (item == null || string.IsNullOrEmpty(item.Model)) continue;
            var scene = LoadFirst(GearDir + item.Model);
            if (scene == null) continue;
            AttachGear(kv.Key, item.Model, scene, piece);
        }
        // Tam zırh varsa karakterin kendi gövdesi gizlenir.
        bool hide = _gear.TryGetValue(EquipSlot.EquipArmor, out var armor) && armor.Nodes.Count > 0 &&
                    armor.Nodes[0] is MeshInstance3D { Skin: not null };
        if (hide != _bodyHidden)
        {
            _bodyHidden = hide;
            foreach (var m in _bodyMeshes)
                if (IsInstanceValid(m)) m.Visible = !hide;
        }
    }

    /// Yuvanın soket adı (eldiven ve çizme iki soketli: sol ve sağ).
    static string SocketName(EquipSlot slot) => slot switch
    {
        EquipSlot.EquipHelmet => "bas",
        EquipSlot.EquipEarring1 => "kulak_sag",
        EquipSlot.EquipEarring2 => "kulak_sol",
        EquipSlot.EquipNecklace => "boyun",
        EquipSlot.EquipArmor => "gogus",
        EquipSlot.EquipGloves => "eller",
        EquipSlot.EquipRing1 => "parmak_sag",
        EquipSlot.EquipRing2 => "parmak_sol",
        EquipSlot.EquipBelt => "bel",
        EquipSlot.EquipBoots => "ayaklar",
        _ => "",
    };

    void AttachGear(EquipSlot slot, string model, PackedScene scene, GearPiece piece)
    {
        var inst = scene.Instantiate<Node3D>();
        // Deriye bağlı model (tam zırh, giyilen kask/eldiven/çizme): mesh'ler karakterin iskeletine bağlanır.
        var skinned = new List<MeshInstance3D>();
        CollectSkinned(inst, skinned);
        if (skinned.Count > 0)
        {
            foreach (var mi in skinned)
            {
                var xf = mi.Transform;
                mi.GetParent().RemoveChild(mi);
                mi.Owner = null;
                mi.Name = "Giyim_" + slot;
                _gearSkel.AddChild(mi);
                mi.Transform = xf;
                mi.Skeleton = mi.GetPathTo(_gearSkel);
                Stil.Uygula(mi, Stil.Tur.Karakter);
                piece.Nodes.Add(mi);
            }
            inst.QueueFree();
            return;
        }
        if (!_sockets.TryGetValue(SocketName(slot), out var socks) || socks.Count == 0)
        {
            inst.QueueFree();
            return;
        }
        var fit = GearFit.TryGetValue(model, out var f) ? f : (Vector3.Zero, 1f);
        for (int i = 0; i < socks.Count; i++)
        {
            var s = socks[i];
            var node = i == 0 ? inst : scene.Instantiate<Node3D>();
            var att = new BoneAttachment3D { Name = "Giyim_" + slot + (i > 0 ? "_" + i : ""), BoneName = s.Bone };
            _gearSkel.AddChild(att);
            // Çiftlerde ilk soket sol taraftır: model aynalanır (sağ el/ayak için yapılmış model sola da uysun).
            var local = new Transform3D(Basis.Identity.Scaled(Vector3.One * fit.Item2), fit.Item1);
            if (socks.Count == 2 && i == 0) local = new Transform3D(Basis.Identity.Scaled(new Vector3(-1, 1, 1)), Vector3.Zero) * local;
            node.Transform = s.Bind * s.Mesh * local;
            att.AddChild(node);
            Stil.Uygula(node, Stil.Tur.Karakter);
            foreach (var mi in MeshesUnder(node)) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            piece.Nodes.Add(att);
        }
    }

    static void CollectSkinned(Node n, List<MeshInstance3D> list)
    {
        if (n is MeshInstance3D mi && mi.Skin != null) list.Add(mi);
        foreach (var c in n.GetChildren()) CollectSkinned(c, list);
    }

    static IEnumerable<MeshInstance3D> MeshesUnder(Node n)
    {
        if (n is MeshInstance3D mi) yield return mi;
        foreach (var c in n.GetChildren())
            foreach (var m in MeshesUnder(c)) yield return m;
    }

    // ------------------------------------------------------------ soket ölçümü

    /// Kemik adı adayları (Meshy: Hips, Spine02, neck, Head, LeftHand...; Quaternius ve Mixamo benzeri adlar da).
    static readonly Dictionary<string, string[]> BoneAliases = new Dictionary<string, string[]>
    {
        { "head", new[] { "head" } },
        { "neck", new[] { "neck", "neck01", "neck_01" } },
        { "chest", new[] { "spine02", "spine2", "chest", "upperchest", "spine_02", "spine1", "spine01" } },
        { "hips", new[] { "hips", "pelvis", "root_hips" } },
        { "lhand", new[] { "lefthand", "hand.l", "hand_l", "l_hand", "handl", "lowerarm.l" } },
        { "rhand", new[] { "righthand", "hand.r", "hand_r", "r_hand", "handr", "lowerarm.r" } },
        { "lfoot", new[] { "leftfoot", "foot.l", "foot_l", "l_foot", "footl" } },
        { "rfoot", new[] { "rightfoot", "foot.r", "foot_r", "r_foot", "footr" } },
        { "larm", new[] { "leftarm", "upperarm.l", "upperarm_l", "l_upperarm", "leftshoulder" } },
        { "rarm", new[] { "rightarm", "upperarm.r", "upperarm_r", "r_upperarm", "rightshoulder" } },
    };

    static string Norm(string s) => s.ToLowerInvariant().Replace("mixamorig:", "").Replace(" ", "");

    /// Gövde mesh'lerinden kemik kutularını çıkarıp soketleri hesaplar. Ölçülemezse boş sözlük.
    Dictionary<string, List<GearSocket>> MeasureSockets()
    {
        var result = new Dictionary<string, List<GearSocket>>();
        // Kemik adı → (bind pozu, mesh uzayındaki köşeleri). En çok köşesi olan gövde mesh'i esas alınır.
        MeshInstance3D body = null;
        int bodyVerts = 0;
        foreach (var m in _bodyMeshes)
        {
            if (m.Mesh is not ArrayMesh am) continue;
            int n = 0;
            for (int s = 0; s < am.GetSurfaceCount(); s++) n += am.SurfaceGetArrayLen(s);
            if (n > bodyVerts) { bodyVerts = n; body = m; }
        }
        if (body == null || body.Skin == null) return result;
        var skin = body.Skin;
        var bindOf = new Dictionary<string, (int bind, Transform3D pose)>();
        for (int i = 0; i < skin.GetBindCount(); i++)
        {
            string name = skin.GetBindName(i);
            int bi = skin.GetBindBone(i);
            if (string.IsNullOrEmpty(name) && bi >= 0) name = _gearSkel.GetBoneName(bi);
            if (!string.IsNullOrEmpty(name)) bindOf[Norm(name)] = (i, skin.GetBindPose(i));
        }
        string Find(string key)
        {
            foreach (var a in BoneAliases[key]) if (bindOf.ContainsKey(a)) return a;
            return null;
        }
        var bones = new Dictionary<string, string>();
        foreach (var k in BoneAliases.Keys) bones[k] = Find(k);
        if (bones["head"] == null || bones["hips"] == null || bones["lhand"] == null || bones["rhand"] == null) return result;

        // Karakterin yönleri (mesh uzayında): yukarı kalçadan başa, sağ sol koldan sağ kola; arka = sağ × yukarı.
        Vector3 Origin(string b) => bindOf[b].pose.AffineInverse().Origin;
        var up = (Origin(bones["head"]) - Origin(bones["hips"])).Normalized();
        var la = bones["larm"] ?? bones["lhand"];
        var ra = bones["rarm"] ?? bones["rhand"];
        var right = Origin(ra) - Origin(la);
        right = (right - up * right.Dot(up)).Normalized();
        var back = right.Cross(up).Normalized();

        // Her kemiğe ağırlıkla bağlı köşelerin kutusu (karakterin eksenlerinde).
        var boxes = new Dictionary<int, (Vector3 min, Vector3 max, Vector3 far, float farD)>();
        var wanted = new Dictionary<int, string>();
        foreach (var kv in bones)
            if (kv.Value != null) wanted[bindOf[kv.Value].bind] = kv.Value;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int s = 0; s < body.Mesh.GetSurfaceCount(); s++)
        {
            var arr = body.Mesh.SurfaceGetArrays(s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var bv = arr[(int)Mesh.ArrayType.Bones];
            var wv = arr[(int)Mesh.ArrayType.Weights];
            if (bv.VariantType != Variant.Type.PackedInt32Array || wv.VariantType != Variant.Type.PackedFloat32Array) continue;
            var b = bv.AsInt32Array();
            var w = wv.AsFloat32Array();
            int per = verts.Length > 0 ? b.Length / verts.Length : 0;
            if (per == 0) continue;
            for (int v = 0; v < verts.Length; v++)
            {
                var p = verts[v];
                var q = new Vector3(p.Dot(right), p.Dot(up), p.Dot(back));
                minY = Mathf.Min(minY, q.Y);
                maxY = Mathf.Max(maxY, q.Y);
                int best = 0;
                for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                int bind = b[v * per + best];
                if (!wanted.ContainsKey(bind)) continue;
                var o = Origin(wanted[bind]);
                var oq = new Vector3(o.Dot(right), o.Dot(up), o.Dot(back));
                float d = (q - oq).LengthSquared();
                if (boxes.TryGetValue(bind, out var bx))
                    boxes[bind] = (bx.min.Min(q), bx.max.Max(q), d > bx.farD ? q : bx.far, Mathf.Max(d, bx.farD));
                else
                    boxes[bind] = (q, q, q, d);
            }
        }
        float height = maxY - minY;
        if (height <= 1e-4f) return result;
        float unit = height / GearRefHeight; // soket uzayı (m) → mesh birimi

        bool Box(string key, out Vector3 min, out Vector3 max, out Vector3 far)
        {
            min = max = far = Vector3.Zero;
            var bn = bones[key];
            if (bn == null || !boxes.TryGetValue(bindOf[bn].bind, out var bx)) return false;
            (min, max, far) = (bx.min, bx.max, bx.far);
            return true;
        }
        void Add(string name, string key, Vector3 q)
        {
            var bn = bones[key];
            if (bn == null) return;
            // Karakter eksenlerinden mesh uzayına; eksenler unit ile ölçeklenir (soket uzayı metre, 1,8 m boy).
            var xf = new Transform3D(new Basis(right * unit, up * unit, back * unit), right * q.X + up * q.Y + back * q.Z);
            if (!result.TryGetValue(name, out var list)) result[name] = list = new List<GearSocket>();
            list.Add(new GearSocket { Bone = OriginalName(bn), Bind = bindOf[bn].pose, Mesh = xf });
        }

        if (Box("head", out var hMin, out var hMax, out _))
        {
            var c = (hMin + hMax) * 0.5f;
            Add("bas", "head", c);
            // Kulaklar: başın yanları, kutunun ortasının biraz altında (kulak memesi), derinlikte ortada.
            float ey = Mathf.Lerp(hMin.Y, hMax.Y, 0.38f);
            Add("kulak_sol", "head", new Vector3(hMin.X, ey, c.Z));
            Add("kulak_sag", "head", new Vector3(hMax.X, ey, c.Z));
        }
        // Kolye: boynun dibi (boyun kemiğinin başladığı yer), önde. Derinlik için boyun kutusu güvenilmez (uzun saç,
        // sakal, kukuleta da boyna bağlı): boyun kemiği ile göğsün ön yüzü arasının ortasından biraz önü.
        bool hasChest = Box("chest", out var cMin, out var cMax, out _);
        if (bones["neck"] != null || bones["head"] != null)
        {
            var nk = bones["neck"] ?? bones["head"];
            var no = Origin(nk);
            var nq = new Vector3(no.Dot(right), no.Dot(up), no.Dot(back));
            float z = hasChest ? Mathf.Lerp(nq.Z, cMin.Z, 0.55f) : nq.Z;
            Add("boyun", nk, new Vector3(nq.X, nq.Y, z));
        }
        if (hasChest)
            Add("gogus", "chest", (cMin + cMax) * 0.5f);
        if (Box("hips", out var pMin, out var pMax, out _))
        {
            var o = Origin(bones["hips"]);
            Add("bel", "hips", new Vector3((pMin.X + pMax.X) * 0.5f, o.Dot(up), (pMin.Z + pMax.Z) * 0.5f));
        }
        foreach (var (key, side) in new[] { ("lhand", "sol"), ("rhand", "sag") })
        {
            if (!Box(key, out var mn, out var mx, out var far)) continue;
            var o = Origin(bones[key]);
            var oq = new Vector3(o.Dot(right), o.Dot(up), o.Dot(back));
            Add("eller", key, (mn + mx) * 0.5f);
            // Yüzük: bilekten parmak ucuna doğru yolun ~%65'i (parmak kemiği yok; elin en uzak köşesine göre).
            Add("parmak_" + side, key, oq.Lerp(far, 0.65f));
        }
        foreach (var key in new[] { "lfoot", "rfoot" })
        {
            if (!Box(key, out var mn, out var mx, out _)) continue;
            Add("ayaklar", key, new Vector3((mn.X + mx.X) * 0.5f, mn.Y, (mn.Z + mx.Z) * 0.5f));
        }
        return result;
    }

    /// Norm() ile küçültülmüş kemik adının iskeletteki asıl adı.
    string OriginalName(string norm)
    {
        for (int i = 0; i < _gearSkel.GetBoneCount(); i++)
            if (Norm(_gearSkel.GetBoneName(i)) == norm) return _gearSkel.GetBoneName(i);
        return norm;
    }

    /// Geliştirici aracı (soket testi): bir yuvaya eşya kodu olmadan doğrudan bir sahne takar.
    public void DevAttachGear(EquipSlot slot, PackedScene scene)
    {
        if (_sockets == null || scene == null) return;
        var piece = new GearPiece { ItemId = "dev_" + slot };
        _gear[slot] = piece;
        _gearWant[slot] = (piece.ItemId, 0);
        AttachGear(slot, "dev", scene, piece);
    }

    /// Geliştirici aracı: ölçülen soketlerin adları ve mesh uzayındaki yerleri (soket testi işaretleri için).
    public IEnumerable<(string name, string bone, Transform3D bindXf)> DebugSockets()
    {
        if (_sockets == null) yield break;
        foreach (var kv in _sockets)
            foreach (var s in kv.Value)
                yield return (kv.Key, s.Bone, s.Bind * s.Mesh);
    }
}
