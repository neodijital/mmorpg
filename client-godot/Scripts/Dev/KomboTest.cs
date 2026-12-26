// Combo denemesi (DevAutomation): --headless -- --oto-test --kombo --isim=Yavuz --sinif=1 (yerel sunucuyla, ~40 sn)
//   GM Savaşçı hedefsiz skill'leri art arda basar (her karede, seri basan oyuncu gibi). Önce yalnız tuşla: iki skill arası
//   animasyon kilidinden (1 sn) kısa olmamalı. Sonra her skill'den sonra joystick'e kısa dokunuşla (0,1 sn): ~0,3 sn'ye inmeli.
//   --sinif=2: Okçu (OkcuKombo). Tavşana gider; her okta tuşa BİR kez basar. Adım bitmeden, bitince ve kilidin sonunda basılan
//   ok kaybolmamalı, uyarı çıkmamalı. Tavşan ölmesin diye sunucuyu canı yüksek tavşanlı bir veri kopyasıyla aç (data_dir).
//   --sinif=3: Büyücü, aynı deneme Ateş Topu ile (veri kopyasında mp_yuzde da düşük olsun, mana yetmez); ayrıca hiç durmadan koşarken basılan büyü atılmamalı. --sinif=4: Sağlıkçı, Kutsal Işık ile.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KomboTest()
    {
        var client = NetworkManager.Instance.Client;
        var ben = LocalPlayer.Instance;
        var pc = PlayerCombat.Instance;
        if (ben.View?.Class is CharacterClass.ClassRogue or CharacterClass.ClassMage or CharacterClass.ClassPriest) { await OkcuKombo(client, ben, pc); return; }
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

    async Task OkcuKombo(GameClient client, LocalPlayer ben, PlayerCombat pc)
    {
        bool saglikci = ben.View.Class == CharacterClass.ClassPriest, buyucu = saglikci || ben.View.Class == CharacterClass.ClassMage;
        string kim = saglikci ? "Sağlıkçı" : buyucu ? "Büyücü" : "Okçu";
        client.SendChat(ChatChannel.ChatLocal, "/temizle");
        await Wait(1.0);
        if (!buyucu)
        {
            client.SendChat(ChatChannel.ChatLocal, "/ver egitim_yayi");
            int yay = -1;
            for (int i = 0; i < 50 && yay < 0; i++)
            {
                await Wait(0.1);
                foreach (var it in client.Inventory.Items) if (it.ItemId == "egitim_yayi") yay = it.Slot;
            }
            client.Equip(yay);
        }
        for (int i = 0; i < 300 && (!WorldBuilder.TumuKuruldu || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.2);
        OtoYuruyus.Instance.CanavaraGit("cayir_tavsani", 0, "deneme");
        for (int i = 0; i < 1200 && OtoYuruyus.Instance.Aktif; i++) await Wait(0.1);
        pc.Select(pc.Target ?? Nearest(EntityKind.Monster, null) ?? throw new Exception("yaratık bulunamadı"));
        await Wait(1.5);
        var ok = GameDB.Skill(saglikci ? "kutsal_isik" : buyucu ? "ates_topu" : "tekli_ok");
        int uyari = 0, hata = 0, kombo = 0;
        double son = 0;
        void Oldu(SkillUsed s) { if (s.Combo) kombo++; else if (s.SkillId == ok.Id) son = CharacterView.Saat; }
        void Uyari(ErrorResponse e) { uyari++; GD.Print("[OTO-TEST] sunucu: " + e.Message); }
        client.OnSkillUsed += Oldu;
        client.OnServerError += Uyari;
        // Skill'den sonra (sn): adımın başı, sonu, tuşa basış, iki ok arasında beklenen en uzun süre.
        foreach (var (ad, bas, bit, tus, enCok) in new[]
        {
            ("adım bitince basış", 0.15, 0.30, 0.34, 0.55),
            ("adım bitmeden basış", 0.15, 0.45, 0.38, 0.65),
            ("adım kilidin sonunda", 0.75, 0.95, 1.02, 1.2),
            ("kilit bitince yürürken basış", 0.80, 1.20, 1.10, 1.75),
        })
        {
            await Wait(1.5);
            var ara = new List<double>();
            uyari = kombo = 0;
            son = 0;
            pc.UseSkill(ok);
            for (int i = 0; i < 60 && son == 0; i++) await Wait(0.02);
            for (int n = 0; n < 5; n++)
            {
                double t0 = son;
                bool basildi = false;
                while (son == t0 && CharacterView.Saat < t0 + 2.5)
                {
                    double g = CharacterView.Saat - t0;
                    ben.MoveInput = g > bas && g < bit ? new Vector2(n % 2 == 0 ? 1 : -1, 0) : Vector2.Zero;
                    if (!basildi && g > tus) { basildi = true; pc.UseSkill(ok); }
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                ben.MoveInput = Vector2.Zero;
                if (son == t0) { ara.Add(-1); pc.UseSkill(ok); await Wait(0.3); }
                else ara.Add(son - t0);
            }
            bool iyi = uyari == 0 && ara.All(a => a > 0 && a < enCok);
            if (!iyi) hata++;
            GD.Print($"[OTO-TEST] {(iyi ? "tamam" : "HATA")}: {kim}, {ad}: aralar {string.Join(" ", ara.Select(a => a < 0 ? "KAYIP" : a.ToString("0.00")))} sn, {kombo} combo, {uyari} uyarı");
        }
        if (buyucu)
        {
            // Hiç durmadan (bir sağa bir sola) koşarken sürekli basılır: tek büyü bile çıkmamalı, neden söylenmeli. Girdi her
            // karede verilir: boştaki joystick onu her karede sıfırlar.
            double t0 = CharacterView.Saat;
            bool basladi = false;
            float yol = 0;
            var yer = ben.Position;
            while (CharacterView.Saat < t0 + 4.5)
            {
                ben.MoveInput = new Vector2((CharacterView.Saat - t0) % 1.5 < 0.75 ? 1 : -1, 0);
                if (CharacterView.Saat > t0 + 1.5)
                {
                    if (!basladi) { basladi = true; son = uyari = 0; yol = 0; }
                    pc.UseSkill(ok);
                }
                yol += new Vector2(ben.Position.X - yer.X, ben.Position.Z - yer.Z).Length();
                yer = ben.Position;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            bool iyi = son == 0 && uyari == 1 && yol > 12;
            if (!iyi) hata++;
            GD.Print($"[OTO-TEST] {(iyi ? "tamam" : "HATA")}: {yol:0.0} m koşarken basılan büyü {(son == 0 ? "atılmadı" : "ATILDI")}, {uyari} uyarı");
            ben.MoveInput = Vector2.Zero;
            await Wait(0.8);
            if (son == 0) hata++;
            GD.Print($"[OTO-TEST] {(son > 0 ? "tamam" : "HATA")}: durunca {(son > 0 ? "atıldı" : "ATILMADI")}");
        }
        client.OnSkillUsed -= Oldu;
        client.OnServerError -= Uyari;
        GD.Print(hata == 0 ? "[OTO-TEST] BAŞARILI" : $"[OTO-TEST] HATA: {kim} combo'su");
        GetTree().Quit(hata == 0 ? 0 : 1);
    }
}
