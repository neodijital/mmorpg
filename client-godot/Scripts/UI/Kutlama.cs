// Ekranın üst ortasında kısa duyurular: seviye atlama, görev bitti, yeni skill, nadir eşya. Sırayla gösterilir, dokunmayı
// engellemez, savaşı örtmez (hedef kutusunun altında ince bir şerit). Can azalınca ekranın kenarları kızarır.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class Kutlama : Control
{
    record Duyuru(string Baslik, string Alt, Color Renk, float Sure, bool Buyuk, float Kay = 0);

    const float Giris = 0.22f, Cikis = 0.35f;
    readonly Queue<Duyuru> _sira = new();
    Duyuru _acik;
    float _t;
    Control _serit;
    Label _baslik, _alt;
    TextureRect _tehlike;
    float _tehlikeA;
    bool _tehlikede;

    /// Görünen duyurunun başlığı (yoksa boş). Denemeler için.
    public string Gorunen => _acik?.Baslik ?? "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        // Kenar kızarması: ortası boş, kenara doğru kırmızı (ışınsal geçişli doku, tek dörtgen).
        var g = new Gradient { Offsets = new[] { 0f, 0.62f, 1f }, Colors = new[] { new Color(0.8f, 0, 0, 0), new Color(0.8f, 0, 0, 0), new Color(0.75f, 0.02f, 0.02f, 0.75f) } };
        _tehlike = UiKit.Fill(new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 1f), Width = 128, Height = 128 },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore, Visible = false,
        });
        AddChild(_tehlike);

        _serit = new Control { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        AddChild(_serit);
        UiKit.Corner(_serit, 0.5f, 0f, new Vector2(0, 205), new Vector2(1100, 150));
        // Yanlara doğru sönen koyu zemin ve altında altın çizgi.
        // Büyük duyuruda (seviye, bölüm sonu) yazının arkasında yayılan altın ışık.
        _isik = new Control { MouseFilter = MouseFilterEnum.Ignore, Visible = false, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
        _isik.Draw += IsikCiz;
        _serit.AddChild(_isik);
        _serit.AddChild(Gecis(new Color(0, 0, 0, 0.62f), 0, 150));
        _cizgi = Gecis(HudArt.Gold, 146, 4);
        _serit.AddChild(_cizgi);
        _baslik = UiKit.Baslik(UiKit.Label(_serit, "", 60, HudArt.Gold, HorizontalAlignment.Center));
        _alt = UiKit.Label(_serit, "", UiTheme.FontNormal - 2, UiTheme.Text, HorizontalAlignment.Center);
        foreach (var l in new[] { _baslik, _alt })
        {
            l.AutowrapMode = TextServer.AutowrapMode.Off;
            l.AddThemeConstantOverride("outline_size", 8);
            l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            l.AnchorRight = 1;
            l.VerticalAlignment = VerticalAlignment.Center;
        }
        _baslik.OffsetTop = 6; _baslik.OffsetBottom = 88;
        _alt.OffsetTop = 88; _alt.OffsetBottom = 140;

        var o = Olaylar.Instance;
        o.SeviyeAtladi += Seviye;
        o.GorevBitti += Gorev;
        o.GunlukHazir += Gunluk;
        o.EsyaGeldi += Esya;
        o.CanAzaldi += Tehlike;
    }

    /// Kenarı yumuşakça sıfıra inen ışık lekesi.
    static readonly GradientTexture2D Hale = new()
    {
        Gradient = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0.3f), new Color(1, 1, 1, 0) } },
        Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 128, Height = 128,
    };

    TextureRect _cizgi;
    Control _isik;

    /// Ortadan yayılan altın ışık ve yavaşça dönen ışınlar.
    void IsikCiz()
    {
        var c = new Vector2(550, 60);
        float ac = 1 - Mathf.Pow(1 - Mathf.Min(1, _t / 0.7f), 3);
        float r = 340 * ac;
        _isik.DrawTextureRect(Hale, new Rect2(c.X - r, c.Y - r, 2 * r, 2 * r), false, new Color(1f, 0.72f, 0.25f, 0.5f));
        for (int i = 0; i < 14; i++)
        {
            float a = Mathf.Tau * i / 14 + _t * 0.22f, en = i % 2 == 0 ? 0.075f : 0.045f, boy = (i % 2 == 0 ? 360 : 280) * ac;
            var renk = new Color(1f, 0.8f, 0.4f, 0.2f);
            _isik.DrawPolygon(new[] { c, c + Vector2.FromAngle(a - en) * boy, c + Vector2.FromAngle(a + en) * boy },
                new[] { renk, new Color(renk, 0), new Color(renk, 0) });
        }
    }

    static TextureRect Gecis(Color c, float y, float boy)
    {
        var g = new Gradient { Offsets = new[] { 0f, 0.28f, 0.72f, 1f }, Colors = new[] { new Color(c, 0), c, c, new Color(c, 0) } };
        var t = new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = g, Width = 256, Height = 1 }, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore,
        };
        t.AnchorRight = 1;
        t.OffsetTop = y; t.OffsetBottom = y + boy;
        return t;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete || Olaylar.Instance is not { } o) return;
        o.SeviyeAtladi -= Seviye;
        o.GorevBitti -= Gorev;
        o.GunlukHazir -= Gunluk;
        o.EsyaGeldi -= Esya;
        o.CanAzaldi -= Tehlike;
    }

    // ---------------- Olaylar ----------------

    static readonly System.Globalization.CultureInfo Tr = new("tr-TR");

    public void Seviye(int seviye, List<SkillDef> acilan)
    {
        var alt = new List<string>();
        foreach (var sk in acilan) alt.Add("Yeni skill: " + sk.Name);
        int puan = NetworkManager.Instance.Client.Me?.FreePoints ?? 0;
        if (puan > 0) alt.Add($"{puan} stat puanın var");
        Goster(new Duyuru($"SEVİYE {seviye}", string.Join("  ·  ", alt), HudArt.Gold, 3f, true));
    }

    void Gorev(MapQuestInfo q)
    {
        string odul = q.RewardXp > 0 ? $"+{q.RewardXp.ToString("N0", Tr)} XP" : "";
        if (q.RewardGold > 0) odul += (odul != "" ? "  ·  " : "") + $"+{q.RewardGold.ToString("N0", Tr)} Gold";
        Goster(new Duyuru("Görev tamam: " + q.Name, odul, new Color(0.62f, 0.9f, 0.55f), 2.2f, false));
        if (q.Step == q.Steps) Goster(new Duyuru("Bölüm bitti!", q.ChainName, HudArt.Gold, 2.6f, true));
    }

    /// Bir başarımın basamağı tamamlandı.
    public void Basarim(AchievementUnlocked a)
    {
        var d = GameDB.Basarim(a.Id);
        if (d == null || a.Step < 1 || a.Step > d.Steps.Count) return;
        var s = d.Steps[a.Step - 1];
        string alt = d.Description.Replace("{n}", UiKit.Sayi(s.Need)) + $"  ·  +{s.Points} puan";
        if (s.Title != "") alt = $"Yeni unvan: {s.Title}  ·  Menü → Görevler → Başarımlar";
        Goster(new Duyuru("Başarım: " + d.Name, alt, new Color(0.95f, 0.82f, 0.45f), 2.8f, s.Title != ""));
        Ses.Cal(s.Title != "" ? "nadir" : "basari", -3);
    }

    void Gunluk(QuestInfo q) =>
        Goster(new Duyuru("Günlük görev hazır", q.Name + ": ödülünü Kâhya'dan al", new Color(0.62f, 0.9f, 0.55f), 2.4f, false));

    void Esya(string id, int adet)
    {
        // Yalnız takılabilen nadir ve unique eşya duyurulur; kutu ve demirci kendi efektini gösterir.
        var it = GameDB.Item(id);
        if (it == null || it.EquipSlot == EquipSlot.EquipNone || !(it.Rare || it.Unique) || (RevealFx.Instance?.Busy ?? false)) return;
        Goster(new Duyuru(it.Name, it.Unique ? "Unique eşya buldun!" : "Nadir eşya buldun!", GameDB.NameColor(it), 2.6f, false));
    }

    public void Tehlike(bool t)
    {
        _tehlikede = t;
        if (!t) return;
        _tehlike.Visible = true;
        // Çentikli telefonda da ekranın kenarına kadar: güvenli alanın payı kadar taşar.
        var (yer, ekran) = (GetGlobalRect(), GetViewportRect().Size);
        (_tehlike.OffsetLeft, _tehlike.OffsetTop) = (-yer.Position.X, -yer.Position.Y);
        (_tehlike.OffsetRight, _tehlike.OffsetBottom) = (ekran.X - yer.End.X, ekran.Y - yer.End.Y);
    }

    /// Kale Savaşı'nın duyuruları (KalePanel).
    /// kay: şerit bu kadar aşağıda (hedef kutusunun altında) çıkar.
    public void Duyur(string baslik, string alt, Color renk, float kay = 0) => Goster(new Duyuru(baslik, alt, renk, 2.4f, false, kay));

    void Goster(Duyuru d)
    {
        // Oyuncu uzun süre bakmadıysa eski duyurular birikmesin.
        if (_sira.Count >= 5) _sira.Dequeue();
        _sira.Enqueue(d);
    }

    // ---------------- Her kare ----------------

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f);
        if (_tehlike.Visible)
        {
            float nabiz = 0.75f + 0.25f * Mathf.Sin(Time.GetTicksMsec() / 230f);
            _tehlikeA = Mathf.MoveToward(_tehlikeA, _tehlikede ? 1f : 0f, dt * 3f);
            _tehlike.Modulate = new Color(1, 1, 1, _tehlikeA * nabiz);
            if (_tehlikeA <= 0) _tehlike.Visible = false;
        }
        if (_acik == null)
        {
            if (_sira.Count == 0 || WorldBuilder.YuklemeEkraniAcik) return;
            _acik = _sira.Dequeue();
            _t = 0;
            _baslik.Text = _acik.Baslik;
            _alt.Text = _acik.Alt;
            _baslik.AddThemeFontSizeOverride("font_size", _acik.Buyuk ? 72 : 46);
            _baslik.AddThemeColorOverride("font_color", _acik.Renk);
            _baslik.OffsetBottom = _acik.Alt == "" ? 146 : 88;
            (_serit.OffsetTop, _serit.OffsetBottom) = (205 + _acik.Kay, 355 + _acik.Kay);
            _serit.PivotOffset = new Vector2(550, 75);
            _isik.Visible = _acik.Buyuk;
            _serit.Visible = true;
        }
        _t += dt;
        if (_isik.Visible) _isik.QueueRedraw();
        float son = _acik.Sure;
        // Sırada bekleyen varsa biraz çabuk geç.
        if (_sira.Count > 0) son *= 0.7f;
        float a = Mathf.Min(1f, _t / Giris) * Mathf.Clamp((son - _t) / Cikis, 0f, 1f);
        float g = Mathf.Min(1f, _t / Giris);
        float s = 1f + (1f - g) * (_acik.Buyuk ? 0.35f : 0.12f);
        _serit.Scale = new Vector2(s, s);
        _serit.Modulate = new Color(1, 1, 1, a);
        if (_t < son) return;
        _serit.Visible = false;
        _acik = null;
    }
}
