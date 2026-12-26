using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Bir eşyaya dokununca açılan detay kutusu ve işlem butonları.
public partial class ItemPopup : PanelContainer
{
    RichTextLabel _text;
    EsyaResmi _icon;
    HBoxContainer _buttons;
    Button _kilit;   // sağ üstte "Kilitle" / "Kilidi Aç" (Kilit)
    Action _kilitle;
    // Sağdaki "Takılı olan" bölümü: takılmamış, yerine eşya takılı bir eşyada açılır.
    PanelContainer _kiyas;
    EsyaResmi _kiyasResim;
    RichTextLabel _kiyasAd, _kiyasTablo;
    // Adet seçimi (ShowCount): yığılan eşyayı tüccardan alırken.
    VBoxContainer _countBox;
    LineEdit _countEdit;
    RichTextLabel _total;
    Button _buyBtn;
    int _count, _countMax;
    long _unit, _have;
    string _currency;
    Action<int> _onBuy;

    public ItemPopup()
    {
        CustomMinimumSize = new Vector2(900, 0);
        AddThemeStyleboxOverride("panel", UiDoku.Kart(26));
        var v = new VBoxContainer();
        AddChild(v);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 16);
        v.AddChild(top);
        _icon = new EsyaResmi { CustomMinimumSize = new Vector2(128, 128), SizeFlagsVertical = SizeFlags.ShrinkBegin };
        top.AddChild(_icon);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(720, 0) };
        _text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _text.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontNormal);
        top.AddChild(_text);
        KiyasKur(top);
        _kilit = UiKit.Button(top, "", () => _kilitle?.Invoke(), UiTheme.Dark, UiTheme.FontSmall - 2, 64);
        _kilit.CustomMinimumSize = new Vector2(150, 64);
        _kilit.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _kilit.Visible = false;
        BuildCountBox(v);
        _buttons = new HBoxContainer();
        _buttons.AddThemeConstantOverride("separation", 10);
        v.AddChild(_buttons);
        Visible = false;
    }

    /// Kartın üstünde eşyanın derecesinin rengi: nadir eşya açılınca hemen belli olsun.
    public override void _Draw()
    {
        var it = GameDB.Item(_icon.ItemId);
        if (it == null) return;
        var stil = KutuZemini.Of(it);
        if (stil == KutuZemini.Normal) return;
        var (sol, sag) = (new Color(stil.Cizgi, 0.3f), new Color(stil.Cizgi, 0));
        const float k = 8;
        float h = Mathf.Min(Size.Y - 2 * k, 190), en = Size.X - 2 * k;
        DrawPolygon(new[] { new Vector2(k, k), new Vector2(k + en, k), new Vector2(k + en, k + h), new Vector2(k, k + h) }, new[] { sol, new Color(stil.Cizgi, 0.1f), sag, sag });
        DrawRect(new Rect2(k, k, en, 4), new Color(stil.Cizgi, 0.8f));
    }

    /// Kartın dışına dokununca kapanır; dokunuş altındakine de gider (başka eşyaya dokununca onun kartı açılır).
    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb && IsVisibleInTree() && !_countBox.Visible &&
            !GetGlobalRect().HasPoint(mb.GlobalPosition)) Visible = false;
    }

    void KiyasKur(HBoxContainer top)
    {
        _kiyas = new PanelContainer { Visible = false, SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
        var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.30f), BorderColor = new Color(UiTheme.Accent, 0.35f) };
        sb.SetCornerRadiusAll(UiTheme.Radius);
        sb.SetBorderWidthAll(2);
        sb.SetContentMarginAll(16);
        _kiyas.AddThemeStyleboxOverride("panel", sb);
        top.AddChild(_kiyas);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        _kiyas.AddChild(v);
        var bas = new HBoxContainer();
        bas.AddThemeConstantOverride("separation", 12);
        v.AddChild(bas);
        _kiyasResim = new EsyaResmi { CustomMinimumSize = new Vector2(76, 76), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        bas.AddChild(_kiyasResim);
        _kiyasAd = Yazi(bas, 330);
        _kiyasAd.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _kiyasTablo = Yazi(v, 418);
    }

    static RichTextLabel Yazi(Container ust, float en)
    {
        var t = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(en, 0) };
        t.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        t.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall);
        ust.AddChild(t);
        return t;
    }

    void BuildCountBox(VBoxContainer v)
    {
        _countBox = new VBoxContainer { Visible = false };
        _countBox.AddThemeConstantOverride("separation", 8);
        v.AddChild(_countBox);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _countBox.AddChild(row);
        var lbl = UiKit.Label(row, "Adet", UiTheme.FontSmall);
        lbl.AutowrapMode = TextServer.AutowrapMode.Off;
        lbl.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        UiKit.Button(row, "−", () => SetCount(_count - 1), UiTheme.Button, UiTheme.FontNormal, 76).CustomMinimumSize = new Vector2(84, 76);
        _countEdit = UiKit.Input(row, "1", 4, false, UiTheme.FontNormal, 76);
        _countEdit.CustomMinimumSize = new Vector2(150, 76);
        _countEdit.Alignment = HorizontalAlignment.Center;
        _countEdit.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _countEdit.TextChanged += t =>
        {
            int.TryParse(t.Trim(), out int n);
            _count = Mathf.Clamp(n, 0, _countMax);
            UpdateTotal();
        };
        _countEdit.FocusExited += () => SetCount(_count);
        UiKit.Button(row, "+", () => SetCount(_count + 1), UiTheme.Button, UiTheme.FontNormal, 76).CustomMinimumSize = new Vector2(84, 76);
        foreach (int q in new[] { 10, 50, 100 })
        {
            int qq = q;
            var b = UiKit.Button(row, q.ToString(), () => SetCount(qq), UiTheme.Button, UiTheme.FontSmall, 76);
            b.CustomMinimumSize = new Vector2(96, 76);
        }
        UiKit.Button(row, "En çok", () => SetCount(MaxAffordable()), UiTheme.Button, UiTheme.FontSmall, 76).CustomMinimumSize = new Vector2(150, 76);
        _total = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(850, 0) };
        _total.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _countBox.AddChild(_total);
    }

    /// Oto-test: adet kutusuna n yaz.
    public void DevSetCount(int n) => SetCount(n);
    /// Oto-test: "N Al" düğmesine bas.
    public void DevPressBuy() => _buyBtn?.EmitSignal(BaseButton.SignalName.Pressed);

    int MaxAffordable() => _unit <= 0 ? _countMax : (int)Math.Clamp(_have / _unit, 1, _countMax);

    void SetCount(int n)
    {
        _count = Mathf.Clamp(n, 1, _countMax);
        _countEdit.Text = _count.ToString();
        UpdateTotal();
    }

    static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");

    void UpdateTotal()
    {
        long total = _unit * _count;
        bool ok = _count >= 1 && total <= _have;
        _total.Text = $"[color=#e0a838]Toplam: {total.ToString("N0", Tr)} {_currency}[/color]" +
                      $"[color=#a0a4ad]  (tanesi {_unit.ToString("N0", Tr)} · elinde {_have.ToString("N0", Tr)})[/color]" +
                      (total > _have ? $"  [color=#ff6b6b]{_currency} yetmiyor[/color]" : "");
        if (_buyBtn != null)
        {
            _buyBtn.Text = _count >= 1 ? $"{_count} Al" : "Al";
            _buyBtn.Disabled = !ok;
        }
    }

    /// Yığılan eşyayı alırken adet sorar: adet kutusu (−/+, 10/50/100, en çok), canlı toplam fiyat ve "N Al".
    /// unit: tanesinin fiyatı, have: elindeki para/puan, currency: "Gold" ya da "puan", max: bir seferde en çok.
    public void ShowCount(string itemId, long unit, long have, string currency, int max, Action<int> buy, string footer = null, int plus = 0)
    {
        Show(itemId, 1, Array.Empty<(string, Action)>(), plus, footer ?? "", false);
        (_unit, _have, _currency, _countMax, _onBuy) = (unit, have, currency, Math.Max(1, max), buy);
        _countBox.Visible = true;
        // "Vazgeç"in önüne "Al" düğmesi.
        _buyBtn = UiKit.Button(_buttons, "Al", () =>
        {
            if (_count < 1) return;
            Visible = false;
            _onBuy?.Invoke(_count);
        }, UiTheme.AccentDark, UiTheme.FontSmall, 76);
        _buyBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _buttons.MoveChild(_buyBtn, 0);
        SetCount(1);
        ResetSize();
    }

    /// Show'dan sonra çağrılır: karta kilit düğmesi koyar (yalnız giyilen türden eşyada).
    public void Kilit(bool kilitli, Action degistir)
    {
        _kilitle = () => { Visible = false; degistir(); };
        _kilit.Text = kilitli ? "Kilidi Aç" : "Kilitle";
        UiKit.SetButtonColor(_kilit, kilitli ? UiTheme.AccentDark : UiTheme.Dark);
        _kilit.Visible = true;
        if (kilitli) _text.Text += "\n[color=#e0a838]Kilitli: satılamaz, silinemez, verilemez, yükseltilemez.[/color]";
        ResetSize();
    }

    /// footer: kartın altına eklenecek satır (ör. dükkânda fiyat). Verilmezse tüccara satış fiyatı yazılır.
    public void Show(string itemId, int count, IEnumerable<(string, Action)> actions, int plus = 0, string footer = null, bool compare = true, int wear = 0)
    {
        var it = GameDB.Item(itemId);
        string wearLine = GameDB.WearLine(wear);
        _icon.ItemId = itemId;
        QueueRedraw();
        _icon.Visible = _icon.HasIcon;
        var (takili, tablo) = compare ? GameDB.Karsilastir(it, plus) : (null, "");
        string cmp = takili == null ? tablo : "";
        _kiyas.Visible = takili != null;
        if (takili != null)
        {
            _kiyasResim.ItemId = takili.ItemId;
            _kiyasResim.Visible = _kiyasResim.HasIcon;
            _kiyasAd.Text = $"[color=#a0a4ad]Takılı olan[/color]\n[b]{GameDB.ColoredName(takili.ItemId, takili.Plus)}[/b]";
            _kiyasTablo.Text = tablo;
        }
        // Yanında karşılaştırma varken açıklama daralır; kart 1600x720 telefonda da ekrana sığar.
        _text.CustomMinimumSize = new Vector2(takili != null ? 620 : 720, 0);
        footer ??= it != null && it.SellPrice > 0 ? $"[color=#a0a4ad]Tüccara satış: {GameDB.SellPrice(it, plus)} Gold[/color]" : "";
        _text.Text = $"[b]{GameDB.ColoredName(itemId, plus)}[/b]" +
                     (count > 1 ? $"  x{count}" : "") + "\n" + GameDB.Describe(it, plus) +
                     (wearLine != "" ? "\n" + wearLine : "") + (cmp != "" ? "\n" + cmp : "") + (footer != "" ? "\n" + footer : "");
        foreach (var c in _buttons.GetChildren()) { _buttons.RemoveChild(c); c.QueueFree(); }
        _countBox.Visible = false;
        _kilit.Visible = false;
        _buyBtn = null;
        bool ilk = true;
        foreach (var (label, act) in actions)
        {
            // İlk iş (Tak, Kullan) altın renkli öne çıkar; silmek kırmızı.
            Color? renk = label == "Sil" ? UiTheme.Danger : ilk ? UiTheme.AccentDark : null;
            ilk = false;
            var a = act;
            var b = UiKit.Button(_buttons, label, () => { Visible = false; a(); }, renk, UiTheme.FontSmall, 76);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        var close = UiKit.Button(_buttons, "Vazgeç", () => Visible = false, null, UiTheme.FontSmall, 76);
        close.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = true;
        MoveToFront();
        ResetSize();
    }
}
