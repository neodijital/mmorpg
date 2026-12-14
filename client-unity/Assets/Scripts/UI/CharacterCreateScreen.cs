// Karakter oluşturma: ad, sınıf (4) ve ulus (2) seçimi.

using System.Collections.Generic;
using Mmo.Net.Proto;
using UnityEngine;
using UnityEngine.UI;

public class CharacterCreateScreen : UiScreen
{
    static readonly CharacterClass[] Classes =
        { CharacterClass.ClassWarrior, CharacterClass.ClassRogue, CharacterClass.ClassMage, CharacterClass.ClassPriest };
    static readonly Faction[] Factions = { Faction.First, Faction.Second };

    InputField _name;
    Text _error, _classDesc, _factionDesc;
    Button _back;
    CharacterClass _class = CharacterClass.ClassWarrior;
    Faction _faction = Faction.First;
    readonly Dictionary<CharacterClass, Image> _classButtons = new Dictionary<CharacterClass, Image>();
    readonly Dictionary<Faction, Image> _factionButtons = new Dictionary<Faction, Image>();

    protected override void Build()
    {
        var title = UiFactory.Text("Baslik", Root, "Yeni Karakter", UiTheme.FontTitle - 8, TextAnchor.MiddleCenter, UiTheme.Accent);
        title.fontStyle = FontStyle.Bold;
        UiFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1200, 100));

        // Sol sütun: sınıf seçimi.
        var left = UiFactory.Panel("Sinif", Root);
        UiFactory.Place(left.rectTransform, new Vector2(0f, 0.5f), new Vector2(60, -40), new Vector2(860, 680));
        left.rectTransform.pivot = new Vector2(0f, 0.5f);
        UiFactory.Column(left.rectTransform, 16, 36);
        Label(left.transform, "Sınıf");
        var grid = UiFactory.Rect("Siniflar", left.transform);
        UiFactory.Size(grid, 250);
        var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(380, 115);
        gl.spacing = new Vector2(20, 20);
        gl.childAlignment = TextAnchor.MiddleCenter;
        foreach (var c in Classes)
        {
            var cls = c;
            var b = UiFactory.Button("Sinif " + c, grid, GameTexts.ClassName(c), () => SelectClass(cls), UiTheme.Button, UiTheme.FontLarge);
            _classButtons[c] = b.GetComponent<Image>();
            var dot = UiFactory.Image("Renk", b.transform, GameTexts.ClassColor(c), UiFactory.Circle, false);
            dot.type = Image.Type.Simple;
            UiFactory.Place(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(24, 0), new Vector2(40, 40));
            dot.rectTransform.pivot = new Vector2(0f, 0.5f);
        }
        _classDesc = UiFactory.Text("Aciklama", left.transform, "", UiTheme.FontNormal, TextAnchor.UpperLeft, UiTheme.TextDim);
        UiFactory.Size(_classDesc, 220);

        // Sağ sütun: ulus, ad, oluştur.
        var right = UiFactory.Panel("Ulus", Root);
        UiFactory.Place(right.rectTransform, new Vector2(1f, 0.5f), new Vector2(-60, -40), new Vector2(860, 680));
        right.rectTransform.pivot = new Vector2(1f, 0.5f);
        UiFactory.Column(right.rectTransform, 12, 36);
        Label(right.transform, "Ulus");
        var frow = UiFactory.Rect("Uluslar", right.transform);
        UiFactory.Row(frow, 20);
        UiFactory.Size(frow, 110);
        foreach (var f in Factions)
        {
            var fac = f;
            var b = UiFactory.Button("Ulus " + f, frow, GameTexts.FactionName(f), () => SelectFaction(fac), UiTheme.Button, UiTheme.FontNormal + 2);
            b.GetComponentInChildren<Text>().color = GameTexts.FactionColor(f);
            _factionButtons[f] = b.GetComponent<Image>();
        }
        _factionDesc = UiFactory.Text("Aciklama", right.transform, "", UiTheme.FontSmall, TextAnchor.UpperLeft, UiTheme.TextDim);
        UiFactory.Size(_factionDesc, 60);

        Label(right.transform, "Karakter adı (2-16 harf/rakam, boşluksuz)");
        _name = UiFactory.Size(UiFactory.Input("Ad", right.transform, "adını yaz", InputField.ContentType.Standard, 16), 90);
        _error = ErrorLine(right.transform);
        UiFactory.Size(_error, 40);

        var brow = UiFactory.Rect("Butonlar", right.transform);
        UiFactory.Row(brow, 20);
        UiFactory.Size(brow, 110);
        _back = UiFactory.Button("Geri", brow, "Geri", OnBack);
        UiFactory.Size(_back, -1, -1, 1);
        var create = UiFactory.Button("Olustur", brow, "Oluştur", DoCreate, UiTheme.AccentDark, UiTheme.FontLarge);
        UiFactory.Size(create, -1, -1, 2);

        SelectClass(_class);
        SelectFaction(_faction);
    }

    void SelectClass(CharacterClass c)
    {
        _class = c;
        foreach (var kv in _classButtons) kv.Value.color = kv.Key == c ? UiTheme.AccentDark : UiTheme.Button;
        _classDesc.text = $"<b>{GameTexts.ClassName(c)}</b>\n{GameTexts.ClassDescription(c)}";
    }

    void SelectFaction(Faction f)
    {
        _faction = f;
        foreach (var kv in _factionButtons) kv.Value.color = kv.Key == f ? new Color(0.30f, 0.34f, 0.44f, 1f) : UiTheme.Button;
        foreach (var kv in _factionButtons)
        {
            var o = kv.Value.GetComponent<Outline>();
            if (kv.Key == f && o == null)
            {
                o = kv.Value.gameObject.AddComponent<Outline>();
                o.effectDistance = new Vector2(4, -4);
            }
            if (o != null)
            {
                o.enabled = kv.Key == f;
                o.effectColor = GameTexts.FactionColor(kv.Key);
            }
        }
        _factionDesc.text = GameTexts.FactionDescription(f);
    }

    public override void OnShow()
    {
        _error.text = "";
        _name.text = "";
        // İlk karakterse geri dönülecek liste yok; "Geri" çıkış yapar.
        UiFactory.SetLabel(_back, HasCharacters ? "Geri" : "Çıkış Yap");
    }

    bool HasCharacters => Ui.Characters != null && Ui.Characters.Characters.Count > 0;

    void DoCreate()
    {
        string n = _name.text.Trim();
        string err = GameTexts.CheckCharacterName(n);
        if (err != null)
        {
            _error.text = err;
            return;
        }
        _error.text = "";
        Ui.Run(async () =>
        {
            var c = await Ui.Client.CreateCharacterAsync(n, _class, _faction);
            Ui.SelectedCharacterId = c.Id;
            await Ui.RefreshCharactersAsync();
            Ui.Toast($"{n} oluşturuldu!");
            Ui.Show(Ui.CharacterSelect);
        }, "Karakter oluşturuluyor...", e => _error.text = GameTexts.Describe(e));
    }

    public override void OnBack()
    {
        if (HasCharacters) Ui.Show(Ui.CharacterSelect);
        else Ui.Logout();
    }
}
