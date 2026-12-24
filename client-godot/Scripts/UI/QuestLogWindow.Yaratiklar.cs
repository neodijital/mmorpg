// Görevler penceresinin dördüncü sekmesi: Yaratıklar (Ptolemaios'un Yaratık Defteri). Canavarlar yaşadıkları haritaya göre
// bölümlenir; her bölüm açılıp kapanır, resimler yalnız açık bölümde yüklenir. Kesilmiş canavarın adı, notu ve sayısı
// görünür; kesilmemişin yalnız gölgesi. Notlar hikaye.yaml'dan (Story.beasts), sayılar BeastBook'tan gelir.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class QuestLogWindow
{
    sealed class DefterBolumu
    {
        public string Ad;
        public int Harita;   // MapDef.id; -1: dünya bossları, -2: yeri belli olmayanlar
        public readonly List<StoryBeast> Turler = new();
    }

    const int BossBolumu = -1, YersizBolum = -2;
    Control _acikBaslik;
    int? _acikDefter;   // açık bölümün haritası; null: henüz seçilmedi (bulunulan harita açılır)

    /// Yaratıklar sekmesiyle aç; sayılar sunucudan yeniden istenir.
    public void OpenBeasts()
    {
        _sekme = Sekme.Yaratiklar;
        Client.AskBeastBook();
        Open();
    }

    /// Defterin bir bölümünü açar ve başlığını listenin üstüne getirir.
    public async void DefterAc(int harita)
    {
        _acikDefter = harita;
        Refresh();
        // Satırlar yerleşince (iki kare sonra) kaydır.
        for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(_acikBaslik) && _sekme == Sekme.Yaratiklar && _list.GetParent() is ScrollContainer kaydir)
            kaydir.ScrollVertical = (int)_acikBaslik.Position.Y;
    }

    public void OnBeastBook(BeastBook _)
    {
        if (_sekme == Sekme.Yaratiklar) Yenile();
    }

    static List<DefterBolumu> DefterBolumleri()
    {
        var hepsi = new List<DefterBolumu>();
        DefterBolumu Bul(int harita, string ad)
        {
            var b = hepsi.Find(x => x.Harita == harita);
            if (b == null) hepsi.Add(b = new DefterBolumu { Harita = harita, Ad = ad });
            return b;
        }
        foreach (var y in GameDB.Hikaye.Beasts)
        {
            var mon = GameDB.Monster(y.Id);
            if (mon == null) continue;
            if (mon.Boss) { Bul(BossBolumu, "Dünya Bossları").Turler.Add(y); continue; }
            MapDef yer = null;
            foreach (var m in GameDB.Maps)
            {
                foreach (var s in m.Spawns) if (s.MonsterId == y.Id) { yer = m; break; }
                if (yer != null) break;
            }
            Bul(yer?.Id ?? YersizBolum, yer?.Name ?? "Etkinlikler").Turler.Add(y);
        }
        foreach (var b in hepsi) b.Turler.Sort((x, y) => EnDusukSeviye(x.Id).CompareTo(EnDusukSeviye(y.Id)));
        // Haritalar sırasıyla, sonra bosslar, en sonda yalnız etkinlikte çıkanlar.
        static int Sira(DefterBolumu b) => b.Harita == BossBolumu ? int.MaxValue - 1 : b.Harita == YersizBolum ? int.MaxValue : b.Harita;
        hepsi.Sort((a, b) => Sira(a).CompareTo(Sira(b)));
        return hepsi;
    }

    int Kesilen(string id) => Client.Beasts != null && Client.Beasts.Kills.TryGetValue(id, out int n) ? n : 0;

    void RefreshBeasts()
    {
        _reset.Visible = false;
        if (Client.Beasts == null)
        {
            _summary.Text = "";
            UiKit.Label(_list, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        var bolumler = DefterBolumleri();
        int bilinen = 0, toplam = 0;
        foreach (var b in bolumler)
            foreach (var y in b.Turler) { toplam++; if (Kesilen(y.Id) > 0) bilinen++; }
        _summary.Text = $"Haritacı Ptolemaios'un notları · {bilinen}/{toplam} yaratık. İlk kez kestiğin yaratığın sayfası açılır.";

        if (_acikDefter == null)
        {
            var lp = LocalPlayer.Instance;
            int burasi = lp != null ? GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z)?.Id ?? 0 : 0;
            _acikDefter = bolumler.Exists(b => b.Harita == burasi) ? burasi : bolumler.Count > 0 ? bolumler[0].Harita : 0;
        }
        foreach (var b in bolumler) DefterBolumuYap(b);
    }

    void DefterBolumuYap(DefterBolumu b)
    {
        bool acik = _acikDefter == b.Harita;
        int bilinen = b.Turler.FindAll(y => Kesilen(y.Id) > 0).Count;
        bool tamam = bilinen == b.Turler.Count;
        var bas = UiKit.Add(_list, new HBoxContainer { MouseFilter = MouseFilterEnum.Pass });
        bas.AddThemeConstantOverride("separation", 16);
        var ad = UiKit.Label(bas, b.Ad, UiTheme.FontNormal, tamam ? Done : HudArt.Gold);
        ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ad.VerticalAlignment = VerticalAlignment.Center;
        var sayi = UiKit.Label(bas, (tamam ? "✓ " : "") + $"{bilinen}/{b.Turler.Count}", UiTheme.FontSmall, tamam ? Done : UiTheme.TextDim);
        sayi.AutowrapMode = TextServer.AutowrapMode.Off;
        sayi.VerticalAlignment = VerticalAlignment.Center;
        var ac = SmallButton(bas, acik ? "Kapat" : "Aç", () => { if (acik) { _acikDefter = 0; Refresh(); } else DefterAc(b.Harita); }, acik ? null : UiTheme.AccentDark);
        ac.CustomMinimumSize = new Vector2(150, 0);
        ac.MouseFilter = MouseFilterEnum.Pass;
        if (!acik) return;
        _acikBaslik = bas;

        var izgara = UiKit.Add(_list, new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
        izgara.AddThemeConstantOverride("h_separation", 14);
        izgara.AddThemeConstantOverride("v_separation", 14);
        foreach (var y in b.Turler) izgara.AddChild(YaratikKarti(y));
    }

    Control YaratikKarti(StoryBeast y)
    {
        int n = Kesilen(y.Id);
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.Fill, MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(n > 0 ? UiTheme.PanelLight : new Color(0.07f, 0.075f, 0.09f, 0.95f), 14);
        sb.BorderColor = n > 0 ? new Color(HudArt.Gold, 0.55f) : new Color(0.24f, 0.26f, 0.3f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);
        var row = UiKit.Add(card, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        row.AddThemeConstantOverride("separation", 16);

        string yol = $"res://Arayuz/yaratiklar/{y.Id}.jpg";
        UiKit.Add(row, new TextureRect
        {
            Texture = ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null, CustomMinimumSize = new Vector2(150, 150),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore,
            Modulate = n > 0 ? Colors.White : new Color(0.16f, 0.17f, 0.2f),
        });
        var v = UiKit.Add(row, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        v.AddThemeConstantOverride("separation", 4);
        UiKit.Label(v, n > 0 ? GameDB.Monster(y.Id).Name : "?", UiTheme.FontSmall + 2, n > 0 ? UiTheme.Text : UiTheme.TextDim);
        UiKit.Label(v, YaratikSeviyesi(y.Id) + (n > 0 ? $"{n} kez kestin" : "Henüz kesmedin"), UiTheme.FontSmall - 4, n > 0 ? HudArt.Gold : UiTheme.TextDim);
        if (n > 0) UiKit.Label(v, y.Text, UiTheme.FontSmall - 4, UiTheme.TextDim);
        return card;
    }

    static int EnDusukSeviye(string id)
    {
        foreach (var m in GameDB.Maps)
            foreach (var s in m.Spawns) if (s.MonsterId == id) return s.MinLevel;
        return 0;
    }

    /// "Sv 8-9 · "; sürekli doğmayan canavarda (boss, etkinlik) boş.
    static string YaratikSeviyesi(string id)
    {
        foreach (var m in GameDB.Maps)
            foreach (var s in m.Spawns)
                if (s.MonsterId == id && s.MinLevel > 0)
                    return s.MaxLevel > s.MinLevel ? $"Sv {s.MinLevel}-{s.MaxLevel} · " : $"Sv {s.MinLevel} · ";
        return "";
    }
}
