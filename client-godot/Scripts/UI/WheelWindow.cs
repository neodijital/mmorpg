// Şans Çarkı (Menü → Şans Çarkı; Yavuz kararı 19.12.2026). Her yerden açılır, NPC gerekmez.
// Solda büyük çark (dilimler eşit çizilir), sağda haklar, çevirme butonu ve kazanılan. Şanslar oyuncuya gösterilmez
// (Yavuz kararı 19.12.2026; sunucu da göndermez). Çark boştayken yavaşça döner ve kenarındaki ışıklar yanıp söner.
// Günde 1 bedava çevirme; bitince 1.000.000 Gold'la günde 5 kez (onay sorulur). Sonucu sunucu belirler: cevap gelince
// çark hızlanıp ~4,5 sn dönerek gelen dilimde durur, ışıklar kutlar, kazanılan gösterilir. Dilimler server/data/cark.yaml'da.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class WheelWindow : GameWindow
{
    const double SpinSeconds = 4.5;

    WheelCanvas _wheel;
    Label _rights, _result;
    Button _spin;
    WheelState _st;
    bool _busy;
    double _t, _from, _to;
    WheelSpinResponse _pending;

    public WheelWindow() : base("Şans Çarkı", new Vector2(1500, 960))
    {
        var row = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 36);
        Body.AddChild(row);

        _wheel = new WheelCanvas { CustomMinimumSize = new Vector2(840, 840), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(_wheel);

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        right.AddThemeConstantOverride("separation", 22);
        row.AddChild(right);
        var info = UiKit.Label(right, "Her sınıfın oyundaki en güçlü silahı yalnız bu çarktan çıkar!", UiTheme.FontSmall, UiTheme.TextDim);
        info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _rights = UiKit.Label(right, "", UiTheme.FontSmall, UiTheme.Text);
        _rights.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _spin = UiKit.Button(right, "Çevir", OnSpinPressed, UiTheme.AccentDark, UiTheme.FontNormal, 90);
        _spin.CustomMinimumSize = new Vector2(0, 110);
        _result = UiKit.Label(right, "", UiTheme.FontLarge, UiTheme.Accent, HorizontalAlignment.Center);
        _result.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _result.AddThemeConstantOverride("outline_size", 6);
        _result.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
    }

    static WheelState _durum;      // son bilinen haklar: pencere kapalıyken menü rozeti ve öneri kartı için
    static ulong _sonSoru;

    /// Çevrilebilecek bedava hak (çark kapalıysa ya da seviye yetmiyorsa 0).
    public static int BedavaHak =>
        _durum is { Enabled: true } d && (NetworkManager.Instance?.Client?.Me?.Level ?? 0) >= d.MinLevel ? d.FreeLeft : 0;

    public static void DurumSil() => (_durum, _sonSoru) = (null, 0);

    /// Hakları arka planda sorar; bilinen haklar yenilenme saatine kadar geçerlidir, en sık dakikada bir sorulur.
    public static async void DurumSor()
    {
        if (_durum != null && SunucuSaati.SimdiMs < _durum.NextResetMs) return;
        if (_sonSoru != 0 && Time.GetTicksMsec() - _sonSoru < 60000) return;
        _sonSoru = Time.GetTicksMsec();
        try { _durum = await NetworkManager.Instance.Client.WheelInfoAsync() ?? _durum; }
        catch (Exception) { }   // rozet bilgisi: gelmezse bir dakika sonra yeniden sorulur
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
        _durum = _st = st;
        _wheel.SetSlices(st?.Slices);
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
        _rights.Text = $"Bedava hak: {_st.FreeLeft}/{_st.FreeDaily}\n" +
                       $"Gold'lu hak: {_st.GoldLeft}/{_st.GoldDaily} (her biri {Gold(_st.GoldCost)})\n" +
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
        if (r?.State != null) _durum = _st = r.State;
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
        _wheel.Mode = WheelCanvas.Lights.Spin;
        _wheel.Highlight = -1;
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
        _wheel.Mode = WheelCanvas.Lights.Win;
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

    /// Kenar ışıkları: boşta sırayla yanıp söner (çark da yavaşça döner), dönerken koşar, kazanınca hep birlikte çakar.
    public enum Lights { Idle, Spin, Win }
    Lights _mode;
    double _time, _modeAt;
    const int Bulbs = 24;
    const float IdleSpeed = 9f;     // derece/sn
    const double WinSeconds = 3.5;  // kutlama; sonra çark yeniden yavaşça dönmeye başlar

    public Lights Mode
    {
        get => _mode;
        set { _mode = value; _modeAt = _time; }
    }

    public int Count => _slices.Count;

    public WheelCanvas() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _time += delta;
        if (_mode == Lights.Win && _time - _modeAt > WinSeconds)
        {
            Mode = Lights.Idle;
            Highlight = -1;
        }
        if (_mode == Lights.Idle) Angle = (Angle + IdleSpeed * (float)delta) % 360f;
        QueueRedraw();
    }

    bool BulbOn(int i)
    {
        double t = _time - _modeAt;
        switch (_mode)
        {
            case Lights.Spin: return ((i - (int)(t * 18)) % 4 + 4) % 4 == 0;
            case Lights.Win: return ((int)(t * 6) & 1) == 0;
            default: return (i + (int)(t * 2)) % 2 == 0;
        }
    }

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
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 44;
        // Arkadaki parıltı (yavaşça nefes alır; kazanınca güçlenir)
        float pulse = 0.5f + 0.5f * Mathf.Sin((float)_time * 2.2f);
        float glowA = _mode == Lights.Win ? 0.22f + 0.12f * pulse : 0.07f + 0.05f * pulse;
        for (int g = 0; g < 4; g++)
            DrawCircle(c, r + 40 - g * 6, new Color(1f, 0.72f, 0.25f, glowA * (g + 1) / 4));
        // Dış çerçeve ve ışıklar
        DrawCircle(c, r + 28, new Color(0.35f, 0.25f, 0.08f));
        DrawCircle(c, r + 22, new Color(0.62f, 0.44f, 0.14f));
        DrawCircle(c, r + 8, new Color(0.86f, 0.63f, 0.22f));
        for (int b = 0; b < Bulbs; b++)
        {
            float a = Mathf.Tau * b / Bulbs - Mathf.Pi / 2;
            var bp = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + 15);
            bool on = BulbOn(b);
            if (on) DrawCircle(bp, 11, new Color(1f, 0.9f, 0.5f, 0.35f));
            DrawCircle(bp, 6.5f, on ? new Color(1f, 0.97f, 0.8f) : new Color(0.42f, 0.3f, 0.12f));
        }
        int n = _slices.Count;
        if (n == 0)
        {
            DrawCircle(c, r, UiTheme.PanelLight);
            return;
        }
        float step = Mathf.Tau / n;
        float rot = Mathf.DegToRad(Angle) - Mathf.Pi / 2; // 0. dilim işaretçinin (üstte) sağından başlar
        for (int i = 0; i < n; i++)
        {
            var s = _slices[i];
            float a0 = rot + i * step, a1 = a0 + step;
            Color col = IsBig(s) ? new Color(0.42f, 0.18f, 0.62f) : i % 2 == 0 ? new Color(0.16f, 0.19f, 0.27f) : new Color(0.24f, 0.28f, 0.38f);
            if (i == Highlight) col = col.Lightened(_mode == Lights.Win ? 0.2f + 0.25f * pulse : 0.3f);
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
            var p = c + new Vector2(Mathf.Cos(am), Mathf.Sin(am)) * r * 0.76f;
            float isz = Mathf.Min(Mathf.Min(r * 0.26f, r * 0.76f * step * 0.86f), 96); // dilim çoksa ikonlar komşuya taşmasın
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
