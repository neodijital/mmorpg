// Canavar yürüyüş denemesi (DevAutomation): --oto-test --canavar-yuruyus (sunucusuz, --headless --fixed-fps 30 ile çalışır)
//   Bütün canavarlar yerinde yürütülür. Klip gövdeyi ileri taşıyorsa döngü başa sarınca model geri sıçrar:
//   gövdenin (kemiklerin ortalaması) bir karede yaptığı en büyük yatay adım boyuna oranlanır, %8'i geçen hatadır.

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task CanavarYuruyusTest()
    {
        await Wait(0.5);
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new System.Exception("önbellekte oyun verisi yok");
        var sahne = new Node3D { Name = "Vitrin" };
        GetTree().Root.AddChild(sahne);
        var hepsi = new List<(string id, MonsterView v, Skeleton3D sk)>();
        foreach (var d in GameDB.Onizleme.Monsters)
        {
            var v = new MonsterView { Name = "Yaratik", DemoWalk = true, Position = new Vector3(hepsi.Count * 20, 400, 0) };
            sahne.AddChild(v);
            v.Setup(d);
            var iskelet = v.FindChildren("*", "Skeleton3D", true, false);
            if (!v.Animasyonlu || iskelet.Count == 0) { GD.Print($"[OTO-TEST] atlandı (animasyonsuz): {d.Id}"); continue; }
            hepsi.Add((d.Id, v, (Skeleton3D)iskelet[0]));
        }
        Vector3 Orta(Skeleton3D sk)
        {
            var t = Vector3.Zero;
            for (int i = 0; i < sk.GetBoneCount(); i++) t += sk.GetBoneGlobalPose(i).Origin;
            return (sk.GlobalTransform * (t / sk.GetBoneCount())) with { Y = 0 };
        }
        var once = new Vector3[hepsi.Count];
        var adim = new float[hepsi.Count];
        for (int kare = 0; kare < 240; kare++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            for (int i = 0; i < hepsi.Count; i++)
            {
                var p = Orta(hepsi[i].sk);
                if (kare > 30) adim[i] = Mathf.Max(adim[i], (p - once[i]).Length());   // ilk saniye beklemeden yürüyüşe geçiş
                once[i] = p;
            }
        }
        int hata = 0;
        for (int i = 0; i < hepsi.Count; i++)
        {
            float oran = adim[i] / hepsi[i].v.Height;
            if (oran <= 0.08f) continue;
            hata++;
            GD.Print($"[OTO-TEST] HATA: {hepsi[i].id} bir karede {adim[i]:0.00} m sıçrıyor (boyunun %{oran * 100:0}'i)");
        }
        GD.Print($"[OTO-TEST] {hepsi.Count} animasyonlu canavar, {hata} sıçrayan");
        if (hata > 0) throw new System.Exception($"{hata} canavar yürürken geri sıçrıyor");
    }
}
