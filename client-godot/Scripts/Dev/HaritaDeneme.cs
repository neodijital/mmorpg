// Harita, yol işareti, rehber ve önerilen dağılım denemesi (DevAutomation): --oto-test --tek-harita --harita-deneme --isim=<GM>
// (yerel sunucuyla). Yol işaretinin dört yönde yerini; haritada iki parmak, kaydırma ve dokunmayı; önerilen puan dağılımını;
// başka bölgedeki bir yere geçitten kesintisiz yürümeyi dener.

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task HaritaDeneme(GameUI ui, GameClient client)
    {
        for (int i = 0; i < 900 && (client.Rewards == null || client.Me == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        await Wait(1.5);
        var h = ui.Hud;
        void Sart(bool iyi, string ne)
        {
            GD.Print($"[OTO-TEST] {(iyi ? "iyi" : "HATALI")}: {ne}");
            if (!iyi) throw new Exception(ne);
        }
        async Task Bekle(Func<bool> oldu, double sn, string ne)
        {
            for (int i = 0; i < sn * 10 && !oldu(); i++) await Wait(0.1);
            Sart(oldu(), ne);
        }
        // En son bulunan: onay kutusu en üsttedir, aynı yazılı bir düğme arkasında olabilir (öneri kartındaki "Dağıt").
        async Task Bas(Node kok, string yazi, bool ilk = false)
        {
            var uygun = kok.FindChildren("*", "Button", true, false).OfType<Button>()
                .Where(x => !x.Disabled && x.IsVisibleInTree() && !x.IsQueuedForDeletion() && x.Text == yazi);
            var b = ilk ? uygun.FirstOrDefault() : uygun.LastOrDefault();
            Sart(b != null, $"\"{yazi}\" düğmesi var");
            b.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.3);
        }

        // ---- Yol işareti: ilk görev Kâhya; kamera döndükçe ekranda ya da kenarda, hep ekranın içinde ----
        await Bekle(() => h.YolOku.Yer != null, 5, "yol işareti göründü");
        bool kenar = false, icerde = false;
        for (int i = 0; i < 8; i++)
        {
            CameraRig.Instance.Yaw = i * 45;
            await Wait(0.7);
            (kenar, icerde) = (kenar || h.YolOku.Kenarda, icerde || !h.YolOku.Kenarda);
            Sart(new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size).Grow(-60).HasPoint(h.YolOku.Position), $"işaret ekranda ({h.YolOku.Position})");
            if (i % 2 == 0) await Shot("yol_isareti");
        }
        Sart(kenar && icerde, "işaret hem kenarda ok hem yerinde göründü");
        Settings.YolIsareti = false;
        await Wait(0.9);
        Sart(h.YolOku.Yer == null, "ayardan kapanıyor");
        Settings.YolIsareti = true;

        // ---- Harita dokunuşları ----
        var ben = LocalPlayer.Instance;
        h.WorldMap.Open();
        await Wait(0.4);
        var goz = h.WorldMap.Gorunum;
        var kare = goz.GetGlobalRect();
        void Parmak(int no, Vector2 p, bool bas) => Input.ParseInputEvent(new InputEventScreenTouch { Index = no, Position = Pencere(p), Pressed = bas });
        void Surukle(int no, Vector2 p) => Input.ParseInputEvent(new InputEventScreenDrag { Index = no, Position = Pencere(p) });
        Vector2 Pencere(Vector2 p) => GetViewport().GetScreenTransform() * p;
        var c = kare.GetCenter();
        float enUzak = goz.View.Size.X;
        Parmak(0, c - new Vector2(60, 0), true); Parmak(1, c + new Vector2(60, 0), true);
        for (int i = 1; i <= 10; i++) { Surukle(0, c - new Vector2(60 + i * 15, 0)); Surukle(1, c + new Vector2(60 + i * 15, 0)); await Wait(0.03); }
        Parmak(0, c - new Vector2(210, 0), false); Parmak(1, c + new Vector2(210, 0), false);
        await Wait(0.2);
        Sart(goz.View.Size.X < enUzak * 0.4f && h.WorldMap.Visible && !OtoYuruyus.Instance.Aktif, $"iki parmak yakınlaştırdı ({enUzak:0} m → {goz.View.Size.X:0} m), yürümedi");
        var orta = goz.View.GetCenter();
        Parmak(0, c, true);
        for (int i = 1; i <= 8; i++) { Surukle(0, c + new Vector2(i * 15, 0)); await Wait(0.03); }
        Parmak(0, c + new Vector2(120, 0), false);
        await Wait(0.2);
        Sart(goz.View.GetCenter().X < orta.X - 5 && h.WorldMap.Visible && !OtoYuruyus.Instance.Aktif, "tek parmak kaydırdı, yürümedi");
        await Shot("harita_parmak");
        Parmak(0, c, true); await Wait(0.05); Parmak(0, c, false);
        await Wait(0.3);
        Sart(!h.WorldMap.Visible && OtoYuruyus.Instance.Aktif, "dokununca oraya yürüyor");
        await Wait(1.5);
        await Shot("yuruyor");
        OtoYuruyus.Instance.Birak();

        // ---- Önerilen dağılım ----
        if (client.Me.FreePoints > 0)
        {
            int puan = client.Me.FreePoints;
            h.Stats.Open();
            await Wait(0.4);
            await Bas(h.Stats, "Önerilen dağılım");
            await Shot("onerilen");
            await Bas(ui, "Dağıt");
            await Wait(0.8);
            Sart(client.Me.FreePoints < puan, $"puan dağıldı: {puan} → {client.Me.FreePoints} ({string.Join(" ", client.Me.StatInfo.Select(s => s.Base))})");
            await Shot("dagildi");
            h.CloseWindows();
        }

        // ---- Rehberden Demirci'ye ----
        h.Rehber.Ac("yukseltme");
        await Wait(0.3);
        await Bas(h.Rehber, "Demirci'ye git");
        Sart(!h.Rehber.Visible && OtoYuruyus.Instance.Aktif, "rehber Demirci'ye yürütüyor");
        await Wait(1);

        // ---- Başka bölge: geçide yürü, geç, yol kendiliğinden sürsün ----
        int buradaki = GameDB.MapAt(ben.Position.X, ben.Position.Z).Id;
        var oteki = GameDB.Maps.First(m => m.Id != buradaki && m.Spawns.Count > 0 && m.Gates.Count > 0 && !m.Pvp);
        var kapi = new Vector2(oteki.Gates[0].Pos.X, oteki.Gates[0].Pos.Z);
        var bolge = oteki.Spawns.OrderBy(s => new Vector2(s.Center.X, s.Center.Z).DistanceTo(kapi)).First();
        var yer = new Vector2(bolge.Center.X, bolge.Center.Z);
        OtoYuruyus.Instance.YereGit(oteki.Id, yer, 20);
        await Bekle(() => h.Gates.Visible, 60, "geçide vardı, liste açıldı");
        await Wait(0.8);
        await Shot("gecit");
        await Bas(h.Gates, "Git", ilk: true);
        await Bekle(() => GameDB.MapAt(ben.Position.X, ben.Position.Z)?.Id == oteki.Id && !WorldBuilder.YuklemeEkraniAcik, 60, $"{oteki.Name} haritasına geçti");
        await Bekle(() => OtoYuruyus.Instance.Aktif, 10, "yol kendiliğinden sürdü");
        await Wait(2);
        await Shot("yol_surdu");
        await Bekle(() => !OtoYuruyus.Instance.Aktif, 60, "yürüyüş bitti");
        float kaldi = new Vector2(ben.Position.X, ben.Position.Z).DistanceTo(yer);
        Sart(kaldi < 25, $"bölgeye vardı ({kaldi:0} m)");
    }
}
