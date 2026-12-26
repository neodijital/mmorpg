// Parti: aynı ırktan en fazla 8 kişi birlikte canavar keser (sunucu: server/internal/game/party.go).
//  - PartyInvitePanel : sana gelen davet (Kabul / Reddet), süre dolunca kapanır.
//  - PartyFrame       : HUD'da üyelerin adı, seviyesi, HP/MP'si; lider ★, sıradaki ganimet ◆. Satıra dokun = üyeyi hedef al (iyileştirmek için).
//  - PartyWindow      : Menü → Parti. İsimle davet, üye listesi, lider için "Lider yap" / "Çıkar", "Partiden ayrıl".
//    "Parti Ara" sayfası: ilan koy, ilana katıl (PartyWindow.Ara.cs; sunucu: party_board.go).
//    Gerçek partisi olmayan oyuncu burada kiralık üye tutar (sunucu: server/internal/game/kiralik.go).
// Ganimet sandığa düşmez: sırayla yakındaki üyelerin çantasına girer. XP ve Gold yakındakilere bölünür.

using System;
using System.Collections.Generic;
using Godot;
using Google.Protobuf;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class PartyInvitePanel : DavetPaneli
{
    string _kim;

    public PartyInvitePanel() : base("parti", "Parti Daveti", new Color(0.5f, 0.82f, 1f), "Ganimet sırayla üyelerin çantasına düşer; XP ve Gold yakındakilere bölünür.") { }

    public void Show(PartyInvite inv)
    {
        _kim = inv.FromName;
        Goster(inv.Members > 1
            ? $"{inv.FromName} seni partisine çağırıyor ({inv.Members}/{PartyFrame.MaxMembers} kişi)."
            : $"{inv.FromName} seninle parti kurmak istiyor.", inv.ExpiresMs);
    }

    protected override void Cevapla(bool kabul) => NetworkManager.Instance.Client.ReplyParty(_kim, kabul);
}

/// HUD'daki parti listesi (partide değilsen görünmez).
public partial class PartyFrame : VBoxContainer
{
    public static int MaxMembers = 8;
    /// Satır boyu: beş kişiye kadar rahat okunur; kalabalık partide liste skill yuvalarına inmesin diye sıkışır.
    public const float RowHeight = 60, SikRowHeight = 46;
    public const int GenisSinir = 5;
    readonly List<PartyRow> _rows = new List<PartyRow>();
    GameClient Client => NetworkManager.Instance.Client;

    public PartyFrame()
    {
        AddThemeConstantOverride("separation", 4);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Set(PartyState st)
    {
        if (st != null && st.MaxMembers > 0) MaxMembers = st.MaxMembers;
        int n = st?.Members.Count ?? 0;
        Visible = n > 0;
        while (_rows.Count < n)
        {
            var r = new PartyRow();
            r.Pressed += () => OnRowPressed(r);
            AddChild(r);
            _rows.Add(r);
        }
        AddThemeConstantOverride("separation", n <= GenisSinir ? 4 : 2);
        uint me = Client.MyEntityId;
        int mapId = Client.World?.Character?.MapId ?? 0;
        for (int i = 0; i < _rows.Count; i++)
        {
            // Yedi satırdan fazlası skill yuvalarının üstüne biner: tam partide kendi satırın yazılmaz (canın sol üstte zaten var).
            _rows[i].Visible = i < n && !(n > 7 && st.Members[i].EntityId == me);
            _rows[i].CustomMinimumSize = new Vector2(PartyRow.Width, n <= GenisSinir ? RowHeight : SikRowHeight);
            if (i < n) _rows[i].Set(st.Members[i], st.Members[i].EntityId == me, st.ShareRange);
        }
    }

    void OnRowPressed(PartyRow r)
    {
        var m = r.Member;
        if (m == null) return;
        if (WorldView.Instance != null && WorldView.Instance.TryGet(m.EntityId, out var e))
            PlayerCombat.Instance?.Select(e); // dost oyuncuyu hedef al (iyileştirmek için)
        else if (m.EntityId != Client.MyEntityId)
            GameUI.Instance?.Toast($"{m.Name} görüş alanında değil");
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // Mesafe göstergesi (uzakta mı?) kendi konumuma göre değişince satır yeniden çizilir.
        foreach (var r in _rows) if (r.Visible) r.UzaklikDenetle();
    }
}

/// Parti listesindeki bir üye: sınıf renginde şerit, ad ve seviye, HP ve MP çubukları.
public partial class PartyRow : Button
{
    public const float Width = 310;
    public PartyMember Member { get; private set; }
    bool _me;
    float _range;

