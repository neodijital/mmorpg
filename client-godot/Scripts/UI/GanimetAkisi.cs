// Çantaya giren her şey ekranda görünür: eşya ve Gold, resmiyle, skill tuşlarının solunda alttan yukarı dizilen küçük
// satırlarda. Aynı eşya art arda gelince satır çoğalmaz, sayısı artar. Süresi dolan satırın resmi sağ üstteki Çanta
// düğmesine uçar, düğme kısaca parlar. Dokunmayı engellemez. Olaylar Olaylar.cs'den gelir.

using System;
using System.Collections.Generic;
using Godot;

public partial class GanimetAkisi : Control
{
    const float En = 430, Satir = 62, Ara = 6;
    const int EnCok = 4;
    const float Omur = 2.6f, Giris = 0.16f, Ucus = 0.45f;

    sealed class Kayit
    {
        public string Id;       // "": Gold
        public long Adet;
        public float T;         // satırın yaşı
        public float Y;         // tabandan yükseklik (yumuşakça yerine kayar)
        public float Vurgu;     // sayısı artınca parlar
        public Vector2? Ucan;   // uçmaya başladığı yer
    }

    readonly List<Kayit> _satirlar = new();
    readonly Queue<(string id, long adet)> _sira = new();
    /// Resimlerin uçtuğu düğme (Çanta) ve pencere açık mı (açıksa uçuş yok, satır yalnız solar).
    public Func<Control> Hedef;
    public Func<bool> PencereAcik;

