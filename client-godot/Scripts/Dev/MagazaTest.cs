// Mağaza denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --magaza (GM karakteri, yerel sunucu; mağaza kapalı da
// olsa GM'e açıktır). Menüden mağazayı açar, her üründe vitrini çeker, SC ve kostüm alır, bakiyeyi ve çantayı denetler.
// GM olmayan karakterle: kapalı mağazada kutucuk "YAKINDA" kalmalı; açık mağazada (magaza.yaml → acik: true, hesapta en az
// 1000 Elmas) SC ve 30 günlük peri alır. İkisi de süreliyi (GM at, oyuncu peri) çantadan kullanıp sürenin o an başladığını görür.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task MagazaTest(GameUI ui, GameClient client)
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
                if (n is Button { Disabled: false } b && b.IsVisibleInTree() && !b.IsQueuedForDeletion() && (b.Text == yazi || yazi.EndsWith("·") && b.Text.StartsWith(yazi)))
                {
                    b.EmitSignal(BaseButton.SignalName.Pressed);
                    await Wait(0.4);
                    return;
                }
            throw new Exception($"\"{yazi}\" düğmesi yok");
        }
        int Adet(string id) => client.Inventory?.Items.Where(i => i.ItemId == id).Sum(i => i.Count) ?? 0;

        await Bekle(() => client.Me != null && client.Inventory != null, "oyuncu bilgisi");
        bool gm = client.Me.Level >= 60;
        var st = await client.StoreInfoAsync();
        if (gm)
        {
            client.SendChat(ChatChannel.ChatLocal, "/temizle");
            await Wait(1.0);
        }
        hud.ToggleMenu();
        await Wait(1.5);
        await Shot("magaza_menu");
        MenuTile kutu = null;
        foreach (var n in hud.FindChildren("*", "", true, false))
            if (n is MenuTile { Caption: "Mağaza" } t) kutu = t;
        Dogru(kutu != null && kutu.Soon == !st.Enabled, st.Enabled ? "mağaza açık" : "kapalı mağaza YAKINDA");
        kutu.EmitSignal(BaseButton.SignalName.Pressed);
        await Wait(1.5);
        Dogru(hud.Magaza.Visible == st.Enabled, "kutucuk pencereyi yalnız açıkken açar");
        if (!st.Enabled) return;

        if (gm) client.SendChat(ChatChannel.ChatLocal, $"/elmas {1000 - st.Balance}");
        await Wait(1.0);
        hud.Magaza.Request();
        await Wait(1.5);
        foreach (var u in st.Products)
        {
            hud.Magaza.Sec(u.Id);
            await Wait(1.2);
            await Shot("magaza_" + u.Id);
        }
        hud.Magaza.Sec("can_sc_10");
        await Bas("Satın Al ·");
        await Shot("magaza_onay");
        await Bas("Satın Al");
        await Bekle(() => Adet("can_sc") == 10, "10 Can SC çantada");
        var (urun, esya, tur, id) = gm ? ("at_30", "doru_at_30", "binek", "at") : ("peri_30", "isik_perisi_30", "yardimci", "peri");
        long harcanan = 120;
        foreach (var (u, e) in gm ? new[] { ("warie_zirhi_30", "warie_zirhi_30"), (urun, esya) } : new[] { (urun, esya) })
        {
            hud.Magaza.Sec(u);
            await Bas("Satın Al ·");
            await Bas("Satın Al");
            await Bekle(() => Adet(e) == 1, e + " çantada");
            await Wait(0.5);
            harcanan += st.Products.First(x => x.Id == u).Price;
        }
        Dogru(GameDB.TimedUntil(client.Mounts, tur, id) == null, "satın alınca süre başlamadı");
        Dogru((await client.StoreInfoAsync()).Balance == 1000 - harcanan, $"{harcanan} Elmas düştü");
        await Shot("magaza_alindi");
        await Bas("Elmas");
        await Shot("magaza_elmas");
        hud.Magaza.Close();
        hud.Inventory.Open();
        await Wait(1.0);
        await Shot("magaza_canta");
        hud.Inventory.SlotPressed(client.Inventory.Items.First(i => i.ItemId == esya).Slot);
        await Wait(0.5);
        await Shot("magaza_kullan");
        await Bas("Kullan (30 gün başlar)");
        await Shot("magaza_kullan_onay");
        await Bas("Kullan");
        await Bekle(() => GameDB.TimedUntil(client.Mounts, tur, id) is { } t && t > DateTimeOffset.Now.AddDays(29) && Adet(esya) == 0, "kullanınca 30 gün başladı");
        if (gm)
        {
            // Kutudan çıkan binek karaktere bağlıdır: pazara konamaz; süresi işleyenin üstüne eklenir.
            client.SendChat(ChatChannel.ChatLocal, "/ver doru at");
            await Bekle(() => Adet("doru_at_7") > 0, "7 günlük at çantada");
            Dogru(GameDB.Item("doru_at_7").Bound && !GameDB.Item("doru_at_30").Bound, "kutunun atı bağlı, mağazanınki değil");
            hud.Inventory.SlotPressed(client.Inventory.Items.First(i => i.ItemId == "doru_at_7").Slot);
            await Wait(0.5);
            await Shot("kutu_binegi");
            await Bas("Süreye 7 gün ekle");
            await Bas("Kullan");
            await Bekle(() => GameDB.TimedUntil(client.Mounts, tur, id) > DateTimeOffset.Now.AddDays(36), "süreye 7 gün eklendi");
        }
        hud.Inventory.Close();
        hud.Mounts.Open();
        await Wait(1.0);
        await Shot("magaza_binek");
    }

    /// --sureli-ikon: süreli binek ve yardımcıların çanta ikonunu 3B modellerinden çeker (512→128 px, şeffaf, 1 px koyu çizgi).
    async Task SureliIkon()
    {
        GameUI.Instance.Visible = false;
        var vp = new SubViewport { Size = new Vector2I(512, 512), TransparentBg = true, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X };
        AddChild(vp);
        vp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(0.8f, 0.8f, 0.85f), AmbientLightEnergy = 0.8f } });
        vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), LightEnergy = 1.6f });
        var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Near = 0.01f, Far = 40f };
        vp.AddChild(cam);
        cam.MakeCurrent();
        // Binekte baş, boyun ve göğüs kadrajı (tamamı 128 pikselde küçük kalır); peri bütün.
        foreach (var (kod, model, merkez, boy, aci) in new[]
        {
            ("doru_at_30", "at", new Vector3(0, 1.72f, 0.85f), 1.45f, 55f),
            ("kosucu_kartal_30", "kartal", new Vector3(0, 2.0f, 0.7f), 1.55f, 50f),
            ("ejderha_30", "ejderha", new Vector3(0, 1.72f, 0.3f), 2.35f, 60f),
            ("isik_perisi_30", "peri", new Vector3(0, 0.03f, 0), 0.6f, 15f),
        })
        {
            var kok = new Node3D();
            vp.AddChild(kok);
            Node3D v = model == "peri" ? CompanionView.Create(model, GameDB.ParseColor("#9fe8ff", Colors.White)) : MountView.Create(model);
            kok.AddChild(v);
            (v as CompanionView)?.Vitrinde();
            await Wait(1.0);
            if (v is CompanionView) { v.SetProcess(false); v.GlobalPosition = Vector3.Zero; }
            var yon = new Basis(Vector3.Up, Mathf.DegToRad(aci)) * new Vector3(0, 0.12f, 1).Normalized();
            cam.LookAtFromPosition(merkez + yon * 15, merkez, Vector3.Up);
            cam.Size = boy;
            await Wait(0.4);
            var img = vp.GetTexture().GetImage();
            img.Resize(128, 128, Image.Interpolation.Lanczos);
            GD.Print($"[OTO-TEST] ikon {kod} kutu %{IconOutline(img) * 100:0}");
            img.SavePng($"res://Esya/Ikon/{kod}.png");
            kok.QueueFree();
        }
    }
}
