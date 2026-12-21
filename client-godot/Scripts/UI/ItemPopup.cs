using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Bir eşyaya dokununca açılan detay kutusu ve işlem butonları.
public partial class ItemPopup : PanelContainer
{
    RichTextLabel _text;
    TextureRect _icon;
    HBoxContainer _buttons;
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
        AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.PanelLight, 24));
        var v = new VBoxContainer();
        AddChild(v);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 16);
        v.AddChild(top);
        _icon = new TextureRect
        {
            CustomMinimumSize = new Vector2(128, 128), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        top.AddChild(_icon);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(720, 0) };
        _text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _text.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontNormal);
        top.AddChild(_text);
        BuildCountBox(v);
        _buttons = new HBoxContainer();
        _buttons.AddThemeConstantOverride("separation", 10);
        v.AddChild(_buttons);
        Visible = false;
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

    /// footer: kartın altına eklenecek satır (ör. dükkânda fiyat). Verilmezse tüccara satış fiyatı yazılır.
    public void Show(string itemId, int count, IEnumerable<(string, Action)> actions, int plus = 0, string footer = null, bool compare = true, int wear = 0)
    {
        var it = GameDB.Item(itemId);
        string wearLine = GameDB.WearLine(wear);
        _icon.Texture = GameDB.ItemIcon(itemId);
        _icon.Visible = _icon.Texture != null;
        string cmp = compare ? GameDB.CompareEquipped(it, plus) : "";
        footer ??= it != null && it.SellPrice > 0 ? $"[color=#a0a4ad]Tüccara satış: {GameDB.SellPrice(it, plus)} Gold[/color]" : "";
        _text.Text = $"[b]{GameDB.ColoredName(itemId, plus)}[/b]" +
                     (count > 1 ? $"  x{count}" : "") + "\n" + GameDB.Describe(it, plus) +
                     (wearLine != "" ? "\n" + wearLine : "") + (cmp != "" ? "\n" + cmp : "") + (footer != "" ? "\n" + footer : "");
        foreach (var c in _buttons.GetChildren()) { _buttons.RemoveChild(c); c.QueueFree(); }
        _countBox.Visible = false;
        _buyBtn = null;
        foreach (var (label, act) in actions)
        {
            var a = act;
            var b = UiKit.Button(_buttons, label, () => { Visible = false; a(); }, null, UiTheme.FontSmall, 76);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        var close = UiKit.Button(_buttons, "Vazgeç", () => Visible = false, UiTheme.Danger, UiTheme.FontSmall, 76);
        close.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = true;
        MoveToFront();
        ResetSize();
    }
}
