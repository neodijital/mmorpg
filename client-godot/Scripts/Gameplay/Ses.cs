// Oyunun bütün sesleri: kısa efektler, haritaya göre ortam sesi ve müzik. Dosyalar res://Sesler içinde, hepsi
// tools/ses/ses_uret.py ile üretilir. Kısa sesler hazır tutulan az sayıda çalıcıdan çalınır; her olayda düğüm açılmaz.
//   Ses.Cal("para")                 arayüz ve kendi olayların
//   Ses.Cal("vurus", yer)           dünyada bir yerde: uzaklaştıkça kısılır, duyulmayacaksa hiç çalınmaz
// Adı "_1, _2…" ile biten dosyalar aynı sesin çeşitleridir: "vurus" istenince rastgele biri, hafif perde farkıyla çalar.
// Düzeyler: Menü → Ayarlar (Settings.SesDuzeyi, MuzikDuzeyi).

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class Ses : Node
{
    public static Ses Instance { get; private set; }

    const string Klasor = "res://Sesler/";
    const int CaliciSayisi = 10;
    /// Bu uzaklıktan (m) sonra dünyadaki ses duyulmaz.
    const float Menzil = 24f;
    /// Aynı ses bu süreden (ms) sık çalmaz: alan büyüsü on canavara değince on kat gürültü olmasın.
    const ulong AyniAra = 55;

    static readonly float[] EfektDb = { -80f, -14f, -7f, 0f };
    static readonly float[] MuzikDb = { -80f, -22f, -14f, -7f };

    readonly Dictionary<string, List<AudioStream>> _sesler = new();
    readonly Dictionary<string, (ulong an, float db)> _sonCalma = new();
    readonly AudioStreamPlayer[] _calici = new AudioStreamPlayer[CaliciSayisi];
    int _sira;
    AudioStreamPlayer _ortam, _muzik, _hava;
    string _ortamAd = "", _muzikAd = "", _havaAd = "";
    int _efektBus, _muzikBus;
    double _bak;
    float _adimYol;
    Vector3 _sonYer;
    bool _yukleme;

    static GameClient Client => NetworkManager.Instance.Client;

    public override void _EnterTree() => Instance = this;

    public override void _Ready()
    {
        _efektBus = BusEkle("Efekt");
        _muzikBus = BusEkle("Muzik");
        // Kalabalık dövüşte üst üste binen sesler sınırı aşıp hoparlörde cızırdamasın.
        if (AudioServer.GetBusEffectCount(0) == 0) AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = -0.5f });
        for (int i = 0; i < CaliciSayisi; i++)
        {
            _calici[i] = new AudioStreamPlayer { Bus = "Efekt" };
            AddChild(_calici[i]);
        }
        _ortam = new AudioStreamPlayer { Bus = "Efekt", VolumeDb = -80 };
        _muzik = new AudioStreamPlayer { Bus = "Muzik", VolumeDb = -80 };
        _hava = new AudioStreamPlayer { Bus = "Efekt", VolumeDb = -80 };   // yağmur, rüzgâr, gece cırcır böcekleri
        AddChild(_ortam);
        AddChild(_hava);
        AddChild(_muzik);
        Duzeyler();
        KisaSesleriYukle();

        var o = Olaylar.Instance;
        o.SeviyeAtladi += SeviyeSesi;
        o.GorevBitti += GorevSesi;
        o.GunlukHazir += GunlukSesi;
        o.EsyaGeldi += EsyaSesi;
        o.GoldGeldi += GoldSesi;
        o.CanAzaldi += TehlikeSesi;
        o.Oldu += OlumSesi;
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        if (Olaylar.Instance is not { } o) return;
        o.SeviyeAtladi -= SeviyeSesi;
        o.GorevBitti -= GorevSesi;
        o.GunlukHazir -= GunlukSesi;
        o.EsyaGeldi -= EsyaSesi;
        o.GoldGeldi -= GoldSesi;
        o.CanAzaldi -= TehlikeSesi;
        o.Oldu -= OlumSesi;
    }

    static int BusEkle(string ad)
    {
        int i = AudioServer.GetBusIndex(ad);
        if (i >= 0) return i;
        i = AudioServer.BusCount;
        AudioServer.AddBus(i);
        AudioServer.SetBusName(i, ad);
        AudioServer.SetBusSend(i, "Master");
        return i;
    }

    /// Ayarlardaki düzeyleri uygular.
    public void Duzeyler()
    {
        int e = Settings.SesDuzeyi, m = Settings.MuzikDuzeyi;
        AudioServer.SetBusVolumeDb(_efektBus, EfektDb[e]);
        AudioServer.SetBusMute(_efektBus, e == 0);
        AudioServer.SetBusVolumeDb(_muzikBus, MuzikDb[m]);
        AudioServer.SetBusMute(_muzikBus, m == 0);
        _bak = 0;
    }

    void KisaSesleriYukle()
    {
        // Paketlenmiş oyunda klasörde yalnız .import kayıtları görünür.
        foreach (var f in DirAccess.GetFilesAt(Klasor))
        {
            string dosya = f.EndsWith(".import") ? f[..^7] : f;
            if (!dosya.EndsWith(".wav")) continue;
            string ad = dosya[..^4];
            int alt = ad.LastIndexOf('_');
            string kok = alt > 0 && int.TryParse(ad[(alt + 1)..], out _) ? ad[..alt] : ad;
            if (GD.Load<AudioStream>(Klasor + dosya) is not { } s) continue;
            if (!_sesler.TryGetValue(kok, out var l)) _sesler[kok] = l = new List<AudioStream>();
            if (!l.Contains(s)) l.Add(s);
        }
    }

    // ---------------- Çalma ----------------

    /// Arayüz ve kendi olayların sesi.
    public static void Cal(string ad, float db = 0f) => Instance?.Oynat(ad, db);

    /// Dünyada bir yerde olan ses: oyuncuya uzaklığına göre kısılır.
    public static void Cal(string ad, Vector3 yer, float db = 0f)
    {
        if (Instance == null || LocalPlayer.Instance is not { } lp) return;
        float d = lp.GlobalPosition.DistanceTo(yer);
        if (d > Menzil) return;
        Instance.Oynat(ad, db - 26f * (d / Menzil) * (d / Menzil));
    }

    /// Başka oyuncuların ve canavarların sesi kendininkinden kısık olsun (db).
    public const float Baskasi = -7f;

    void Oynat(string ad, float db)
    {
        if (Settings.SesDuzeyi == 0 || !_sesler.TryGetValue(ad, out var l)) return;
        ulong now = Time.GetTicksMsec();
        if (_sonCalma.TryGetValue(ad, out var son) && now - son.an < AyniAra && db < son.db + 3f) return;   // kendi vuruşunu başkasınınki susturmasın
        _sonCalma[ad] = (now, db);
        // Boş çalıcı; hepsi doluysa en eskisi.
        AudioStreamPlayer c = null;
        for (int i = 0; i < CaliciSayisi && c == null; i++)
        {
            var a = _calici[(_sira + i) % CaliciSayisi];
            if (!a.Playing) c = a;
        }
        c ??= _calici[_sira];
        _sira = (_sira + 1) % CaliciSayisi;
        c.Stream = l.Count == 1 ? l[0] : l[(int)(GD.Randi() % (uint)l.Count)];
        c.PitchScale = l.Count == 1 ? 1f : (float)GD.RandRange(0.94, 1.06);
        c.VolumeDb = db;
        c.Play();
        SonSes = ad;
        Calinan++;
    }

    /// Denemeler için: son çalan ses ve toplam sayı.
    public static string SonSes { get; private set; } = "";
    public static int Calinan { get; private set; }
    public string OrtamAdi => _ortamAd;
    public string MuzikAdi => _muzikAd;
    public int CesitSayisi => _sesler.Count;

    static void Titret(int ms)
    {
        if (Settings.Titresim && OS.HasFeature("mobile")) Input.VibrateHandheld(ms);
    }

    // ---------------- Olaylar ----------------

    void SeviyeSesi(int s, List<SkillDef> l) { Cal("seviye"); Titret(120); }
    void GorevSesi(MapQuestInfo q) => Cal("gorev");
    void GunlukSesi(QuestInfo q) => Cal("gorev");
    void OlumSesi() { Cal("oldun"); Titret(250); }
    void GoldSesi(long g) => Cal("para", -5);

    void EsyaSesi(string id, int adet)
    {
        var it = GameDB.Item(id);
        bool ozel = it != null && it.EquipSlot != EquipSlot.EquipNone && (it.Rare || it.Unique);
        if (ozel && (RevealFx.Instance?.Busy ?? false)) return; // kutu ve demirci sonucu kendi efektinde
        Cal(ozel ? "nadir" : "esya", ozel ? 0 : -4);
    }

    void TehlikeSesi(bool t)
    {
        if (!t) return;
        Cal("uyari", 2);
        Titret(60);
    }

    /// Hasar skill'inin elementine göre ses adı; elementsizse boş.
    static string ElementSesi(Elem e) => e switch
    {
        Elem.Yok => "",
        Elem.Buz => "buz",
        Elem.Yildirim => "yildirim",
        _ => "ates",
    };

    /// Skill başladı ya da iksir içildi (WorldView.ShowCast).
    public static void SkillBasladi(SkillCast k, Vector3 yer, bool benim)
    {
        float db = benim ? 0 : Baskasi;
        if (!string.IsNullOrEmpty(k.ItemId)) { Cal("iksir", yer, db - 2); return; }
        var sk = GameDB.Skill(k.SkillId);
        if (sk == null) return;
        if (sk.Kind == "zayiflatma") Cal("zayiflat", yer, db - 2);
        else if (sk.Kind != "hasar" && sk.Kind != "iyilestirme") Cal("guclen", yer, db - 2);
    }

    /// Yere atılan alan büyüsü (WorldUpdate.areas).
    public static void Alan(string skillId, Vector3 yer, bool benim)
    {
        string el = ElementSesi(Element.OfSkill(skillId));
        if (el != "") Cal(el, yer, benim ? 0 : Baskasi);
    }

    /// Vuruş anı (WorldView.ShowHit): isabet, ıska, şifa.
    public static void Vurus(CombatEvent c, Vector3 yer, uint myId, CharacterView vuran)
    {
        bool ben = c.AttackerId == myId, bana = c.TargetId == myId;
        float db = ben || bana ? 0 : Baskasi;
        if (c.Kind == CombatKind.Heal)
        {
            if (!string.IsNullOrEmpty(c.SkillId)) Cal("sifa", yer, db - 4);
            return;
        }
        if (c.Kind == CombatKind.Miss) { Cal("iska", yer, db - 5); return; }
        string el = ElementSesi(Element.OfSkill(c.SkillId));
        if (c.SkillId == "kutsal_isik") el = "sifa";
        if (el != "") Cal(el, yer, db - 3);
        else if (vuran == null) Cal("darbe", yer, db - 3);              // canavar vurdu
        else if (vuran.YayTutuyor) Cal("ok_vur", yer, db - 3);
        else if (vuran.Class == CharacterClass.ClassMage) Cal("ates", yer, db - 8);
        else Cal(vuran.Class == CharacterClass.ClassRogue ? "vurus_hafif" : "vurus", yer, db - 3);
        if (c.Kind == CombatKind.Crit && (ben || bana)) Cal("kritik", yer, -3);
    }

    /// Normal saldırı ya da yakın dövüş skill'i başladı: savurma sesi (yalnız yakın dövüşçü).
    public static void Savurma(CharacterView vuran, Vector3 yer, bool benim)
    {
        if (vuran == null || vuran.YayTutuyor || vuran.Class == CharacterClass.ClassMage) return;
        Cal("savur", yer, (benim ? 0 : Baskasi) - 8);
    }

    // ---------------- Ortam, müzik, adım ----------------

    /// Haritanın ortam sesi ve müziği. Şehir, çayır haritasının ortasındadır.
    static (string ortam, string muzik) Yer(MapDef m, float x, float z)
    {
        if (m == null) return ("", "muzik_sehir");           // giriş ve karakter ekranları
        if (Sehirde(m, x, z)) return ("ortam_sehir", "muzik_sehir");
        return m.Id switch
        {
            1 => ("ortam_cayir", "muzik_yol"),
            2 => ("ortam_orman", "muzik_yol"),
            3 => ("ortam_bataklik", "muzik_kor"),
            4 or 6 or 7 => ("ortam_kor", "muzik_kor"),
            13 => ("ortam_bataklik", "muzik_kor"),           // Nöbet Kulesi: rüzgâr ve gerilim
            _ => ("ortam_orman", "muzik_yol"),
        };
    }

    static bool Sehirde(MapDef m, float x, float z) =>
        m.City != null && m.CityRadius > 0 && new Vector2(x - m.City.X, z - m.City.Z).Length() < m.CityRadius;

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f);
        _bak -= dt;
        if (_bak <= 0)
        {
            _bak = 0.5;
            YerineBak();
        }
        // Yağmurda ve gece kuş sesleri kısılır, havanın sesi öne çıkar.
        Gecis(_ortam, _ortamAd, _havaAd == "" ? -9f : -20f, dt, Settings.SesDuzeyi > 0);
        Gecis(_hava, _havaAd, _havaAd == "hava_gece" ? -13f : Mathf.Lerp(-22f, -7f, HavaDurumu.Simdi.Siddet), dt, Settings.SesDuzeyi > 0);
        Gecis(_muzik, _muzikAd, 0f, dt, Settings.MuzikDuzeyi > 0);
        Adimlar();
        // Yükleme ekranı açılınca geçit sesi.
        bool y = WorldBuilder.YuklemeEkraniAcik;
        if (y && !_yukleme && Client.State == ClientState.InWorld) Cal("gecit", -3);
        _yukleme = y;
    }

    void YerineBak()
    {
        var lp = LocalPlayer.Instance;
        bool oyunda = Client.State is ClientState.InWorld or ClientState.Reconnecting && lp != null && lp.Active;
        var p = oyunda ? lp.GlobalPosition : Vector3.Zero;
        (_ortamAd, _muzikAd) = Yer(oyunda ? GameDB.MapAt(p.X, p.Z) : null, p.X, p.Z);
        _havaAd = oyunda ? HavaSesi() : "";
    }

    /// Havanın döngü sesi: yağmur, kum/kül fırtınasında rüzgâr; açık gecede (Kül Dağları dışında) cırcır böcekleri.
    static string HavaSesi()
    {
        var h = HavaDurumu.Simdi;
        if (h.Siddet > 0.05f) return h.Yagmurlu ? "ortam_yagmur" : "hava_ruzgar";
        return StilOrtam.Instance is { Gece: > 0.5f, Harita: not 6 } ? "hava_gece" : "";
    }

    readonly Dictionary<AudioStreamPlayer, string> _calan = new();

    /// Döngüyü değiştirir: eskisi kısılır, yenisi açılır. Kapalıyken dosya bellekte tutulmaz.
    void Gecis(AudioStreamPlayer c, string istenen, float db, float dt, bool acik)
    {
        if (!acik) istenen = "";
        string simdi = _calan.GetValueOrDefault(c, "");
        if (simdi != istenen)
        {
            c.VolumeDb = Mathf.MoveToward(c.VolumeDb, -60f, dt * 40f);
            if (simdi != "" && c.VolumeDb > -50f) return;
            c.Stop();
            c.Stream = null;
            _calan[c] = istenen;
            if (istenen == "") return;
            var s = GD.Load<AudioStream>(Klasor + istenen + ".ogg");
            if (s is AudioStreamOggVorbis o) o.Loop = true;
            c.Stream = s;
            c.VolumeDb = -45f;
            c.Play();
        }
        else if (istenen != "") c.VolumeDb = Mathf.MoveToward(c.VolumeDb, db, dt * 25f);
    }

    /// Kendi ayak sesin: koşu adımı kadar yol gidince bir adım. Şehirde taş, dışarıda ot, bataklık suyunda şıpırtı. Binekte yok.
    void Adimlar()
    {
        var lp = LocalPlayer.Instance;
        if (lp == null || !lp.Active || Client.State != ClientState.InWorld) return;
        var p = lp.GlobalPosition;
        float d = new Vector2(p.X - _sonYer.X, p.Z - _sonYer.Z).Length();
        _sonYer = p;
        if (d > 3f || !string.IsNullOrEmpty(Client.Mounts?.Active)) { _adimYol = 0; return; }
        if (d < 0.001f) { _adimYol = AdimBoyu * 0.7f; return; }
        _adimYol += d;
        if (_adimYol < AdimBoyu) return;
        _adimYol -= AdimBoyu;
        var m = GameDB.MapAt(p.X, p.Z);
        Oynat(m != null && Sehirde(m, p.X, p.Z) ? "adim_tas" : m != null && Nature.Suda(m.Id, p.X, p.Z) ? "adim_su" : "adim_cim", -9);
    }

    const float AdimBoyu = 1.9f;
}
