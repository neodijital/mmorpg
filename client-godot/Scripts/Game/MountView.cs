// Binek görünüşü: iskeletli, animasyonlu binek modeli (Binekler/<model>.glb; tools/meshy/binek.py, kuş için binek_kus.py) ve üstünde oturan binici.
//
//   - Binek, hızına göre Idle / Walk / Run oynar; animasyon hızı gerçek hıza eşlenir (toynak yerde kaymaz).
//   - Binici modeli bineğin gövde kemiğine (Govde) bağlanır: dörtnalda gövdeyle birlikte iner kalkar.
//   - Binicinin bacakları RidePose ile eyere oturur (uyluklar öne ve yana, baldırlar aşağı); üst gövde Idle oynar.
//   - Eyersiz bineklere (Spec.Blanket) basit bir eyer örtüsü konur.

using System.Collections.Generic;
using Godot;

public partial class MountView : Node3D
{
    public const string Dir = "res://Binekler/";

    /// Model başına ölçüler (binek.py çıktısı): eyerin üstü (glTF/Godot koordinatı), doğal yürüme/koşu hızı (m/sn),
    /// eyer örtüsü gerekip gerekmediği.
    struct Spec
    {
        public Vector3 Saddle;
        public float Walk, Run;
        public bool Blanket;
        public float Spread; // binicinin uyluklarının yana açılması (geniş sırtlı binekte daha çok)
        public Spec(Vector3 saddle, float walk, float run, bool blanket = false, float spread = 0.5f)
        {
            Saddle = saddle; Walk = walk; Run = run; Blanket = blanket; Spread = spread;
        }
    }

    static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>
    {
        ["at"] = new Spec(new Vector3(0.024f, 1.752f, -0.414f), 1.86f, 7.45f),
        ["kartal"] = new Spec(new Vector3(0f, 1.873f, 0.197f), 2.41f, 8.02f, spread: 0.55f), // binek_kus.py, iki ayaklı
    };

    static readonly Dictionary<string, PackedScene> Cache = new Dictionary<string, PackedScene>();

    public string ModelName { get; private set; }
    /// Binicinin ne kadar yükseldiği (isim etiketi bu kadar yukarı çıkar).
    public float RiderLift { get; private set; }

    Spec _spec;
    Node3D _body;
    AnimationPlayer _anim;
    string _idle, _walk, _run, _current;
    BoneAttachment3D _seat;
    Node3D _rider;
    Transform3D _riderOld;
    Node _riderParent;
    RidePose _pose;

    /// Modeli yükler; dosya yoksa null.
    public static MountView Create(string model)
    {
        if (string.IsNullOrEmpty(model)) return null;
        string path = Dir + model + ".glb";
        if (!Cache.TryGetValue(path, out var scene))
        {
            scene = ResourceLoader.Exists(path) ? ResourceLoader.Load<PackedScene>(path) : null;
            Cache[path] = scene;
        }
        if (scene == null) return null;
        var v = new MountView { Name = "Binek", ModelName = model };
        v._spec = Specs.TryGetValue(model, out var s) ? s : new Spec(new Vector3(0, 1.6f, 0), 1.8f, 7f);
        v._body = scene.Instantiate<Node3D>();
        v.AddChild(v._body);
        Stil.Uygula(v._body, Stil.Tur.Binek);
        return v;
    }

    public override void _Ready()
    {
        _anim = Find<AnimationPlayer>(_body);
        if (_anim != null)
        {
            foreach (var n in _anim.GetAnimationList())
            {
                string s = n.ToString().ToLowerInvariant();
                if (s.EndsWith("idle")) _idle = n;
                else if (s.EndsWith("walk")) _walk = n;
                else if (s.EndsWith("run")) _run = n;
            }
            foreach (var n in new[] { _idle, _walk, _run })
                if (n != null) _anim.GetAnimation(n).LoopMode = Animation.LoopModeEnum.Linear;
            Play(_idle);
        }
        var skel = Find<Skeleton3D>(_body);
        if (skel != null && skel.FindBone("Govde") >= 0)
        {
            _seat = new BoneAttachment3D { Name = "Eyer", BoneName = "Govde" };
            skel.AddChild(_seat);
        }
        if (_spec.Blanket) AddBlanket();
    }

