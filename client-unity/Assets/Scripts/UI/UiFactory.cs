// Arayüzü koddan kurmak için yardımcılar: panel, yazı, buton, giriş kutusu, kaydırmalı liste.
// Hiçbir görsel dosya gerektirmez; yuvarlak köşeli kutu ve daire şekillerini kendisi üretir.
// Renkleri ve yazı boyutlarını tek yerden değiştirmek için UiTheme'e bak.

using UnityEngine;
using UnityEngine.UI;

public static class UiTheme
{
    public static readonly Color Background = new Color(0.06f, 0.07f, 0.10f, 0.96f);
    public static readonly Color Panel = new Color(0.11f, 0.13f, 0.18f, 0.95f);
    public static readonly Color PanelLight = new Color(0.17f, 0.20f, 0.27f, 0.95f);
    public static readonly Color Accent = new Color(0.86f, 0.63f, 0.22f, 1f);      // altın
    public static readonly Color AccentDark = new Color(0.55f, 0.38f, 0.10f, 1f);
    public static readonly Color Button = new Color(0.22f, 0.26f, 0.35f, 1f);
    public static readonly Color Danger = new Color(0.70f, 0.22f, 0.20f, 1f);
    public static readonly Color Text = new Color(0.93f, 0.92f, 0.88f, 1f);
    public static readonly Color TextDim = new Color(0.65f, 0.67f, 0.72f, 1f);
    public static readonly Color Error = new Color(1f, 0.45f, 0.40f, 1f);
    public static readonly Color Success = new Color(0.50f, 0.90f, 0.50f, 1f);
    public static readonly Color InputBg = new Color(0.05f, 0.06f, 0.08f, 0.9f);

    public const int FontSmall = 28;
    public const int FontNormal = 34;
    public const int FontLarge = 44;
    public const int FontTitle = 72;
}

public static class UiFactory
{
    static Font _font;
    static Sprite _rounded, _circle;

