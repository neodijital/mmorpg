// Ekran joystick'i (sol alt). "Yüzen" tipte: parmağın değdiği yerde belirir, sürükleyince karakter yürür.
// Çoklu dokunmaya uygundur: bir parmak joystick'teyken diğeri kamerayı döndürebilir.
// Değeri her karede LocalPlayer.MoveInput'a yazar.

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Tooltip("Tutamağın merkezden en fazla uzaklaşacağı mesafe (arayüz birimi)")]
    public float radius = 120f;
    [Tooltip("Bu orandan az itmeler yok sayılır")]
    [Range(0f, 0.5f)] public float deadZone = 0.12f;

    public Vector2 Value { get; private set; }

    RectTransform _zone, _base, _handle;
    Image _baseImg, _handleImg;
    Vector2 _restPos;
    int _pointerId = int.MinValue;

    /// Joystick'i koddan kurar. zone: dokunmayı yakalayan (görünmez) alan.
    public static VirtualJoystick Create(RectTransform zone)
    {
        var hit = zone.gameObject.AddComponent<Image>();
        hit.color = new Color(0, 0, 0, 0); // görünmez ama dokunmayı yakalar
        var j = zone.gameObject.AddComponent<VirtualJoystick>();
        j._zone = zone;
        zone.pivot = Vector2.zero;

        j._baseImg = UiFactory.Image("Taban", zone, new Color(1, 1, 1, 0.12f), UiFactory.Circle, false);
        j._baseImg.type = Image.Type.Simple;
        j._base = j._baseImg.rectTransform;
        j._base.anchorMin = j._base.anchorMax = Vector2.zero;
        j._base.pivot = new Vector2(0.5f, 0.5f);
        j._base.sizeDelta = Vector2.one * (j.radius * 2 + 60);
        var ring = j._baseImg.gameObject.AddComponent<Outline>();
        ring.effectColor = new Color(1, 1, 1, 0.15f);

        j._handleImg = UiFactory.Image("Tutamak", j._base, new Color(1, 1, 1, 0.45f), UiFactory.Circle, false);
        j._handleImg.type = Image.Type.Simple;
        j._handle = j._handleImg.rectTransform;
        j._handle.anchorMin = j._handle.anchorMax = new Vector2(0.5f, 0.5f);
        j._handle.pivot = new Vector2(0.5f, 0.5f);
        j._handle.sizeDelta = Vector2.one * 130;

        j._restPos = new Vector2(j.radius + 150, j.radius + 130);
        j.ResetStick();
        return j;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (_pointerId != int.MinValue) return; // ikinci parmak joystick'i ele geçirmesin
        _pointerId = e.pointerId;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_zone, e.position, e.pressEventCamera, out var local))
            _base.anchoredPosition = local;
        SetActiveLook(true);
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != _pointerId) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_base, e.position, e.pressEventCamera, out var local))
            return;
        var v = Vector2.ClampMagnitude(local / radius, 1f);
        _handle.anchoredPosition = v * radius;
        float m = v.magnitude;
        // Ölü bölgeden sonrasını 0..1'e yay: küçük titremeler yürütmesin.
        Value = m < deadZone ? Vector2.zero : v.normalized * ((m - deadZone) / (1f - deadZone));
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != _pointerId) return;
        ResetStick();
    }

    void ResetStick()
    {
        _pointerId = int.MinValue;
        Value = Vector2.zero;
        if (_base == null) return;
        _base.anchoredPosition = _restPos;
        _handle.anchoredPosition = Vector2.zero;
        SetActiveLook(false);
    }

    void SetActiveLook(bool active)
    {
        _baseImg.color = new Color(1, 1, 1, active ? 0.18f : 0.10f);
        _handleImg.color = new Color(1, 1, 1, active ? 0.65f : 0.35f);
    }

    void Update()
    {
        var p = LocalPlayer.Instance;
        if (p != null) p.MoveInput = Value;
    }

    void OnDisable()
    {
        ResetStick();
        var p = LocalPlayer.Instance;
        if (p != null) p.MoveInput = Vector2.zero;
    }

    // Uygulama arka plana atılınca parmak "kalkmış" sayılsın; karakter kendi kendine yürümesin.
    void OnApplicationPause(bool paused)
    {
        if (paused) ResetStick();
    }
}
