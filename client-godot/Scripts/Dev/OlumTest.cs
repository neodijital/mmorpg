// Canavar ölüm denemesi (DevAutomation): --oto-test --olum (sunucusuz, --headless --fixed-fps 30 ile çalışır)
//   Her canavar iki kez öldürülür: biri düz, öbürü üstünde yavaşlatma varken. İkincisinin etkisi ceset yerdeyken biter
//   (sunucu görünüşü yeniden yollar): model baştan kurulup ayağa kalkmamalı. Yatmış sayılması için
//   ya en yüksek kemiği ayaktaki boyunun %88'inden alçakta ya da gövdesi 60 dereceden çok devrilmiş olmalı
//   (örümcek, akrep, semender gibi alçak yaratıklar sırtüstü döner, boyları azalmaz).

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task OlumTest()
    {
        await Wait(0.5);
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new System.Exception("önbellekte oyun verisi yok");
        var sahne = new Node3D { Name = "Vitrin" };
        GetTree().Root.AddChild(sahne);
        var hepsi = new List<(EntityInfo bilgi, RemoteEntity e, bool etkili)>();
        uint no = 1;
        foreach (var d in GameDB.Onizleme.Monsters)
            foreach (bool etkili in new[] { false, true })
            {
                var bilgi = new EntityInfo
                {
                    EntityId = no, Kind = (int)EntityKind.Monster, TypeId = d.Id, Name = d.Id, Hp = 10, MaxHp = 10,
                    Position = new Vec2 { X = no * 20, Z = 0 },
                };
                no++;
                if (etkili) bilgi.Effects.Add("yavas");
                var e = new RemoteEntity();
                sahne.AddChild(e);
                e.Init(bilgi, Faction.None, 0);
                hepsi.Add((bilgi, e, etkili));
            }

        // En yüksek kemiğin yerden yüksekliği (iskelet yeniden kurulabilir: her seferinde aranır).
        float Tepe(RemoteEntity e)
        {
            float enYuksek = float.NaN;
            foreach (var n in e.FindChildren("*", "Skeleton3D", true, false))
            {
                if (n is not Skeleton3D sk || sk.IsQueuedForDeletion()) continue;
                for (int i = 0; i < sk.GetBoneCount(); i++)
                {
                    float y = (sk.GlobalTransform * sk.GetBoneGlobalPose(i).Origin).Y - e.GlobalPosition.Y;
                    if (float.IsNaN(enYuksek) || y > enYuksek) enYuksek = y;
                }
            }
            return enYuksek;
        }

        // Kök kemiğin duruşu: devrilme açısı buradan.
        Quaternion Kok(RemoteEntity e)
        {
            foreach (var n in e.FindChildren("*", "Skeleton3D", true, false))
                if (n is Skeleton3D sk && !sk.IsQueuedForDeletion())
                    return (sk.GlobalTransform.Basis * sk.GetBoneGlobalPose(0).Basis).Orthonormalized().GetRotationQuaternion();
            return Quaternion.Identity;
        }

        await Wait(1);
        var kok = new Quaternion[hepsi.Count];
        var ayakta = new float[hepsi.Count];
        for (int i = 0; i < hepsi.Count; i++) { ayakta[i] = Tepe(hepsi[i].e); kok[i] = Kok(hepsi[i].e); hepsi[i].e.SetHp(0, 10, true); }
        await Wait(1);
        foreach (var (bilgi, e, etkili) in hepsi)
        {
            if (!etkili) continue;
            bilgi.Effects.Clear();
            bilgi.Hp = 0;
            bilgi.Dead = true;
            e.Init(bilgi, Faction.None, 0);
        }
        await Wait(1.8);   // sunucu cesedi ölümden 3 sn sonra kaldırır
        int hata = 0;
        for (int i = 0; i < hepsi.Count; i++)
        {
            float oran = Tepe(hepsi[i].e) / ayakta[i];
            float aci = Mathf.RadToDeg(kok[i].AngleTo(Kok(hepsi[i].e)));
            bool kotu = !(oran < 0.88f || aci > 60f);
            if (kotu) hata++;
            GD.Print($"[OTO-TEST] {(kotu ? "HATA" : "tamam")}: {hepsi[i].bilgi.TypeId}{(hepsi[i].etkili ? " (etki cesette bitti)" : "")} boy %{oran * 100:0}, devrilme {aci:0}°");
        }
        GD.Print($"[OTO-TEST] {hepsi.Count} ölüm, {hata} ayakta kalan");
        if (hata > 0) throw new System.Exception($"{hata} canavar ölünce yere yatmadı");
    }
}
