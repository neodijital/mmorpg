// Çentikli / yuvarlak köşeli telefonlarda arayüzü ekranın güvenli alanına sığdırır.

using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class SafeArea : MonoBehaviour
{
    Rect _applied;
    Vector2Int _screen;

    void OnEnable() => Apply();

    void Update()
    {
        if (Screen.safeArea != _applied || _screen.x != Screen.width || _screen.y != Screen.height) Apply();
    }

    void Apply()
    {
        var safe = Screen.safeArea;
        _applied = safe;
        _screen = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        rt.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
