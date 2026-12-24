// Combo denemesi (DevAutomation): --headless -- --oto-test --kombo --isim=Yavuz --sinif=1 (yerel sunucuyla, ~40 sn)
//   GM Savaşçı hedefsiz skill'leri art arda basar (her karede, seri basan oyuncu gibi). Önce yalnız tuşla: iki skill arası
//   animasyon kilidinden (1 sn) kısa olmamalı. Sonra her skill'den sonra joystick'e kısa dokunuşla (0,1 sn): ~0,3 sn'ye inmeli.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KomboTest()
    {
        var client = NetworkManager.Instance.Client;
        var ben = LocalPlayer.Instance;
        var pc = PlayerCombat.Instance;
        var sira = new[] { "savas_narasi", "yarma", "kalkan_durusu", "demir_irade" };
        int hata = 0, kombo = 0;
        var anlar = new List<double>();
        void Oldu(SkillUsed s) { if (s.Combo) kombo++; else anlar.Add(CharacterView.Saat); }
        client.OnSkillUsed += Oldu;
        await Wait(3);
        foreach (bool adimli in new[] { false, true })
        {
            anlar.Clear();
            kombo = 0;
            double bitis = CharacterView.Saat + 10;
            while (anlar.Count < sira.Length && CharacterView.Saat < bitis)
            {
                double gecen = anlar.Count > 0 ? CharacterView.Saat - anlar[^1] : 99;
                // Skill'den 0,12 sn sonra 0,1 sn'lik joystick dokunuşu (bir ileri bir geri).
                ben.MoveInput = adimli && gecen is > 0.12 and < 0.22 ? new Vector2(0, anlar.Count % 2 == 0 ? 1 : -1) : Vector2.Zero;
                pc.UseSkill(GameDB.Skill(sira[anlar.Count]));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            ben.MoveInput = Vector2.Zero;
            var ara = anlar.Zip(anlar.Skip(1), (a, b) => b - a).ToList();
            bool iyi = anlar.Count == sira.Length && (adimli
                ? kombo == sira.Length - 1 && ara.All(a => a is > 0.25 and < 0.5)
                : kombo == 0 && ara.All(a => a is > 0.9 and < 1.25));
            if (!iyi) hata++;
            GD.Print($"[OTO-TEST] {(iyi ? "tamam" : "HATA")}: {(adimli ? "adımlı" : "yalnız tuş")}: {anlar.Count} skill, aralar {string.Join(" ", ara.Select(a => a.ToString("0.00")))} sn, {kombo} combo");
            if (!adimli) await Wait(sira.Max(k => GameDB.Skill(k).CooldownMs) / 1000.0 + 0.5);
        }
        client.OnSkillUsed -= Oldu;
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : "[OTO-TEST] HATA: combo");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }
}
