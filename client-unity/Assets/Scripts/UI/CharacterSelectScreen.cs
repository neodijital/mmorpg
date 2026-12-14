// Karakter seçme ekranı: hesabın karakterleri kart olarak dizilir (hesap başı en fazla 3).
// Karta dokun = seç, seçili karta tekrar dokun veya "Oyuna Gir" = dünyaya gir.

using System.Collections.Generic;
using Mmo.Net.Proto;
using UnityEngine;
using UnityEngine.UI;

public class CharacterSelectScreen : UiScreen
{
    RectTransform _slots;
    Text _account;
    Button _enter;
    readonly List<GameObject> _slotObjects = new List<GameObject>();

    protected override void Build()
    {
        var title = UiFactory.Text("Baslik", Root, "Karakterini Seç", UiTheme.FontTitle - 8, TextAnchor.MiddleCenter, UiTheme.Accent);
        title.fontStyle = FontStyle.Bold;
        UiFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(1200, 100));
        _account = UiFactory.Text("Hesap", Root, "", UiTheme.FontSmall, TextAnchor.MiddleCenter, UiTheme.TextDim);
        UiFactory.Place(_account.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(1200, 44));

        _slots = UiFactory.Rect("Kartlar", Root);
        _slots.anchorMin = _slots.anchorMax = _slots.pivot = new Vector2(0.5f, 0.5f);
        _slots.anchoredPosition = new Vector2(0, 10);
        _slots.sizeDelta = new Vector2(1500, 520);
        var row = UiFactory.Row(_slots, 40);
        row.childForceExpandWidth = false;
        row.childControlWidth = false;
        row.childControlHeight = false;

        var logout = UiFactory.Button("Cikis", Root, "Çıkış Yap", () => Ui.Logout(), UiTheme.Danger);
        UiFactory.Place((RectTransform)logout.transform, new Vector2(0f, 0f), new Vector2(40, 40), new Vector2(320, 100));

        _enter = UiFactory.Button("OyunaGir", Root, "Oyuna Gir", EnterSelected, UiTheme.AccentDark, UiTheme.FontLarge);
        UiFactory.Place((RectTransform)_enter.transform, new Vector2(1f, 0f), new Vector2(-40, 40), new Vector2(460, 120));
    }

    public override void OnShow()
    {
        _account.text = "Hesap: " + Ui.Username;
        Rebuild();
    }

    void Rebuild()
    {
        foreach (var go in _slotObjects) Destroy(go);
        _slotObjects.Clear();

        var list = Ui.Characters;
        int max = list != null && list.MaxCharacters > 0 ? list.MaxCharacters : 3;
        int count = list?.Characters.Count ?? 0;
        for (int i = 0; i < max; i++)
        {
            if (i < count) _slotObjects.Add(MakeCharacterCard(list.Characters[i]));
            else _slotObjects.Add(MakeEmptyCard());
        }
        _enter.interactable = Ui.FindCharacter(Ui.SelectedCharacterId) != null;
    }

    GameObject MakeCharacterCard(CharacterSummary c)
    {
        bool selected = c.Id == Ui.SelectedCharacterId;
        var card = UiFactory.Button("Karakter " + c.Name, _slots, "", () =>
        {
            if (Ui.SelectedCharacterId == c.Id) EnterSelected();
            else
            {
                Ui.SelectedCharacterId = c.Id;
                Rebuild();
            }
        }, selected ? UiTheme.PanelLight : UiTheme.Panel);
        var rt = (RectTransform)card.transform;
        rt.sizeDelta = new Vector2(420, 500);
        Destroy(card.GetComponentInChildren<Text>().gameObject);

        if (selected)
        {
            var frame = card.gameObject.AddComponent<Outline>();
            frame.effectColor = UiTheme.Accent;
            frame.effectDistance = new Vector2(5, -5);
        }

        // Sınıf rengindeki "portre" (model gelince buraya küçük resim konabilir).
        var portrait = UiFactory.Image("Portre", rt, GameTexts.ClassColor(c.Class), UiFactory.Circle, false);
        portrait.type = Image.Type.Simple;
        UiFactory.Place(portrait.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(180, 180));
        var initial = UiFactory.Text("Harf", portrait.transform, c.Name.Length > 0 ? c.Name.Substring(0, 1).ToUpperInvariant() : "?",
            90, TextAnchor.MiddleCenter, Color.white);
        initial.fontStyle = FontStyle.Bold;
        UiFactory.Stretch(initial.rectTransform);

        var name = UiFactory.Text("Isim", rt, UiFactory.Escape(c.Name), UiTheme.FontLarge, TextAnchor.MiddleCenter);
        name.fontStyle = FontStyle.Bold;
        UiFactory.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -240), new Vector2(400, 60));

        var info = UiFactory.Text("Bilgi", rt,
            $"Seviye {c.Level}\n{GameTexts.ClassName(c.Class)}\n<color=#{UiFactory.Hex(GameTexts.FactionColor(c.Faction))}>{GameTexts.FactionName(c.Faction)}</color>",
            UiTheme.FontNormal, TextAnchor.UpperCenter, UiTheme.TextDim);
        UiFactory.Place(info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -310), new Vector2(400, 170));
        return card.gameObject;
    }

    GameObject MakeEmptyCard()
    {
        var card = UiFactory.Button("BosYuva", _slots, "+\nYeni Karakter", () => Ui.Show(Ui.CharacterCreate),
            new Color(1f, 1f, 1f, 0.06f), UiTheme.FontLarge);
        ((RectTransform)card.transform).sizeDelta = new Vector2(420, 500);
        card.GetComponentInChildren<Text>().color = UiTheme.TextDim;
        return card.gameObject;
    }

    void EnterSelected()
    {
        if (Ui.FindCharacter(Ui.SelectedCharacterId) == null) return;
        Ui.EnterWorld(Ui.SelectedCharacterId);
    }

    public override void OnBack() => Ui.Logout();
}
