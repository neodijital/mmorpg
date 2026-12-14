// Çentikli telefonlar için güvenli alan (bkz. GameUI).

using Godot;

public partial class SafeArea : Control
{
    Rect2I _applied;

    public override void _Process(double delta)
    {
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
