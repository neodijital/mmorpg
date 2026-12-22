// Yükleme ekranı: haritalar arası geçişte ve oyuna girişte, harita kurulurken oyunun üstünü örter (HaritaYukleyici.cs).
// Haritanın adı, seviye aralığı ve ilerleme çubuğu. Açıkken dokunmalar oyuna geçmez; kapanırken kısa sürede solar.

using Godot;
using Mmo.Net.Proto;

public partial class YuklemeEkrani : ColorRect
{
    const float SolmaSuresi = 0.35f;
    /// Çubuğun saniyede en çok ilerlemesi (0..1): dosyalar birden bitince sıçramasın.
    const float CubukHizi = 2.5f;

    Label _ad, _seviye;
    ProgressBar _cubuk;
    float _hedef;
    bool _kapaniyor;

    public override void _Ready()
    {
        Color = new Color(UiTheme.Background, 1f);
        MouseFilter = MouseFilterEnum.Stop;
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(900, 0), MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 22);
        AddChild(v);
        UiKit.CenterAt(v, 0.5f, 0.5f);
        _ad = UiKit.Title(v, "", UiTheme.FontLarge + 26);
        _seviye = UiKit.Label(v, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _cubuk = new ProgressBar
        {
            MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 18), MouseFilter = MouseFilterEnum.Ignore,
        };
        var zemin = UiTheme.Box(UiTheme.PanelLight);
        zemin.SetCornerRadiusAll(9);
        var dolu = UiTheme.Box(UiTheme.Accent);
        dolu.SetCornerRadiusAll(9);
        _cubuk.AddThemeStyleboxOverride("background", zemin);
        _cubuk.AddThemeStyleboxOverride("fill", dolu);
        v.AddChild(_cubuk);
        UiKit.Label(v, "Yükleniyor...", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        Visible = false;
    }

    public void Ac(MapDef m)
    {
        _ad.Text = m.Name;
        _seviye.Text = m.MinLevel > 0 && m.MaxLevel > 0 ? $"Seviye {m.MinLevel}-{m.MaxLevel}" : "";
        _seviye.Visible = _seviye.Text != "";
        _cubuk.Value = 0;
        _hedef = 0.05f;
        _kapaniyor = false;
        Modulate = Colors.White;
        Visible = true;
    }

    /// Çubuğun gideceği yer (0..1); geri gitmez.
    public void Ilerle(float oran) => _hedef = Mathf.Max(_hedef, oran);

    public void Kapat() => _kapaniyor = Visible;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        float dt = Mathf.Min((float)delta, 0.1f);
        _cubuk.Value = Mathf.MoveToward((float)_cubuk.Value, _hedef, CubukHizi * dt);
        if (!_kapaniyor) return;
        float a = Modulate.A - dt / SolmaSuresi;
        Modulate = new Color(1, 1, 1, Mathf.Max(a, 0f));
        if (a <= 0f) Visible = false;
    }
}
