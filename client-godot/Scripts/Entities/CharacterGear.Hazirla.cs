// Başka oyuncuların zırhı arka planda hazırlanır. Bir görünüşün (sınıf, ırk ve takılı parçalar) ilk giydirilmesi pahalıdır:
// modeller diskten okunur, dokular ekran kartına gider, örtülen üçgenler hesaplanır; ana iş parçacığında yapılınca oyun o an
// donar. Burada aynı görünüş önce sahneye girmeyen bir karaktere ayrı iş parçacığında giydirilir, sonuçlar ortak önbelleklerde
// kalır; oyuncuya giydirmek ondan sonra 1-2 ms sürer. Hazır olana dek oyuncu bir önceki görünüşüyle durur.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class CharacterView
{
    /// Görünüş → hazır mı. Hazırlığı hata verirse de hazır sayılır (giydirme o zaman ana iş parçacığında hesaplar).
    static readonly ConcurrentDictionary<string, bool> HazirGorunus = new();
    /// Hazırlıklar sırayla yürür: kalabalık bir anda çekirdeklerin hepsini tutmasın.
    static Task _hazirlik = Task.CompletedTask;

    (string anahtar, List<EquippedItem> esyalar)? _bekleyenGiyim;

    /// Geliştirici aracı: zırhı hâlâ hazırlanıyor mu.
    public bool GiyimBekliyor => _bekleyenGiyim != null;

    /// SetGear'ın başka oyuncular için olanı: görünüş hazırsa hemen, değilse hazır olunca giydirir (_Process).
    public void SetGearSirayla(IEnumerable<EquippedItem> items)
    {
        var esyalar = items?.Where(e => e != null && e.Slot != EquipSlot.EquipWeapon && !string.IsNullOrEmpty(e.ItemId))
            .Select(e => e.Clone()).ToList() ?? new List<EquippedItem>();
        string anahtar = Class + "|" + Race + "|" + string.Join(";", esyalar.OrderBy(e => (int)e.Slot).Select(e => (int)e.Slot + ":" + e.ItemId));
        if (esyalar.Count == 0 || HazirGorunus.GetValueOrDefault(anahtar))
        {
            _bekleyenGiyim = null;
            SetGear(esyalar);
            return;
        }
        _bekleyenGiyim = (anahtar, esyalar);
        if (!HazirGorunus.TryAdd(anahtar, false)) return;   // aynı görünüş zaten hazırlanıyor
        var (sinif, irk) = (Class, Race);
        _hazirlik = _hazirlik.ContinueWith(_ =>
        {
            try { GorunusHazirla(sinif, irk, esyalar); }
            catch (System.Exception e) { GD.PushWarning($"giyim hazırlanamadı ({anahtar}): {e.Message}"); }
            HazirGorunus[anahtar] = true;
        }, TaskScheduler.Default);
    }

    void BekleyenGiyim()
    {
        if (_bekleyenGiyim is not { } b || !HazirGorunus.GetValueOrDefault(b.anahtar)) return;
        _bekleyenGiyim = null;
        SetGear(b.esyalar);
    }

    /// Ayrı iş parçacığında: sahneye girmeyen bir karaktere giydirir ve atar; geriye ortak önbellekler kalır.
    static void GorunusHazirla(CharacterClass sinif, Faction irk, List<EquippedItem> esyalar)
    {
        var sahne = LoadFirst(ModelDir + ClassFile(sinif) + "_" + RaceFile(irk)) ?? LoadFirst(ModelDir + ClassFile(sinif));
        if (sahne == null) return;
        var v = new CharacterView { Class = sinif, Race = irk, Model = sahne.Instantiate<Node3D>() };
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
            v.Free();
        }
    }
}
