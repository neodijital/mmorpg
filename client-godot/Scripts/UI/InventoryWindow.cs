using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class InventoryWindow : GameWindow
{
    public ItemPopup Popup;
    public Action<int> OnSellToMarket; // pazara koy (pazar penceresi)
    EquipDoll _doll;
    readonly List<ItemSlot> _slots = new List<ItemSlot>();
    GridContainer _grid;
    Label _gold;

    public InventoryWindow() : base("Çanta", new Vector2(1500, 860))
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 30);
        h.SizeFlagsVertical = SizeFlags.ExpandFill;
        Body.AddChild(h);

        // Sol: takılı eşyalar, karakter penceresindekiyle aynı düzen (ortada karakter, yuvalar krokiye göre: EquipDoll).
        var left = new VBoxContainer();
        h.AddChild(left);
        _doll = new EquipDoll(500);
        left.AddChild(_doll);
        _gold = UiKit.Label(left, "", UiTheme.FontNormal, UiTheme.Accent);
        // Tamir her yerde yapılır (Yavuz kararı 19.12.2026): Demirci'ye gitmek gerekmez.
        _repair = UiKit.Button(left, "Tamir Et", Repair, null, UiTheme.FontSmall, 70);
        // Çöp kutusu: tüccara gidemeyen oyuncu eşyayı buraya sürükleyip çantasından siler (onay sorulur).
        // Gold'un altında durur; çanta ızgarasının hemen altında olsaydı sürüklerken ızgara kendiliğinden kayardı.
        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 16);
        left.AddChild(bottom);
        var trash = new TrashSlot(104);
        trash.Tapped += () => GameUI.Instance?.Toast("Silmek istediğin eşyayı basılı tutup çöp kutusuna sürükle.");
        bottom.AddChild(trash);
        trash.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var hint = UiKit.Label(bottom, "Eşyayı silmek için basılı tutup\nçöp kutusuna sürükle (geri alınamaz)", UiTheme.FontSmall - 2, UiTheme.TextDim);
        hint.AutowrapMode = TextServer.AutowrapMode.Off;
        hint.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // İkon lisansı (CC BY 3.0) yazar adı ister; ayrıntı: Esya/KAYNAKLAR.md.
        left.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var credit = UiKit.Label(left, "Eşya ikonları: Lorc, Delapouite, Skoll, Lucas, DarkZaitzev, Caro Asercion, Sbed, Willdabeast, Sparker, Kier Heyl — game-icons.net, CC BY 3.0",
            UiTheme.FontSmall - 8, new Color(UiTheme.TextDim, 0.6f));
        credit.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        credit.CustomMinimumSize = new Vector2(540, 0);

        // Sağ: çanta yuvaları.
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        h.AddChild(right);
        UiKit.Label(right, "Çanta (dokun: kullan / tak / sat · basılı tut ve sürükle: yerini değiştir)", UiTheme.FontSmall, UiTheme.TextDim);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(sc);
        _grid = new GridContainer { Columns = 6 };
        _grid.AddThemeConstantOverride("h_separation", 8);
        _grid.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(_grid);
    }

    Button _repair;
    bool _repairing;

    /// Tamir düğmesi: aşınmış eşya varsa toplam ücretle görünür.
    void ShowRepair()
    {
        var (cost, n) = GameDB.RepairQuote();
        _repair.Visible = GameDB.Repair != null;
        if (n == 0)
        {
            _repair.Text = "Tamir: eşyaların sağlam";
            _repair.Disabled = true;
            return;
        }
        bool enough = (Client.Me?.Gold ?? 0) >= cost;
        _repair.Text = $"Tamir Et · {n} eşya · {Gold(cost)}" + (enough ? "" : " (Gold yetmiyor)");
        _repair.Disabled = !enough || _repairing;
    }

    async void Repair()
    {
        if (_repairing) return;
        _repairing = true;
        _repair.Disabled = true;
        try
        {
            var r = await Client.RepairAsync();
            if (!string.IsNullOrEmpty(r?.Message)) GameUI.Instance?.Toast(r.Message, 3);
        }
        catch (Exception e)
        {
            GameUI.Instance?.Toast(GameTexts.Describe(e), 3);
        }
        _repairing = false;
        if (IsInstanceValid(this)) Refresh();
    }

    void EnsureSlots(int n)
    {
        while (_slots.Count < n)
        {
            int idx = _slots.Count;
            var slot = new ItemSlot(118) { Group = "canta", Index = idx, Draggable = true, OnDrop = Dropped };
            slot.Tapped += () => SlotPressed(idx);
            _grid.AddChild(slot);
            _slots.Add(slot);
        }
        for (int i = 0; i < _slots.Count; i++) _slots[i].Visible = i < n;
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var inv = Client.Inventory;
        int size = inv?.Size > 0 ? inv.Size : 30;
        EnsureSlots(size);
        foreach (var s in _slots) s.Set(null, 0);
        if (inv != null)
        {
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _slots.Count)
                {
                    _slots[st.Slot].Set(st.ItemId, st.Count, st.Plus);
                    _slots[st.Slot].Wear = st.Wear;
                }
        }
        _doll.Refresh();
        _gold.Text = Gold(Client.Me?.Gold ?? 0);
        ShowRepair();
    }

    public void SlotPressed(int idx)
    {
        var s = _slots[idx];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        var it = GameDB.Item(s.ItemId);
        var acts = new List<(string, Action)>();
        string stored = GameDB.StoredCostumeText(Client.Inventory?.Items, idx); // çıkarılmış kostüm: bonusu seçilmiş, süresi işliyor
        if (it != null && it.Type == "iksir") acts.Add(("Kullan", () => Client.UseItem(idx)));
        // Kutular çantadan açılmaz: Hazinedar'a götürülür (TreasuryWindow).
        else if (it != null && it.Type == "binek") acts.Add(("Bineği Öğren", () => Client.UseItem(idx)));
        else if (it != null && it.Type == "sc") acts.Add(("Oku (60 dk buff)", () => Client.UseItem(idx))); // süre: genel.yaml → buff.sc_sure_dk
        else if (stored != null) acts.Add(("Giy", () => Client.WearCostume(idx, "")));
        else if (it?.Costume != null)
        {
            if (GameDB.CostumeOn(Client.Inventory, it.Costume.Slot) != null)
                acts.Add(($"Süreyi {it.Costume.Days} gün uzat", () => Client.WearCostume(idx, "")));
            else
                foreach (var b in GameDB.CostumeBonuses)
                {
                    string bonus = b;
                    acts.Add((GameDB.CostumeBonusText(it.Costume, b), () => AskCostume(idx, bonus)));
                }
        }
        else if (it != null && it.EquipSlot != EquipSlot.EquipNone) acts.Add(("Tak", () => Client.UseItem(idx)));
        bool nearShop = PlayerCombat.Instance?.NearNpc("tuccar") ?? false;
        if (nearShop && it != null && it.SellPrice > 0)
        {
            int count = s.Count;
            acts.Add(("Tüccara Sat", () => Client.ShopSell(idx, count)));
        }
        // Pazar her yerden açılır (Menü → Pazar); tezgâh şehrin pazar meydanında kurulur.
        if (OnSellToMarket != null && it?.Bound != true) acts.Add(("Pazara Koy", () => OnSellToMarket(idx)));
        bool nearSmith = PlayerCombat.Instance?.NearNpc("demirci") ?? false;
        if (nearSmith && GameDB.Upgradable(it)) acts.Add(("Yükselt", () => GameUI.Instance?.Hud?.OpenSmith(idx)));
        else if (nearSmith && GameDB.Mergeable(it) && s.Plus < GameDB.MergeMax(it)) acts.Add(("Birleştir", () => GameUI.Instance?.Hud?.OpenSmith(idx)));
        acts.Add(("Sil", () => AskDelete(idx)));
        Popup.Show(s.ItemId, s.Count, acts, s.Plus, stored, wear: s.Wear);
    }

    /// Çantada bu yerin çıkarılmış (bonusu seçilmiş) kostümü var mı.
    bool HasStored(EquipSlot slot)
    {
        foreach (var st in Client.Inventory.Items)
            if (st.ExpiresMs > 0 && GameDB.Item(st.ItemId)?.Costume?.Slot == slot) return true;
        return false;
    }

    /// Kostüm takılmadan önce sorar: seçilen bonus değişmez, süre hemen başlar.
    void AskCostume(int idx, string bonus)
    {
        string id = _slots[idx].ItemId;
        var it = GameDB.Item(id);
        if (it?.Costume == null) return;
        GameUI.Instance?.ShowConfirm(it.Name,
            $"{GameDB.CostumeBonusText(it.Costume, bonus)} bonusuyla takılsın mı?\nBonus sonradan değişmez, {it.Costume.Days} günlük süre hemen başlar." +
            (HasStored(it.Costume.Slot) ? "\n\nÇantanda bonusu seçilmiş bir tane daha var. Onun süresini uzatmak için önce onu giy." : ""),
            "Tak", () =>
            {
                if (_slots[idx].ItemId == id) Client.WearCostume(idx, bonus); // onay beklerken yuva değişmiş olabilir
            });
    }

    /// Eşyayı silmeden önce sorar; silinen eşya geri gelmez. Nadir, unique ya da artılı eşyada ayrıca uyarır.
    void AskDelete(int idx)
    {
        if (idx < 0 || idx >= _slots.Count) return;
        var s = _slots[idx];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        string id = s.ItemId;
        int count = s.Count, plus = s.Plus;
        var it = GameDB.Item(id);
        string name = (count > 1 ? $"{count} × " : "") + GameDB.ItemName(id, plus);
        string body = $"{name} çantandan kalıcı olarak silinsin mi?\nSilinen eşya geri gelmez.";
        if (it != null && (it.Unique || it.Rare || plus > 0))
            body += it.Unique ? "\nDİKKAT: Bu eşya unique!" : it.Rare ? "\nDİKKAT: Bu eşya nadir!" : $"\nDİKKAT: Bu eşya +{plus} yükseltilmiş!";
        GameUI.Instance?.ShowConfirm("Eşyayı Sil", body, "Sil", () =>
        {
            // Onay beklerken yuva değiştiyse (sürüklendi, kullanıldı) yanlış eşyayı silme.
            var now = _slots[idx];
            if (now.ItemId != id || now.Plus != plus) return;
            Client.DeleteItem(idx, count);
        });
    }

    /// Çantadaki eşya sürüklenip bırakıldı: başka yuvaya (yer değiştir), takılı eşya yuvasına (tak) ya da çöp kutusuna (sil).
    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (to == null || to == src) return;
        if (to.Group == TrashSlot.GroupName) AskDelete(src.Index);
        else if (to.Group == "canta") Client.MoveItem(src.Index, to.Index);
        else if (to.Group == "takili")
        {
            var it = GameDB.Item(src.ItemId);
            if (it != null && it.EquipSlot != EquipSlot.EquipNone) Client.UseItem(src.Index);
        }
    }
}

