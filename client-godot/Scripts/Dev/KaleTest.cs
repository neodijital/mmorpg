// Klan Kale Savaşı denemesi (DevAutomation): --oto-test --tek-harita --isim=Yavuz --kale-savasi (GM karakteri, yerel sunucu)
//   /kale komutuyla botlu bir savaş açar; Taht Vadisi'ni serbest kamerayla gezer (surlar, kapı, avlu, taht, kule, kamp),
//   sonra savaş başlayınca oyuncunun gözünden ve havadan görüntü alır. Seçenekler:
//   --kale-bekle=SN: savaşın başlamasına kalan süre (varsayılan 60); --kale-iceride: kaleyi tutan klan biziz;
//   --kademe=PilTasarrufu|Dengeli|Yuksek; --kale-nokta=taht,kule: gezide yalnız bu noktalar;
//   --kale-yalniz=gez|savas|arayuz: yalnız o bölüm.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task KaleTest(GameUI ui, GameClient client)
    {
        var args = OS.GetCmdlineUserArgs();
        string Arg(string k, string d) => args.FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
        string yalniz = Arg("--kale-yalniz", "");
        int bekle = int.Parse(Arg("--kale-bekle", "60"));
        for (int i = 0; i < 1800 && !WorldBuilder.TumuKuruldu; i++) await Wait(0.1);
        if (Arg("--kademe", "") is { Length: > 0 } kademe) GraphicsQuality.Set(Enum.Parse<GraphicsQuality.Level>(kademe, true));

        if (yalniz is "" or "sehir")
        {
            // Şehirdeki sancaklar (sunucudan sahip gelmiş gibi).
            for (int r = 1; r <= 4; r++)
            {
                (GetTree().Root.FindChild("KaleBayragi", true, false) as KaleBayragi)?.Sahip(new CastleOwner { Clan = "Kurt Ordusu", Color = r });
                var k = new Camera3D { Fov = 60, Far = 2000 };
                GetTree().Root.AddChild(k);
                k.MakeCurrent();
                ui.Hud.Visible = false;
                (k.GlobalPosition, var h) = r switch
                {
                    1 => (new Vector3(535, 5, 578), new Vector3(535, 6, 550)),
                    2 => (new Vector3(541, 2.2f, 441), new Vector3(546, 4, 420)),
                    3 => (new Vector3(520, 2.5f, 444), new Vector3(537, 4, 424)),
                    _ => (new Vector3(530, 3, 566), new Vector3(526, 6.5f, 556)),
                };
                k.LookAt(h);
                await Wait(1.5);
                await Shot("sehir");
                k.QueueFree();
                CameraRig.Instance.MakeCurrent();
                ui.Hud.Visible = true;
            }
            if (yalniz == "sehir") return;
        }
        if (yalniz is "" or "arayuz")
        {
            // Klansız, klanlı ve kayıtlı hâliyle pencere; kadro sekmesi.
            ui.Hud.Events.Request();
            await Wait(1.5);
            await Shot("etkinlikler");
            ui.Hud.Events.Close();
            ui.Hud.KaleWin.Request();
            await Wait(1.5);
            await Shot("pencere_klansiz");
            client.SendChat(ChatChannel.ChatLocal, "/gold 900000000");
            await Wait(1);
            client.ClanCreate("Kurt Ordusu");
            await Wait(1.5);
            client.SendChat(ChatChannel.ChatLocal, "/klanxp 7800");
            await Wait(1.2);
            client.CastleRegister();
            await Wait(1.5);
            await Shot("pencere_kayitli");
            // Kadro sekmesi: gerçek klan üç gün ister, örnek veriyle.
            var ornek = new CastleInfo
            {
                Owner = "Kurt Ordusu", OwnerColor = 1, Streak = 2, Treasury = 48_250_000, TreasuryCap = 200_000_000, StartMs = DateTimeOffset.UtcNow.AddHours(29).ToUnixTimeMilliseconds(),
                RegisterUntilMs = DateTimeOffset.UtcNow.AddHours(27).ToUnixTimeMilliseconds(), Registered = true, CanEdit = true, MaxStarters = 15, MaxReserves = 5, Rules = "Kadro: örnek",
            };
            string[] adlar = { "Yavuz", "Alperen", "Selin", "Baran", "Ece", "Kerem", "Mina", "Tuna", "Defne" };
            for (int i = 0; i < adlar.Length; i++)
                ornek.Roster.Add(new CastleMember { CharacterId = i + 1, Name = adlar[i], Class = (CharacterClass)(i % 4 + 1), Level = 60 - i, Slot = i < 5 ? 1 : i < 7 ? 2 : 0, PvpPoints = 940 - i * 87, Online = i % 3 != 2, Blocked = i == 8 ? "Klanda 72 saati dolmadı" : "" });
            foreach (var (k, uye, puan) in new[] { ("Kurt Ordusu", 24, 5210L), ("Demir Pençe", 19, 4875L), ("Gece Kurtları", 15, 3120L), ("Altın Şahin", 12, 2640L) })
                ornek.Applicants.Add(new CastleApplicant { Clan = k, Members = uye, PvpPoints = puan, Mine = k == "Kurt Ordusu", Owner = k == "Kurt Ordusu" });
            ui.Hud.KaleWin.Goster(ornek);
            await Wait(0.5);
            await Shot("pencere_sahip");
            ui.Hud.KaleWin.Sekme(1);
            await Wait(0.5);
            await Shot("pencere_kadro");
            ui.Hud.KaleWin.Close();
        }
        client.SendChat(ChatChannel.ChatLocal, $"/kale {bekle} 30" + (args.Contains("--kale-iceride") ? " iceride" : ""));
        for (int i = 0; i < 300 && !client.InCastle; i++) await Wait(0.1);
        if (!client.InCastle) throw new Exception("kale savaşına girilemedi");
        for (int i = 0; i < 3000 && (!WorldBuilder.Kuruldu(KaleSahnesi.MapId) || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        await Wait(1.5);
        var t = Terrain.ForMap(KaleSahnesi.MapId) ?? throw new Exception("harita kurulmadı");
        var orta = new Vector3(t.OffX + 512f, 0, 512f);
        GD.Print($"[KALE] takım {client.Castle.MyTeam}, {client.Castle.Teams.Count} klan, taht {client.Castle.Throne.Owner}, orta {orta}");
        await Shot("kale_kamp_giris");
        ui.Hud.ToggleWorldMap();
        await Wait(0.6);
        await Shot("kale_buyuk_harita");
        ui.Hud.ToggleWorldMap();

        var cam = new Camera3D { Fov = 60, Far = 2000 };
        GetTree().Root.AddChild(cam);
        async Task Bak(string ad, Vector3 goz, Vector3 hedef)
        {
            var g = orta + goz; var h = orta + hedef;
            g.Y += WorldBuilder.GroundHeight(g.X, g.Z);
            h.Y += WorldBuilder.GroundHeight(h.X, h.Z);
            cam.GlobalPosition = g;
            cam.LookAt(h);
            await Wait(1.2);
            await Shot(ad);
            ulong R(RenderingServer.RenderingInfo i) => RenderingServer.GetRenderingInfo(i);
            GD.Print($"[KALE] {ad}: {R(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} çizim, {R(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000} bin üçgen, doku {R(RenderingServer.RenderingInfo.TextureMemUsed) >> 20} MB");
        }
        if (yalniz is "" or "gez")
        {
            ui.Hud.Visible = false;
            cam.MakeCurrent();
            var noktalar = new (string ad, Vector3 goz, Vector3 hedef)[]
            {
                ("gez_hava", new(110, 95, 190), new(0, 0, 0)),
                ("gez_kapi", new(9, 2.4f, 92), new(0, 6, 52)),
                ("gez_yol", new(-3, 3, 168), new(0, 8, 52)),
                ("gez_kapi_yakin", new(4, 2.2f, 66), new(-1, 4, 50)),
                ("gez_avlu", new(16, 4, 38), new(-2, 5, -20)),
                ("gez_taht", new(3.5f, 2.2f, 13), new(0, 3.2f, -4)),
                ("gez_burc", new(-40, 13, 28), new(20, 4, -20)),
                ("gez_kule", Yon2(30f, 176f, 7f, 3f), Yon2(30f, 200f, 0, 6f)),
                ("gez_kamp", Yon2(90f, 176f, -10f, 5f), Yon2(90f, 204f, 0, 1.5f)),
                ("gez_kamp_ic", Yon2(90f, 194f, 4f, 2.2f), Yon2(90f, 214f, -3, 2f)),
            };
            foreach (var n in noktalar)
                if (Arg("--kale-nokta", "") is var s && (s == "" || s.Split(',').Any(x => n.ad.EndsWith(x)))) await Bak(n.ad, n.goz, n.hedef);
            ui.Hud.Visible = true;
        }
        if (yalniz == "gez") { cam.QueueFree(); return; }

        CameraRig.Instance.MakeCurrent();
        for (int i = 0; i < 1200 && client.InCastle && client.Castle.Phase == 0; i++) await Wait(0.1);
        await Wait(3);
        await Shot("savas_basladi");
        if (yalniz is "" or "savas")
        {
            // Oyuncu tahta (içerideyse) ya da güney kapısına yürür; sunucu yalnız çevresindekileri yollar. Ölünce süresi dolunca dirilir.
            bool icerde = args.Contains("--kale-iceride");
            var yer = orta + (icerde ? new Vector3(3, 0, 8) : new Vector3(2, 0, 58));
            bool olumCekildi = false;
            for (int tur = 0; tur < int.Parse(Arg("--kale-tur", "6")) && client.InCastle; tur++)
            {
                for (int i = 0; i < 25; i++)
                {
                    var ben = LocalPlayer.Instance.GlobalPosition;
                    if (client.Me?.Dead ?? false)
                    {
                        if (!olumCekildi && i > 1) { olumCekildi = true; await Shot("savas_olum"); }
                        client.Revive();
                    }
                    else if (new Vector2(ben.X - yer.X, ben.Z - yer.Z).Length() < 5f) break;
                    else if (!OtoYuruyus.Instance.Aktif) OtoYuruyus.Instance.Git(new Vector2(yer.X, yer.Z), 2f);
                    await Wait(1);
                }
                GD.Print($"[KALE] tur {tur}: {LocalPlayer.Instance.GlobalPosition - orta}, görünen {WorldView.Instance.PlayerCount}, taht {client.Castle?.Throne.Owner}, kapılar {string.Join(",", client.Castle?.Gates.Select(g => g.Hp) ?? Array.Empty<int>())}");
                await Shot("savas_goz");
                ui.Hud.Visible = false;
                cam.MakeCurrent();
                if (icerde)
                {
                    await Bak("savas_taht", new(13, 6, 17), new(0, 1.5f, 0));
                    await Bak("savas_avlu", new(-26, 11, 24), new(6, 1, -2));
                }
                else
                {
                    await Bak("savas_kapi", new(12, 6, 78), new(0, 2.5f, 54));
                    await Bak("savas_sur", new(-22, 12, 84), new(4, 2, 54));
                }
                ui.Hud.Visible = true;
                CameraRig.Instance.MakeCurrent();
            }
        }
        cam.QueueFree();
        await Shot("savas_ekran");
        client.SendChat(ChatChannel.ChatLocal, "/kale bitir");
        for (int i = 0; i < 100 && !ui.Hud.KaleBitti.Visible; i++) await Wait(0.1);
        await Wait(1);
        await Shot("savas_sonuc");
    }

    /// Kaleye göre yer: açı (derece), uzaklık, yana kayma, yükseklik.
    static Vector3 Yon2(float aci, float r, float yan, float y)
    {
        float a = Mathf.DegToRad(aci);
        var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        return n * r + Vector3.Up.Cross(n) * yan + Vector3.Up * y;
    }
}
