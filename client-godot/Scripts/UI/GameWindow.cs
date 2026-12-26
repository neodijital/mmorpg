// Oyun içi pencerelerin tabanı. Pencereler (Çanta, Karakter, Tüccar, Pazar...) kendi dosyalarında.
// Bütün işlemler sunucuya istek olarak gider; sonuç gelince (envanter/durum güncellemesi) pencere yenilenir.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Pencerenin sağ üstündeki yuvarlak kapatma düğmesi (dokunma alanı 84×76).
public partial class KapatDugmesi : Button
{
    public KapatDugmesi(Action kapat)
    {
        CustomMinimumSize = new Vector2(84, 76);
        FocusMode = FocusModeEnum.None;
        Flat = true;
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" }) AddThemeStyleboxOverride(s, new StyleBoxEmpty());
        Pressed += UiKit.Tik;
        Pressed += kapat;
    }

    public KapatDugmesi() : this(null) { }

    protected static readonly Color SimgeRenk = new Color(1f, 0.93f, 0.8f);
    protected virtual Color Koyu => new Color(0.28f, 0.05f, 0.05f);
    protected virtual Color Acik => new Color(0.72f, 0.2f, 0.17f);

    public override void _Draw()
    {
        var c = Size / 2;
        float r = 32;
        bool bas = GetDrawMode() == DrawMode.Pressed;
        DrawCircle(c + new Vector2(0, 3), r + 1, new Color(0, 0, 0, 0.4f));
        HudArt.Orb(this, c, r, Koyu, bas ? Acik.Darkened(0.4f) : Acik);
        HudArt.GoldRing(this, c, r + 2);
        Simge(c);
    }

    protected virtual void Simge(Vector2 c)
    {
        foreach (int y in new[] { 1, -1 })
            DrawLine(c + new Vector2(-10, -10 * y), c + new Vector2(10, 10 * y), SimgeRenk, 5.5f, true);
    }
}

/// Pencereyi küçülten yuvarlak tire düğmesi (çarpının yanında durur).
public partial class KucultDugmesi : KapatDugmesi
{
    public KucultDugmesi(Action kucult) : base(kucult) { }

    public KucultDugmesi() : this(null) { }

    protected override Color Koyu => new Color(0.09f, 0.1f, 0.13f);
    protected override Color Acik => new Color(0.36f, 0.39f, 0.47f);

    protected override void Simge(Vector2 c) => DrawLine(c + new Vector2(-12, 0), c + new Vector2(12, 0), SimgeRenk, 5.5f, true);
}

