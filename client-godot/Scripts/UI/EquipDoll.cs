// Karakter ve çanta pencerelerindeki ekipman bölümü: ortada kendi karakterimizin 3B modeli (giydiği eşyalarla,
// parmakla sağa sola çevrilir), iki yanında takılı eşya yuvaları Yavuz'un krokisine göre dizili (18.12.2026):
//
//   [Kask]                  [Küpe 1][Küpe 2]
//   [Zırh]                      [Kolye]
//   [Eldiven]   karakter        [Kemer]
//   [Çizme]                 [Yüzük 1][Yüzük 2]
//   [Silah]                 [Kostüm Kask][Kostüm Zırh]
//
// Sol sütun tek, sağ sütun iki yuva genişliğinde; küpe ve yüzükler sağda yan yana, kolye ve kemer onların ortasında.
// Hangi küpe/yüzüğün karakterin hangi kulağında / elinde göründüğü CharacterGear.cs'de. Yuvaya dokununca eşyanın
// bilgisi ve "Çıkar"; çantadan sürüklenen eşya buraya bırakılınca takılır (Group = "takili", InventoryWindow.Dropped).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class EquipDoll : PanelContainer
{
    public const float Width = 560;
    const float Gap = 10;

    /// Sol sütun yukarıdan aşağı.
    static readonly EquipSlot[] LeftColumn =
        { EquipSlot.EquipHelmet, EquipSlot.EquipArmor, EquipSlot.EquipGloves, EquipSlot.EquipBoots, EquipSlot.EquipWeapon };

    /// Sağ sütun yukarıdan aşağı: her satırda bir (ortada) ya da iki (yan yana) yuva.
    static readonly EquipSlot[][] RightColumn =
    {
        new[] { EquipSlot.EquipEarring1, EquipSlot.EquipEarring2 },
        new[] { EquipSlot.EquipNecklace },
        new[] { EquipSlot.EquipBelt },
        new[] { EquipSlot.EquipRing1, EquipSlot.EquipRing2 },
        new[] { EquipSlot.EquipCostumeHelmet, EquipSlot.EquipCostumeArmor }, // süreli kostüm
    };

    static IEnumerable<EquipSlot> AllSlots()
    {
        foreach (var s in LeftColumn) yield return s;
        foreach (var row in RightColumn) foreach (var s in row) yield return s;
    }

    readonly Dictionary<EquipSlot, ItemSlot> _slots = new Dictionary<EquipSlot, ItemSlot>();
    readonly Control _area;
    readonly KarakterVitrin _viewBox;
    readonly Label _hint;

    GameClient Client => NetworkManager.Instance.Client;

    /// height 0: bulunduğu sütunu boyuna doldurur (karakter penceresi); değilse o yükseklikte durur (çanta).
    public EquipDoll(float height = 0)
    {
        CustomMinimumSize = new Vector2(Width, height);
        SizeFlagsVertical = height > 0 ? SizeFlags.ShrinkBegin : SizeFlags.ExpandFill;
        var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.22f) };
        sb.SetCornerRadiusAll(14);
        sb.SetContentMarginAll(10);
        AddThemeStyleboxOverride("panel", sb);

        _area = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Pass };
        AddChild(_area);

        // Ortada karakter (oyun dünyasından bağımsız ışık ve kamera).
        _viewBox = new KarakterVitrin();
        _area.AddChild(_viewBox);

        foreach (var slot in AllSlots())
        {
            var s = new ItemSlot(90) { EmptyText = GameDB.SlotName(slot), Group = "takili", Index = (int)slot };
            var es = slot;
            s.Tapped += () => SlotPressed(es);
            _area.AddChild(s);
            _slots[slot] = s;
        }
        _hint = UiKit.Label(_area, "çevirmek için kaydır", UiTheme.FontSmall - 10, new Color(UiTheme.TextDim, 0.7f));
        _hint.AutowrapMode = TextServer.AutowrapMode.Off;
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _area.Resized += Arrange;
    }

    /// Yuvaları ve karakter alanını panelin boyuna göre yerleştirir: yuva boyu sol sütundaki 5 yuvanın panele
    /// sığmasına göre (en çok 100), karakter iki sütunun arasında kalan yerde.
    void Arrange()
    {
        var size = _area.Size;
        float slot = Mathf.Clamp((size.Y - 30 - Gap * (LeftColumn.Length - 1)) / LeftColumn.Length, 60, 100);
        float colH = slot * LeftColumn.Length + Gap * (LeftColumn.Length - 1);
        float top = Mathf.Max(0, (size.Y - 30 - colH) / 2);
        float step = slot + Gap;
        for (int i = 0; i < LeftColumn.Length; i++)
            Place(_slots[LeftColumn[i]], new Vector2(0, top + i * step), slot);

        // Sağ sütun iki yuva genişliğinde; satırlar sol sütunun ilk ve son yuvasının arasına eşit dağılır.
        float rightW = slot * 2 + Gap, rightX = size.X - rightW;
        float rowStep = (colH - slot) / (RightColumn.Length - 1);
        for (int r = 0; r < RightColumn.Length; r++)
        {
            var row = RightColumn[r];
            float y = top + r * rowStep;
            float x = row.Length == 1 ? rightX + (rightW - slot) / 2 : rightX;
            foreach (var es in row)
            {
                Place(_slots[es], new Vector2(x, y), slot);
                x += slot + Gap;
            }
        }

        float l = slot + 8, rr = rightX - 8;
        _viewBox.Position = new Vector2(l, 0);
        _viewBox.Size = new Vector2(Mathf.Max(10, rr - l), Mathf.Max(10, size.Y - 26));
        _hint.Position = new Vector2(l, size.Y - 30);
        _hint.Size = new Vector2(Mathf.Max(10, rr - l), 28);
    }

    static void Place(ItemSlot s, Vector2 pos, float slot)
    {
        s.CustomMinimumSize = new Vector2(slot, slot);
        s.Size = new Vector2(slot, slot);
        s.Position = pos;
    }

    public void Refresh()
    {
        var inv = Client.Inventory;
        var c = Client.World?.Character;
        foreach (var s in _slots.Values) { s.Set(null, 0); s.Modulate = Colors.White; }
        if (inv != null)
            foreach (var eq in inv.Equipped)
            {
                if (_slots.TryGetValue(eq.Slot, out var s))
                {
                    s.Set(eq.ItemId, 1, eq.Plus);
                    s.Wear = eq.Wear;
                    s.Kilitli = eq.Locked;
                }
            }
        if (inv != null)
            foreach (var k in inv.Costumes)
                if (_slots.TryGetValue(k.Slot, out var s))
                {
                    s.Set(k.ItemId, 1);
                    s.Modulate = new Color(1, 1, 1, k.Hidden ? 0.45f : 1f); // gizli kostüm soluk
                }
        if (c != null) _viewBox.Goster(c.Class, c.Faction, GameDB.VisibleGear(inv));
    }

    void SlotPressed(EquipSlot slot)
    {
        var s = _slots[slot];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        if (GameDB.CostumeOn(Client.Inventory, slot) is { } k)
        {
            string alt = GameDB.CostumeStateText(k.ItemId, k.Bonus, k.ExpiresMs) +
                         (k.Hidden ? "\n[color=#a0a4ad]Gizli: görünmüyor, bonusu çalışıyor.[/color]" : "");
            GameUI.Instance?.Hud?.Popup?.Show(s.ItemId, 1,
                new[]
                {
                    ("Çıkar", (Action)(() => Client.RemoveCostume(slot))),
                    (k.Hidden ? "Göster" : "Gizle", () => Client.HideCostume(slot, !k.Hidden)),
                }, 0, alt, compare: false);
            return;
        }
        GameUI.Instance?.Hud?.Popup?.Show(s.ItemId, 1, new[] { ("Çıkar", (Action)(() => Client.Unequip(slot))) }, s.Plus, compare: false, wear: s.Wear);
        bool kilitli = s.Kilitli;
        GameUI.Instance?.Hud?.Popup?.Kilit(kilitli, () => Client.LockItem(0, slot, !kilitli));
    }
}
