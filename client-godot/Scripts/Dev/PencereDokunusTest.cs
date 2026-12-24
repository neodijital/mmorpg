// Pencere dokunuş denemesi (DevAutomation): --oto-test --tek-harita --pencere-dokunus
// Görev penceresi açıkken "Günlük Görevler" listesindeki düğmeye basılır; parmak inikken sunucudan yeni görev durumu ve
// çanta gelmiş gibi yapılır. Düğme silinmemeli, parmak kalkınca işini yapmalı, bekleyen yenileme de ardından olmalı.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;

public partial class DevAutomation
{
    async Task PencereDokunusTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var q = ui.Hud.Quests;
        for (int tur = 0; tur < 2; tur++)
        {
            bool uzerinde = tur == 0;
            q.OpenMap();
            await Wait(0.5);
            var git = GitDugmesi(q) ?? throw new Exception("görev penceresinde Git düğmesi yok");
            bool basildi = false;
            git.Pressed += () => basildi = true;
            // İkinci turda parmak pencerenin dışında: yenileme beklememeli.
            var yer = uzerinde ? git.GetGlobalRect().GetCenter() : new Vector2(4, 4);
            yer *= (Vector2)DisplayServer.WindowGetSize() / GetViewport().GetVisibleRect().Size;   // Touch pencere pikseli ister
            Touch(0, yer, true);
            await Wait(0.1);
            q.Yenile();
            await Wait(0.2);
            bool duruyor = IsInstanceValid(git);
            Touch(0, yer, false);
            await Wait(0.3);
            if (duruyor != uzerinde) throw new Exception($"parmak {(uzerinde ? "üstündeyken düğme silindi" : "dışardayken pencere yenilenmedi")}");
            if (basildi != uzerinde) throw new Exception($"düğme {(basildi ? "kendiliğinden bastı" : "basılmadı")}");
            OtoYuruyus.Instance?.Birak();
            q.OpenMap();
            await Wait(0.3);
            var yeni = GitDugmesi(q);
            if (yeni == null || yeni == git) throw new Exception("bekleyen yenileme olmadı");
            q.Close();
        }
        GD.Print("[OTO-TEST] BAŞARILI: basılan düğme yenilemede kaybolmuyor");
        GetTree().Quit();
    }

    static Button GitDugmesi(Node n)
    {
        foreach (var c in n.FindChildren("*", "Button", true, false))
            if (c is Button { Text: "Git" } b && b.IsVisibleInTree() && !b.IsQueuedForDeletion()) return b;
        return null;
    }
}
