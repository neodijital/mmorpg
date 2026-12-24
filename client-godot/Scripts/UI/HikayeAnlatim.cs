// Tam ekran resimli anlatım: oyunun açılışı ve Güneş Mührü tamamlanınca son (hikaye.yaml → acilis, son). Resim yavaşça
// yaklaşır, altında birkaç cümle. Dokununca sıradaki kare, sağ üstte "Atla". Görevler → Hikâye'den yeniden izlenir.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class HikayeAnlatim : ColorRect
{
    const float Gecis = 0.7f, Harf = 38;

    readonly List<StorySlide> _kareler = new();
    int _sira;
    float _t;
    TextureRect _resim, _eski;
    Label _yazi, _devam;

    /// Denemeler için: görünen karenin sırası (0'dan).
    public int Sira => _sira;

    public override void _Ready()
    {
        Color = Colors.Black;
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        ClipContents = true;
        _eski = Resim();
        _resim = Resim();
        var g = new Gradient { Offsets = new[] { 0f, 0.5f, 1f }, Colors = new[] { new Color(0, 0, 0, 0.25f), new Color(0, 0, 0, 0.05f), new Color(0.01f, 0.01f, 0.02f, 0.96f) } };
        AddChild(UiKit.Fill(new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = g, Width = 4, Height = 128, FillFrom = Vector2.Zero, FillTo = new Vector2(0, 1) },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
        }));
        var alan = UiKit.Fill(new SafeArea { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(alan);
        _yazi = UiKit.Disli(UiKit.Label(alan, "", UiTheme.FontNormal + 6, UiTheme.Text, HorizontalAlignment.Center));
        UiKit.Corner(_yazi, 0.5f, 1f, new Vector2(0, 110), new Vector2(1500, 240));
        _yazi.VerticalAlignment = VerticalAlignment.Bottom;
        _devam = UiKit.Disli(UiKit.Label(alan, "Devam etmek için dokun", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center));
        UiKit.Corner(_devam, 0.5f, 1f, new Vector2(0, 44), new Vector2(900, 44));
        var atla = UiKit.Button(alan, "Atla", Kapat, new Color(0.1f, 0.11f, 0.15f, 0.8f), UiTheme.FontNormal, 84);
        UiKit.Corner(atla, 1f, 0f, new Vector2(24, 20), new Vector2(180, 84));
    }

    TextureRect Resim()
    {
        var r = UiKit.Fill(new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
        });
        AddChild(r);
        return r;
    }

    public void Ac(IEnumerable<StorySlide> kareler)
    {
        _kareler.Clear();
        _kareler.AddRange(kareler);
        if (_kareler.Count == 0) return;
        _eski.Texture = _resim.Texture = null;
        Modulate = Colors.White;
        Visible = true;
        Goster(0);
    }

    void Goster(int sira)
    {
        _sira = sira;
        _t = 0;
        (_eski.Texture, _eski.Scale, _eski.PivotOffset) = (_resim.Texture, _resim.Scale, _resim.PivotOffset);
        var k = _kareler[sira];
        string yol = $"res://Arayuz/hikaye/{k.Image}.jpg";
        _resim.Texture = ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
        _yazi.Text = Hikaye.Yaz(k.Text);
        _yazi.VisibleRatio = 0;
        Ilerle(0);
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        AcceptEvent();
        Devam();
    }

    /// Dokunma: önce yazı tamamlanır, sonra sıradaki kareye geçilir.
    public void Devam()
    {
        if (!Visible) return;
        if (_yazi.VisibleRatio < 1) { _t = Mathf.Max(_t, Gecis + _yazi.Text.Length / Harf); return; }
        UiKit.Tik();
        if (_sira + 1 < _kareler.Count) Goster(_sira + 1);
        else Kapat();
    }

    public void Kapat()
    {
        if (!Visible) return;
        Visible = false;
        _resim.Texture = _eski.Texture = null;   // oyun sürerken bellekte durmasın
    }

    public override void _Process(double delta)
    {
        if (Visible) Ilerle(Mathf.Min((float)delta, 0.1f));
    }

    void Ilerle(float dt)
    {
        _t += dt;
        _resim.PivotOffset = Size / 2;
        _resim.Scale = Vector2.One * (1.02f + 0.06f * Mathf.Min(1, _t / 14f));
        _resim.Modulate = new Color(1, 1, 1, Mathf.Min(1, _t / Gecis));
        _yazi.VisibleRatio = _yazi.Text.Length == 0 ? 1 : Mathf.Clamp((_t - Gecis * 0.5f) * Harf / _yazi.Text.Length, 0, 1);
        _devam.Modulate = new Color(1, 1, 1, _yazi.VisibleRatio < 1 ? 0 : 0.7f + 0.3f * Mathf.Sin(_t * 3));
    }
}
