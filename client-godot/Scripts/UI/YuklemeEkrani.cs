// Yükleme ekranı: haritalar arası geçişte ve oyuna girişte, harita kurulurken oyunun üstünü örter (HaritaYukleyici.cs).
// Arkada haritanın kendi resmi (Arayuz/yukleme/<harita no>.jpg, tools/yukleme-resimleri), altta haritanın adı, seviye aralığı,
// ilerleme çubuğu ve bir bilgi. Resim yoksa düz zemin. Açıkken dokunmalar oyuna geçmez; kapanırken kısa sürede solar.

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
        "Bir oyuncuyu seçip üstte adının yazdığı kutuya dokun: partiye davet, takas ve arkadaşlık orada.",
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
    static int _bilgiSirasi = -1, _sozSirasi = -1;
    /// Bu haritanın hikâyesinden satırlar (hikaye.yaml → haritalar); ilk satır budur, sonra oyun bilgileriyle dönüşümlü.
    System.Collections.Generic.IList<string> _sozler = System.Array.Empty<string>();
    bool _sozSirada;
    double _bilgiKalan;

    Label _ad, _seviye, _bilgi;
    TextureRect _resim;
    ProgressBar _cubuk;
    float _hedef;
    bool _kapaniyor;

    public override void _Ready()
    {
        Color = new Color(UiTheme.Background, 1f);
        MouseFilter = MouseFilterEnum.Stop;
        _resim = UiKit.Fill(new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
        });
        AddChild(_resim);
        // Yazılar resmin üstünde okunsun: alttan yukarı açılan karartma.
        var gecis = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { new Color(0, 0, 0, 0.08f), new Color(0, 0, 0, 0.06f), new Color(0.02f, 0.03f, 0.05f, 0.94f) } };
        AddChild(UiKit.Fill(new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = gecis, Width = 4, Height = 128, FillFrom = Vector2.Zero, FillTo = new Vector2(0, 1) },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
        }));
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        v.AnchorLeft = v.AnchorRight = 0.5f; v.AnchorTop = 0; v.AnchorBottom = 1;
        v.OffsetLeft = -650; v.OffsetRight = 650; v.OffsetBottom = -40;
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
        _bilgi = UiKit.Label(v, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _bilgi.CustomMinimumSize = new Vector2(1300, 90);   // satır sayısı değişince üstteki çubuk oynamasın
        _bilgi.VerticalAlignment = VerticalAlignment.Center;
        Visible = false;
    }

    public void Ac(MapDef m)
    {
        _ad.Text = m.Name;
        _seviye.Text = m.MinLevel > 0 && m.MaxLevel > 0 ? $"Seviye {m.MinLevel}-{m.MaxLevel}" : "";
        _seviye.Visible = _seviye.Text != "";
        string yol = $"res://Arayuz/yukleme/{m.Id}.jpg";
        _resim.Texture = ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
        _cubuk.Value = 0;
        _hedef = 0.05f;
        _kapaniyor = false;
        _sozler = System.Array.Empty<string>();
        if (GameDB.Hikaye is { } h)
            foreach (var t in h.Tips) if (t.MapId == m.Id) _sozler = t.Lines;
        _sozSirada = _sozler.Count > 0;
        SiradakiBilgi();
        Modulate = Colors.White;
        Visible = true;
    }

    void SiradakiBilgi()
    {
        if (_sozSirada)
        {
            _sozSirasi = (_sozSirasi + 1) % 1000;
            _bilgi.Text = _sozler[_sozSirasi % _sozler.Count];
        }
        else
        {
            _bilgiSirasi = (_bilgiSirasi + 1) % Bilgiler.Length;
            _bilgi.Text = Bilgiler[_bilgiSirasi];
        }
        _sozSirada = !_sozSirada && _sozler.Count > 0;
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
        if (a > 0f) return;
        Visible = false;
        _resim.Texture = null;   // oyun sürerken bellekte durmasın
    }
}
