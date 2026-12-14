// Karakterin başının üstündeki isim etiketi ve konuşma balonu.
// Etiketler 3D sahnede değil, arayüzdeki ayrı bir katmanda (NameTagLayer) çizilir: keskin görünür ve ucuzdur.

using UnityEngine;
using UnityEngine.UI;

public class NameTag : MonoBehaviour
{
    [Tooltip("Bu mesafeden uzaktaki etiketler gizlenir (metre)")]
    public float maxDistance = 45f;

    string _name = "";
    Color _color = Color.white;
    string _bubbleText;
    float _bubbleUntil;

    RectTransform _root;
    Text _label;
    Image _bubbleBg;
    Text _bubble;
    CharacterView _view;

    public void Set(string displayName, Color color)
    {
        _name = displayName ?? "";
        _color = color;
        if (_label != null)
        {
            _label.text = _name;
            _label.color = _color;
        }
    }

    /// Konuşma balonu: birkaç saniye başın üstünde görünür.
    public void ShowChat(string text, float seconds = 6f)
    {
        _bubbleText = text;
        _bubbleUntil = Time.time + seconds;
        if (_bubble != null) _bubble.text = text;
    }

    void OnEnable() => _view = GetComponent<CharacterView>();

    void OnDisable()
    {
        if (_root != null) _root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (_root != null) Destroy(_root.gameObject);
    }

    bool EnsureUi()
    {
        if (_root != null) return true;
        var layer = NameTagLayer.Instance;
        if (layer == null) return false;

        _root = UiFactory.Rect("Etiket " + _name, layer.transform);
        _root.sizeDelta = new Vector2(400, 60);
        _root.pivot = new Vector2(0.5f, 0f);

        _label = UiFactory.Text("Isim", _root, _name, UiTheme.FontSmall, TextAnchor.LowerCenter, _color);
        _label.fontStyle = FontStyle.Bold;
        _label.supportRichText = false;
        UiFactory.Stretch(_label.rectTransform);
        var shadow = _label.gameObject.AddComponent<Outline>();
        shadow.effectColor = new Color(0, 0, 0, 0.85f);
        shadow.effectDistance = new Vector2(2, -2);

        _bubbleBg = UiFactory.Image("Balon", _root, new Color(1f, 1f, 1f, 0.92f), UiFactory.Rounded, false);
        var brt = _bubbleBg.rectTransform;
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0, 6);
        var fit = _bubbleBg.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var hl = _bubbleBg.gameObject.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(16, 16, 8, 8);
        hl.childControlWidth = hl.childControlHeight = true;

        _bubble = UiFactory.Text("Yazi", _bubbleBg.transform, _bubbleText ?? "", UiTheme.FontSmall - 2,
            TextAnchor.MiddleCenter, new Color(0.1f, 0.1f, 0.12f));
        _bubble.supportRichText = false;
        _bubble.horizontalOverflow = HorizontalWrapMode.Wrap;
        var le = _bubble.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 360; // uzun mesajlar alt satıra geçsin
        return true;
    }

    void LateUpdate()
    {
        if (!EnsureUi()) return;
        var cam = Camera.main;
        if (cam == null || !NameTagLayer.Instance.isActiveAndEnabled)
        {
            _root.gameObject.SetActive(false);
            return;
        }

        float h = _view != null ? _view.NameTagHeight : 2.3f;
        var world = transform.position + Vector3.up * h;
        var sp = cam.WorldToScreenPoint(world);
        float dist = Vector3.Distance(cam.transform.position, world);
        bool visible = sp.z > 0 && dist < maxDistance;
        if (_root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
        if (!visible) return;

        var layerRt = (RectTransform)NameTagLayer.Instance.transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layerRt, sp, null, out var local))
            _root.anchoredPosition = local;
        // Uzaktakiler biraz küçülsün.
        float s = Mathf.Clamp(18f / Mathf.Max(dist, 1f), 0.6f, 1.1f);
        _root.localScale = new Vector3(s, s, 1);

        bool showBubble = Time.time < _bubbleUntil && !string.IsNullOrEmpty(_bubbleText);
        if (_bubbleBg.gameObject.activeSelf != showBubble) _bubbleBg.gameObject.SetActive(showBubble);
    }
}
