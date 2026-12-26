// Binek penceresi (Menü → Binek): sağda seçilen bineğe binmiş kendi karakterin (3B, parmakla çevrilir), solda bütün binekler ve yardımcılar (peri); sahip olunanlarda "Bin / İn" ya da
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
    /// "Mağazada": mağazayı o ürün seçili açar ("binek:at").
    public Action<string> OnStore;

    VBoxContainer _list;
    Label _info;
    /// Kartına dokunulup son aktif tarihi açılanlar ("binek:at", "yardimci:peri").
    readonly HashSet<string> _open = new HashSet<string>();

    string _secili = "";      // vitrindeki ("binek:at", "yardimci:peri")
    string _vitrindeki = "";
    Control _sahne;
    Label _vitrinAd, _vitrinBilgi;
    KarakterVitrin _vitrin;
    CompanionView _peri;

    public MountWindow() : base("Binekler ve Yardımcılar", new Vector2(1760, 900))
    {
        _info = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var iki = UiKit.Add(Body, new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill });
        iki.AddThemeConstantOverride("separation", 20);
        var sol = UiKit.Add(iki, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _list = Scroll(sol);
        var sag = UiKit.Add(iki, new PanelContainer { CustomMinimumSize = new Vector2(680, 0) });
        var sb = UiTheme.Box(new Color(0, 0, 0, 0.28f), 12);
        sb.SetCornerRadiusAll(14);
        sag.AddThemeStyleboxOverride("panel", sb);
        var sv = UiKit.Add(sag, new VBoxContainer());
        sv.AddThemeConstantOverride("separation", 0);
        _sahne = UiKit.Add(sv, new Control { SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore });
        _vitrinAd = UiKit.Baslik(UiKit.Label(sv, "", UiTheme.FontLarge, HudArt.Gold, HorizontalAlignment.Center));
        _vitrinBilgi = UiKit.Label(sv, "", UiTheme.FontSmall, new Color(0.62f, 0.85f, 1f), HorizontalAlignment.Center);
        VisibilityChanged += () => { if (!Visible) VitriniKaldir(); };
        Action<MountState> h = _ => Yenile();
        Listen(c => c.OnMountState += h, c => c.OnMountState -= h);
    }

    /// 3B sahne yalnız pencere açıkken durur.
    void VitriniKaldir()
    {
        _vitrin?.QueueFree();
        _vitrin = null;
        _peri = null;
        _vitrindeki = "";
    }

    /// Seçilen bineğe binmiş ya da perisi yanında kendi karakterin.
    void VitrinYenile()
    {
        var c = Client.World?.Character;
        if (c == null || _secili == "" || _vitrindeki == _secili) return;
        _vitrindeki = _secili;
        int b = _secili.IndexOf(':');
        var (tur, id) = (_secili[..b], _secili[(b + 1)..]);
        if (_vitrin == null)
        {
            _vitrin = new KarakterVitrin();
            _sahne.AddChild(UiKit.Fill(_vitrin));
            _vitrin.Goster(c.Class, c.Faction, Client.Inventory?.Equipped);
        }
        var m = tur == "binek" ? GameDB.Mount(id) : null;
        _vitrin.Duzelt(m != null ? -55 : 0);   // binek yandan, omuzdaki peri önden görünür
        _vitrin.Karakter.SetMount(m?.Model);
        _vitrin.Kadraj(m != null ? 8.2f : 5.3f, m != null ? 1.45f : 1.08f);
        var onceki = _peri;
        _peri = CompanionView.Sync(_vitrin.Karakter, _peri, tur == "yardimci" ? id : null, _vitrin.Karakter, () => 0f);
        if (_peri != null && _peri != onceki) _peri.Vitrinde();
        (_vitrinAd.Text, _vitrinBilgi.Text) = m != null ? (m.Name, $"Yürüme hızının {m.Speed:0.0#} katı".Replace('.', ',')) : (_peri != null ? (_adlar.GetValueOrDefault(_secili, ""), "Sandıklarını senin yerine toplar") : ("", ""));
    }

    readonly Dictionary<string, string> _adlar = new();

    /// Kartı açılıp kapanan süreli satırları dışarıdan da göstermek için (deneme/ekran görüntüsü).
    public void ShowUntil(string kind, string id)
    {
        _open.Add(kind + ":" + id);
        Refresh();
    }

    /// Oto-test: karta dokunulmuş gibi seçer ("binek:ayi").
    public void DevSec(string key) { _secili = key; Refresh(); }

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_list);
        MagazaWindow.DurumSor(() => { if (IsInstanceValid(this)) Yenile(); });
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
                have ? "" : $"{GameDB.ItemName(m.ItemId)}: kutulardan ve etkinlik ödüllerinden çıkar.",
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
                have ? "" : "İlk giriş ödülünde (Kâhya) bir kez denenir.",
                with ? "Gönder" : "Çağır", () => Client.ToggleCompanion(with ? "" : id));
        }
        _info.Text = owned > 0
            ? "Karta dokun: sağda gör. Buradan ya da yetenek yuvasından binersin, periyi çağırırsın."
            : "Henüz bineğin yok. Binek mühürleri kutulardan (Gümüş, Altın Kutu) ve etkinlik ödüllerinden çıkar; Kâhya'nın ilk giriş ödülünde binek ve peri bir kez denenir.";
        VitrinYenile();
    }

    void Row(string kind, string id, string name, string color, string icon, bool have, bool active, string status,
        string stat, string desc, string how, string actText, Action act)
    {
        var until = have ? GameDB.TimedUntil(Client.Mounts, kind, id) : null;
        string key = kind + ":" + id;
        bool open = _open.Contains(key);
        _adlar[key] = name;
        if (_secili == "" || (active && kind == "binek" && _vitrindeki == "")) _secili = key;

        var card = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(_secili == key ? new Color(0.2f, 0.22f, 0.3f, 0.9f) : new Color(0.12f, 0.14f, 0.2f, 0.7f), 12);
        sb.SetCornerRadiusAll(10);
        sb.SetBorderWidthAll(2);
        sb.BorderColor = _secili == key ? new Color(HudArt.Gold, 0.9f) : new Color(1, 1, 1, 0.06f);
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
            if (mb.Position.DistanceTo(down) > 24) return;
            _secili = key;
            if (until != null && !_open.Remove(key)) _open.Add(key);
            Refresh();
        };

        if (!have && MagazaWindow.Satiliyor(kind, id))
            SmallButton(row, "Mağazada", () => OnStore?.Invoke(key), UiTheme.AccentDark).SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (have)
        {
            var dugmeler = UiKit.Add(row, new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter });
            SmallButton(dugmeler, actText, act, active ? UiTheme.Danger : UiTheme.AccentDark);
            SmallButton(dugmeler, "Yuvaya Koy", () =>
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
        HudArt.Orb(this, c, r, HudArt.Navy, Owned ? HudArt.NavyLight : new Color(0.2f, 0.2f, 0.24f));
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
