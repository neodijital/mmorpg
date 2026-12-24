// Atılma denemesi (DevAutomation): --headless -- --oto-test --atilma --isim=Yavuz --sinif=2 (yerel sunucuyla, ~20 sn)
//   GM karakteri hareket skill'ini gerçek sunucuda kullanır; görünen gövdenin kare kare yolu ölçülür: bir karede atlamamalı,
//   sonunda karakterin gerçek yerine oturmalı (CharacterView.Atilma.cs).

using System.Threading.Tasks;
using Godot;

public partial class DevAutomation
{
    async Task AtilmaTest()
    {
        var client = NetworkManager.Instance.Client;
        var ben = LocalPlayer.Instance;
        int hata = 0;
        await Wait(3);
        foreach (var kod in new[] { "geri_sicrama", "isinlanma" })
        {
            var sk = GameDB.Skill(kod);
            if (sk == null || sk.Class != client.World.Character.Class) continue;
            for (int tur = 0; tur < 2; tur++)
            {
                var bas = ben.Position;
                var once = ben.View.GlobalPosition;
                float enCok = 0f, yer = 0f;
                int kayan = 0;
                client.UseSkill(kod, 0);
                ben.View.PlaySkill(kod);
                for (int i = 0; i < 90; i++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                    var p = ben.View.GlobalPosition;
                    float adim = new Vector2(p.X - once.X, p.Z - once.Z).Length();
                    enCok = Mathf.Max(enCok, adim);
                    if (adim > 0.02f) kayan++;
                    once = p;
                }
                yer = new Vector2(ben.Position.X - bas.X, ben.Position.Z - bas.Z).Length();
                float kalan = new Vector2(once.X - ben.Position.X, once.Z - ben.Position.Z).Length();
                bool kaymali = kod != "isinlanma";
                bool iyi = yer > 1f && kalan < 0.05f && (kaymali ? enCok < yer * 0.35f && kayan >= 5 : enCok > yer * 0.8f);
                if (!iyi) hata++;
                GD.Print($"[OTO-TEST] {(iyi ? "tamam" : "HATA")}: {kod} {yer:0.0} m, bir karede en çok {enCok:0.00} m, {kayan} kare kaydı, sonda fark {kalan:0.00} m");
                await Wait(sk.CooldownMs / 1000.0 + 0.5);
            }
        }
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : "[OTO-TEST] HATA: atılma");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }
}