/// Çantanın altındaki çöp kutusu: eşya bırakılabilen bir kare (Group = "sil"), kendisi eşya tutmaz.
public partial class TrashSlot : ItemSlot
{
    public const string GroupName = "sil";

    public TrashSlot(float size) : base(size)
    {
        Group = GroupName;
        TooltipText = "Eşyayı sürükleyip bırak: sil";
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size).Grow(-8);
        var red = new Color(0.86f, 0.3f, 0.26f);
        bool hover = SlotDrag.Active;
        DrawRect(r, new Color(0.16f, 0.06f, 0.06f, hover ? 0.95f : 0.8f));
        DrawRect(r, hover ? red.Lightened(0.2f) : red.Darkened(0.2f), false, hover ? 4 : 3);
        // Çöp kutusu: kapak, sap ve çizgili gövde.
        var col = hover ? red.Lightened(0.35f) : red;
        float w = r.Size.X, h = r.Size.Y, cx = r.Position.X + w / 2;
        float top = r.Position.Y + h * 0.2f, lidY = top + h * 0.08f;
        float th = Mathf.Max(3, w * 0.045f);
        DrawRect(new Rect2(cx - w * 0.1f, top, w * 0.2f, h * 0.06f), col, false, th * 0.7f);
        DrawLine(new Vector2(cx - w * 0.3f, lidY), new Vector2(cx + w * 0.3f, lidY), col, th);
        float bt = lidY + h * 0.06f, bb = r.Position.Y + h * 0.82f;
        var body = new[]
        {
            new Vector2(cx - w * 0.23f, bt), new Vector2(cx + w * 0.23f, bt),
            new Vector2(cx + w * 0.18f, bb), new Vector2(cx - w * 0.18f, bb), new Vector2(cx - w * 0.23f, bt),
        };
        DrawPolyline(body, col, th);
        for (int i = -1; i <= 1; i++)
            DrawLine(new Vector2(cx + i * w * 0.09f, bt + h * 0.08f), new Vector2(cx + i * w * 0.075f, bb - h * 0.08f), col, th * 0.7f);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Sürükleme başlayıp bitince kutu parlasın/sönsün.
        bool a = SlotDrag.Active;
        if (a != _wasActive) { _wasActive = a; QueueRedraw(); }
    }
    bool _wasActive;
}
