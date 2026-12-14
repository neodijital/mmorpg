// Kendi karakterimiz. Hareketi istemcide anında uygular (gecikmesiz his), konumu
// saniyede 10 kez sunucuya bildirir. Sunucu reddederse (PositionCorrection) geri çekilir.
//
// Mobilde: ekrandaki joystick (VirtualJoystick) MoveInput'u doldurur. Editörde: WASD / ok tuşları.
// Görünüş CharacterView'de (sınıfa göre model), isim etiketi NameTag'de.

using Mmo.Net.Proto;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterView), typeof(NameTag))]
public class LocalPlayer : MonoBehaviour
{
    public static LocalPlayer Instance { get; private set; }

    [Tooltip("Ekran joystick'i buraya yazar (-1..1)")]
    public Vector2 MoveInput;

    [Tooltip("Hareket yönü bu kameraya göre hesaplanır (boşsa Camera.main)")]
    public Transform cameraTransform;

    public float sendInterval = 0.1f;

    float _speed = 5f;
    float _sendTimer;
    bool _wasMoving;
    Vector2 _min, _max;
    bool _active;
    CharacterView _view;
    NameTag _tag;

    public bool IsActive => _active;

    void Awake()
    {
        Instance = this;
        // "Ignore Raycast" katmanı: zemin aramasında kendi gövdemize çarpmayalım.
        foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        _view = GetComponent<CharacterView>();
        _tag = GetComponent<NameTag>();
        SetVisible(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        var c = NetworkManager.Instance.Client;
        c.OnCorrection += HandleCorrection;
        c.OnStateChanged += HandleState;
        if (c.State == Mmo.Net.ClientState.InWorld) Spawn();
    }

    void OnDisable()
    {
        if (NetworkManager.Instance == null) return;
        var c = NetworkManager.Instance.Client;
        c.OnCorrection -= HandleCorrection;
        c.OnStateChanged -= HandleState;
    }

    void HandleState(Mmo.Net.ClientState s)
    {
        if (s == Mmo.Net.ClientState.InWorld && !_active) Spawn();
        if (s == Mmo.Net.ClientState.Disconnected)
        {
            _active = false;
            SetVisible(false);
        }
    }

    void Spawn()
    {
        var w = NetworkManager.Instance.Client.World;
        // Sunucunun izin verdiği hızın biraz altında kal ki düzeltme yemeyelim.
        _speed = w.MoveSpeed * 0.95f;
        _min = new Vector2(w.MapMin.X, w.MapMin.Z);
        _max = new Vector2(w.MapMax.X, w.MapMax.Z);
        transform.position = RemoteEntity.Ground(new Vector3(w.Position.X, 0, w.Position.Z));
        transform.rotation = Quaternion.Euler(0, w.Yaw, 0);
        _view.Setup(w.Character.Class);
        _tag.Set(w.Character.Name, new Color(0.55f, 1f, 0.55f));
        MoveInput = Vector2.zero;
        _wasMoving = false;
        _active = true;
        SetVisible(true);
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.yaw = w.Yaw;
            CameraFollow.Instance.Snap();
        }
    }

    void SetVisible(bool on)
    {
        if (_view.Model != null) _view.Model.gameObject.SetActive(on);
        _tag.enabled = on;
    }

    void HandleCorrection(PositionCorrection c)
    {
        transform.position = RemoteEntity.Ground(new Vector3(c.Position.X, 0, c.Position.Z));
        transform.rotation = Quaternion.Euler(0, c.Yaw, 0);
    }

    void Update()
    {
        var client = NetworkManager.Instance.Client;
        if (!_active || client.State != Mmo.Net.ClientState.InWorld) return;

        Vector2 input = MoveInput;
        if (input.sqrMagnitude < 0.01f && !GameUI.IsTyping) input = KeyboardInput();
        input = Vector2.ClampMagnitude(input, 1f);
        bool moving = input.sqrMagnitude > 0.01f;

        if (moving)
        {
            var cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized : Vector3.right;
            Vector3 dir = fwd * input.y + right * input.x;
            // Joystick az itilince yavaş yürü, sonuna kadar itilince tam hız.
            Vector3 p = transform.position + dir * (_speed * Time.deltaTime);
            p.x = Mathf.Clamp(p.x, _min.x, _max.x);
            p.z = Mathf.Clamp(p.z, _min.y, _max.y);
            transform.position = RemoteEntity.Ground(p);
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir),
                    1f - Mathf.Exp(-20f * Time.deltaTime));
        }

        _sendTimer += Time.deltaTime;
        // Hareket ederken 10 Hz, durunca bir kez "durdum" gönder.
        if ((moving && _sendTimer >= sendInterval) || (moving != _wasMoving))
        {
            _sendTimer = 0;
            var pos = transform.position;
            client.SendMove(pos.x, pos.z, transform.eulerAngles.y, moving);
        }
        _wasMoving = moving;
    }

    Vector2 KeyboardInput()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
        float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
        return new Vector2(x, y);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#else
        return Vector2.zero;
#endif
    }
}
