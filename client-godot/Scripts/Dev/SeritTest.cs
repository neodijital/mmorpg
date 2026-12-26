// Skill film şeridi (DevAutomation): --oto-test --serit (sunucusuz, --fixed-fps 60 ile çalıştır)
//   Her skill gerçek oyun akışıyla (WorldView'a sahte WorldUpdate: casts, combat, areas, arrows) oynar; klip, efekt ve
//   vuruş anı kare kare tek görüntüde yan yana durur. Animasyon ya da efekt değişince önce/sonra bakmak için.
//   --sinif=savasci,cevik,okcu,buyucu,saglikci   --skill=kod1,kod2 ("vurus": normal saldırı, "olum", "darbe")
//   --elf   --kamera=arka|yan|yakin   --anlar=0.1,0.2,...   --hedef=<canavar kodu,...> ("darbe" ile yaratık saldırıları)   --kos (koşarken kullanır)
//   --kritik (vuruş kritik)   --oldur (vuruş hedefi öldürür)

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task SeritTest()
    {
        string siniflar = "savasci,cevik,okcu,buyucu,saglikci", skiller = null, kamera = "yan", hedefler = "ork_savascisi";
        var anlar = new[] { 0.05f, 0.12f, 0.2f, 0.28f, 0.36f, 0.45f, 0.55f, 0.7f, 0.85f, 1.05f, 1.3f, 1.7f };
        var irk = Faction.First;
        bool kos = false;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--sinif=")) siniflar = a["--sinif=".Length..];
            else if (a.StartsWith("--skill=")) skiller = a["--skill=".Length..];
            else if (a.StartsWith("--kamera=")) kamera = a["--kamera=".Length..];
            else if (a.StartsWith("--hedef=")) hedefler = a["--hedef=".Length..];
            else if (a.StartsWith("--anlar=")) anlar = a["--anlar=".Length..].Split(',').Select(x => x.ToFloat()).ToArray();
            else if (a == "--elf") irk = Faction.Second;
            else if (a == "--kos") kos = true;
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GameUI.Instance.Visible = false;
        if (!GameDB.Ready && !DunyaOnbellek.Yukle()) throw new Exception("önbellekte oyun verisi yok");
        YetenekleriOku();
        RenderingServer.RenderLoopEnabled = false;
        await WorldBuilder.DevYukle(1);
        const float X = 540, Z = 640;   // Çayırlar'da kalenin dışında açık çimen
        MapDef harita = null;
        foreach (var x in GameDB.Maps) if (x.Id == 1) harita = x;
        float ox = harita.Min.X + X, oz = harita.Min.Z + Z;
        if (LocalPlayer.Instance != null) LocalPlayer.Instance.Visible = false;
        FxOmur.DevSinirsiz = true;
        var odak = new Node3D { Name = "SeritOdak" };
        GetTree().Root.AddChild(odak);
        odak.GlobalPosition = new Vector3(ox, WorldBuilder.GroundHeight(ox, oz), oz);
        CameraRig.Instance.Target = odak;
        CameraRig.Instance.ProcessMode = ProcessModeEnum.Disabled;
        var cam = new Camera3D { Fov = kamera == "arka" ? 60 : 42, Far = 400 };
        GetTree().Root.AddChild(cam);
        cam.MakeCurrent();
        var dunya = WorldView.Instance;
        if (dunya == null) { dunya = new WorldView { Name = "SeritDunya" }; GetTree().Root.AddChild(dunya); }
        double saat = 1000;
        CharacterView.DevSaat = saat;
        GetTree().ProcessFrame += () => CharacterView.DevSaat = saat += 1.0 / 60;
        uint tick = 1;
        uint kimlik = 1000;

        bool kritik = Array.IndexOf(OS.GetCmdlineUserArgs(), "--kritik") >= 0, oldur = Array.IndexOf(OS.GetCmdlineUserArgs(), "--oldur") >= 0;
        foreach (var sinif in siniflar.Split(','))
        {
            var cls = sinif switch { "savasci" => CharacterClass.ClassWarrior, "buyucu" => CharacterClass.ClassMage, "saglikci" => CharacterClass.ClassPriest, _ => CharacterClass.ClassRogue };
            bool yay = sinif == "okcu";
            string silah = "kahraman_" + cls switch { CharacterClass.ClassWarrior => "alp", CharacterClass.ClassMage => "kam", CharacterClass.ClassPriest => "otaci", _ => "akinci" } + (yay ? "_yayi" : "_silahi");
            var liste = new List<string>();
            foreach (var sk in GameDB.Onizleme.Skills)
            {
                if (sk.Class != cls || yay != (sk.WeaponKind == "yay") && cls == CharacterClass.ClassRogue && sk.WeaponKind != "") continue;
                liste.Add(sk.Id);
            }
            foreach (var sk in GameDB.Onizleme.Skills) if (sk.Id.StartsWith("duello_")) liste.Add(sk.Id);
            liste.Insert(0, "vurus"); liste.Add("darbe"); liste.Add("olum"); if (skiller?.Contains("seviye") == true) liste.Add("seviye"); if (skiller?.Contains("ceset") == true) liste.Add("ceset");
            foreach (var hedefKod in hedefler.Split(','))
            foreach (var kod in liste)
            {
                if (skiller != null && !skiller.Split(',').Contains(kod)) continue;
                var sk = GameDB.Skill(kod);
                float atla = kod switch { "atilim" => 5.4f, "duello_atilis" => 5.6f, "arkadan_vurus" => 8.4f, "geri_sicrama" => -6f, "kacis_atisi" => -5f, "isinlanma" => 10f, _ => 0f };   // sunucunun skillMove'u
                bool uzak = yay || cls == CharacterClass.ClassMage && kod != "vurus" && kod != "donduran_dokunus" || sk != null && sk.Range > 4f;
                bool dost = sk != null && (sk.Kind is "iyilestirme" or "guclendirme" or "diriltme" or "hareket");
                if (kod == "darbe") uzak = ElementFx.YaratikAtis(hedefKod).tur != ElementFx.YaratikAtisi.Yok;
                if (kod.StartsWith("duello_")) uzak = kod == "duello_atilis";
                float d = uzak ? 7f : 1.9f;
                uint ben = ++kimlik, o = ++kimlik;
                Vec2 V(float x, float z) => new() { X = x, Z = z };
                EntityInfo Kisi(uint id, float x, float z, float yon, bool olu = false)
                {
                    var e = new EntityInfo { EntityId = id, Kind = 1, Name = "", Class = cls, Faction = irk, Level = 60, Position = V(x, z), Yaw = yon, Hp = 1000, MaxHp = 1000, Weapon = silah, Dead = olu };
                    foreach (var (yer, ad) in new[] { (EquipSlot.EquipArmor, "zirhi"), (EquipSlot.EquipGloves, "eldiveni"), (EquipSlot.EquipBoots, "cizmesi") })
                        e.Gear.Add(new EquippedItem { Slot = yer, ItemId = silah[..(silah.LastIndexOf('_') + 1)] + ad });
                    return e;
                }
                var u = new WorldUpdate { Tick = tick++ };
                u.Spawns.Add(Kisi(ben, ox, oz, 90));
                bool hedefVar = !dost || kod is "diriltme" or "sifa" or "kutsama" or "isik_kalkani";
                if (dost && hedefVar) u.Spawns.Add(Kisi(o, ox + 3f, oz, 270, kod == "diriltme"));
                else if (hedefVar) u.Spawns.Add(new EntityInfo { EntityId = o, Kind = 3, Name = "", TypeId = hedefKod, Level = 40, Position = V(ox + d, oz), Yaw = 270, Hp = 1000, MaxHp = 1000 });
                dunya.DevGuncelle(u);
                dunya.TryGet(ben, out var kisi);
                for (int i = 0; i < 40; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                // Kamera
                float orta = hedefVar ? (dost ? 1.5f : d * 0.5f) : 0f;
                if (atla < 0f || !hedefVar) orta = atla * 0.5f;
                var yer = new Vector3(ox, WorldBuilder.GroundHeight(ox, oz), oz);
                if (kamera == "arka")
                {
                    cam.GlobalPosition = yer + new Vector3(-5.4f, 2.7f, 0.9f);
                    cam.LookAt(yer + new Vector3(2, 1.4f, 0));
                }
                else
                {
                    float uz = kamera == "yakin" ? 3.4f : Mathf.Max(5.2f, d * 1.05f);
                    if (atla != 0f) uz = 12f;
                    if (sk != null && sk.Area is "yer" or "kendi_cevresi" && kamera != "yakin") uz = 7.5f;
                    cam.GlobalPosition = yer + new Vector3(kamera == "yakin" ? 0.9f : orta, uz * 0.26f + 0.9f, uz);
                    cam.LookAt(yer + new Vector3(kamera == "yakin" ? 0.3f : orta, 1.15f, 0));
                }
                // Isınma: birkaç kare çizilsin (dokular, gölgelendiriciler).
                RenderingServer.RenderLoopEnabled = true;
                for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                RenderingServer.RenderLoopEnabled = false;

                // Sunucunun göndereceği paket: aynı tick'te cast + vuruş (+ alan/ok).
                u = new WorldUpdate { Tick = tick++ };
                string sid = kod == "vurus" ? "" : kod;
                float hx = ox + (hedefVar && !dost ? d : dost && hedefVar ? 3f : 0f);
                if (kod == "olum") u.Hps.Add(new EntityHp { EntityId = ben, Hp = 0, MaxHp = 1000, Dead = true });
                else if (kod == "seviye") { var e = Kisi(ben, ox, oz, 90); e.Level = 61; u.Spawns.Add(e); }
                else if (kod == "ceset") u.Hps.Add(new EntityHp { EntityId = o, Hp = 0, MaxHp = 1000, Dead = true });
                else if (kod == "darbe") u.Combat.Add(new CombatEvent { AttackerId = o, TargetId = ben, Amount = 120, Kind = CombatKind.Hit });
                else
                {
                    if (sid != "") u.Casts.Add(new SkillCast { CasterId = ben, SkillId = sid, TargetId = sk.Area is "yer" or "kendi_cevresi" ? 0 : hedefVar ? o : ben });
                    if (sk?.Area == "yer") u.Areas.Add(new AreaCast { CasterId = ben, SkillId = sid, Center = V(hx, oz) });
                    if (yay && (sk == null || sk.Kind == "hasar"))
                        for (int i = 0, n = Math.Max(1, sk?.ArrowCount ?? 1); i < n; i++)
                        {
                            float aci = Mathf.DegToRad((i - (n - 1) / 2f) * (n > 1 ? sk.FanAngle / (n - 1) : 0f));
                            u.Arrows.Add(new ArrowShot { CasterId = ben, SkillId = sid, From = V(ox, oz), To = V(ox + Mathf.Cos(aci) * 21, oz + Mathf.Sin(aci) * 21), TargetId = i == n / 2 ? o : 0 });
                        }
                    if (atla != 0f) u.Moves.Add(new EntityMove { EntityId = ben, Position = V(ox + atla, oz), Yaw = kod == "arkadan_vurus" ? 270 : 90 });
                    if (sk == null || sk.Kind == "hasar") u.Combat.Add(new CombatEvent { AttackerId = ben, TargetId = o, SkillId = sid, Amount = 420, Kind = kritik ? CombatKind.Crit : CombatKind.Hit });
                    else if (sk.Kind is "iyilestirme" or "diriltme") u.Combat.Add(new CombatEvent { AttackerId = ben, TargetId = hedefVar ? o : ben, SkillId = sid, Amount = 420, Kind = CombatKind.Heal });
                }
                if (oldur && u.Combat.Count > 0) u.Hps.Add(new EntityHp { EntityId = o, Hp = 0, MaxHp = 1000, Dead = true });
                Engine.TimeScale = 1;
                WorldView.DevBen = ben;   // vuruş senin: vurulanın parlaması ve kritik ışığı görünsün
                dunya.DevGuncelle(u);
                double bas = saat;
                double vurus = kisi.View.VurusAni(sid);
                Image sayfa = null;
                int k = 0, sut = 4;
                int kare = 0;
                bool gitti = false;
                while (k < anlar.Length)
                {
                    if (kod == "ceset" && !gitti && saat - bas >= 1.5)   // sunucu cesedi kaldırır, 1,5 sn sonra yenisi doğar
                    {
                        gitti = true;
                        var c = new WorldUpdate { Tick = tick++ };
                        c.Despawns.Add(o);
                        dunya.DevGuncelle(c);
                    }
                    if (kod == "ceset" && gitti && saat - bas >= 3.0 && !dunya.TryGet(o, out _))
                    {
                        var c = new WorldUpdate { Tick = tick++ };
                        c.Spawns.Add(new EntityInfo { EntityId = o, Kind = 3, Name = "", TypeId = hedefKod, Level = 40, Position = V(ox + d, oz), Yaw = 270, Hp = 1000, MaxHp = 1000 });
                        dunya.DevGuncelle(c);
                    }
                    // Koşarken: 10 Hz konum paketleri (4,75 m/sn), kamera yanında gider.
                    if (kos && kare++ % 6 == 0)
                    {
                        var m = new WorldUpdate { Tick = tick++ };
                        m.Moves.Add(new EntityMove { EntityId = ben, Position = V(ox + kare / 60f * 4.75f, oz), Yaw = 90, Moving = true });
                        dunya.DevGuncelle(m);
                    }
                    if (kos) cam.GlobalPosition = kisi.GlobalPosition + new Vector3(0.4f, 1.6f, 4.2f);
                    bool al = saat - bas >= anlar[k] - 0.009;
                    RenderingServer.RenderLoopEnabled = al;
                    if (al)
                    {
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        var g = GetViewport().GetTexture().GetImage();
                        g.Convert(Image.Format.Rgb8);
                        int w = g.GetWidth(), h = g.GetHeight();
                        sayfa ??= Image.CreateEmpty(w * sut, h * ((anlar.Length + sut - 1) / sut), false, Image.Format.Rgb8);
                        sayfa.BlitRect(g, new Rect2I(0, 0, w - 2, h - 2), new Vector2I(k % sut * w, k / sut * h));
                        k++;
                        RenderingServer.RenderLoopEnabled = false;
                    }
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
                string dosya = $"{_out}/{(kod is "darbe" or "ceset" && hedefKod != "ork_savascisi" ? hedefKod.Replace('_', '-') : sinif)}_{(irk == Faction.Second ? "elf" : "insan")}_{kod}_{kamera}.jpg";
                sayfa.SaveJpg(dosya, 0.88f);
                GD.Print($"[OTO-TEST] şerit {sinif}/{kod}: vuruş anı {(vurus > 0 ? vurus - bas : 0):0.00} sn, klip {sk?.Anim} → {dosya}");
                u = new WorldUpdate { Tick = tick++ };
                u.Despawns.Add(ben); u.Despawns.Add(o);
                dunya.DevGuncelle(u);
                for (int i = 0; i < 90; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        RenderingServer.RenderLoopEnabled = true;
        CharacterView.DevSaat = null;
        GD.Print("[OTO-TEST] BAŞARILI");
        GetTree().Quit();
    }

    /// Önbellekteki skill'lerin anim alanı eski kalmış olabilir: depodaki yetenekler.yaml'dan tazelenir.
    static void YetenekleriOku()
    {
        // Giriş önbelleğinde eşya yok: Titan setleri esyalar.yaml'dan. Sözlük yeni veri nesnesinde yeniden kurulsun diye kopya.
        GameDB.Onizleme = GameDB.Onizleme.Clone();
        var esyalar = new List<ItemDef>();
        foreach (var line in System.IO.File.ReadAllLines(ProjectSettings.GlobalizePath("res://") + "../server/data/esyalar.yaml"))
        {
            if (!line.Contains("{ kod: kahraman_") || !line.Contains("model:")) continue;
            string Al(string k)
            {
                int i = line.IndexOf(" " + k + ": ", StringComparison.Ordinal);
                if (i < 0) return "";
                i += k.Length + 3;
                return line[i..line.IndexOfAny(new[] { ',', '}' }, i)].Trim().Trim('"');
            }
            esyalar.Add(new ItemDef { Id = Al("kod"), Type = Al("tur"), Model = Al("model"), Color = Al("renk"), WeaponKind = Al("silah_turu"), ReqStat = SartStat(line) });
        }
        foreach (var e in esyalar) if (GameDB.Onizleme.Items.All(i => i.Id != e.Id)) GameDB.Onizleme.Items.Add(e);
        static string SartStat(string l)
        {
            int i = l.IndexOf("stat_sarti: { ", StringComparison.Ordinal);
            return i < 0 ? "" : l[(i + 14)..l.IndexOf(':', i + 14)].Trim();
        }
        string yaml = ProjectSettings.GlobalizePath("res://") + "../server/data/yetenekler.yaml";
        SkillDef cur = null;
        foreach (var line in System.IO.File.ReadAllLines(yaml))
        {
            var t = line.Trim();
            if (t.StartsWith("- kod:"))
            {
                string id = t["- kod:".Length..].Split('#')[0].Trim();
                cur = GameDB.Onizleme.Skills.FirstOrDefault(s => s.Id == id);
                if (cur == null) GD.Print("[OTO-TEST] önbellekte olmayan skill: " + id);
            }
            else if (cur != null && t.StartsWith("anim:")) cur.Anim = t["anim:".Length..].Split('#')[0].Trim();
        }
    }
}
