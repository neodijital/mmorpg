// Ayarlar → Ayrıntılı ayarlar: kare hızı sınırı ve grafiğin tek tek satırları (GraphicsQuality.Satirlar). Seçim hemen uygulanır.
// Hazır kademeden farklı satırın adı altın renkte yazılır.

using Godot;

public partial class SettingsPanel
{
    Control _ayrinti;
    Button _ayrintiAc, _sifirla;
    Label _ayrintiNot;
    Button[] _fps;
    Label[] _satirAd;
    Button[][] _satir;

    Control AyrintiKur(Control ana)
    {
        var kok = new VBoxContainer();
        kok.AddThemeConstantOverride("separation", 16);
        ana.AddChild(kok);
        _ayrintiNot = UiKit.Label(kok, "", UiTheme.FontSmall, UiTheme.TextDim);

        var sutunlar = new HBoxContainer();
        sutunlar.AddThemeConstantOverride("separation", 40);
        kok.AddChild(sutunlar);
        var sut = new VBoxContainer[2];
        for (int i = 0; i < 2; i++)
        {
            sut[i] = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(780, 0) };
            sut[i].AddThemeConstantOverride("separation", 16);
            sutunlar.AddChild(sut[i]);
        }

        var fps = GraphicsQuality.FpsSecenekleri;
        (_, _fps) = AyrintiSatiri(sut[0], "Kare hızı sınırı (FPS)", "30 pili korur, telefonu az ısıtır",
            System.Array.ConvertAll(fps, f => f.ToString()), i => GraphicsQuality.FpsSec(fps[i]));

        var satirlar = GraphicsQuality.Satirlar;
        _satirAd = new Label[satirlar.Length];
        _satir = new Button[satirlar.Length][];
        for (int s = 0; s < satirlar.Length; s++)
        {
            int no = s;
            // FPS ile birlikte 4 + 4
            (_satirAd[s], _satir[s]) = AyrintiSatiri(sut[s < 3 ? 0 : 1], satirlar[s].Ad, satirlar[s].Not, satirlar[s].Secenekler, i =>
            {
                GraphicsQuality.OzelSec(no, i);
                GrafikIzleyici.Instance?.OyuncuSecti();
            });
        }
        _sifirla = UiKit.Button(kok, "", () =>
        {
            GraphicsQuality.Set(GraphicsQuality.Current);
            GrafikIzleyici.Instance?.OyuncuSecti();
            Refresh();
        }, UiTheme.Button, UiTheme.FontNormal, 80);
        return kok;
    }

    /// Üstte "Ad   not", altında eşit genişlikte seçenekler.
    (Label, Button[]) AyrintiSatiri(Control v, string ad, string not, string[] secenekler, System.Action<int> sec)
    {
        var kutu = new VBoxContainer();
        kutu.AddThemeConstantOverride("separation", 6);
        v.AddChild(kutu);
        var ust = new HBoxContainer();
        ust.AddThemeConstantOverride("separation", 16);
        kutu.AddChild(ust);
        var l = UiKit.Label(ust, ad, UiTheme.FontNormal, UiTheme.Text);
        l.AutowrapMode = TextServer.AutowrapMode.Off;
        var n = UiKit.Label(ust, not, UiTheme.FontSmall, UiTheme.TextDim);
        n.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        n.HorizontalAlignment = HorizontalAlignment.Right;
        n.VerticalAlignment = VerticalAlignment.Center;
        n.AutowrapMode = TextServer.AutowrapMode.Off;
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 10);
        kutu.AddChild(sira);
        var b = new Button[secenekler.Length];
        for (int i = 0; i < b.Length; i++)
        {
            int no = i;
            b[i] = UiKit.Button(sira, secenekler[i], () => { sec(no); Refresh(); }, UiTheme.Button, UiTheme.FontNormal, 80);
            b[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b[i].SizeFlagsStretchRatio = 1;
            b[i].CustomMinimumSize = new Vector2(100, 80);
        }
        return (l, b);
    }

    void AyrintiYenile()
    {
        int ozel = GraphicsQuality.OzelSayisi;
        string kademe = GraphicsQuality.Names[(int)GraphicsQuality.Current];
        _ayrintiAc.Text = ozel > 0 ? $"Ayrıntılı ayarlar ({ozel} seçim)" : "Ayrıntılı ayarlar";
        bool hafif = GrafikIzleyici.SinirVar || GrafikIzleyici.Instance?.AkiciBasamak > 0;
        _ayrintiNot.Text = $"Temel: {kademe}. " + (hafif
            ? "Telefon yetişsin diye grafik şu an geçici olarak hafifletildi, seçimlerin kayıtlı."
            : Settings.IsinmaOto ? "Telefon kasar ya da ısınırsa oyun bunları geçici olarak azaltır, sonra geri getirir."
            : "Otomatik hafifletme kapalı, seçtiklerin hep geçerli.");
        for (int i = 0; i < _fps.Length; i++)
        {
            _fps[i].Visible = GraphicsQuality.FpsSecilebilir(GraphicsQuality.FpsSecenekleri[i]);
            Sec(_fps[i], GraphicsQuality.FpsSecenekleri[i] == Settings.FpsSiniri);
        }
        for (int s = 0; s < _satir.Length; s++)
        {
            int secili = GraphicsQuality.Secili(s);
            for (int i = 0; i < _satir[s].Length; i++) Sec(_satir[s][i], i == secili);
            _satirAd[s].AddThemeColorOverride("font_color", GraphicsQuality.OzelMi(s) ? HudArt.Gold : UiTheme.Text);
        }
        _sifirla.Text = $"{kademe} seviyesinin hazır değerlerine dön";
        _sifirla.Disabled = ozel == 0;
        _sifirla.Modulate = ozel == 0 ? new Color(1, 1, 1, 0.5f) : Colors.White;
    }
}
