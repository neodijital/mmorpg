// PartyWindow'un parçası (partial): "Parti Ara" sayfası. İlan koy, ilandaki partiye katıl ya da arayan oyuncuyu davet et
// (sunucu: server/internal/game/party_board.go). Liste açıkken 5 saniyede bir yenilenir.

using System;
using Godot;
using Google.Protobuf;
using Mmo.Net.Proto;

public partial class PartyWindow
{
    static readonly Color Yesil = new Color(0.2f, 0.5f, 0.25f);

    bool _ara;
    Button _sekmePartim, _sekmeAra, _ilanDugme, _ilanKaldir;
    Control _davetSatiri, _ilanSatiri;
    LineEdit _ilanYazi;

    void SekmeKur()
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        Body.AddChild(h);
        _sekmePartim = UiKit.Button(h, "Partim", () => AraGoster(false), null, UiTheme.FontSmall, 70);
        _sekmeAra = UiKit.Button(h, "Parti Ara", () => AraGoster(true), null, UiTheme.FontSmall, 70);
        _sekmePartim.CustomMinimumSize = _sekmeAra.CustomMinimumSize = new Vector2(280, 70);
    }

    void IlanSatiriKur()
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        Body.AddChild(h);
        _ilanSatiri = h;
        _ilanYazi = UiKit.Input(h, "ne yapacaksın? örn. kurt görevi (boş da olur)", 60, false, UiTheme.FontSmall, 84);
        _ilanYazi.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ilanYazi.TextSubmitted += _ => IlanKoy();
        _ilanDugme = UiKit.Button(h, "İlan Koy", IlanKoy, Yesil, UiTheme.FontNormal, 84);
        _ilanDugme.CustomMinimumSize = new Vector2(230, 84);
        _ilanKaldir = UiKit.Button(h, "Kaldır", () => { _ilanYazi.Text = ""; Client.PartyBoardSend(PartyBoardAction.BoardRemove); }, UiTheme.Danger, UiTheme.FontNormal, 84);
        _ilanKaldir.CustomMinimumSize = new Vector2(170, 84);
    }

    /// Sayfayı değiştir (deneme aracı da kullanır).
    public void AraGoster(bool ara)
    {
        _ara = ara;
        _poll = 0;
        _shown = null;
        Refresh();
    }

    public void IlanKoy(string yazi) { _ilanYazi.Text = yazi; IlanKoy(); }

    void IlanKoy()
    {
        _ilanYazi.ReleaseFocus();
        Client.PartyBoardSend(PartyBoardAction.BoardPost, _ilanYazi.Text.Trim());
    }

    void SekmeYaz()
    {
        UiKit.SetButtonColor(_sekmePartim, _ara ? UiTheme.Button : UiTheme.AccentDark);
        UiKit.SetButtonColor(_sekmeAra, _ara ? UiTheme.AccentDark : UiTheme.Button);
        _davetSatiri.Visible = !_ara;
        _ilanSatiri.Visible = _ara;
    }

    void AraYenile()
    {
        var b = Client.Board;
        // JSON yerine ikili karşılaştırma: bkz. ListKey.
        string key = "ara|" + (b == null ? "" : Convert.ToBase64String(b.ToByteArray()));
        if (key == _shown) return;
        _shown = key;
        ClearChildren(_list);
        _leave.Visible = false;
        _head.Visible = true;
        _rules.Text = "Partinin ilanına \"Katıl\" deyince hemen girersin. Yalnız olana \"Davet et\" deyince ona sorulur.";
        if (b == null)
        {
            _head.Text = "Yükleniyor…";
            return;
        }
        bool koyabilir = b.PostBlocked == "";
        _ilanSatiri.Visible = koyabilir || b.Posted;
        _ilanDugme.Text = b.Posted ? "Değiştir" : "İlan Koy";
        _ilanDugme.Disabled = !koyabilir;
        _ilanKaldir.Visible = b.Posted;
        _head.Text = b.Posted ? "İlanın yayında" + (b.Note != "" ? $": {b.Note}" : "") : koyabilir ? (b.Entries.Count > 0 ? $"{b.Entries.Count} ilan" : "") : b.PostBlocked;
        if (b.Entries.Count == 0)
            UiKit.BosDurum(_list, "parti", "Şu an başka ilan yok", koyabilir && !b.Posted
                ? "İlk ilanı sen koy: seni gören oyuncular davet yollar. Beklerken \"Partim\" sayfasından kiralık üye de alabilirsin."
                : "Yeni ilan gelince burada görünür.");
        foreach (var e in b.Entries) IlanSatiri(e);
    }

    void IlanSatiri(PartyBoardEntry e)
    {
        bool parti = e.Members > 1;
        string baslik = $"{e.Name}  ·  Sv {e.Level} {GameTexts.ClassName(e.Class)}  ·  " + (parti ? $"parti {e.Members}/{PartyFrame.MaxMembers}" : "partisi yok");
        string alt = (e.Note != "" ? $"\"{e.Note}\"  ·  " : "") + $"{e.MapName}  ·  Sv {e.MinLevel}-{e.MaxLevel}";
        var h = HireCard(e.Class, baslik, alt, false);
        if (e.Blocked != "")
        {
            var n = UiKit.Label(h, e.Blocked, UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Right);
            n.CustomMinimumSize = new Vector2(230, 0);
            n.VerticalAlignment = VerticalAlignment.Center;
            return;
        }
        long id = e.CharacterId;
        var d = UiKit.Button(h, parti ? "Katıl" : "Davet et", () => Client.PartyBoardSend(PartyBoardAction.BoardJoin, "", id), Yesil, UiTheme.FontSmall, 70);
        d.CustomMinimumSize = new Vector2(190, 70);
        d.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }
}
