// Oyun içi pencerelerin tabanı. Pencereler (Çanta, Karakter, Tüccar, Pazar...) kendi dosyalarında.
// Bütün işlemler sunucuya istek olarak gider; sonuç gelince (envanter/durum güncellemesi) pencere yenilenir.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Ortada açılan, başlıklı ve kapatma butonlu pencere tabanı.
public abstract partial class GameWindow : PanelContainer
{
    protected VBoxContainer Body;
    protected Label TitleLabel;
    protected GameClient Client => NetworkManager.Instance.Client;
    public event Action Closed;

    readonly List<Action> _unsubscribe = new List<Action>();

    /// Ağ olayına abone olur: Listen(c => c.OnX += h, c => c.OnX -= h). Pencere bellekten silinince (QueueFree)
    /// abonelik kendiliğinden bırakılır; böylece GameClient silinmiş pencereyi çağırıp hata vermez.
    protected void Listen(Action<GameClient> add, Action<GameClient> remove)
    {
        var c = Client;
        add(c);
        _unsubscribe.Add(() => remove(c));
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete) return;
        foreach (var u in _unsubscribe) u();
        _unsubscribe.Clear();
    }

    protected GameWindow(string title, Vector2 size)
    {
        CustomMinimumSize = size;
        AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Panel, 24));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        var head = new HBoxContainer();
        v.AddChild(head);
        TitleLabel = UiKit.Label(head, title, UiTheme.FontLarge, UiTheme.Accent);
        TitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var close = UiKit.Button(head, "Kapat", Close, UiTheme.Danger, UiTheme.FontSmall, 70);
        close.CustomMinimumSize = new Vector2(150, 70);
        Body = new VBoxContainer();
        Body.AddThemeConstantOverride("separation", 12);
        Body.SizeFlagsVertical = SizeFlags.ExpandFill;
        v.AddChild(Body);
        Visible = false;
    }

    public void Open()
    {
        Visible = true;
        MoveToFront();
        Refresh();
    }

    public void Close()
    {
        if (!Visible || !CanClose()) return;
        Visible = false;
        Closed?.Invoke();
    }

    public abstract void Refresh();

    /// false dönerse pencere kapanmaz (ör. Demirci'de yükseltme animasyonu sürerken).
    protected virtual bool CanClose() => true;

    /// Kaydırılabilir liste alanı.
    protected VBoxContainer Scroll(Control parent, float minHeight = 0)
    {
        var sc = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, minHeight),
        };
        parent.AddChild(sc);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 8);
        sc.AddChild(list);
        return list;
    }

    protected static void ClearChildren(Node n)
    {
        foreach (var c in n.GetChildren()) c.QueueFree();
    }

    /// Bir satır: solda renkli eşya adı ve açıklama, sağda butonlar.
    protected HBoxContainer Row(Control list, string itemId, int count, string extra, int plus = 0)
    {
        var row = new HBoxContainer();
        list.AddChild(row);
        var it = GameDB.Item(itemId);
        var icon = GameDB.ItemIcon(itemId);
        if (icon != null)
        {
            var box = new Panel { CustomMinimumSize = new Vector2(84, 84), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            var frame = it != null && it.Unique ? GameDB.UniqueColor : it != null && it.Rare ? GameDB.RareColor : new Color(0.42f, 0.4f, 0.46f);
            var sb = new StyleBoxFlat { BgColor = new Color(0.09f, 0.085f, 0.11f), BorderColor = frame };
            sb.SetBorderWidthAll(it != null && (it.Rare || it.Unique) ? 3 : 2);
            sb.SetCornerRadiusAll(6);
            box.AddThemeStyleboxOverride("panel", sb);
            box.AddChild(UiKit.Fill(new TextureRect
            {
                Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            }));
            if (it != null && it.Classes.Count > 0 && it.Classes.Count < 4)
                box.AddChild(UiKit.Fill(new SinifKosesi { Item = it }));
            row.AddChild(box);
        }
        var name = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off,
        };
        name.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        name.Text = GameDB.ColoredName(itemId, plus) +
                    (count > 1 ? $" x{count}" : "") + (extra != "" ? $"\n[color=#a0a4ad]{extra}[/color]" : "");
        row.AddChild(name);
        return row;
    }

    protected static Button SmallButton(Node parent, string text, Action onClick, Color? color = null)
    {
        var b = UiKit.Button(parent, text, onClick, color, UiTheme.FontSmall, 70);
        b.CustomMinimumSize = new Vector2(150, 70);
        return b;
    }

    protected static string Gold(long g) => g.ToString("N0", new System.Globalization.CultureInfo("tr-TR")) + " Gold";

    protected void Fail(ResultCode code, string message)
    {
        GameUI.Instance?.Toast(string.IsNullOrEmpty(message) ? GameTexts.Error(code) : message);
    }
}
