// Zırh giydirmenin ana iş parçacığında tuttuğu süre: --oto-test --giyim-suresi (sunucusuz, başsız da çalışır).
//   --kalabalik [--sirayla]: kırk karışık görünüş art arda ekrana girer (ilk giydirme hemen ya da arka planda hazırlanarak).
//   Her sınıf ve ırkın her tam seti için üç sayı: modellerin diskten yüklenmesi, ilk giydirme (örtülen üçgenler o an
//   hesaplanır) ve aynı setin ikinci oyuncuya giydirilmesi (hesap önbellekte).

using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    /// PvP'deki ırk tonu, sonradan eşya giyince gövdeden kaybolmuyor.
    async Task TonKaliyor()
    {
        var v = new CharacterView();
        GetTree().Root.AddChild(v);
        v.Setup(CharacterClass.ClassWarrior, Faction.First);
        static List<EquippedItem> Giy(params (EquipSlot yuva, string kod)[] e) => e.Select(x => new EquippedItem { Slot = x.yuva, ItemId = x.kod }).ToList();
        v.SetGear(Giy((EquipSlot.EquipGloves, "eldiven_altin")));
        await Wait(1.5);
        Stil.Ton(v.Model, Colors.Red, 0.12f);
        List<MeshInstance3D> Tonlu() => v.Model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()
            .Where(m => m.Mesh != null && m.Mesh.GetSurfaceCount() > 0 && m.GetActiveMaterial(0) is ShaderMaterial sm && sm.GetShaderParameter("ton_guc").AsSingle() > 0.1f).ToList();
        var once = Tonlu();
        v.SetGear(Giy((EquipSlot.EquipGloves, "eldiven_altin"), (EquipSlot.EquipBoots, "cizme_altin")));
        await Wait(1.5);
        var sonra = Tonlu();
        var kayip = once.Where(m => IsInstanceValid(m) && m.IsInsideTree() && !sonra.Contains(m)).ToList();
        GD.Print($"[OTO-TEST] ırk tonu: önce {once.Count}, sonra {sonra.Count} parça");
        if (once.Count == 0 || kayip.Count > 0) throw new System.Exception("giyinince ırk tonu kayboldu: " + string.Join(", ", kayip.Select(m => m.Name)));
        v.Free();
    }

    async Task GiyimSuresiTest()
    {
        await Wait(0.5);
        var siniflar = new (CharacterClass sinif, string setler)[]
        {
            (CharacterClass.ClassWarrior, "kara_plaka,altin,mithril,valor,titan,dragonlord"),
            (CharacterClass.ClassRogue, "cevik_plaka,altin,mithril,valor,titan,dragonlord"),
            (CharacterClass.ClassMage, "buyucu_deri,altin,mithril,valor,titan,dragonlord"),
            (CharacterClass.ClassPriest, "saglikci_pullu,altin,mithril,valor,titan,dragonlord"),
        };
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--kalabalik") >= 0)
        {
            var veri = new GameData();
            foreach (var (_, setler) in siniflar)
                foreach (var set in setler.Split(','))
                    foreach (var tur in new[] { "zirh_", "kask_", "eldiven_", "cizme_" })
                        if (veri.Items.All(e => e.Id != tur + set)) veri.Items.Add(new ItemDef { Id = tur + set, Model = tur + set });
            GameDB.Onizleme = veri;
            await KalabalikGiyim(siniflar, System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--sirayla") >= 0);
            await TonKaliyor();
            GD.Print("[OTO-TEST] BAŞARILI");
            GetTree().Quit();
            return;
        }
        var yuvalar = new[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") };
        var ilkler = new List<double>();
        var kurmalar = new List<double>();
        var yuklemeler = new List<double>();
        foreach (var (sinif, setler) in siniflar)
            foreach (var irk in new[] { Faction.First, Faction.Second })
                foreach (var set in setler.Split(','))
                {
                    double yukle = 0, ilk = 0, ikinci = 0, kur = 0;
                    for (int tur = 0; tur < 2; tur++)
                    {
                        var v = new CharacterView();
                        GetTree().Root.AddChild(v);
                        var sw = Stopwatch.StartNew();
                        v.Setup(sinif, irk);
                        kur = sw.Elapsed.TotalMilliseconds;
                        sw.Restart();
                        foreach (var y in yuvalar) v.LoadGear(y.Item2 + set);
                        if (tur == 0) yukle = sw.Elapsed.TotalMilliseconds;
                        sw.Restart();
                        v.DevGiydir(yuvalar.Select(y => (y.Item1, y.Item2 + set)).ToArray());
                        if (tur == 0) ilk = sw.Elapsed.TotalMilliseconds; else ikinci = sw.Elapsed.TotalMilliseconds;
                        v.QueueFree();
                        await Wait(0.05);
                    }
                    kurmalar.Add(kur);
                    yuklemeler.Add(yukle);
                    ilkler.Add(ilk);
                    GD.Print($"[OTO-TEST] giyim {sinif} {irk} {set}: yükleme {yukle:F0} ms, ilk {ilk:F0} ms, ikinci {ikinci:F1} ms, gövde {kur:F1} ms");
                }
        GD.Print($"[OTO-TEST] BAŞARILI: giydirme ilk ort. {ilkler.Average():F0} ms, en çok {ilkler.Max():F0} ms; gövde kurma ort. {kurmalar.Average():F1} ms; yükleme ort. {yuklemeler.Average():F0} ms, en çok {yuklemeler.Max():F0} ms");
        GetTree().Quit();
    }

    /// Kırk karışık görünüş art arda ekrana girer: en uzun kareler ve hepsinin giyinmesine kadar geçen süre.
    /// sirayla: oyundaki gibi arka planda hazırlanır (SetGearSirayla); değilse hemen giydirilir.
    async Task KalabalikGiyim((CharacterClass sinif, string setler)[] siniflar, bool sirayla)
    {
        var rng = new System.Random(1);
        var kareler = new List<double>();
        var gorunusler = new List<CharacterView>();
        var sw = Stopwatch.StartNew();
        double son = 0;
        void Kare() { double t = sw.Elapsed.TotalMilliseconds; kareler.Add(t - son); son = t; }
        var yuvalar = new (EquipSlot slot, string tur)[] { (EquipSlot.EquipArmor, "zirh_"), (EquipSlot.EquipHelmet, "kask_"), (EquipSlot.EquipGloves, "eldiven_"), (EquipSlot.EquipBoots, "cizme_") };
        for (int i = 0; i < 40 || gorunusler.Any(v => v.GiyimBekliyor); i++)
        {
            if (i < 40)
            {
                var v = new CharacterView { Position = new Vector3(i % 8 * 1.5f, 400, i / 8 * 1.5f) };
                GetTree().Root.AddChild(v);
                var ks = Stopwatch.StartNew();
                v.Setup(siniflar[i % 4].sinif, i % 8 < 4 ? Faction.First : Faction.Second);
                if (i < 16) GD.Print($"[OTO-TEST] gövde {v.Class} {v.Race}: {ks.Elapsed.TotalMilliseconds:F0} ms");
                var setler = siniflar[i % 4].setler.Split(',');
                var esyalar = yuvalar.Select(y => new EquippedItem { Slot = y.slot, ItemId = y.tur + setler[rng.Next(setler.Length)] }).ToList();
                if (sirayla) v.SetGearSirayla(esyalar); else v.SetGear(esyalar);
                gorunusler.Add(v);
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Kare();
        }
        kareler.Sort();
        kareler.Reverse();
        GD.Print($"[OTO-TEST] kalabalık {(sirayla ? "arka planda" : "hemen")}: {sw.Elapsed.TotalSeconds:F1} sn, en uzun kareler {string.Join(" ", kareler.Take(5).Select(k => k.ToString("F0")))} ms, " +
                 $"50 ms üstü {kareler.Count(k => k > 50)} kare");
        foreach (var v in gorunusler) v.QueueFree();
        await Wait(0.3);
    }
}
