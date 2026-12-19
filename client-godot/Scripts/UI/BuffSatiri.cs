using System;
using Godot;
using Mmo.Net.Proto;

/// Buff çubuğu (Yavuz isteği 17.12.2026): kendi karakterinin buff'ları (SC'ler, Şifacı buff'ları, diğer güçlendirmeler).
/// Her simgenin üstünde kalan süre ("9:42", "45"). Simgeler HudArt.BuffIcon: SC'lerin eşya ikonuyla aynı çizim.
public partial class BuffSatiri : HBoxContainer
{
    readonly int _size;
    readonly System.Collections.Generic.List<BuffSimge> _items = new();
    EtkiSureleri _sure;
    string _key = "";
    double _tick;

    public BuffSatiri(int size = 60)
    {
        _size = size;
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 6);
    }

    public BuffSatiri() : this(60) { }

    public void Set(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure)
    {
        _sure = sure;
        var list = new System.Collections.Generic.List<string>();
        if (codes != null) foreach (var c in codes) if (HudArt.BuffIcon(c) != "" && !list.Contains(c)) list.Add(c);
        list.Sort((a, b) => Array.IndexOf(HudArt.BuffOrder, a).CompareTo(Array.IndexOf(HudArt.BuffOrder, b)));
        string key = string.Join(",", list);
        Visible = list.Count > 0;
        if (key == _key) return;
        _key = key;
        foreach (var ch in GetChildren()) ch.QueueFree();
        _items.Clear();
        foreach (var c in list)
        {
            var s = new BuffSimge(c, _size);
            AddChild(s);
            _items.Add(s);
        }
        _tick = 0;
    }

    public override void _Process(double delta)
    {
        if (!Visible || (_tick -= delta) > 0) return;
        _tick = 0.25;
        foreach (var s in _items) s.SetTime(_sure?.Kalan(s.Code) ?? -1, _sure?.Durgun(s.Code) ?? -1);
    }

    /// Kalan süre: bir dakikadan uzunsa "9:42", kısaysa saniye.
    public static string Yazi(double s)
    {
        if (s < 0) return "";
        int t = (int)System.Math.Ceiling(s);
        return t >= 60 ? $"{t / 60}:{t % 60:00}" : t.ToString();
    }
}

/// Buff çubuğunda tek simge: koyu yuvarlak zemin, buff simgesi, altında (simgenin üstüne binen) kalan süre.
public partial class BuffSimge : Control
{
    public readonly string Code;
    readonly int _size;
    string _time = "";
    double _left = -1;
    double _paused = -1; // Büyü Bozma: etkisizliğin bitmesine kalan saniye (-1 işliyor)

    public BuffSimge(string code, int size)
    {
        Code = code;
        _size = size;
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public BuffSimge() : this("", 60) { }

    /// paused >= 0: Büyü Bozma ile etkisiz; simge gri çizilir ve etkisizliğin kalanı yazar.
    public void SetTime(double left, double paused = -1)
    {
        string t = paused >= 0 ? BuffSatiri.Yazi(paused) : BuffSatiri.Yazi(left);
        if (t == _time && (paused >= 0) == (_paused >= 0) && (paused >= 0 || left < 0 || left > 30)) return;
        _time = t;
        _left = left;
        _paused = paused;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = new Vector2(_size / 2f, _size / 2f);
        float r = _size / 2f - 2;
        // Son 30 sn: halka yanıp söner (buff bitmek üzere).
        bool paused = _paused >= 0;
        bool ending = !paused && _left >= 0 && _left < 30;
        float a = ending ? 0.55f + 0.45f * Mathf.Sin((float)Time.GetTicksMsec() / 160f) : 1f;
        DrawCircle(c + new Vector2(0, 2), r, new Color(0, 0, 0, 0.5f));
        if (paused)
        {
            // Büyü Bozma: gri simge ve gri halka; üstünde etkisizliğin geri sayımı.
            HudArt.Orb(this, c, r, new Color(0.2f, 0.2f, 0.22f), new Color(0.35f, 0.35f, 0.38f), 6);
            HudArt.Icon(this, HudArt.BuffIcon(Code), c + new Vector2(0, -r * 0.08f), r * 1.5f, new Color(0.6f, 0.6f, 0.62f, 0.8f), shadow: true, mono: true);
            DrawArc(c, r, 0, Mathf.Tau, 40, new Color(0.55f, 0.55f, 0.58f, 0.9f), 2.5f, true);
        }
        else
        {
            HudArt.Orb(this, c, r, HudArt.Navy, HudArt.NavyLight, 6);
            HudArt.Icon(this, HudArt.BuffIcon(Code), c + new Vector2(0, -r * 0.08f), r * 1.5f, new Color(1, 1, 1, a), shadow: true);
            DrawArc(c, r, 0, Mathf.Tau, 40, new Color(HudArt.Gold, 0.85f * a), 2.5f, true);
        }
        if (_time != "") HudArt.Text(this, _time, c + new Vector2(0, r * 0.62f), (int)(_size * 0.3f), paused ? new Color(1f, 0.6f, 0.55f) : Colors.White, 5);
        if (ending) QueueRedraw();
    }
}
