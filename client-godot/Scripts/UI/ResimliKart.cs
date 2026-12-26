// Resimli büyük düğme: haritanın yükleme ekranı resmi (Arayuz/yukleme/<no>.jpg), altında kararan zemin, ad ve kısa bilgi,
// üst köşelerde küçük etiketler. Geçit penceresi ve etkinlik listesi kullanır.

using System.Collections.Generic;
using Godot;

public partial class ResimliKart : Button
{
    public string Baslik = "", Alt = "", Not = "";
    public Color BaslikRenk = new(1f, 0.89f, 0.63f), Kenar = new(HudArt.Gold, 0.55f);
    /// Sol üstten sağa dizilen etiketler (yazı, renk).
    public readonly List<(string yazi, Color renk)> Etiketler = new();
    /// Dikkat çeken kart: kalın altın kenar.
    public bool One;
    Texture2D _resim;

    public ResimliKart(int harita, Vector2 boy) : this()
    {
        CustomMinimumSize = boy;
        _resim = HaritaResmi(harita);
    }

    /// Haritanın yükleme ekranı resmi; yoksa null.
    public static Texture2D HaritaResmi(int harita)
    {
        string yol = $"res://Arayuz/yukleme/{harita}.jpg";
        return ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
    }

    /// Resmi alanı dolduracak biçimde, fazlasını iki yandan ya da üst ve alttan kırparak çizer.
    public static void Doldur(CanvasItem ci, Texture2D t, Rect2 alan, Color renk)
    {
        var (tw, th) = (t.GetWidth(), t.GetHeight());
        var k = alan.Size / Mathf.Max(alan.Size.X / tw, alan.Size.Y / th);
        ci.DrawTextureRectRegion(t, alan, new Rect2((tw - k.X) / 2, (th - k.Y) * 0.4f, k), renk);
    }

    public ResimliKart()
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Pass;   // liste kartın üstünden de kaydırılsın
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        foreach (var s in new[] { "normal", "hover", "pressed", "disabled", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += UiKit.Tik;
    }

    public override void _Draw()
    {
        bool bas = GetDrawMode() == DrawMode.Pressed;
        var r = new Rect2(Vector2.Zero, Size).Grow(bas ? -5 : -2);
        HudArt.RoundRect(this, new Rect2(r.Position + new Vector2(0, 4), r.Size), new Color(0, 0, 0, 0.45f), 14);
        HudArt.RoundRect(this, r, new Color(0.09f, 0.1f, 0.14f), 14);
        var ic = r.Grow(-3);
        if (_resim != null) Doldur(this, _resim, ic, Disabled ? new Color(0.42f, 0.42f, 0.46f) : bas ? new Color(0.8f, 0.8f, 0.8f) : Colors.White);
        // Yazının altı koyu, yukarı doğru açılır.
        float y0 = ic.End.Y - ic.Size.Y * 0.68f;
        var (ust, alt) = (new Color(0.02f, 0.03f, 0.05f, 0), new Color(0.02f, 0.03f, 0.05f, 0.92f));
        DrawPolygon(new[] { new Vector2(ic.Position.X, y0), new Vector2(ic.End.X, y0), ic.End, new Vector2(ic.Position.X, ic.End.Y) }, new[] { ust, ust, alt, alt });
        HudArt.RoundRect(this, r, new Color(0, 0, 0, 0), 14, One ? HudArt.Gold : Kenar, One ? 5 : 3);

        var kalin = UiYazi.Kalin;
        float x = r.Position.X + 20, en = r.Size.X - 40, y = r.End.Y - 18;
        void Yaz(Font f, string t, int fs, Color c)
        {
            int n = fs;
            while (n > 18 && f.GetStringSize(t, HorizontalAlignment.Left, -1, n).X > en) n--;
            DrawStringOutline(f, new Vector2(x, y), t, HorizontalAlignment.Left, en, n, 8, new Color(0, 0, 0, 0.75f));
            DrawString(f, new Vector2(x, y), t, HorizontalAlignment.Left, en, n, c);
            y -= fs * 1.22f;
        }
        if (Not != "") Yaz(kalin, Not, 24, new Color(0.82f, 0.84f, 0.88f));
        if (Alt != "") Yaz(kalin, Alt, 27, new Color(0.72f, 0.88f, 1f));
        Yaz(UiYazi.Baslik, Baslik, 42, Disabled ? UiTheme.TextDim : BaslikRenk);

        float ex = r.Position.X + 14;
        foreach (var (yazi, renk) in Etiketler)
        {
            const int fs = 23;
            float w = kalin.GetStringSize(yazi, HorizontalAlignment.Left, -1, fs).X + 26;
            var e = new Rect2(ex, r.Position.Y + 14, w, 38);
            HudArt.RoundRect(this, e, new Color(renk.Darkened(0.6f), 0.93f), 19, renk, 2);
            HudArt.Text(this, yazi, e.GetCenter(), fs, renk.Lightened(0.45f), 0);
            ex += w + 8;
        }
    }
}
