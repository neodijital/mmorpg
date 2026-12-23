// Binek penceresi (Menü → Binek): bütün binekler ve yardımcılar (peri); sahip olunanlarda "Bin / İn" ya da
// "Çağır / Gönder" ve "Yuvaya Koy".
// Bineğe sahip olmak için mührü (kutulardan ve etkinlik ödüllerinden çıkar) çantada "Bineği Öğren" denir.
// İlk giriş ödülü bir kez kısa binek ve peri denemesi verir: süreli olanların kartına dokununca son aktif tarih ve saat yazar.
// Yuvaya konan binek/yardımcı skill gibi basılarak kullanılır (HudScreen → "binek:<kod>", "yardimci:<kod>").

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class MountWindow : GameWindow
{
    /// "Yuvaya Koy": yetenek yuvası düzenleyicisini açar.
    public Action OnPlaceInBar;

    VBoxContainer _list;
    Label _info;
    /// Kartına dokunulup son aktif tarihi açılanlar ("binek:at", "yardimci:peri").
    readonly HashSet<string> _open = new HashSet<string>();

    public MountWindow() : base("Binekler ve Yardımcılar", new Vector2(1200, 900))
    {
        _info = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _list = Scroll(Body);
        Action<MountState> h = _ => Refresh();
        Listen(c => c.OnMountState += h, c => c.OnMountState -= h);
    }

    /// Kartı açılıp kapanan süreli satırları dışarıdan da göstermek için (deneme/ekran görüntüsü).
    public void ShowUntil(string kind, string id)
    {
        _open.Add(kind + ":" + id);
        Refresh();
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
            string id = m.Id;
            Row("binek", m.Id, m.Name, m.Color, HudArt.BinekIkonu(m), have, riding, riding ? "Binildi" : "",
                $"[color=#9fd8ff]Hız ×{m.Speed:0.0#}[/color]", m.Description,
                have ? "" : $"{GameDB.ItemName(m.ItemId)}: kutulardan ve etkinlik ödüllerinden çıkar. Yakında mağazada.",
                riding ? "İn" : "Bin", () =>
                {
                    Client.ToggleMount(riding ? "" : id);
                    if (!riding) Close();
                });
        }
        bool anyComp = false;
        foreach (var c in GameDB.AllCompanions)
        {
            if (!anyComp)
            {
                anyComp = true;
                var h = UiKit.Label(_list, "Yardımcılar", UiTheme.FontNormal, UiTheme.Accent);
                h.CustomMinimumSize = new Vector2(0, 70);
                h.VerticalAlignment = VerticalAlignment.Bottom;
            }
            bool have = st != null && st.Companions.Contains(c.Id);
            bool with = have && st.Companion == c.Id;
            if (have) owned++;
            string id = c.Id;
            Row("yardimci", c.Id, c.Name, c.Color, "peri", have, with, with ? "Yanında" : "",
                $"[color=#9fd8ff]Sandık toplar · {c.PickupRange:0} m[/color]", c.Description,
                have ? "" : "İlk giriş ödülünde (Kâhya) bir kez denenir. Yakında mağazada.",
                with ? "Gönder" : "Çağır", () => Client.ToggleCompanion(with ? "" : id));
        }
        _info.Text = owned > 0
            ? "Bineğe ve periye buradan ya da yetenek yuvasından (skill gibi) basarak binersin / çağırırsın. Peri yanındayken sandıklarını kendisi toplar. Süreli olanların kartına dokun: son aktif tarih ve saat yazar."
            : "Henüz bineğin yok. Binek mühürleri kutulardan (Gümüş, Altın Kutu) ve etkinlik ödüllerinden çıkar; Kâhya'nın ilk giriş ödülünde binek ve peri bir kez denenir.";
    }

    void Row(string kind, string id, string name, string color, string icon, bool have, bool active, string status,
        string stat, string desc, string how, string actText, Action act)
    {
        var until = have ? GameDB.TimedUntil(Client.Mounts, kind, id) : null;
        string key = kind + ":" + id;
        bool open = _open.Contains(key);

        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(open ? new Color(0.2f, 0.22f, 0.3f, 0.9f) : new Color(0, 0, 0, 0), 8);
        sb.SetCornerRadiusAll(10);
        card.AddThemeStyleboxOverride("panel", sb);
        _list.AddChild(card);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        row.AddThemeConstantOverride("separation", 16);
        card.AddChild(row);
        row.AddChild(new MountBadge { Color = GameDB.ParseColor(color, HudArt.Gold), Owned = have, Riding = active, Icon = icon, Timed = until != null });

        var text = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        string n = have ? $"[color=#ffe3a0]{name}[/color]" : $"[color=#8a8d96]{name}[/color]";
        string stt = status != "" ? $"  [color=#8fe388]· {status}[/color]" : have ? "" : "  [color=#8a8d96]· Sende yok[/color]";
        string timed = until == null ? "" : open
            ? $"\n[color=#ffd27a]Son aktif: {GameDB.UntilText(until.Value)}[/color]"
            : "  [color=#ffd27a]· Süreli (dokun)[/color]";
        string h = how == "" ? "" : $"\n[color=#d9b36a]{how}[/color]";
        text.Text = $"{n}{stt}  {stat}{timed}\n[color=#a0a4ad]{desc}[/color]{h}";
        row.AddChild(text);

        // Karta dokununca son aktif tarih/saat açılır, tekrar dokununca kapanır (kaydırma sayılmaz).
        Vector2 down = Vector2.Zero;
        card.GuiInput += e =>
        {
            if (e is not InputEventMouseButton mb || mb.ButtonIndex != MouseButton.Left) return;
            if (mb.Pressed) { down = mb.Position; return; }
            if (until == null || mb.Position.DistanceTo(down) > 24) return;
            if (!_open.Remove(key)) _open.Add(key);
            Refresh();
        };

        if (have)
        {
            SmallButton(row, actText, act, active ? UiTheme.Danger : UiTheme.AccentDark);
            SmallButton(row, "Yuvaya Koy", () =>
            {
                Close();
                OnPlaceInBar?.Invoke();
            });
        }
    }
}

