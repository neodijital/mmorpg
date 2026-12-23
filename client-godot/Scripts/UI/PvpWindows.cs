// Geçit listesi ve PvP penceresi (istemci 0.41.0).
// Geçit: her haritada bir geçit taşı; dokununca gidilebilecek haritalar listelenir, oyuncu seçer. Sınır Savaşı
// sürerken War Camp Area da listede çıkar (sunucu: server/internal/game/maps.go → gateEntries).
// PvP: şehirdeki PvP tüccarı (Ares) haftalık sıralamayı, puanını ve puanla alınan malları gösterir (pvp.go).

using System;
using Godot;
using Mmo.Net.Proto;

public partial class GateWindow : GameWindow
{
    VBoxContainer _list;
    Label _info;
    GateListResponse _last;

    public GateWindow() : base("Geçit", new Vector2(1100, 860))
    {
        _info = UiKit.Label(Body, "Gitmek istediğin yeri seç.", UiTheme.FontSmall, UiTheme.TextDim);
        _list = Scroll(Body);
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

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_list);
        if (_last == null)
        {
            _info.Text = "Liste yükleniyor…";
            return;
        }
        _info.Text = "Gitmek istediğin yeri seç.";
        // Görev için gelindiyse gidilecek harita en üstte ve vurgulu.
        int hedef = OtoYuruyus.Instance?.GecitHedefi ?? 0;
        var sira = new System.Collections.Generic.List<GateListEntry>(_last.Entries);
        int hi = sira.FindIndex(x => x.MapId == hedef);
        if (hi > 0) { var h = sira[hi]; sira.RemoveAt(hi); sira.Insert(0, h); }
        foreach (var e in sira)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            _list.AddChild(row);
            var text = new RichTextLabel
            {
                BbcodeEnabled = true, FitContent = true, ScrollActive = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            };
            text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 4);
            string col = e.Event ? "#ffb060" : e.Pvp ? "#ff7a6a" : "#ffe3a0";
            string lv = e.MinLevel > 0 ? $"  [color=#9fd8ff]Sv {e.MinLevel}-{e.MaxLevel}[/color]" : "";
            if (e.MapId == hedef) lv += "  [color=#7ee07e]Görevin burada[/color]";
            string note = string.IsNullOrEmpty(e.Note) ? "" : $"\n[color=#a0a4ad]{UiKit.EscapeBb(e.Note)}[/color]";
            text.Text = $"[color={col}]{UiKit.EscapeBb(e.Name)}[/color]{lv}{note}";
            row.AddChild(text);
            int id = e.MapId;
            var b = SmallButton(row, e.Available ? "Git" : "Kapalı", () =>
            {
                OtoYuruyus.Instance?.GecitUnut();
                Client.GateTravel(id);
                Close();
            }, e.Available ? UiTheme.AccentDark : UiTheme.Danger);
            b.Disabled = !e.Available;
        }
    }
}

public partial class PvpWindow : GameWindow
{
    public ItemPopup Popup;
    VBoxContainer _list;
    Label _info;
    PvpRankingResponse _last;

    public PvpWindow() : base("PvP", new Vector2(1200, 900))
    {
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
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 16);
                _list.AddChild(row);
                var text = new RichTextLabel
                {
                    BbcodeEnabled = true, FitContent = true, ScrollActive = false,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
                };
                text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 4);
                text.Text = $"{GameDB.ColoredName(m.ItemId)}  [color=#9fd8ff]{m.Price} puan[/color]";
                row.AddChild(text);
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

        UiKit.Label(_list, $"Haftanın sıralaması ({r.Week})", UiTheme.FontNormal, UiTheme.Accent);
        if (r.Top.Count == 0) UiKit.Label(_list, "Bu hafta henüz puan yok.", UiTheme.FontSmall, UiTheme.TextDim);
        foreach (var e in r.Top)
            UiKit.Label(_list, $"{e.Rank}. {e.Name}  ·  {GameTexts.FactionName(e.Faction)}  ·  Sv {e.Level}  ·  {e.Points} puan",
                UiTheme.FontSmall + 2, e.Rank <= 3 ? UiTheme.Accent : Colors.White);
    }
}
