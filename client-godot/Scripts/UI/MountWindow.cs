// Binek penceresi (Menü → Binek): bütün binekler; sahip olunanlarda "Bin / İn" ve "Yuvaya Koy".
// Bineğe sahip olmak için mührü (kutulardan ve etkinlik ödüllerinden çıkar) çantada "Bineği Öğren" denir.
// Yuvaya konan binek skill gibi basılarak binilir, aynı tuşla inilir (HudScreen → "binek:<kod>").

using System;
using Godot;
using Mmo.Net.Proto;

public partial class MountWindow : GameWindow
{
    /// "Yuvaya Koy": yetenek yuvası düzenleyicisini açar.
    public Action OnPlaceInBar;

    VBoxContainer _list;
    Label _info;

    public MountWindow() : base("Binekler", new Vector2(1200, 860))
    {
        _info = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _list = Scroll(Body);
        Client.OnMountState += _ => Refresh();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_list);
        var st = Client.Mounts;
        int owned = 0;
        foreach (var m in GameDB.AllMounts)
        {
            bool have = st != null && st.Owned.Contains(m.Id);
            bool riding = have && st.Active == m.Id;
            if (have) owned++;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            _list.AddChild(row);
            row.AddChild(new MountBadge { Color = GameDB.ParseColor(m.Color, HudArt.Gold), Owned = have, Riding = riding });

            var text = new RichTextLabel
            {
                BbcodeEnabled = true, FitContent = true, ScrollActive = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            };
            text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
            string name = have ? $"[color=#ffe3a0]{m.Name}[/color]" : $"[color=#8a8d96]{m.Name}[/color]";
            string status = riding ? "  [color=#8fe388]· Binildi[/color]" : have ? "" : "  [color=#8a8d96]· Sende yok[/color]";
            string how = have ? "" : $"\n[color=#d9b36a]{GameDB.ItemName(m.ItemId)}: kutulardan ve etkinlik ödüllerinden çıkar.[/color]";
            text.Text = $"{name}{status}  [color=#9fd8ff]Hız ×{m.Speed:0.0#}[/color]\n[color=#a0a4ad]{m.Description}[/color]{how}";
            row.AddChild(text);

            if (have)
            {
                string id = m.Id;
                SmallButton(row, riding ? "İn" : "Bin", () =>
                {
                    Client.ToggleMount(riding ? "" : id);
                    if (!riding) Close();
                }, riding ? UiTheme.Danger : UiTheme.AccentDark);
                SmallButton(row, "Yuvaya Koy", () =>
                {
                    Close();
                    OnPlaceInBar?.Invoke();
                });
            }
        }
        _info.Text = owned > 0
            ? "Bineğe buradan ya da yetenek yuvasından (skill gibi) binersin, aynı tuşla inersin. Saldırınca, skill kullanınca ya da hasar alınca binekten inersin; dövüşten hemen sonra binilmez."
            : "Henüz bineğin yok. Binek mühürleri kutulardan (Gümüş, Altın Kutu) ve etkinlik ödüllerinden çıkar; mührü çantada \"Bineği Öğren\" ile kullanınca binek senin olur.";
    }
}

/// Binek simgesi: renkli küre içinde at başı; sahip olunmayanda soluk ve kilitli.
public partial class MountBadge : Control
{
    public Color Color = HudArt.Gold;
    public bool Owned, Riding;

    public MountBadge()
    {
        CustomMinimumSize = new Vector2(110, 110);
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 4;
        HudArt.Orb(this, c, r, HudArt.Navy, Owned ? HudArt.NavyLight : new Color(0.2f, 0.2f, 0.24f), 8);
        HudArt.Icon(this, "binek", c, r * 1.05f, Owned ? Color : new Color(0.6f, 0.6f, 0.65f, 0.6f), shadow: true, mono: !Owned);
        DrawArc(c, r, 0, Mathf.Tau, 56, Riding ? new Color(0.55f, 0.95f, 0.5f) : new Color(HudArt.Gold, 0.8f), Riding ? 5 : 3, true);
        if (!Owned) HudArt.Icon(this, "kilit", c + new Vector2(r * 0.6f, r * 0.6f), r * 0.5f, new Color(0.95f, 0.88f, 0.7f), shadow: true, mono: true);
    }
}
