// Klan arması: klanın adından üretilen kalkan (renkleri, bölünüşü ve simgesi). Aynı ad her telefonda aynı armayı verir,
// sunucuda saklanmaz. Klan penceresinin başında, klan davetinde ve klan kurarken ad yazıldıkça görünür.

using Godot;

public partial class KlanArmasi : Control
{
    static readonly Color[] Renkler =
    {
        new("#8f1f24"), new("#1f4a8f"), new("#1d6b3a"), new("#5b2a86"), new("#1d2433"), new("#a8611a"), new("#0f6b70"), new("#7a1f55"),
    };
    static readonly Color[] Madenler = { new("#e8c15a"), new("#d9dde6"), new("#f0e3c0") };
    static readonly string[] Simgeler = { "kus", "binek", "kilic", "sehir", "st_guc", "st_can", "st_kritik", "etkinlik", "st_zeka", "st_cev", "st_defans", "store" };

    string _ad = "";

    /// Boşsa soluk, simgesiz kalkan.
    public string Ad { set { value = (value ?? "").Trim(); if (_ad == value) return; _ad = value; QueueRedraw(); } }

    public KlanArmasi() : this(110) { }

    public KlanArmasi(float boy)
    {
        CustomMinimumSize = new Vector2(boy * 0.86f, boy);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// FNV-1a: string.GetHashCode her açılışta değişir.
    static uint Karma(string s)
    {
        uint h = 2166136261;
        foreach (char c in s.ToLowerInvariant()) h = (h ^ c) * 16777619;
        return h ^ (h >> 15);
    }

    /// Kalkanın kenarı: üstü hafif çukur, altı sivri. pay kadar içeri girer.
    static Vector2[] Kalkan(Vector2 o, float g, float b, float pay)
    {
        const int n = 10;
        var p = new Vector2[2 * n + 3];
        g -= pay;
        b -= pay * 1.2f;
        p[0] = o + new Vector2(-g, -b);
        p[1] = o + new Vector2(0, -b + g * 0.13f);
        p[2] = o + new Vector2(g, -b);
        for (int i = 0; i < n; i++)
        {
            float t = (i + 1f) / n;
            p[3 + i] = o + new Vector2(g * (1 - Mathf.Pow(t, 2.3f)), b * (t * 1.05f - 0.05f));
            p[2 * n + 2 - i] = i == n - 1 ? o + new Vector2(-0.01f, b) : new Vector2(2 * o.X - p[3 + i].X, p[3 + i].Y);
        }
        return p;
    }

    public override void _Draw()
    {
        var o = Size / 2;
        float b = Mathf.Min(Size.Y / 2, Size.X / 1.72f) - 3, g = b * 0.82f;
        bool bos = _ad == "";
        uint k = Karma(_ad);
        var zemin = bos ? new Color(0.2f, 0.22f, 0.28f) : Renkler[k % 8];
        var ikinci = bos ? zemin : Renkler[(k % 8 + 1 + k / 8 % 7) % 8];
        var maden = bos ? new Color(0.5f, 0.52f, 0.58f) : Madenler[k / 64 % 3];
        DrawColoredPolygon(Kalkan(o + new Vector2(0, 4), g + 2, b + 2, 0), new Color(0, 0, 0, 0.5f));
        DrawColoredPolygon(Kalkan(o, g, b, 0), maden.Darkened(0.15f));
        var ic = Kalkan(o, g, b, b * 0.09f);
        DrawColoredPolygon(ic, zemin);
        // Bölünüş: düz, dikey yarım, çapraz yarım ya da orta kuşak.
        uint bicim = bos ? 0 : k / 256 % 4;
        Vector2[] parca = bicim switch
        {
            1 => new[] { o + new Vector2(0, -2 * b), o + new Vector2(2 * g, -2 * b), o + new Vector2(2 * g, 2 * b), o + new Vector2(0, 2 * b) },
            2 => new[] { o + new Vector2(-2 * g, -2 * b), o + new Vector2(2 * g, -2 * b), o + new Vector2(2 * g, 2 * b) },
            3 => new[] { o + new Vector2(-2 * g, -b * 0.42f), o + new Vector2(2 * g, -b * 0.42f), o + new Vector2(2 * g, b * 0.42f), o + new Vector2(-2 * g, b * 0.42f) },
            _ => null,
        };
        if (parca != null)
            foreach (var c in Geometry2D.IntersectPolygons(ic, parca))
                if (c.Length > 2) DrawColoredPolygon(c, ikinci);
        // Üstten vuran ışık.
        foreach (var c in Geometry2D.IntersectPolygons(ic, new[] { o + new Vector2(-2 * g, -2 * b), o + new Vector2(2 * g, -2 * b), o + new Vector2(2 * g, -b * 0.2f), o + new Vector2(-2 * g, b * 0.15f) }))
            if (c.Length > 2) DrawColoredPolygon(c, new Color(1, 1, 1, 0.09f));
        var kenar = new Vector2[ic.Length + 1];
        ic.CopyTo(kenar, 0);
        kenar[^1] = ic[0];
        DrawPolyline(kenar, maden.Lightened(0.25f), Mathf.Max(1.5f, b * 0.035f), true);
        if (!bos) HudArt.Icon(this, Simgeler[k / 1024 % (uint)Simgeler.Length], o - new Vector2(0, b * 0.06f), b * 1.02f, maden.Lightened(0.2f), shadow: true, mono: true);
    }
}
