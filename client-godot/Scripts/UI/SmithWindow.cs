// Demirci (eşya yükseltme) penceresi: yuvalı düzen.
//
// Kurgu belgesi "10.4 Eşya yükseltme" ve "10.7 Elvoras Grace" (eski adı Koruma Tılsımı). Kurallar sunucudadır (server/internal/game/upgrade.go);
// bu pencere yalnız arayüzdür. Solda yuvalar (ortada büyük Eşya yuvası, altta Scroll, Tılsım ve 3 Ek yuva), sağda
// oyuncunun çantası. Ek yuvalar takı birleştirmesi içindir (birlestirme.yaml, server/internal/game/merge.go): 3 aynı
// takı + Scroll yuvasında Accessory Scroll. Eşya yuvası ile Ek yuvalar birlikte kullanılmaz: birine konunca öteki boşalır. Çantadan yuvaya basılı tutup sürükle ya da dokun (uygun boş yuvaya gider);
// yuvadaki eşyaya dokununca çantaya döner. Yuvalar yalnız çantadaki yuvayı gösterir: eşya sunucuda yerinden oynamaz.
//
// Sonuç gizli kalır: "Yükselt"e basınca ~3 sn'lik örs animasyonu oynar. Sunucunun cevabı ve yeni çanta bu sırada
// gelse de pencere (yuvalar, çanta, yazılar) DONDURULUR; sonuç animasyon bitince tek seferde gösterilir, sonra
// yuvalar ve çanta güncellenir. Sunucu da +7 duyurusunu animasyondan sonra gönderir (delayed.go, upgradeRevealDelay).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class SmithWindow : GameWindow
{
    /// Örs animasyonunun süresi: sonuç en erken bu kadar sonra gösterilir.
    public const double AnimSeconds = 3.0;
    const double AnswerTimeout = 12;
    /// Çekicin indiği anlar.
    static readonly double[] Hits = { 0.45, 1.05, 1.6, 2.15, 2.65 };

    // ------------------------------------------------------------ Yuva tipleri
    // Yeni bir malzeme yuvası eklemek için: SlotKind'a tip ekle, Specs'e satırını yaz (Accepts ve Reject ile).
    // Kilitli yuvalar hiçbir şey kabul etmez ve gri görünür.

    public enum SlotKind { Item, Scroll, Charm, Extra }

    public sealed class SlotSpec
    {
        public SlotKind Kind;
        public string Caption;
        public bool Locked;
        public bool Large;
        /// Çantadaki eşya bu yuvaya konabilir mi.
        public Func<ItemDef, int, bool> Accepts = (_, _) => false;
        /// Kabul edilmeyen eşya bırakılınca gösterilecek yazı.
        public string Reject = "Bu yuva henüz kullanılmıyor.";
    }

    public static readonly SlotSpec[] Specs =
    {
        new SlotSpec
        {
            Kind = SlotKind.Item, Caption = "Eşya", Large = true,
            Accepts = (it, plus) => GameDB.Upgradable(it) && plus < (GameDB.Upgrade?.MaxPlus ?? 10),
            Reject = "Eşya yuvasına yalnız yükseltilebilir eşya konur (silah, zırh, kask, eldiven, çizme).",
        },
        new SlotSpec
        {
            Kind = SlotKind.Scroll, Caption = "Scroll",
            Accepts = (it, _) => it != null && (IsUpgradeScroll(it.Id) || GameDB.IsMergeScroll(it.Id)),
            Reject = "Scroll yuvasına yalnız Upgrade Scroll ya da Accessory Scroll konur.",
        },
        new SlotSpec
        {
            Kind = SlotKind.Charm, Caption = "Grace",
            Accepts = (it, _) => it != null && it.Id == (GameDB.Upgrade?.CharmItem ?? "") && it.Id != "",
            Reject = "Bu yuvaya yalnız Elvoras Grace konur.",
        },
        ExtraSpec(), ExtraSpec(), ExtraSpec(),
    };

    /// Ek yuva: takı birleştirmesi (aynı kodlu ve aynı artılı nadir ya da unique takı).
    static SlotSpec ExtraSpec() => new SlotSpec
    {
        Kind = SlotKind.Extra, Caption = "Takı",
        Accepts = (it, plus) => GameDB.Mergeable(it) && plus < GameDB.MergeMax(it),
        Reject = "Ek yuvalara yalnız birleşebilen nadir ya da unique takı konur (en yüksek artıda olmayan).",
    };

    /// Yükseltme kademelerinde geçen bütün parşömenler.
    public static bool IsUpgradeScroll(string id)
    {
        var u = GameDB.Upgrade;
        if (u == null || string.IsNullOrEmpty(id)) return false;
        foreach (var t in u.Tiers)
            if (t.Scrolls.Contains(id)) return true;
        return false;
    }

    /// Bir yuvaya konmuş eşya: çantadaki yuvası ve (çanta değişirse fark etmek için) kodu.
    struct Placed
    {
        public int Bag;
        public string Id;
        public bool Empty => Bag < 0;
        public static readonly Placed None = new Placed { Bag = -1 };
    }

    // ------------------------------------------------------------ Alanlar

    readonly Placed[] _placed = new Placed[Specs.Length];
    readonly ItemSlot[] _slots = new ItemSlot[Specs.Length];
    readonly Panel[] _frames = new Panel[Specs.Length];
    readonly List<ItemSlot> _bag = new List<ItemSlot>();
    GridContainer _bagGrid;
    Label _gold, _bagInfo, _hint, _banner;
    RichTextLabel _info;
    Button _go;
    Control _stage;
    FxCanvas _fx;
    ToolCanvas _anvil, _hammer;
    DemirciOzeti _ozet;
    Control _blocker;

    bool _busy;          // istek gönderildi, sonuç henüz gösterilmedi: pencere donuk
    double _t;           // animasyon zamanı
    int _nextHit;
    UpgradeResponse _answer;
    Exception _error;
    bool _answered;
    double _bannerT = -1;
    string _lastResult = "";

    public ItemPopup Popup;
    public bool Busy => _busy;

    const float StageW = 880, StageH = 392, BigSlot = 190, SmallSlot = 118;
    const float FxScale = 0.6f;

    public SmithWindow() : base("Demirci · Yükseltme", new Vector2(1660, 980))
    {
        Kisi("demirci");
        for (int i = 0; i < _placed.Length; i++) _placed[i] = Placed.None;
        var h = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 28);
        Body.AddChild(h);

        // Sol: yuvalar, bilgi satırı ve Yükselt.
        var left = new VBoxContainer { CustomMinimumSize = new Vector2(StageW, 0) };
        left.AddThemeConstantOverride("separation", 8);
        h.AddChild(left);
        _gold = UiKit.Label(left, "", UiTheme.FontNormal, UiTheme.Accent);
        BuildStage(left);
        _hint = UiKit.Label(left, "", UiTheme.FontSmall, UiTheme.Error, HorizontalAlignment.Center);
        _hint.CustomMinimumSize = new Vector2(0, 40);
        _info = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 200),
        };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 2);
        left.AddChild(_info);
        _go = UiKit.Button(left, "Yükselt", Press, UiTheme.AccentDark, UiTheme.FontNormal, 86);

        // Sağ: çanta.
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        h.AddChild(right);
        _bagInfo = UiKit.Label(right, "Çanta", UiTheme.FontNormal, UiTheme.Accent);
        var tip = UiKit.Label(right, "Dokun: uygun yuvaya koy · Basılı tut: sürükle\nScroll ve Gold her denemede harcanır, takılıysa Elvoras Grace de.", UiTheme.FontSmall - 4, UiTheme.TextDim);
        tip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(sc);
        _bagGrid = new GridContainer { Columns = 5 };
        _bagGrid.AddThemeConstantOverride("h_separation", 8);
        _bagGrid.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(_bagGrid);
    }

    void BuildStage(Control parent)
    {
        _stage = new Control { CustomMinimumSize = new Vector2(StageW, StageH), ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(_stage);
        var bg = UiKit.Fill(new Panel { MouseFilter = MouseFilterEnum.Ignore });
        var bgs = new StyleBoxFlat { BgColor = new Color(0.06f, 0.06f, 0.08f, 0.85f), BorderColor = new Color(0.32f, 0.28f, 0.22f) };
        bgs.SetBorderWidthAll(2);
        bgs.SetCornerRadiusAll(10);
        bg.AddThemeStyleboxOverride("panel", bgs);
        _stage.AddChild(bg);

        // Efekt: örs eşyanın arkasında, çekiç ve kıvılcımlar önünde. RevealFx'in çizimleri küçültülerek kullanılır.
        _fx = new FxCanvas { MouseFilter = MouseFilterEnum.Ignore, Scale = Vector2.One * FxScale, Size = new Vector2(StageW, StageH) / FxScale };
        _fx.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _anvil = new ToolCanvas { Fx = _fx, ShowHammer = false, MouseFilter = MouseFilterEnum.Ignore, Scale = Vector2.One * FxScale, Size = _fx.Size };
        _hammer = new ToolCanvas { Fx = _fx, ShowAnvil = false, MouseFilter = MouseFilterEnum.Ignore, Scale = Vector2.One * FxScale, Size = _fx.Size };
        _stage.AddChild(_anvil);

        _ozet = UiKit.Fill(new DemirciOzeti { Orta = StageW / 2, OrtaY = 14 + BigSlot / 2 });
        _stage.AddChild(_ozet);

        // Yuvalar: ortada büyük Eşya; altta Parşömen, Tılsım | Ek, Ek, Ek.
        var itemC = new Vector2(StageW / 2, 14 + BigSlot / 2);
        float rowY = 252;
        var pos = new Vector2[Specs.Length];
        pos[0] = itemC - new Vector2(BigSlot, BigSlot) / 2;
        float x = 34;
        for (int i = 1; i < Specs.Length; i++)
        {
            pos[i] = new Vector2(x, rowY);
            x += SmallSlot + 22;
            if (i == 2) x += 72; // malzemeler ile ek yuvalar arasında boşluk
        }
        for (int i = 0; i < Specs.Length; i++)
        {
            var spec = Specs[i];
            float s = spec.Large ? BigSlot : SmallSlot;
            var frame = new Panel { Position = pos[i] - new Vector2(6, 6), Size = new Vector2(s + 12, s + 12), MouseFilter = MouseFilterEnum.Ignore };
            _stage.AddChild(frame);
            _frames[i] = frame;
            int idx = i;
            var slot = new ItemSlot(s)
            {
                Position = pos[i], Size = new Vector2(s, s), Index = i,
                Group = spec.Locked ? null : "demirci", Draggable = !spec.Locked, OnDrop = Dropped,
                EmptyText = spec.Locked ? "Kilitli" : spec.Caption,
                Disabled = spec.Locked,
            };
            if (spec.Locked) slot.Modulate = new Color(0.55f, 0.55f, 0.58f, 0.75f);
            slot.Tapped += () => SlotTapped(idx);
            _stage.AddChild(slot);
            _slots[i] = slot;
            SetFrame(i, false);
        }
        var sep = new ColorRect { Color = new Color(0.4f, 0.36f, 0.3f, 0.5f), Position = new Vector2(34 + 2 * (SmallSlot + 22) + 14, rowY - 6), Size = new Vector2(3, SmallSlot + 12), MouseFilter = MouseFilterEnum.Ignore };
        _stage.AddChild(sep);

        _stage.AddChild(_fx);
        _stage.AddChild(_hammer);
        _fx.Center = itemC / FxScale;
        _fx.Visible = _anvil.Visible = _hammer.Visible = false;

        _banner = UiKit.Label(_stage, "", UiTheme.FontLarge + 10, UiTheme.Accent, HorizontalAlignment.Center);
        _banner.VerticalAlignment = VerticalAlignment.Center;
        _banner.AddThemeConstantOverride("outline_size", 14);
        _banner.AddThemeColorOverride("font_outline_color", Colors.Black);
        _banner.Position = new Vector2(0, itemC.Y - 50);
        _banner.Size = new Vector2(StageW, 100);
        _banner.MouseFilter = MouseFilterEnum.Ignore;
        _banner.Visible = false;
    }

    void SetFrame(int i, bool bad)
    {
        var spec = Specs[i];
        var sb = new StyleBoxFlat
        {
            BgColor = bad ? new Color(0.45f, 0.08f, 0.06f, 0.55f) : new Color(0, 0, 0, 0),
            BorderColor = bad ? UiTheme.Error : spec.Locked ? new Color(0.3f, 0.3f, 0.32f) : spec.Large ? UiTheme.Accent : new Color(0.55f, 0.48f, 0.36f),
        };
        sb.SetBorderWidthAll(bad ? 5 : spec.Large ? 3 : 2);
        sb.SetCornerRadiusAll(8);
        _frames[i].AddThemeStyleboxOverride("panel", sb);
    }

    public override void _Ready()
    {
        // Animasyon sürerken bütün ekranı tutan görünmez perde: pencere kapatılamaz, yeni basış yapılamaz.
        _blocker = new Control { MouseFilter = MouseFilterEnum.Stop, Visible = false, Name = "DemirciPerde" };
        GetParent().CallDeferred(Node.MethodName.AddChild, _blocker);
        _blocker.SetDeferred(Control.PropertyName.AnchorRight, 1f);
        _blocker.SetDeferred(Control.PropertyName.AnchorBottom, 1f);
    }

    protected override bool CanClose() => !_busy;

    // ------------------------------------------------------------ Açma ve yenileme

    /// Çantadaki bir eşya seçili açılır (çanta penceresindeki "Yükselt").
    public void Select(int bagSlot)
    {
        for (int i = 0; i < _placed.Length; i++) _placed[i] = Placed.None;
        _lastResult = "";
        _banner.Visible = false;
        if (bagSlot < 0) return;
        var st = FindBag(bagSlot);
        if (st == null) return;
        var it = GameDB.Item(st.ItemId);
        if (Specs[0].Accepts(it, st.Plus)) { _placed[0] = new Placed { Bag = bagSlot, Id = st.ItemId }; ScrollKoy(); }
        else if (Specs[SpecIndex(SlotKind.Extra)].Accepts(it, st.Plus)) _placed[SpecIndex(SlotKind.Extra)] = new Placed { Bag = bagSlot, Id = st.ItemId };
    }

    /// Eşyanın istediği scroll çantadaysa Scroll yuvasına kendiliğinden konur: her denemede yeniden aranmasın. Yuvada
    /// doğrusu varsa dokunulmaz. Tılsım kendiliğinden konmaz: pahalıdır, kararı oyuncunundur.
    void ScrollKoy()
    {
        var item = PlacedStack(SlotKind.Item);
        if (item == null) return;
        string gerek = GameDB.ScrollFor(GameDB.Item(item.ItemId), item.Plus + 1);
        if (string.IsNullOrEmpty(gerek) || PlacedStack(SlotKind.Scroll)?.ItemId == gerek) return;
        foreach (var s in Client.Inventory.Items)
            if (s.ItemId == gerek) { _placed[SpecIndex(SlotKind.Scroll)] = new Placed { Bag = s.Slot, Id = gerek }; return; }
    }

    /// Ek yuvalara konmuş takılar (çanta yuvaları, sırayla).
    List<ItemStack> PlacedExtras()
    {
        var list = new List<ItemStack>();
        for (int i = 0; i < Specs.Length; i++)
            if (Specs[i].Kind == SlotKind.Extra && !_placed[i].Empty && FindBag(_placed[i].Bag) is ItemStack st) list.Add(st);
        return list;
    }

    /// Birleştirme kipi: Ek yuvalarda takı var.
    bool MergeMode => PlacedExtras().Count > 0;

    ItemStack FindBag(int slot)
    {
        var inv = Client.Inventory;
        if (inv == null || slot < 0) return null;
        foreach (var s in inv.Items) if (s.Slot == slot) return s;
        return null;
    }

    public override void Refresh()
    {
        if (!Visible) return;
        // Sonuç gösterilene kadar hiçbir şey değişmez (yeni çanta sunucudan gelse bile).
        if (_busy) return;
        if (!(PlayerCombat.Instance?.NearNpc("demirci") ?? true))
        {
            Close();
            return;
        }
        Validate();
        var inv = Client.Inventory;
        _shownGold = Client.Me?.Gold ?? 0;
        _gold.Text = Gold(_shownGold);

        int size = inv?.Size > 0 ? inv.Size : 30;
        while (_bag.Count < size)
        {
            int idx = _bag.Count;
            var slot = new ItemSlot(108) { Group = "demirci_canta", Index = idx, Draggable = true, OnDrop = Dropped };
            slot.Tapped += () => BagTapped(idx);
            _bagGrid.AddChild(slot);
            _bag.Add(slot);
        }
        for (int i = 0; i < _bag.Count; i++)
        {
            _bag[i].Visible = i < size;
            _bag[i].Set(null, 0);
            _bag[i].Modulate = Colors.White;
        }
        int used = 0;
        if (inv != null)
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _bag.Count)
                {
                    _bag[st.Slot].Set(st.ItemId, st.Count, st.Plus);
                    _bag[st.Slot].Kilitli = st.Locked;
                    // Demirci'de işe yaramayan eşya soluk: yükseltilecekler hemen seçilsin.
                    var tanim = GameDB.Item(st.ItemId);
                    if (!Array.Exists(Specs, x => x.Accepts(tanim, st.Plus))) _bag[st.Slot].Modulate = new Color(1, 1, 1, 0.35f);
                    used++;
                }
        // Yuvaya konmuş eşya çantada soluk görünür (yerinden oynamaz).
        foreach (var p in _placed)
            if (!p.Empty && p.Bag < _bag.Count) _bag[p.Bag].Modulate = new Color(1, 1, 1, 0.3f);
        _bagInfo.Text = $"Çanta ({used}/{size})";

        for (int i = 0; i < Specs.Length; i++)
        {
            var st = _placed[i].Empty ? null : FindBag(_placed[i].Bag);
            if (st == null) _slots[i].Set(null, 0);
            else _slots[i].Set(st.ItemId, Specs[i].Kind is SlotKind.Item or SlotKind.Extra ? 1 : st.Count, st.Plus);
        }
        ShowInfo();
    }

    long _shownGold = -1;

    /// Gold değişince (ör. tüccarda satış) ücretin rengi ve Yükselt düğmesi güncellensin.
    public void GoldChanged(long gold)
    {
        if (Visible && !_busy && gold != _shownGold) Refresh();
    }

    /// Çanta değiştiyse (eşya yandı, parşömen bitti, yer değişti) artık geçerli olmayan yuvaları boşalt.
    void Validate()
    {
        for (int i = 0; i < _placed.Length; i++)
        {
            if (_placed[i].Empty) continue;
            var st = FindBag(_placed[i].Bag);
            if (st == null || st.ItemId != _placed[i].Id || !Specs[i].Accepts(GameDB.Item(st.ItemId), st.Plus))
                _placed[i] = Placed.None;
        }
    }

    int SpecIndex(SlotKind k)
    {
        for (int i = 0; i < Specs.Length; i++) if (Specs[i].Kind == k) return i;
        return -1;
    }

    ItemStack PlacedStack(SlotKind k)
    {
        int i = SpecIndex(k);
        return i < 0 || _placed[i].Empty ? null : FindBag(_placed[i].Bag);
    }

    // ------------------------------------------------------------ Bilgi satırı ve Yükselt düğmesi

    /// Yükselt'e basılabilir mi; değilse neden (düğmenin altında yazılmaz, bilgi satırında renkle görünür).
    bool _ready;
    bool _needConfirm;

    void ShowInfo()
    {
        for (int i = 0; i < Specs.Length; i++) SetFrame(i, false);
        _hint.Text = "";
        _ready = false;
        _needConfirm = false;
        _merging = false;
        _ozet.Temizle();
        var item = PlacedStack(SlotKind.Item);
        var it = item != null ? GameDB.Item(item.ItemId) : null;
        var sb = new System.Text.StringBuilder();
        if (_lastResult != "") sb.Append(_lastResult).Append('\n');
        if (it == null && MergeMode)
        {
            ShowMergeInfo(sb);
            return;
        }
        if (it == null)
        {
            sb.Append("[color=#a0a4ad]Çantadan yükseltilecek eşyayı Eşya yuvasına koy (dokun ya da sürükle).\n" +
                      "Takı birleştirmek için 3 aynı takıyı Takı yuvalarına, Accessory Scroll'u Scroll yuvasına koy.[/color]");
            _info.Text = sb.ToString();
            _go.Disabled = true;
            _go.Text = "Yükselt";
            return;
        }
        int target = item.Plus + 1;
        int burnFrom = GameDB.Upgrade?.BurnFrom ?? 4;
        string need = GameDB.ScrollFor(it, target);
        var scroll = PlacedStack(SlotKind.Scroll);
        bool scrollOk = scroll != null && scroll.ItemId == need;
        if (scroll != null && !scrollOk)
        {
            int si = SpecIndex(SlotKind.Scroll);
            SetFrame(si, true);
            _hint.Text = $"Bu basamak için {GameDB.ItemName(need)} gerekir.";
        }
        var charm = PlacedStack(SlotKind.Charm);
        bool burnStep = target >= burnFrom;
        long fee = GameDB.UpgradeFee(it, target);
        long gold = Client.Me?.Gold ?? 0;
        int chance = !burnStep ? 100 : charm != null ? GameDB.CharmSuccessPercent(target) : GameDB.SuccessPercent(target);

        _ozet.Goster(it, item.Plus, target, chance);
        sb.Append($"[b]{GameDB.ColoredName(item.ItemId, item.Plus)}[/b]\n");
        string nc = scroll == null ? "a0a4ad" : scrollOk ? "8fd18f" : "ff6b6b";
        sb.Append($"Gereken Scroll: [color=#{nc}]{GameDB.ItemName(need)}[/color]\n");
        string gc = gold >= fee ? "e0a838" : "ff6b6b";
        sb.Append($"Ücret: [color=#{gc}]{Gold(fee)}{(gold < fee ? " (Gold yetmiyor)" : "")}[/color]");
        if (!burnStep)
            sb.Append(charm != null ? "   ·   Elvoras Grace: takılı (bu basamakta harcanmaz)\n" : "   ·   Elvoras Grace: yok\n");
        else
            sb.Append(charm != null
                ? $"   ·   Elvoras Grace: [color=#7fe0d0]takılı (şans %{GameDB.SuccessPercent(target)} → %{chance})[/color]\n"
                : $"   ·   Elvoras Grace: yok (takarsan şans %{GameDB.CharmSuccessPercent(target)})\n");
        sb.Append("Başarısız olursa: ");
        if (!burnStep) sb.Append($"[color=#8fd18f]başarısızlık yok, +{burnFrom}'e kadar kesin başarı[/color]");
        else if (chance >= 100) sb.Append("[color=#8fd18f]başarısızlık yok, Elvoras Grace ile kesin başarı[/color]");
        else sb.Append("[color=#ff6b6b]Eşya yanar[/color]");
        _info.Text = sb.ToString();

        _ready = scrollOk && gold >= fee;
        _needConfirm = chance < 100;
        _go.Disabled = !_ready;
        _go.Text = $"Yükselt  (+{item.Plus} → +{target})";
    }

    bool _merging;

    /// Birleştirme kipinin bilgi satırı ve düğmesi.
    void ShowMergeInfo(System.Text.StringBuilder sb)
    {
        _merging = true;
        var acc = PlacedExtras();
        var first = acc[0];
        var it = GameDB.Item(first.ItemId);
        int need = GameDB.Merge?.Count ?? 3, target = first.Plus + 1;
        string scrollId = GameDB.Merge?.ScrollItem ?? "";
        var scroll = PlacedStack(SlotKind.Scroll);
        bool scrollOk = scroll != null && scroll.ItemId == scrollId;
        if (scroll != null && !scrollOk)
        {
            SetFrame(SpecIndex(SlotKind.Scroll), true);
            _hint.Text = $"Birleştirme için {GameDB.ItemName(scrollId)} gerekir.";
        }
        long fee = GameDB.UpgradeFee(it, target);
        long gold = Client.Me?.Gold ?? 0;
        _ozet.Goster(it, first.Plus, target, 100);
        sb.Append($"[b]{GameDB.ColoredName(first.ItemId, first.Plus)}   {acc.Count}/{need} takı[/b]\n");
        string nc = scroll == null ? "a0a4ad" : scrollOk ? "8fd18f" : "ff6b6b";
        sb.Append($"Gereken Scroll: [color=#{nc}]{GameDB.ItemName(scrollId)}[/color]\n");
        string gc = gold >= fee ? "e0a838" : "ff6b6b";
        sb.Append($"Ücret: [color=#{gc}]{Gold(fee)}{(gold < fee ? " (Gold yetmiyor)" : "")}[/color]\n");
        sb.Append($"[color=#a0a4ad]{need} takı tek bir +{target} takı olur, takı yanmaz. En fazla +{GameDB.MergeMax(it)}.[/color]");
        _info.Text = sb.ToString();
        _ready = acc.Count == need && scrollOk && gold >= fee;
        _go.Disabled = !_ready;
        _go.Text = $"Birleştir  (+{first.Plus} → +{target})";
    }

    // ------------------------------------------------------------ Yerleştirme

    /// Çantadaki eşyaya dokunuldu: uygun boş yuvaya git; boş yoksa aynı tipteki yuvadakinin yerine geç.
    void BagTapped(int bag)
    {
        if (_busy) return;
        var st = FindBag(bag);
        if (st == null) return;
        int placedAt = Array.FindIndex(_placed, p => p.Bag == bag);
        if (placedAt >= 0)
        {
            _placed[placedAt] = Placed.None;
            Refresh();
            return;
        }
        var it = GameDB.Item(st.ItemId);
        int target = -1;
        for (int i = 0; i < Specs.Length && target < 0; i++)
            if (!Specs[i].Locked && _placed[i].Empty && Specs[i].Accepts(it, st.Plus)) target = i;
        for (int i = 0; i < Specs.Length && target < 0; i++)
            if (!Specs[i].Locked && Specs[i].Accepts(it, st.Plus)) target = i;
        if (target < 0)
        {
            // Yükseltmede kullanılmayan eşya: bilgisini göster.
            if (Popup != null) Popup.Show(st.ItemId, st.Count, Array.Empty<(string, Action)>(), st.Plus,
                "[color=#a0a4ad]Bu eşya yükseltmede kullanılmaz.[/color]");
            else GameUI.Instance?.Toast("Bu eşya yükseltmede kullanılmaz.");
            return;
        }
        if (!Place(target, bag, st) || Specs[target].Kind != SlotKind.Item) return;
        ScrollKoy();
        Refresh();
    }

    bool Place(int slotIdx, int bag, ItemStack st)
    {
        var spec = Specs[slotIdx];
        var it = GameDB.Item(st.ItemId);
        if (spec.Locked || !spec.Accepts(it, st.Plus))
        {
            GameUI.Instance?.Toast(spec.Locked ? "Bu yuva henüz kullanılmıyor." : spec.Reject);
            return false;
        }
        // Ek yuvalarda yalnız aynı kodlu ve aynı artılı takı durur.
        if (spec.Kind == SlotKind.Extra)
            foreach (var o in PlacedExtras())
                if (o.Slot != bag && _placed[slotIdx].Bag != o.Slot && (o.ItemId != st.ItemId || o.Plus != st.Plus))
                {
                    GameUI.Instance?.Toast("Yalnız aynı takının aynı artılıları birleşir.");
                    return false;
                }
        // Eşya yuvası ile Ek yuvalar birlikte kullanılmaz: birine konunca öteki boşalır.
        for (int i = 0; i < _placed.Length; i++)
            if ((spec.Kind == SlotKind.Item && Specs[i].Kind == SlotKind.Extra) || (spec.Kind == SlotKind.Extra && Specs[i].Kind == SlotKind.Item))
                _placed[i] = Placed.None;
        // Aynı çanta yuvası iki yuvada durmasın.
        for (int i = 0; i < _placed.Length; i++) if (_placed[i].Bag == bag) _placed[i] = Placed.None;
        _placed[slotIdx] = new Placed { Bag = bag, Id = st.ItemId };
        // Eşya değişince eski sonuç yazısı silinir.
        if (spec.Kind == SlotKind.Item) _lastResult = "";
        _banner.Visible = false;
        Refresh();
        return true;
    }

    void SlotTapped(int i)
    {
        if (_busy || Specs[i].Locked || _placed[i].Empty) return;
        _placed[i] = Placed.None;
        if (Specs[i].Kind == SlotKind.Item) _lastResult = "";
        Refresh();
    }

    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (_busy || to == src) return;
        if (src.Group == "demirci_canta")
        {
            if (to == null || to.Group != "demirci") return;
            var st = FindBag(src.Index);
            if (st != null) Place(to.Index, src.Index, st);
        }
        else if (src.Group == "demirci")
        {
            // Yuvadan sürükleyip başka yere bırakınca çantaya döner; başka yuvaya bırakınca oraya geçer.
            var p = _placed[src.Index];
            if (p.Empty) return;
            if (to != null && to.Group == "demirci")
            {
                var st = FindBag(p.Bag);
                if (st != null) Place(to.Index, p.Bag, st);
                return;
            }
            _placed[src.Index] = Placed.None;
            Refresh();
        }
    }

    // ------------------------------------------------------------ Yükselt

    void Press()
    {
        if (_busy || !_ready) return;
        if (_merging)
        {
            GoMerge();
            return;
        }
        if (_needConfirm)
        {
            var item = PlacedStack(SlotKind.Item);
            int hedef = item.Plus + 1, duz = GameDB.SuccessPercent(hedef), tilsimli = GameDB.CharmSuccessPercent(hedef);
            string sans = PlacedStack(SlotKind.Charm) != null
                ? $"Elvoras Grace takılı, şansın %{tilsimli}."
                : $"Elvoras Grace takılı değil, şansın %{duz} (takarsan %{tilsimli}).";
            GameUI.Instance.ShowConfirm("Eşya yanabilir",
                $"{sans} +{hedef} başarısız olursa {GameDB.ItemName(item.ItemId, item.Plus)} YANAR (kalıcı olarak silinir).\n\nEmin misin?",
                "Evet, yükselt", Go, tehlikeli: true);
            return;
        }
        Go();
    }

    void Go()
    {
        if (_busy) return;
        Refresh(); // onay penceresi açıkken çanta değişmiş olabilir
        if (!_ready) return;
        var item = PlacedStack(SlotKind.Item);
        var it = GameDB.Item(item.ItemId);
        int target = item.Plus + 1;
        bool charm = PlacedStack(SlotKind.Charm) != null && target >= (GameDB.Upgrade?.BurnFrom ?? 4);
        int bag = item.Slot;
        StartAnim();
        Send();

        async void Send()
        {
            try
            {
                _answer = await Client.UpgradeAsync(bag, charm);
            }
            catch (Exception e)
            {
                _error = e;
            }
            _answered = true;
        }
    }

    /// Pencereyi dondur ve örs animasyonunu başlat: bundan sonra sonuç gösterilene kadar Refresh hiçbir şeyi değiştirmez.
    void StartAnim()
    {
        _busy = true;
        _answered = false;
        _answer = null;
        _error = null;
        _t = 0;
        _nextHit = 0;
        _banner.Visible = false;
        _bannerT = -1;
        _go.Disabled = true;
        _go.Text = "Demirci çalışıyor...";
        _blocker.Visible = true;
        _blocker.MoveToFront();
        SlotDrag.Instance?.Cancel();
        if (Popup != null) Popup.Visible = false;
        _fx.Reset();
        _fx.Visible = _anvil.Visible = _hammer.Visible = true;
        _fx.Anvil = true;
        _fx.Glow = new Color(1f, 0.55f, 0.15f);
        _fx.GlowRadius = 110;
    }

    /// Birleştirme isteği: yükseltmeyle aynı örs animasyonu, sonuç sonunda gösterilir.
    void GoMerge()
    {
        Refresh();
        if (!_ready || !_merging) return;
        var slots = new List<int>();
        foreach (var st in PlacedExtras()) slots.Add(st.Slot);
        StartAnim();
        Send();

        async void Send()
        {
            try
            {
                var r = await Client.MergeAsync(slots);
                _answer = r == null ? null : new UpgradeResponse { Result = r.Result, Message = r.Message, Slot = r.Slot, Success = r.Result == ResultCode.Ok, Plus = r.Plus };
            }
            catch (Exception e)
            {
                _error = e;
            }
            _answered = true;
        }
    }

    public override void _Process(double delta)
    {
        if (_bannerT >= 0)
        {
            _bannerT += delta;
            // Sonuç yazısı 2,5 sn kalır, sonra söner (bilgi satırında kalır).
            float a = Mathf.Clamp(1f - (float)(_bannerT - 2.5) / 0.6f, 0, 1);
            _banner.Modulate = new Color(1, 1, 1, a);
            float s = Mathf.Min(1f, 0.4f + (float)_bannerT * 4f);
            _banner.PivotOffset = _banner.Size / 2;
            _banner.Scale = new Vector2(s, s);
            if (a <= 0)
            {
                _banner.Visible = false;
                _bannerT = -1;
            }
        }
        if (!_busy)
        {
            if (_fx.Visible)
            {
                _fx.Step((float)delta);
                _fx.Rays = Mathf.Max(0, _fx.Rays - (float)delta * 0.5f);
                _fx.GlowRadius = Mathf.Max(0, _fx.GlowRadius - (float)delta * 60);
                _fx.Flames = Mathf.Max(0, _fx.Flames - (float)delta * 0.6f);
                if (_bannerT < 0 && _fx.GlowRadius <= 0) HideFx();
            }
            return;
        }
        _t += delta;
        // Sunucu hata verdiyse (ör. Demirci'den uzaklaştı) hiçbir şey olmamıştır: hemen bitir.
        if (_answered && (_error != null || _answer == null || _answer.Result != ResultCode.Ok))
        {
            Finish(false);
            return;
        }
        if (_t > AnswerTimeout && !_answered)
        {
            _error = new Exception("Sunucudan cevap gelmedi.");
            Finish(false);
            return;
        }
        Animate((float)delta);
        if (_answered && _t >= AnimSeconds) Finish(true);
    }

    void HideFx()
    {
        _fx.Reset();
        _fx.Anvil = false;
        _fx.Visible = _anvil.Visible = _hammer.Visible = false;
    }

    void Animate(float dt)
    {
        double t = _t;
        double last = -1, next = 99;
        foreach (var h in Hits) if (t >= h) last = h;
        foreach (var h in Hits) if (t < h) { next = h; break; }
        float swing;
        if (next < 90)
        {
            float into = (float)(next - t);
            swing = into > 0.2f ? 1f : Mathf.Pow(into / 0.2f, 1.6f);
            if (last >= 0 && t - last < 0.22) swing = Mathf.Min(swing, (float)((t - last) / 0.22));
        }
        else swing = Mathf.Clamp((float)((t - last) / 0.3), 0, 1);
        _fx.Hammer = swing;
        if (_nextHit < Hits.Length && t >= Hits[_nextHit])
        {
            _nextHit++;
            // Her vuruşta aynı kıvılcım: sonuçla ilgisi yok.
            _fx.Burst(_fx.Center + new Vector2(0, -10), 30, new Color(1f, 0.6f, 0.15f), 420, 0.55f, 900);
            _fx.GlowPulse = 1f;
        }
        float charge = Mathf.Clamp((float)(t / AnimSeconds), 0, 1);
        _fx.Rays = 0.1f + 0.35f * charge;
        _fx.RaySpin = 0.5f;
        _fx.GlowRadius = 100 + 70 * charge;
        _fx.Step(dt);
    }

    /// Animasyon bitti (ya da istek başarısız oldu): sonucu tek seferde göster, sonra yuvaları ve çantayı güncelle.
    void Finish(bool ok)
    {
        _busy = false;
        _blocker.Visible = false;
        _fx.Hammer = -1;
        LastAnimSeconds = _t;
        if (!ok)
        {
            HideFx();
            if (_error != null) GameUI.Instance?.ShowMessage("Olmadı", GameTexts.Describe(_error));
            else if (_answer != null) Fail(_answer.Result, _answer.Message);
            Refresh();
            return;
        }
        var r = _answer;
        var itemPlaced = _placed[SpecIndex(SlotKind.Item)];
        string name = GameDB.ItemName(itemPlaced.Id);
        Color col;
        if (_merging)
        {
            var ex = Array.FindIndex(Specs, x => x.Kind == SlotKind.Extra);
            string mid = _placed[ex].Id;
            col = new Color(1f, 0.82f, 0.3f);
            _banner.Text = $"Birleşti! +{r.Plus}";
            _lastResult = $"[color=#8fd18f][b]Son birleştirme: Başarılı! {UiKit.EscapeBb(GameDB.ItemName(mid, r.Plus))} oldu[/b][/color]";
            _fx.Burst(_fx.Center, 90, col, 700, 1.0f, 300);
            _fx.Rays = 1f;
            _fx.GlowRadius = 220;
            // Takılar ve Scroll harcandı: yuvalar boşalır; çıkan takı ilk Ek yuvaya konur (bir üst artıya devam için).
            for (int i = 0; i < Specs.Length; i++)
                if (Specs[i].Kind == SlotKind.Extra || Specs[i].Kind == SlotKind.Scroll) _placed[i] = Placed.None;
            _placed[ex] = new Placed { Bag = r.Slot, Id = mid };
        }
        else if (r.Success)
        {
            col = new Color(1f, 0.82f, 0.3f);
            _banner.Text = $"Başarılı! +{r.Plus}";
            _lastResult = $"[color=#8fd18f][b]Son deneme: Başarılı! {UiKit.EscapeBb(name)} artık +{r.Plus}[/b][/color]";
            _fx.Burst(_fx.Center, 90, col, 700, 1.0f, 300);
            _fx.Rays = 1f;
            _fx.GlowRadius = 220;
        }
        else
        {
            col = UiTheme.Error;
            _banner.Text = "Başarısız, eşya yandı";
            _lastResult = $"[color=#ff6b6b][b]Son deneme: Başarısız, {UiKit.EscapeBb(name)} yandı.[/b][/color]";
            _fx.Burst(_fx.Center, 60, new Color(1f, 0.35f, 0.1f), 500, 0.9f, 200);
            _fx.Flames = 1f;
            _fx.GlowRadius = 160;
        }
        _banner.AddThemeColorOverride("font_color", col);
        _banner.Visible = true;
        _banner.Modulate = Colors.White;
        _bannerT = 0;
        _fx.Glow = col;
        GD.Print($"[DEMIRCI] sonuç gösterildi: {_banner.Text}");

        // Parşömen ve tılsım harcandı: yuvaları boşalır. Eşya yuvada kalır (yandıysa Validate boşaltır).
        _placed[SpecIndex(SlotKind.Scroll)] = Placed.None;
        _placed[SpecIndex(SlotKind.Charm)] = Placed.None;
        Validate();
        ScrollKoy();   // arka arkaya deneme: sıradaki scroll hazır gelir
        Refresh();
    }

    // ------------------------------------------------------------ Test yardımcıları (DevAutomation)

    /// Pencerede oyuncunun gördüğü her şeyin özeti (efekt çizimi hariç): animasyon sırasında değişmemeli.
    public string Fingerprint()
    {
        var sb = new System.Text.StringBuilder();
        void Walk(Node n)
        {
            if (n == _fx || n == _anvil || n == _hammer) return;
            if (n is CanvasItem ci) sb.Append(ci.Visible ? 'v' : 'h').Append(ci.Modulate.ToHtml());
            switch (n)
            {
                case ItemSlot s: sb.Append($"[{s.ItemId}|{s.Count}|{s.Plus}|{s.Disabled}]"); break;
                case Button b: sb.Append($"<{b.Text}|{b.Disabled}>"); break;
                case RichTextLabel r: sb.Append('{').Append(r.Text).Append('}'); break;
                case Label l: sb.Append('(').Append(l.Text).Append(')'); break;
                case Panel p when p.GetThemeStylebox("panel") is StyleBoxFlat f: sb.Append(f.BorderColor.ToHtml()); break;
            }
            foreach (var c in n.GetChildren()) Walk(c);
        }
        Walk(this);
        if (Popup != null) sb.Append(Popup.Visible);
        return sb.ToString();
    }

    public double LastAnimSeconds { get; private set; }
    public ItemSlot SlotOf(SlotKind k) => _slots[SpecIndex(k)];
    public ItemSlot BagSlot(int i) => i >= 0 && i < _bag.Count ? _bag[i] : null;
    public Button UpgradeButton => _go;
    public string Hint => _hint.Text;
    public string InfoText => _info.Text;
    public string BannerText => _banner.Visible ? _banner.Text : "";
    public bool ScrollFrameRed => _frames[SpecIndex(SlotKind.Scroll)].GetThemeStylebox("panel") is StyleBoxFlat f && f.BorderColor == UiTheme.Error;
    public void TapBag(int i) => BagTapped(i);
    public void TapSlot(SlotKind k) => SlotTapped(SpecIndex(k));
    public void PressUpgrade() => Press();
}

