// Mini haritanın sol üstündeki küçük rozet: oyunun saati (GunDongusu) ve gök (güneş, ay, kar, yağmur, fırtına, kum, kül).
// Saatin işlemediği haritalarda (etkinlikler, zindan, kule) görünmez. Yalnız görünen değer değişince çizilir.

using Godot;

public partial class SaatRozeti : Control
{
    string _yazi = "";
    HavaDurumu.Turu _hava;
    bool _gece, _alaca, _kar;
    double _sonra;

    public SaatRozeti()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = CustomMinimumSize = new Vector2(112, 34);
        Visible = false;
    }

    public override void _Process(double delta)
    {
        if ((_sonra -= delta) > 0) return;
        _sonra = 1;
        int harita = LocalPlayer.Instance is { } lp ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z)?.Id ?? 0 : 0;
        Visible = harita > 0 && StilOrtam.Palet(harita.ToString()).Saat > 0f;
        if (!Visible) return;
        float h = GunDongusu.Saat();
        // Bir oyun saati iki dakikadan biraz uzun: onar dakikalık adım yeter.
        int dk = (int)(h * 6) * 10;
        string yazi = $"{dk / 60 % 24:00}:{dk % 60:00}";
        bool kar = Hava.Haritada(harita) == Hava.Yagis.Kar;
        var (hava, gece, alaca) = (HavaDurumu.Simdi.Tur, GunDongusu.Gece(h) > 0.5f, GunDongusu.Altin(h) > 0.4f);
        if (yazi == _yazi && hava == _hava && gece == _gece && alaca == _alaca && kar == _kar) return;
        (_yazi, _hava, _gece, _alaca, _kar) = (yazi, hava, gece, alaca, kar);
        QueueRedraw();
    }

    static readonly Color Zemin = new(0.05f, 0.07f, 0.13f, 0.82f), Gunes = new(1f, 0.83f, 0.35f), Kizil = new(1f, 0.6f, 0.32f),
        Ay = new(0.86f, 0.91f, 1f), Bulut = new(0.8f, 0.85f, 0.92f), Damla = new(0.5f, 0.78f, 1f);

    public override void _Draw()
    {
        HudArt.RoundRect(this, new Rect2(Vector2.Zero, Size), Zemin, 11);
        var c = new Vector2(20, Size.Y / 2);
        switch (_hava)
        {
            case HavaDurumu.Turu.Yagmur or HavaDurumu.Turu.Firtina:
                DrawCircle(c + new Vector2(-5, -3), 6, Bulut);
                DrawCircle(c + new Vector2(3, -5), 7, Bulut);
                DrawCircle(c + new Vector2(8, -1), 5, Bulut);
                DrawRect(new Rect2(c + new Vector2(-6, -3), new Vector2(15, 6)), Bulut);
                if (_hava == HavaDurumu.Turu.Firtina)
                    DrawPolyline(new[] { c + new Vector2(4, 3), c + new Vector2(-1, 8), c + new Vector2(4, 8), c + new Vector2(0, 14) }, Gunes, 2.6f, true);
                else
                    for (int i = -1; i <= 1; i++) DrawLine(c + new Vector2(i * 6 + 2, 6), c + new Vector2(i * 6, 12), Damla, 2.4f, true);
                break;
            case HavaDurumu.Turu.Kum or HavaDurumu.Turu.Kul:
                var toz = _hava == HavaDurumu.Turu.Kum ? new Color(0.95f, 0.74f, 0.45f) : new Color(0.75f, 0.68f, 0.64f);
                for (int i = -1; i <= 1; i++) DrawLine(c + new Vector2(-10 + (i & 1) * 4, i * 7), c + new Vector2(7 + (i & 1) * 4, i * 7), toz, 3.2f, true);
                break;
            default:
                if (_gece)
                {
                    DrawCircle(c, 10, Ay);
                    DrawCircle(c + new Vector2(5.5f, -3.5f), 8.6f, new Color(Zemin, 1));
                    DrawCircle(c + new Vector2(8, -6), 1.6f, Ay);
                    break;
                }
                var g = _alaca ? Kizil : Gunes;
                DrawCircle(c, 6.5f, g);
                for (int i = 0; i < 8; i++)
                {
                    var y = Vector2.FromAngle(i * Mathf.Tau / 8);
                    DrawLine(c + y * 9, c + y * 12.5f, g, 2.4f, true);
                }
                break;
        }
        if (_kar)
            foreach (var k in new[] { new Vector2(-12, 9), new Vector2(-3, 12), new Vector2(11, 8) }) DrawCircle(c + k, 2.2f, Colors.White);
        HudArt.Text(this, _yazi, new Vector2(38 + (Size.X - 44) / 2, Size.Y / 2), 24, new Color(1f, 0.95f, 0.84f), 3);
    }
}
