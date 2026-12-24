// Şehir NPC'lerinin (Tüccar, Hazinedar, Demirci, Tellal...) görünüşü: 3D model + durma animasyonu.
// Oyuncu yaklaşınca ona döner ve (varsa) selam animasyonunu bir kez oynatır.
//
// MODEL EKLEMEK (kod gerekmez) — ayrıntı: client-godot/README.md, "NPC modelleri":
//   res://NPC/tuccar.glb          ← model + "Idle" (bekleme) ve "Selam" klipleri tek dosyada (tools/tripo/npc_bekleme.py)
//   res://NPC/hazinedar.glb, tellal.glb, demirci.glb, kahya.glb, bankaci.glb, pvp_tuccar.glb
//   res://NPC/varsayilan.fbx      ← o NPC'ye özel model yoksa bu kullanılır
//   res://NPC/tuccar_selam.fbx    ← (isteğe bağlı) yaklaşınca bir kez oynar (Mixamo: "Without Skin")
// .fbx yerine .glb / .gltf / .tscn de olur. Ad, sunucudaki NPC kodudur (server/data/genel.yaml → sehir).
// Model yoksa NPC'ye göre renkli, basit bir yer tutucu çizilir.

using System.Collections.Generic;
using Godot;

public partial class NpcView : Node3D
{
    public const string ModelDir = "res://NPC/";
    static readonly string[] Extensions = { ".tscn", ".glb", ".gltf", ".fbx" };
    static readonly Dictionary<string, PackedScene> SceneCache = new Dictionary<string, PackedScene>();

    /// Oyuncu bu kadar yaklaşınca NPC ona döner (metre).
    const float GreetRange = 7f;
    /// Modelin hedef boyu: indirilen model çok büyük/küçükse (cm/m farkı) bu boya ölçeklenir.
    const float TargetHeight = 1.8f;

    public string TypeId { get; private set; }
    /// İsim plakasının yerden yüksekliği.
    public float Height { get; private set; } = 2.0f;

    Node3D _model;
    AnimationPlayer _anim;
    string _idle, _greet;
    bool _playerNear;
    float _yaw;

    /// NPC'nin unvanı (isim plakasında adın altında küçük yazı).
    public static string Title(string typeId) => typeId switch
    {
        "tuccar" => "Dükkân",
        "hazinedar" => "Kutu Açma",
        "tellal" => "Pazar Duyuruları",
        "demirci" => "Eşya Yükseltme",
        "bankaci" => "Ortak Banka",
        "kahya" => "Ödüller · Görevler",
        "pvp_tuccar" => "PvP Tüccarı",
        "bayrak" => "Sınır Savaşı Bayrağı",
        _ => "",
    };

    /// Bölge tüccarları şehirdeki tüccarla aynı koddadır (tuccar); hikâyedeki kişiliklerine göre başka NPC'nin modelini
    /// renklendirerek kullanırlar (hikaye.yaml → kisiler; portreleri de böyle: HikayeResimleriTest.cs).
    static readonly Dictionary<string, (string Model, Color Ton)> KisiGorunusu = new()
    {
        ["silvanus"] = ("tuccar", new Color("#c4e0b4")),
        ["charon"] = ("hazinedar", new Color("#a8c4cc")),
        ["ptolemaios"] = ("bankaci", new Color("#f0c088")),
        ["vulcanus"] = ("demirci", new Color("#dca890")),
    };

    string _kisi = "";

    /// ad: sunucudaki adı; yalnız bölge tüccarını tanımak için.
    public void Setup(string typeId, string ad = "")
    {
        string kisi = typeId == "tuccar" ? GameDB.KisiKodu(ad) : "";
        if (_model != null && typeId == TypeId && kisi == _kisi) return;
        _kisi = kisi;
        _model?.QueueFree();
        _anim = null;
        _idle = _greet = null;
        TypeId = typeId ?? "";

        Color? ton = null;
        string dosya = TypeId;
        if (KisiGorunusu.TryGetValue(_kisi, out var g)) (dosya, ton) = (g.Model, g.Ton);
        var scene = LoadFirst(ModelDir + dosya) ?? (OldModel(TypeId) is string old ? LoadFirst(ModelDir + old) : null)
                    ?? LoadFirst(ModelDir + "varsayilan");
        if (scene != null)
        {
            _model = scene.Instantiate<Node3D>();
            _model.Name = "Model";
            AddChild(_model);
            Stil.Uygula(_model, Stil.Tur.Npc, ton);
            FitHeight();
            // Kale modelinin taşı burada yükseklik haritasından bir karış yukarıda: ayakları taşa gömülüyordu.
            if (TypeId == "bankaci") _model.Position += new Vector3(0, 0.17f, 0);
            SetupAnimations();
        }
        else
        {
            _model = MakePlaceholder(TypeId);
            AddChild(_model);
            Stil.Uygula(_model, Stil.Tur.Npc);
            Height = 2.0f;
        }
    }

