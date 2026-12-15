// Geliştirici aracı: oyunu kendi kendine oynatıp ekran görüntüsü alır (normal oyunda çalışmaz).
// Kullanım (sunucular açıkken):
//   godot --path client-godot -- --oto-test --cikti=/tmp/ekranlar [--sunucu=127.0.0.1] [--sinif=1..4]
//   --gecit: yalnızca geçit testi (geçitten geç, öbür haritada yürü, Şehre Dön tuşu)
//   --vitrin=<kullanıcı>: var olan hesabın ilk karakteriyle girip çantanın ve eşya detayının görüntüsünü alır (şifre sifre123)
//   --manzara: her bölgenin zemin ve ağaçlarının ekran görüntüsü (şehir + her geçitten bir bölge)
//   --yuvalar: skill/iksir yuvalarını sürükle-bırak ile düzenleme ve Saldır/Durdur butonu
// Akış: giriş → kayıt → karakter oluştur → karakter seç → oyuna gir → sohbet → joystick ile yürü → kamera döndür.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation : Node
{
    string _out = "user://ekranlar";
    int _shot;

    public static bool Requested(out string outDir, out string host)
    {
        outDir = null;
        host = null;
        bool on = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a == "--oto-test") on = true;
            else if (a.StartsWith("--cikti=")) outDir = a.Substring(8);
            else if (a.StartsWith("--sunucu=")) host = a.Substring(9);
        }
        return on;
    }

    public override async void _Ready()
    {
        Requested(out var dir, out var host);
        if (!string.IsNullOrEmpty(dir)) _out = dir;
        DirAccess.MakeDirRecursiveAbsolute(_out);
        try
        {
            await Run(host);
            GD.Print("[OTO-TEST] BAŞARILI");
        }
        catch (Exception e)
        {
            GD.PrintErr("[OTO-TEST] HATA: " + e);
            await Shot("hata");
        }
        GetTree().Quit();
    }

    async Task Run(string host)
    {
        var ui = GameUI.Instance;
        var client = NetworkManager.Instance.Client;
        if (!string.IsNullOrEmpty(host)) client.LoginHost = host;
        await Wait(1.0);
        await Shot("giris");

        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--vitrin=")) { await Showcase(ui, client, a.Substring(9)); return; }

        ui.Show(ui.Register);
        await Wait(0.3);
        await Shot("kayit");

        string user = "test" + (DateTime.UtcNow.Ticks % 1000000);
        await client.RegisterAsync(user, "sifre123");
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.3);
        await Shot("karakter_olustur");

        var cls = CharacterClass.ClassMage;
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--sinif=") && int.TryParse(a.Substring(8), out int n)) cls = (CharacterClass)n; // 1 savaşçı, 2 çevik, 3 büyücü, 4 rahip
        var c = await client.CreateCharacterAsync("Deneme" + (DateTime.UtcNow.Ticks % 10000), cls, Faction.First);
        ui.SelectedCharacterId = c.Id;
        await ui.RefreshCharactersAsync();
        ui.Show(ui.CharacterSelect);
        await Wait(0.3);
        await Shot("karakter_sec");

        ui.EnterWorld(c.Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        if (client.State != ClientState.InWorld) throw new Exception("dünyaya girilemedi");
        await Wait(2.0);
        await Shot("oyun");
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a == "--gecit") { await Gate(ui, client); return; }
            else if (a.StartsWith("--manzara")) { await Scenery(ui, client); return; }
            else if (a == "--yuvalar") { await ActionBarTest(ui, client); return; }

        client.SendChat(ChatChannel.ChatLocal, "Merhaba, burası yakın sohbet!");
        await Wait(1.2); // sunucudaki sohbet bekleme süresi (chat_cooldown) 700 ms
        client.SendChat(ChatChannel.ChatGlobal, "Herkese selam (genel)");
        await Wait(1.0);
        await Shot("sohbet");

        // Joystick: ekranın sol altına dokun, yukarı sürükle, 2 sn tut.
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.78f);
        var startPos = LocalPlayer.Instance.Position;
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++)
        {
            Drag(0, start + new Vector2(0, -win.Y * 0.03f * i), new Vector2(0, -win.Y * 0.03f));
            await Wait(0.05);
        }
        await Wait(2.0);
        await Shot("joystick");
        Touch(0, start + new Vector2(0, -win.Y * 0.15f), false);
        await Wait(0.3);
        float moved = LocalPlayer.Instance.Position.DistanceTo(startPos);
        GD.Print($"[OTO-TEST] joystick ile yürünen mesafe: {moved:0.0} m");
        if (moved < 3f) throw new Exception("joystick karakteri yürütmedi");

        // Kamera: sağ tarafta sürükle.
        var cstart = new Vector2(win.X * 0.7f, win.Y * 0.5f);
        float yaw0 = CameraRig.Instance.Yaw;
        Touch(1, cstart, true);
        for (int i = 1; i <= 10; i++)
        {
            Drag(1, cstart + new Vector2(win.X * 0.02f * i, 0), new Vector2(win.X * 0.02f, 0));
            await Wait(0.03);
        }
        Touch(1, cstart + new Vector2(win.X * 0.2f, 0), false);
        await Wait(0.8);
        GD.Print($"[OTO-TEST] kamera dönüşü: {Mathf.Abs(CameraRig.Instance.Yaw - yaw0):0} derece");
        await Shot("kamera");

        ui.Hud.Chat.StartWhisper("biri");
        await Wait(0.3);
        await Shot("fisilti_modu");
        ui.GetViewport().GuiReleaseFocus();

        await Combat(ui, client);
    }

    /// Dövüş ve ekonomi: canavara saldır, sandığı aç, çanta/karakter, tüccar ve pazar pencereleri.
    async Task Combat(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        if (client.Me == null) throw new Exception("karakter durumu (PlayerState) gelmedi");

        ui.Hud.Inventory.Open();
        await Wait(0.4);
        await Shot("canta");
        ui.Hud.Inventory.Close();
        ui.Hud.Stats.Open();
        await Wait(0.4);
        await Shot("karakter");
        ui.Hud.Stats.Close();
        ui.Hud.ToggleMenu();
        await Wait(0.4);
        await Shot("menu");
        ui.Hud.ToggleMenu();
        ui.Hud.ToggleWorldMap();
        await Wait(0.4);
        await Shot("harita");
        ui.Hud.ToggleWorldMap();

        // Tüccar ve pazarcı şehir merkezinde: yürü ve konuş.
        if (await GoTo(pc, "tuccar"))
        {
            await Wait(0.6);
            await Shot("tuccar");
            client.ShopBuy("kucuk_can_iksiri", 5);
            await Wait(0.5);
            ui.Hud.Shop.Close();
        }
        if (await GoTo(pc, "pazarci"))
        {
            await Wait(1.0);
            await Shot("pazar");
            ui.Hud.Market.Close();
        }

        // En yakın canavara saldır, ölene kadar bekle.
        long exp0 = client.Me.Exp;
        int kills = 0;
        for (int round = 0; round < 6 && kills < 2; round++)
        {
            var m = Nearest(EntityKind.Monster, null);
            // Görünürde canavar yoksa şehirden dışarı doğru yürü (sırayla dört yön).
            for (int dir = 0; m == null && dir < 4; dir++)
            {
                var d = new Vector3[] { new(1, 0, 0), new(0, 0, 1), new(-1, 0, 0), new(0, 0, -1) }[dir];
                await WalkTo(LocalPlayer.Instance.GlobalPosition + d * 45, 6);
                m = Nearest(EntityKind.Monster, null);
            }
            if (m == null) break;
            // Uzaktaysa önce o yöne yürü (canavar görüş alanının kenarındaysa kaybolabilir).
            if (m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) > 25)
            {
                var mark = new Node3D { Name = "Hedefe" };
                AddChild(mark);
                mark.GlobalPosition = m.GlobalPosition;
                LocalPlayer.Instance.AutoTarget = mark;
                LocalPlayer.Instance.AutoStop = 12;
                for (int i = 0; i < 150 && mark.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) > 14; i++) await Wait(0.1);
                LocalPlayer.Instance.AutoTarget = null;
                mark.QueueFree();
                m = Nearest(EntityKind.Monster, null);
                if (m == null) continue;
            }
            GD.Print($"[OTO-TEST] hedef: {m.DisplayName} ({m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition):0} m)");
            pc.Select(m);
            bool shot = false;
            for (int i = 0; i < 400; i++)
            {
                await Wait(0.1);
                if (!shot && pc.Target != null && m.Hp < m.MaxHp)
                {
                    pc.UseSkill(GameDB.SkillsOf(client.World.Character.Class)[0]);
                    await Wait(0.5);
                    await Shot("dovus");
                    shot = true;
                }
                if (client.Me.Hp < client.Me.MaxHp / 3) pc.DrinkPotion(true);
                if (!IsInstanceValid(m) || m.Dead || client.Me.Dead) break;
            }
            if (client.Me.Dead)
            {
                await Shot("oldun");
                client.Revive();
                await Wait(1.5);
                continue;
            }
            if (IsInstanceValid(m) && m.Dead) kills++;
        }
        GD.Print($"[OTO-TEST] öldürülen: {kills}, kazanılan XP: {client.Me.Exp - exp0}, Gold: {client.Me.Gold}");

        // Düşen sandığı aç.
        await Wait(1.0);
        var chest = Nearest(EntityKind.Chest, e => e.OwnerId == client.MyEntityId);
        if (chest != null)
        {
            pc.Select(chest);
            for (int i = 0; i < 100 && !ui.Hud.Chest.Visible; i++) await Wait(0.1);
            await Wait(0.3);
            await Shot("sandik");
            client.TakeChest(ui.Hud.Chest.ChestId, -1, true);
            await Wait(0.8);
        }
        else GD.Print("[OTO-TEST] sandık bulunamadı");
        ui.Hud.Inventory.Open();
        await Wait(0.4);
        await Shot("canta_sonra");
        ui.Hud.Inventory.Close();
        if (kills == 0) throw new Exception("hiç canavar öldürülemedi");
    }

    /// Geçit: taşa dokun, öbür haritaya geç, sonra joystick'le yürü (geçitten sonra takılma hatası için).
    async Task Gate(GameUI ui, GameClient client)
    {
        var pc = PlayerCombat.Instance;
        var g = Nearest(EntityKind.Npc, x => x.TypeId == GateView.TypeId);
        if (g == null) throw new Exception("geçit görünmüyor");
        GD.Print($"[OTO-TEST] geçit: {g.DisplayName} ({g.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition):0} m)");
        float x0 = LocalPlayer.Instance.Position.X;
        pc.Select(g);
        for (int i = 0; i < 200 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
        if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("geçitten geçilemedi");
        GD.Print($"[OTO-TEST] geçildi: {LocalPlayer.Instance.Position}");
        for (int i = 0; i < 10; i++) { await Wait(0.3); GD.Print($"[OTO-TEST] boşta {i}: {LocalPlayer.Instance.Position} auto={(LocalPlayer.Instance.AutoTarget != null)}"); }
        await Shot("gecit_sonrasi");
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.78f);
        var startPos = LocalPlayer.Instance.Position;
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++)
        {
            Drag(0, start + new Vector2(0, -win.Y * 0.03f * i), new Vector2(0, -win.Y * 0.03f));
            await Wait(0.05);
        }
        await Wait(2.0);
        Touch(0, start + new Vector2(0, -win.Y * 0.15f), false);
        await Wait(1.0);
        float moved = LocalPlayer.Instance.Position.DistanceTo(startPos);
        GD.Print($"[OTO-TEST] geçitten sonra joystick ile yürünen: {moved:0.0} m, konum {LocalPlayer.Instance.Position}");
        await Shot("gecit_yuru");
        if (moved < 3f) throw new Exception("geçitten sonra yürünemedi");

        // Şehre dön tuşu (sağ üstteki ilk buton).
        ui.Hud.PressReturnToCity();
        for (int i = 0; i < 30 && LocalPlayer.Instance.Position.X > 1100; i++) await Wait(0.1);
        GD.Print($"[OTO-TEST] şehre dön sonrası konum: {LocalPlayer.Instance.Position}");
        await Wait(1.0);
        await Shot("sehre_don");
        if (LocalPlayer.Instance.Position.X > 1100) throw new Exception("şehre dönülmedi");
    }

    async Task WalkTo(Vector3 target, float stop)
    {
        var mark = new Node3D { Name = "Yuru" };
        AddChild(mark);
        mark.GlobalPosition = target;
        LocalPlayer.Instance.AutoTarget = mark;
        LocalPlayer.Instance.AutoStop = stop;
        for (int i = 0; i < 300 && FlatDist(mark.GlobalPosition, LocalPlayer.Instance.GlobalPosition) > stop + 2; i++) await Wait(0.1);
        LocalPlayer.Instance.AutoTarget = null;
        mark.QueueFree();
        GD.Print($"[OTO-TEST] yürüme hedefi {target}, varılan {LocalPlayer.Instance.GlobalPosition}");
    }

    static float FlatDist(Vector3 a, Vector3 b)
    {
        a.Y = b.Y = 0;
        return a.DistanceTo(b);
    }

    /// Manzara turu: şehirde ve her geçidin götürdüğü bölgede, arayüz gizli ve açık birer görüntü.
    async Task Scenery(GameUI ui, GameClient client)
    {
        var cam = CameraRig.Instance;
        async Task Views(string tag)
        {
            float d0 = cam.Distance, p0 = cam.Pitch, y0 = cam.Yaw;
            await Shot(tag);
            ui.Hud.Visible = false;
            cam.Distance = 26f; cam.Pitch = 28f;
            await Wait(1.2);
            await Shot(tag + "_genis");
            cam.Yaw = y0 + 150f;
            await Wait(1.2);
            await Shot(tag + "_genis2");
            // Kuş bakışı: dağlar, tepeler ve (şehirde) kale.
            cam.Distance = 95f; cam.Pitch = 38f; cam.Yaw = y0 + 20f;
            await Wait(1.5);
            await Shot(tag + "_kus");
            cam.Yaw = y0 + 200f;
            await Wait(1.5);
            await Shot(tag + "_kus2");
            cam.Distance = d0; cam.Pitch = p0; cam.Yaw = y0;
            ui.Hud.Visible = true;
            await Wait(0.8);
        }
        await Views("sehir");
        // Kalenin doğu kapısından çıkıp ilk canavar bölgesine yürü (seyrek canavarlar).
        // Kalenin merkezi şehrin dirilme noktasıdır (genel.yaml → sehir: 500, 492); doğu kapısı z = 492'de.
        await WalkTo(new Vector3(500, 0, 492), 2f);
        await WalkTo(new Vector3(578, 0, 492), 2f);
        await WalkTo(new Vector3(612, 0, 548), 3f);
        await Wait(1.0);
        {
            float d0 = cam.Distance, p0 = cam.Pitch;
            ui.Hud.Visible = false;
            cam.Distance = 40f; cam.Pitch = 42f;
            await Wait(1.5);
            await Shot("sehir_canavarlar");
            cam.Distance = d0; cam.Pitch = p0;
            ui.Hud.Visible = true;
        }
        await WalkTo(new Vector3(578, 0, 492), 2f);
        await WalkTo(new Vector3(505, 0, 505), 2f);
        var pc = PlayerCombat.Instance;
        var gates = new System.Collections.Generic.List<RemoteEntity>();
        foreach (var e in WorldView.Instance.Entities)
            if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == GateView.TypeId) gates.Add(e);
        gates.Sort((a, b) => a.GlobalPosition.X.CompareTo(b.GlobalPosition.X));
        var names = new[] { "orman", "bataklik", "kanyon" };
        string only = null;
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--manzara=")) only = a.Substring(10);
        for (int k = 0; k < gates.Count && k < names.Length; k++)
        {
            if (only != null && names[k] != only) continue;
            float x0 = LocalPlayer.Instance.Position.X;
            var g = gates[k];
            pc.Select(g);
            for (int i = 0; i < 200 && Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200; i++) await Wait(0.1);
            if (Mathf.Abs(LocalPlayer.Instance.Position.X - x0) < 200) throw new Exception("geçitten geçilemedi: " + names[k]);
            await Wait(2.5);
            // Biraz içeri yürü (giriş yolu ağaçsız).
            var win = (Vector2)DisplayServer.WindowGetSize();
            var start = new Vector2(win.X * 0.15f, win.Y * 0.78f);
            Touch(0, start, true);
            Drag(0, start + new Vector2(win.X * 0.05f, -win.Y * 0.12f), new Vector2(win.X * 0.05f, -win.Y * 0.12f));
            await Wait(4.0);
            Touch(0, start, false);
            await Wait(1.5);
            await Views(names[k]);
            ui.Hud.PressReturnToCity();
            for (int i = 0; i < 40 && LocalPlayer.Instance.Position.X > 1100; i++) await Wait(0.1);
            for (int i = 0; i < 50; i++)
            {
                await Wait(0.2);
                gates.Clear();
                foreach (var e in WorldView.Instance.Entities)
                    if (IsInstanceValid(e) && e.Kind == EntityKind.Npc && e.TypeId == GateView.TypeId) gates.Add(e);
                if (gates.Count >= names.Length) break;
            }
            GD.Print($"[OTO-TEST] şehirde görünen geçit: {gates.Count}");
            gates.Sort((a, b) => a.GlobalPosition.X.CompareTo(b.GlobalPosition.X));
        }
    }

    RemoteEntity Nearest(EntityKind kind, Func<RemoteEntity, bool> filter)
    {
        RemoteEntity best = null;
        float bestD = float.MaxValue;
        var me = LocalPlayer.Instance.GlobalPosition;
        foreach (var e in WorldView.Instance.Entities)
        {
            if (!IsInstanceValid(e) || e.Kind != kind || e.Dead) continue;
            if (filter != null && !filter(e)) continue;
            float d = e.GlobalPosition.DistanceTo(me);
            if (d < bestD) { best = e; bestD = d; }
        }
        return best;
    }

    async Task<bool> GoTo(PlayerCombat pc, string npc)
    {
        var e = Nearest(EntityKind.Npc, x => x.TypeId == npc);
        if (e == null)
        {
            GD.Print("[OTO-TEST] NPC görünmüyor: " + npc);
            return false;
        }
        pc.Select(e);
        var hud = GameUI.Instance.Hud;
        for (int i = 0; i < 200; i++)
        {
            await Wait(0.1);
            if (hud.Shop.Visible || hud.Market.Visible) return true;
        }
        GD.Print("[OTO-TEST] NPC'ye varılamadı: " + npc);
        return false;
    }

    static void Touch(int index, Vector2 pos, bool pressed) =>
        Input.ParseInputEvent(new InputEventScreenTouch { Index = index, Position = pos, Pressed = pressed });

    static void Drag(int index, Vector2 pos, Vector2 rel) =>
        Input.ParseInputEvent(new InputEventScreenDrag { Index = index, Position = pos, Relative = rel });

    /// --yuvalar: yuva düzenleyicide sürükle-bırak, Saldır/Durdur butonu.
    async Task ActionBarTest(GameUI ui, GameClient client)
    {
        var hud = ui.Hud;
        var pc = PlayerCombat.Instance;
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        GD.Print("[OTO-TEST] ilk diziliş: " + string.Join(",", hud.ActionBar));
        hud.OpenActionEditor();
        await Wait(0.5);
        await Shot("yuva_duzenle");

        async Task DragTo(Vector2 from, Vector2 to)
        {
            Touch(3, from, true);
            await Wait(0.05);
            for (int i = 1; i <= 10; i++)
            {
                Drag(3, from.Lerp(to, i / 10f), (to - from) / 10f);
                await Wait(0.03);
            }
            await Wait(0.2);
        }
        Vector2 SlotC(int i) => hud.SlotButton(i).GetGlobalRect().GetCenter();

        // Can iksirini 1. yuvaya bırak (yarıda ekran görüntüsü).
        await DragTo(hud.BarEditor.ItemCenter(HudScreen.PotHp), SlotC(0));
        await Shot("yuva_surukle");
        Touch(3, SlotC(0), false);
        await Wait(0.3);
        // 2. yuva ile 4. yuva yer değiştirsin.
        await DragTo(SlotC(1), SlotC(3));
        Touch(3, SlotC(3), false);
        await Wait(0.3);
        // 6. yuvayı (mana iksiri) dışarı at.
        await DragTo(SlotC(5), new Vector2(900, 500));
        Touch(3, new Vector2(900, 500), false);
        await Wait(0.3);
        GD.Print("[OTO-TEST] yeni diziliş: " + string.Join(",", hud.ActionBar));
        await Shot("yuva_sonra");
        if (hud.ActionBar[0] != HudScreen.PotHp || hud.ActionBar[5] != "") throw new Exception("sürükle-bırak çalışmadı");
        hud.BarEditor.Close();
        await Wait(0.3);
        await Shot("yuva_hud");

        // Saldır / Durdur.
        RemoteEntity m = Nearest(EntityKind.Monster, null);
        // Şehrin doğusundaki yaban domuzu bölgesine yürü.
        foreach (var wp in new[] { new Vector3(554, 0, 520), new Vector3(560, 0, 540), new Vector3(561, 0, 555), new Vector3(540, 0, 560) })
        {
            if (m != null) break;
            await WalkTo(wp, 4);
            for (int k = 0; k < 25 && m == null; k++) { await Wait(0.2); m = Nearest(EntityKind.Monster, null); }
        }
        if (m == null) throw new Exception("canavar bulunamadı");
        GD.Print($"[OTO-TEST] canavar: {m.DisplayName} {m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition):0} m, ölü={m.Dead}");
        pc.Select(m);
        pc.StopAttack();
        pc.AttackButton();
        await Wait(0.6); // canavara doğru yürümeye başladı
        GD.Print($"[OTO-TEST] saldır'a basıldı: Attacking={pc.Attacking}");
        await Shot("saldiriyor_durdur_butonu");
        if (!pc.Attacking) throw new Exception("saldırı başlamadı");
        pc.AttackButton();
        await Wait(0.3);
        if (pc.Attacking) throw new Exception("durdur çalışmadı");
        // Joystick ile geri çekil; bırakınca canavara geri dönmemeli.
        var win = (Vector2)DisplayServer.WindowGetSize();
        var start = new Vector2(win.X * 0.15f, win.Y * 0.78f);
        Touch(0, start, true);
        for (int i = 1; i <= 5; i++) { Drag(0, start + new Vector2(0, win.Y * 0.03f * i), new Vector2(0, win.Y * 0.03f)); await Wait(0.05); }
        await Wait(1.5);
        Touch(0, start + new Vector2(0, win.Y * 0.15f), false);
        float d0 = IsInstanceValid(m) ? m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) : 0;
        await Wait(2.0);
        float d1 = IsInstanceValid(m) ? m.GlobalPosition.DistanceTo(LocalPlayer.Instance.GlobalPosition) : 0;
        GD.Print($"[OTO-TEST] durdurduktan sonra uzaklık: {d0:0.0} m → 2 sn sonra {d1:0.0} m, AutoTarget={(LocalPlayer.Instance.AutoTarget != null)}");
        await Shot("durduruldu_saldir_butonu");
        if (LocalPlayer.Instance.AutoTarget != null) throw new Exception("durdurunca hâlâ canavara yürüyor");
    }

    async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    /// Eşya ikonları vitrini: çanta, birkaç eşyanın detay kutusu.
    async Task Showcase(GameUI ui, GameClient client, string user)
    {
        await ui.LoginAndListAsync(user, "sifre123");
        await Wait(0.5);
        if (ui.Characters.Characters.Count == 0) throw new Exception("hesapta karakter yok");
        ui.EnterWorld(ui.Characters.Characters[0].Id);
        for (int i = 0; i < 100 && client.State != ClientState.InWorld; i++) await Wait(0.1);
        for (int i = 0; i < 50 && client.Me == null; i++) await Wait(0.1);
        await Wait(1.5);
        ui.Hud.Inventory.Open();
        await Wait(0.6);
        await Shot("vitrin_canta");
        foreach (var idx in new[] { 0, 3, 7 })
        {
            ui.Hud.Inventory.SlotPressed(idx);
            await Wait(0.4);
            await Shot("vitrin_detay" + idx);
        }
        ui.Hud.Inventory.Close();
    }

    async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        string path = $"{_out}/{++_shot:00}_{name}.png";
        img.SavePng(path);
        GD.Print("[OTO-TEST] ekran: " + path);
    }
}
