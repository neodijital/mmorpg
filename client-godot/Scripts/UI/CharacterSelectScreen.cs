// Karakter seçme ekranı: solda hesabın karakterleri (hesap başı en fazla 3), ortada seçilenin 3B görünüşü
// (takılı eşyalarıyla, parmakla çevrilir). Karta dokun = seç; "Oyuna Gir" ya da seçili karta tekrar dokun = gir.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterSelectScreen : UiScreen
{
    VBoxContainer _slots;
    Label _account;
    Button _enter;
    KarakterVitrin _vitrin;

    protected override void Build()
    {
        var head = new VBoxContainer();
        AddChild(head);
        UiKit.Corner(head, 0f, 0f, new Vector2(50, 30), new Vector2(600, 150));
        UiKit.Title(head, "Karakterini Seç", UiTheme.FontTitle - 14).HorizontalAlignment = HorizontalAlignment.Left;
        _account = UiKit.Disli(UiKit.Label(head, "", UiTheme.FontSmall));

        _slots = new VBoxContainer();
        _slots.AddThemeConstantOverride("separation", 20);
        AddChild(_slots);
        UiKit.Corner(_slots, 0f, 0f, new Vector2(50, 200), new Vector2(600, 640));

        var logout = UiKit.Button(this, "Çıkış Yap", () => Ui.Logout(), null, UiTheme.FontNormal, 90);
        UiKit.Corner(logout, 0f, 1f, new Vector2(50, 40), new Vector2(300, 90));
        var hesap = UiKit.Button(this, "Hesap", () => Ui.Hesap.Ac(), null, UiTheme.FontNormal, 90);
        UiKit.Corner(hesap, 0f, 1f, new Vector2(370, 40), new Vector2(280, 90));
        _enter = UiKit.Button(this, "Oyuna Gir", EnterSelected, UiTheme.AccentDark, UiTheme.FontLarge, 130);
        UiKit.Corner(_enter, 1f, 1f, new Vector2(50, 40), new Vector2(480, 130));
        VisibilityChanged += () => { if (!Visible) VitriniKaldir(); };
    }

    /// Çekilen yüzler: karakter ve görünen eşyası → resim. Ekran yeniden açılınca tekrar çekilmez.
    readonly Dictionary<string, Texture2D> _yuzler = new();
    bool _yuzCekiyor;

    static string YuzAnahtari(CharacterSummary c)
    {
        string k = $"{c.Id}/{c.Class}/{c.Faction}";
        foreach (var e in c.Equipped) if (e.Slot != EquipSlot.EquipWeapon) k += $"/{e.Slot}:{e.ItemId}";
        return k;
    }

    /// Eksik yüzleri sırayla çeker: aynı anda tek küçük sahne kurulur.
    async void YuzleriCek()
    {
        if (_yuzCekiyor) return;
        _yuzCekiyor = true;
        try
        {
            foreach (var c in new List<CharacterSummary>(Ui.Characters?.Characters ?? new()))
            {
                string k = YuzAnahtari(c);
                if (_yuzler.ContainsKey(k)) continue;
                var resim = await YuzPortre.YuzuCek(this, c.Class, c.Faction, c.Equipped);
                if (!IsInstanceValid(this) || !Visible) return;
                if (resim == null) continue;
                _yuzler[k] = resim;
                foreach (var kart in _slots.FindChildren("*", "Control", true, false)) ((Control)kart).QueueRedraw();
            }
        }
        finally { _yuzCekiyor = false; }
    }

    /// Vitrin yalnız ekran açıkken durur: oyundayken modeli ve kendi 3B dünyası bellekte kalmasın.
    void VitriniKaldir()
    {
        _vitrin?.QueueFree();
        _vitrin = null;
    }

    public override void OnShow()
    {
        _account.Text = "Hesap: " + Ui.Username;
        Rebuild();
        YuzleriCek();
    }

    void Rebuild()
    {
        foreach (var c in _slots.GetChildren()) c.QueueFree();
        var list = Ui.Characters;
        int max = list != null && list.MaxCharacters > 0 ? list.MaxCharacters : 3;
        int count = list?.Characters.Count ?? 0;
        for (int i = 0; i < max; i++)
        {
            if (i < count) MakeCharacterCard(list.Characters[i]);
            else MakeEmptyCard();
        }
        var secili = Ui.FindCharacter(Ui.SelectedCharacterId);
        _enter.Disabled = secili == null;
        if (secili == null) { VitriniKaldir(); return; }
        if (_vitrin == null)
        {
            _vitrin = new KarakterVitrin(kaide: true);
            AddChild(_vitrin);
            MoveChild(_vitrin, 0);
            UiKit.Fill(_vitrin);
            _vitrin.OffsetLeft = 680;
            _vitrin.OffsetRight = -200;
            _vitrin.KaideyiSigdir();
        }
        _vitrin.Goster(secili.Class, secili.Faction, secili.Equipped);
        _vitrin.Duzelt(-12);
    }

    void MakeCharacterCard(CharacterSummary c)
    {
        bool selected = c.Id == Ui.SelectedCharacterId;
        var card = new Button { CustomMinimumSize = new Vector2(600, 196), FocusMode = FocusModeEnum.None };
        var style = UiTheme.Box(selected ? UiTheme.PanelLight : new Color(UiTheme.Panel, 0.85f));
        if (selected)
        {
            style.BorderColor = UiTheme.Accent;
            style.SetBorderWidthAll(5);
        }
        foreach (var hal in new[] { "normal", "hover", "pressed" }) card.AddThemeStyleboxOverride(hal, style);
        card.Pressed += () =>
        {
            if (Ui.SelectedCharacterId == c.Id) EnterSelected();
            else
            {
                Ses.Cal("dokun");
                Ui.SelectedCharacterId = c.Id;
                Rebuild();
            }
        };
        _slots.AddChild(card);

        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 26);
        card.AddChild(UiKit.Fill(h));
        h.OffsetLeft = 26;
        h.OffsetRight = -20;

        // Karakterin gerçek yüzü (takılı kaskıyla); çekilene kadar sınıfın simgesi.
        string anahtar = YuzAnahtari(c);
        var portrait = new Control { CustomMinimumSize = new Vector2(150, 150), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        portrait.Draw += () => HudArt.Portrait(portrait, portrait.Size / 2, 66, c.Class, c.Level, _yuzler.GetValueOrDefault(anahtar));
        h.AddChild(portrait);

        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 2);
        h.AddChild(v);
        UiKit.Label(v, c.Name, UiTheme.FontLarge);
        UiKit.Label(v, $"Seviye {c.Level}  •  {GameTexts.ClassName(c.Class)}", UiTheme.FontNormal, UiTheme.TextDim);
        UiKit.Label(v, GameTexts.FactionName(c.Faction), UiTheme.FontSmall, GameTexts.FactionColor(c.Faction));
    }

    void MakeEmptyCard()
    {
        var card = UiKit.Button(_slots, "+  Yeni Karakter", () => Ui.Show(Ui.CharacterCreate), new Color(UiTheme.Panel, 0.6f), UiTheme.FontLarge);
        card.CustomMinimumSize = new Vector2(600, 196);
        card.AddThemeColorOverride("font_color", UiTheme.TextDim);
    }

    void EnterSelected()
    {
        if (Ui.FindCharacter(Ui.SelectedCharacterId) == null) return;
        Ui.EnterWorld(Ui.SelectedCharacterId);
    }

    public override void OnBack() => Ui.Logout();
}
