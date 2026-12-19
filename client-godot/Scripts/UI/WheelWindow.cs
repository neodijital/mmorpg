// Şans Çarkı (Menü → Şans Çarkı; Yavuz kararı 19.12.2026). Her yerden açılır, NPC gerekmez.
// Solda çark (dilimler eşit çizilir, şansları sağdaki listede yazar), sağda haklar, çevirme butonu ve ödül listesi.
// Günde 1 bedava çevirme; bitince 1.000.000 Gold'la günde 5 kez (onay sorulur). Sonucu sunucu belirler: cevap gelince
// çark ~4,5 sn dönüp gelen dilimde durur, sonra kazanılan gösterilir. Dilimler ve oranlar server/data/cark.yaml'da.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class WheelWindow : GameWindow
{
    const double SpinSeconds = 4.5;

    WheelCanvas _wheel;
    Label _rights, _result;
    Button _spin;
    VBoxContainer _odds;
    WheelState _st;
    bool _busy;
    double _t, _from, _to;
    WheelSpinResponse _pending;

    public WheelWindow() : base("Şans Çarkı", new Vector2(1640, 960))
    {
        var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 28);
        Body.AddChild(row);

        _wheel = new WheelCanvas { CustomMinimumSize = new Vector2(780, 780), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(_wheel);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 12);
        row.AddChild(right);
        var info = UiKit.Label(right, "Her gün 1 bedava çevirme. Bedava hakkın bitince 1.000.000 Gold'la günde 5 kez daha çevirebilirsin. " +
            "Her sınıfın oyundaki en güçlü silahı yalnız bu çarktan çıkar!", UiTheme.FontSmall - 2, UiTheme.TextDim);
        info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _rights = UiKit.Label(right, "", UiTheme.FontSmall, UiTheme.Text);
        _rights.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _spin = UiKit.Button(right, "Çevir", OnSpinPressed, UiTheme.AccentDark, UiTheme.FontNormal, 90);
        _result = UiKit.Label(right, "", UiTheme.FontSmall, UiTheme.Accent);
        _result.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        UiKit.Label(right, "Ödüller ve şansları", UiTheme.FontSmall, UiTheme.Accent);
        _odds = Scroll(right);
    }

    /// Menüden açılış: önce dilimleri ve hakları ister.
    public async void Request()
    {
        Open();
        try
        {
            var st = await Client.WheelInfoAsync();
            if (!IsInstanceValid(this)) return;
            SetState(st);
        }
        catch (Exception e)
        {
            GameUI.Instance?.Toast(GameTexts.Describe(e), 3);
        }
        Refresh();
    }

    protected override bool CanClose() => !_busy;

    /// Dilimleri ve hakları gösterir (sunucudan gelen WheelState; deneme kodu da kullanır).
    public void SetState(WheelState st)
    {
        _st = st;
        _wheel.SetSlices(st?.Slices);
        FillOdds();
        Refresh();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        if (_st == null)
        {
            _rights.Text = "Yükleniyor...";
            _spin.Disabled = true;
            return;
        }
        var me = Client.Me;
        int level = me?.Level ?? 0;
        long gold = me?.Gold ?? 0;
        var reset = DateTimeOffset.FromUnixTimeMilliseconds(_st.NextResetMs).ToLocalTime();
        _rights.Text = $"Bedava hak: {_st.FreeLeft}/{_st.FreeDaily}   ·   Gold'lu hak: {_st.GoldLeft}/{_st.GoldDaily}\n" +
                       $"Haklar {reset:HH:mm}'de yenilenir.";
        if (!_st.Enabled)
        {
            _spin.Text = "Şans Çarkı şu an kapalı";
            _spin.Disabled = true;
        }
        else if (level < _st.MinLevel)
        {
            _spin.Text = $"{_st.MinLevel}. seviyede açılır";
            _spin.Disabled = true;
        }
        else if (_st.FreeLeft > 0)
        {
            _spin.Text = "Bedava Çevir";
            _spin.Disabled = _busy;
        }
        else if (_st.GoldLeft > 0)
        {
            _spin.Text = $"Çevir ({Gold(_st.GoldCost)})";
            _spin.Disabled = _busy || gold < _st.GoldCost;
        }
        else
        {
            _spin.Text = "Bugünkü hakların bitti";
            _spin.Disabled = true;
        }
    }

    void FillOdds()
    {
        ClearChildren(_odds);
        if (_st == null) return;
        foreach (var s in _st.Slices)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            _odds.AddChild(row);
            var icon = new TextureRect
            {
                CustomMinimumSize = new Vector2(56, 56), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
                Texture = s.Items.Count > 0 ? GameDB.ItemIcon(s.Items[0].ItemId) : null,
            };
            row.AddChild(icon);
            var name = new RichTextLabel
            {
                BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            name.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
            var parts = new List<string>();
            if (s.Gold > 0) parts.Add($"[color=#e0a838]{Gold(s.Gold)}[/color]");
            foreach (var it in s.Items) parts.Add(GameDB.ColoredName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : ""));
            name.Text = string.Join(" ya da ", parts) + (s.Items.Count > 1 ? " [color=#a0a4ad](rastgele)[/color]" : "");
            row.AddChild(name);
            string chance = s.Chance.ToString(s.Chance < 1 ? "0.##" : "0.#", new System.Globalization.CultureInfo("tr-TR"));
            var pct = UiKit.Label(row, $"%{chance}", UiTheme.FontSmall - 2, UiTheme.TextDim, HorizontalAlignment.Right);
            pct.CustomMinimumSize = new Vector2(110, 0);
            pct.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }

    void OnSpinPressed()
    {
        if (_busy || _st == null) return;
        if (_st.FreeLeft > 0)
        {
            Spin(false);
            return;
        }
        GameUI.Instance?.ShowConfirm("Şans Çarkı",
            $"Bedava hakkın bitti. {Gold(_st.GoldCost)} ödeyip çevirmek ister misin?\nBugün kalan Gold'lu hak: {_st.GoldLeft}",
            "Çevir", () => Spin(true));
    }

    async void Spin(bool useGold)
    {
        if (_busy) return;
        _busy = true;
        _result.Text = "";
        Refresh();
        WheelSpinResponse r = null;
        try
        {
            r = await Client.WheelSpinAsync(useGold);
        }
        catch (Exception e)
        {
            GameUI.Instance?.Toast(GameTexts.Describe(e), 3);
        }
        if (!IsInstanceValid(this)) return;
        if (r?.State != null) _st = r.State;
        if (r == null || r.Result != ResultCode.Ok)
        {
            if (r != null) Fail(r.Result, r.Message);
            _busy = false;
            Refresh();
            return;
        }
        StartSpin(r);
    }

    /// Çarkı döndürür; gelen dilimin ortası işaretçinin (üstte) altına gelir, dilim içinde biraz rastgele durur.
    public void StartSpin(WheelSpinResponse r)
    {
        _busy = true;
        _result.Text = "";
        int n = Math.Max(_wheel.Count, 1);
        double step = 360.0 / n;
        double jitter = (GD.Randf() - 0.5) * step * 0.6;
        double target = -(r.Slice + 0.5) * step + jitter;
        double cur = _wheel.Angle;
        double turns = Math.Ceiling((cur - target) / 360.0) + 5;
        _from = cur;
        _to = target + turns * 360.0;
        _t = 0;
        _pending = r;
    }

    public override void _Process(double delta)
    {
        if (_pending == null) return;
        _t += delta;
        double k = Math.Min(_t / SpinSeconds, 1);
        double e = 1 - Math.Pow(1 - k, 4); // yavaşlayarak dur
        _wheel.Angle = (float)(_from + (_to - _from) * e);
        _wheel.QueueRedraw();
        if (k < 1) return;
        var r = _pending;
        _pending = null;
        _wheel.Angle = (float)(_to % 360.0);
        _wheel.Highlight = r.Slice;
        _busy = false;
        var parts = new List<string>();
        if (r.Gold > 0) parts.Add(Gold(r.Gold));
        bool special = false;
        foreach (var it in r.Items)
        {
            var def = GameDB.Item(it.ItemId);
            special |= def != null && (def.Unique || def.Rare);
            parts.Add(GameDB.ItemName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : ""));
        }
        string won = string.Join(", ", parts);
        _result.Text = (special ? "Büyük ödül! " : "Kazandın: ") + won;
        GameUI.Instance?.Toast("Şans Çarkı: " + won, special ? 6 : 3.5);
        Refresh();
    }
}

