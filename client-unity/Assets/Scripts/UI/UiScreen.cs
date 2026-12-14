// Bütün ekranların ortak tabanı (giriş, kayıt, karakter, oyun içi).

using UnityEngine;
using UnityEngine.UI;

public abstract class UiScreen : MonoBehaviour
{
    protected GameUI Ui { get; private set; }
    protected RectTransform Root => (RectTransform)transform;

    public void Init(GameUI ui)
    {
        Ui = ui;
        Build();
    }

    protected abstract void Build();
    public virtual void OnShow() { }
    public virtual void OnBack() { }

    /// Ortada başlıklı bir kart: form ekranlarının ortak görünümü.
    /// anchorX: 0.5 = ortada, 0.75 = ekranın sağ yarısında.
    protected RectTransform Card(float width, string title, string subtitle = null, float anchorX = 0.5f)
    {
        var card = UiFactory.Panel("Kart", Root);
        var rt = card.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, 0);
        UiFactory.Column(rt, 14, 36);
        var fit = card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var t = UiFactory.Text("Baslik", rt, title, UiTheme.FontLarge + 8, TextAnchor.MiddleCenter, UiTheme.Accent);
        t.fontStyle = FontStyle.Bold;
        if (!string.IsNullOrEmpty(subtitle))
            UiFactory.Text("AltBaslik", rt, subtitle, UiTheme.FontSmall, TextAnchor.MiddleCenter, UiTheme.TextDim);
        return rt;
    }

    protected Text Label(Transform parent, string text) =>
        UiFactory.Text("Etiket", parent, text, UiTheme.FontSmall, TextAnchor.LowerLeft, UiTheme.TextDim);

    protected Text ErrorLine(Transform parent)
    {
        var t = UiFactory.Text("Hata", parent, "", UiTheme.FontSmall, TextAnchor.MiddleCenter, UiTheme.Error);
        t.supportRichText = false;
        return t;
    }
}