    /// Biniciyi eyere oturt: modeli gövde kemiğine taşır, bacaklarını büker.
    public void Seat(Node3D rider)
    {
        if (rider == null || _rider == rider) return;
        _rider = rider;
        _riderOld = rider.Transform;
        _riderParent = rider.GetParent();
        var holder = (Node3D)_seat ?? this;
        // Binicinin kalçası eyerin biraz üstünde olsun.
        var rskel = Find<Skeleton3D>(rider);
        float hips = 1.0f;
        if (rskel != null)
        {
            int h = rskel.FindBone("Hips");
            if (h >= 0)
                hips = (rider.GlobalTransform.AffineInverse() * rskel.GlobalTransform * rskel.GetBoneGlobalRest(h).Origin).Y
                       * rider.Scale.Y;
        }
        RiderLift = _spec.Saddle.Y + 0.06f - hips;
        // Eyerin dünya dönüşümü (binek kökünün uzayında), sonra tutucunun uzayına.
        var want = GlobalTransform * new Transform3D(_riderOld.Basis, _spec.Saddle + new Vector3(0, 0.06f - hips, 0));
        _riderParent?.RemoveChild(rider);
        holder.AddChild(rider);
        if (_seat != null && _seat.GetParent() is Skeleton3D sk)
        {
            int b = sk.FindBone("Govde");
            var boneGlobal = sk.GlobalTransform * sk.GetBoneGlobalRest(b);
            rider.Transform = boneGlobal.AffineInverse() * want;
        }
        else rider.Transform = GlobalTransform.AffineInverse() * want;
        if (rskel != null)
        {
            _pose = new RidePose { Name = "Oturus", Spread = _spec.Spread };
            rskel.AddChild(_pose);
        }
    }

    /// Biniciyi indir: eski yerine ve dönüşümüne geri koyar.
    public void Unseat()
    {
        if (_rider == null || !IsInstanceValid(_rider)) return;
        _pose?.QueueFree();
        _pose = null;
        _rider.GetParent()?.RemoveChild(_rider);
        if (_riderParent != null && IsInstanceValid(_riderParent)) _riderParent.AddChild(_rider);
        _rider.Transform = _riderOld;
        _rider = null;
        RiderLift = 0;
    }

    /// Her kare CharacterView çağırır: gerçek yer hızına (m/sn) göre animasyon.
    public void Drive(float speed)
    {
        if (_anim == null) return;
        bool moving = speed >= 0.3f;
        float runAt = (_spec.Walk + _spec.Run) * 0.45f;
        bool run = _run != null && (_current == _run ? speed > runAt * 0.8f : speed > runAt);
        if (!moving) Play(_idle);
        else if (run) Play(_run);
        else Play(_walk ?? _run);
        if (_current == _walk) _anim.SpeedScale = Mathf.Clamp(speed / _spec.Walk, 0.5f, 2.2f);
        else if (_current == _run) _anim.SpeedScale = Mathf.Clamp(speed / _spec.Run, 0.6f, 1.6f);
        else _anim.SpeedScale = 1f;
    }

    void Play(string n)
    {
        if (_anim == null || n == null || n == _current) return;
        _current = n;
        _anim.Play(n, 0.25);
    }

