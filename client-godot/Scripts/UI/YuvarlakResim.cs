// Listelerin solundaki yuvarlak, altın halkalı resim: görevde kesilecek yaratık ya da gidilecek harita.

using Godot;

public partial class YuvarlakResim : Control
{
    readonly Texture2D _resim;
    readonly bool _harita;

    YuvarlakResim(Texture2D resim, float cap, bool harita)
    {
        (_resim, _harita) = (resim, harita);
        CustomMinimumSize = new Vector2(cap, cap);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// Yaratığın resmi; yaratık yoksa haritanınki. İkisi de yoksa null.
    public static YuvarlakResim Gorev(string yaratik, int harita, float cap = 128)
    {
        string yol = $"res://Arayuz/yaratiklar/{yaratik}.jpg";
        if (!string.IsNullOrEmpty(yaratik) && ResourceLoader.Exists(yol)) return new YuvarlakResim(GD.Load<Texture2D>(yol), cap, false);
        return harita > 0 && ResimliKart.HaritaResmi(harita) is { } h ? new YuvarlakResim(h, cap, true) : null;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 5;
        DrawCircle(c + new Vector2(0, 3), r + 3, new Color(0, 0, 0, 0.45f));
        HudArt.Orb(this, c, r, new Color(0.08f, 0.07f, 0.06f), new Color(0.27f, 0.23f, 0.2f));
        if (_harita)
        {
            // Yatay resmin ortasındaki kare.
            var b = _resim.GetSize();
            float k = Mathf.Min(b.X, b.Y) / b.X, d = Mathf.Min(b.X, b.Y) / b.Y;
            const int n = 40;
            var (p, uv) = (new Vector2[n], new Vector2[n]);
            for (int i = 0; i < n; i++)
            {
                var y = Vector2.FromAngle(i * Mathf.Tau / n);
                p[i] = c + y * r;
                uv[i] = new Vector2(0.5f + y.X * k / 2, 0.5f + y.Y * d / 2);
            }
            DrawColoredPolygon(p, Colors.White, uv, _resim);
        }
        else HudArt.DaireResim(this, _resim, c, r);
        HudArt.GoldRing(this, c, r + 1);
    }
}

/// Haftalık sıralamanın bir satırı: ilk üçe madalya, sınıf simgesi, ad, ırk ve seviye, sağda puan. Kendi satırın altın renkli.
public partial class SiralamaSatiri : Control
{
    readonly int _sira;
    readonly string _ad, _alt, _puan;
    readonly Mmo.Net.Proto.CharacterClass _sinif;
    readonly bool _ben;

    static readonly Color[] Madalya = { new("#f0c04a"), new("#c9d2de"), new("#c98650") };

    public SiralamaSatiri(int sira, string ad, Mmo.Net.Proto.CharacterClass sinif, string alt, string puan, bool ben)
    {
        (_sira, _ad, _sinif, _alt, _puan, _ben) = (sira, ad, sinif, alt, puan, ben);
        CustomMinimumSize = new Vector2(0, 74);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        float o = Size.Y / 2;
        bool ilk = _sira is >= 1 and <= 3;
        var renk = ilk ? Madalya[_sira - 1] : UiTheme.TextDim;
        HudArt.RoundRect(this, new Rect2(0, 2, Size.X, Size.Y - 4), _ben ? new Color(0.28f, 0.22f, 0.08f, 0.95f) : new Color(0.13f, 0.15f, 0.22f, ilk ? 0.95f : 0.6f), 10,
            _ben ? HudArt.Gold : new Color(renk, ilk ? 0.55f : 0.12f), _ben ? 2 : 1);
        var c = new Vector2(46, o);
        if (ilk)
        {
            DrawCircle(c + new Vector2(0, 2), 26, new Color(0, 0, 0, 0.5f));
            DrawCircle(c, 25, renk.Darkened(0.35f));
            DrawCircle(c, 21, renk);
            DrawCircle(c - new Vector2(0, 5), 14, new Color(1, 1, 1, 0.16f));
        }
        HudArt.Text(this, _sira.ToString(), c, 30, ilk ? new Color(0.16f, 0.1f, 0.04f) : UiTheme.Text, 0);
        Simge.SinifRozeti(this, _sinif, new Vector2(108, o), 44, 1);
        var f = UiYazi.Kalin;
        DrawString(f, new Vector2(146, o + 1), _ad, HorizontalAlignment.Left, Size.X - 400, 30, ilk ? renk.Lightened(0.35f) : UiTheme.Text);
        DrawString(f, new Vector2(146, o + 26), _alt, HorizontalAlignment.Left, Size.X - 400, 22, UiTheme.TextDim);
        DrawString(f, new Vector2(Size.X - 250, o + 11), _puan, HorizontalAlignment.Right, 226, 30, HudArt.Gold);
    }
}