    /// Kendi modeli olmayan NPC'nin kullanacağı başka NPC modeli.
    static string OldModel(string typeId) => typeId switch
    {
        "bolge_tuccar" => "tuccar",
        _ => null,
    };

    /// Harita boşaltılınca (HaritaYukleyici.cs).
    public static void Bosalt() => SceneCache.Clear();

    static PackedScene LoadFirst(string basePath)
    {
        foreach (var ext in Extensions)
        {
            string path = basePath + ext;
            if (SceneCache.TryGetValue(path, out var cached)) return cached;
            if (!ResourceLoader.Exists(path)) continue;
            var s = ResourceLoader.Load<PackedScene>(path);
            SceneCache[path] = s;
            return s;
        }
        return null;
    }

    // ------------------------------------------------------------ model boyu

    /// Modelin boyunu ölçer; makul değilse (ör. santimetre ile gelmiş) TargetHeight'a ölçekler.
    void FitHeight()
    {
        var box = MeshBounds(_model, Transform3D.Identity);
        float h = box.HasValue ? box.Value.End.Y : 0f;
        if (h < 0.5f || h > 4f)
        {
            if (h > 0.001f)
            {
                float k = TargetHeight / h;
                _model.Scale *= k;
                h = TargetHeight;
            }
            else h = TargetHeight;
        }
        Height = h + 0.35f;
    }

    static Aabb? MeshBounds(Node n, Transform3D parent)
    {
        var xf = n is Node3D n3 ? parent * n3.Transform : parent;
        Aabb? box = null;
        if (n is MeshInstance3D mi && mi.Mesh != null)
            box = xf * mi.GetAabb();
        foreach (var c in n.GetChildren())
        {
            var cb = MeshBounds(c, xf);
            if (cb.HasValue) box = box.HasValue ? box.Value.Merge(cb.Value) : cb;
        }
        return box;
    }

    // ------------------------------------------------------------ animasyon

    void SetupAnimations()
    {
        _anim = FindAnimationPlayer(_model);
        if (_anim == null) return;
        SeyrekKlip.Ekle(_anim, this);

        // Durma animasyonu: adında "idle" geçen; yoksa Mixamo'nun "mixamo_com"u; yoksa en uzunu.
        // (Mixamo dosyalarında bir de boş/kısa "Take 001" olur, o atlanır.)
        double longest = -1;
        string mixamo = null, longestName = null;
        foreach (var n in _anim.GetAnimationList())
        {
            if (n == "RESET") continue;
            string lower = n.ToLowerInvariant();
            if (lower.Contains("idle")) { _idle = n; break; }
            if (mixamo == null && lower.Contains("mixamo")) mixamo = n;
            double len = _anim.GetAnimation(n).Length;
            if (len > longest) { longest = len; longestName = n; }
        }
        _idle ??= mixamo ?? longestName;

        // Ayrı dosyadaki selam animasyonu (aynı karakter, "Without Skin").
        var greet = LoadFirst(ModelDir + TypeId + "_selam");
        if (greet != null)
        {
            var tmp = greet.Instantiate();
            var ap = FindAnimationPlayer(tmp);
            if (ap != null)
            {
                foreach (var n in ap.GetAnimationList())
                {
                    if (n == "RESET" || ap.GetAnimation(n).Length < 0.5f) continue; // boş "Take 001"
                    var lib = new AnimationLibrary();
                    var a = (Animation)ap.GetAnimation(n).Duplicate();
                    a.LoopMode = Animation.LoopModeEnum.None;
                    lib.AddAnimation("selam", a);
                    if (!_anim.HasAnimationLibrary("npc")) _anim.AddAnimationLibrary("npc", lib);
                    _greet = "npc/selam";
                    break;
                }
            }
            tmp.Free();
        }

        // Selam modelin kendi içindeyse (tools/tripo/npc_bekleme.py) o kullanılır.
        if (_greet == null && _anim.HasAnimation("Selam"))
        {
            _greet = "Selam";
            _anim.GetAnimation(_greet).LoopMode = Animation.LoopModeEnum.None;
        }

        if (_idle != null)
        {
            _anim.GetAnimation(_idle).LoopMode = Animation.LoopModeEnum.Linear;
            _anim.Play(_idle);
            // Aynı modeli kullanan NPC'ler aynı anda kıpırdamasın.
            _anim.Seek(GD.Randf() * _anim.CurrentAnimationLength, true);
        }
        _anim.AnimationFinished += name =>
        {
            if (name.ToString() == _greet && _idle != null) _anim.Play(_idle, 0.3);
        };
    }