    /// Denemeler için: görünen satır sayısı.
    public int Adet => _satirlar.Count;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        if (Olaylar.Instance is not { } o) return;
        o.EsyaGeldi += Esya;
        o.GoldGeldi += Gold;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete || Olaylar.Instance is not { } o) return;
        o.EsyaGeldi -= Esya;
        o.GoldGeldi -= Gold;
    }

    void Gold(long n) => Ekle("", n);
    void Esya(string id, int n)
    {
        // Kutu açma ve demirci sonucu kendi efektinde görünür.
        if (GameDB.Item(id) != null && !(RevealFx.Instance?.Busy ?? false)) Ekle(id, n);
    }

    /// Çanta son kapandığından beri gelen eşyalar (çantada "YENİ" yazar; çanta kapanınca temizlenir).
    public static readonly HashSet<string> Yeniler = new();

    public void Temizle() { _satirlar.Clear(); _sira.Clear(); QueueRedraw(); }

    void Ekle(string id, long adet)
    {
        if (id != "") Yeniler.Add(id);
        if (WorldBuilder.YuklemeEkraniAcik) return;
        foreach (var k in _satirlar)
            if (k.Id == id && k.Ucan == null)
            {
                k.Adet += adet;
                k.T = Mathf.Min(k.T, Giris);
                k.Vurgu = 1;
                return;
            }
        if (_sira.Count < 12) _sira.Enqueue((id, adet));   // çok şey birden gelirse (toplu alım) gerisi dövüş kaydında
    }

    public override void _Process(double delta)
    {
        if (_satirlar.Count == 0 && _sira.Count == 0) return;
        float dt = Mathf.Min((float)delta, 0.1f);
        while (_sira.Count > 0 && Duran() < EnCok)
        {
            var (id, adet) = _sira.Dequeue();
            _satirlar.Insert(0, new Kayit { Id = id, Adet = adet });
        }
        float y = 0;
        foreach (var k in _satirlar)
        {
            // Sırada bekleyen varsa satırlar çabuk geçer.
            k.T += dt * (_sira.Count > 0 && k.Ucan == null ? 2f : 1f);
            k.Vurgu = Mathf.Max(0, k.Vurgu - dt * 3);
            if (k.T >= Omur && k.Ucan == null) k.Ucan = ResimYeri(k);
            if (k.Ucan != null) continue;
            k.Y = k.T <= dt * 2 ? y : Mathf.Lerp(k.Y, y, 1 - Mathf.Exp(-14 * dt));
            y += Satir + Ara;
        }
        for (int i = _satirlar.Count - 1; i >= 0; i--)
            if (_satirlar[i].T >= Omur + Ucus)
            {
                bool uctu = !(PencereAcik?.Invoke() ?? false);
                _satirlar.RemoveAt(i);
                if (uctu) (Hedef?.Invoke() as IconButton)?.Parla();
            }
        QueueRedraw();
    }

    int Duran()
    {
        int n = 0;
        foreach (var k in _satirlar) if (k.Ucan == null) n++;
        return n;
    }

    Rect2 Kutu(Kayit k) => new(Size.X - En, Size.Y - Satir - k.Y, En, Satir);
    Vector2 ResimYeri(Kayit k) => Kutu(k).Position + new Vector2(Satir / 2 + 2, Satir / 2);

    public override void _Draw()
    {
        var font = UiYazi.Kalin;
        foreach (var k in _satirlar)
        {
            if (k.Ucan is { } bas) { Uc(k, bas); continue; }
            var it = k.Id == "" ? null : GameDB.Item(k.Id);
            var renk = it == null ? HudArt.Gold : GameDB.NameColor(it);
            float g = Mathf.Min(1, k.T / Giris), a = g;
            var r = Kutu(k);
            r.Position += new Vector2((1 - g) * 60, 0);
            // Sola doğru sönen koyu zemin, solda eşyanın renginde ince çizgi.
            var koyu = new Color(0.03f, 0.04f, 0.07f, 0.78f * a);
            var sonuk = new Color(koyu, 0);
            var (p, e) = (r.Position, r.End);
            DrawPolygon(new[] { p, new Vector2(e.X, p.Y), e, new Vector2(p.X, e.Y) }, new[] { koyu, sonuk, sonuk, koyu });
            DrawRect(new Rect2(p, new Vector2(4, Satir)), new Color(renk, a));
            if (k.Vurgu > 0) DrawPolygon(new[] { p, new Vector2(e.X, p.Y), e, new Vector2(p.X, e.Y) },
                new[] { new Color(renk, 0.35f * k.Vurgu), new Color(renk, 0), new Color(renk, 0), new Color(renk, 0.35f * k.Vurgu) });
            ResimCiz(k, p + new Vector2(Satir / 2 + 6, Satir / 2), Satir - 8, a);
            string sayi = k.Id == "" ? "+" + UiKit.Sayi(k.Adet) : k.Adet > 1 ? "x" + UiKit.Sayi(k.Adet) : "";
            float x = p.X + Satir + 14, taban = p.Y + Satir / 2 + 10;
            float sw = sayi == "" ? 0 : font.GetStringSize(sayi, HorizontalAlignment.Left, -1, 28).X + 12;
            string ad = k.Id == "" ? "Gold" : it?.Name ?? k.Id;
            if (k.Id == "") { Yaz(font, sayi, x, taban, 30, renk, a, En); Yaz(font, ad, x + sw + 4, taban, 26, UiTheme.Text, a, En); continue; }
            float yer = En - Satir - 14 - sw;
            int fs = 28;
            while (fs > 20 && font.GetStringSize(ad, HorizontalAlignment.Left, -1, fs).X > yer) fs--;
            float aw = Mathf.Min(yer, font.GetStringSize(ad, HorizontalAlignment.Left, -1, fs).X);
            Yaz(font, ad, x, taban, fs, renk, a, yer);
            if (sayi != "") Yaz(font, sayi, x + aw + 12, taban, 28, UiTheme.Text, a, -1);
        }
    }

    void Yaz(Font f, string t, float x, float y, int fs, Color c, float a, float en)
    {
        DrawStringOutline(f, new Vector2(x, y), t, HorizontalAlignment.Left, en, fs, 6, new Color(0, 0, 0, 0.8f * a));
        DrawString(f, new Vector2(x, y), t, HorizontalAlignment.Left, en, fs, new Color(c, a));
    }

    void ResimCiz(Kayit k, Vector2 c, float boy, float a)
    {
        var ikon = k.Id == "" ? null : GameDB.ItemIcon(k.Id);
        if (ikon == null) { HudArt.Icon(this, k.Id == "" ? "altin" : "canta", c, boy * 0.86f, new Color(1, 1, 1, a)); return; }
        DrawTextureRect(ikon, new Rect2(c - Vector2.One * boy / 2, Vector2.One * boy), false, new Color(1, 1, 1, a));
    }

    /// Resim yay çizerek Çanta düğmesine uçar; pencere açıkken yerinde söner.
    void Uc(Kayit k, Vector2 bas)
    {
        float t = Mathf.Clamp((k.T - Omur) / Ucus, 0, 1);
        if ((PencereAcik?.Invoke() ?? false) || Hedef?.Invoke() is not { } h || !h.IsVisibleInTree()) { ResimCiz(k, bas, Satir - 8, 1 - t); return; }
        var son = GetGlobalTransform().AffineInverse() * (h.GetGlobalRect().Position + new Vector2(h.Size.X / 2, h.Size.X / 2) * h.GetGlobalTransform().Scale);
        float e = t * t * (3 - 2 * t);
        var orta = (bas + son) / 2 + new Vector2(-160, 0);
        var yer = bas.Lerp(orta, e).Lerp(orta.Lerp(son, e), e);
        ResimCiz(k, yer, (Satir - 8) * (1 + 0.35f * Mathf.Sin(t * Mathf.Pi)) * (1 - 0.35f * t), t < 0.85f ? 1 : (1 - t) / 0.15f);
    }
}
