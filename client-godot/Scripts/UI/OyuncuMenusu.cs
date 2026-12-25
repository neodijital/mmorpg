// Oyuncu menüsü: seçili oyuncunun hedef kutusuna dokununca hemen altında açılır (Partiye davet, Takas, Şikâyet...).
// Kendiliğinden açılmaz: savaşta oyuncu seçmek ekrana düğme çıkarmasın (Yavuz, 25.12.2026).
// Seçim yapınca, başka yere dokununca ya da hedef değişince kapanır. Satırları HudScreen.Target.cs ekler.

using System;
using System.Collections.Generic;
using Godot;

public partial class OyuncuMenusu : PanelContainer
{
    readonly List<(Button dugme, Func<RemoteEntity, bool> uygun)> _satirlar = new();
    readonly GridContainer _izgara;
    Control _kutu;   // hedef kutusu: menü altına yaslanır, ona dokunmak menüyü kendisi açıp kapatır
    RemoteEntity _oyuncu;

    public OyuncuMenusu()
    {
        AddThemeStyleboxOverride("panel", HudArt.PanelBox(12, 0.9f));
        _izgara = new GridContainer { Columns = 2 };
        _izgara.AddThemeConstantOverride("h_separation", 10);
        _izgara.AddThemeConstantOverride("v_separation", 10);
        AddChild(_izgara);
        Visible = false;
    }

    public void Bagla(Control kutu) => _kutu = kutu;

    /// Menüye satır ekler. uygun: bu oyuncu için şu an gösterilsin mi.
    public void Satir(string yazi, Color renk, Func<RemoteEntity, bool> uygun, Action<RemoteEntity> yap)
    {
        var b = UiKit.Button(_izgara, yazi, () =>
        {
            var t = _oyuncu;
            Kapat();
            if (t != null) yap(t);
        }, renk, UiTheme.FontSmall, 76);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _satirlar.Add((b, uygun));
    }

    public void AcKapat(RemoteEntity t)
    {
        if (Visible) { Kapat(); return; }
        _oyuncu = t;
        Visible = true;
        Guncelle(t);
    }

    public void Kapat()
    {
        Visible = false;
        _oyuncu = null;
    }

    /// Her kare: hedef değiştiyse ya da yapılacak bir şey kalmadıysa kapanır.
    public void Guncelle(RemoteEntity hedef)
    {
        if (!Visible) return;
        if (hedef == null || hedef != _oyuncu) { Kapat(); return; }
        int n = 0;
        foreach (var (b, uygun) in _satirlar)
            if (b.Visible = uygun(hedef)) n++;
        if (n == 0) { Kapat(); return; }
        _izgara.Columns = Math.Min(n, 2);
        Position = _kutu.Position + new Vector2(0, _kutu.Size.Y + 8);
        Size = new Vector2(_kutu.Size.X, 0);
    }

    /// Dışarıya dokunuş menüyü kapatır ama yutulmaz: savaşta basılan düğme yine çalışır.
    public override void _Input(InputEvent e)
    {
        if (!Visible || e is not InputEventScreenTouch { Pressed: true }) return;
        var p = ((InputEventScreenTouch)MakeInputLocal(e)).Position + GetGlobalRect().Position;
        if (!GetGlobalRect().HasPoint(p) && !_kutu.GetGlobalRect().HasPoint(p)) Kapat();
    }
}

/// Hedef kutusunun üstündeki görünmez düğme; sağ üstteki üç nokta menü olduğunu belli eder.
public partial class HedefMenuDugmesi : Button
{
    public HedefMenuDugmesi()
    {
        FocusMode = FocusModeEnum.None;
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += UiKit.Tik;
    }

    public override void _Draw()
    {
        var c = GetDrawMode() == DrawMode.Pressed ? HudArt.Gold : UiTheme.Text;
        for (int i = 0; i < 3; i++) DrawCircle(new Vector2(Size.X - 38 + i * 14, 20), 4.5f, c);
    }
}
