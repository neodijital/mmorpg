// Yükleme ekranı: haritalar arası geçişte ve oyuna girişte, harita kurulurken oyunun üstünü örter (HaritaYukleyici.cs).
// Haritanın adı, seviye aralığı ve ilerleme çubuğu. Açıkken dokunmalar oyuna geçmez; kapanırken kısa sürede solar.

using Godot;
using Mmo.Net.Proto;

public partial class YuklemeEkrani : ColorRect
{
    const float SolmaSuresi = 0.35f;
    /// Çubuğun saniyede en çok ilerlemesi (0..1): dosyalar birden bitince sıçramasın.
    const float CubukHizi = 2.5f;

    /// Beklerken okunan kısa bilgiler; her açılışta sıradaki, uzun yüklemede birkaç saniyede bir değişir.
    static readonly string[] Bilgiler =
    {
        "Görevin yanındaki \"Git\" düğmesi karakterini görevin yerine kendisi yürütür.",
        "Büyük haritada bir yere dokun, karakterin oraya yürüsün.",
        "Canavara dokunmak onu yalnız seçer. Dövüş, Saldır'a ya da bir skill'e basınca başlar.",
        "Skill ve iksirlerin yerini sağ alttaki \"Düzenle\" ile değiştirebilirsin.",
        "Seviye atlayınca gelen puanları Karakter penceresinden dağıtmayı unutma.",
        "Kullanmadığın eşyaları Menü'deki Pazar'dan diğer oyunculara satabilirsin.",
        "Kâhya her gün yeni görevler verir. Ödülleri Görevler penceresinde görünür.",
        "Silahını Demirci'de yükselt. Yüksek artılı silahlar savaşta parlar.",
        "Zorlanıyorsan parti kur. Birlikte avlanmak hem güvenli hem keyiflidir.",
        "Şehre çabuk dönmek için sağ üstteki \"Dönüş\" düğmesini kullan.",
    };
    const double BilgiSuresi = 6;
    static int _bilgiSirasi = -1;
    double _bilgiKalan;

    Label _ad, _seviye, _bilgi;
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
        UiKit.Label(v, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _bilgi = UiKit.Label(v, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _bilgi.CustomMinimumSize = new Vector2(900, 130);   // satır sayısı değişince üstteki çubuk oynamasın
        _bilgi.VerticalAlignment = VerticalAlignment.Center;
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
        SiradakiBilgi();
        Modulate = Colors.White;
        Visible = true;
    }

    void SiradakiBilgi()
    {
        _bilgiSirasi = (_bilgiSirasi + 1) % Bilgiler.Length;
        _bilgi.Text = Bilgiler[_bilgiSirasi];
        _bilgiKalan = BilgiSuresi;
    }

    /// Çubuğun gideceği yer (0..1); geri gitmez.
    public void Ilerle(float oran) => _hedef = Mathf.Max(_hedef, oran);

    public void Kapat() => _kapaniyor = Visible;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        float dt = Mathf.Min((float)delta, 0.1f);
        _cubuk.Value = Mathf.MoveToward((float)_cubuk.Value, _hedef, CubukHizi * dt);
        if (!_kapaniyor)
        {
            if ((_bilgiKalan -= delta) <= 0) SiradakiBilgi();
            return;
        }
        float a = Modulate.A - dt / SolmaSuresi;
        Modulate = new Color(1, 1, 1, Mathf.Max(a, 0f));
        if (a <= 0f) Visible = false;
    }
}
