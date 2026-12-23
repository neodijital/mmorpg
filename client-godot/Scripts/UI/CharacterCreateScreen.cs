// Karakter oluşturma: solda sınıf (4), sağda ırk (2) ve ad, ortada seçilenin 3B görünüşü (parmakla çevrilir).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterCreateScreen : UiScreen
{
    static readonly CharacterClass[] Classes =
        { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
    static readonly Faction[] Factions = { Faction.First, Faction.Second };

    LineEdit _name;
    Label _error, _classDesc, _factionDesc;
    Button _back;
    Control _orta;
    KarakterVitrin _vitrin;
    CharacterClass _class = CharacterClass.ClassWarrior;
    Faction _faction = Faction.First;
    readonly Dictionary<CharacterClass, Button> _classButtons = new Dictionary<CharacterClass, Button>();
    readonly Dictionary<Faction, Button> _factionButtons = new Dictionary<Faction, Button>();

    protected override void Build()
    {
        var title = UiKit.Title(this, "Yeni Karakter", UiTheme.FontTitle - 8);
        UiKit.Corner(title, 0.5f, 0f, new Vector2(0, 30), new Vector2(1200, 100));

        // Solda sınıf, ortada karakter, sağda ırk + ad.
        var cols = new HBoxContainer();
        cols.AddThemeConstantOverride("separation", 40);
        AddChild(cols);
        cols.AnchorLeft = 0; cols.AnchorRight = 1; cols.AnchorTop = 0; cols.AnchorBottom = 1;
        cols.OffsetLeft = 60; cols.OffsetRight = -60; cols.OffsetTop = 130; cols.OffsetBottom = -40;

        var left = new PanelContainer { CustomMinimumSize = new Vector2(570, 0) };
        cols.AddChild(left);
        var lv = new VBoxContainer();
        left.AddChild(lv);
        UiKit.Label(lv, "Sınıf", UiTheme.FontSmall, UiTheme.TextDim);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 20);
        grid.AddThemeConstantOverride("v_separation", 20);
        lv.AddChild(grid);
        foreach (var c in Classes)
        {
            var cls = c;
            var b = UiKit.Button(grid, GameTexts.ClassName(c), () => SelectClass(cls), null, UiTheme.FontLarge, 115);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.AddThemeColorOverride("font_color", GameTexts.ClassColor(c).Lightened(0.35f));
            _classButtons[c] = b;
        }
        _classDesc = UiKit.Label(lv, "", UiTheme.FontNormal, UiTheme.TextDim);
        _classDesc.SizeFlagsVertical = SizeFlags.ExpandFill;

        _orta = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        cols.AddChild(_orta);

        var right = new PanelContainer { CustomMinimumSize = new Vector2(570, 0) };
        cols.AddChild(right);
        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 12);
        right.AddChild(rv);
        UiKit.Label(rv, "Irk", UiTheme.FontSmall, UiTheme.TextDim);
        var frow = new HBoxContainer();
        rv.AddChild(frow);
        foreach (var f in Factions)
        {
            var fac = f;
            var b = UiKit.Button(frow, GameTexts.FactionName(f), () => SelectFaction(fac), null, UiTheme.FontNormal + 2, 110);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.AddThemeColorOverride("font_color", GameTexts.FactionColor(f));
            b.AddThemeColorOverride("font_hover_color", GameTexts.FactionColor(f));
            b.AddThemeColorOverride("font_pressed_color", GameTexts.FactionColor(f));
            _factionButtons[f] = b;
        }
        _factionDesc = UiKit.Label(rv, "", UiTheme.FontSmall, UiTheme.TextDim);
        UiKit.Label(rv, "Adı (2-16 harf ya da rakam, boşluksuz)", UiTheme.FontSmall, UiTheme.TextDim);
        _name = UiKit.Input(rv, "adını yaz", 16);
        _name.TextSubmitted += _ => DoCreate();
        _error = UiKit.ErrorLine(rv);
        var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        rv.AddChild(spacer);
        var brow = new HBoxContainer();
        rv.AddChild(brow);
        _back = UiKit.Button(brow, "Geri", OnBack, null, UiTheme.FontNormal, 110);
        _back.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var create = UiKit.Button(brow, "Oluştur", DoCreate, UiTheme.AccentDark, UiTheme.FontLarge, 110);
        create.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        create.SizeFlagsStretchRatio = 2;

        SelectClass(_class);
        SelectFaction(_faction);
        VisibilityChanged += () => { if (!Visible) VitriniKaldir(); };
    }

    /// Vitrin yalnız ekran açıkken durur (bkz. CharacterSelectScreen).
    void VitriniKaldir()
    {
        _vitrin?.QueueFree();
        _vitrin = null;
    }

    static readonly Dictionary<CharacterClass, string[]> Baslangic = new()
    {
        [CharacterClass.ClassWarrior] = new[] { "egitim_kilici", "kumas_zirh" },
        [CharacterClass.ClassRogue] = new[] { "egitim_hanceri", "kumas_zirh" },
        [CharacterClass.ClassMage] = new[] { "egitim_asasi", "kumas_cubbe" },
        [CharacterClass.ClassPriest] = new[] { "egitim_topuzu", "kumas_cubbe" },
    };

    /// Seçilen sınıf ve ırkı başlangıç eşyalarıyla göster.
    void Goster(bool gosteri)
    {
        if (!Visible) return;
        if (_vitrin == null)
        {
            _vitrin = new KarakterVitrin(kaide: true);
            _orta.AddChild(UiKit.Fill(_vitrin));
            _vitrin.Kadraj(5.5f, 0.84f);
            _vitrin.Duzelt(-12);
        }
        var e = Baslangic[_class];
        _vitrin.Goster(_class, _faction, new[]
        {
            new EquippedItem { Slot = EquipSlot.EquipWeapon, ItemId = e[0] },
            new EquippedItem { Slot = EquipSlot.EquipArmor, ItemId = e[1] },
        });
        if (gosteri) _vitrin.Karakter.PlayAttack(true);   // seçilen sınıf silahını bir kez savurur
    }

    void SelectClass(CharacterClass c)
    {
        _class = c;
        foreach (var kv in _classButtons) UiKit.SetButtonColor(kv.Value, kv.Key == c ? UiTheme.AccentDark : UiTheme.Button);
        _classDesc.Text = GameTexts.ClassName(c) + "\n" + GameTexts.ClassDescription(c);
        Goster(true);
    }

    void SelectFaction(Faction f)
    {
        _faction = f;
        foreach (var kv in _factionButtons)
        {
            var box = UiTheme.Box(kv.Key == f ? new Color(0.30f, 0.34f, 0.44f) : UiTheme.Button, 14);
            if (kv.Key == f)
            {
                box.BorderColor = GameTexts.FactionColor(kv.Key);
                box.SetBorderWidthAll(4);
            }
            kv.Value.AddThemeStyleboxOverride("normal", box);
            kv.Value.AddThemeStyleboxOverride("hover", box);
            kv.Value.AddThemeStyleboxOverride("pressed", box);
        }
        _factionDesc.Text = GameTexts.FactionDescription(f);
        Goster(false);
    }

    /// Testler için (GirisTest.cs).
    public void DevSec(int sinif, int irk) { SelectFaction(Factions[irk]); SelectClass(Classes[sinif]); }

    bool HasCharacters => Ui.Characters != null && Ui.Characters.Characters.Count > 0;

    public override void OnShow()
    {
        _error.Text = "";
        _name.Text = "";
        // İlk karakterse geri dönülecek liste yok; "Geri" çıkış yapar.
        _back.Text = HasCharacters ? "Geri" : "Çıkış Yap";
        Goster(false);
    }

    void DoCreate()
    {
        string n = _name.Text.Trim();
        string err = GameTexts.CheckCharacterName(n);
        if (err != null)
        {
            _error.Text = err;
            return;
        }
        _error.Text = "";
        Ui.Run(async () =>
        {
            var c = await Ui.Client.CreateCharacterAsync(n, _class, _faction);
            Ui.SelectedCharacterId = c.Id;
            await Ui.RefreshCharactersAsync();
            Ui.Toast($"{n} oluşturuldu!");
            Ui.Show(Ui.CharacterSelect);
        }, "Karakter oluşturuluyor...", e => _error.Text = GameTexts.Describe(e));
    }

    public override void OnBack()
    {
        if (HasCharacters) Ui.Show(Ui.CharacterSelect);
        else Ui.Logout();
    }
}
