// Başarım madalyası: Görevler → Başarımlar'da kartın solunda. Biten basamak arttıkça taş, bronz, gümüş, altın olur; çevresindeki
// halka sıradaki basamağa ne kadar kaldığını gösterir. Simge başarımın konusundan gelir.

using System.Collections.Generic;
using Godot;

public partial class BasarimMadalyasi : Control
{
    static readonly Color Tas = new("#4a5166"), Bronz = new("#c07a45"), Gumus = new("#c3ccdb"), Altin = new("#f0bf4c");

    /// Başarımın kodu (basarimlar.yaml) → simge. Burada olmayan yeni başarım altın kupayla çizilir.
    static readonly Dictionary<string, string> Simgeler = new()
    {
        ["seviye"] = "st_guc", ["harita_gorevi"] = "harita", ["muhur"] = "st_kritik", ["saat"] = "kisi", ["giris"] = "etkinlik",
        ["kesim"] = "kilic", ["tur"] = "st_zeka", ["bekci"] = "st_defans", ["boss"] = "st_saldiri", ["zindan"] = "kilit",
        ["kule"] = "sehir", ["pvp_puan"] = "klan", ["kacis"] = "st_cev", ["olum"] = "st_can", ["arti"] = "yetenek",
        ["yanan"] = "ates", ["kutu"] = "cark", ["binek"] = "binek", ["arkadas"] = "arkadas", ["hareket"] = "parti", ["gorev"] = "gorev", ["hazine"] = "store",
    };

    readonly string _simge;
    readonly Color _maden;
    readonly float _oran;
    readonly bool _bos;

    /// biten/hepsi: basamaklar. oran: sıradaki basamağın ilerlemesi (0..1).
    public BasarimMadalyasi(string kod, int biten, int hepsi, float oran, float boy = 104)
    {
        _simge = Simgeler.GetValueOrDefault(kod, "st_kritik");
        _bos = biten == 0;
        _maden = _bos ? Tas : biten >= hepsi ? Altin : biten * 2 >= hepsi ? Gumus : Bronz;
        _oran = Mathf.Clamp(oran, 0, 1);
        CustomMinimumSize = new Vector2(boy, boy);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 4;
        DrawArc(c, r, 0, Mathf.Tau, 64, new Color(1, 1, 1, 0.1f), 5, true);
        if (_oran > 0.005f) DrawArc(c, r, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * _oran, 64, _oran >= 1 ? Altin : UiTheme.Accent, 5, true);
        r -= 8;
        // Kenarı tırtıklı maden.
        const int n = 48;
        var dis = new Vector2[n];
        for (int i = 0; i < n; i++) dis[i] = c + Vector2.FromAngle(Mathf.Tau * i / n) * r * (i % 2 == 0 ? 1f : 0.95f);
        DrawColoredPolygon(dis, _maden.Darkened(0.25f));
        // Yüzü: üstten ışık alır.
        const int m = 40;
        var yuz = new Vector2[m];
        var renk = new Color[m];
        for (int i = 0; i < m; i++)
        {
            var y = Vector2.FromAngle(Mathf.Tau * i / m);
            yuz[i] = c + y * r * 0.86f;
            renk[i] = _maden.Lerp(y.Y < 0 ? Colors.White : Colors.Black, Mathf.Abs(y.Y) * (y.Y < 0 ? 0.28f : 0.45f));
        }
        DrawPolygon(yuz, renk);
        DrawCircle(c, r * 0.7f, new Color(0.07f, 0.08f, 0.13f, _bos ? 0.75f : 0.9f), true, -1, true);
        HudArt.Icon(this, _simge, c, r * 0.98f, _bos ? new Color(0.62f, 0.66f, 0.76f) : _maden.Lightened(0.2f), shadow: true, mono: true);
    }
}
