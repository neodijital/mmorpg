// Sunucudan gelen WorldUpdate paketlerine göre diğer varlıkları (oyuncular, NPC'ler, canavarlar,
// sandıklar) sahnede oluşturur, hareket ettirir, canlarını ve vuruşları gösterir, siler.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class WorldView : Node3D
{
    public static WorldView Instance { get; private set; }

    readonly Dictionary<uint, RemoteEntity> _entities = new Dictionary<uint, RemoteEntity>();

    public int Count => _entities.Count;
    public IEnumerable<RemoteEntity> Entities => _entities.Values;

    public bool TryGet(uint id, out RemoteEntity e) => _entities.TryGetValue(id, out e) && IsInstanceValid(e);

    /// Bir vuruş geldi (saldıran, hedef, skill, miktar, tür) — dövüş denetleyicisi dinler.
    public event System.Action<CombatEvent> OnCombat;

    GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree()
    {
        Instance = this;
        Client.OnWorldUpdate += HandleUpdate;
        Client.OnStateChanged += HandleState;
        Client.OnPartyState += HandleParty;
    }

    /// Partiye girilip çıkılınca ad renkleri (parti üyesi sarı).
    void HandleParty(PartyState _)
    {
        foreach (var e in _entities.Values) if (IsInstanceValid(e)) e.PartiGuncelle();
    }

    public override void _Process(double delta)
    {
        YaratikYeri.Guncelle(delta, _entities.Values);
        SeyrekKlip.Guncelle(delta, GetViewport().GetCamera3D());
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (NetworkManager.Instance == null) return;
        Client.OnWorldUpdate -= HandleUpdate;
        Client.OnStateChanged -= HandleState;
        Client.OnPartyState -= HandleParty;
    }

    void HandleState(ClientState s)
    {
        // Yeniden bağlanınca veya çıkınca sunucu herkesi baştan gönderir; eskileri temizle.
        if (s != ClientState.InWorld)
        {
            Clear();
            YerUyari.Temizle();
            AgSaati.Sifirla();
        }
        else AgSaati.TickHizi(Client.World?.TickRate ?? 10);
    }

    Faction MyFaction => Client.World?.Character?.Faction ?? Faction.None;

    public int PlayerCount
    {
        get
        {
            int n = 0;
            foreach (var e in _entities.Values) if (e.Kind == EntityKind.Player) n++;
            return n;
        }
    }

    /// Denemeler: bu varlığın vuruşu kendi vuruşun gibi parlar (0: yok).
    public static uint DevBen;
    /// Geliştirici aracı (SeritTest): sunucusuz sahte paket.
    public void DevGuncelle(WorldUpdate u) => HandleUpdate(u);

    void HandleUpdate(WorldUpdate u)
    {
        AgSaati.Gelen(u.Tick);   // diğer varlıkların çizim saati (RemoteEntity tamponu)
        foreach (var id in u.Despawns)
        {
            if (_entities.TryGetValue(id, out var e))
            {
                if (IsInstanceValid(e)) e.Git();
                _entities.Remove(id);
            }
        }
        var myFaction = MyFaction;
        uint myId = Client.MyEntityId;
        foreach (var info in u.Spawns)
        {
            if (_entities.TryGetValue(info.EntityId, out var existing) && IsInstanceValid(existing))
            {
                existing.Init(info, myFaction, myId, u.Tick);
                continue;
            }
            var e = new RemoteEntity();
            AddChild(e);
            e.Init(info, myFaction, myId, u.Tick);
            _entities[info.EntityId] = e;
            e.Belir();
        }
        foreach (var m in u.Moves)
        {
            if (_entities.TryGetValue(m.EntityId, out var e) && IsInstanceValid(e))
            {
                e.SetTarget(m.Position.X, m.Position.Z, m.Yaw, m.Moving, u.Tick);
                e.SetMount(m.Mount);
            }
        }
        // Yaya olanların hareketi sıkışık gelir (game.proto → PackedMoves).
        if (u.PackedMoves is { } pm)
        {
            int n = Mathf.Min(Mathf.Min(pm.EntityIds.Count, pm.Yaws.Count), Mathf.Min(pm.Xs.Count, pm.Zs.Count));
            for (int i = 0; i < n; i++)
            {
                if (!_entities.TryGetValue(pm.EntityIds[i], out var e) || !IsInstanceValid(e)) continue;
                uint yon = pm.Yaws[i];
                e.SetTarget(pm.Xs[i] / 100f, pm.Zs[i] / 100f, (yon >> 1) * (360f / 1024f), (yon & 1) != 0, u.Tick);
                e.SetMount("");
            }
        }
        // Başlayan skill'ler önce: klip başlar, vuruş anı bilinir; aynı tick'teki vuruşun yazısı ve efekti o ana ertelenir.
        foreach (var k in u.Casts) ShowCast(k, myId);
        foreach (var h in u.Emotes) PlayerView(h.EntityId, myId)?.JestBasla(h.Id, GameDB.Hareket(h.Id)?.Loop ?? false);
        _vurusSuresi.Clear();
        foreach (var c in u.Combat)
        {
            double sn = ShowCombat(c, myId);
            if (sn > _vurusSuresi.GetValueOrDefault(c.TargetId)) _vurusSuresi[c.TargetId] = sn;
        }
        // Can hemen işlenir; öldüren vuruşun kılıcı, oku ya da büyüsü daha değmediyse yere yıkılma o ana bekler.
        foreach (var h in u.Hps)
        {
            if (!_entities.TryGetValue(h.EntityId, out var e) || !IsInstanceValid(e)) continue;
            double sn = h.Dead ? _vurusSuresi.GetValueOrDefault(h.EntityId) : 0;
            if (h.Dead && !e.Dead && e.Kind == EntityKind.Monster)
                Ertele(sn, () =>
                {
                    if (!IsInstanceValid(e)) return;
                    Ses.Cal("canavar_olum", e.GlobalPosition, -4);
                    if (GameDB.Monster(e.TypeId)?.Boss == true) BossYikildi(e);
                });
            e.SetHp(h.Hp, h.MaxHp, h.Dead, sn);
        }
        // Boss'ların yerde önceden görünen büyük saldırıları.
        foreach (var g in u.Warnings) YerUyari.Ekle(this, g);
        foreach (var id in u.WarningCancels) YerUyari.Iptal(id);
        // Yere atılan alan büyüleri (Alev Yağmuru, Meteor, Buz Kafesi): element efekti dairede.
        foreach (var a in u.Areas)
        {
            if (a.Center == null) continue;
            var merkez = new Vector3(a.Center.X, WorldBuilder.GroundHeight(a.Center.X, a.Center.Z), a.Center.Z);
            Vector3? kaynak = Govde(a.CasterId, myId, out var n, out _) ? n.GlobalPosition : null;
            var a1 = a;
            Ertele(AlanBekle(a.CasterId, a.SkillId, myId), () =>
            {
                if (ElementFx.Cizilsin(a1.CasterId == myId, merkez)) ElementFx.Alan(this, a1.SkillId, merkez, kaynak);
                if (a1.SkillId == "meteor") Ertele(ElementFx.AlanInis("meteor"), () => Sars(merkez, a1.CasterId == myId ? 1.2f : 0.5f));
                Ses.Alan(a1.SkillId, merkez, a1.CasterId == myId);
            });
        }
        // Yaydan çıkan oklar (Okçu yolu): değdiği varlığın gövdesine, değmediyse menzilin sonuna uçar.
        foreach (var a in u.Arrows)
        {
            if (a.From == null || a.To == null) continue;
            Vector3 cikis = Govde(a.CasterId, myId, out var vuran, out float vboy)
                ? vuran.GlobalPosition + Vector3.Up * vboy * 0.7f
                : new Vector3(a.From.X, WorldBuilder.GroundHeight(a.From.X, a.From.Z) + 1.3f, a.From.Z);
            System.Func<Vector3> hedef;
            Node3D saplan = null;
            if (a.TargetId != 0 && Govde(a.TargetId, myId, out var vurulan, out float boy))
            {
                saplan = vurulan;
                hedef = () => IsInstanceValid(vurulan) ? vurulan.GlobalPosition + Vector3.Up * boy * 0.6f : cikis;
            }
            else
            {
                var son = new Vector3(a.To.X, WorldBuilder.GroundHeight(a.To.X, a.To.Z) + 1.1f, a.To.Z);
                hedef = () => son;
            }
            // Ok yay gerildikten sonra, klibin vuruş anında çıkar.
            var a2 = a;
            Ertele(VurusBekle(a.CasterId, a.SkillId, myId), () =>
            {
                Ses.Cal("ok_at", cikis, a2.CasterId == myId ? -4 : -4 + Ses.Baskasi);
                Vector3 c2 = Govde(a2.CasterId, myId, out _, out _) ? ElYeri(a2.CasterId, myId, sol: true) : cikis;   // yay sol elde
                // Değen ok hedefe saplanır, ucunda yayın renginde ışıltı (yakın dövüşteki ışıltının aynısı).
                Color? renk = saplan != null && Element.OfSkill(a2.SkillId) == Elem.Yok ? PlayerView(a2.CasterId, myId)?.VurusRengi : null;
                if (ElementFx.Cizilsin(a2.CasterId == myId || a2.TargetId == myId, c2)) ElementFx.Ok(this, c2, hedef, saplan, renk, a2.SkillId);
            });
        }
    }

    /// Skill kullanıldı ya da iksir içildi (sunucu: WorldUpdate.casts): kullananın skill klibi başlar. Buff, debuff,
    /// hareket skill'lerinin ve boş yere atılan büyülerin klibi yalnız bu haberle oynar. Kendi karakterimizde klip tuşa
    /// basınca başlamıştır (PlayerCombat.KlibiBaslat); aynı klip yeniden başlamaz.
    void ShowCast(SkillCast k, uint myId)
    {
        if (Govde(k.CasterId, myId, out var kaynak, out _)) Ses.SkillBasladi(k, kaynak.GlobalPosition, k.CasterId == myId);
        if (!string.IsNullOrEmpty(k.ItemId))
        {
            // İksir ya da SC: animasyon yok, içenin ayağının altında halka; can yeşil, mana mavi, SC altın.
            var it = GameDB.Item(k.ItemId);
            if (it != null && Govde(k.CasterId, myId, out var icen, out _) && ElementFx.Cizilsin(k.CasterId == myId, icen.GlobalPosition))
                ElementFx.Iksir(icen, it.HealHp <= 0 && it.HealMp > 0, it.Type == "sc");
            return;
        }
        var v = PlayerView(k.CasterId, myId);
        v?.PlaySkill(k.SkillId, true);
        if (v != null) BuyuEfekti(k, v, myId);
        if (v != null) OzelSkill(k, v, myId);
    }

    /// Hedefe değmesi beklenmeyen özel skill'lerin efekti (ElementFx.SkillAni) klibin vuruş anında: Yarma'nın savuruşu,
    /// Savaş Narası, Yer Sarsıntısı kullananın çevresinde; Kör Eden Toz hedefin başında.
    void OzelSkill(SkillCast k, CharacterView v, uint myId)
    {
        if (!ElementFx.SkillAniVar(k.SkillId) || GameDB.Skill(k.SkillId) is not { } sk) return;
        double at = v.VurusAni(k.SkillId);
        float sure = at > 0 ? Mathf.Clamp((float)(at - CharacterView.Saat), 0f, 0.6f) : 0.3f;
        // Nişangâh ok çıkmadan, gölge dumanı karakter gözden kaybolmadan önce.
        if (k.SkillId is "nisanci_atisi") sure = 0f;
        else if (k.SkillId is "golgeye_karis") sure = 0.15f;
        Ertele(sure, () =>
        {
            if (!Govde(k.CasterId, myId, out var g, out float boy)) return;
            Node3D h = null;
            float hb = 0f;
            if (k.TargetId != 0) Govde(k.TargetId, myId, out h, out hb);
            if (!ElementFx.Cizilsin(k.CasterId == myId || k.TargetId == myId, g.GlobalPosition)) return;
            ElementFx.SkillAni(this, sk, g, boy, h, hb, v.VurusRengi);
            if (sk.Id == "yer_sarsintisi") Sars(g.GlobalPosition, k.CasterId == myId ? 1f : 0.4f);
        });
    }

    /// Boss öldü: gövde yere varınca (devrilme ~1 sn) yer sarsılır, ışık ve toz yükselir.
    void BossYikildi(RemoteEntity e) => Ertele(1.0, () =>
    {
        if (!IsInstanceValid(e) || !e.Dead) return;
        Sars(e.GlobalPosition, 1.4f);
        if (ElementFx.Cizilsin(true, e.GlobalPosition)) ElementFx.BossOlumu(e, Mathf.Clamp(e.TopHeight, 2f, 8f));
    });

    /// Yere inen ağır darbede kamera titrer: yakındaki herkeste, uzaklaştıkça azalır (15 m'de biter).
    public void Sars(Vector3 yer, float guc)
    {
        if (LocalPlayer.Instance is not { } ben) return;
        float k = 1f - ben.GlobalPosition.DistanceTo(yer) / 15f;
        if (k > 0f) CameraRig.Instance?.Sars(guc * k);
    }

    /// Büyücü ve Sağlıkçı büyüsü (4. aşama): ellerde hazırlık ışığı klibin vuruş anına kadar; o anda Mana Kalkanı küresi
    /// ya da hedefte zayıflatma damgası. Işınlanma çıkışta ve varışta ışık. Yakın dövüş skill'leri (Kutsal Darbe)
    /// el ışığı almaz.
    void BuyuEfekti(SkillCast k, CharacterView v, uint myId)
    {
        bool buyucu = v.Class == CharacterClass.ClassMage, kutsal = v.Class == CharacterClass.ClassPriest;
        var sk = GameDB.Skill(k.SkillId);
        if ((!buyucu && !kutsal) || sk == null || !Govde(k.CasterId, myId, out var govde, out float boy)) return;
        bool benim = k.CasterId == myId || k.TargetId == myId;
        if (!ElementFx.Cizilsin(benim, govde.GlobalPosition)) return;
        if (sk.Id == "isinlanma") return;   // ışığı yer değişince (CharacterView.Atilma.cs)
        if (kutsal && sk.Kind == "hasar" && Element.OfSkill(sk.Id) == Elem.Yok && sk.Range <= 3f) return; // topuzla vuruş
        double at = v.VurusAni(sk.Id);
        float sure = at > 0 ? (float)(at - CharacterView.Saat) : 0.45f;
        var renk = ElementFx.BuyuRengi(sk, kutsal);
        ElementFx.Hazirlik(v.ElNoktasi(false), renk, sure);
        ElementFx.Hazirlik(v.ElNoktasi(true), renk, sure);
        uint hedefId = k.TargetId;
        Ertele(Mathf.Clamp(sure, 0.2f, 0.9f), () =>
        {
            if (sk.Id == "mana_kalkani" && Govde(k.CasterId, myId, out var g2, out float b2))
                ElementFx.ManaKalkani(g2, b2);
            else if (sk.Kind == "zayiflatma" && hedefId != 0 && Govde(hedefId, myId, out var h, out float hb))
                ElementFx.Damga(h, hb, renk, sk.Id == "zirh_eritme");
        });
    }

    /// Oyuncunun bu skill'deki (boş: normal saldırı) klibinin vuruş anına kalan süre (sn; yoksa 0). En çok 0,6 sn:
    /// ağ gecikmesiyle haber geç geldiyse bekletilmez.
    double VurusBekle(uint attackerId, string skillId, uint myId)
    {
        var v = PlayerView(attackerId, myId);
        if (v == null) return 0;
        double at = v.VurusAni(skillId);
        return at > 0 ? System.Math.Min(at - CharacterView.Saat, 0.6) : 0;
    }

    /// İşi sn saniye sonra yapar (0 ya da daha az: hemen).
    void Ertele(double sn, System.Action isi)
    {
        if (sn <= 0.01) { isi(); return; }
        GetTree().CreateTimer(sn).Timeout += () => { if (IsInstanceValid(this)) isi(); };
    }

    /// Varlığın gövdesi (kendimiz dahil) ve boyu: efektler buna bağlanır.
    public bool Govde(uint id, uint myId, out Node3D node, out float boy)
    {
        if (id == myId && LocalPlayer.Instance != null)
        {
            node = LocalPlayer.Instance;
            boy = LocalPlayer.Instance.View.NameTagHeight - 0.35f;
            return true;
        }
        if (TryGet(id, out var e))
        {
            node = e;
            boy = e.TopHeight - 0.35f;
            return true;
        }
        node = null;
        boy = 0;
        return false;
    }

    /// Varlığın başının üstündeki nokta (kendimiz dahil).
    public bool HeadOf(uint id, out Vector3 pos)
    {
        if (id == Client.MyEntityId && LocalPlayer.Instance != null)
        {
            pos = LocalPlayer.Instance.GlobalPosition + new Vector3(0, LocalPlayer.Instance.View.NameTagHeight, 0);
            return true;
        }
        if (TryGet(id, out var e))
        {
            pos = e.GlobalPosition + new Vector3(0, e.TopHeight, 0);
            return true;
        }
        pos = Vector3.Zero;
        return false;
    }

    /// Vuruş olayı: vuranın klibi hemen (başlamadıysa), hasar yazısı, isabet efekti ve vurulanın sarsılması klibin
    /// vuruş anında (CharacterView.VurusAni): sayı kılıç değmeden çıkmaz.
    /// Döndürdüğü: vuruşun hedefe değmesine kalan süre (sn).
    double ShowCombat(CombatEvent c, uint myId)
    {
        OnCombat?.Invoke(c);
        // Skill'siz iyileşme = can iksiri: saldırı hareketi yok, yazı hemen (efekti WorldUpdate.casts'tan).
        if (c.Kind == CombatKind.Heal && string.IsNullOrEmpty(c.SkillId)) { ShowHit(c, myId); return 0; }
        var vuran = PlayerView(c.AttackerId, myId);
        vuran?.PlaySkill(c.SkillId); // skill'in kendi klibi (yetenekler.yaml → anim) yoksa olağan saldırı/büyü
        float yaratikVurusu = MonsterView(c.AttackerId)?.PlayAttack() ?? 0f;
        if (vuran != null && c.TargetId != c.AttackerId) Ses.Savurma(vuran, vuran.GlobalPosition, c.AttackerId == myId);
        double bekle = vuran != null ? VurusBekle(c.AttackerId, c.SkillId, myId) : yaratikVurusu;
        var elem = Element.OfSkill(c.SkillId);
        // Yayla vuruş: yazı ve sarsılma ok değince (ok klibin vuruş anında çıkar, OkUcus kadar uçar).
        if (vuran != null && vuran.YayTutuyor && c.TargetId != c.AttackerId && elem == Elem.Yok
            && Govde(c.AttackerId, myId, out var vg, out _) && Govde(c.TargetId, myId, out var hg, out _))
            bekle = System.Math.Max(bekle, 0) + ElementFx.OkUcus(vg.GlobalPosition.DistanceTo(hg.GlobalPosition));
        else if (elem is Elem.Alev or Elem.Buz && GameDB.Skill(c.SkillId) is { } sk)
        {
            if (Mermili(sk, c) && Govde(c.AttackerId, myId, out vg, out _) && Govde(c.TargetId, myId, out hg, out _))
            {
                // Ateş topu, buz mızrağı: mermi klibin vuruş anında elden çıkar; yazı ve sarsılma mermi varınca.
                Ertele(bekle, () => ElementVurus(c, myId));
                bekle = System.Math.Max(bekle, 0) + ElementFx.MermiUcus(vg.GlobalPosition.DistanceTo(hg.GlobalPosition));
            }
            else if (sk.Area == "yer") bekle = AlanBekle(c.AttackerId, c.SkillId, myId) + ElementFx.AlanInis(c.SkillId);
        }
        // Okçu, cadı, elemental: yaratığın mermisi klibin vuruş anında çıkar, yazı ve sarsılma varınca.
        else if (vuran == null && c.TargetId != c.AttackerId && TryGet(c.AttackerId, out var yar) && yar.Kind == EntityKind.Monster
            && ElementFx.YaratikAtis(yar.TypeId) is var (tur, renk) && tur != ElementFx.YaratikAtisi.Yok && Govde(c.TargetId, myId, out hg, out _))
        {
            Ertele(bekle, () => YaratikAtar(c, myId, tur, renk));
            bekle = System.Math.Max(bekle, 0) + ElementFx.YaratikUcus(tur, yar.GlobalPosition.DistanceTo(hg.GlobalPosition));
        }
        Ertele(bekle, () => ShowHit(c, myId));
        return System.Math.Max(bekle, 0);
    }

    void YaratikAtar(CombatEvent c, uint myId, ElementFx.YaratikAtisi tur, Color renk)
    {
        if (!Govde(c.AttackerId, myId, out var y, out float yb) || !Govde(c.TargetId, myId, out var h, out float hb)) return;
        var on = h.GlobalPosition - y.GlobalPosition;
        on.Y = 0f;
        var cikis = y.GlobalPosition + Vector3.Up * yb * 0.62f + on.LimitLength(0.6f);
        if (tur == ElementFx.YaratikAtisi.Ok) Ses.Cal("ok_at", cikis, c.TargetId == myId ? -6 : -6 + Ses.Baskasi);
        if (ElementFx.Cizilsin(c.TargetId == myId, cikis))
            ElementFx.YaratikMermisi(this, tur, renk, cikis, h, hb, c.Kind is CombatKind.Hit or CombatKind.Crit, c.Kind == CombatKind.Crit);
    }

    /// Bu tick'te varlık başına en geç değen vuruşun süresi (HandleUpdate: ölüm o ana bekler).
    readonly Dictionary<uint, double> _vurusSuresi = new();

    /// Uçan mermisi olan büyü mü (Ateş Topu, Buz Mızrağı): menzilli, tek hedef.
    static bool Mermili(SkillDef sk, CombatEvent c) =>
        Element.OfSkill(sk.Id) is Elem.Alev or Elem.Buz && sk.Area == "tek" && sk.Range > 4f
        && c.AttackerId != c.TargetId && c.Kind is CombatKind.Hit or CombatKind.Crit;

    /// Yere atılan büyünün başlamasına kalan süre: büyücü elini savurunca. Meteor gökten gelirken büyücü savuruşu
    /// bitirir: düşüş biraz erken başlar, yoksa hasar yazısı çok geç kalır.
    double AlanBekle(uint casterId, string skillId, uint myId) =>
        System.Math.Max(0, VurusBekle(casterId, skillId, myId) - (skillId == "meteor" ? 0.2 : 0));

    /// Mermi, ok ve şimşeğin çıktığı nokta: oyuncuda el (sol: yayın tutulduğu el), değilse gövdenin üstü.
    Vector3 ElYeri(uint id, uint myId, bool sol = false)
    {
        if (PlayerView(id, myId)?.ElNoktasi(sol) is { } el && el.IsInsideTree()) return el.GlobalPosition;
        return Govde(id, myId, out var g, out float boy) ? g.GlobalPosition + Vector3.Up * boy * 0.7f : Vector3.Zero;
    }

    void ShowHit(CombatEvent c, uint myId)
    {
        AnimateHit(c, myId);
        YakinVeSifa(c, myId);
        if (!HeadOf(c.TargetId, out var pos)) return;
        Ses.Vurus(c, pos, myId, PlayerView(c.AttackerId, myId));
        bool mine = c.AttackerId == myId;
        bool onMe = c.TargetId == myId;
        if (!mine && !onMe) return; // başkalarının vuruşları ekranı doldurmasın
        // Büyü hasarı elementinin renginde (ateş turuncu, buz camgöbeği, yıldırım mor), kritik daha büyük,
        // iyileştirme yeşil. Hedefin direnci yüksekse sayının yanında küçük kalkan (sunucu: CombatEvent.resisted).
        var elem = Element.OfSkill(c.SkillId);
        var shield = c.Resisted ? Simge.Al("durum/direnc") : null;
        switch (c.Kind)
        {
            case CombatKind.Miss:
                FloatingText.Spawn(this, c.TargetId, pos, "Iska", new Color(0.8f, 0.8f, 0.8f), 0.8f);
                break;
            case CombatKind.Heal:
                FloatingText.Spawn(this, c.TargetId, pos, "+" + c.Amount, new Color(0.4f, 1f, 0.45f));
                break;
            case CombatKind.Crit:
                FloatingText.Spawn(this, c.TargetId, pos, c.Amount + "!",
                    elem != Elem.Yok ? Element.Renk(elem).Lightened(0.15f) : new Color(1f, 0.85f, 0.2f), 1.6f, shield);
                break;
            default:
                var col = elem != Elem.Yok ? Element.Renk(elem) : onMe ? new Color(1f, 0.35f, 0.3f) : Colors.White;
                FloatingText.Spawn(this, c.TargetId, pos, c.Amount.ToString(), col, 1f, shield);
                break;
        }
    }

    /// Yakın dövüş vuruşunda hedefte silah renginde ışıltı (Savaşçı, Hançer Çevik, Sağlıkçı; elementsiz vuruş),
    /// skill'le iyileştirmede hedefte ışık sütunu (iksirin iyileştirmesi hariç: onun efekti SkillCast'le gelir).
    void YakinVeSifa(CombatEvent c, uint myId)
    {
        bool benim = c.AttackerId == myId || c.TargetId == myId;
        if (c.Kind == CombatKind.Heal)
        {
            if (string.IsNullOrEmpty(c.SkillId) || !Govde(c.TargetId, myId, out var h, out float hb)) return;
            if (ElementFx.Cizilsin(benim, h.GlobalPosition))
            {
                if (c.SkillId == "kutsal_alan") ElementFx.SifaTik(h);
                else ElementFx.Sifa(h, hb, GameDB.Skill(c.SkillId)?.Kind == "diriltme");
            }
            return;
        }
        if (c.Kind != CombatKind.Hit && c.Kind != CombatKind.Crit) return;
        if (Element.OfSkill(c.SkillId) != Elem.Yok || c.TargetId == c.AttackerId) return;
        var v = PlayerView(c.AttackerId, myId);
        if (v == null && TryGet(c.AttackerId, out var yar) && yar.Kind == EntityKind.Monster) { YaratikVurur(c, myId, yar, benim); return; }
        if (v == null || v.YayTutuyor) return;
        if (!Govde(c.TargetId, myId, out var hedef, out float boy)) return;
        var pos = hedef.GlobalPosition + Vector3.Up * boy * 0.6f;
        if (!ElementFx.Cizilsin(benim, pos)) return;
        // Atılım, Arkadan Vuruş, Gölge Vuruşu: ışıltı yerine kendi efekti (5. aşama).
        if (ElementFx.OzelVurus(this, c.SkillId, hedef, boy, c.Kind == CombatKind.Crit)) return;
        ElementFx.Isilti(this, pos, v.VurusRengi, c.Kind == CombatKind.Crit,
            hedef.GlobalPosition - v.GlobalPosition);
    }

    /// Yakın dövüşen yaratık vurdu: hedefte ışıltı; boss vurduysa yer sarsılır. Menzillinin çarpması merminin sonunda.
    void YaratikVurur(CombatEvent c, uint myId, RemoteEntity yar, bool benim)
    {
        if (ElementFx.YaratikAtis(yar.TypeId).tur != ElementFx.YaratikAtisi.Yok || !Govde(c.TargetId, myId, out var h, out float hb)) return;
        var yon = h.GlobalPosition - yar.GlobalPosition;
        yon.Y = 0f;
        // Işıltı hedefin yaratığa bakan yüzünde: gövdenin içinde kaybolmasın.
        var pos = h.GlobalPosition + Vector3.Up * hb * 0.6f - yon.Normalized() * 0.3f;
        bool boss = GameDB.Monster(yar.TypeId)?.Boss ?? false;
        if (boss && c.TargetId == myId) Sars(h.GlobalPosition, 0.45f);
        if (ElementFx.Cizilsin(benim, pos)) ElementFx.YaratikVurusu(this, pos, h.GlobalPosition, yon, boss, c.Kind == CombatKind.Crit);
    }

    /// Element efekti, vurulanın sarsılması.
    void AnimateHit(CombatEvent c, uint myId)
    {
        // Mermili büyüde efekt mermiyle başladı (ShowCombat), çarpması varınca kendiliğinden gelir.
        if (GameDB.Skill(c.SkillId) is not { } sk || !Mermili(sk, c)) ElementVurus(c, myId);
        if (c.Kind == CombatKind.Hit || c.Kind == CombatKind.Crit)
        {
            if (c.TargetId != c.AttackerId)
            {
                bool kritik = c.Kind == CombatKind.Crit;
                float guc = kritik ? 1f : 0.45f;
                var vuran = PlayerView(c.AttackerId, myId);
                bool yonlu = Govde(c.AttackerId, myId, out var vg, out _) & Govde(c.TargetId, myId, out var hg, out _);
                Vector3 kaynak = yonlu ? vg.GlobalPosition : default, hedef = yonlu ? hg.GlobalPosition : default;
                if (yonlu) PlayerView(c.TargetId, myId)?.PlayHit(kaynak, guc);
                else PlayerView(c.TargetId, myId)?.PlayHit();
                // Yakın dövüşte silah hedefe takılır: vuran ve vurulan çok kısa durur.
                bool yakin = vuran != null && !vuran.YayTutuyor && Element.OfSkill(c.SkillId) == Elem.Yok;
                float dur = !yakin ? 0f : kritik ? 0.09f : 0.05f;
                if (dur > 0f) vuran.Durakla(dur);
                MonsterView(c.TargetId)?.PlayHit(yonlu ? hedef - kaynak : Vector3.Zero, guc, dur);
                if (yonlu && (c.AttackerId == myId || c.AttackerId == DevBen))
                {
                    var renk = Element.OfSkill(c.SkillId) is var el && el != Elem.Yok ? Element.Renk(el) : kritik ? new Color(1f, 0.82f, 0.45f) : new Color(1f, 0.96f, 0.88f);
                    float boy = Mathf.Max(hg is RemoteEntity hr ? hr.TopHeight : 0f, 1f);
                    YapayIsik.VurusParla(kaynak, hg, boy, renk, kritik ? 1.2f : 0.65f);
                    if (kritik) YapayIsik.Parla(hedef + Vector3.Up * boy * 0.6f, renk, 7f, 0.22f, 1.6f);
                }
                if (yonlu && c.AttackerId == myId) CameraRig.Instance?.Tepki(hedef - kaynak, yakin ? guc : guc * 0.6f);
                else if (yonlu && c.TargetId == myId) CameraRig.Instance?.Tepki(hedef - kaynak, guc * 0.8f);
            }
        }
    }

    /// Element büyüsünün efekti: menzilli tek hedef büyüde mermi/şimşek, hedefte çarpma ve durum (yanma, kırağı,
    /// elektrik). Alan büyülerinde hedefte yalnız çarpma; alanın kendisi WorldUpdate.areas ile çizilir.
    /// Hedefin direnci yüksekse (resisted) çarpma sönük.
    void ElementVurus(CombatEvent c, uint myId)
    {
        if (c.Kind != CombatKind.Hit && c.Kind != CombatKind.Crit) return;
        var elem = Element.OfSkill(c.SkillId);
        if (elem == Elem.Yok || !Govde(c.TargetId, myId, out var hedef, out float boy)) return;
        if (!ElementFx.Cizilsin(c.AttackerId == myId || c.TargetId == myId, hedef.GlobalPosition)) return;
        // Kutsal Işık: oyunda yıldırım elementi, görünüşü gökten inen altın ışın (4. aşama).
        if (c.SkillId == "kutsal_isik")
        {
            ElementFx.KutsalIsik(hedef, boy, c.Resisted, c.Kind == CombatKind.Crit);
            return;
        }
        var sk = GameDB.Skill(c.SkillId);
        bool menzilli = sk != null && sk.Area == "tek" && sk.Range > 4f && c.AttackerId != c.TargetId;
        System.Func<Vector3> kaynak = null;
        if (menzilli && Govde(c.AttackerId, myId, out var vuran, out _))
            kaynak = () => IsInstanceValid(vuran) ? ElYeri(c.AttackerId, myId) : hedef.GlobalPosition;
        ElementFx.Vurus(this, kaynak, hedef, boy, elem, menzilli && kaynak != null, c.Resisted, c.Kind == CombatKind.Crit);
    }

    MonsterView MonsterView(uint id) => TryGet(id, out var e) && e.Kind == EntityKind.Monster ? e.Monster : null;

    CharacterView PlayerView(uint id, uint myId)
    {
        if (id == myId) return LocalPlayer.Instance?.View;
        return TryGet(id, out var e) && e.Kind == EntityKind.Player ? e.View : null;
    }

    /// Yeni bir haritanın arazisi hazır: duran varlıklar da yeni zemine otursun (hedefe varınca güncellemeleri durur).
    public void Uyandir()
    {
        foreach (var e in _entities.Values) if (IsInstanceValid(e)) e.Uyandir();
    }

    public void Clear()
    {
        foreach (var e in _entities.Values)
            if (IsInstanceValid(e)) e.QueueFree();
        _entities.Clear();
    }
}