    public PartyRow()
    {
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(Width, PartyFrame.RowHeight);
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" })
            AddThemeStyleboxOverride(s, new StyleBoxEmpty());
    }

    public void Set(PartyMember m, bool me, float range)
    {
        Member = m;
        _me = me;
        _range = range;
        QueueRedraw();
    }

    bool Far()
    {
        var lp = LocalPlayer.Instance;
        if (Member == null || _me || lp == null || Member.Position == null || _range <= 0) return false;
        var a = lp.GlobalPosition;
        return new Vector2(a.X - Member.Position.X, a.Z - Member.Position.Z).Length() > _range;
    }

    bool _uzakCizildi;
    public void UzaklikDenetle() { if (Far() != _uzakCizildi) QueueRedraw(); }

    public override void _Draw()
    {
        var m = Member;
        if (m == null) return;
        _uzakCizildi = Far();
        var r = new Rect2(Vector2.Zero, Size);
        bool down = GetDrawMode() == DrawMode.Pressed;
        var cc = GameTexts.ClassColor(m.Class);
        // Canı azalan üye kırmızı çerçeveyle öne çıkar (Şifacı kime bakacağını görsün).
        bool tehlike = m.Online && !m.Dead && m.MaxHp > 0 && m.Hp < m.MaxHp * Olaylar.TehlikeOrani;
        if (tehlike) HudArt.RoundRect(this, r, new Color(0.3f, 0.04f, 0.04f, 0.88f), 10, new Color(1f, 0.32f, 0.26f), 3);
        else HudArt.RoundRect(this, r, new Color(0.04f, 0.05f, 0.08f, down ? 0.92f : 0.8f), 10, _me ? new Color(HudArt.Gold, 0.7f) : new Color(1, 1, 1, 0.12f), _me ? 2 : 1);
        DrawRect(new Rect2(4, 6, 6, Size.Y - 12), cc);

        bool off = !m.Online, dead = m.Dead, far = Far();
        float dim = off || dead ? 0.5f : 1f;
        bool sik = CustomMinimumSize.Y < PartyFrame.RowHeight;
        float y1 = sik ? 20 : 25;
        int fs = sik ? 20 : 23;
        var font = UiYazi.Kalin;
        string name = (m.Leader ? "★ " : "") + m.Name;
        string lvl = $"Sv {m.Level}";
        var nameCol = new Color(m.Leader ? HudArt.Gold : Colors.White, dim);
        // Adın başında sınıf simgesi (balta savaşçı, bıçak çevik, şapka büyücü, şifa sağlıkçı).
        Simge.SinifRozeti(this, m.Class, new Vector2(28, sik ? 13 : 17), sik ? 21 : 25, dim);
        DrawStringOutline(font, new Vector2(46, y1), name, HorizontalAlignment.Left, Size.X - 146, fs, 4, new Color(0, 0, 0, 0.8f));
        DrawString(font, new Vector2(46, y1), name, HorizontalAlignment.Left, Size.X - 146, fs, nameCol);
        string status = off ? "koptu" : dead ? "ölü" : far ? "uzakta" : lvl;
        var stCol = off || dead ? UiTheme.Error : far ? new Color(0.9f, 0.75f, 0.4f) : UiTheme.TextDim;
        DrawString(font, new Vector2(Size.X - 112, y1 - 1), status, HorizontalAlignment.Right, 98, fs - 3, stCol);
        if (m.NextLoot)
        {
            // Sıradaki ganimet bu üyeye düşecek.
            var c = new Vector2(Size.X - 8, 12);
            DrawColoredPolygon(new[] { c + new Vector2(0, -7), c + new Vector2(6, 0), c + new Vector2(0, 7), c + new Vector2(-6, 0) },
                new Color(0.45f, 0.85f, 1f));
        }

        float bx = 18, bw = Size.X - 28;
        float hp = m.MaxHp > 0 ? Mathf.Clamp((float)m.Hp / m.MaxHp, 0, 1) : 0;
        float mp = m.MaxMp > 0 ? Mathf.Clamp((float)m.Mp / m.MaxMp, 0, 1) : 0;
        var hpR = new Rect2(bx, sik ? 26 : 33, bw, sik ? 11 : 14);
        DrawRect(hpR, new Color(0, 0, 0, 0.6f));
        if (hp > 0) DrawRect(new Rect2(hpR.Position, new Vector2(bw * hp, hpR.Size.Y)), new Color(0.82f, 0.16f, 0.14f, dim));
        var mpR = new Rect2(bx, sik ? 39 : 49, bw, sik ? 5 : 6);
        DrawRect(mpR, new Color(0, 0, 0, 0.6f));
        if (mp > 0) DrawRect(new Rect2(mpR.Position, new Vector2(bw * mp, mpR.Size.Y)), new Color(0.2f, 0.42f, 0.92f, dim));
    }
}

/// Menü → Parti: davet, üye listesi, lider işlemleri, ayrılma.
public partial class PartyWindow : GameWindow
{
    LineEdit _name;
    VBoxContainer _list;
    Label _rules, _head;
    Button _leave;
    double _poll;
    string _shown; // çizilen listenin içeriği: parti durumu saniyede bir gelir, aynıysa düğmeler yeniden kurulmaz

