// Karakter seçme ekranı: hesabın karakterleri kart olarak dizilir (hesap başı en fazla 3).
// Karta dokun = seç, seçili karta tekrar dokun veya "Oyuna Gir" = dünyaya gir.

using Godot;
using Mmo.Net.Proto;

public partial class CharacterSelectScreen : UiScreen
{
    HBoxContainer _slots;
    Label _account;
    Button _enter;

    protected override void Build()
    {
        var head = new VBoxContainer();
        AddChild(head);
        UiKit.Corner(head, 0.5f, 0f, new Vector2(0, 30), new Vector2(1200, 160));
        UiKit.Title(head, "Karakterini Seç", UiTheme.FontTitle - 8);
        _account = UiKit.Label(head, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);

        _slots = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _slots.AddThemeConstantOverride("separation", 40);
        AddChild(_slots);
        UiKit.CenterAt(_slots, 0.5f, 0.5f);

        var logout = UiKit.Button(this, "Çıkış Yap", () => Ui.Logout(), UiTheme.Danger);
        UiKit.Corner(logout, 0f, 1f, new Vector2(40, 40), new Vector2(320, 100));
        _enter = UiKit.Button(this, "Oyuna Gir", EnterSelected, UiTheme.AccentDark, UiTheme.FontLarge, 120);
        UiKit.Corner(_enter, 1f, 1f, new Vector2(40, 40), new Vector2(460, 120));
    }

    public override void OnShow()
    {
        _account.Text = "Hesap: " + Ui.Username;
        Rebuild();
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
        _enter.Disabled = Ui.FindCharacter(Ui.SelectedCharacterId) == null;
    }

    void MakeCharacterCard(CharacterSummary c)
    {
        bool selected = c.Id == Ui.SelectedCharacterId;
        var card = new Button { CustomMinimumSize = new Vector2(420, 500), FocusMode = FocusModeEnum.None };
        var style = UiTheme.Box(selected ? UiTheme.PanelLight : UiTheme.Panel);
        if (selected)
        {
            style.BorderColor = UiTheme.Accent;
            style.SetBorderWidthAll(5);
        }
        card.AddThemeStyleboxOverride("normal", style);
        card.AddThemeStyleboxOverride("hover", style);
        card.AddThemeStyleboxOverride("pressed", style);
        card.Pressed += () =>
        {
            if (Ui.SelectedCharacterId == c.Id) EnterSelected();
            else
            {
                Ui.SelectedCharacterId = c.Id;
                Rebuild();
            }
        };
        _slots.AddChild(card);

        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        card.AddChild(v);
        UiKit.Fill(v);

        // Sınıf rengindeki "portre" (model gelince buraya küçük resim konabilir).
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddChild(center);
        var portrait = new PanelContainer { CustomMinimumSize = new Vector2(180, 180), MouseFilter = MouseFilterEnum.Ignore };
        var ps = UiTheme.Box(GameTexts.ClassColor(c.Class), 0);
        ps.SetCornerRadiusAll(90);
        portrait.AddThemeStyleboxOverride("panel", ps);
        center.AddChild(portrait);
        var initial = UiKit.Label(portrait, c.Name.Length > 0 ? c.Name.Substring(0, 1).ToUpperInvariant() : "?", 90,
            Colors.White, HorizontalAlignment.Center);
        initial.VerticalAlignment = VerticalAlignment.Center;

        UiKit.Label(v, c.Name, UiTheme.FontLarge, null, HorizontalAlignment.Center);
        UiKit.Label(v, $"Seviye {c.Level}", UiTheme.FontNormal, UiTheme.TextDim, HorizontalAlignment.Center);
        UiKit.Label(v, GameTexts.ClassName(c.Class), UiTheme.FontNormal, UiTheme.TextDim, HorizontalAlignment.Center);
        UiKit.Label(v, GameTexts.FactionName(c.Faction), UiTheme.FontNormal, GameTexts.FactionColor(c.Faction), HorizontalAlignment.Center);
    }

    void MakeEmptyCard()
    {
        var card = UiKit.Button(_slots, "+\nYeni Karakter", () => Ui.Show(Ui.CharacterCreate), new Color(1, 1, 1, 0.06f), UiTheme.FontLarge);
        card.CustomMinimumSize = new Vector2(420, 500);
        card.AddThemeColorOverride("font_color", UiTheme.TextDim);
    }

    void EnterSelected()
    {
        if (Ui.FindCharacter(Ui.SelectedCharacterId) == null) return;
        Ui.EnterWorld(Ui.SelectedCharacterId);
    }

    public override void OnBack() => Ui.Logout();
}
