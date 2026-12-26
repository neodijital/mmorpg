// Nöbet Kulesi'nin göstergesi: üst ortada kat, kalan süre, kalan yaratık; altında alınan lütuflar ve haftanın laneti.
// Durum sunucudan saniyede bir gelir (TowerState); süre arada istemcide akar. Dokunmayı engellemez.

using Godot;
using Mmo.Net.Proto;

public partial class KuleGostergesi : Control
{
    public const float W = 620, H = 104, LutufBoy = 50;
    TowerState _st;
    ulong _geldi;
    int _enCok = 1, _katSn = 75;

    public KuleGostergesi() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    float Kalan => _st == null ? 0 : Mathf.Max(0, _st.LeftMs / 1000f - (Time.GetTicksMsec() - _geldi) / 1000f);

    public void Set(TowerState st)
    {
        _st = st;
        _geldi = Time.GetTicksMsec();
        Visible = st != null && st.Phase != 4;
        var d = KuleSahnesi.Tarif;
        if (st != null && d != null) _katSn = Mathf.Max(1, st.Boss ? d.BossSeconds : d.FloorSeconds);
        _enCok = Mathf.Max(1, st?.Total ?? 1);
        QueueRedraw();
    }

    public override void _Process(double delta) { if (Visible) QueueRedraw(); }

    public override void _Draw()
    {
        if (_st == null) return;
        bool dovus = _st.Phase == 1, bekci = _st.Boss;
        var altin = bekci ? new Color(1f, 0.42f, 0.24f) : HudArt.Gold;
        DrawStyleBox(HudArt.PanelBox(8, 0.82f), new Rect2(0, 0, W, H));

        // Solda kat madalyonu.
        var c = new Vector2(58, H / 2);
        HudArt.Orb(this, c, 44, new Color(0.10f, 0.07f, 0.04f), bekci ? new Color(0.45f, 0.12f, 0.08f) : new Color(0.34f, 0.24f, 0.10f));
        HudArt.GoldRing(this, c, 46);
        HudArt.Text(this, Mathf.Max(1, _st.Floor + (_st.Phase is 0 or 3 ? 1 : 0)).ToString(), c - new Vector2(0, 5), 44, new Color(1f, 0.92f, 0.7f), 8);
        HudArt.Text(this, "KAT", c + new Vector2(0, 25), 17, altin, 4);

        float x0 = 120, x1 = W - 20, kalan = Kalan;
        string bas = _st.Phase switch
        {
            0 => "Nöbet başlıyor", 2 => "Kat temiz", 3 => "Sıradaki kat geliyor", _ => bekci ? "BEKÇİ" : _st.Belt,
        };
        Yaz(bas, new Vector2(x0, 38), 28, altin);
        int sn = Mathf.CeilToInt(kalan);
        bool az = dovus && sn <= 15;
        string sure = $"{sn / 60}:{sn % 60:00}";
        var f = UiYazi.Kalin;
        float en = f.GetStringSize(sure, HorizontalAlignment.Left, -1, 34).X;
        var sr = az ? new Color(1f, 0.42f, 0.34f, 0.7f + 0.3f * Mathf.Sin(Time.GetTicksMsec() / 110f)) : UiTheme.Text;
        Yaz(sure, new Vector2(x1 - en, 40), 34, sr);
        // Süre çubuğu ve kalan yaratıklar.
        DrawRect(new Rect2(x0, 50, x1 - x0, 9), new Color(0, 0, 0, 0.6f));
        if (dovus) DrawRect(new Rect2(x0, 50, (x1 - x0) * Mathf.Clamp(kalan / _katSn, 0, 1), 9), az ? new Color(0.95f, 0.3f, 0.22f) : altin);
        if (dovus)
            for (int i = 0; i < _enCok; i++)
            {
                var p = new Vector2(x0 + 12 + i * 28, 80);
                bool sag = i < _st.Alive;
                DrawCircle(p, 9, new Color(0, 0, 0, 0.6f));
                DrawCircle(p, 7, sag ? new Color(0.92f, 0.28f, 0.2f) : new Color(0.35f, 0.75f, 0.38f));
            }
        string sag2 = _st.BestFloor > 0 ? $"Rekor {_st.BestFloor}" : "İlk nöbet";
        float en2 = UiYazi.Metin.GetStringSize(sag2, HorizontalAlignment.Left, -1, 22).X;
        Yaz(sag2, new Vector2(x1 - en2, 88), 22, UiTheme.TextDim);

        // Lütuflar.
        float bx = LutufBoy / 2 + 2, by = H + LutufBoy / 2 + 10;
        foreach (var y in _st.Boons)
        {
            if (Lutuf.Tanim(y.Id) is not { } b) continue;
            var o = new Vector2(bx, by);
            var renk = Lutuf.Renk(b);
            DrawCircle(o, LutufBoy / 2, Lutuf.NadirRengi(b.Rarity));
            DrawCircle(o, LutufBoy / 2 - 3, renk.Darkened(0.62f));
            if (Lutuf.Simgesi(y.Id) is { } t) DrawTextureRect(t, new Rect2(o - Vector2.One * 17, Vector2.One * 34), false, new Color(1, 0.98f, 0.92f));
            if (y.Count > 1) HudArt.Text(this, y.Count.ToString(), o + new Vector2(16, 14), 23, HudArt.Gold, 6);
            bx += LutufBoy + 6;
            if (bx > W) { bx = LutufBoy / 2 + 2; by += LutufBoy + 6; }
        }
    }

    void Yaz(string s, Vector2 p, int boy, Color c)
    {
        var f = boy >= 28 ? UiYazi.Kalin : UiYazi.Metin;
        DrawStringOutline(f, p, s, HorizontalAlignment.Left, -1, boy, 6, new Color(0, 0, 0, 0.85f));
        DrawString(f, p, s, HorizontalAlignment.Left, -1, boy, c);
    }
}