    public PartyWindow() : base("Parti", new Vector2(1240, 900))
    {
        SekmeKur();
        _rules = UiKit.Label(Body, "", UiTheme.FontSmall - 2, UiTheme.TextDim);
        var row = _davetSatiri = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        Body.AddChild(row);
        _name = UiKit.Input(row, "oyuncunun adı", 16, false, UiTheme.FontNormal, 84);
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name.TextSubmitted += _ => Invite();
        var inv = UiKit.Button(row, "Davet Et", Invite, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 84);
        inv.CustomMinimumSize = new Vector2(260, 84);
        IlanSatiriKur();
        _head = UiKit.Label(Body, "", UiTheme.FontNormal, UiTheme.Accent);
        _list = Scroll(Body, 380);
        _leave = UiKit.Button(Body, "Partiden Ayrıl", () => Client.PartyLeave(), UiTheme.Danger, UiTheme.FontNormal, 84);
        // Ağ aboneliği pencerenin kendisinde (silinince Listen bırakır; önceden HudScreen yapıyordu).
        Action<PartyState> onParty = _ => Yenile();
        Listen(c => c.OnPartyState += onParty, c => c.OnPartyState -= onParty);
        Action<HireInfo> onHire = _ => Yenile();
        Listen(c => c.OnHireInfo += onHire, c => c.OnHireInfo -= onHire);
        Action<PartyBoard> onBoard = _ => Yenile();
        Listen(c => c.OnPartyBoard += onBoard, c => c.OnPartyBoard -= onBoard);
        VisibilityChanged += () => { _poll = 0; _shown = null; };
    }

    void Invite()
    {
        string n = (_name.Text ?? "").Trim();
        if (n.Length == 0)
        {
            GameUI.Instance?.Toast("Davet edeceğin oyuncunun adını yaz (ya da oyuncuyu seçip üstteki ad kutusundan \"Partiye davet\" de)");
            return;
        }
        Client.PartyInviteByName(n);
        _name.Text = "";
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // Açılınca ve açıkken arada bir: fiyat, kalan süre, botların gelebilir olması değişir.
        _poll -= delta;
        if (_poll <= 0)
        {
            _poll = 5;
            if (_ara) Client.PartyBoardSend(PartyBoardAction.BoardList);
            else Client.HireInfoReq();
        }
        TickConfirm();
    }

