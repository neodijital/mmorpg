// Ödül vitrini: ağır ağır dönen ışınların önünde büyük eşya resmi, üstünde başlık, altında adı. Şans Çarkı'nda çarkın büyük
// ödüllerini sırayla gösterir (oyuncunun sınıfının silahı önce); çark durunca kazanılanı gösterir (Goster).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class OdulVitrini : Control
{
    const float Kalma = 3.6f, Gecis = 0.35f;

    readonly record struct Parca(Texture2D Resim, string Ad, Color Renk, string Alt);

    readonly List<Parca> _sira = new();
    Parca? _kazanilan;
    string _baslik = "";
    int _no;
    float _t, _don, _patlama;

    /// Denemeler için: görünen eşyanın adı.
    public string Gorunen => Simdiki?.Ad ?? "";
    Parca? Simdiki => _kazanilan ?? (_sira.Count > 0 ? _sira[_no % _sira.Count] : null);

    public OdulVitrini() => MouseFilter = MouseFilterEnum.Ignore;

    static Parca Yap(ItemDef d, int adet, string alt)
    {
        var renk = d.Unique ? HudArt.Gold : GameDB.ItemColor(d);
        return new Parca(GameDB.ItemIcon(d.Id), d.Name + (adet > 1 ? $" ×{adet}" : ""), renk, alt);
    }

    /// Sırayla gösterilecek büyük ödüller: çarkın unique eşyaları, oyuncunun sınıfınınkiler önde.
    public void Odulleri(IEnumerable<WheelSlice> dilimler, CharacterClass sinif)
    {
        _sira.Clear();
        var obur = new List<Parca>();
        if (dilimler != null)
            foreach (var s in dilimler)
                foreach (var it in s.Items)
                {
                    if (GameDB.Item(it.ItemId) is not { Unique: true } d) continue;
                    bool benim = d.Classes.Contains(sinif);
                    (benim ? _sira : obur).Add(Yap(d, it.Count, benim ? "Senin sınıfının silahı" : ""));
                }
        _sira.AddRange(obur);
        _no = 0;
        _t = 0;
        QueueRedraw();
    }

    /// Kazanılanı göster. buyuk: ışınlar güçlenir.
    public void Goster(ItemDef esya, int adet, long gold, bool buyuk)
    {
        _kazanilan = esya != null ? Yap(esya, adet, "") : new Parca(null, UiKit.Sayi(gold) + " Gold", HudArt.Gold, "");
        _baslik = buyuk ? "BÜYÜK ÖDÜL!" : "KAZANDIN";
        _t = 0;
        _patlama = 1;
        QueueRedraw();
    }

    /// Yeniden büyük ödüllere dön (çark dönmeye başlayınca).
    public void Birak()
    {
        _kazanilan = null;
        _t = 0;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || Simdiki == null) return;
        float dt = Mathf.Min((float)delta, 0.1f);
        _t += dt;
        _don += dt * (_kazanilan != null ? 0.55f : 0.22f);
        _patlama = Mathf.Max(0, _patlama - dt * 1.4f);
        if (_kazanilan == null && _sira.Count > 1 && _t > Kalma) { _t = 0; _no = (_no + 1) % _sira.Count; }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Simdiki is not { } p) return;
        const float ust = 52, alt = 96;
        var c = new Vector2(Size.X / 2, ust + (Size.Y - ust - alt) / 2);
        float r = Mathf.Min(Size.X, Size.Y - ust - alt) / 2;
        float a = Mathf.Min(1, _t / Gecis);
        if (_kazanilan == null && _sira.Count > 1) a *= Mathf.Clamp((Kalma - _t) / Gecis, 0, 1);
        bool kazandi = _kazanilan != null;

        // Işınlar: ortada parlak, uçta sönük.
        const int isin = 14;
        var ic = new Color(p.Renk, (kazandi ? 0.42f : 0.24f) * a);
        var dis = new Color(p.Renk, 0);
        for (int i = 0; i < isin; i++)
        {
            float m = _don + Mathf.Tau * i / isin, y = Mathf.Tau / isin * 0.27f;
            float boy = r * (i % 2 == 0 ? 1.22f : 1.0f);
            DrawPolygon(new[] { c, c + Vector2.FromAngle(m - y) * boy, c + Vector2.FromAngle(m + y) * boy }, new[] { ic, dis, dis });
        }
        // Yumuşak ışık yuvarlağı.
        const int dilim = 40;
        for (int i = 0; i < dilim; i++)
            DrawPolygon(new[] { c, c + Vector2.FromAngle(Mathf.Tau * i / dilim) * r * 0.95f, c + Vector2.FromAngle(Mathf.Tau * (i + 1) / dilim) * r * 0.95f }, new[] { ic, dis, dis });
        if (_patlama > 0) DrawArc(c, r * (0.5f + 0.8f * (1 - _patlama)), 0, Mathf.Tau, 64, new Color(p.Renk, _patlama), 8, true);

        float buyu = kazandi ? 1 + 0.35f * Mathf.Pow(1 - Mathf.Min(1, _t / 0.3f), 2) : 1;
        float boyut = r * 1.42f * buyu;
        var yer = c + new Vector2(0, Mathf.Sin(_t * 1.8f) * 5);
        if (p.Resim != null) DrawTextureRect(p.Resim, new Rect2(yer - Vector2.One * boyut / 2, Vector2.One * boyut), false, new Color(1, 1, 1, a));
        else HudArt.Icon(this, "altin", yer, boyut * 0.7f, new Color(1, 1, 1, a));

        HudArt.Text(this, kazandi ? _baslik : "ÇARKIN BÜYÜK ÖDÜLLERİ", new Vector2(Size.X / 2, 24), kazandi ? 44 : 27, HudArt.Gold, 8);
        int fs = 36;
        while (fs > 24 && UiYazi.Kalin.GetStringSize(p.Ad, HorizontalAlignment.Left, -1, fs).X > Size.X - 10) fs -= 2;
        HudArt.Text(this, p.Ad, new Vector2(Size.X / 2, Size.Y - 66), fs, new Color(p.Renk, a), 7);
        string altYazi = kazandi ? "" : p.Alt != "" ? p.Alt + " · çok nadir çıkar" : "Çok nadir çıkar";
        if (altYazi != "") HudArt.Text(this, altYazi, new Vector2(Size.X / 2, Size.Y - 24), 25, new Color(UiTheme.TextDim, a), 5);
    }
}

