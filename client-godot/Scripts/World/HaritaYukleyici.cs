// Harita yükleme ve boşaltma (WorldBuilder'ın parçası). Yavuz kararı 22.12.2026: bellekte yalnız bulunulan harita durur;
// başka haritaya geçince yükleme ekranı çıkar, eskisi canavarları ve dokularıyla boşaltılır, yenisi kurulur.
//   - Hangi harita: oyundayken karakterin bulunduğu; giriş ekranında en son oynanan (kamera rotası varsa), yoksa şehir.
//   - Sıra: yükleme ekranı → eskiyi boşalt → yeni haritanın dosyalarını arka planda oku (çubuk ilerler) → kur → ekranı kapat.
//   - Arazi yükseklikleri (Terrain.cs) bütün haritalar için hesaplı kalır: birkaç MB'tır, dönüşü hızlandırır.
//   - Sunucu yükleme bitene kadar karakteri korur; bitince MapLoaded gönderilir (server/internal/game/loading.go).
// Otomatik testler (--oto-test) birçok haritaya birden baktığı için orada hepsi kurulur; --tek-harita oyundaki yolu dener.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class WorldBuilder
{
    /// Bütün haritalar birden kurulsun (yalnız otomatik testler; Main ayarlar).
    public static bool Hepsi;

    /// Yükleme ekranı açık mı? (O sırada yürünmez, performans ölçülmez.)
    public static bool YuklemeEkraniAcik { get; private set; }

    /// En uzun arazi beklemesi (sn): hesap hata verdiyse sonsuza kadar beklenmesin.
    const double AraziBekle = 30;

    int _aktif;      // kurulu harita (0: yok)
    int _haber;      // sunucuya yüklendiği bildirilen harita
    int _nesil;      // Yenile sayacı: yükleme sırasında veri değiştiyse kurulan harita geçersizdir
    bool _yukleniyor;

    static bool Oyunda
    {
        get
        {
            var s = NetworkManager.Instance?.Client?.State;
            return LocalPlayer.Instance is { Active: true } && s is ClientState.InWorld or ClientState.Reconnecting;
        }
    }

    static MapDef Tanim(int id)
    {
        foreach (var m in GameDB.Maps) if (m.Id == id) return m;
        return null;
    }

    /// Bellekte olması gereken harita (0: hiçbiri).
    int Hedef()
    {
        if (Oyunda)
        {
            var p = LocalPlayer.Instance.Position;
            return GameDB.MapAt(p.X, p.Z)?.Id ?? _aktif;
        }
        if (GirisKamerasi.Kapali) return _aktif;
        if (GirisKamerasi.RotaVar(_aktif)) return _aktif;
        int son = Settings.SonHarita;
        if (GirisKamerasi.RotaVar(son) && Tanim(son) != null) return son;
        foreach (var m in GameDB.Maps) return m.Id;   // ilk harita: şehir
        return 0;
    }

    /// Her karede: gereken harita kurulu değilse yükle, kuruluysa (bir kez) sunucuya bildir.
    void HaritaDenetle()
    {
        int h = Hedef();
        if (_yukleniyor)
        {
            // Giriş ekranının arkasında yüklenirken oyuna girildi: ekran şimdi açılsın.
            if (Oyunda && !YuklemeEkraniAcik && Tanim(h) is { } y) EkraniAc(y);
            return;
        }
        if (h != 0 && h != _aktif && Tanim(h) is { } m) { _ = Yukle(m); return; }
        if (!Oyunda || NetworkManager.Instance.Client.State == ClientState.Reconnecting) _haber = 0;   // dönünce yeniden bildirilir
        else if (h != 0 && h == _aktif && _haber != h && NetworkManager.Instance.Client.State == ClientState.InWorld)
        {
            _haber = h;
            NetworkManager.Instance.Client.SendMapLoaded(h);
        }
    }

    async Task Kare(int n = 1)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    bool _kurulmus;   // bu açılışta en az bir harita kuruldu (önbelleklerde onun dosyaları var)

    async Task Yukle(MapDef m)
    {
        _yukleniyor = true;
        _haber = 0;
        int nesil = _nesil;
        var saat = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (Oyunda) EkraniAc(m);
            await Kare(2);   // ekran görünsün

            _aktif = 0;
            if (_kurulmus)   // açılıştaki ilk harita: boşaltılacak bir şey yok, ~0,2 sn boşa beklenmez
            {
                _built.Clear();
                HaritalariSil();
                await Kare(2);   // silinen düğümler gerçekten gitsin
                await OnbellekleriBosalt();
            }
            long bos = saat.ElapsedMilliseconds;

            // Dosyalar arka planda okunur; kurulum bitene kadar elde tutulur ki yeniden okunmasın.
            var tut = await OnYukle(m);
            for (ulong t0 = Time.GetTicksMsec(); m.Terrain != null && Terrain.ForMap(m.Id) == null; await Kare())
            {
                if (nesil != _nesil) return;
                Terrain.Start(m);
                if (Time.GetTicksMsec() - t0 > AraziBekle * 1000) { GD.PushError($"[Harita] {m.Id}: arazi hazır olmadı"); break; }
            }
            long oku = saat.ElapsedMilliseconds;
            if (nesil != _nesil) return;   // sunucunun verisi değişti: baştan
            GameUI.Instance?.Yukleme.Ilerle(0.85f);
            await Kare(2);

            _kurulmus = true;
            if (_built.Add(m.Id)) BuildMap(m, Terrain.ForMap(m.Id));
            foreach (var sp in m.Spawns) MonsterView.OnYukle(sp.MonsterId);
            tut.Clear();
            long kur = saat.ElapsedMilliseconds;
            _aktif = m.Id;
            if (Oyunda) Settings.SonHarita = m.Id;
            WorldView.Instance?.Uyandir();
            StilOrtam.Instance?.HemenGec();
            GameUI.Instance?.Yukleme.Ilerle(1f);
            ElementFx.Isindir(GetViewport().GetCamera3D());
            await Kare(3);   // ilk kareler (gölgelendirici, doku aktarımı) ekran kapalıyken çizilsin
            GD.Print($"[Harita] {m.Id} yüklendi: {saat.ElapsedMilliseconds} ms (boşaltma {bos}, okuma {oku - bos}, kurulum {kur - oku}, ilk kareler {saat.ElapsedMilliseconds - kur})");
        }
        catch (System.Exception e)
        {
            GD.PushError($"[Harita] {m.Id} yüklenemedi: {e}");
            if (nesil == _nesil) _aktif = m.Id;   // her karede yeniden denenmesin
        }
        finally
        {
            _yukleniyor = false;
            // Bu arada başka haritaya geçildiyse ekran açık kalır; sıradaki karede o yüklenir.
            if (IsInsideTree() && (!Oyunda || Hedef() == _aktif)) EkraniKapat();
        }
    }

    static void EkraniAc(MapDef m)
    {
        YuklemeEkraniAcik = true;
        GameUI.Instance?.Yukleme.Ac(m);
    }

    static void EkraniKapat()
    {
        YuklemeEkraniAcik = false;
        GameUI.Instance?.Yukleme.Kapat();
    }

    /// Haritanın büyük dosyalarını arka planda okur; ekran donmaz, çubuk ilerler.
    /// Dosyalar birer birer istenir: hepsi birden istenince birkaç iş parçacığı aynı anda ekran kartına doku ve mesh aktarıyor,
    /// Godot 4.8 çizicisi orada kilitlenip oyunu donduruyordu (giriş ekranında görüldü, 22.12.2026).
    async Task<List<Resource>> OnYukle(MapDef m)
    {
        var bekleyen = new List<string>();
        void Ekle(string yol)
        {
            // Zaten bellekte olan (iki haritada da kullanılan) dosya istenmez: boşaltmada C# sarmalayıcısı toplanmış kaynağı
            // LoadThreadedGet ile geri almak Godot'da "Handle is not initialized" hatası yazıyor.
            if (!string.IsNullOrEmpty(yol) && !bekleyen.Contains(yol) && ResourceLoader.Exists(yol) && !ResourceLoader.HasCached(yol))
                bekleyen.Add(yol);
        }
        if (!string.IsNullOrEmpty(m.Terrain?.Heightmap))
        {
            var ad = System.IO.Path.GetFileNameWithoutExtension(m.Terrain.Heightmap);
            Ekle("res://Harita/" + ad + ".glb");
            Ekle("res://Harita/" + ad + "_kale.glb");
            Ekle("res://Harita/" + ad + "_kale_golge.glb");
            foreach (var yol in Yontu.Dosyalar(m.Terrain.Heightmap)) Ekle(yol);
        }
        if (m.Model != null) Ekle("res://Harita/" + m.Model.Name + ".glb");
        if (m.Id == KaleSahnesi.MapId) Ekle("res://Harita/savas_kapisi.glb");
        foreach (var ad in m.Id == KaleSahnesi.MapId ? KaleSahnesi.Modeller : m.Id == JungleDekor.MapId ? JungleDekor.Modeller : m.Id == 1 ? Bridges.Modeller : System.Array.Empty<string>())
            Ekle("res://Doga/Bitki/" + ad + ".obj");
        if (ZindanSahnesi.Mi(m.Id)) foreach (var yol in ZindanSahnesi.Dosyalar()) Ekle(yol);
        else if (KuleSahnesi.Mi(m.Id)) foreach (var yol in KuleSahnesi.Dosyalar()) Ekle(yol);
        else foreach (var yol in Nature.Dosyalar(Nature.ThemeFor(m.Id, GameDB.ParseColor(m.GroundColor, new Color(0.27f, 0.42f, 0.21f))))) Ekle(yol);
        foreach (var sp in m.Spawns) Ekle(MonsterView.Dosya(sp.MonsterId));

        var tut = new List<Resource>();
        for (int i = 0; i < bekleyen.Count; i++)
        {
            var yol = bekleyen[i];
            if (await ArkadaOku(yol) is { } kaynak) tut.Add(kaynak);
            GameUI.Instance?.Yukleme.Ilerle(0.05f + 0.8f * (i + 1) / bekleyen.Count);
        }
        return tut;
    }

    static bool _okunuyor;

    /// Yükleme ekranı açıkken bir karede okuma için en çok bu kadar beklenir (ms); ekran o sırada ~30 kare/sn akar.
    const long OkumaPayiMs = 20;
    static ulong _payKare;
    static long _payBasi;

    /// Dosyaların çoğu 1-5 ms'de okunur. Her dosyadan sonra kare beklenince (30 FPS'te 33 ms) yüklemenin çoğu boş geçiyordu:
    /// yükleme ekranı açıkken aynı karede sıradaki dosyaya geçilir. Payı biten kare (false) çizime bırakılır.
    static bool KaredeBekle()
    {
        if (!YuklemeEkraniAcik) return false;   // giriş ekranında ve oyunda akıcılık önce gelir
        ulong kare = Engine.GetProcessFrames();
        if (kare != _payKare) { _payKare = kare; _payBasi = System.Environment.TickCount64; }
        if (System.Environment.TickCount64 - _payBasi >= OkumaPayiMs) return false;
        System.Threading.Thread.Sleep(1);
        return true;
    }

    /// Bir dosyayı arka planda okur; dosyalar birer birer okunur (bkz. OnYukle). Bellekteyse ya da okunamazsa null.
    public static async Task<Resource> ArkadaOku(string yol)
    {
        // Beklenen kare sahne ağacınındır: hiçbir düğümün silinmesi okumayı yarıda bırakamaz.
        var agac = (SceneTree)Engine.GetMainLoop();
        while (_okunuyor) await agac.ToSignal(agac, SceneTree.SignalName.ProcessFrame);
        // Önceki dosyanın bağımlılığı olarak bu arada yüklenmiş olabilir.
        if (ResourceLoader.HasCached(yol) || ResourceLoader.LoadThreadedRequest(yol) != Error.Ok) return null;
        _okunuyor = true;
        try
        {
            while (ResourceLoader.LoadThreadedGetStatus(yol) == ResourceLoader.ThreadLoadStatus.InProgress)
                if (!KaredeBekle()) await agac.ToSignal(agac, SceneTree.SignalName.ProcessFrame);
            return ResourceLoader.LoadThreadedGetStatus(yol) == ResourceLoader.ThreadLoadStatus.Loaded ? ResourceLoader.LoadThreadedGet(yol) : null;
        }
        finally { _okunuyor = false; }
    }

    void HaritalariSil()
    {
        foreach (var c in GetChildren())
            if (c.Name.ToString().StartsWith("Harita")) c.QueueFree();
        Cimen.Unut();
    }

    /// Haritaya ait model, doku ve malzeme önbellekleri. Karakter, silah ve binek önbellekleri kalır (her haritada var).
    async Task OnbellekleriBosalt()
    {
        Nature.Bosalt();
        JungleDekor.Bosalt();
        KaleSahnesi.Bosalt();
        Castle.Bosalt();
        Plateaus.Bosalt();
        Kumeler.Bosalt();
        Isaretler.Konanlar.Clear();
        MonsterView.Bosalt();
        NpcView.Bosalt();
        Stil.Bosalt();
        GraphicsQuality.SilinenleriUnut();
        // Godot kaynağı, C# sarmalayıcısı toplanınca serbest kalır; onun tuttuğu malzeme ve dokular da ancak sonraki turda.
        // Zincir uzun (düğüm → mesh → malzeme → doku): üç turda kalenin dokuları (yaklaşık 30 MB) bellekte kalıyordu.
        for (int tur = 0; tur < 6; tur++)
        {
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            await Kare();
        }
    }
}