    string ListKey(PartyState st, HireInfo hi)
    {
        var sb = new System.Text.StringBuilder(_armed);
        if (st != null)
            foreach (var m in st.Members)
                sb.Append($"|{m.CharacterId},{m.Name},{m.Level},{m.Online},{m.Dead},{m.Leader},{m.NextLoot}");
        // Mesajın kendisi yazılmaz: protobuf'un ToString'i JSON'dur, ilk çağrısı pencereyi 80 ms geciktiriyordu.
        sb.Append('|').Append(hi == null ? "" : Convert.ToBase64String(hi.ToByteArray())).Append('|').Append((Client.Me?.Gold ?? 0) >= (hi?.Price ?? 0));
        if (hi != null) foreach (var b in hi.Bots) sb.Append('|').Append(Left(b.ExpiresMs));
        return sb.ToString();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        SekmeYaz();
        if (_ara) { AraYenile(); return; }
        var st = Client.Party;
        var c = Client.World?.Character;
        string key = ListKey(st, Client.Hire);
        if (key == _shown) return;
        _shown = key;
        string race = c != null ? GameTexts.FactionName(c.Faction) : "";
        float range = st?.ShareRange > 0 ? st.ShareRange : 60;
        bool inParty = Client.InParty;
        _rules.Text = !inParty
            ? $"Partide değilsin. Adını yaz ya da oyuncuyu seçip \"Partiye davet\" de; yalnız kendi ırkından ({race}), en fazla {PartyFrame.MaxMembers} kişi."
            : $"Eşyalar {range:0} m içindeki üyelerin çantasına sırayla girer (◆ sıradaki), çantası dolu olan atlanır. " +
              "XP ve Gold yakındakilere bölünür; kalabalık parti biraz fazla XP alır.";
        ClearChildren(_list);
        _leave.Visible = inParty;
        if (!inParty)
        {
            bool hired = Client.Hire?.Bots.Count > 0;
            _head.Text = hired ? "Partinde kiralık üyelerin var" : "";
            _head.Visible = hired;
            HireSection(Client.Hire);
            return;
        }
        _head.Visible = true;
        long myChar = c?.Id ?? 0;
        bool iLead = false;
        foreach (var m in st.Members) if (m.Leader && m.CharacterId == myChar) iLead = true;
        _head.Text = $"Üyeler {st.Members.Count}/{PartyFrame.MaxMembers}" + (iLead ? "  ·  lider sensin" : "");
        foreach (var m in st.Members) MemberRow(m, m.CharacterId == myChar, iLead);
    }

    void MemberRow(PartyMember m, bool me, bool iLead)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(me ? new Color(0.22f, 0.19f, 0.10f, 0.97f) : UiTheme.PanelLight, 12);
        sb.SetCornerRadiusAll(10);
        card.AddThemeStyleboxOverride("panel", sb);
        _list.AddChild(card);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        card.AddChild(h);
        string state = !m.Online ? " · bağlantı yok" : m.Dead ? " · ölü" : "";
        ClassIcon(h, m.Class);
        var l = UiKit.Label(h, $"{(m.Leader ? "★ " : "")}{m.Name}   Sv {m.Level} {GameTexts.ClassName(m.Class)}{state}{(m.NextLoot ? "   ◆ sıradaki ganimet" : "")}",
            UiTheme.FontSmall, m.Leader ? HudArt.Gold : UiTheme.Text);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.VerticalAlignment = VerticalAlignment.Center;
        if (iLead && !me)
        {
            long id = m.CharacterId;
            var lead = UiKit.Button(h, "Lider yap", () => Client.PartyMakeLeader(id), UiTheme.Button, UiTheme.FontSmall, 70);
            lead.CustomMinimumSize = new Vector2(190, 70);
            var kick = UiKit.Button(h, "Çıkar", () => Client.PartyKick(id), UiTheme.Danger, UiTheme.FontSmall, 70);
            kick.CustomMinimumSize = new Vector2(150, 70);
        }
    }

    // ---------------- Kiralık üyeler ----------------

    static string Left(long expiresMs)
    {
        long m = Math.Max(1, (expiresMs - SunucuSaati.SimdiMs) / 60000);
        return m >= 60 ? $"{m / 60} saat {m % 60} dk" : $"{m} dk";
    }