/// Binek simgesi: renkli küre içinde at başı; sahip olunmayanda soluk ve kilitli.
public partial class MountBadge : Control
{
    public Color Color = HudArt.Gold;
    public bool Owned, Riding, Timed;
    public string Icon = "binek";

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
        HudArt.Icon(this, Icon, c, r * 1.05f, Owned ? Color : new Color(0.6f, 0.6f, 0.65f, 0.6f), shadow: true, mono: !Owned);
        DrawArc(c, r, 0, Mathf.Tau, 56, Riding ? new Color(0.55f, 0.95f, 0.5f) : new Color(HudArt.Gold, 0.8f), Riding ? 5 : 3, true);
        // Süreli (günlük ödülden): sağ üstte küçük kum saati rozeti.
        if (Owned && Timed)
        {
            var b = c + new Vector2(r * 0.62f, -r * 0.62f);
            DrawCircle(b, r * 0.3f, new Color(0.35f, 0.24f, 0.05f));
            DrawArc(b, r * 0.3f, 0, Mathf.Tau, 24, HudArt.Gold, 2, true);
            var g = new Color(1f, 0.85f, 0.45f);
            float q = r * 0.15f;
            DrawColoredPolygon(new[] { b + new Vector2(-q, -q * 1.2f), b + new Vector2(q, -q * 1.2f), b }, g);
            DrawColoredPolygon(new[] { b + new Vector2(-q, q * 1.2f), b + new Vector2(q, q * 1.2f), b }, g);
        }
        if (!Owned) HudArt.Icon(this, "kilit", c + new Vector2(r * 0.6f, r * 0.6f), r * 0.5f, new Color(0.95f, 0.88f, 0.7f), shadow: true, mono: true);
    }
}
