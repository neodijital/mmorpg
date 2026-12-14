// Bir karakterin görünüşü: modeli (veya yer tutucu kapsülü) oluşturur ve
// hareket hızına göre Animator'ı besler. Hem kendi karakterimizde hem diğer oyuncularda kullanılır.
//
// Model, CharacterModelLibrary'den sınıfa göre seçilir. Kütüphane boşsa sınıf renginde kapsül çıkar.
// Bu nesnenin kökü ayak hizasındadır (Y = zemin).

using Mmo.Net.Proto;
using UnityEngine;

public class CharacterView : MonoBehaviour
{
    public Transform Model { get; private set; }
    public Animator Animator { get; private set; }
    public float NameTagHeight { get; private set; } = 2.3f;
    public CharacterClass Class { get; private set; } = CharacterClass.ClassNone;

    static readonly int SpeedHash = Animator.StringToHash("Speed");
    static readonly int MovingHash = Animator.StringToHash("Moving");

    bool _hasSpeed, _hasMoving;
    Vector3 _lastPos;
    float _speed;
    float _walkSpeed = 3f;

    /// Modeli kurar. Aynı sınıf için tekrar çağrılırsa bir şey yapmaz.
    public void Setup(CharacterClass cls)
    {
        if (Model != null && cls == Class) return;
        if (Model != null) Destroy(Model.gameObject);
        Class = cls;

        var lib = CharacterModelLibrary.Instance;
        var prefab = lib != null ? lib.Get(cls) : null;
        if (lib != null)
        {
            NameTagHeight = lib.nameTagHeight;
            _walkSpeed = Mathf.Max(0.1f, lib.animWalkSpeed);
        }

        GameObject model;
        if (prefab != null)
        {
            model = Instantiate(prefab, transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * lib.modelScale;
        }
        else
        {
            model = MakePlaceholder(cls);
        }
        model.name = "Model";
        Model = model.transform;

        // Zemin aramasında karakterlere çarpılmasın: "Ignore Raycast" katmanı.
        SetLayerRecursive(Model, 2);
        foreach (var col in model.GetComponentsInChildren<Collider>()) Destroy(col);

        Animator = model.GetComponentInChildren<Animator>();
        if (Animator == null && lib != null && lib.defaultAnimator != null)
            Animator = model.AddComponent<Animator>();
        if (Animator != null)
        {
            if (Animator.runtimeAnimatorController == null && lib != null)
                Animator.runtimeAnimatorController = lib.defaultAnimator;
            Animator.applyRootMotion = false; // konumu sunucu belirler, animasyon değil
            Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _hasSpeed = HasParam(Animator, SpeedHash, AnimatorControllerParameterType.Float);
            _hasMoving = HasParam(Animator, MovingHash, AnimatorControllerParameterType.Bool);
        }
        _lastPos = transform.position;
    }

    GameObject MakePlaceholder(CharacterClass cls)
    {
        var root = new GameObject("Model");
        root.transform.SetParent(transform, false);

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Govde";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0, 1f, 0);
        var r = body.GetComponent<Renderer>();
        r.material.color = GameTexts.ClassColor(cls);

        // Yüzün baktığı yönü göstermek için küçük bir "burun".
        var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
        nose.name = "Yon";
        nose.transform.SetParent(root.transform, false);
        nose.transform.localPosition = new Vector3(0, 1.5f, 0.45f);
        nose.transform.localScale = new Vector3(0.25f, 0.15f, 0.3f);
        nose.GetComponent<Renderer>().material.color = Color.white;
        return root;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        var p = transform.position;
        var d = p - _lastPos;
        d.y = 0;
        _lastPos = p;
        float instant = d.magnitude / dt;
        if (instant > 30f) instant = 0; // ışınlanma/düzeltme: animasyonu bozmasın
        _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-10f * dt));

        if (Animator == null || Animator.runtimeAnimatorController == null) return;
        if (_hasSpeed) Animator.SetFloat(SpeedHash, _speed < 0.05f ? 0f : _speed / _walkSpeed);
        if (_hasMoving) Animator.SetBool(MovingHash, _speed > 0.2f);
    }

    static bool HasParam(Animator a, int hash, AnimatorControllerParameterType type)
    {
        if (a.runtimeAnimatorController == null) return false;
        foreach (var p in a.parameters)
            if (p.nameHash == hash && p.type == type) return true;
        return false;
    }

    static void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayerRecursive(c, layer);
    }
}