    void HireSection(HireInfo hi)
    {
        if (hi == null) return;
        UiKit.Label(_list, $"Kiralık üyeler {hi.Bots.Count}/{hi.Max}", UiTheme.FontNormal, UiTheme.Accent);
        UiKit.Label(_list, (hi.MaxLevel > 0 ? $"Seninle aynı seviyede gelir (en fazla {hi.MaxLevel})" : "Seninle aynı seviyede gelir") +
                           ", sen saldırınca saldırır; XP, Gold ve ganimet hep senin. " +
                           $"PvP haritasına, savaşa, etkinliğe gelmez. Ölen {hi.ReturnSeconds} saniye sonra döner.", UiTheme.FontSmall - 2, UiTheme.TextDim);
        if (hi.Away != "" && hi.Bots.Count > 0) UiKit.Label(_list, hi.Away, UiTheme.FontSmall, UiTheme.Error);
        foreach (var b in hi.Bots)
        {
            var (id, wait) = (b.Id, b.Waiting);
            string state = wait ? "bekliyor" : b.Present ? "yanında" : hi.Away != "" ? "gelemiyor" : "dönüyor";
            var h = HireCard(b.Class, $"{b.Name}  ·  {state}", $"Kalan süre: {Left(b.ExpiresMs)} (beklerken de işler)", true);
            var btn = UiKit.Button(h, wait ? "Çağır" : "Beklet", () => Client.HireWait(id, !wait),
                wait ? new Color(0.2f, 0.5f, 0.25f) : UiTheme.Button, UiTheme.FontSmall, 70);
            btn.CustomMinimumSize = new Vector2(190, 70);
        }
        if (hi.Bots.Count >= hi.Max) return;
        if (hi.Blocked != "")
        {
            if (hi.Blocked != hi.Away || hi.Bots.Count == 0) UiKit.Label(_list, hi.Blocked, UiTheme.FontSmall, UiTheme.Error);
            return;
        }
        bool enough = (Client.Me?.Gold ?? 0) >= hi.Price;
        UiKit.Label(_list, $"Bir üye {hi.Hours} saatliğine {Gold(hi.Price)}" + (enough ? "" : " (Gold yetmiyor)"),
            UiTheme.FontSmall, enough ? UiTheme.Text : UiTheme.Error);
        // Teklifler yan yana ikişer: hepsi kaydırmadan görünsün.
        var teklif = UiKit.Add(_list, new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
        teklif.AddThemeConstantOverride("h_separation", 12);
        teklif.AddThemeConstantOverride("v_separation", 12);
        foreach (var o in hi.Offers)
        {
            string kind = o.Kind;
            var h = HireCard(o.Class, o.Name, o.Description, false, teklif);
            Confirm(h, "kirala:" + kind, "Kirala", () => Client.HireMember(kind), new Color(0.5f, 0.38f, 0.12f), 180).Disabled = !enough;
        }
    }

    /// Kiralık üye satırı: sınıf simgesi, ad, açıklama; düğme sağa eklenir.
    HBoxContainer HireCard(CharacterClass cls, string title, string text, bool mine, Container liste = null)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(mine ? new Color(0.22f, 0.19f, 0.10f, 0.97f) : UiTheme.PanelLight, 12);
        sb.SetCornerRadiusAll(10);
        card.AddThemeStyleboxOverride("panel", sb);
        (liste ?? _list).AddChild(card);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 14);
        card.AddChild(h);
        ClassIcon(h, cls);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        v.AddThemeConstantOverride("separation", 0);
        h.AddChild(v);
        UiKit.Label(v, title, UiTheme.FontSmall, UiTheme.Text);
        UiKit.Label(v, text, UiTheme.FontSmall - 4, UiTheme.TextDim);
        return h;
    }

    static void ClassIcon(Control parent, CharacterClass cls)
    {
        if (Simge.Sinif(cls) is Texture2D sinif)
            parent.AddChild(new TextureRect
            {
                Texture = sinif, CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = GameTexts.ClassColor(cls).Lightened(0.25f), MouseFilter = MouseFilterEnum.Ignore,
            });
    }
}
