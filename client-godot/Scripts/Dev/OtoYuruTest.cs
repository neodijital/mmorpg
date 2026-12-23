// Otomatik yürüyüş denemesi (DevAutomation): --oto-test --tek-harita --oto-yuru (yerel sunucuyla)
// Görev takipçisindeki "Git" ile Aurelia bölümünün yedi görevini sırayla bitirir, sonra Tavşan Avı'nda canavar bölgesine
// yürüyüp canavarın seçildiğini dener; en son haritaya dokunarak yürüme ve "Dur".

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    async Task OtoYuruTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        await Wait(1);
        var takip = (QuestTracker)ui.Hud.FindChild("GorevTakip", true, false);
        string son = "";
        for (int g = 0; g < 8; g++)
        {
            await Wait(0.8);
            var q = QuestLogWindow.Current(client.Rewards, client.Me.Level, GameDB.MapAt(LocalPlayer.Instance.Position.X, LocalPlayer.Instance.Position.Z));
            if (q == null) { GD.Print("[OTO-TEST] açık görev yok"); break; }
            if (q.Id == son) throw new Exception("görev ilerlemedi: " + q.Id);
            son = q.Id;
            double t0 = Time.GetTicksMsec();
            takip.GitDugmesi.EmitSignal(BaseButton.SignalName.Pressed);
            for (int i = 0; i < 100 && OtoYuruyus.Instance.Aktif && OtoYuruyus.Instance.Yol.Count == 0; i++) await Wait(0.02);
            GD.Print($"[OTO-TEST] {q.Name}: yol {OtoYuruyus.Instance.Yol.Count} nokta, hesap {Time.GetTicksMsec() - t0:0} ms");
            await Wait(2.0);
            if (g < 2 || q.MonsterId != "") await Shot("yuruyor_" + q.Id);
            for (int i = 0; i < 700 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
            await Wait(1.5);
            GD.Print($"[OTO-TEST] {q.Name}: {(Time.GetTicksMsec() - t0) / 1000:0} sn, sv {client.Me.Level}, hedef {PlayerCombat.Instance.Target?.DisplayName}");
            if (q.MonsterId != "")
            {
                await Shot("canavar_secildi");
                if (PlayerCombat.Instance.Target?.TypeId != q.MonsterId) throw new Exception("canavar seçilmedi");
                break;
            }
        }
        var p = LocalPlayer.Instance.Position;
        OtoYuruyus.Instance.Git(new Vector2(p.X + 40, p.Z + 40));
        await Wait(1.5);
        ui.Hud.ToggleWorldMap();
        await Wait(0.5);
        await Shot("harita_yol");
        ui.Hud.ToggleWorldMap();
        OtoYuruyus.Instance.Birak();
        await Wait(0.3);
        var a = LocalPlayer.Instance.Position;
        await Wait(1);
        if (a.DistanceTo(LocalPlayer.Instance.Position) > 0.5f) throw new Exception("durmadı");
    }
}
