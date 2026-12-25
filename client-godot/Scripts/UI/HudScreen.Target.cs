// HudScreen'in parçası (partial): Hedef kutusu ve her kare güncellenen çubuklar/hedef/bekleme süreleri; hedefe davet, arkadaşlık, takas.
// Ekranın genel yerleşimi ve açıklaması: HudScreen.cs.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HudScreen
{
    void BuildTarget()
    {
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", HudArt.PanelBox(12, 0.74f));
        AddChild(p);
        UiKit.Corner(p, 0.5f, 0f, new Vector2(0, 16), new Vector2(520, 112));
        p.OffsetLeft += 140; p.OffsetRight += 140; // sol üst bilgi kutusu ile sağ üst butonların arasında
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        p.AddChild(v);
        _targetName = UiKit.Label(v, "", UiTheme.FontSmall, null, HorizontalAlignment.Center);
        _targetName.AutowrapMode = TextServer.AutowrapMode.Off;
        _targetHp = new UiBar(new Color(0.75f, 0.18f, 0.16f), 36);
        v.AddChild(_targetHp);
        // Seviyesi çok düşük canavarda nadir eşya azalır ya da hiç düşmez (kurgu 10.3): oyuncu boşuna kesmesin.
        _targetNot = UiKit.Label(v, "", UiTheme.FontSmall - 6, UiTheme.TextDim, HorizontalAlignment.Center);
        _targetNot.AutowrapMode = TextServer.AutowrapMode.Off;
        _targetNot.Visible = false;
        // Hedefin kontrol etkileri (simge + kalan süre).
        _targetCc = new KontrolSatiri(40) { Visible = false };
        v.AddChild(_targetCc);
        _target = p;
        // Kendi kontrol etkilerin: ekranın ortasında, karakterin hemen altında.
        _myCc = new KontrolSatiri(60) { Visible = false };
        AddChild(_myCc);
        UiKit.Corner(_myCc, 0.5f, 0.64f, new Vector2(0, 0), new Vector2(520, 90));
        // Buff çubuğu: sol üstteki oyuncu kutusunun sağında (SC'ler, Şifacı buff'ları; üstlerinde kalan süre).
        _myBuffs = new BuffSatiri(62) { Visible = false };
        _gOyuncu.AddChild(_myBuffs);
        UiKit.Corner(_myBuffs, 0f, 0f, new Vector2(20 + InfoW + 10, 22), new Vector2(330, 62));
        _target.Visible = false;

        // Dokunduğun oyuncu kendi ırkındansa ve partinde değilse: "Partiye davet".
        _partyInviteBtn = UiKit.Button(this, "Partiye davet", InviteTarget, new Color(0.16f, 0.36f, 0.5f), UiTheme.FontSmall, 64);
        UiKit.Corner(_partyInviteBtn, 0.5f, 0f, new Vector2(0, 176), new Vector2(300, 64));
        _partyInviteBtn.OffsetLeft += 140; _partyInviteBtn.OffsetRight += 140;
        _partyInviteBtn.Visible = false;

        // Dokunduğun herhangi bir oyuncuyla (ırkı fark etmez): "Takas".
        _tradeBtn = UiKit.Button(this, "Takas", TradeTarget, new Color(0.5f, 0.38f, 0.12f), UiTheme.FontSmall, 64);
        UiKit.Corner(_tradeBtn, 0.5f, 0f, new Vector2(0, 176), new Vector2(300, 64));
        _tradeBtn.OffsetLeft += 140; _tradeBtn.OffsetRight += 140;
        _tradeBtn.Visible = false;

        // Klandaysan (Lider ya da Yardımcı) ve dokunduğun oyuncu kendi ırkından, klansızsa: "Klana davet" (0.87.0).
        _clanInviteBtn = UiKit.Button(this, "Klana davet", ClanInviteTarget, new Color(0.18f, 0.42f, 0.2f), UiTheme.FontSmall, 64);
        UiKit.Corner(_clanInviteBtn, 0.5f, 0f, new Vector2(0, 176), new Vector2(300, 64));
        _clanInviteBtn.OffsetLeft += 140; _clanInviteBtn.OffsetRight += 140;
        _clanInviteBtn.Visible = false;

        // Arkadaş ekle (0.89.0): dokunduğun kendi ırkından oyuncu arkadaş listende değilse: "Arkadaş ekle".
        _friendBtn = UiKit.Button(this, "Arkadaş ekle", FriendTarget, new Color(0.12f, 0.42f, 0.38f), UiTheme.FontSmall, 64);
        UiKit.Corner(_friendBtn, 0.5f, 0f, new Vector2(0, 176), new Vector2(300, 64));
        _friendBtn.OffsetLeft += 140; _friendBtn.OffsetRight += 140;
        _friendBtn.Visible = false;

        // Seçili oyuncunun düğmelerinin en altında: şikâyet (içinde engelleme de var).
        _reportBtn = UiKit.Button(this, "Şikâyet", () => { if (PlayerCombat.Instance?.Target is { } t) SikayetEt(t.DisplayName, t.EntityId); }, UiTheme.Dark, UiTheme.FontSmall, 64);
        UiKit.Corner(_reportBtn, 0.5f, 0f, new Vector2(0, 176), new Vector2(300, 64));
        _reportBtn.OffsetLeft += 140; _reportBtn.OffsetRight += 140;
        _reportBtn.Visible = false;
    }

    Button _reportBtn;

    /// Şikâyet kutusunu açar; gönderilince sonucu sunucu söyler (OnReportResult).
    public static void SikayetEt(string ad, uint varlik = 0) => GameUI.Instance?.Yazi.Sikayet(ad, (sebep, yazi, engelle) =>
    {
        var c = NetworkManager.Instance.Client;
        c.Report(sebep, yazi, ad, varlik);
        if (engelle) c.Block(ad);
    });

    /// Her kare: çubuklar, hedef, bekleme süreleri.
    void UpdateCombat()
    {
        var me = Client.Me;
        if (me != null)
        {
            // Yazılar yalnız değer değişince yeniden üretilir (her karede yeni metin telefonda çöp toplayıcıyı yorar).
            if (me.Hp != _shownHp || me.MaxHp != _shownMaxHp)
            {
                _shownHp = me.Hp; _shownMaxHp = me.MaxHp;
                _hp.Set(me.MaxHp > 0 ? (float)me.Hp / me.MaxHp : 0, $"{me.Hp} / {me.MaxHp}");
            }
            if (me.Mp != _shownMp || me.MaxMp != _shownMaxMp)
            {
                _shownMp = me.Mp; _shownMaxMp = me.MaxMp;
                _mp.Set(me.MaxMp > 0 ? (float)me.Mp / me.MaxMp : 0, $"{me.Mp} / {me.MaxMp}");
            }
            if (me.Exp != _shownExp || me.ExpNext != _shownExpNext || me.Level != _shownXpLevel)
            {
                _shownExp = me.Exp; _shownExpNext = me.ExpNext; _shownXpLevel = me.Level;
                float xp = me.ExpNext > 0 ? (float)me.Exp / me.ExpNext : 1;
                _xp.Set(xp, $"Sv {me.Level}   " + (me.ExpNext > 0 ? GameTexts.XpYuzde(xp) : "En üst seviye"));
            }
            _death.Visible = me.Dead && !Client.InDuel; // maçta yenilen dirilmez, maç bitince eski hâliyle döner
            if (!me.Dead) { _canliExp = me.Exp; _canliSeviye = me.Level; _olumOgudu = null; _olumMs = 0; }
            else OlumEkrani(me);
            if (me.Level != _lastLevel) SetupSkills(me.Level);
        }

        var pc = PlayerCombat.Instance;
        var t = pc?.Target;
        _target.Visible = t != null && pc.Aiming == null;
        HedefYeri();
        uint tid = pc?.TargetId ?? 0;
        bool newTarget = tid != _lastTargetId;
        _lastTargetId = tid;
        if (t != null)
        {
            // Ad ve renk yalnız hedef, seviye ya da ad değişince (tema rengi ezmek her karede yeniden düzen ister).
            int benim = me?.Level ?? 0;
            if (newTarget || t.Level != _shownTargetLevel || t.DisplayName != _shownTargetName || benim != _hedefBenimSeviyem)
            {
                _hedefBenimSeviyem = benim;
                _shownTargetLevel = t.Level;
                _shownTargetName = t.DisplayName;
                bool canavar = t.Kind == EntityKind.Monster;
                bool boss = canavar && (GameDB.Monster(t.TypeId)?.Boss ?? false);
                _targetName.Text = (boss ? "BOSS  " : "") + (t.Level > 0 ? $"Sv {t.Level}  " : "") + t.DisplayName;
                var (renk, not) = canavar && benim > 0 ? SeviyeRengi(t.Level - benim, boss) : (UiTheme.Text, "");
                _targetName.AddThemeColorOverride("font_color", renk);
                _targetNot.Text = not;
                _targetNot.Visible = not != "";
                BossKutusu(boss);
            }
            // Oyuncunun canı sayıyla yazılmaz: sadece çubuğun doluluğu (canavarda sayı kalır).
            if (newTarget || t.Hp != _shownTargetHp || t.MaxHp != _shownTargetMaxHp)
            {
                _shownTargetHp = t.Hp; _shownTargetMaxHp = t.MaxHp;
                bool sayi = t.MaxHp > 0 && t.Kind != EntityKind.Player;
                _targetHp.Set(t.MaxHp > 0 ? (float)t.Hp / t.MaxHp : 0, !sayi ? "" : _bossKutusu ?
                    $"{UiKit.Sayi(t.Hp)} / {UiKit.Sayi(t.MaxHp)}   %{(t.Hp > 0 ? Mathf.Max(1, (int)(100f * t.Hp / t.MaxHp)) : 0)}" : $"{t.Hp} / {t.MaxHp}");
            }
            if (newTarget) _targetHp.Snap();
            _targetCc.Set(t.Effects, t.Sureler);
        }
        _myCc.Set(me?.Effects, LocalPlayer.Instance?.Sureler);
        _myBuffs.Set(me?.Effects, LocalPlayer.Instance?.Sureler);

        _partyInviteBtn.Visible = CanInvite(t) && !Client.InDuel;
        _reportBtn.Visible = t != null && t.Kind == EntityKind.Player && t.EntityId != Client.MyEntityId && !Kiralik(t);
        _tradeBtn.Visible = t != null && t.Kind == EntityKind.Player && t.EntityId != Client.MyEntityId && !Kiralik(t) && !Client.InTrade && !Client.InDuel && !Client.InCastle;
        _modeSwitch.Visible = !Client.InDuel; // maçta yuva modu yok: bar turnuvanın ortak skill'leri
        // "Partiye davet" görünüyorsa Takas onun altına iner.
        float ty = (_partyInviteBtn.Visible ? 248 : 176) + _hedefKayma;
        _tradeBtn.OffsetTop = ty; _tradeBtn.OffsetBottom = ty + 64;
        _clanInviteBtn.Visible = CanClanInvite(t) && !Client.InDuel && !Client.InCastle;
        float cy = ty + (_tradeBtn.Visible ? 72 : 0);
        _clanInviteBtn.OffsetTop = cy; _clanInviteBtn.OffsetBottom = cy + 64;
        _friendBtn.Visible = CanBefriend(t) && !Client.InDuel && !Client.InCastle;
        float fy = cy + (_clanInviteBtn.Visible ? 72 : 0);
        _friendBtn.OffsetTop = fy; _friendBtn.OffsetBottom = fy + 64;
        float sy = fy + (_friendBtn.Visible ? 72 : 0);
        _reportBtn.OffsetTop = sy; _reportBtn.OffsetBottom = sy + 64;

        _attack.Active = pc?.Attacking ?? false;
        var aiming = pc?.Aiming;
        _aimBar.Visible = aiming != null;
        if (aiming != null)
        {
            _aimText.Text = pc.AimInRange
                ? $"{aiming.Name}: daireyi sürükle, atmak için skill'e tekrar bas."
                : $"{aiming.Name}: menzil dışı (en fazla {aiming.Range:0} m). Daireyi beyaz halkanın içine çek.";
            _aimText.AddThemeColorOverride("font_color", pc.AimInRange ? UiTheme.Text : new Color(1f, 0.55f, 0.5f));
        }
        for (int i = 0; i < _slots.Length; i++)
        {
            var b = _slots[i];
            var a = _bar[i];
            if (!_barEditor.Visible) b.Highlight = aiming != null && a == SkillAction(aiming.Id);
            if (pc != null && (a == PotHp || a == PotMp))
            {
                b.Badge = Num(pc.PotionCount(a == PotHp));
                continue;
            }
            var sk = SlotSkill(i);
            if (sk == null) continue; // boş yuva
            double left = pc?.CooldownLeft(sk.Id) ?? 0;
            b.Cooldown = pc?.CooldownFraction(sk.Id) ?? 0;
            b.CooldownText = left <= 0 ? "" : left < 10 ? $"{left:0.0}" : $"{left:0}";
            int mpCost = GameDB.SkillMp(sk);
            b.NoMana = me != null && me.Mp < mpCost;
            // Kilit her karede: silah değişince ya da Zekâ şartı tutunca/tutmayınca hemen görünsün.
            if (!_duelBar)
            {
                string lockBadge = GameDB.SkillLockBadge(sk, me?.Level ?? 1);
                b.Locked = lockBadge != "";
                b.Badge = lockBadge != "" ? lockBadge : MpText(mpCost);
            }
        }
    }

    bool _bossKutusu;

    /// Boss seçiliyken hedef kutusu altın çerçeveli, can çubuğu kalın olur (sıradan canavardan bir bakışta ayrılsın).
    void BossKutusu(bool boss)
    {
        if (boss == _bossKutusu) return;
        _bossKutusu = boss;
        StyleBox kutu = HudArt.PanelBox(12, 0.74f);
        if (boss)
        {
            var k = HudArt.DuzKutu(12, 0.9f, 14);
            k.BorderColor = HudArt.Gold;
            k.SetBorderWidthAll(4);
            kutu = k;
        }
        _target.AddThemeStyleboxOverride("panel", kutu);
        _targetHp.CustomMinimumSize = new Vector2(0, boss ? 46 : 36);
    }

    /// Canavarın adının rengi, bana göre seviye farkından (fark = canavar - ben): kırmızı çok güçlü, turuncu güçlü,
    /// sarı denk, yeşil kolay, gri artık kazandırmaz. Alt sınırlar nadir eşya kuralıyla aynı (genel.yaml
    /// nadir_seviye_farki 5, sonra her seviyede %20 azalır); bosslara o kural uygulanmaz.
    static (Color, string) SeviyeRengi(int fark, bool boss)
    {
        if (fark >= 5) return (new Color(1f, 0.38f, 0.32f), "");
        if (fark >= 2) return (new Color(1f, 0.66f, 0.32f), "");
        if (boss) return (new Color(1f, 0.74f, 0.32f), "");   // boss kolay olmaz: seviyesi düşük kalsa da yeşil yazılmaz
        if (fark > -5) return (new Color(1f, 0.90f, 0.55f), "");
        return fark > -9 ? (new Color(0.62f, 0.90f, 0.55f), "Seviyesi düşük: XP ve nadir eşya az")
            : (new Color(0.68f, 0.70f, 0.74f), "Seviyesi çok düşük: nadir eşya düşmez, XP çok az");
    }

    // Son gösterilen değerler (UpdateCombat yalnız değişince yazı üretir). -1: henüz gösterilmedi.
    int _shownHp = -1, _shownMaxHp = -1, _shownMp = -1, _shownMaxMp = -1, _shownXpLevel = -1;
    long _shownExp = -1, _shownExpNext = -1;
    int _hedefBenimSeviyem = -1, _shownTargetLevel = -1, _shownTargetHp = -1, _shownTargetMaxHp = -1;
    string _shownTargetName;

    // Yuva rozetleri ("12", "30 MP") her karede yeniden üretilmesin diye önbellek.
    static readonly Dictionary<int, string> NumCache = new Dictionary<int, string>(), MpCache = new Dictionary<int, string>();
    static string Num(int n)
    {
        if (!NumCache.TryGetValue(n, out var s)) NumCache[n] = s = n.ToString();
        return s;
    }
    static string MpText(int mp)
    {
        if (!MpCache.TryGetValue(mp, out var s)) MpCache[mp] = s = mp + " MP";
        return s;
    }

    /// Kiralık parti botu mu (sunucu "Kiralık Savaşçı" gibi adlandırır; oyuncu adında boşluk olamaz).
    static bool Kiralik(RemoteEntity t) => t.Kind == EntityKind.Player && t.DisplayName != null && t.DisplayName.StartsWith("Kiralık ");

    bool CanInvite(RemoteEntity t)
    {
        var c = Client.World?.Character;
        if (t == null || c == null || t.Kind != EntityKind.Player || t.Faction != c.Faction || !Kale.Dostum(t) || Kiralik(t)) return false;
        var st = Client.Party;
        if (st == null || st.Members.Count == 0) return true;
        bool iLead = false;
        foreach (var m in st.Members)
        {
            if (m.EntityId == t.EntityId) return false; // zaten partide
            if (m.Leader && m.CharacterId == c.Id) iLead = true;
        }
        return iLead && st.Members.Count < PartyFrame.MaxMembers;
    }

    bool CanBefriend(RemoteEntity t)
    {
        var c = Client.World?.Character;
        if (t == null || c == null || t.Kind != EntityKind.Player || t.Faction != c.Faction || t.EntityId == Client.MyEntityId || Kiralik(t)) return false;
        var fl = Client.Friends;
        if (fl == null) return true;
        foreach (var f in fl.Friends) if (f.Online && f.Name == t.DisplayName) return false;
        return true;
    }

    void FriendTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.FriendAddById(t.EntityId);
    }

    /// Menü butonundaki nokta: okunmamış posta sayısı, yoksa teslime hazır görev ya da arkadaşlık isteği için "!".
    void UpdateMenuDot()
    {
        int mail = Client.UnreadMail;
        bool alert = QuestLogWindow.ReadyCount(Client.Rewards) > 0 || (Client.Friends?.Requests.Count ?? 0) > 0 || Client.UnreadTickets > 0;
        _menuBtn.SetDot(mail > 0 ? (mail > 9 ? "9+" : mail.ToString()) : alert ? "!" : "");
        if (_gameMenu.Visible) _gameMenu.Refresh();
    }

    bool CanClanInvite(RemoteEntity t)
    {
        var c = Client.World?.Character;
        var ci = Client.Clan;
        if (t == null || c == null || ci == null || !ci.InClan || ci.MyRole == ClanRole.ClanMember) return false;
        return t.Kind == EntityKind.Player && t.EntityId != Client.MyEntityId && t.Faction == c.Faction && !Kiralik(t) &&
               string.IsNullOrEmpty(t.Clan) && ci.Members.Count < ci.MaxMembers;
    }

    void ClanInviteTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.ClanInviteById(t.EntityId);
    }

    void TradeTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.TradeRequestById(t.EntityId);
    }

    void InviteTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.PartyInviteById(t.EntityId);
    }
}
