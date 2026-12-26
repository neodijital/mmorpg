// HudScreen'in parçası (partial): Aksiyon barı: saldırı küresi ve 10 yuva, yuvaların dizilişi (Normal/PvP), skill/binek/yardımcı kullanımı.
// Ekranın genel yerleşimi ve açıklaması: HudScreen.cs.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HudScreen
{
    void BuildActions()
    {
        // Sağ alt: büyük saldırı küresi; üstünde 4'lü sıra, solunda 2 sütun × 3 sıra = L biçiminde 10 yuva.
        // Hepsi aynı boyda. Henüz skill'i olmayan yuvalar boş daire olarak görünür.
        //
        //   6  5  3  4
        //   7  2  [Saldır]
        //   8  1  [      ]
        //   E  Q  Hedef Düzenle
        var anchor = new Control { MouseFilter = MouseFilterEnum.Ignore };
        const float boxW = 520, boxH = 520;
        // Normal/PvP düğmesi kutunun solundan 252 taşar.
        _gBeceri = Grup("beceri", "Skill ve saldırı", 1, 1, () => new Rect2(Size.X - 24 - boxW - 252, Size.Y - 44 - boxH + 10, boxW + 252, boxH - 10));
        _gBeceri.AddChild(anchor);
        UiKit.Corner(anchor, 1f, 1f, new Vector2(24, 44), new Vector2(boxW, boxH));

        const float attack = 228, slot = 108, gap = 18, pitch = slot + 26;
        var center = new Vector2(boxW - 140, boxH - 270);
        float inner = attack / 2 + gap + slot / 2; // saldırı küresine bitişik sütun/sıra
        float outer = inner + pitch;
        Vector2 At(float x, float y) => center + new Vector2(x, y);
        _attack = Action(anchor, ActionButton.Kind.Attack, attack, center, () => PlayerCombat.Instance?.AttackButton());
        // Yuva sırası SlotKeys ile aynı: 1-4 küreye en yakın dört yuva (soldan yukarı doğru), Q/E en alt sıra
        // (varsayılan iksirler), 5-8 dış köşe ve dış sütun.
        Vector2[] pos =
        {
            At(-inner, -inner + 2 * pitch), // 1
            At(-inner, -inner + pitch),     // 2
            At(-inner + pitch, -inner),     // 3
            At(-inner + 2 * pitch, -inner), // 4
            At(-inner, -inner + 3 * pitch), // Q
            At(-outer, -inner + 3 * pitch), // E
            At(-inner, -inner),             // 5
            At(-outer, -inner),             // 6
            At(-outer, -inner + pitch),     // 7
            At(-outer, -inner + 2 * pitch), // 8
        };
        for (int i = 0; i < SlotCount; i++)
        {
            int idx = i;
            _slots[i] = Action(anchor, i == 4 || i == 5 ? ActionButton.Kind.Item : ActionButton.Kind.Skill, slot, pos[i], () => UseSlot(idx));
            _slots[i].Slot = SlotKeys[i];
        }

        // Yuvaları düzenle: saldırı küresinin altında, Q yuvasının sağında.
        _editBar = new IconButton("yetenek", "Düzenle", 80);
        _editBar.Pressed += OpenActionEditor;
        anchor.AddChild(_editBar);
        _editBar.MouseFilter = MouseFilterEnum.Stop;
        _editBar.Position = new Vector2(center.X + 10, pos[4].Y - 57);

        // Hedef seç (Yavuz isteği 20.12.2026): en yakın saldırılabilir düşmanı seçer; tekrar basınca sonrakine geçer.
        // Uzaktaysa Saldır'a basınca üstüne yürünür. Q yuvasıyla Düzenle'nin arasında.
        _targetBtn = new IconButton("hedef", "Hedef", 80);
        _targetBtn.Pressed += () => PlayerCombat.Instance?.SelectNearestEnemy();
        anchor.AddChild(_targetBtn);
        _targetBtn.MouseFilter = MouseFilterEnum.Stop;
        _targetBtn.Position = new Vector2(center.X - 90, pos[4].Y - 57);

        // Skill bölümünün sol altı (E yuvasının solu): Normal / PvP seçimi. Her modun yuva dizilişi ayrı saklanır.
        _modeSwitch = new ModeSwitch(new Vector2(240, 72)) { Name = "YuvaModu" };
        _modeSwitch.MouseFilter = MouseFilterEnum.Stop;
        _modeSwitch.OnChange = p => SetPvpMode(p, true);
        anchor.AddChild(_modeSwitch);
        _modeSwitch.Position = new Vector2(pos[5].X - slot / 2 - 18 - 240, pos[5].Y - 36);

        // Yere atılan büyü (Meteor...): nişan alırken üstte ne yapılacağı ve İptal.
        _aimBar = new PanelContainer { Visible = false };
        _aimBar.AddThemeStyleboxOverride("panel", HudArt.PanelBox(16, 0.88f));
        AddChild(_aimBar);
        // Oyuncu çerçevesiyle sağ üstteki butonların arasında (hedef çerçevesi nişan alırken gizlenir).
        UiKit.Corner(_aimBar, 0.5f, 0f, new Vector2(0, 18), new Vector2(620, 0));
        _aimBar.OffsetLeft += 140; _aimBar.OffsetRight += 140;
        var ah = new HBoxContainer();
        ah.AddThemeConstantOverride("separation", 18);
        _aimBar.AddChild(ah);
        _aimText = UiKit.Label(ah, "", UiTheme.FontSmall - 4, UiTheme.Text);
        _aimText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _aimText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _aimText.VerticalAlignment = VerticalAlignment.Center;
        var cancel = UiKit.Button(ah, "İptal", () => PlayerCombat.Instance?.CancelAim(), UiTheme.Danger, UiTheme.FontSmall, 76);
        cancel.CustomMinimumSize = new Vector2(150, 76);
        _touch.Blockers.Add(_aimBar);
    }

    ActionButton Action(Control parent, ActionButton.Kind kind, float size, Vector2 center, System.Action onPress)
    {
        var b = new ActionButton(kind, size) { OnPress = onPress, Position = center - new Vector2(size, size) / 2 };
        parent.AddChild(b);
        _touch.Buttons.Add(b);
        return b;
    }

    // ---------------- Yuvalar ----------------

    SkillDef SlotSkill(int i)
    {
        var a = _bar[i];
        if (a == null || !a.StartsWith("skill:")) return null;
        string id = a.Substring(6);
        foreach (var sk in _skillDefs) if (sk.Id == id) return sk;
        return null;
    }

    void UseSlot(int i)
    {
        if (_barEditor.Visible) return;
        var a = _bar[i];
        if (a == PotHp) PlayerCombat.Instance?.DrinkPotion(true);
        else if (a == PotMp) PlayerCombat.Instance?.DrinkPotion(false);
        else if (a != null && a.StartsWith("binek:")) ToggleMount(a.Substring(6));
        else if (a != null && a.StartsWith("yardimci:")) ToggleCompanion(a.Substring(9));
        else UseSkill(SlotSkill(i));
    }

    string[] DefaultBar()
    {
        var b = new string[SlotCount];
        // Skill'ler önce 1-4'e, fazlası 5-8'e; iksirler Q/E'ye.
        int[] order = { 0, 1, 2, 3, 6, 7, 8, 9 };
        for (int i = 0; i < order.Length; i++) b[order[i]] = i < _skillDefs.Count ? SkillAction(_skillDefs[i].Id) : "";
        b[4] = PotHp;
        b[5] = PotMp;
        return b;
    }

    /// Karakter değişince iki modun kayıtlı dizilişini ve son seçili modu yükle.
    void LoadBar(long charId)
    {
        _barChar = charId;
        _barNormal = ValidBar(Settings.GetActionBar(charId, false)) ?? DefaultBar();
        // PvP dizilişi hiç kaydedilmemişse Normal'in kopyasıyla başlar.
        _barPvp = ValidBar(Settings.GetActionBar(charId, true)) ?? (string[])_barNormal.Clone();
        _pvpMode = Settings.GetPvpMode(charId);
        _bar = _pvpMode ? _barPvp : _barNormal;
        _modeSwitch?.Set(_pvpMode);
    }

    /// Normal / PvP arasında geçiş. Yuvalar o modun dizilişine döner; seçim karakter başına saklanır.
    public void SetPvpMode(bool pvp, bool toast)
    {
        PlayerCombat.Instance?.CancelAim();
        _pvpMode = pvp;
        _bar = pvp ? _barPvp : _barNormal;
        _modeSwitch?.Set(pvp);
        if (_barChar != long.MinValue) Settings.SetPvpMode(_barChar, pvp);
        ApplySlots();
        if (_barEditor.Visible) _barEditor.Refresh();
        if (toast) Ui.Toast(pvp ? "PvP modu: karşı ırka karşı skill dizilişi" : "Normal mod: canavar avı skill dizilişi");
    }

    /// Kayıtlı dizilişi denetle: sınıfa ait olmayan ya da tekrarlanan içerik boşalır. Bozuksa null.
    string[] ValidBar(string[] saved)
    {
        if (saved == null || (saved.Length != 6 && saved.Length != SlotCount)) return null;
        // 6 yuvalı eski kayıt: aynı yerlerinde kalır, yeni 5-8 yuvaları boş eklenir.
        if (saved.Length != SlotCount)
        {
            var grown = new string[SlotCount];
            for (int i = 0; i < SlotCount; i++) grown[i] = i < saved.Length ? saved[i] : "";
            saved = grown;
        }
        var seen = new HashSet<string>();
        for (int i = 0; i < SlotCount; i++)
        {
            var a = saved[i];
            bool ok = a == PotHp || a == PotMp || a.StartsWith("binek:") || a.StartsWith("yardimci:");
            if (a.StartsWith("skill:"))
                foreach (var sk in _skillDefs) if (SkillAction(sk.Id) == a) ok = true;
            if (!ok || !seen.Add(a)) saved[i] = "";
        }
        return saved;
    }

    void SaveBar()
    {
        if (_duelBar) return;
        if (_barChar != long.MinValue) Settings.SetActionBar(_barChar, _bar, _pvpMode);
    }

    /// Yuvaların görünüşünü içeriğe göre ayarla (ikon, kilit, MP rozeti).
    void ApplySlots()
    {
        int level = Client.Me?.Level ?? Client.World?.Character?.Level ?? 1;
        for (int i = 0; i < _slots.Length; i++)
        {
            var b = _slots[i];
            var a = _bar[i] ?? "";
            b.Cooldown = 0;
            b.CooldownText = "";
            b.Locked = b.NoMana = false;
            b.Text = "";
            if (a == PotHp || a == PotMp)
            {
                b.Style = ActionButton.Kind.Item;
                b.Icon = a;
                b.Badge = (PlayerCombat.Instance?.PotionCount(a == PotHp) ?? 0).ToString();
                continue;
            }
            b.Style = ActionButton.Kind.Skill;
            if (a.StartsWith("binek:"))
            {
                string mid = a.Substring(6);
                var ms = Client.Mounts;
                bool have = ms != null && ms.Owned.Contains(mid);
                b.Icon = HudArt.BinekIkonu(GameDB.Mount(a.Substring(6)));
                b.Locked = ms != null && !have;
                b.Badge = !have ? "Yok" : ms.Active == mid ? "İn" : "Bin";
                continue;
            }
            if (a.StartsWith("yardimci:"))
            {
                string cid = a.Substring(9);
                var ms = Client.Mounts;
                bool have = ms != null && ms.Companions.Contains(cid);
                b.Icon = "peri";
                b.Locked = ms != null && !have;
                b.Badge = !have ? "Yok" : ms.Companion == cid ? "Gönder" : "Çağır";
                continue;
            }
            var sk = SlotSkill(i);
            if (sk == null)
            {
                b.Icon = b.Badge = "";
                continue;
            }
            b.Icon = HudArt.SkillIcon(sk);
            var (lockBadge, _) = GameDB.SkillLock(sk, level);
            b.Locked = lockBadge != "";
            b.Badge = lockBadge != "" ? lockBadge : $"{GameDB.SkillMp(sk)} MP";
        }
    }

    public void OpenActionEditor()
    {
        if (_duelBar)
        {
            Ui.Toast("Düello maçında skill barı değiştirilemez.");
            return;
        }
        PlayerCombat.Instance?.CancelAim();
        if (_skillDefs.Count == 0) SetupSkills(Client.Me?.Level ?? 1);
        CloseWindows();
        _gameMenu.Close();
        _worldMap.Close();
        _barEditor.Open(_skillDefs, Client.Me?.Level ?? 1);
    }

    /// Yuvadaki bineğe bas: binekteysen in, değilsen bin (sunucu dövüşte izin vermez, nedenini söyler).
    void ToggleMount(string id)
    {
        var ms = Client.Mounts;
        var def = GameDB.Mount(id);
        if (ms == null || def == null) return;
        if (!ms.Owned.Contains(id))
        {
            Ui.Toast($"{def.Name} sende yok: mührü kutulardan ve etkinlik ödüllerinden çıkar");
            return;
        }
        if (Client.Me?.Dead ?? false) return;
        Client.ToggleMount(ms.Active == id ? "" : id);
    }

    /// Yuvadaki periye bas: yanındaysa gider, değilse çağrılır.
    void ToggleCompanion(string id)
    {
        var ms = Client.Mounts;
        var def = GameDB.Companion(id);
        if (ms == null || def == null) return;
        if (!ms.Companions.Contains(id))
        {
            Ui.Toast($"{def.Name} sende yok: ilk giriş ödülünde bir kez denenir" + (MagazaWindow.Satiliyor("yardimci", id) ? ", Mağaza'da satılır" : ""));
            return;
        }
        Client.ToggleCompanion(ms.Companion == id ? "" : id);
    }

    void UseSkill(SkillDef sk)
    {
        if (sk == null) return;
        int lvl = Client.Me?.Level ?? 1;
        var (_, why) = GameDB.SkillLock(sk, lvl);
        if (why != "" && !_duelBar)
        {
            Ui.Toast($"{sk.Name}: {why}");
            return;
        }
        PlayerCombat.Instance?.UseSkill(sk);
    }

    void SetupSkills(int level)
    {
        var c = Client.World?.Character;
        if (c == null || !GameDB.Ready) return;
        _lastLevel = level;
        if (Client.InDuel)
        {
            // Düello maçı: sınıf skill'leri yerine turnuvanın ortak seti, sunucunun verdiği sırayla 1-4 ve 5-8'e.
            _skillDefs = new List<SkillDef>();
            foreach (var id in Client.Duel.Skills)
                if (GameDB.Skill(id) is SkillDef s) _skillDefs.Add(s);
            _duelBar = true;
            _bar = DefaultBar();
            // Q/E: maçta herkese verilen iksirler (sayı DuelState'ten; çantadakiler kullanılmaz).
            _barEditor.Close();
            ApplySlots();
            return;
        }
        bool wasDuel = _duelBar;
        _duelBar = false;
        _skillDefs = GameDB.SkillsOf(c.Class);
        if (c.Id != _barChar || wasDuel) LoadBar(c.Id);
        ApplySlots();
    }
}
