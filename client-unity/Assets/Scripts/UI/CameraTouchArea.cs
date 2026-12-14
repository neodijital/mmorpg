// Oyun ekranının boş kısmı: tek parmakla sürükle = kamerayı döndür, iki parmakla sıkıştır = yakınlaş/uzaklaş.
// Editörde fare ile sürükle = döndür, tekerlek = yakınlaş.
// Joystick ve butonlar bunun üstünde olduğu için onlara dokunmak kamerayı oynatmaz.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CameraTouchArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IScrollHandler
{
    [Tooltip("Ekran genişliği boyunca sürükleyince kaç derece dönsün")]
    public float degreesPerScreen = 300f;
    public float pitchDegreesPerScreen = 120f;
    public float pinchZoomSpeed = 0.04f;
    public float wheelZoomSpeed = 2f;

    readonly Dictionary<int, Vector2> _pointers = new Dictionary<int, Vector2>();
    float _lastPinch;

    public static CameraTouchArea Create(RectTransform rt)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0, 0, 0, 0);
        return rt.gameObject.AddComponent<CameraTouchArea>();
    }

    public void OnPointerDown(PointerEventData e)
    {
        _pointers[e.pointerId] = e.position;
        if (_pointers.Count == 2) _lastPinch = PinchDistance();
    }

    public void OnPointerUp(PointerEventData e)
    {
        _pointers.Remove(e.pointerId);
        if (_pointers.Count == 2) _lastPinch = PinchDistance();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!_pointers.ContainsKey(e.pointerId)) return;
        _pointers[e.pointerId] = e.position;
        var cam = CameraFollow.Instance;
        if (cam == null) return;

        if (_pointers.Count == 1)
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            cam.Rotate(e.delta.x / w * degreesPerScreen, -e.delta.y / h * pitchDegreesPerScreen);
        }
        else if (_pointers.Count == 2)
        {
            float d = PinchDistance();
            cam.Zoom(-(d - _lastPinch) * pinchZoomSpeed * (1080f / Mathf.Max(1, Screen.height)));
            _lastPinch = d;
        }
    }

    public void OnScroll(PointerEventData e)
    {
        // Tekerlek değeri platforma göre 1 veya 120 olabilir; sadece yönünü kullan.
        var cam = CameraFollow.Instance;
        if (cam != null && Mathf.Abs(e.scrollDelta.y) > 0.01f) cam.Zoom(-Mathf.Sign(e.scrollDelta.y) * wheelZoomSpeed);
    }

    float PinchDistance()
    {
        var it = _pointers.Values.GetEnumerator();
        it.MoveNext();
        var a = it.Current;
        it.MoveNext();
        var b = it.Current;
        return Vector2.Distance(a, b);
    }

    void OnDisable() => _pointers.Clear();
}
