// Arayüz çizim önbelleği (24.12.2026, akıcılık çalışması): çok parçalı ama seyrek değişen bir çizim (skill düğmesi, küçük
// haritanın sabit katmanı) bir kez saydam dokuya çizilir, sonra her karede tek dörtgen olarak durur. Kodla çizilen her
// halka, çokgen ve yazı ayrı çizim çağrısıdır; oyun ekranı yalnız bunlarla kare başına 500'ü aşıyordu.
//   - Doku ekranın gerçek pikselleriyle birebir hizalanır: görüntü doğrudan çizimle aynıdır, büyütme ya da bulanıklık yok.
//   - Doku çarpılmış alfa tutar (saydam zemine çizim öyle birikir); Resim onu öyle basar, saydam kenarlar koyulaşmaz.
//     Sahibi ya da üstündekiler Modulate ile saydamlaştırılmamalı (çarpılmış alfada renk koyulaşmaz, parlar): Birak() de.
// Kullanım: sahibi Tazele() der, her karede Adim() çağırır; Hazir iken kendi _Draw'ında bir şey çizmez.

using System;
using Godot;

public partial class CizimOnbellek : Node
{
    static CanvasItemMaterial _malzeme;
    /// Deneme için (--onbelleksiz): her şey doğrudan çizilir, görüntü karşılaştırması.
    static readonly bool Kapali = Array.IndexOf(OS.GetCmdlineUserArgs(), "--onbelleksiz") >= 0;

    // Node2D: Control'ün yeri Godot'ta tam sayıya yuvarlanır, doku yarım piksel kayardı.
    sealed partial class Katman : Node2D
    {
        public Action<CanvasItem> Boya;
        public override void _Draw() => Boya?.Invoke(this);
    }

    readonly Control _sahip;
    readonly float _pay;          // çizimin sahibin dışına taşabileceği pay (arayüz birimi)
    readonly int _enCok;          // dokunun en uzun kenarı (piksel); aşan çizim önbelleğe alınmaz
    readonly bool _kayar;         // sahibi sürekli kayar (küçük harita): doku tam piksele oturtularak kaydırılır
    readonly SubViewport _vp;
    readonly Katman _katman;
    readonly Katman _resim;
    float _olcek;
    Vector2 _kesir;
    ulong _istekKare;
    bool _bekliyor;

    /// Doku güncel ve ekranda: sahibi doğrudan çizmez.
    public bool Hazir => _resim.Visible;

    public CizimOnbellek(Control sahip, Action<CanvasItem> boya, float pay, int enCok = 512, bool kayar = false)
    {
        _sahip = sahip;
        _pay = pay;
        _enCok = enCok;
        _kayar = kayar;
        _vp = new SubViewport
        {
            TransparentBg = true, Disable3D = true, GuiDisableInput = true, HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, RenderTargetClearMode = SubViewport.ClearMode.Always,
        };
        _katman = new Katman { Boya = boya };
        _vp.AddChild(_katman);
        AddChild(_vp);
        _malzeme ??= new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.PremultAlpha };
        _resim = new Katman { Visible = false, Material = _malzeme };
        _resim.Boya = ci => ci.DrawTextureRect(_vp.GetTexture(), new Rect2(Vector2.Zero, (Vector2)_vp.Size / _olcek), false);
        sahip.AddChild(this);
        sahip.AddChild(_resim);
    }

    /// Doku eskidi: sahibi yeniden doğrudan çizer.
    public void Birak()
    {
        _bekliyor = false;
        if (!_resim.Visible) return;
        _resim.Visible = false;
        _sahip.QueueRedraw();
    }

    /// Dokuyu (yeniden) çizdirir. Yeni doku eskisinin yerine aynı karede geçer.
    public void Tazele()
    {
        if (Kapali || !_sahip.IsInsideTree()) return;
        var ekran = _sahip.GetScreenTransform();
        _olcek = ekran.Scale.X;
        if (_olcek < 0.05f || !Mathf.IsEqualApprox(ekran.Scale.X, ekran.Scale.Y, 0.001f) || Mathf.Abs(ekran.Rotation) > 0.001f) { Birak(); return; }
        var kose = ekran * new Vector2(-_pay, -_pay);
        _kesir = _kayar ? Vector2.Zero : kose - kose.Floor();
        var boy = ((_sahip.Size + 2 * _pay * Vector2.One) * _olcek + _kesir).Ceil();
        if (boy.X < 1 || boy.Y < 1 || boy.X > _enCok || boy.Y > _enCok) { Birak(); return; }
        _vp.Size = (Vector2I)boy;
        _vp.OversamplingOverride = GetTree().Root.GetOversampling();   // yazılar ekrandaki kadar keskin
        _katman.TextureFilter = _sahip.TextureFilter;
        _katman.Scale = new Vector2(_olcek, _olcek);
        _katman.Position = _kesir + _pay * _olcek * Vector2.One;
        _katman.QueueRedraw();
        _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _bekliyor = true;
        _istekKare = Engine.GetProcessFrames();
    }

    /// Sahibinin _Process'inden: istenen doku çizildiyse ekrana geçer.
    public void Adim()
    {
        if (!_bekliyor || Engine.GetProcessFrames() <= _istekKare + 1) return;
        _bekliyor = false;
        Hizala();
        _resim.QueueRedraw();
        if (_resim.Visible) return;
        _resim.Visible = true;
        _sahip.QueueRedraw();
    }

    /// Dokunun köşesini ekranda tam piksele oturtur (kayan sahipte her kaymadan sonra çağrılır).
    public void Hizala()
    {
        var ekran = _sahip.GetScreenTransform();
        var kose = ekran * new Vector2(-_pay, -_pay);
        _resim.Position = ekran.AffineInverse() * (_kayar ? kose.Round() : kose - _kesir);
    }

    public override void _Notification(int what)
    {
        // Arka plandan dönüşte doku içeriği kaybolmuş olabilir.
        if (what == NotificationApplicationResumed && Hazir) Tazele();
    }
}
