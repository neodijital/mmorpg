// Eşya takınca, çıkarınca, yükseltince ya da stat puanı verince karakterin değerlerinin nasıl değiştiği: karakterin
// ayağının altında "Saldırı 151 → 163 ▲12" kutucukları. Buff, seviye ve dövüşten gelen değişimler gösterilmez: yalnız oyuncunun
// kendi yaptığı işin sonucu.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class StatFarki : Control
{
    const float Sure = 2.6f;
    /// Takma/puan verme ile değerlerin gelmesi arasındaki en uzun süre (ms).
    const ulong Pencere = 1500;

    readonly record struct Deger(string Ad, string Ikon, double Eski, double Yeni, bool Yuzde);

    /// Konuşma kutusu: açıkken üstüne binilmez.
    public System.Func<Control> Konusan;

    PlayerState _son;       // son görülen değerler
    PlayerState _once;      // gösterilen farkın başlangıcı
    string _takili = "";
    ulong _ani;             // değerlerin değişmesini beklediğimiz an
    readonly List<Deger> _liste = new();
    float _t = Sure;

    static GameClient Client => NetworkManager.Instance.Client;

    /// Denemeler için: görünen kutucuklar.
    public string Gorunen => _t < Sure ? string.Join(", ", _liste.ConvertAll(d => $"{d.Ad} {d.Eski}->{d.Yeni}")) : "";

    public override void _EnterTree()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Client.OnInventory += Esya;
        Client.OnPlayerState += Durum;
        Client.OnGameData += Sifirla;
    }

    public override void _ExitTree()
    {
        if (NetworkManager.Instance == null) return;
        Client.OnInventory -= Esya;
        Client.OnPlayerState -= Durum;
        Client.OnGameData -= Sifirla;
    }

    void Sifirla(GameData _) { _son = _once = null; _takili = ""; _ani = 0; _t = Sure; QueueRedraw(); }

    void Esya(InventoryState inv)
    {
        var l = new List<string>();
        foreach (var e in inv.Equipped) l.Add($"{e.Slot}:{e.ItemId}+{e.Plus}");
        l.Sort();
        string k = string.Join("/", l);
        if (_takili != "" && k != _takili) Bekle();
        _takili = k == "" ? "-" : k;
    }

    void Bekle()
    {
        _ani = Time.GetTicksMsec();
        if (_t >= Sure || _once == null) _once = _son;   // art arda takılan parçaların farkı tek kutuda toplanır
        Karsilastir();                                   // değerler eşya haberinden önce geldiyse
    }

    PlayerState _onceki;

    void Durum(PlayerState ps)
    {
        if (Client.InDuel) { _son = _onceki = _once = null; _ani = 0; return; }
        var eski = _son;
        _onceki = eski;
        _son = ps.Clone();
        if (eski == null) return;
        if (ps.Level != eski.Level) { _ani = 0; _once = null; return; }
        if (ps.FreePoints < eski.FreePoints) { _ani = Time.GetTicksMsec(); if (_t >= Sure || _once == null) _once = eski; }
        Karsilastir();
    }

    void Karsilastir()
    {
        if (_ani == 0 || Time.GetTicksMsec() - _ani > Pencere || _son == null) return;
        var a = _once ?? _onceki;
        if (a == null) return;
        if (Ayni(a, _son) && _onceki != null && !Ayni(_onceki, _son)) a = _once = _onceki;
        var y = new List<Deger>();
        void Ekle(string ad, string ikon, double e, double n, bool yuzde = false) { if (System.Math.Abs(n - e) >= 0.5) y.Add(new Deger(ad, ikon, e, n, yuzde)); }
        Ekle("Saldırı", "st_saldiri", a.Attack, _son.Attack);
        Ekle("Defans", "st_defans", a.Armor, _son.Armor);
        Ekle("Can", "st_can", a.MaxHp, _son.MaxHp);
        Ekle("Mana", "st_mana", a.MaxMp, _son.MaxMp);
        Ekle("Kritik", "st_kritik", System.Math.Round(a.CritChance * 100), System.Math.Round(_son.CritChance * 100), true);
        if (y.Count == 0) return;
        _liste.Clear();
        _liste.AddRange(y);
        _t = _t < Sure ? Mathf.Min(_t, 0.15f) : 0;
        QueueRedraw();
    }

    static bool Ayni(PlayerState a, PlayerState b) =>
        a.Attack == b.Attack && a.Armor == b.Armor && a.MaxHp == b.MaxHp && a.MaxMp == b.MaxMp && Mathf.Abs(a.CritChance - b.CritChance) < 0.005f;

    public override void _Process(double delta)
    {
        if (_t >= Sure) return;
        _t += Mathf.Min((float)delta, 0.1f);
        if (_t >= Sure) _once = null;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_t >= Sure || _liste.Count == 0) return;
        var font = UiYazi.Kalin;
        const int fs = 32;
        const float boy = 68, ara = 14, ic = 18, ikon = 40;
        float a = Mathf.Min(1, _t / 0.15f) * Mathf.Clamp((Sure - _t) / 0.35f, 0, 1);
        float En(string s) => font.GetStringSize(s, HorizontalAlignment.Left, -1, fs).X;
        var parca = new List<(string sol, string sag, bool iyi, float en, string ik)>();
        float top = 0;
        foreach (var d in _liste)
        {
            // Sayı eski değerden yenisine sayarak gider.
            float g = Mathf.Clamp((_t - 0.1f) / 0.5f, 0, 1);
            double simdi = System.Math.Round(d.Eski + (d.Yeni - d.Eski) * (1 - (1 - g) * (1 - g)));
            string on = d.Yuzde ? "%" : "";
            string sol = $"{d.Ad}  {on}{UiKit.Sayi((long)simdi)}";
            bool iyi = d.Yeni > d.Eski;
            string sag = UiKit.Sayi((long)System.Math.Round(System.Math.Abs(d.Yeni - d.Eski)));
            // Genişlik son sayıya göre: sayarken kutu oynamaz.
            float en = ic * 2 + ikon + 10 + System.Math.Max(En($"{d.Ad}  {on}{UiKit.Sayi((long)d.Yeni)}"), En($"{d.Ad}  {on}{UiKit.Sayi((long)d.Eski)}")) + 40 + En(sag);
            parca.Add((sol, sag, iyi, en, d.Ikon));
            top += en;
        }
        top += ara * (parca.Count - 1);
        // Dar ekranda sığsın.
        float olcek = Mathf.Min(1, (Size.X - 20) / top) * (1 + 0.12f * (1 - Mathf.Min(1, _t / 0.15f)));
        // Biri konuşurken kutusunun sağında durur ("Atla"yı örtmesin).
        float orta = Size.X / 2;
        if (Konusan?.Invoke() is { Visible: true } k) orta = Mathf.Max(orta, k.GetGlobalRect().End.X - GlobalPosition.X + 16 + top * olcek / 2);
        DrawSetTransform(new Vector2(orta, Size.Y / 2), 0, Vector2.One * olcek);
        float x = -top / 2;
        foreach (var (sol, sag, iyi, en, ik) in parca)
        {
            var renk = iyi ? new Color(0.5f, 0.92f, 0.5f) : new Color(1f, 0.45f, 0.4f);
            HudArt.RoundRect(this, new Rect2(x, -boy / 2, en, boy), new Color(0.03f, 0.04f, 0.07f, 0.88f * a), 14, new Color(renk, 0.75f * a), 2);
            HudArt.Icon(this, ik, new Vector2(x + ic + ikon / 2, 0), ikon, new Color(HudArt.Gold, a), mono: true);
            DrawString(font, new Vector2(x + ic + ikon + 10, fs * 0.36f), sol, HorizontalAlignment.Left, -1, fs, new Color(UiTheme.Text, a));
            float sx = x + en - ic - En(sag);
            DrawString(font, new Vector2(sx, fs * 0.36f), sag, HorizontalAlignment.Left, -1, fs, new Color(renk, a));
            var o = new Vector2(sx - 16, 0);
            float yon = iyi ? -1 : 1;
            DrawColoredPolygon(new[] { o + new Vector2(0, 10 * yon), o + new Vector2(-10, -7 * yon), o + new Vector2(10, -7 * yon) }, new Color(renk, a));
            x += en + ara;
        }
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