    void AddBlanket()
    {
        var holder = (Node3D)_seat ?? this;
        var leather = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.2f, 0.1f), Roughness = 0.8f };
        var cloth = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.09f, 0.1f), Roughness = 0.9f };
        var trim = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.65f, 0.25f), Metallic = 0.6f, Roughness = 0.45f };
        var root = new Node3D { Name = "EyerOrtusu" };
        holder.AddChild(root);
        // Sırtta örtü, iki yanda aşağı sarkan kanatlar; üstünde deri eyer ve ön kaşı.
        // Sırtın yuvarlağına uysun diye üç parça: ortada düz, yanlarda aşağı eğik.
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.04f, 0.85f), Material = cloth }, Position = new Vector3(0, -0.01f, 0) });
        foreach (float sx in new[] { -1f, 1f })
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.32f, 0.04f, 0.8f), Material = cloth },
                Position = new Vector3(sx * 0.37f, -0.1f, 0), RotationDegrees = new Vector3(0, 0, sx * -38f),
            });
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.82f), Material = trim },
                Position = new Vector3(sx * 0.5f, -0.21f, 0), RotationDegrees = new Vector3(0, 0, sx * -38f),
            });
        }
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.42f, 0.1f, 0.5f), Material = leather }, Position = new Vector3(0, 0.04f, 0) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.14f, 0.07f), Material = leather }, Position = new Vector3(0, 0.1f, 0.24f) });
        // Gövde kemiği uzayına: eyerin üstü, biraz aşağıda (örtü sırta otursun).
        var want = GlobalTransform * new Transform3D(Basis.Identity, _spec.Saddle + new Vector3(0, 0.02f, 0));
        if (_seat != null && _seat.GetParent() is Skeleton3D sk)
            root.Transform = (sk.GlobalTransform * sk.GetBoneGlobalRest(sk.FindBone("Govde"))).AffineInverse() * want;
        else root.Transform = GlobalTransform.AffineInverse() * want;
    }

    static T Find<T>(Node n) where T : Node
    {
        if (n is T t) return t;
        foreach (var c in n.GetChildren())
        {
            var r = Find<T>(c);
            if (r != null) return r;
        }
        return null;
    }
}

/// Binicinin oturuşu: animasyondan sonra bacak kemiklerini eyere göre büker (uyluk öne-yana, baldır aşağı).
/// Meshy iskeleti (LeftUpLeg/LeftLeg/LeftFoot...) ve Quaternius iskeleti (UpperLeg.L...) için kemik adları denenir.
public partial class RidePose : SkeletonModifier3D
{
    /// Uylukların yana açılması (0,5 at; 1 geniş sırtlı ayı).
    public float Spread = 0.5f;

    static readonly string[][] Chains =
    {
        new[] { "LeftUpLeg", "LeftLeg", "LeftFoot" }, new[] { "RightUpLeg", "RightLeg", "RightFoot" },
        new[] { "UpperLeg.L", "LowerLeg.L", "Foot.L" }, new[] { "UpperLeg.R", "LowerLeg.R", "Foot.R" },
    };

    public override void _ProcessModificationWithDelta(double delta)
    {
        var sk = GetSkeleton();
        if (sk == null) return;
        foreach (var c in Chains)
        {
            int up = sk.FindBone(c[0]), low = sk.FindBone(c[1]), foot = sk.FindBone(c[2]);
            if (up < 0 || low < 0 || foot < 0) continue;
            // Sol bacak +X tarafında (iskeletin dinlenme pozundan).
            float side = Mathf.Sign(sk.GetBoneGlobalRest(up).Origin.X);
            if (side == 0) side = c[0].Contains("Left") || c[0].EndsWith(".L") ? 1 : -1;
            Aim(sk, up, low, new Vector3(side * Spread, -0.45f + (Spread - 0.5f) * 0.3f, 0.75f).Normalized());
            Aim(sk, low, foot, new Vector3(side * (0.12f + (Spread - 0.5f) * 0.5f), -1f, -0.12f).Normalized());
        }
    }

    /// Kemiği, çocuğuna doğru olan yönü "dir" olacak şekilde döndürür (iskelet uzayında).
    static void Aim(Skeleton3D sk, int bone, int child, Vector3 dir)
    {
        var g = sk.GetBoneGlobalPose(bone);
        var cur = (sk.GetBoneGlobalPose(child).Origin - g.Origin).Normalized();
        if (cur.LengthSquared() < 0.5f) return;
        var rot = new Quaternion(cur, dir);
        var newBasis = new Basis(rot) * g.Basis;
        int parent = sk.GetBoneParent(bone);
        var pb = parent >= 0 ? sk.GetBoneGlobalPose(parent).Basis : Basis.Identity;
        sk.SetBonePoseRotation(bone, (pb.Inverse() * newBasis).GetRotationQuaternion());
    }
}
