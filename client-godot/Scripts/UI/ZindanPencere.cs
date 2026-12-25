// Süreli zindan penceresi (Etkinlikler → Unutulmuş Mahzen → Aç): kurallar, ödüller, bugün kalan hak ve en iyi süre.
// Partide lider başlatır, tek oyuncu varsa kiralık üyeleriyle girer. Bütün denetim sunucuda (server/internal/game/zindan.go).

using System;
using System.Linq;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class ZindanPencere : GameWindow
{
    readonly Label _aciklama, _grup, _hak, _engel;
    readonly Button _gir, _cik;
    readonly VBoxContainer _liste;
    DungeonInfo _b;

    public ZindanPencere() : base("Zindan", new Vector2(1200, 900))
    {
        var kart = new PanelContainer();
        var sb = HudArt.DuzKutu(18, 0.9f, 16);
        sb.BgColor = new Color(0.07f, 0.085f, 0.125f, 0.95f);
        kart.AddThemeStyleboxOverride("panel", sb);
        Body.AddChild(kart);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 24);
        kart.AddChild(h);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", 6);
        h.AddChild(v);
        _aciklama = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.Text);
        _grup = UiKit.Label(v, "", UiTheme.FontSmall, HudArt.Gold);
        _hak = UiKit.Label(v, "", UiTheme.FontSmall - 2, UiTheme.TextDim);
        foreach (var l in new[] { _aciklama, _grup, _hak }) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var sag = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        h.AddChild(sag);
        _gir = SmallButton(sag, "Zindana gir", () => { Client.DungeonEnter(); Close(); }, new Color(0.2f, 0.5f, 0.25f));
        _cik = SmallButton(sag, "Zindandan çık", () => { Client.DungeonLeave(); Close(); }, new Color(0.55f, 0.18f, 0.12f));
        foreach (var b in new[] { _gir, _cik }) b.CustomMinimumSize = new Vector2(290, 92);
        _engel = UiKit.Label(Body, "", UiTheme.FontSmall, new Color(1f, 0.6f, 0.52f));
        _engel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _liste = Scroll(Body);
        Action<DungeonInfo> g = b => { _b = b; Yenile(); };
        Listen(c => c.OnDungeonInfo += g, c => c.OnDungeonInfo -= g);
    }

    public void Request()
    {
        _b = null;
        Open();
        Client.DungeonInfoReq();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var d = ZindanSahnesi.Tarif;
        ClearChildren(_liste);
        if (d != null)
        {
            TitleLabel.Text = d.Name;
            _aciklama.Text = d.Description;
            UiKit.Label(_liste, "Kurallar", UiTheme.FontSmall, UiTheme.Accent);
            UiKit.Kurallar(_liste, string.Join("\n",
                $"Giriş: {d.MinLevel}. seviyeden itibaren, günün her saatinde 1-{d.MaxPlayers} kişiyle girilir.",
                "Grup: partide lider başlatır, üyelere davet gider. Partin yoksa tek başına ya da kiralık üyelerinle girersin.",
                $"Odalar: {d.Rooms.Count} oda var. Odadaki bütün yaratıklar ölünce sonraki kapı açılır; sonda {d.BossName} bekler.",
                $"Süre: {d.Minutes} dakika, ilk kapı açılınca başlar. Ölürsen girişte dirilirsin, süre durmaz.",
                "Zorluk: yaratıklar grubun seviyesine uyar, kalabalık gruba daha dayanıklı çıkar."));
            UiKit.Label(_liste, "Ödüller", UiTheme.FontSmall, UiTheme.Accent);
            UiKit.Kurallar(_liste, string.Join("\n",
                $"Bitirme: {d.BossName} süre dolmadan yenilince {Esyalar(d.RewardItems)}.",
                $"Hızlı: {d.FastMinutes} dakikadan kısa sürede bitirene ek olarak {Esyalar(d.FastRewardItems)}.",
                $"Özel eşya: her ödüllü bitirişte %{d.WeaponChance:0.#} ihtimalle sınıfına uygun bir silah, %{d.AccessoryChance:0.#} ihtimalle yüzük. Bunlar yalnız burada çıkar, seviyene göre üç kademesi vardır.",
                $"Hazine: %{d.NecklaceChance:0.#} ihtimalle, gelen her hasarı azaltan kolye. Mahzenin en değerli eşyası.",
                "Yaratıklar: arada Upgrade Scroll düşürür, en çok Mezar Şövalyeleri.",
                $"Hak: günde {d.DailyRewards} kez ödül alınır. Sonra da oynanır; yaratıkların XP'si ve Gold'u sürer, kutu çıkmaz."));
        }
        Yenile();
    }

    /// Sunucudan gelen bilgi: düğmeler silinmeden yazılar yenilenir (basılan düğme yok olmasın).
    void Yenile()
    {
        if (!Visible) return;
        var b = _b;
        var d = ZindanSahnesi.Tarif;
        _cik.Visible = b is { Inside: true };
        _gir.Visible = !_cik.Visible;
        _gir.Disabled = b == null || b.Blocked != "";
        _engel.Text = b is { Inside: false } ? b.Blocked : "";
        _engel.Visible = _engel.Text != "";
        if (b == null || d == null) { _grup.Text = "Yükleniyor…"; _hak.Text = ""; return; }
        _grup.Text = b.Inside ? "Şu an zindandasın. Çıkarsan geri dönemezsin; boss yenilmeden çıkana ödül yok."
            : b.Hired > 0 ? $"Sen ve {b.Hired} kiralık üye gireceksiniz."
            : b.Players > 1 ? $"Partinle birlikte {b.Players} kişi gireceksiniz." : "Tek başına gireceksin.";
        _hak.Text = $"Bugün kalan ödül: {b.RewardsLeft} / {d.DailyRewards}" +
            (b.BestSeconds > 0 ? $"   ·   En iyi süren {b.BestSeconds / 60}:{b.BestSeconds % 60:00}" : "");
    }

    /// "gumus_kutu x1" → "Gümüş Kutu".
    static string Esyalar(System.Collections.Generic.IEnumerable<string> l) => string.Join(", ", l.Select(s =>
    {
        int i = s.LastIndexOf(" x", StringComparison.Ordinal);
        string kod = i > 0 ? s[..i] : s, adet = i > 0 ? s[(i + 2)..] : "1";
        string ad = GameDB.Item(kod)?.Name ?? kod;
        return adet == "1" ? ad : $"{adet} {ad}";
    }));
}
