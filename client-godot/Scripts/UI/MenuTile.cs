using System;
using Godot;
using Mmo.Net.Proto;

/// Menü kutucuğu: dikey (ikon üstte, yazı altta; sağdaki ızgara) veya yatay (ikon solda; soldaki kartlar).
public partial class MenuTile : Button
{
    public string IconKey, Caption, Note = "";
    public bool Horizontal, Soon, Highlight, Danger;
    /// Sağ üstte küçük rozet (örnek: Görevler "1/3"); BadgeHot ise altın renkte (teslime hazır görev var).
    public string Badge = "";
    public bool BadgeHot;

    public void SetBadge(string badge, bool hot)
    {
        if (badge == Badge && hot == BadgeHot) return;
        Badge = badge;
        BadgeHot = hot;
        QueueRedraw();
    }

    public MenuTile(string icon, string caption, Vector2 size, bool horizontal = false)
    {
        IconKey = icon;
        Caption = caption;
        Horizontal = horizontal;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = size;
        Pressed += UiKit.Tik;
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" })
            AddThemeStyleboxOverride(s, new StyleBoxEmpty());
    }

    public MenuTile() : this("menu", "", new Vector2(180, 160)) { }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        bool down = GetDrawMode() == DrawMode.Pressed;
        var bg = Highlight ? new Color(0.36f, 0.24f, 0.06f, 0.95f) : new Color(0.06f, 0.07f, 0.11f, 0.92f);
        if (down) bg = bg.Lightened(0.12f);
        var border = Highlight ? HudArt.Gold : Danger ? new Color(0.85f, 0.3f, 0.25f, 0.7f) : new Color(HudArt.Gold, 0.28f);
        HudArt.RoundRect(this, r, bg, 14, border, Highlight ? 3 : 2);
        // Üstte hafif parlaklık.
        HudArt.RoundRect(this, new Rect2(3, 3, Size.X - 6, Size.Y * 0.4f), new Color(1, 1, 1, 0.035f), 12);

        var ic = Soon ? new Color(0.75f, 0.75f, 0.8f, 0.35f)
            : Danger ? new Color(1f, 0.45f, 0.4f)
            : Highlight ? new Color(1f, 0.86f, 0.45f) : new Color(0.96f, 0.92f, 0.85f);
        var tc = Soon ? new Color(0.8f, 0.8f, 0.85f, 0.45f) : ic;
        if (Horizontal)
        {
            float s = Mathf.Min(Size.Y * 0.62f, 80);
            HudArt.Icon(this, IconKey, new Vector2(24 + s / 2, Size.Y / 2), s, ic, shadow: true, mono: true);
            var font = ThemeDB.FallbackFont;
            int fs = 34;
            float x = 24 + s + 28;
            float y = Size.Y / 2 + fs * 0.35f - (Note != "" ? 14 : 0);
            DrawStringOutline(font, new Vector2(x, y), Caption, HorizontalAlignment.Left, -1, fs, 5, new Color(0, 0, 0, 0.8f));
            DrawString(font, new Vector2(x, y), Caption, HorizontalAlignment.Left, -1, fs, tc);
            if (Note != "")
            {
                // Uzun açıklama kutudan taşmasın: önce küçülür, yine sığmazsa kesilir.
                float yer = Size.X - x - 14;
                int nfs = 22;
                while (nfs > 18 && font.GetStringSize(Note, HorizontalAlignment.Left, -1, nfs).X > yer) nfs--;
                DrawString(font, new Vector2(x, y + 34), Note, HorizontalAlignment.Left, yer, nfs, new Color(0.85f, 0.85f, 0.9f, 0.75f));
            }
        }
        else
        {
            float s = Mathf.Min(Size.X, Size.Y) * 0.42f;
            HudArt.Icon(this, IconKey, new Vector2(Size.X / 2, Size.Y * 0.4f), s, ic, shadow: true, mono: true);
            HudArt.Text(this, Caption, new Vector2(Size.X / 2, Size.Y * 0.8f), 26, tc, 5);
        }
        if (Soon)
        {
            var font = ThemeDB.FallbackFont;
            const int fs = 18;
            float w = font.GetStringSize("YAKINDA", HorizontalAlignment.Left, -1, fs).X + 16;
            var pr = new Rect2(Size.X - w - 8, 8, w, 26);
            HudArt.RoundRect(this, pr, new Color(0.25f, 0.27f, 0.33f, 0.9f), 13);
            HudArt.Text(this, "YAKINDA", pr.GetCenter(), fs, new Color(0.85f, 0.85f, 0.9f), 0);
        }
        else if (Badge != "")
        {
            var font = ThemeDB.FallbackFont;
            const int fs = 22;
            float w = font.GetStringSize(Badge, HorizontalAlignment.Left, -1, fs).X + 20;
            var pr = new Rect2(Size.X - w - 8, 8, w, 32);
            HudArt.RoundRect(this, pr, BadgeHot ? new Color(0.85f, 0.55f, 0.1f, 0.95f) : new Color(0.25f, 0.27f, 0.33f, 0.9f), 16,
                BadgeHot ? new Color(1f, 0.9f, 0.5f) : new Color(HudArt.Gold, 0.4f), 1);
            HudArt.Text(this, Badge, pr.GetCenter(), fs, Colors.White, 0);
        }
    }
}
