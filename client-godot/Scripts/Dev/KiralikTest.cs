// Kiralık parti üyeleri denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --kiralik (GM karakteri, yerel sunucu)
// Şehirde pencereden üç üye kiralar (surların içinde görünmezler), dışarı çıkınca birini bekletip çağırır; önce saldırmadan, sonra Saldır'a basarak botların
// yalnız oyuncuyla birlikte dövüştüğünü denetler.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KiralikTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        var win = hud.Party;
        void Dogru(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA")}: {ne}");
            if (!ok) throw new Exception(ne);
        }
        async Task Bekle(Func<bool> f, string ne, double sn = 30)
        {
            for (double t = 0; t < sn && !f(); t += 0.1) await Wait(0.1);
            Dogru(f(), ne);
        }
        async Task Bas(string yazi)
        {
            foreach (var n in win.FindChildren("*", "Button", true, false))
                if (n is Button { Disabled: false } b && !b.IsQueuedForDeletion() && b.Text == yazi)
                {
                    b.EmitSignal(BaseButton.SignalName.Pressed);
                    await Wait(0.3);
                    return;
                }
            throw new Exception($"\"{yazi}\" düğmesi yok");
        }
        void Tasma(string ne)
        {
            var ekran = GetViewport().GetVisibleRect();
            Dogru(ekran.Encloses(win.GetGlobalRect()), $"{ne}: pencere ekrana sığıyor {win.GetGlobalRect()}");
        }

        await Bekle(() => client.Me != null, "oyuncu bilgisi");
        client.SendChat(ChatChannel.ChatLocal, "/gold 0");
        await Wait(1.0);
        win.Open();
        await Bekle(() => client.Hire != null, "kiralama bilgisi geldi");
        await Wait(0.5);
        await Shot("kiralik_gold_yok");
        win.Close();
        client.SendChat(ChatChannel.ChatLocal, "/gold 50000000");
        await Wait(1.0);
        win.Open();
        await Wait(1.0);
        Tasma("teklifler");
        await Shot("kiralik_teklifler");
        foreach (int i in new[] { 1, 2, 3 })
        {
            // Sırayla Savaşçı, Büyücü, Sağlıkçı: ilk dokunuş onay ister.
            if (i == 1)
            {
                await Bas("Kirala");
                Dogru(client.Hire.Bots.Count == 0, "ilk dokunuş kiralamaz, onay ister");
                await Shot("kiralik_onay");
                await Bas("Emin misin?");
            }
            else client.HireMember(i == 2 ? "buyucu" : "saglikci");
            await Bekle(() => client.Hire.Bots.Count == i, $"{i}. üye kiralandı");
        }
        Dogru(!client.InHiredParty && client.Hire.Bots.All(b => !b.Present), "şehirde surların içinde üye dolaşmıyor");
        await Wait(0.5);
        Tasma("kiralanmış, şehirde");
        await Shot("kiralik_sehirde");
        win.Close();

        // Surların dışına yürü: botlar dışarıda gelir, oyuncu saldırmadan saldırmazlar.
        var hedef = OtoYuruyus.UygunCanavar(1) ?? throw new Exception("canavar yok");
        OtoYuruyus.Instance.CanavaraGit(hedef.Canavar, hedef.Harita, "kiralik");
        await Wait(4.0);
        await Shot("kiralik_yolda");
        await Bekle(() => !OtoYuruyus.Instance.Aktif && Nearest(EntityKind.Monster, null) != null, "canavarların yanına varıldı", 240);
        await Wait(3.0);
        win.Open();
        await Bekle(() => client.InHiredParty && client.Party.Members.Count == 4, "üç üye parti listesinde");
        Dogru(!client.InParty, "gerçek parti sayılmıyor");
        await Wait(0.5);
        Tasma("kiralanmış");
        await Shot("kiralik_uyeler");
        await Bas("Beklet");
        await Bekle(() => client.Party.Members.Count == 3, "bekletilen üye gitti");
        await Wait(0.3);
        await Shot("kiralik_bekleyen");
        await Bas("Çağır");
        await Bekle(() => client.Party.Members.Count == 4, "çağrılan üye geldi");
        win.Close();
        await Wait(1.0);
        await Shot("kiralik_yanimda");

        RemoteEntity Bot(PartyMember m) => m.Hired && WorldView.Instance.TryGet(m.EntityId, out var e) ? e : null;
        foreach (var m in client.Party.Members)
            if (m.Hired) Dogru(Bot(m) is { } b && b.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) < 20, $"{m.Name} yanımda");
        pc.StopAttack();
        var c = Nearest(EntityKind.Monster, null);
        pc.Select(c);
        int can = c.Hp;
        await Wait(4.0);
        Dogru(c.Hp >= can, "yalnız seçince botlar saldırmadı");
        await Shot("kiralik_sectim");
        long gold = client.Me.Gold;
        pc.AttackButton();
        for (int i = 0; i < 20 && pc.Attacking; i++) { await Wait(0.2); if (i % 4 == 1) await Shot("kiralik_dovus"); }
        await Bekle(() => !IsInstanceValid(c) || c.Dead, "canavar öldü", 40);
        await Wait(1.0);
        await Shot("kiralik_bitti");
    }
}