/// Çarkın kendisi: eşit dilimler, her dilimde eşyanın ikonu (ya da Gold miktarı), üstte işaretçi.
public partial class WheelCanvas : Control
{
    /// Çarkın dönüşü (derece, saat yönünde).
    public float Angle;
    /// Son gelen dilim (vurgulanır); -1 yok.
    public int Highlight = -1;
    readonly List<WheelSlice> _slices = new List<WheelSlice>();

    public int Count => _slices.Count;

    public WheelCanvas() => MouseFilter = MouseFilterEnum.Ignore;

    public void SetSlices(IEnumerable<WheelSlice> slices)
    {
        _slices.Clear();
        if (slices != null) _slices.AddRange(slices);
        Highlight = -1;
        QueueRedraw();
    }

    static bool IsBig(WheelSlice s)
    {
        foreach (var it in s.Items)
        {
            var d = GameDB.Item(it.ItemId);
            if (d != null && d.Unique) return true;
        }
        return false;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 24;
        // Dış çerçeve
        DrawCircle(c, r + 18, new Color(0.35f, 0.25f, 0.08f));
        DrawCircle(c, r + 10, new Color(0.86f, 0.63f, 0.22f));
        int n = _slices.Count;
        if (n == 0)
        {
            DrawCircle(c, r, UiTheme.PanelLight);
            return;
        }
        float step = Mathf.Tau / n;
        float rot = Mathf.DegToRad(Rotation) - Mathf.Pi / 2; // 0. dilim işaretçinin (üstte) sağından başlar
        for (int i = 0; i < n; i++)
        {
            var s = _slices[i];
            float a0 = rot + i * step, a1 = a0 + step;
            Color col = IsBig(s) ? new Color(0.42f, 0.18f, 0.62f) : i % 2 == 0 ? new Color(0.16f, 0.19f, 0.27f) : new Color(0.24f, 0.28f, 0.38f);
            if (i == Highlight) col = col.Lightened(0.3f);
            var pts = new List<Vector2> { c };
            const int seg = 12;
            for (int k = 0; k <= seg; k++)
            {
                float a = a0 + (a1 - a0) * k / seg;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            DrawColoredPolygon(pts.ToArray(), col);
            DrawLine(c, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, new Color(0.86f, 0.63f, 0.22f, 0.7f), 3, true);
        }
        // İkon ve adet, dilimin ortasında (bütün dilimler çizildikten sonra: komşu dilim yazıyı örtmesin)
        for (int i = 0; i < n; i++)
        {
            var s = _slices[i];
            float am = rot + i * step + step / 2;
            var p = c + new Vector2(Mathf.Cos(am), Mathf.Sin(am)) * r * 0.68f;
            float isz = Mathf.Min(r * 0.26f, 96);
            var font = GetThemeDefaultFont();
            if (s.Items.Count > 0)
            {
                var tex = GameDB.ItemIcon(s.Items[0].ItemId);
                if (tex != null) DrawTextureRect(tex, new Rect2(p - new Vector2(isz, isz) / 2, new Vector2(isz, isz)), false);
                else
                {
                    // İkonu olmayan eşya (SC, tılsım): renkli daire ve kısa adı
                    var def = GameDB.Item(s.Items[0].ItemId);
                    DrawCircle(p, isz * 0.38f, GameDB.ItemColor(def));
                    if (font != null)
                    {
                        string name = def?.Name ?? "";
                        string w = name.Split(' ')[0];
                        string line1 = def?.Type == "sc" ? w.Substring(0, Math.Min(3, w.Length)) : w.Substring(0, Math.Min(6, w.Length));
                        string line2 = def?.Type == "sc" ? "SC" : "";
                        var dark = new Color(0.08f, 0.08f, 0.1f);
                        DrawString(font, p + new Vector2(-isz * 0.5f, line2 == "" ? 7 : -2), line1, HorizontalAlignment.Center, isz, line1.Length > 4 ? 17 : 22, dark);
                        if (line2 != "") DrawString(font, p + new Vector2(-isz * 0.5f, 20), line2, HorizontalAlignment.Center, isz, 20, dark);
                    }
                }
                int cnt = s.Items[0].Count;
                if (cnt > 1 && font != null)
                    DrawString(font, p + new Vector2(isz * 0.1f, isz * 0.5f), $"x{cnt}", HorizontalAlignment.Left, -1, 24, Colors.White);
                if (s.Items.Count > 1 && font != null)
                    DrawString(font, p + new Vector2(-isz * 0.5f, -isz * 0.4f), "?", HorizontalAlignment.Left, -1, 26, new Color(1f, 0.85f, 0.4f));
            }
            else if (font != null)
            {
                string g = s.Gold >= 1_000_000 ? $"{s.Gold / 1_000_000}M" : s.Gold >= 1000 ? $"{s.Gold / 1000}K" : s.Gold.ToString();
                DrawString(font, p + new Vector2(-isz * 0.5f, 0), g, HorizontalAlignment.Center, isz, 30, new Color(1f, 0.82f, 0.3f));
                DrawString(font, p + new Vector2(-isz * 0.5f, 28), "Gold", HorizontalAlignment.Center, isz, 22, new Color(1f, 0.82f, 0.3f));
            }
        }
        // Göbek
        DrawCircle(c, r * 0.13f, new Color(0.35f, 0.25f, 0.08f));
        DrawCircle(c, r * 0.10f, new Color(0.86f, 0.63f, 0.22f));
        // İşaretçi (üstte, aşağı bakan üçgen)
        var tip = c + new Vector2(0, -r + 26);
        DrawColoredPolygon(new[] { tip, tip + new Vector2(-26, -50), tip + new Vector2(26, -50) }, new Color(0.9f, 0.2f, 0.15f));
        DrawPolyline(new[] { tip, tip + new Vector2(-26, -50), tip + new Vector2(26, -50), tip }, new Color(0.3f, 0.05f, 0.05f), 3, true);
    }
}
