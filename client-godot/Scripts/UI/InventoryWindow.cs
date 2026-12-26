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
        var hint = UiKit.Label(bottom, "Basılı tutup sürükle: taşı\nÇöp kutusuna bırak: sil", UiTheme.FontSmall - 2, UiTheme.TextDim);
        hint.AutowrapMode = TextServer.AutowrapMode.Off;
        hint.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // İkonların yazarları (CC BY 3.0): Ayarlar → Teşekkürler (SettingsPanel.TesekkurMetni).

        // Sağ: çanta yuvaları.
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        h.AddChild(right);
        var ust = new HBoxContainer();
        right.AddChild(ust);
        _doluluk = UiKit.Label(ust, "", UiTheme.FontNormal);
        _doluluk.AutowrapMode = TextServer.AutowrapMode.Off;
        _doluluk.VerticalAlignment = VerticalAlignment.Center;
        _doluluk.SizeFlagsVertical = SizeFlags.Fill;
        _doluluk.CustomMinimumSize = new Vector2(120, 0);
        ust.AddThemeConstantOverride("separation", 8);
        for (int i = 0; i < Turler.Length; i++)
        {
            int no = i;
            var b = UiKit.Button(ust, Turler[i].ad, () => TurSec(no), null, UiTheme.FontSmall - 2, 70);
            b.CustomMinimumSize = new Vector2(112, 70);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _turBtn.Add(b);
        }
        _sirala = SmallButton(ust, "Sırala", Sirala);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(sc);
        _grid = new GridContainer { Columns = 6 };
        _grid.AddThemeConstantOverride("h_separation", 8);
        _grid.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(_grid);
        _bos = UiKit.Label(right, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
    }

    // Üstteki süzgeç: yalnız seçili türün kareleri görünür. Yuvaların numarası değişmez, sunucuya istek gitmez.
    static readonly (string ad, Func<ItemDef, bool> uyar)[] Turler =
    {
        ("Hepsi", _ => true),
        ("Giyim", Giyilir),
        ("İksir", it => it?.Type is "iksir" or "sc"),
        ("Diğer", it => !Giyilir(it) && it?.Type is not ("iksir" or "sc")),
    };
    static bool Giyilir(ItemDef it) => it != null && (it.EquipSlot != EquipSlot.EquipNone || it.Costume != null);
    readonly List<Button> _turBtn = new();
    int _tur;
    Label _bos;

    public void TurSec(int i) { _tur = i; Refresh(); }

    public override void _Notification(int what)
    {
        base._Notification(what);
        // Kapanınca süzgeç başa döner, "YENİ" işaretleri görülmüş sayılır.
        if (what != NotificationVisibilityChanged || Visible) return;
        _tur = 0;
        GanimetAkisi.Yeniler.Clear();
    }

    Label _doluluk;
    Button _sirala;
    bool _siraliyor;
    public bool Siraliyor => _siraliyor;

    /// Çantayı düzenler: aynı eşyanın yığınlarını birleştirir, eşyaları türüne ve değerine göre baştan dizer. Sunucuda
    /// ayrı bir istek yoktur: sürükle bırakla aynı taşıma istekleri art arda gider (saniyede ~25; sınır 50).
    public async void Sirala()
    {
        if (_siraliyor || Client.Inventory == null) return;
        if (GameUI.Instance?.Hud?.Trade?.Visible ?? false) { GameUI.Instance.Toast("Takas sürerken çanta sıralanmaz."); return; }
        _siraliyor = true;
        _sirala.Disabled = true;
        foreach (var (from, to) in SiralamaAdimlari(Client.Inventory))
        {
            Client.MoveItem(from, to);
            await ToSignal(GetTree().CreateTimer(0.04), SceneTreeTimer.SignalName.Timeout);
            if (!IsInstanceValid(this)) return;
            if (!IsVisibleInTree()) break;   // pencere kapandı: gerisi bozulmadan kalır
        }
        _siraliyor = false;
        _sirala.Disabled = false;
        Refresh();
    }

    /// Sıralamak için gereken taşımalar. Sunucunun kuralıyla (yığın birleşir, yoksa yer değişir) yerinde denenir.
    public static List<(int from, int to)> SiralamaAdimlari(InventoryState inv)
    {
        int n = inv.Size > 0 ? inv.Size : 30;
        var y = new (string id, int adet, int arti)[n];
        foreach (var s in inv.Items)
            if (s.Slot >= 0 && s.Slot < n) y[s.Slot] = (s.ItemId, s.Count, s.Plus);
        var adim = new List<(int, int)>();
        // Önce yığınlar.
        for (int i = 0; i < n; i++)
        {
            int en = GameDB.Item(y[i].id)?.MaxStack ?? 1;
            if (string.IsNullOrEmpty(y[i].id) || y[i].arti > 0 || en <= 1) continue;
            for (int j = i + 1; j < n && y[i].adet < en; j++)
            {
                if (y[j].id != y[i].id || y[j].arti > 0) continue;
                int k = Math.Min(en - y[i].adet, y[j].adet);
                adim.Add((j, i));
                y[i].adet += k;
                y[j].adet -= k;
                if (y[j].adet == 0) y[j] = default;
            }
        }
        for (int i = 0; i < n; i++)
        {
            int en = -1;
            for (int j = i; j < n; j++)
                if (!string.IsNullOrEmpty(y[j].id) && (en < 0 || Once(y[j], y[en]))) en = j;
            if (en < 0) break;
            if (en == i) continue;
            adim.Add((en, i));
            (y[i], y[en]) = (y[en], y[i]);
        }
        return adim;
    }

    static readonly string[] TurSirasi =
        { "iksir", "sc", "silah", "zirh", "kask", "eldiven", "cizme", "kemer", "kolye", "kupe", "yuzuk", "kostum", "binek", "sureli", "parsomen" };

    static bool Once((string id, int adet, int arti) a, (string id, int adet, int arti) b)
    {
        if (a.id == b.id) return a.arti != b.arti ? a.arti > b.arti : a.adet > b.adet;
        ItemDef x = GameDB.Item(a.id), z = GameDB.Item(b.id);
        int Tur(ItemDef d) { int t = Array.IndexOf(TurSirasi, d?.Type ?? ""); return t < 0 ? TurSirasi.Length : t; }
        int Derece(ItemDef d) => d == null ? 0 : d.Unique ? 2 : d.Rare ? 1 : 0;
        if (Tur(x) != Tur(z)) return Tur(x) < Tur(z);
        if (Derece(x) != Derece(z)) return Derece(x) > Derece(z);
        if ((x?.Level ?? 0) != (z?.Level ?? 0)) return (x?.Level ?? 0) > (z?.Level ?? 0);
        return string.CompareOrdinal(a.id, b.id) < 0;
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
            var slot = new ItemSlot(128) { Group = "canta", Index = idx, Draggable = true, OnDrop = Dropped };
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
        foreach (var s in _slots) { s.Set(null, 0); s.Yeni = false; }
        if (inv != null)
        {
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _slots.Count)
                {
                    _slots[st.Slot].Set(st.ItemId, st.Count, st.Plus);
                    _slots[st.Slot].Wear = st.Wear;
                    _slots[st.Slot].Kilitli = st.Locked;
                    _slots[st.Slot].Yeni = GanimetAkisi.Yeniler.Contains(st.ItemId);
                    _slots[st.Slot].DahaIyi = OneriKarti.Fayda(GameDB.Item(st.ItemId), st.Plus, inv, out _) > 0;
                }
        }
        int gorunen = 0;
        for (int i = 0; i < size && _tur > 0; i++)
            if (_slots[i].Visible = !string.IsNullOrEmpty(_slots[i].ItemId) && Turler[_tur].uyar(GameDB.Item(_slots[i].ItemId))) gorunen++;
        _bos.Visible = _tur > 0 && gorunen == 0;
        _bos.Text = _tur switch { 1 => "Çantanda giyilecek eşya yok.", 2 => "Çantanda iksir ya da scroll yok.", _ => "Çantanda başka eşya yok." };
        for (int i = 0; i < _turBtn.Count; i++) UiKit.SetButtonColor(_turBtn[i], i == _tur ? UiTheme.AccentDark : UiTheme.Button);
        int dolu = inv?.Items.Count ?? 0;
        _doluluk.Text = $"{dolu} / {size}";
        _doluluk.AddThemeColorOverride("font_color", dolu >= size ? UiTheme.Error : dolu >= size - 3 ? UiTheme.Accent : UiTheme.Text);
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
        else if (it?.Timed != null) acts.Add((TimedUntil(it) != null ? $"Süreye {it.Timed.Days} gün ekle" : $"Kullan ({it.Timed.Days} gün başlar)", () => AskTimed(idx)));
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
        else if (it != null && it.EquipSlot != EquipSlot.EquipNone) acts.Add(("Tak", () =>
        {
            foreach (var st in Client.Inventory.Items) if (st.Slot == idx) { OneriKarti.Tak(st); return; }
        }));
        bool nearShop = PlayerCombat.Instance?.NearNpc("tuccar") ?? false;
        bool kilitli = s.Kilitli;   // kilitli eşya elden çıkarılamaz, o düğmeler hiç görünmez
        if (nearShop && !kilitli && it != null && it.SellPrice > 0)
        {
            int count = s.Count;
            acts.Add(("Tüccara Sat", () => Client.ShopSell(idx, count)));
        }
        // Pazar her yerden açılır (Menü → Pazar); tezgâh şehrin pazar meydanında kurulur.
        if (OnSellToMarket != null && !kilitli && stored == null && it?.Bound != true) acts.Add(("Pazara Koy", () => OnSellToMarket(idx)));
        bool nearSmith = !kilitli && (PlayerCombat.Instance?.NearNpc("demirci") ?? false);
        if (nearSmith && GameDB.Upgradable(it)) acts.Add(("Yükselt", () => GameUI.Instance?.Hud?.OpenSmith(idx)));
        else if (nearSmith && GameDB.Mergeable(it) && s.Plus < GameDB.MergeMax(it)) acts.Add(("Birleştir", () => GameUI.Instance?.Hud?.OpenSmith(idx)));
        if (!kilitli) acts.Add(("Sil", () => AskDelete(idx)));
        Popup.Show(s.ItemId, s.Count, acts, s.Plus, stored, wear: s.Wear);
        if (it != null && it.EquipSlot != EquipSlot.EquipNone) Popup.Kilit(kilitli, () => Client.LockItem(idx, EquipSlot.EquipNone, !kilitli));
    }

    /// Çantada bu yerin çıkarılmış (bonusu seçilmiş) kostümü var mı.
    bool HasStored(EquipSlot slot)
    {
        foreach (var st in Client.Inventory.Items)
            if (st.ExpiresMs > 0 && GameDB.Item(st.ItemId)?.Costume?.Slot == slot) return true;
        return false;
    }

    DateTimeOffset? TimedUntil(ItemDef it) => GameDB.TimedUntil(Client.Mounts, it.Timed.Kind, it.Timed.Id);

    /// Süreli binek ya da yardımcı kullanılmadan önce sorar: süre hemen başlar, eşya bir daha satılamaz.
    void AskTimed(int idx)
    {
        string id = _slots[idx].ItemId;
        if (GameDB.Item(id) is not { Timed: not null } it) return;
        GameUI.Instance?.ShowConfirm(it.Name,
            (TimedUntil(it) is { } t ? $"Şu anki süren: {GameDB.UntilText(t)}. Üstüne {it.Timed.Days} gün eklensin mi?" : $"Kullanılsın mı? {it.Timed.Days} günlük süre hemen başlar.") +
            "\nKullandıktan sonra pazarda satamazsın.", "Kullan", () =>
            {
                if (_slots[idx].ItemId == id) Client.UseItem(idx); // onay beklerken yuva değişmiş olabilir
            });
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

    /// Eşyayı silmeden önce sorar; silinen eşya oyundan çıkana kadar tüccardan 10 katına geri alınır (sunucu lock.go). Nadir, unique ya da artılı eşyada ayrıca uyarır.
    void AskDelete(int idx)
    {
        if (idx < 0 || idx >= _slots.Count) return;
        var s = _slots[idx];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        string id = s.ItemId;
        int count = s.Count, plus = s.Plus;
        var it = GameDB.Item(id);
        string name = (count > 1 ? $"{count} × " : "") + GameDB.ItemName(id, plus);
        string ucret = it == null || it.SellPrice > 0 ? "satış fiyatının 10 katı Gold" : "tanesi 100.000 Gold";
        string body = $"{name} çantandan silinsin mi?\nGeri almak {ucret} tutar ve yalnız oyundan çıkana kadar, tüccarda \"Geri Al\"dan olur.";
        if (it != null && (it.Unique || it.Rare || plus > 0))
            body += it.Unique ? "\nDİKKAT: Bu eşya unique!" : it.Rare ? "\nDİKKAT: Bu eşya nadir!" : $"\nDİKKAT: Bu eşya +{plus} yükseltilmiş!";
        GameUI.Instance?.ShowConfirm("Eşyayı Sil", body, "Sil", () =>
        {
            // Onay beklerken yuva değiştiyse (sürüklendi, kullanıldı) yanlış eşyayı silme.
            var now = _slots[idx];
            if (now.ItemId != id || now.Plus != plus) return;
            Client.DeleteItem(idx, count);
        }, tehlikeli: true);
    }

    public void DevAskDelete(int idx) => AskDelete(idx);

    /// Çantadaki eşya sürüklenip bırakıldı: başka yuvaya (yer değiştir), takılı eşya yuvasına (tak) ya da çöp kutusuna (sil).
    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (to == null || to == src) return;
        if (to.Group == TrashSlot.GroupName) AskDelete(src.Index);
        else if (to.Group == "canta") Client.MoveItem(src.Index, to.Index);
        else if (to.Group == "takili")
        {
            var it = GameDB.Item(src.ItemId);
            if (it == null || it.EquipSlot == EquipSlot.EquipNone) return;
            var yuva = (EquipSlot)to.Index;   // yüzük ve küpede bırakılan yuvaya takılır
            Client.Equip(src.Index, Array.IndexOf(GameDB.SameSlots(it.EquipSlot), yuva) >= 0 ? yuva : EquipSlot.EquipNone);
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
