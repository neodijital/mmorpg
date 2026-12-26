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
        public float Ucus;   // koşarken yerden yükselme (m); 0: hep yerde (MountView.Ucus.cs)
        public Color Iz;     // uçarken kanat uçlarının ışık izi
        public Spec(Vector3 saddle, float walk, float run, bool blanket = false, float spread = 0.5f, float ucus = 0f, Color iz = default)
        {
            Saddle = saddle; Walk = walk; Run = run; Blanket = blanket; Spread = spread; Ucus = ucus; Iz = iz;
        }
    }

    static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>
    {
        ["at"] = new Spec(new Vector3(0.024f, 1.752f, -0.414f), 1.86f, 7.45f),
        ["kartal"] = new Spec(new Vector3(0f, 1.873f, 0.197f), 2.41f, 8.02f, spread: 0.55f), // binek_kus.py, iki ayaklı
        ["ejderha"] = new Spec(new Vector3(0f, 1.518f, -0.269f), 1.99f, 7.5f, spread: 0.5f, ucus: 1.3f, iz: new Color("#ffb347")), // binek_ejderha.py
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
    CpuParticles3D _toz;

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
                else if (s.EndsWith("fly")) _fly = n;
                else if (s.EndsWith("glide")) _glide = n;
            }
            foreach (var n in new[] { _idle, _walk, _run, _fly, _glide })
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
        UcusKur(skel);
    }

    /// Biniciyi eyere oturt: modeli gövde kemiğine taşır, bacaklarını büker.
    public void Seat(Node3D rider)
    {
        if (rider == null || _rider == rider) return;
        _rider = rider;
        _riderOld = rider.Transform;
        _riderParent = rider.GetParent();
        var holder = (Node3D)_seat ?? _body;   // uçan binekte gövdeyle birlikte yükselir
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

    /// Silahı tutan el (yay solda) ve o elin iskelet uzayındaki yönü (null: klipteki gibi).
    public void SilahEli(bool sol, Basis? el)
    {
        if (_pose == null) return;
        _pose.SolSilah = sol;
        _pose.SilahYon = el;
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
    /// eylem: binici bir klip oynatıyor (skill, selam); kolları dizgini bırakır.
    public void Drive(float speed, bool eylem = false, float dt = 0.016f)
    {
        if (_anim == null) return;
        bool moving = speed >= 0.3f;
        float runAt = (_spec.Walk + _spec.Run) * 0.45f;
        bool run = _run != null && (_current == _run || _havada ? speed > runAt * 0.8f : speed > runAt);
        bool ucuyor = UcusGuncelle(moving && run, dt);
        if (ucuyor) { }   // klibi ve hızını UcusGuncelle seçti
        else if (!moving) Play(_idle);
        else if (run) Play(_run);
        else Play(_walk ?? _run);
        if (ucuyor) { }
        else if (_current == _walk) _anim.SpeedScale = Mathf.Clamp(speed / _spec.Walk, 0.5f, 2.2f);
        else if (_current == _run) _anim.SpeedScale = Mathf.Clamp(speed / _spec.Run, 0.6f, 1.6f);
        else _anim.SpeedScale = 1f;
        if (_pose != null)
        {
            float k = 1f - Mathf.Exp(-dt * 5f);
            _pose.Hiz = Mathf.Lerp(_pose.Hiz, ucuyor || _current == _run ? 1f : _current == _walk ? 0.25f : 0f, k);
            _pose.Kol = Mathf.Lerp(_pose.Kol, eylem ? 0f : 1f, 1f - Mathf.Exp(-dt * 10f));
            double boy = _anim.CurrentAnimationLength;
            _pose.Evre = boy > 0 ? (float)(_anim.CurrentAnimationPosition / boy) : 0f;
        }
        // Dörtnalda toynak tozu; parçacık düğümü ilk koşuda kurulur.
        bool toz = _current == _run && !ucuyor && ElementFx.Yakinda(GlobalPosition);
        if (toz) _toz ??= ElementFx.ToynakTozu(this);
        if (_toz != null && _toz.Emitting != toz) _toz.Emitting = toz;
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

/// Binicinin oturuşu: animasyondan sonra bacak kemiklerini eyere göre büker (uyluk öne-yana, baldır aşağı), sol el
/// dizgini tutar, sağ kol silahıyla gövdeye yakın durur; dörtnalda gövde öne eğilir ve adımla birlikte yaylanır.
/// Meshy iskeleti (LeftUpLeg/LeftLeg/LeftFoot...) ve Quaternius iskeleti (UpperLeg.L...) için kemik adları denenir.
public partial class RidePose : SkeletonModifier3D
{
    /// Uylukların yana açılması (0,5 at; 1 geniş sırtlı ayı).
    public float Spread = 0.5f;
    /// 0 duruyor … 1 dörtnala: gövdenin öne eğilmesi.
    public float Hiz;
    /// Bineğin adım evresi (0-1): binici her adımda hafifçe yaylanır.
    public float Evre;
    /// 0: kollar klipteki gibi (skill, selam); 1: dizgin tutuşu.
    public float Kol = 1f;

    /// Silah sol elde (yay): dizgini sağ el tutar.
    public bool SolSilah;
    /// Silah elinin iskelet uzayındaki yönü; null: klipteki yön korunur.
    public Basis? SilahYon;

    static readonly string[][] Bacaklar =
    {
        new[] { "LeftUpLeg", "LeftLeg", "LeftFoot" }, new[] { "RightUpLeg", "RightLeg", "RightFoot" },
        new[] { "UpperLeg.L", "LowerLeg.L", "Foot.L" }, new[] { "UpperLeg.R", "LowerLeg.R", "Foot.R" },
    };

    Skeleton3D _sk;
    readonly List<(int Ust, int Alt, int Uc, float Yan)> _bacak = new List<(int, int, int, float)>();
    int _bel = -1, _gogus = -1, _bas = -1;
    (int Ust, int Alt, int Uc) _sol, _sag;

    void Bul(Skeleton3D sk)
    {
        _sk = sk;
        _bacak.Clear();
        foreach (var c in Bacaklar)
        {
            int up = sk.FindBone(c[0]), low = sk.FindBone(c[1]), foot = sk.FindBone(c[2]);
            if (up < 0 || low < 0 || foot < 0) continue;
            // Sol bacak +X tarafında (iskeletin dinlenme pozundan).
            float yan = Mathf.Sign(sk.GetBoneGlobalRest(up).Origin.X);
            if (yan == 0) yan = c[0].Contains("Left") || c[0].EndsWith(".L") ? 1 : -1;
            _bacak.Add((up, low, foot, yan));
        }
        _bel = sk.FindBone("Spine");
        _gogus = sk.FindBone("Spine01");
        _bas = sk.FindBone("neck");
        _sol = (sk.FindBone("LeftArm"), sk.FindBone("LeftForeArm"), sk.FindBone("LeftHand"));
        _sag = (sk.FindBone("RightArm"), sk.FindBone("RightForeArm"), sk.FindBone("RightHand"));
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var sk = GetSkeleton();
        if (sk == null) return;
        if (sk != _sk) Bul(sk);
        foreach (var (up, low, foot, yan) in _bacak)
        {
            Aim(sk, up, low, new Vector3(yan * Spread, -0.45f + (Spread - 0.5f) * 0.3f, 0.75f).Normalized());
            Aim(sk, low, foot, new Vector3(yan * (0.12f + (Spread - 0.5f) * 0.5f), -1f, -0.12f).Normalized());
        }
        float yay = Mathf.Sin(Evre * Mathf.Tau) * 0.055f * Hiz;
        float egim = 0.05f + 0.34f * Hiz + yay;
        Egil(sk, _bel, egim * 0.55f);
        Egil(sk, _gogus, egim * 0.45f);
        Egil(sk, _bas, -egim * 0.75f);   // baş ileri bakar
        if (Kol <= 0.01f) return;
        float sars = yay * 1.6f;
        var (dizgin, silah) = SolSilah ? (_sag, _sol) : (_sol, _sag);
        float y = SolSilah ? -1f : 1f;   // dizgin elinin tarafı (sol +X)
        if (dizgin.Ust >= 0 && dizgin.Alt >= 0 && dizgin.Uc >= 0)
        {
            Aim(sk, dizgin.Ust, dizgin.Alt, new Vector3(y * 0.26f, -0.86f, 0.42f + 0.2f * Hiz).Normalized(), Kol);
            Aim(sk, dizgin.Alt, dizgin.Uc, new Vector3(y * -0.42f, -0.12f + sars, 0.9f).Normalized(), Kol);
        }
        if (silah.Ust >= 0 && silah.Alt >= 0 && silah.Uc >= 0)
        {
            var el = sk.GetBoneGlobalPose(silah.Uc).Basis;   // kılıç klipteki yönünde kalsın (aşağı)
            if (SilahYon is Basis yon) el = new Basis(el.GetRotationQuaternion().Slerp(yon.GetRotationQuaternion(), Kol));
            Aim(sk, silah.Ust, silah.Alt, new Vector3(y * (SolSilah ? -0.62f : -0.36f), -0.9f, SolSilah ? 0f : -0.22f).Normalized(), Kol);
            Aim(sk, silah.Alt, silah.Uc, new Vector3(y * -0.24f, -0.93f, (SolSilah ? 0.5f : 0.16f) + sars).Normalized(), Kol);
            sk.SetBonePoseRotation(silah.Uc, (sk.GetBoneGlobalPose(silah.Alt).Basis.Inverse() * el).GetRotationQuaternion());
        }
    }

    /// Kemiği iskelet uzayında öne (+) ya da geriye (-) eğer.
    static void Egil(Skeleton3D sk, int bone, float aci)
    {
        if (bone < 0) return;
        Dondur(sk, bone, new Quaternion(Vector3.Right, aci));
    }

    /// Kemiği, çocuğuna doğru olan yönü "dir" olacak şekilde döndürür (iskelet uzayında).
    static void Aim(Skeleton3D sk, int bone, int child, Vector3 dir, float agirlik = 1f)
    {
        var cur = (sk.GetBoneGlobalPose(child).Origin - sk.GetBoneGlobalPose(bone).Origin).Normalized();
        if (cur.LengthSquared() < 0.5f) return;
        var rot = new Quaternion(cur, dir);
        Dondur(sk, bone, agirlik >= 1f ? rot : Quaternion.Identity.Slerp(rot, agirlik));
    }

    static void Dondur(Skeleton3D sk, int bone, Quaternion rot)
    {
        var newBasis = new Basis(rot) * sk.GetBoneGlobalPose(bone).Basis;
        int parent = sk.GetBoneParent(bone);
        var pb = parent >= 0 ? sk.GetBoneGlobalPose(parent).Basis : Basis.Identity;
        sk.SetBonePoseRotation(bone, (pb.Inverse() * newBasis).GetRotationQuaternion());
    }
}
