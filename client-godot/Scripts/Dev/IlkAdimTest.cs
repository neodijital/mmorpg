// İlk dakikalar denemesi (DevAutomation): --oto-test --tek-harita --ilk-adim (yerel sunucuyla, yeni karakter).
// İpuçları sırayla çıkıyor ve yapılınca kayboluyor mu, seviye/görev duyuruları, puan önerisi, "Topla", sesler.
// --isim=Yavuz (GM) ile: çantaya verilen daha iyi eşyada "Tak" önerisi, can azalma uyarısı, Ayarlar ve Menü görüntüsü.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task IlkAdimTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        var hud = ui.Hud;
        GD.Print($"[OTO-TEST] ses çeşidi {Ses.Instance.CesitSayisi}, ortam {Ses.Instance.OrtamAdi}, müzik {Ses.Instance.MuzikAdi}");
        if (_myName == "Yavuz") { await OneriTest(ui, client); return; }

        async Task Ipucu(string ad, double sure = 12)
        {
            for (int i = 0; i < sure * 10 && hud.Ipuclari.Gorunen != ad; i++) { await Wait(0.1); hud.Konusma.Ilerlet(); }   // konuşma varken ipucu bekler
            if (hud.Ipuclari.Gorunen != ad) throw new Exception($"ipucu çıkmadı: {ad} (görünen: {hud.Ipuclari.Gorunen})");
            await Wait(0.4);
            await Shot("ipucu_" + ad);
        }

        await Ipucu("yuru");
        hud.Joystick.Begin(0, new Vector2(400, 800));
        hud.Joystick.Move(new Vector2(400, 700));
        for (int i = 0; i < 80 && hud.Ipuclari.Gorunen == "yuru"; i++) await Wait(0.1);
        hud.Joystick.Reset();
        await Ipucu("kamera");
        for (int i = 0; i < 10; i++) { CameraRig.Instance.Orbit(5); await Wait(0.05); }
        await Ipucu("git");

        // Üç görev: "Git" ile; ilk seviye atlamada duyuru ve puan önerisi.
        bool seviye = false, gorev = false;
        for (int g = 0; g < 4 && !(seviye && hud.Oneri.Anahtar == "puan"); g++)
        {
            for (int i = 0; i < 30 && hud.GorevGit == null; i++) await Wait(0.1);
            hud.GorevGit.EmitSignal(BaseButton.SignalName.Pressed);
            for (int i = 0; i < 600; i++)
            {
                await Wait(0.1);
                string d = hud.Kutlama.Gorunen;
                if (!gorev && d.StartsWith("Görev tamam")) { gorev = true; await Wait(0.5); await Shot("duyuru_gorev"); }
                if (!seviye && d.StartsWith("SEVİYE")) { seviye = true; await Wait(0.5); await Shot("duyuru_seviye"); }
                if (!OtoYuruyus.Instance.Aktif && i > 20 && d == "") break;
            }
            await Wait(0.8);
            if (g == 0)
            {
                // İlk görev Kâhya'da biter: ödül penceresi kendiliğinden açılmalı.
                for (int i = 0; i < 100 && !hud.Kahya.Visible; i++) { await Wait(0.1); hud.Konusma.Ilerlet(); }   // önce Kâhya'nın sözleri geçilir
                if (!hud.Kahya.Visible) throw new Exception("Kâhya'nın ödül penceresi açılmadı");
                await Wait(0.3);
                await Shot("ilk_odul");
                client.ClaimLoginReward();
                for (int i = 0; i < 50 && !client.Rewards.LoginClaimed; i++) await Wait(0.1);
                hud.CloseWindows();
            }
        }
        if (!seviye || !gorev) throw new Exception($"duyuru görülmedi: görev {gorev}, seviye {seviye}");
        if (hud.Oneri.Anahtar != "puan") throw new Exception("puan önerisi çıkmadı");
        await Shot("oneri_puan");
        hud.Oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(0.5);
        if (!hud.Stats.Visible) throw new Exception("Dağıt, Karakter penceresini açmadı");
        hud.Stats.Close();

        // Tavşana git, ipuçlarıyla dövüş.
        OtoYuruyus.Instance.CanavaraGit("cayir_tavsani", 0, "deneme");
        for (int i = 0; i < 1200 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
        await Ipucu("saldir");
        GD.Print($"[OTO-TEST] ortam {Ses.Instance.OrtamAdi}, müzik {Ses.Instance.MuzikAdi}");
        PlayerCombat.Instance.AttackButton();
        bool skill = false, sandik = false;
        for (int i = 0; i < 900 && !sandik; i++)
        {
            await Wait(0.1);
            var ip = hud.Ipuclari.Gorunen;
            if (ip == "skill" && !skill) { skill = true; await Wait(0.3); await Shot("ipucu_skill"); }
            if (ip == "sandik") sandik = true;
            else if (!PlayerCombat.Instance.Attacking && !hud.ToplaDugmesi.Visible && i % 10 == 0) PlayerCombat.Instance.AttackButton();
        }
        if (!sandik) throw new Exception("sandık ipucu çıkmadı");
        await Wait(0.4);
        await Shot("ipucu_sandik");
        long gold = client.Me.Gold;
        int esya = client.Inventory.Items.Count;
        hud.ToplaDugmesi.EmitSignal(BaseButton.SignalName.Pressed);
        for (int i = 0; i < 120 && client.Me.Gold == gold && client.Inventory.Items.Count == esya; i++) await Wait(0.1);
        if (client.Me.Gold == gold && client.Inventory.Items.Count == esya) throw new Exception("Topla hiçbir şey almadı");
        await Wait(0.3);
        if (hud.Chest.Visible) throw new Exception("Topla sandık penceresini açık bıraktı");
        await Shot("toplandi");
        if (!skill) await Ipucu("skill");   // tavşan ilk vuruşta öldüyse bir sonrakinde
        PlayerCombat.Instance.AttackButton();
        for (int i = 0; i < 200 && hud.Ipuclari.Gorunen == "skill"; i++)
        {
            await Wait(0.1);
            if (!PlayerCombat.Instance.Attacking && i % 10 == 9) PlayerCombat.Instance.AttackButton();
            if (i % 15 == 0) PlayerCombat.Instance.UseSkill(GameDB.SkillsOf(client.World.Character.Class)[0]);
        }
        if (hud.Ipuclari.Gorunen == "skill") throw new Exception("skill kullanınca ipucu kapanmadı");
        GD.Print($"[OTO-TEST] Gold {gold} → {client.Me.Gold}, çalınan ses {Ses.Calinan}, sonuncu {Ses.SonSes}");
    }

    async Task OneriTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        // Silah dışında, sınıfına uyan ve takılıdan iyi bir eşya bul, GM komutuyla al.
        var sinif = client.World.Character.Class;
        ItemDef iyi = null;
        foreach (var it in client.Data.Items)
            if (it.EquipSlot == EquipSlot.EquipArmor && it.Level <= client.Me.Level && (it.Classes.Count == 0 || it.Classes.Contains(sinif)) &&
                (iyi == null || it.Armor > iyi.Armor)) iyi = it;
        GD.Print($"[OTO-TEST] verilecek: {iyi?.Id}");
        client.SendChat(ChatChannel.ChatLocal, $"/ver {iyi.Id} 1");
        for (int i = 0; i < 60 && !hud.Oneri.Anahtar.StartsWith("esya:"); i++) await Wait(0.1);
        if (!hud.Oneri.Anahtar.StartsWith("esya:")) throw new Exception("eşya önerisi çıkmadı: " + hud.Oneri.Anahtar);
        await Wait(0.3);
        await Shot("oneri_esya");
        hud.Oneri.Dugme.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(1.5);
        bool takili = false;
        foreach (var e in client.Inventory.Equipped) takili |= e.Slot == EquipSlot.EquipArmor;
        GD.Print($"[OTO-TEST] takılı {takili}, öneri şimdi '{hud.Oneri.Anahtar}'");
        if (!takili) throw new Exception("Tak çalışmadı");

        hud.Kutlama.Tehlike(true);
        ui.Toast("Birinci bildirim");
        ui.Toast("Bu ikinci ve daha uzun bir bildirim, alt alta durmalı");
        await Wait(0.8);
        await Shot("can_azaldi");
        hud.Kutlama.Tehlike(false);
        hud.OpenSettings();
        await Wait(0.4);
        await Shot("ayarlar");
        hud.CloseSettings();
        hud.ToggleMenu();
        await Wait(0.4);
        await Shot("menu");
    }
}
