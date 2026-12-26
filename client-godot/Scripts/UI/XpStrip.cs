using System;
using Godot;
using Mmo.Net.Proto;

/// Ekranın en altında boydan boya ince XP şeridi; üstünde seviye ve yüzde.
public partial class XpStrip : Control
{
    float _value;
    string _text = "";
    float _dinlenme;   // dinlenme payının çubuktaki yeri (0..1): yaratık XP'si oraya kadar iki kat

    public XpStrip() => MouseFilter = MouseFilterEnum.Ignore;

    public void Set(float value, string text, float dinlenme = 0)
    {
        dinlenme = Mathf.Clamp(dinlenme, 0, 1);
        value = Mathf.Clamp(value, 0, 1);
        if (Mathf.IsEqualApprox(value, _value) && text == _text && Mathf.IsEqualApprox(dinlenme, _dinlenme)) return;
        _dinlenme = dinlenme;
        _value = value;
        _text = text;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float h = 14, y = Size.Y - h;
        DrawRect(new Rect2(0, y, Size.X, h), new Color(0, 0, 0, 0.65f));
        float fw = Size.X * _value;
        if (_dinlenme > _value) DrawRect(new Rect2(fw, y, Size.X * _dinlenme - fw, h), new Color(0.30f, 0.52f, 0.95f, 0.75f));
        DrawRect(new Rect2(0, y, fw, h), new Color(0.86f, 0.62f, 0.16f));
        DrawRect(new Rect2(0, y + 2, fw, h * 0.35f), new Color(1f, 0.92f, 0.55f, 0.55f));
        for (int i = 1; i < 10; i++)
        {
            float x = Size.X * i / 10f;
            DrawLine(new Vector2(x, y), new Vector2(x, y + h), new Color(0, 0, 0, 0.55f), 2);
        }
        DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color(HudArt.Gold, 0.5f), 2);
        if (_text == "") return;
        // Karda ve parlak zeminde de okunsun diye yazının arkasında koyu bir hap.
        float en = UiYazi.Kalin.GetStringSize(_text, HorizontalAlignment.Left, -1, 25).X + 40;
        HudArt.RoundRect(this, new Rect2(Size.X / 2 - en / 2, y - 34, en, 34), new Color(0.02f, 0.025f, 0.04f, 0.6f), 12);
        HudArt.Text(this, _text, new Vector2(Size.X / 2, y - 17), 25, new Color(1f, 0.93f, 0.7f), 5);
    }
}
