// Ödüller ve Görevler (Kâhya) penceresi denemesi (DevAutomation): --oto-test --kahya (yerel sunucuyla)
// Giriş ödülünü alır, görev durumunu yerelde "teslim edildi / hazır / sürüyor" yapıp satır yüksekliklerini ölçer;
// sonra parmakla (kartın ve butonun üstünden) sürükleyip sayfanın kaydığını ve sürüklemenin dokunma sayılmadığını dener.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KahyaTest(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 100 && client.Rewards == null; i++) await Wait(0.1);
        if (!await GoTo(PlayerCombat.Instance, "kahya")) throw new Exception("Kâhya'ya gidilemedi");
        var win = ui.Hud.Kahya;
        client.ClaimLoginReward();
        for (int i = 0; i < 50 && !client.Rewards.LoginClaimed; i++) await Wait(0.1);

        var st = client.Rewards.Clone();
        st.Quests.Clear();
        QuestInfo Quest(string id, string name, string monster, int have, int need, bool claimed)
        {
            var q = new QuestInfo { Id = id, Name = name, MonsterId = monster, Have = have, Need = need, Claimed = claimed, RewardGold = 1000, RewardXp = 250 };
            q.RewardItems.Add(new ItemStack { ItemId = "kucuk_can_iksiri", Count = 10 });
            return q;
        }
        st.Quests.Add(Quest("a", "Tarlaları Koru", "yaban_domuzu", 30, 30, true));
        st.Quests.Add(Quest("b", "Domuz Avı", "yaban_domuzu", 15, 15, false));
        st.Quests.Add(Quest("c", "Kurt Sürüsü", "boz_kurt", 7, 20, false));
        client.GetType().GetProperty("Rewards").GetSetMethod(true).Invoke(client, new object[] { st });
        win.Refresh();
        await Wait(1.0);
        await Shot("kahya_teslim_edildi");
        GD.Print($"[OTO-TEST] pencere {win.GetGlobalRect()} ekran {GetViewport().GetVisibleRect().Size}");

        Button claim = null, ready = null;
        for (int i = 0; i < 5 && ready == null; i++)
        {
            // Arada sunucudan gerçek liste gelirse sahtesini ezer: yeniden koy.
            if (i > 0) { client.GetType().GetProperty("Rewards").GetSetMethod(true).Invoke(client, new object[] { st }); win.Refresh(); await Wait(0.3); }
            foreach (var n in win.FindChildren("*", "Button", true, false))
                if (n is Button b)
                {
                    if (b.Text.StartsWith("Bugünün ödülü")) claim = b;
                    if (b.Text == "Teslim Et" && !b.Disabled) ready = b;
                }
        }
        foreach (var row in ready.GetParent().GetParent().GetChildren())
        {
            float h = ((Control)row).Size.Y;
            GD.Print($"[OTO-TEST] görev satırı yüksekliği: {h}");
            if (h > 140) GD.PrintErr("[OTO-TEST] HATA: görev satırında boşluk var");
        }

        Node p = ready;
        while (p is not ScrollContainer) p = p.GetParent();
        var sc = (ScrollContainer)p;
        bool pressed = false;
        ready.Pressed += () => pressed = true;
        await DragFrom(ready.GetGlobalRect().GetCenter(), sc, "Teslim Et butonu");
        if (pressed) GD.PrintErr("[OTO-TEST] HATA: sürüklerken Teslim Et basıldı");
        await Shot("kahya_kaydirildi");
        sc.ScrollVertical = 0;
        await Wait(0.3);
        await DragFrom(claim.GetGlobalRect().GetCenter(), sc, "ödül butonu");
        sc.ScrollVertical = 0;
        await Wait(0.3);
        var card = win.GetGlobalRect();
        await DragFrom(new Vector2(card.Position.X + card.Size.X * 0.5f, claim.GetGlobalRect().Position.Y - 200), sc, "gün kartı");
        await Shot("kahya_karttan");
    }

    async Task DragFrom(Vector2 from, ScrollContainer sc, string what)
    {
        // ParseInputEvent pencere pikseli ister; arayüz noktaları ekrana yayılmış hâlde.
        var to = GetViewport().GetScreenTransform();
        int before = sc.ScrollVertical;
        void Send(InputEvent e) => Input.ParseInputEvent(e);
        Send(new InputEventScreenTouch { Index = 0, Position = to * from, Pressed = true });
        await Wait(0.1);
        for (int i = 1; i <= 8; i++)
        {
            Send(new InputEventScreenDrag { Index = 0, Position = to * (from + new Vector2(0, -20 * i)), Relative = to.BasisXform(new Vector2(0, -20)) });
            await Wait(0.05);
        }
        int moved = sc.ScrollVertical - before;
        Send(new InputEventScreenTouch { Index = 0, Position = to * (from + new Vector2(0, -160)), Pressed = false });
        await Wait(0.5);
        GD.Print($"[OTO-TEST] {what} üstünden sürükleme: {moved} kaydı (en çok {sc.GetVScrollBar().MaxValue - sc.GetVScrollBar().Page})");
    }
}
