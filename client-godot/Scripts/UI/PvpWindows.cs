// Geçit listesi ve PvP penceresi (istemci 0.41.0).
// Geçit: her haritada bir geçit taşı; dokununca gidilebilecek haritalar listelenir, oyuncu seçer. Sınır Savaşı
// sürerken War Camp Area da listede çıkar (sunucu: server/internal/game/maps.go → gateEntries).
// PvP: şehirdeki PvP tüccarı (Ares) haftalık sıralamayı, puanını ve puanla alınan malları gösterir (pvp.go).

using System;
using Godot;
using Mmo.Net.Proto;

public partial class GateWindow : GameWindow
{
    GridContainer _izgara;
    Label _info;
    GateListResponse _last;

    public GateWindow() : base("Geçit", new Vector2(1720, 900))
    {
        _info = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        var liste = Scroll(Body);
        _izgara = UiKit.Add(liste, new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _izgara.AddThemeConstantOverride("h_separation", 18);
        _izgara.AddThemeConstantOverride("v_separation", 18);
        Action<GateListResponse> h = r =>
        {
            _last = r;
            if (!string.IsNullOrEmpty(r.Error))
            {
                GameUI.Instance?.Toast(r.Error);
                Close();
                return;
            }
            Refresh();
        };
        Listen(c => c.OnGateList += h, c => c.OnGateList -= h);
    }

    /// Listeyi sunucudan ister ve pencereyi açar.
    public void Request()
    {
        _last = null;
        Open();
        Client.GateList();
    }

    static readonly Color Iyi = new(0.45f, 0.85f, 0.45f), Kotu = new(1f, 0.42f, 0.36f), Turuncu = new(1f, 0.68f, 0.32f);

    /// Her yer resimli bir kart: karta dokununca oraya gidilir.
    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_izgara);
        if (_last == null)
        {
            _info.Text = "Liste yükleniyor…";
            return;
        }
        _info.Text = "Gitmek istediğin yere dokun.";
        // Görev için gelindiyse gidilecek harita en başta ve altın kenarlı.
        int hedef = OtoYuruyus.Instance?.GecitHedefi ?? 0;
        var sira = new System.Collections.Generic.List<GateListEntry>(_last.Entries);
        int hi = sira.FindIndex(x => x.MapId == hedef);
        if (hi > 0) { var h = sira[hi]; sira.RemoveAt(hi); sira.Insert(0, h); }
        int benim = Client.Me?.Level ?? 0;
        foreach (var e in sira)
        {
            int id = e.MapId;
            var k = new ResimliKart(id, new Vector2(530, 318))
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill, Baslik = e.Name, Not = e.Note ?? "", Disabled = !e.Available, One = id == hedef,
                Alt = e.MinLevel > 0 ? $"Seviye {e.MinLevel}-{e.MaxLevel}" : "",
            };
            if (id == hedef) k.Etiketler.Add(("Görevin burada", HudArt.Gold));
            if (!e.Available) k.Etiketler.Add(("Kapalı", UiTheme.TextDim));
            if (e.Event) k.Etiketler.Add(("Etkinlik", Turuncu));
            else if (e.Pvp) k.Etiketler.Add(("PvP", Kotu));
            // Seviyene göre: uygun bölge yeşil, erken gidilen kırmızı.
            else if (benim > 0 && e.MinLevel > 0)
            {
                if (benim < e.MinLevel - 2) k.Etiketler.Add(("Sana zor", Kotu));
                else if (benim <= e.MaxLevel) k.Etiketler.Add(("Seviyene uygun", Iyi));
            }
            if (e.Pvp || e.Event) k.Kenar = new Color(e.Event ? Turuncu : Kotu, 0.7f);
            k.Pressed += () =>
            {
                OtoYuruyus.Instance?.GecitUnut();
                Client.GateTravel(id);
                Close();
            };
            _izgara.AddChild(k);
        }
    }

    /// Denemeler için: örnek liste (geçidin yanında olmadan).
    public void DevGoster(GateListResponse r) { Ornek = true; _last = r; Open(); }
    public bool Ornek { get; private set; }
}

public partial class PvpWindow : GameWindow
{
    public ItemPopup Popup;
    VBoxContainer _list;
    Label _info;
    PvpRankingResponse _last;

    public PvpWindow() : base("PvP", new Vector2(1200, 900))
    {
        Kisi("pvp_tuccar");
        _info = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _list = Scroll(Body);
        Action<PvpRankingResponse> h = r =>
        {
            _last = r;
            Refresh();
        };
        Listen(c => c.OnPvpRanking += h, c => c.OnPvpRanking -= h);
    }

    /// Denemeler için: örnek sıralama.
    public void DevGoster(PvpRankingResponse r) { Ornek = true; Open(); _last = r; Refresh(); }
    public bool Ornek { get; private set; }

    public void Request()
    {
        Open();
        Client.PvpRanking();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_list);
        var r = _last;
        if (r == null)
        {
            _info.Text = "Yükleniyor…";
            return;
        }
        _info.Text = $"Bu hafta: {r.MyWeek} puan" + (r.MyRank > 0 ? $" ({r.MyRank}. sıra)" : "") +
                     $"   ·   Harcanabilir toplam: {r.MyTotal} puan\n" +
                     "Öbür ırktan birini yenmek 10 puan, yenilmek -5. Sıralama pazartesi sıfırlanır; haftanın ilk 10'u Gold ve bir haftalık unvan alır.";

        if (r.Shop.Count > 0)
        {
            UiKit.Label(_list, "PvP Tüccarı", UiTheme.FontNormal, UiTheme.Accent);
            foreach (var m in r.Shop)
            {
                var row = Row(_list, m.ItemId, 1, $"[color=#9fd8ff]{UiKit.Sayi(m.Price)} puan[/color]");
                string id = m.ItemId;
                long unit = m.Price, have = r.MyTotal;
                var def = GameDB.Item(id);
                // Yığılan eşyada (tılsım, parşömen...) adet sorulur.
                var b = SmallButton(row, "Al", () =>
                {
                    if (def != null && def.MaxStack > 1 && Popup != null)
                        Popup.ShowCount(id, unit, have, "puan", 100, n => Client.PvpBuy(id, n));
                    else Client.PvpBuy(id, 1);
                }, UiTheme.AccentDark);
                b.Disabled = r.MyTotal < m.Price;
            }
        }

        UiKit.Label(_list, "Haftanın sıralaması" + (DateTime.TryParse(r.Week, System.Globalization.CultureInfo.InvariantCulture, out var hafta) ? $" ({hafta.ToString("d MMMM", UiKit.Tr)} haftası)" : ""), UiTheme.FontNormal, UiTheme.Accent);
        if (r.Top.Count == 0) UiKit.Label(_list, "Bu hafta henüz puan yok.", UiTheme.FontSmall, UiTheme.TextDim);
        foreach (var e in r.Top)
            _list.AddChild(new SiralamaSatiri(e.Rank, e.Name, e.Class, $"{GameTexts.FactionName(e.Faction)} · Sv {e.Level}",
                UiKit.Sayi(e.Points) + " puan", e.Name == Client.World?.Character?.Name));
    }
}
