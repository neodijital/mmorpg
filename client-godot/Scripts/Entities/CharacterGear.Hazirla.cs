// Başka oyuncuların zırhı arka planda hazırlanır. Bir görünüşün (sınıf, ırk ve takılı parçalar) ilk giydirilmesi pahalıdır:
// modeller diskten okunur, örtülen üçgenler hesaplanır; hepsi bir karede yapılınca oyun o an donar. Burada dosyalar önce tek
// tek arka planda okunur, sonra aynı görünüş sahneye girmeyen bir karaktere ayrı iş parçacığında giydirilir (ekran kartına
// dokunan adımlar kare başına birkaç ms ile ana iş parçacığında, bkz. MeshVeri). Sonuçlar ortak önbelleklerde kalır; oyuncuya
// giydirmek ondan sonra 1-2 ms sürer. Hazır olana dek oyuncu bir önceki görünüşüyle durur.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    /// Hazırlık sürerken ana iş parçacığının bir karede ayırdığı süre (ms).
    const double HazirlikPayi = 4;

    /// Görünüş → hazır mı. Hazırlığı hata verirse de hazır sayılır (giydirme o zaman ana iş parçacığında hesaplar).
    static readonly Dictionary<string, bool> HazirGorunus = new();
    static readonly Queue<(string anahtar, CharacterClass sinif, Faction irk, List<EquippedItem> esyalar)> HazirlikSirasi = new();
    static bool _hazirlaniyor;

    (string anahtar, List<EquippedItem> esyalar)? _bekleyenGiyim;

    /// Geliştirici aracı: zırhı hâlâ hazırlanıyor mu.
    public bool GiyimBekliyor => _bekleyenGiyim != null;

    /// SetGear'ın başka oyuncular için olanı: görünüş hazırsa hemen, değilse hazır olunca giydirir (_Process).
    public void SetGearSirayla(IEnumerable<EquippedItem> items)
    {
        var esyalar = items?.Where(e => e != null && e.Slot != EquipSlot.EquipWeapon && !string.IsNullOrEmpty(e.ItemId))
            .Select(e => e.Clone()).ToList() ?? new List<EquippedItem>();
        string anahtar = Class + "|" + Race + "|" + string.Join(";", esyalar.OrderBy(e => (int)e.Slot).Select(e => (int)e.Slot + ":" + e.ItemId));
        // Yükleme ekranı açıkken takılma görünmez; ekran kapanınca herkes giyinik olsun.
        if (esyalar.Count == 0 || WorldBuilder.YuklemeEkraniAcik || HazirGorunus.GetValueOrDefault(anahtar))
        {
            _bekleyenGiyim = null;
            SetGear(esyalar);
            return;
        }
        _bekleyenGiyim = (anahtar, esyalar);
        if (!HazirGorunus.TryAdd(anahtar, false)) return;   // aynı görünüş zaten sırada
        HazirlikSirasi.Enqueue((anahtar, Class, Race, esyalar));
        if (!_hazirlaniyor) _ = SirayiHazirla();
    }

    void BekleyenGiyim()
    {
        if (_bekleyenGiyim is not { } b || !HazirGorunus.GetValueOrDefault(b.anahtar)) return;
        _bekleyenGiyim = null;
        SetGear(b.esyalar);
    }

    /// Sıradaki görünüşleri birer birer hazırlar (ana iş parçacığında, kareler arasında).
    static async Task SirayiHazirla()
    {
        _hazirlaniyor = true;
        var agac = (SceneTree)Engine.GetMainLoop();
        try
        {
            while (HazirlikSirasi.TryDequeue(out var g))
            {
                try
                {
                    foreach (var yol in GorunusDosyalari(g.sinif, g.irk, g.esyalar))
                        if (!SceneCache.ContainsKey(yol) && await WorldBuilder.ArkadaOku(yol) is PackedScene s) SceneCache[yol] = s;
                    var is_ = MeshVeri.Arkada(() => GorunusHazirla(g.sinif, g.irk, g.esyalar));
                    while (!is_.IsCompleted)
                    {
                        MeshVeri.Pompa(HazirlikPayi);
                        await agac.ToSignal(agac, SceneTree.SignalName.ProcessFrame);
                    }
                    await is_;
                }
                catch (System.Exception e) { GD.PushWarning($"giyim hazırlanamadı ({g.anahtar}): {e.Message}"); }
                HazirGorunus[g.anahtar] = true;
            }
        }
        finally { _hazirlaniyor = false; }
    }

    /// Görünüşün model dosyaları (LoadGear ve OduncTak'ın bakacakları).
    static List<string> GorunusDosyalari(CharacterClass sinif, Faction irk, List<EquippedItem> esyalar)
    {
        string sonek = "_" + ClassFile(sinif), irkEki = "_" + RaceFile(irk);
        string Bul(string kok)
        {
            foreach (var ad in new[] { kok + sonek + irkEki, kok + sonek, kok + irkEki, kok })
                foreach (var uzanti in Extensions)
                    if (ResourceLoader.Exists(ad + uzanti)) return ad + uzanti;
            return null;
        }
        var yollar = new List<string>();
        foreach (var e in esyalar)
        {
            string model = GameDB.Item(e.ItemId)?.Model;
            if (string.IsNullOrEmpty(model)) continue;
            int ek = model.IndexOf('_');
            var yol = Bul(GearDir + model) ?? (ek > 0 ? Bul(GearDir + "zirh" + model[ek..]) : null);
            if (yol != null && !yollar.Contains(yol)) yollar.Add(yol);
        }
        return yollar;
    }

    /// Ayrı iş parçacığında: sahneye girmeyen bir karaktere giydirir ve atar; geriye ortak önbellekler kalır.
    static void GorunusHazirla(CharacterClass sinif, Faction irk, List<EquippedItem> esyalar)
    {
        var sahne = LoadFirst(ModelDir + ClassFile(sinif) + "_" + RaceFile(irk)) ?? LoadFirst(ModelDir + ClassFile(sinif));
        if (sahne == null) return;
        var v = new CharacterView { Class = sinif, Race = irk, Model = MeshVeri.Kopya(sahne) };
        v.AddChild(v.Model);
        MeshVeri.Basla();
        try
        {
            IncEldiven.Uygula(v.Model);
            Stil.Uygula(v.Model, Stil.Tur.Karakter);
            v.InitGear();
            v.SetGear(esyalar);
        }
        finally
        {
            MeshVeri.Bitir();
            MeshVeri.AnaIs(() => { v.Free(); return 0; });
        }
    }
}