    static AnimationPlayer FindAnimationPlayer(Node n)
    {
        if (n is AnimationPlayer ap) return ap;
        foreach (var c in n.GetChildren())
        {
            var r = FindAnimationPlayer(c);
            if (r != null) return r;
        }
        return null;
    }

    // ------------------------------------------------------------ oyuncuya dönme

    public override void _Process(double delta)
    {
        var me = LocalPlayer.Instance;
        if (me == null || !IsInstanceValid(me)) return;
        var d = me.GlobalPosition - GlobalPosition;
        d.Y = 0;
        bool near = d.LengthSquared() < GreetRange * GreetRange;

        if (near && !_playerNear && _greet != null && _anim != null) _anim.Play(_greet, 0.25);
        _playerNear = near;

        // Kök düğüm sunucunun yönünü taşır; biz sadece modeli yerel olarak döndürürüz.
        float want = 0f;
        if (near && d.LengthSquared() > 0.01f)
        {
            float worldYaw = Mathf.Atan2(d.X, d.Z); // 0 = +Z
            float parentYaw = GetParentOrNull<Node3D>()?.GlobalRotation.Y ?? 0f;
            want = Mathf.AngleDifference(parentYaw, worldYaw);
        }
        _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-5f * (float)delta));
        Rotation = new Vector3(0, _yaw, 0);
    }

    // ------------------------------------------------------------ yer tutucu

    /// Model gelene kadar: NPC'ye göre renkli cüppe, baş, şapka/önlük ve elinde mesleğinin eşyası.
    static Node3D MakePlaceholder(string typeId)
    {
        var root = new Node3D { Name = "Model" };
        Color robe = typeId switch
        {
            "tuccar" => new Color(0.55f, 0.25f, 0.6f),
            "hazinedar" => new Color(0.2f, 0.45f, 0.65f),
            "tellal" => new Color(0.7f, 0.2f, 0.15f),
            "demirci" => new Color(0.35f, 0.3f, 0.28f),
            "bankaci" => new Color(0.15f, 0.38f, 0.3f),
            "kahya" => new Color(0.2f, 0.5f, 0.3f),
            _ => new Color(0.5f, 0.45f, 0.3f),
        };
        var robeM = Mat.Solid(robe);
        var skin = Mat.Solid(new Color(0.88f, 0.7f, 0.55f));
        var dark = Mat.Solid(robe.Darkened(0.4f));
        var gold = Mat.Solid(new Color(0.95f, 0.75f, 0.25f), 0.35f);

        // Etek/cüppe, gövde, kollar, baş
        Mat.Part(root, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.45f, Height = 1.0f }, robeM, new Vector3(0, 0.5f, 0));
        Mat.Part(root, new CapsuleMesh { Radius = 0.3f, Height = 0.8f }, robeM, new Vector3(0, 1.25f, 0));
        Mat.Part(root, new SphereMesh { Radius = 0.2f, Height = 0.4f }, skin, new Vector3(0, 1.82f, 0));
        foreach (int side in new[] { -1, 1 })
            Mat.Part(root, new CapsuleMesh { Radius = 0.09f, Height = 0.7f }, robeM,
                new Vector3(side * 0.38f, 1.2f, 0.05f), new Vector3(15, 0, side * 12));
        // Kemer
        Mat.Part(root, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.08f }, dark, new Vector3(0, 1.0f, 0));

        switch (typeId)
        {
            case "tuccar": // sarık + altın kese
                Mat.Part(root, new TorusMesh { InnerRadius = 0.12f, OuterRadius = 0.24f }, Mat.Solid(new Color(0.95f, 0.92f, 0.85f)),
                    new Vector3(0, 1.93f, 0));
                Mat.Part(root, new SphereMesh { Radius = 0.12f, Height = 0.22f }, gold, new Vector3(0.3f, 0.95f, 0.25f));
                break;
            case "tellal": // sivri külah + elinde davul
                Mat.Part(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.22f, Height = 0.45f }, Mat.Solid(new Color(0.9f, 0.75f, 0.2f)),
                    new Vector3(0, 2.12f, 0));
                Mat.Part(root, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.3f }, Mat.Solid(new Color(0.85f, 0.8f, 0.65f)),
                    new Vector3(0.1f, 1.05f, 0.42f), new Vector3(90, 0, 0));
                Mat.Part(root, new CylinderMesh { TopRadius = 0.23f, BottomRadius = 0.23f, Height = 0.08f }, Mat.Solid(new Color(0.6f, 0.15f, 0.1f)),
                    new Vector3(0.1f, 1.05f, 0.42f), new Vector3(90, 0, 0));
                break;
            case "hazinedar": // geniş şapka + sepet
                Mat.Part(root, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.38f, Height = 0.18f }, Mat.Solid(new Color(0.8f, 0.68f, 0.4f)),
                    new Vector3(0, 2.0f, 0));
                Mat.Part(root, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.16f, Height = 0.22f }, Mat.Solid(new Color(0.6f, 0.42f, 0.2f)),
                    new Vector3(-0.42f, 0.9f, 0.2f));
                break;
            case "kahya": // altın taç + elinde tomar (görev listesi)
                Mat.Part(root, new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.18f, Height = 0.12f }, gold,
                    new Vector3(0, 1.98f, 0));
                Mat.Part(root, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 0.4f }, Mat.Solid(new Color(0.93f, 0.88f, 0.72f)),
                    new Vector3(0.42f, 0.95f, 0.25f), new Vector3(0, 0, 90));
                break;
            case "demirci": // deri önlük + çekiç
                Mat.Part(root, new BoxMesh { Size = new Vector3(0.5f, 0.9f, 0.05f) }, Mat.Solid(new Color(0.45f, 0.28f, 0.15f)),
                    new Vector3(0, 0.95f, 0.33f));
                Mat.Part(root, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.03f, Height = 0.55f }, Mat.Solid(new Color(0.4f, 0.26f, 0.12f)),
                    new Vector3(0.45f, 0.85f, 0.2f));
                Mat.Part(root, new BoxMesh { Size = new Vector3(0.22f, 0.12f, 0.12f) }, Mat.Solid(new Color(0.6f, 0.6f, 0.65f), 0.3f),
                    new Vector3(0.45f, 1.12f, 0.2f));
                break;
            case "bankaci": // fes + yanında demir kasa
                Mat.Part(root, new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.16f, Height = 0.2f }, Mat.Solid(new Color(0.65f, 0.12f, 0.12f)),
                    new Vector3(0, 2.0f, 0));
                Mat.Part(root, new BoxMesh { Size = new Vector3(0.6f, 0.5f, 0.45f) }, Mat.Solid(new Color(0.3f, 0.3f, 0.34f), 0.4f),
                    new Vector3(0.75f, 0.25f, 0.1f));
                Mat.Part(root, new BoxMesh { Size = new Vector3(0.62f, 0.06f, 0.47f) }, gold, new Vector3(0.75f, 0.4f, 0.1f));
                Mat.Part(root, new SphereMesh { Radius = 0.06f, Height = 0.12f }, gold, new Vector3(0.75f, 0.27f, 0.34f));
                break;
        }
        // Yüzün baktığı yön (+Z): gözler
        foreach (int side in new[] { -1, 1 })
            Mat.Part(root, new SphereMesh { Radius = 0.03f, Height = 0.06f }, Mat.Solid(new Color(0.1f, 0.1f, 0.1f)),
                new Vector3(side * 0.07f, 1.85f, 0.18f));
        return root;
    }
}