/// Haklar: "Bedava ● ○" satırı; kalan haklar parlak, kullanılanlar boş halka.
public partial class HakNoktalari : Control
{
    string _ad = "", _alt = "";
    int _kalan, _toplam;

    public HakNoktalari()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, 58);
    }

    public void Ayarla(string ad, int kalan, int toplam, string alt)
    {
        (_ad, _kalan, _toplam, _alt) = (ad, kalan, toplam, alt);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_toplam <= 0) return;
        DrawStyleBox(UiTheme.Box(new Color(1, 1, 1, 0.045f), 0), new Rect2(Vector2.Zero, Size));
        var f = UiYazi.Kalin;
        float y = Size.Y / 2;
        DrawString(f, new Vector2(18, y + 10), _ad, HorizontalAlignment.Left, -1, 28, UiTheme.Text);
        float x = 18 + f.GetStringSize(_ad, HorizontalAlignment.Left, -1, 28).X + 30;
        for (int i = 0; i < _toplam && i < 10; i++, x += 32)
        {
            var c = new Vector2(x, y);
            if (i < _kalan)
            {
                DrawCircle(c, 14, new Color(HudArt.Gold, 0.25f), true, -1, true);
                DrawCircle(c, 9.5f, HudArt.Gold, true, -1, true);
            }
            else DrawArc(c, 9, 0, Mathf.Tau, 24, new Color(UiTheme.TextDim, 0.6f), 2.5f, true);
        }
        DrawString(f, new Vector2(0, y + 9), _alt, HorizontalAlignment.Right, Size.X - 16, 24, UiTheme.TextDim);
    }
}
