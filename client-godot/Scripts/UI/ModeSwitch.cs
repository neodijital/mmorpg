using System;
using Godot;
using Mmo.Net.Proto;

/// Skill barının sol altındaki Normal / PvP seçimi: iki yarılı hap. Seçili yarı dolu renkte (Normal yeşil, PvP kırmızı).
/// Herhangi bir yerine dokununca öbür moda geçer; her modun yuva dizilişi ayrı saklanır.
public partial class ModeSwitch : Button
{
    public bool Pvp;
    public Action<bool> OnChange;
    static readonly Color NormalCol = new Color(0.22f, 0.5f, 0.26f), PvpCol = new Color(0.7f, 0.16f, 0.13f);

    public ModeSwitch(Vector2 size)
    {
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = size;
        Size = size;
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += () => { Set(!Pvp); OnChange?.Invoke(Pvp); };
    }

    public ModeSwitch() : this(new Vector2(240, 72)) { }

    public void Set(bool pvp)
    {
        if (pvp == Pvp) return;
        Pvp = pvp;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var sz = Size;
        int rad = (int)(sz.Y / 2);
        bool down = GetDrawMode() == DrawMode.Pressed;
        HudArt.RoundRect(this, new Rect2(new Vector2(0, 4), sz), new Color(0, 0, 0, 0.4f), rad);
        HudArt.RoundRect(this, new Rect2(Vector2.Zero, sz), new Color(HudArt.Navy, 0.9f), rad, new Color(HudArt.Gold, 0.85f), 3);
        float half = sz.X / 2;
        var sel = new Rect2(Pvp ? half : 0, 0, half, sz.Y).Grow(-6);
        var col = Pvp ? PvpCol : NormalCol;
        HudArt.RoundRect(this, sel, down ? col.Lightened(0.15f) : col, (int)(sel.Size.Y / 2), new Color(1f, 0.93f, 0.78f, 0.55f), 2);
        int fs = (int)Mathf.Min(sz.Y * 0.34f, half * 0.2f);
        var on = new Color(1f, 0.96f, 0.85f);
        var off = new Color(0.62f, 0.66f, 0.76f);
        HudArt.Text(this, "NORMAL", new Vector2(half / 2, sz.Y / 2), fs, Pvp ? off : on, Pvp ? 0 : 4);
        HudArt.Text(this, "PvP", new Vector2(half * 1.5f, sz.Y / 2), fs, Pvp ? on : off, Pvp ? 4 : 0);
    }
}
