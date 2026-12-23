// Telefonun ekran klavyesi yatay tutuşta ekranın alt yarısını kaplar ve Android oyunun penceresini küçültmez:
// sohbet, fiyat, giriş gibi alttaki yazı kutuları klavyenin altında kalırdı, oyuncu yazdığını göremezdi.
// Yazı yazılırken bütün arayüz, yazılan kutu klavyenin hemen üstüne gelecek kadar yukarı kayar; klavye kapanınca iner.

using Godot;

public partial class KlavyePayi : Node
{
    const float Bosluk = 18;   // kutunun altında kalan pay
    const float UstPay = 12;   // uzun kutunun (mektup) üstü ekrandan çıkmasın

    /// Bilgisayarda deneme: 0'dan büyükse klavye bu kadar yüksekmiş gibi davranılır (pencere pikseli).
    public static int DenemeBoyu { get; set; }

    /// Arayüzün şu anki kayması (tasarım birimi). Otomatik deneme için.
    public float Kayma { get; private set; }

    readonly CanvasLayer _katman;
    int _tamBoy;   // klavye yokken pencere boyu

    public KlavyePayi() { }
    public KlavyePayi(CanvasLayer katman) => _katman = katman;

    public override void _Process(double delta)
    {
        float hedef = 0;
        int pencere = DisplayServer.WindowGetSize().Y;
        if (GetViewport().GuiGetFocusOwner() is Control kutu and (LineEdit or TextEdit) && kutu.IsVisibleInTree()) hedef = Hesapla(kutu, pencere);
        else _tamBoy = pencere;
        if (Mathf.IsEqualApprox(hedef, Kayma)) return;
        Kayma = Mathf.Abs(hedef - Kayma) < 1 ? hedef : Mathf.Lerp(Kayma, hedef, 1 - Mathf.Exp(-(float)delta * 18));
        _katman.Offset = new Vector2(0, -Kayma);
    }

    float Hesapla(Control kutu, int pencere)
    {
        int klavye = DenemeBoyu > 0 ? DenemeBoyu : OS.HasFeature("mobile") ? DisplayServer.VirtualKeyboardGetHeight() : 0;
        klavye -= Mathf.Max(0, _tamBoy - pencere);   // sistem pencereyi zaten küçülttüyse o kadarı sayılmaz
        if (klavye <= 0 || pencere <= 0) return 0;
        float ekran = kutu.GetViewportRect().Size.Y;
        float gorunen = ekran - klavye * ekran / pencere;
        var r = kutu.GetGlobalRect();
        return Mathf.Clamp(r.End.Y + Bosluk - gorunen, 0, Mathf.Max(0, r.Position.Y - UstPay));
    }
}
