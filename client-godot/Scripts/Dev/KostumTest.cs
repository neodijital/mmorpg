// Süreli kostüm denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --kostum (GM karakteri, yerel sunucu)
// GM ile iki Warie parçası alır, bonus seçip takar, süreyi uzatır, gizler, çıkarıp yeniden giyer; her adımın ekran görüntüsünü kaydeder.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KostumTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        void Dogru(bool ok, string ne)
        {
            GD.Print($"[OTO-TEST] {(ok ? "TAMAM" : "HATA")}: {ne}");
            if (!ok) throw new Exception(ne);
        }
        async Task Bekle(Func<bool> f, string ne, double sn = 20)
        {
            for (double t = 0; t < sn && !f(); t += 0.1) await Wait(0.1);
            Dogru(f(), ne);
        }
        async Task Bas(string yazi)
        {
            foreach (var n in ui.FindChildren("*", "Button", true, false))
                if (n is Button { Disabled: false } b && b.IsVisibleInTree() && !b.IsQueuedForDeletion() && b.Text.StartsWith(yazi) && b.Text != "Giyim")   // çantanın "Giyim" sekmesi "Giy" sanılmasın
                {
                    b.EmitSignal(BaseButton.SignalName.Pressed);
                    await Wait(0.4);
                    return;
                }
            throw new Exception($"\"{yazi}\" düğmesi yok");
        }
        int Yuva(string id) => client.Inventory?.Items.FirstOrDefault(i => i.ItemId == id)?.Slot ?? -1;
        CostumeState Ust(EquipSlot s) => GameDB.CostumeOn(client.Inventory, s);

        await Bekle(() => client.Me != null && client.Inventory != null, "oyuncu bilgisi");
        client.SendChat(ChatChannel.ChatLocal, "/temizle");
        await Wait(1.0);
        foreach (var id in new[] { "warie_kaski_7", "warie_zirhi_7", "warie_zirhi_7" })
        {
            client.SendChat(ChatChannel.ChatLocal, "/ver " + id);
            await Wait(1.2);
        }
        await Bekle(() => Yuva("warie_zirhi_7") >= 0 && Yuva("warie_kaski_7") >= 0, "parçalar çantada");
        int can = client.Me.MaxHp;
        hud.Inventory.Open();
        await Wait(1.0);
        await Shot("kostum_canta");
        hud.Inventory.SlotPressed(Yuva("warie_zirhi_7"));
        await Wait(0.5);
        await Shot("kostum_bonus_secimi");
        await Bas("Can +");
        await Shot("kostum_onay");
        await Bas("Tak");
        await Bekle(() => Ust(EquipSlot.EquipCostumeArmor) != null, "zırh takıldı");
        await Bekle(() => client.Me.MaxHp == can + 200, $"60. seviyede can +200 ({can} → {client.Me.MaxHp})");
        hud.Inventory.SlotPressed(Yuva("warie_kaski_7"));
        await Wait(0.3);
        await Bas("Atak +");
        await Bas("Tak");
        await Bekle(() => Ust(EquipSlot.EquipCostumeHelmet)?.Bonus == "atak", "kask atakla takıldı");
        long bitis = Ust(EquipSlot.EquipCostumeArmor).ExpiresMs;
        hud.Inventory.SlotPressed(Yuva("warie_zirhi_7"));
        await Wait(0.3);
        await Bas("Süreyi");
        await Bekle(() => Ust(EquipSlot.EquipCostumeArmor).ExpiresMs - bitis == 7L * 86400_000, "süre 7 gün uzadı");
        await Shot("kostum_takili");
        // Dünyada: önden, yandan, arkadan ve koşarken (kostümün modeli olan sınıfta görünür; --sinif=2).
        hud.Inventory.Close();
        var cam = CameraRig.Instance;
        (float uzak, float egim, float yon) = (cam.Distance, cam.Pitch, cam.Yaw);
        cam.Distance = 3.2f; cam.Pitch = 6f;
        ui.Visible = false;
        float on = Mathf.RadToDeg(LocalPlayer.Instance.Rotation.Y);
        foreach (var (aci, ad) in new[] { (0f, "on"), (-40f, "capraz"), (180f, "arka") })
        {
            cam.Yaw = on + aci;
            await Wait(1.0);
            await Shot("kostum_dunya_" + ad);
        }
        cam.Distance = 5f;
        var hedef = new Node3D();
        AddChild(hedef);
        hedef.GlobalPosition = LocalPlayer.Instance.GlobalPosition + new Vector3(14, 0, 0);
        LocalPlayer.Instance.AutoTarget = hedef;
        for (int i = 0; i < 4; i++)
        {
            await Wait(0.35);
            cam.Yaw = Mathf.RadToDeg(LocalPlayer.Instance.Rotation.Y) + 90f;
            await Shot("kostum_kosu_" + i);
        }
        LocalPlayer.Instance.AutoTarget = null;
        hedef.QueueFree();
        ui.Visible = true;
        cam.Distance = uzak; cam.Pitch = egim; cam.Yaw = yon;
        hud.Inventory.Open();
        await Wait(0.8);
        void UstuneBas(EquipSlot yuva)
        {
            foreach (var n in ui.FindChildren("*", "Button", true, false))
                if (n is ItemSlot { Group: "takili" } s && s.IsVisibleInTree() && s.Index == (int)yuva)
                {
                    s.EmitSignal(BaseButton.SignalName.Pressed);
                    return;
                }
            throw new Exception(yuva + " yuvası yok");
        }
        UstuneBas(EquipSlot.EquipCostumeArmor);
        await Wait(0.5);
        await Shot("kostum_bilgi");
        await Bas("Gizle");
        await Bekle(() => Ust(EquipSlot.EquipCostumeArmor).Hidden && client.Me.MaxHp == can + 200, "gizli kostümün bonusu sürüyor");
        await Shot("kostum_gizli");
        // Çıkarınca çantaya döner, bonusu ve süresi eşyada kalır; yeniden giyerken bonus sorulmaz.
        bitis = Ust(EquipSlot.EquipCostumeArmor).ExpiresMs;
        UstuneBas(EquipSlot.EquipCostumeArmor);
        await Wait(0.3);
        await Bas("Çıkar");
        await Bekle(() => Ust(EquipSlot.EquipCostumeArmor) == null && client.Me.MaxHp == can, "zırh çıktı, bonusu kalktı");
        var cikan = client.Inventory.Items.FirstOrDefault(i => i.ItemId == "warie_zirhi_7");
        Dogru(cikan?.Bonus == "can" && cikan.ExpiresMs == bitis, "çantadaki zırhın bonusu ve süresi aynı");
        hud.Inventory.SlotPressed(cikan.Slot);
        await Wait(0.5);
        await Shot("kostum_cikarilmis");
        await Bas("Giy");
        await Bekle(() => Ust(EquipSlot.EquipCostumeArmor) is { Bonus: "can" } k && k.ExpiresMs == bitis && client.Me.MaxHp == can + 200, "bonus sorulmadan yeniden giyildi");
        GD.Print("[OTO-TEST] TAMAM: kostüm denemesi bitti");
    }
}
