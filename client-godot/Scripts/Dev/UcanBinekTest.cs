// Uçan binek denemesi (MountView.Ucus.cs), sunucusuz: --oto-test --ucan-binek[=model] (varsayılan ejderha)
// Durma, yürüme, kalkış, uçuş (yandan, önden, arkadan), dönüş, iniş. Saat kare başına 1/60 sn: --fixed-fps 60 ile çalıştır.

using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task UcanBinekTest(string arg)
    {
        string model = arg.Contains('=') ? arg[(arg.IndexOf('=') + 1)..] : "ejderha";
        FxOmur.DevSinirsiz = true;
        await Wait(0.5);
        GameUI.Instance.Visible = false;
        var sahne = new Node3D { Name = "Vitrin", Position = new Vector3(0, 400, 0) };
        GetTree().Root.AddChild(sahne);
        sahne.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(400, 400), Material = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.45f, 0.3f) } },
        });
        var v = new CharacterView { Name = "Binici" };
        sahne.AddChild(v);
        v.Setup(CharacterClass.ClassWarrior, Faction.First);
        v.SetWeaponLook("kilic_titan", null, false);
        v.SetMount(model);
        var cam = new Camera3D { Fov = 38 };
        sahne.AddChild(cam);
        cam.MakeCurrent();
        float aci = 0f;

        await Yuru(20, 0f, 0f, new Vector3(5f, 2.6f, 5f), "durma");
        await Yuru(20, 0f, 0f, new Vector3(1.5f, 2.6f, -6f), "durma_arka");
        await Yuru(50, 2.2f, 0f, new Vector3(7f, 2.6f, 1f), "yurume");
        await Yuru(42, 9.6f, 0f, new Vector3(8f, 2.6f, 1f), "kalkis");
        await Yuru(60, 9.6f, 0f, new Vector3(8f, 2.6f, 1f), "ucus_yan");
        await Yuru(30, 9.6f, 0f, new Vector3(2.5f, 2.4f, 8f), "ucus_on");
        await Yuru(30, 9.6f, 0f, new Vector3(0f, 6f, -9f), "ucus_arka");
        await Yuru(30, 9.6f, 1.6f, new Vector3(0f, 5f, -9f), "donus");
        await Yuru(60, 9.6f, 0f, new Vector3(8f, 2.6f, 1f), "suzulme");
        await Yuru(16, 0f, 0f, new Vector3(8f, 2.6f, 1f), "inis");
        await Yuru(60, 0f, 0f, new Vector3(5f, 2.6f, 5f), "konmus");
        GetTree().Quit();

        // kare kadar ilerler; hiz m/sn, donus rad/sn; kamera bineğe göre durur. Sonunda görüntü alır.
        async Task Yuru(int kare, float hiz, float donus, Vector3 goz, string ad)
        {
            for (int f = 0; f < kare; f++)
            {
                aci += donus / 60f;
                v.Rotation = new Vector3(0, aci, 0);
                v.Position += v.Basis.Z * hiz / 60f;
                cam.Position = v.Position + v.Basis * goz;
                cam.LookAt(v.GlobalPosition + new Vector3(0, 1.9f, 0));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            await Shot("ucan_" + ad);
        }
    }
}