/// Örsün iki yanındaki özet: solda başarı şansı (büyük yüzde ve çubuk), sağda kaçtan kaça çıkacağı ve artan değerleri.
/// Arkada ocağın kor ışığı; hedef artı büyüdükçe kızarır.
public partial class DemirciOzeti : Control
{
    public float Orta, OrtaY;
    ItemDef _it;
    int _arti, _hedef, _sans;

    public DemirciOzeti() => MouseFilter = MouseFilterEnum.Ignore;

    public void Temizle() { _it = null; QueueRedraw(); }

    public void Goster(ItemDef it, int arti, int hedef, int sans)
    {
        (_it, _arti, _hedef, _sans) = (it, arti, hedef, sans);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = new Vector2(Orta, OrtaY);
        float guc = _it == null ? 0.28f : 0.4f + 0.05f * _hedef;
        HudArt.Daire(this, "daire_isik", c, 330, new Color(1f, 0.45f, 0.14f, guc * 0.5f));
        HudArt.Daire(this, "daire_isik", c, 190, new Color(1f, 0.62f, 0.25f, guc));
        if (_it == null) return;

        float sol = (Orta - 105) / 2, sag = Size.X - sol;
        var renk = _sans >= 80 ? new Color(0.56f, 0.86f, 0.56f) : _sans >= 40 ? new Color(0.92f, 0.78f, 0.4f) : new Color(1f, 0.42f, 0.42f);
        HudArt.Text(this, "Başarı şansı", new Vector2(sol, OrtaY - 58), 27, UiTheme.TextDim, 4);
        HudArt.Text(this, "%" + _sans, new Vector2(sol, OrtaY - 4), 68, renk, 8);
        var cubuk = new Rect2(sol - 110, OrtaY + 48, 220, 16);
        HudArt.RoundRect(this, cubuk, new Color(0, 0, 0, 0.6f), 8, new Color(1, 1, 1, 0.12f), 1);
        if (_sans > 3) HudArt.RoundRect(this, new Rect2(cubuk.Position + new Vector2(2, 2), new Vector2(216 * _sans / 100f, 12)), renk, 6);

        var satirlar = new List<string>();
        var (a0, d0) = GameDB.Power(_it, _arti);
        var (a1, d1) = GameDB.Power(_it, _hedef);
        if (a1 != a0) satirlar.Add($"Saldırı {UiKit.Sayi(a0)} → {UiKit.Sayi(a1)}");
        if (d1 != d0) satirlar.Add($"Defans {UiKit.Sayi(d0)} → {UiKit.Sayi(d1)}");
        if (GameDB.Mergeable(_it))
            foreach (var (ad, v) in new[] { ("Güç", _it.Str), ("Çeviklik", _it.Dex), ("Zekâ", _it.Int), ("Dayanıklılık", _it.Vit) })
                if (v != 0 && satirlar.Count < 3) satirlar.Add($"{ad} {GameDB.AccStat(_it, v, _arti)} → {GameDB.AccStat(_it, v, _hedef)}");
        float y = OrtaY - 34 - 17 * (satirlar.Count - 1);
        HudArt.Text(this, $"+{_arti} → +{_hedef}", new Vector2(sag, y), 56, HudArt.Gold, 8);
        y += 58;
        foreach (var s in satirlar)
        {
            int fs = 29;
            while (fs > 20 && UiYazi.Kalin.GetStringSize(s, HorizontalAlignment.Left, -1, fs).X > 2 * sol - 16) fs--;
            HudArt.Text(this, s, new Vector2(sag, y), fs, new Color(0.6f, 0.92f, 0.6f), 4);
            y += 36;
        }
    }
}