/// Ortada açılan, başlıklı ve kapatma butonlu pencere tabanı.
public abstract partial class GameWindow : PanelContainer
{
    protected VBoxContainer Body;
    protected Label TitleLabel;
    protected GameClient Client => NetworkManager.Instance.Client;
    public event Action Closed;
    /// Pencere öne geldi (HudScreen arkasını karartır).
    public event Action Acildi;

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
        BekleyeniBirak();
        foreach (var u in _unsubscribe) u();
        _unsubscribe.Clear();
    }

    protected GameWindow(string title, Vector2 size)
    {
        CustomMinimumSize = size;
        AddThemeStyleboxOverride("panel", UiDoku.Pencere(28));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        var head = new HBoxContainer();
        v.AddChild(head);
        head.AddThemeConstantOverride("separation", 14);
        head.AddChild(_susleme = new TextureRect { Texture = UiDoku.Resim("elmas"), StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore });
        TitleLabel = UiKit.Baslik(UiKit.Label(head, title, UiTheme.FontLarge + 2, HudArt.Gold));
        TitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        TitleLabel.VerticalAlignment = VerticalAlignment.Center;
        TitleLabel.SizeFlagsVertical = SizeFlags.Fill;
        head.AddChild(new KapatDugmesi(Close));
        v.AddChild(new TextureRect
        {
            Texture = UiDoku.Resim("ayrac"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            CustomMinimumSize = new Vector2(0, 12), MouseFilter = MouseFilterEnum.Ignore,
        });
        Body = new VBoxContainer();
        Body.AddThemeConstantOverride("separation", 12);
        Body.SizeFlagsVertical = SizeFlags.ExpandFill;
        v.AddChild(Body);
        Visible = false;
    }

    readonly TextureRect _susleme;
    KisiResmi _kisi;

    /// Başlığın solunda konuşulan kişinin yüzü (Arayuz/kisiler/<ad>.png). Resmi yoksa başlık süsü kalır.
    protected void Kisi(string ad)
    {
        var resim = KisiResmi.Bul(ad);
        _susleme.Visible = resim == null;
        if (_kisi == null && resim != null)
        {
            _susleme.GetParent().AddChild(_kisi = new KisiResmi());
            _susleme.GetParent().MoveChild(_kisi, 0);
        }
        if (_kisi == null) return;
        _kisi.Visible = resim != null;
        _kisi.Resim = resim;
    }

    public void Open()
    {
        bool yeni = !Visible;
        if (yeni) Ses.Cal("ac", -4);
        Visible = true;
        MoveToFront();
        Acildi?.Invoke();
        Refresh();
        if (yeni) Belir();
    }

    Tween _belir;

    /// Pencere açılırken kısa belirme (0,12 sn): biraz küçükten büyür. Dokunma hemen çalışır.
    void Belir()
    {
        _belir?.Kill();
        PivotOffsetRatio = new Vector2(0.5f, 0.5f);
        // Ekrandan geniş pencere (çentikli dar ekran) sığacak kadar küçülür. Boy sayılmaz: yazılar yerleşene kadar yanlıştır.
        float olcek = Mathf.Min(1, ((GetParentControl()?.Size.X ?? 1920) - 16) / GetCombinedMinimumSize().X);
        Scale = Vector2.One * (0.96f * olcek);
        Modulate = new Color(1, 1, 1, 0.2f);
        _belir = CreateTween().SetParallel();
        _belir.TweenProperty(this, "scale", Vector2.One * olcek, 0.12).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _belir.TweenProperty(this, "modulate:a", 1f, 0.12);
    }

    public void Close()
    {
        if (!Visible || !CanClose()) return;
        Visible = false;
        Ses.Cal("kapat", -6);
        Closed?.Invoke();
    }

    public abstract void Refresh();

    bool _yenileBekliyor;

    /// Sunucudan haber gelince Refresh yerine bu çağrılır. Refresh çoğu pencerede düğmeleri silip baştan kurar; av sırasında
    /// (çanta, görev sayacı) sık gelir. Parmak pencerenin üstündeyken yenileme parmak kalkana kadar bekler, basılan düğme çalışır.
    public void Yenile()
    {
        if (!Visible || _yenileBekliyor) return;
        if (!ParmakUstunde()) { Refresh(); return; }
        _yenileBekliyor = true;
        GetTree().ProcessFrame += ParmagiBekle;
    }

    bool ParmakUstunde() => IsInsideTree() && Input.IsMouseButtonPressed(MouseButton.Left) && GetGlobalRect().HasPoint(GetGlobalMousePosition());

    void ParmagiBekle()
    {
        if (Visible && ParmakUstunde()) return;
        BekleyeniBirak();
        Refresh();
    }

    void BekleyeniBirak()
    {
        if (!_yenileBekliyor) return;
        _yenileBekliyor = false;
        ((SceneTree)Engine.GetMainLoop()).ProcessFrame -= ParmagiBekle;
    }

    /// false dönerse pencere kapanmaz (ör. Demirci'de yükseltme animasyonu sürerken).
    protected virtual bool CanClose() => true;

    // Confirm düğmesinin beklediği ikinci dokunuş ("": yok).
    protected string _armed = "";
    double _armedUntil;

    /// İki dokunuşla çalışan düğme: ilk dokunuşta yazısı "Emin misin?" olur, 4 sn içinde ikinci dokunuş işi yapar.
    protected Button Confirm(Node parent, string key, string text, Action act, Color color, float w = 200)
    {
        bool armed = _armed == key;
        var b = UiKit.Button(parent, armed ? "Emin misin?" : text, () =>
        {
            if (_armed == key)
            {
                _armed = "";
                act();
            }
            else
            {
                _armed = key;
                _armedUntil = Time.GetTicksMsec() / 1000.0 + 4;
            }
            Refresh();
        }, armed ? UiTheme.Danger : color, UiTheme.FontSmall, 70);
        b.CustomMinimumSize = new Vector2(w, 70);
        return b;
    }

    /// Confirm'in süresi dolunca düğmeyi eski yazısına döndürür (pencerenin _Process'inden).
    protected void TickConfirm()
    {
        if (_armed == "" || Time.GetTicksMsec() / 1000.0 <= _armedUntil) return;
        _armed = "";
        Refresh();
    }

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
    protected HBoxContainer Row(Control list, string itemId, int count, string extra, int plus = 0, bool iyi = false)
    {
        var row = new HBoxContainer();
        list.AddChild(row);
        if (GameDB.ItemIcon(itemId) != null)
            row.AddChild(new EsyaResmi { ItemId = itemId, DahaIyi = iyi, CustomMinimumSize = new Vector2(84, 84), SizeFlagsVertical = SizeFlags.ShrinkCenter });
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

    protected static string Gold(long g) => UiKit.Sayi(g) + " Gold";

    protected void Fail(ResultCode code, string message)
    {
        GameUI.Instance?.Toast(string.IsNullOrEmpty(message) ? GameTexts.Error(code) : message);
    }
}

/// Pencere başlığındaki yuvarlak kişi resmi; çerçevenin sol üst köşesinden taşar.
public partial class KisiResmi : Control
{
    Texture2D _resim;
    public Texture2D Resim { set { if (_resim == value) return; _resim = value; QueueRedraw(); } }

    public KisiResmi()
    {
        CustomMinimumSize = new Vector2(118, 0);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public static Texture2D Bul(string ad)
    {
        string yol = $"res://Arayuz/kisiler/{ad}.png";
        return !string.IsNullOrEmpty(ad) && ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
    }

    public override void _Draw()
    {
        if (_resim == null) return;
        const float r = 66;
        var c = new Vector2(r - 22, Size.Y / 2 - 6);
        DrawCircle(c + new Vector2(0, 5), r + 3, new Color(0, 0, 0, 0.5f));
        HudArt.Orb(this, c, r * 0.96f, new Color(0.1f, 0.08f, 0.08f), new Color(0.36f, 0.27f, 0.2f));
        HudArt.DaireResim(this, _resim, c, r * 0.96f);
        HudArt.GoldRing(this, c, r + 2, kalin: true);
    }
}
