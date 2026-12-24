// Çentikli telefonlar için güvenli alan (bkz. GameUI).

using Godot;

public partial class SafeArea : Control
{
    Rect2I _applied;

    public override void _Process(double delta)
    {
#if DEV_ARACLARI
        // --centik=100: solda çentik, sağda 40, altta 24 birim pay (çentikli telefonu bilgisayarda denemek için).
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--centik="))
            {
                (OffsetLeft, OffsetRight, OffsetBottom) = (a["--centik=".Length..].ToFloat(), -40, -24);
                SetProcess(false);
                return;
            }
#endif
        if (!OS.HasFeature("mobile")) return; // bilgisayarda pencere = güvenli alan
        var safe = DisplayServer.GetDisplaySafeArea();
        if (safe == _applied) return;
        _applied = safe;
        var win = DisplayServer.WindowGetSize();
        if (win.X <= 0 || win.Y <= 0 || safe.Size.X <= 0) return;
        // Ekran piksellerinden arayüz birimine çevir.
        var vp = GetViewportRect().Size;
        float sx = vp.X / win.X, sy = vp.Y / win.Y;
        OffsetLeft = Mathf.Max(0, safe.Position.X * sx);
        OffsetTop = Mathf.Max(0, safe.Position.Y * sy);
        OffsetRight = -Mathf.Max(0, (win.X - safe.End.X) * sx);
        OffsetBottom = -Mathf.Max(0, (win.Y - safe.End.Y) * sy);
    }
}

/// Menü ve pencere arkası karartma: güvenli alanı doldurur, çentik payını da boyar (yanlarda açık şerit kalmasın).
public partial class Perde : ColorRect
{
    const float Pay = 400;

    public override void _Draw()
    {
        DrawRect(new Rect2(-Pay, -Pay, Size.X + 2 * Pay, Pay), Color);
        DrawRect(new Rect2(-Pay, Size.Y, Size.X + 2 * Pay, Pay), Color);
        DrawRect(new Rect2(-Pay, 0, Pay, Size.Y), Color);
        DrawRect(new Rect2(Size.X, 0, Pay, Size.Y), Color);
    }
}
