// Sol tarafta, görev takipçisinin altında küçük öneri kartı: çantaya takılıdan daha iyi bir eşya girince "Tak",
// dağıtılmamış stat puanı varken "Dağıt", çanta dolunca "Tüccar", şehirdeyken alınmamış ödül ya da kapalı kutu varsa
// "Git", bedava çark hakkı varsa "Çevir", Gold'u yetip takılıdan iyi olan dükkân eşyası varsa "Git", uzun yolda bineği varken "Bin". Tek dokunuşla yapılır ya da × ile kapatılır; kapatılan öneri yinelenmez.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class OneriKarti : PanelContainer
{
    public Action OnStats, OnKule, OnCark;

    readonly EsyaResmi _resim;
    readonly RichTextLabel _yazi;
    readonly Button _yap;
    readonly HashSet<string> _kapatilan = new();
    string _anahtar = "";      // şu an gösterilen öneri
    int _puanKapali = -1;      // puan önerisi bu seviyede kapatıldı
    int _alKapali = -1;        // dükkân önerisi bu seviyede bir kez çıktı: silah dışında yenisi söylenmez (dükkânda işaretli)
    double _sonra;
    Action _isle;

    static GameClient Client => NetworkManager.Instance.Client;

    /// Denemeler için: gösterilen önerinin anahtarı ("esya:…", "puan", "canta", "al:…", "iksir:…", "odul", "cark", "kutu", "kule", "binek"; yoksa boş) ve düğmesi.
    public string Anahtar => Visible ? _anahtar : "";
    public Button Dugme => _yap;

    public OneriKarti()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var sb = UiTheme.Box(new Color(0.03f, 0.05f, 0.05f, 0.72f), 10);
        sb.BorderColor = new Color(0.45f, 0.8f, 0.45f, 0.7f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        AddThemeStyleboxOverride("panel", sb);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 10);
        AddChild(h);
        _resim = new EsyaResmi { CustomMinimumSize = new Vector2(76, 76), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        h.AddChild(_resim);
        _yazi = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        _yazi.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 4);
        _yazi.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall - 2);
        h.AddChild(_yazi);
        _yap = UiKit.Button(h, "Tak", Yap, new Color(0.18f, 0.45f, 0.2f), UiTheme.FontNormal - 2, 76);
        _yap.CustomMinimumSize = new Vector2(112, 76);
        _yap.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var x = UiKit.Button(h, "×", Kapat, UiTheme.Button, UiTheme.FontNormal, 76);
        x.CustomMinimumSize = new Vector2(60, 76);
        x.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Visible = false;
    }

    public void Sifirla()
    {
        _kapatilan.Clear();
        _puanKapali = _alKapali = -1;
        _kule = null;
        _kuleSor = 0;
        WheelWindow.DurumSil();
        MagazaWindow.DurumSil();
        Visible = false;
        _anahtar = "";
    }

    void Yap()
    {
        var i = _isle;
        // Binek: sunucu reddederse (dövüş yeni bittiyse) birazdan yeniden önerilsin.
        if (_anahtar == "binek") { Visible = false; _anahtar = ""; _sonra = 6; }
        else Kapat();
        i?.Invoke();
    }

    public void Kapat()
    {
        if (_anahtar == "puan") _puanKapali = Client.Me?.Level ?? 0;
        else if (_anahtar != "") _kapatilan.Add(_anahtar);
        if (_anahtar.StartsWith("al:")) _alKapali = Client.Me?.Level ?? 0;
        Visible = false;
        _anahtar = "";
        _sonra = 0.6;   // sunucunun cevabı gelsin
    }

    public override void _Process(double delta)
    {
        _sonra -= delta;
        if (_sonra > 0) return;
        _sonra = 0.5;
        Yenile();
    }

    void Yenile()
    {
        var me = Client.Me;
        if (me == null || me.Dead || Client.InDuel || Client.InCastle || !GameDB.Ready) { Visible = false; _anahtar = ""; return; }
        if (DahaIyi(out var st, out var yerine))
        {
            string k = $"esya:{st.ItemId}+{st.Plus}";
            if (_anahtar == k && Visible) return;
            _anahtar = k;
            var it = GameDB.Item(st.ItemId);
            _resim.ItemId = st.ItemId;
            _resim.Visible = _resim.HasIcon;
            _yazi.Text = $"[b]{GameDB.ColoredName(st.ItemId, st.Plus)}[/b]\n" + Fark(it, st.Plus, yerine);
            _yap.Text = "Tak";
            string id = st.ItemId;
            int plus = st.Plus;
            _isle = () =>
            {
                // Bu arada yer değiştirmiş olabilir: eşyayı şimdiki yuvasında bul.
                foreach (var s in Client.Inventory.Items)
                    if (s.ItemId == id && s.Plus == plus) { Tak(s); return; }
            };
            Visible = true;
            return;
        }
        if (me.FreePoints > 0 && _puanKapali != me.Level)
        {
            if (_anahtar == "puan" && Visible) return;
            _anahtar = "puan";
            _resim.Visible = false;
            _yazi.Text = $"[b]{me.FreePoints} stat puanın var[/b]\n[color=#a0a4ad]Dağıt, güçlen[/color]";
            _yap.Text = "Dağıt";
            _isle = () => OnStats?.Invoke();
            Visible = true;
            return;
        }
        if (!Client.InTower && (Yol(me) || Kule(me))) return;
        Visible = false;
        _anahtar = "";
    }

    // ---------------- Nöbet Kulesi ----------------

    TowerInfo _kule;
    double _kuleSor;   // bilgi bu andan önce yeniden istenmez (sn)

    /// Bugün kuleye hiç çıkmamış oyuncuya, dövüşmezken ve yolda değilken bir kez hatırlatır.
    bool Kule(PlayerState me)
    {
        if (KuleSahnesi.Tarif is not { } d || me.Level < d.MinLevel || _kapatilan.Contains("kule")) return false;
        if ((OtoYuruyus.Instance?.Aktif ?? false) || (PlayerCombat.Instance?.Attacking ?? false)) return _anahtar == "kule" && Visible;
        double simdi = Time.GetTicksMsec() / 1000.0;
        if (_kule == null)
        {
            // Oyuna girer girmez değil: önce öbür öneriler görünsün.
            if (_kuleSor == 0) _kuleSor = simdi + 20;
            else if (simdi >= _kuleSor) { _kuleSor = simdi + 60; Client.TowerInfoReq(); }
            return false;
        }
        if (_kule.TodayFloor > 0 || _kule.Blocked != "") return false;
        return _kule.BestFloor == 0
            ? Goster("kule", "Nöbet Kulesi açık", "Tek başına çık, sandıkları al", "Bak", () => OnKule?.Invoke())
            : Goster("kule", "Bugün nöbet tutmadın", $"Rekorun {_kule.BestFloor}. kat", "Bak", () => OnKule?.Invoke());
    }

    public override void _EnterTree() => Client.OnTowerInfo += KuleBilgisi;
    public override void _ExitTree() => Client.OnTowerInfo -= KuleBilgisi;
    void KuleBilgisi(TowerInfo b) => _kule = b;

    // ---------------- Yol gösteren öneriler ----------------

    /// Yürüyüş bundan uzunsa bineğe binmek önerilir (m).
    const float BinekYolu = 80f;
    /// Sunucu dövüşten hemen sonra bindirmez (binekler.yaml → dovus_sonrasi_sn 5); o kadar önerme.
    const double DovusSonrasi = 6.5;
    /// Avdan yalnız takı ya da zırh için geri çağırmaya değecek Gold.
    const long BolGold = 2000;

    readonly long[] _iksirEnCok = new long[2];   // öneri kapandığından beri çantadaki en çok iksir (can, mana)

    bool Yol(PlayerState me)
    {
        var y = OtoYuruyus.Instance;
        if (y == null) return false;
        if (y.Aktif)
        {
            // Yoldayken yalnız binek: başka bir yere çağırmak yürüyüşü böler.
            var ms = Client.Mounts;
            if (ms == null || ms.Active != "" || ms.Owned.Count == 0 || y.DovussuzSure < DovusSonrasi || (y.Kalan < BinekYolu && _anahtar != "binek")) return false;
            var m = GameDB.Mount(ms.Owned[0]);
            if (m == null) return false;
            string id = m.Id;
            return Goster("binek", m.Name, "Yol uzun, binekle daha hızlı", "Bin", () => Client.ToggleMount(id));
        }
        if (PlayerCombat.Instance?.Attacking ?? false) return false;

        var inv = Client.Inventory;
        if (inv != null && inv.Size > 0 && inv.Items.Count >= inv.Size)
        {
            if (OtoYuruyus.YakinTuccar() != null && !(PlayerCombat.Instance?.NearNpc("tuccar") ?? false) &&
                Goster("canta", "Çantan doldu", "Fazlasını tüccara sat", "Git", () => { ShopWindow.SatisAc = true; y.TuccaraGit(); })) return true;
        }
        else _kapatilan.Remove("canta");   // yer açıldı: bir daha dolunca yine söylenir

        // İksiri az oyuncu ölmeden dükkâna uğrasın; doldurunca öneri bir daha azalana kadar susar.
        if (me.Level >= 3 && inv != null && inv.Items.Count < inv.Size)
        {
            foreach (bool can in new[] { true, false })
            {
                string ad = can ? "iksir" : "iksir_mana";
                if (_kapatilan.Contains(ad))
                {
                    // Kapatıldıktan sonra yenisi alınıp onlar da harcandıysa yine söylenir; hiç almayan rahatsız edilmez.
                    long guc = PlayerCombat.IksirGucu(inv, can);
                    long enCok = _iksirEnCok[can ? 0 : 1] = Math.Max(_iksirEnCok[can ? 0 : 1], guc);
                    if (guc >= enCok / 3 || enCok == 0) continue;
                    _kapatilan.Remove(ad);
                }
                _iksirEnCok[can ? 0 : 1] = 0;
                if (!IksirAz(inv, me, can) || UygunIksir(me, can) is not { } ik) continue;
                if (OtoYuruyus.YakinTuccar() == null || (PlayerCombat.Instance?.NearNpc("tuccar") ?? false)) continue;
                string id = ik.Id;
                if (Goster(ad, can ? "Can iksirin bitiyor" : "Mana iksirin bitiyor", $"Tüccarda: {ik.Name}", "Git",
                        () =>
                        {
                            // Aynı dükkâna ikinci kez çağırmasın: öbür iksir de orada.
                            _kapatilan.Add("iksir");
                            _kapatilan.Add("iksir_mana");
                            ShopWindow.Onerilen = id;
                            y.TuccaraGit();
                        })) return true;
            }
        }

        var lp = LocalPlayer.Instance;
        var harita = lp == null ? null : GameDB.MapAt(lp.Position.X, lp.Position.Z);
        bool sehirde = harita?.City != null && new Vector2(lp.Position.X, lp.Position.Z).DistanceTo(new Vector2(harita.City.X, harita.City.Z)) <= harita.CityRadius;
        // Şehir turu ve ilk ödül bölünmesin: 3. seviyeden sonra. Şehir dışındayken yalnız silah için ya da
        // Gold bolken geri çağırılır; bir seviyede bir kez.
        if (me.Level >= 3 && (Client.Rewards?.LoginClaimed ?? false) && inv != null && inv.Items.Count < inv.Size && OtoYuruyus.YakinTuccar(silahli: true) != null && !(PlayerCombat.Instance?.NearNpc("tuccar") ?? false) &&
            DukkandaIyi(inv, me.Gold, it => !_kapatilan.Contains("al:" + it.Id) && (it.Type == "silah" ||
                (_alKapali != me.Level && (sehirde || (me.Gold >= BolGold && it.Price * 3 <= me.Gold)))), out var eski) is { } al)
        {
            string id = al.Id;
            if (Goster("al:" + id, $"Tüccarda: {al.Name}", Fark(al, 0, eski), "Git", () => { ShopWindow.Onerilen = id; y.TuccaraGit(silahli: true); })) return true;
        }

        // Kalan öneriler yalnız şehirde; "Kâhya ile Tanış" bitmeden görev takipçisi zaten oraya götürür.
        if (!sehirde) return false;
        var od = Client.Rewards;
        if (od == null) return false;
        foreach (var q in od.MapQuests)
            if (q.Id == "aurelia_kahya" && !q.Done) return false;
        int hazir = QuestLogWindow.ReadyCount(od);
        if ((!od.LoginClaimed || hazir > 0) && !(PlayerCombat.Instance?.NearNpc("kahya") ?? false) &&
            Goster(od.LoginClaimed ? "odul:" + hazir : "odul", od.LoginClaimed ? "Görev ödülün hazır" : $"{od.LoginDay}. gün ödülün hazır", "Kâhya'dan al", "Git", y.KahyayaGit)) return true;
        if (inv == null) return false;
        WheelWindow.DurumSor();
        if (WheelWindow.BedavaHak == 0) _kapatilan.Remove("cark");   // yarın yeni hak gelince yine söylenir
        else if (inv.Items.Count < inv.Size && Goster("cark", "Bedava çark hakkın var", "Şans Çarkı'nı çevir", "Çevir", () => OnCark?.Invoke())) return true;
        if (PlayerCombat.Instance?.NearNpc("hazinedar") ?? false) return false;
        int kutu = 0;
        foreach (var s in inv.Items) if (TreasuryWindow.IsBox(GameDB.Item(s.ItemId))) kutu += s.Count;
        if (kutu == 0) { _kapatilan.Remove("kutu"); return false; }
        return Goster("kutu", $"{kutu} kutun var", "Hazinedar'da aç", "Git", y.HazinedaraGit);
    }

    /// Simgesiz öneri. Oyuncu kapattıysa false.
    bool Goster(string anahtar, string baslik, string alt, string dugme, Action isle)
    {
        if (_kapatilan.Contains(anahtar)) return false;
        if (_anahtar == anahtar && Visible) return true;
        _anahtar = anahtar;
        _resim.Visible = false;
        _yazi.Text = $"[b]{baslik}[/b]\n[color=#a0a4ad]{alt}[/color]";
        _yap.Text = dugme;
        _isle = isle;
        Visible = true;
        return true;
    }

    /// İksirler bir can çubuğunu (manada yarısını) dolduramıyorsa azdır.
    static bool IksirAz(InventoryState inv, PlayerState me, bool can) =>
        PlayerCombat.IksirGucu(inv, can) < (can ? me.MaxHp : me.MaxMp / 2);

    /// Oyuncuya uyan dükkân iksiri: çubuğun en çok üçte birini dolduran, 20 tanesine Gold'un yettiği en büyüğü.
    public static ItemDef UygunIksir(PlayerState me, bool can)
    {
        ItemDef en = null;
        int enDolum = 0, kucuk = int.MaxValue;
        ItemDef enKucuk = null;
        foreach (var id in GameDB.ShopItems)
        {
            var it = GameDB.Item(id);
            int dolum = it?.Type != "iksir" ? 0 : can ? it.HealHp : it.HealMp;
            if (dolum <= 0 || it.Price <= 0 || it.Price * 20 > me.Gold) continue;
            if (dolum < kucuk) (enKucuk, kucuk) = (it, dolum);
            if (dolum <= (can ? me.MaxHp : me.MaxMp) / 3 && dolum > enDolum) (en, enDolum) = (it, dolum);
        }
        return en ?? enKucuk;
    }

    // ---------------- Hangi eşya daha iyi ----------------

    /// Eşyanın karaktere yarayan statları: ana stat (takılı silahın istediği; yoksa sınıfınki) ve Dayanıklılık.
    /// Büyücüye Güç kolyesi önerilmesin.
    static int Stat(ItemDef it, int plus)
    {
        string ana = "";
        if (Client.Inventory != null)
            foreach (var e in Client.Inventory.Equipped)
                if (GameDB.Item(e.ItemId) is { Type: "silah" } w && !string.IsNullOrEmpty(w.ReqStat)) ana = w.ReqStat;
        if (ana == "")
            ana = (Client.World?.Character?.Class ?? CharacterClass.ClassNone) switch
            {
                CharacterClass.ClassWarrior => "guc", CharacterClass.ClassRogue => "cev", _ => "zeka",
            };
        int s = ana switch { "guc" => it.Str, "cev" => it.Dex, "zeka" => it.Int, _ => 0 };
        return GameDB.AccStat(it, s, plus) + GameDB.AccStat(it, it.Vit, plus);
    }

    /// Takılı eşyanın bu karaktere yararı.
    public static int Puan(EquippedItem e) => Puan(GameDB.Item(e.ItemId), e.Plus);

    /// Çantadaki eşyayı takar: boş yuva yoksa zayıf olan takılının yerine.
    public static void Tak(ItemStack s)
    {
        var (bos, takili) = GameDB.WornFor(GameDB.Item(s.ItemId), Client.Inventory);
        Client.Equip(s.Slot, bos || takili == null ? EquipSlot.EquipNone : takili.Slot);
    }

    static int Puan(ItemDef it, int plus)
    {
        if (it == null) return 0;
        var (a, d) = GameDB.Power(it, plus);
        int stat = Stat(it, plus);
        int direnc = GameDB.AccElem(it, it.FireResist, plus) + GameDB.AccElem(it, it.IceResist, plus) + GameDB.AccElem(it, it.LightningResist, plus) +
                     GameDB.AccDef(it, it.SwordDefense, plus) + GameDB.AccDef(it, it.DaggerDefense, plus);
        return a + d + stat + direnc;
    }

    /// Karakter bu eşyayı takabilir mi (sunucudaki kuralın aynısı: sınıf; silah ve zırhta stat şartı).
    static bool Takabilir(ItemDef it)
    {
        var c = Client.World?.Character;
        if (c == null || (it.Classes.Count > 0 && !it.Classes.Contains(c.Class))) return false;
        return GameDB.MeetsStatReq(it);
    }

    /// Çantadaki, takılıdan belirgin iyi olan ilk eşya. Hiçbir değeri düşürmeyen değişiklik önerilir: saldırıyı artırıp
    /// canı düşüren bir eşyanın kararı oyuncunundur. Silahta oyun tarzını değiştiren (yay/hançer, asa/topuz) önerilmez.
    bool DahaIyi(out ItemStack en, out EquippedItem yerine)
    {
        en = null;
        yerine = null;
        var inv = Client.Inventory;
        if (inv == null) return false;
        int enFark = 0;
        foreach (var s in inv.Items)
        {
            var it = GameDB.Item(s.ItemId);
            if (it == null || _kapatilan.Contains($"esya:{s.ItemId}+{s.Plus}")) continue;
            int fark = Fayda(it, s.Plus, inv, out var takili);
            if (fark <= enFark) continue;
            (en, enFark, yerine) = (s, fark, takili);
        }
        return en != null;
    }

    /// Eşyayı takmak ne kadar kazandırır (0: takılamaz ya da takılıdan iyi değil). yerine: çıkacak eşya, yuva boşsa null.
    public static int Fayda(ItemDef it, int plus, InventoryState inv, out EquippedItem yerine)
    {
        yerine = null;
        if (it == null || inv == null || it.EquipSlot == EquipSlot.EquipNone || !Takabilir(it)) return 0;
        var (bos, takili) = GameDB.WornFor(it, inv);
        var w = takili != null && !bos ? GameDB.Item(takili.ItemId) : null;
        if (w != null)
        {
            if (it.Type == "silah" && (w.WeaponKind != it.WeaponKind || w.ReqStat != it.ReqStat)) return 0;
            if (Dusuyor(it, plus, w, takili.Plus)) return 0;
            yerine = takili;
        }
        return Math.Max(0, Puan(it, plus) - Puan(w, w != null ? takili.Plus : 0));
    }

    /// Avdan gelen, elden çıkarılınca hiçbir şey kaybettirmeyen eşya: tüccarın kendisinin de sattığı, yükseltilmemiş
    /// silah ya da zırh parçası; oyuncunun işine yaramıyor (başka sınıfın ya da takılıdan iyi değil). Takılar birleştirmede,
    /// nadir ve unique eşyalar pazarda değerlidir, sayılmaz. Kendi sınıfının ileride takacağı eşya da sayılmaz.
    public static bool Gereksiz(ItemStack st, InventoryState inv)
    {
        var it = GameDB.Item(st.ItemId);
        if (it == null || st.Locked || st.Plus > 0 || it.Rare || it.Unique || it.Source != "" || it.SellPrice <= 0) return false;
        if (it.Type is not ("silah" or "zirh" or "kask" or "eldiven" or "cizme") || !System.Linq.Enumerable.Contains(GameDB.ShopItems, it.Id)) return false;
        var sinif = Client.World?.Character?.Class ?? CharacterClass.ClassNone;
        if (it.Classes.Count > 0 && !it.Classes.Contains(sinif)) return true;
        // Kendi sınıfınınki ancak her yönden takılıdan kötü ya da eşitse: saldırıyı artırıp canı düşürenin kararı oyuncunun.
        var (bos, takili) = GameDB.WornFor(it, inv);
        var w = bos || takili == null ? null : GameDB.Item(takili.ItemId);
        if (w == null || !Takabilir(it) || w.WeaponKind != it.WeaponKind || w.ReqStat != it.ReqStat) return false;
        var (na, nd) = GameDB.Power(it, 0);
        var (oa, od) = GameDB.Power(w, takili.Plus);
        return na <= oa && nd <= od && it.Str <= w.Str && it.Dex <= w.Dex && it.Int <= w.Int && it.Vit <= w.Vit;
    }

    /// Tüccarın sattığı, Gold'un yettiği ve takılıdan en çok kazandıran eşya (yoksa null).
    public static ItemDef DukkandaIyi(InventoryState inv, long gold, Func<ItemDef, bool> uygun, out EquippedItem yerine)
    {
        yerine = null;
        ItemDef en = null;
        int enFark = 0;
        foreach (var id in GameDB.ShopItems)
        {
            var it = GameDB.Item(id);
            if (it == null || it.Price <= 0 || it.Price > gold || !(uygun?.Invoke(it) ?? true)) continue;
            int fark = Fayda(it, 0, inv, out var y);
            if (fark > enFark) (en, enFark, yerine) = (it, fark, y);
        }
        return en;
    }

    static bool Dusuyor(ItemDef n, int np, ItemDef o, int op)
    {
        var (na, nd) = GameDB.Power(n, np);
        var (oa, od) = GameDB.Power(o, op);
        return na < oa || nd < od || Stat(n, np) < Stat(o, op);
    }

    static string Fark(ItemDef it, int plus, EquippedItem yerine)
    {
        if (yerine == null) return "[color=#7ee07e]Bu yuvan boş[/color]";
        var w = GameDB.Item(yerine.ItemId);
        var (na, nd) = GameDB.Power(it, plus);
        var (oa, od) = GameDB.Power(w, yerine.Plus);
        var p = new List<string>();
        if (na > oa) p.Add($"Saldırı +{na - oa}");
        if (nd > od) p.Add($"Defans +{nd - od}");
        if (p.Count == 0) p.Add("Bonusları daha iyi");
        return $"[color=#7ee07e]{string.Join("  ", p)}[/color]";
    }
}
