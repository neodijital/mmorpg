// Karakter oluşturmadaki sınıf seçimi: SinifKarti (sınıfın simgesi, adı ve oyun tarzı, seçiliyken kendi renginde
// parlar) ve SinifOlcer (hasar, dayanıklılık, destek göstergesi; beşte kaç).
// Göstergeler ölçümden gelir (60. seviye, 26.12.2026): hasar TestDPSOlcum'un saniyede hasarı, dayanıklılık
// TestPvPKillTimes'ta hedefin ölme süresi; iki yolu olan sınıfta ortalaması. Destek, skill'lerine göre.

using Godot;
using Mmo.Net.Proto;

public partial class SinifKarti : Button
{
    readonly CharacterClass _sinif;
    bool _secili;
    float _isik;

    public bool Secili
    {
        set
        {
            if (_secili == value) return;
            _secili = value;
            CreateTween().TweenMethod(Callable.From<float>(v => { _isik = v; QueueRedraw(); }), _isik, value ? 1f : 0f, 0.18);
        }
    }

    public SinifKarti() { }

    public SinifKarti(CharacterClass c)
    {
        _sinif = c;
        CustomMinimumSize = new Vector2(0, 124);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        FocusMode = FocusModeEnum.None;
        foreach (var s in new[] { "normal", "hover", "pressed", "disabled", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += UiKit.Tik;
    }

    public static string Tarz(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => "Yakın dövüş",
        CharacterClass.ClassRogue => "Hançer ya da yay",
        CharacterClass.ClassMage => "Uzaktan büyü",
        CharacterClass.ClassPriest => "Şifa ve destek",
        _ => "",
    };

    public override void _Draw()
    {
        var renk = GameTexts.ClassColor(_sinif);
        var r = new Rect2(Vector2.Zero, Size).Grow(GetDrawMode() == DrawMode.Pressed ? -4 : -1);
        HudArt.RoundRect(this, r, new Color(0.09f, 0.11f, 0.16f, 0.95f).Lerp(renk.Darkened(0.6f), 0.85f * _isik), 14,
            new Color(0.4f, 0.44f, 0.54f, 0.6f).Lerp(renk.Lightened(0.3f), _isik), _secili ? 4 : 2);
        var m = new Vector2(r.Position.X + 50, r.GetCenter().Y);
        HudArt.Orb(this, m, 36, renk.Darkened(0.7f), renk.Darkened(0.1f));
        HudArt.Icon(this, HudArt.ClassIcon(_sinif), m, 46, new Color(1f, 0.97f, 0.9f), shadow: true);
        HudArt.GoldRing(this, m, 38);
        float x = m.X + 50, en = r.End.X - x - 8;
        void Yaz(Font f, string t, float y, int fs, Color c)
        {
            while (fs > 18 && f.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X > en) fs--;
            DrawString(f, new Vector2(x, y), t, HorizontalAlignment.Left, en, fs, c);
        }
        Yaz(UiYazi.Baslik, GameTexts.ClassName(_sinif), m.Y - 2, 38, Colors.White.Lerp(renk.Lightened(0.55f), 0.6f));
        Yaz(UiYazi.Kalin, Tarz(_sinif), m.Y + 30, 24, UiTheme.TextDim.Lerp(UiTheme.Text, _isik));
    }
}

/// Sınıfın güçlü ve zayıf yanı: üç satır, her satırda beş kutucuk. Sınıf değişince kutucuklar yeni değere kayar.
public partial class SinifOlcer : Control
{
    static readonly (string ad, string ikon)[] Satirlar = { ("Hasar", "st_saldiri"), ("Dayanıklılık", "st_defans"), ("Destek", "st_sifa") };
    readonly float[] _deger = new float[3];
    Color _renk = Colors.White;
    Tween _tween;

    public SinifOlcer()
    {
        CustomMinimumSize = new Vector2(0, 3 * 42);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    static float[] Degerler(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => new[] { 3.5f, 5f, 2f },
        CharacterClass.ClassRogue => new[] { 4.5f, 3f, 1f },
        CharacterClass.ClassMage => new[] { 5f, 1.5f, 1f },
        _ => new[] { 3.5f, 1.5f, 5f },
    };

    public void Goster(CharacterClass c)
    {
        var (eski, yeni) = ((float[])_deger.Clone(), Degerler(c));
        _renk = GameTexts.ClassColor(c).Lightened(0.15f);
        _tween?.Kill();
        _tween = CreateTween();
        _tween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic).TweenMethod(Callable.From<float>(t =>
        {
            for (int i = 0; i < 3; i++) _deger[i] = Mathf.Lerp(eski[i], yeni[i], t);
            QueueRedraw();
        }), 0f, 1f, 0.35);
    }

    public override void _Draw()
    {
        const float satir = 42, bas = 230, ara = 6;
        float en = (Size.X - bas - 4 * ara) / 5;
        for (int i = 0; i < 3; i++)
        {
            float y = i * satir + satir / 2;
            HudArt.Icon(this, Satirlar[i].ikon, new Vector2(18, y), 32, _renk, mono: true);
            DrawString(UiYazi.Kalin, new Vector2(46, y + 9), Satirlar[i].ad, HorizontalAlignment.Left, -1, 27, UiTheme.Text);
            for (int k = 0; k < 5; k++)
            {
                var r = new Rect2(bas + k * (en + ara), y - 9, en, 18);
                HudArt.RoundRect(this, r, new Color(0, 0, 0, 0.5f), 5);
                float d = Mathf.Clamp(_deger[i] - k, 0, 1);
                if (d > 0.05f) HudArt.RoundRect(this, new Rect2(r.Position, new Vector2(en * d, 18)), _renk, 5);
            }
        }
    }
}
