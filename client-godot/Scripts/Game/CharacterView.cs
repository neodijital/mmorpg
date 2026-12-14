// Bir karakterin görünüşü: model (veya yer tutucu kapsül) + animasyon.
// Hem kendi karakterimizde hem diğer oyuncularda kullanılır. Kök düğüm ayak hizasındadır.
//
// MODEL EKLEMEK (kod gerekmez) — ayrıntı: client-godot/README.md, "Karakter modelleri":
//   res://Karakterler/savasci.glb   (veya .gltf / .fbx / .tscn)
//   res://Karakterler/cevik.glb
//   res://Karakterler/buyucu.glb
//   res://Karakterler/saglikci.glb
//   res://Karakterler/varsayilan.glb   ← sınıfa özel model yoksa bu kullanılır
// Animasyonlar modelin içinde olabilir ya da ayrı dosyalarda (aynı iskeletle, örn. Mixamo):
//   res://Karakterler/Animasyonlar/idle.fbx, walk.fbx, run.fbx
// Animasyon adında "idle", "walk", "run" geçmesi yeterli (büyük/küçük harf fark etmez).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView : Node3D
{
    public const string ModelDir = "res://Karakterler/";
    public const string AnimDir = "res://Karakterler/Animasyonlar/";
    static readonly string[] Extensions = { ".tscn", ".glb", ".gltf", ".fbx" };

    /// Yürüme animasyonunun doğal hızı (m/sn). Bunun ~1.6 katından hızlıysa koşu animasyonu oynar.
    public float AnimWalkSpeed = 2.5f;
    /// İsim etiketinin yerden yüksekliği.
    public float NameTagHeight = 2.3f;

    public Node3D Model { get; private set; }
    public CharacterClass Class { get; private set; } = CharacterClass.ClassNone;

    AnimationPlayer _anim;
    string _idle, _walk, _run, _current;
    Vector3 _lastPos;
    float _speed;

    static readonly Dictionary<string, PackedScene> SceneCache = new Dictionary<string, PackedScene>();

    public void Setup(CharacterClass cls)
    {
        if (Model != null && cls == Class) return;
        Model?.QueueFree();
        Class = cls;

        var scene = FindModel(cls);
        if (scene != null)
        {
            Model = scene.Instantiate<Node3D>();
            Model.Name = "Model";
            AddChild(Model);
            SetupAnimations();
        }
        else
        {
            Model = MakePlaceholder(cls);
            AddChild(Model);
        }
        _lastPos = GlobalPosition;
    }

    static string ClassFile(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return "savasci";
            case CharacterClass.ClassRogue: return "cevik";
            case CharacterClass.ClassMage: return "buyucu";
            case CharacterClass.ClassPriest: return "saglikci";
            default: return "varsayilan";
        }
    }

    static PackedScene FindModel(CharacterClass c)
    {
        return LoadFirst(ModelDir + ClassFile(c)) ?? LoadFirst(ModelDir + "varsayilan");
    }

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

    Node3D MakePlaceholder(CharacterClass cls)
    {
        var root = new Node3D { Name = "Model" };
        var mat = new StandardMaterial3D { AlbedoColor = GameTexts.ClassColor(cls), Roughness = 0.6f };
        root.AddChild(new MeshInstance3D
        {
            Name = "Govde",
            Mesh = new CapsuleMesh { Radius = 0.45f, Height = 2f, Material = mat },
            Position = new Vector3(0, 1f, 0),
        });
        // Yüzün baktığı yönü gösteren beyaz "burun" (+Z ileri).
        root.AddChild(new MeshInstance3D
        {
            Name = "Yon",
            Mesh = new BoxMesh { Size = new Vector3(0.25f, 0.15f, 0.3f), Material = new StandardMaterial3D { AlbedoColor = Colors.White } },
            Position = new Vector3(0, 1.5f, 0.45f),
        });
        return root;
    }

    void SetupAnimations()
    {
        _anim = FindAnimationPlayer(Model);
        if (_anim == null) return;

        // Ayrı dosyalardaki animasyonları (Mixamo) modelin oynatıcısına ekle.
        var extra = new AnimationLibrary();
        foreach (var name in new[] { "idle", "walk", "run" })
        {
            var s = LoadFirst(AnimDir + name);
            if (s == null) continue;
            var tmp = s.Instantiate();
            var ap = FindAnimationPlayer(tmp);
            if (ap != null)
            {
                foreach (var animName in ap.GetAnimationList())
                {
                    var a = (Animation)ap.GetAnimation(animName).Duplicate();
                    extra.AddAnimation(name, a);
                    break;
                }
            }
            tmp.Free();
        }
        if (extra.GetAnimationList().Count > 0 && !_anim.HasAnimationLibrary("ortak"))
            _anim.AddAnimationLibrary("ortak", extra);

        foreach (var n in _anim.GetAnimationList())
        {
            string lower = n.ToLowerInvariant();
            if (_idle == null && lower.Contains("idle")) _idle = n;
            else if (_run == null && lower.Contains("run")) _run = n;
            else if (_walk == null && lower.Contains("walk")) _walk = n;
        }
        foreach (var n in new[] { _idle, _walk, _run })
            if (n != null) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.Linear;
        Play(_idle);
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

    void Play(string name)
    {
        if (_anim == null || name == null || name == _current) return;
        _current = name;
        _anim.Play(name, 0.2);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (dt <= 0) return;
        var p = GlobalPosition;
        var d = p - _lastPos;
        d.Y = 0;
        _lastPos = p;
        float instant = d.Length() / dt;
        if (instant > 30f) instant = 0; // ışınlanma/düzeltme
        _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-10f * dt));

        if (_anim == null) return;
        if (_speed < 0.2f) Play(_idle);
        else if (_speed > AnimWalkSpeed * 1.6f && _run != null) Play(_run);
        else Play(_walk ?? _run);
        // Animasyon hızını gerçek hıza uydur (ayak kayması azalsın).
        if (_current == _walk) _anim.SpeedScale = Mathf.Clamp(_speed / AnimWalkSpeed, 0.5f, 1.5f);
        else _anim.SpeedScale = 1f;
    }
}