    /// Unity'nin yerleşik yazı tipi. Telefonda Türkçe karakterler için sistem yazı tipine düşer.
    public static Font Font
    {
        get
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _font;
        }
    }

    /// Yuvarlak köşeli kutu (9-dilim; her boyuta uzar).
    public static Sprite Rounded
    {
        get
        {
            if (_rounded == null) _rounded = MakeRounded(64, 20);
            return _rounded;
        }
    }

    /// Kenarları yumuşak daire.
    public static Sprite Circle
    {
        get
        {
            if (_circle == null) _circle = MakeRounded(128, 64);
            return _circle;
        }
    }

    static Sprite MakeRounded(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "ui-rounded-" + size,
        };
        var px = new Color32[size * size];
        float r = radius;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            // Pikselin en yakın köşe merkezine uzaklığı.
            float cx = Mathf.Clamp(x + 0.5f, r, size - r);
            float cy = Mathf.Clamp(y + 0.5f, r, size - r);
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            float a = Mathf.Clamp01(r - d + 0.5f);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        float b = Mathf.Min(radius, size / 2 - 1);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    // ---------------- Temel nesneler ----------------

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI katmanı
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    /// Ebeveyni tamamen kaplayan nesne.
    public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    /// Bir köşeye/kenara sabitlenmiş, sabit boyutlu nesne. anchor (0,0)=sol alt, (1,1)=sağ üst.
    public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static Image Image(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = true)
    {
        var rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
        }
        return img;
    }

    public static Image Panel(string name, Transform parent, Color? color = null)
    {
        return Image(name, parent, color ?? UiTheme.Panel, Rounded);
    }

    public static Text Text(string name, Transform parent, string text, int size = UiTheme.FontNormal,
        TextAnchor align = TextAnchor.MiddleLeft, Color? color = null)
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color ?? UiTheme.Text;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        return t;
    }

    public static Button Button(string name, Transform parent, string label, System.Action onClick,
        Color? color = null, int fontSize = UiTheme.FontNormal)
    {
        var img = Image(name, parent, color ?? UiTheme.Button, Rounded);
        var btn = img.gameObject.AddComponent<Button>();
        var cb = btn.colors;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        btn.colors = cb;
        // Telefonda dokunulan buton "seçili" kalıp klavye odağını çalmasın.
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        if (onClick != null) btn.onClick.AddListener(() => onClick());
        var t = Text("Yazi", img.transform, label, fontSize, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform, 8, 8, 4, 4);
        return btn;
    }

    public static void SetLabel(Button b, string label)
    {
        var t = b.GetComponentInChildren<Text>();
        if (t != null) t.text = label;
    }

    public static InputField Input(string name, Transform parent, string placeholder,
        InputField.ContentType type = InputField.ContentType.Standard, int charLimit = 0, int fontSize = UiTheme.FontNormal)
    {
        var img = Image(name, parent, UiTheme.InputBg, Rounded);
        var field = img.gameObject.AddComponent<InputField>();

        var text = Text("Yazi", img.transform, "", fontSize, TextAnchor.MiddleLeft);
        text.supportRichText = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(text.rectTransform, 20, 20, 6, 6);

        var ph = Text("Ipucu", img.transform, placeholder, fontSize, TextAnchor.MiddleLeft, UiTheme.TextDim);
        ph.fontStyle = FontStyle.Italic;
        ph.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(ph.rectTransform, 20, 20, 6, 6);

        field.textComponent = text;
        field.placeholder = ph;
        field.contentType = type;
        field.characterLimit = charLimit;
        field.caretWidth = 3;
        field.customCaretColor = true;
        field.caretColor = UiTheme.Accent;
        field.selectionColor = new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.35f);
        return field;
    }

    /// Kullanıcı adı kutusu: sadece İngilizce harf, rakam ve _ yazılabilsin.
    public static InputField UsernameOnly(InputField f)
    {
        f.contentType = InputField.ContentType.Custom;
        f.lineType = InputField.LineType.SingleLine;
        f.inputType = InputField.InputType.Standard;
        f.keyboardType = TouchScreenKeyboardType.ASCIICapable;
        f.characterValidation = InputField.CharacterValidation.None;
        f.onValidateInput = (text, index, ch) =>
            (ch == '_' || (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z')) ? ch : '\0';
        return f;
    }

    /// Dikey kaydırmalı liste. Dönen "content"e satır ekle; boyu kendiliğinden büyür.
    public static ScrollRect VerticalScroll(string name, Transform parent, out RectTransform content, float spacing = 6)
    {
        var root = Rect(name, parent);
        var scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;

        var viewport = Stretch(Rect("Gorunum", root));
        viewport.gameObject.AddComponent<RectMask2D>();
        // Boş alana dokunulunca da kaydırılabilsin diye görünmez bir resim.
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);

        content = Rect("Icerik", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.padding = new RectOffset(12, 12, 8, 8);
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        var fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        return scroll;
    }

    /// Alt alta dizilen dikey düzen (form ekranları için).
    public static VerticalLayoutGroup Column(RectTransform rt, float spacing = 18, int padding = 40)
    {
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = new RectOffset(padding, padding, padding, padding);
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlHeight = true;
        v.childControlWidth = true;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = true;
        return v;
    }

    public static HorizontalLayoutGroup Row(RectTransform rt, float spacing = 16)
    {
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlHeight = true;
        h.childControlWidth = true;
        h.childForceExpandHeight = true;
        h.childForceExpandWidth = true;
        return h;
    }

    /// Düzen (layout) içindeki bir nesnenin yüksekliğini/genişliğini sabitler.
    public static T Size<T>(T c, float height = -1, float width = -1, float flexWidth = -1) where T : Component
    {
        var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
        if (height >= 0) le.preferredHeight = le.minHeight = height;
        if (width >= 0) le.preferredWidth = le.minWidth = width;
        if (flexWidth >= 0) le.flexibleWidth = flexWidth;
        return c;
    }

    /// Oyuncunun yazdığı metindeki <b>, <color> gibi biçim etiketlerini etkisizleştirir.
    public static string Escape(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace("<", "‹").Replace(">", "›");
    }

    public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
}
