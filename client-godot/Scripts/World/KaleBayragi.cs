// Kale Savaşı'nı kazanan klanın sancağı şehirde (Aurelia) bir hafta asılı kalır: güney kapısının iki kulesinde ve
// meydanın kuzeyinde iki direkte; direklerin arasında klanın adı. Kalenin sahibi yoksa hiçbiri görünmez.
// Sahip bilgisi girişte ve savaş bitince gelir (GameClient.OnCastleOwner). Sancak: KaleSahnesi ile aynı bez ve direk.

using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class KaleBayragi : Node3D
{
    static readonly Vector2 KapiBoy = new(2.0f, 5.0f), MeydanBoy = new(2.4f, 5.6f);
    // Bezin üst ortası ve baktığı yön. Kulelerin ön yüzü kapıya göre hafif dönük.
    static readonly (Vector3 ust, Vector3 yon)[] Kapi =
    {
        (new(525.9f, 9.2f, 556.35f), new(-0.26f, 0, 0.966f)), (new(542.6f, 9.4f, 557.45f), new(-0.2f, 0, 0.98f)),
    };
    static readonly Vector3 MeydanOrta = new(547f, 0, 421f);
    const float Aralik = 4.6f;

    Node3D _kok;
    ShaderMaterial[] _mat;
    Label3D _ad;

    public override void _Ready()
    {
        if (NetworkManager.Instance?.Client is not { } c) return;
        c.OnCastleOwner += Sahip;
        Sahip(c.CastleOwner);
    }

    public override void _ExitTree()
    {
        if (NetworkManager.Instance?.Client is { } c) c.OnCastleOwner -= Sahip;
    }

    public void Sahip(CastleOwner o)
    {
        bool var = o != null && o.Clan != "" && o.Color > 0;
        if (var && _kok == null) Kur();
        if (_kok == null) return;
        _kok.Visible = var;
        if (!var) return;
        foreach (var m in _mat)
        {
            m.SetShaderParameter("renk", Kale.BezRengi(o.Color).Darkened(0.35f));   // şehrin ışığı vadininkinden parlak
            m.SetShaderParameter("arma", o.Color);
        }
        _ad.Text = o.Clan;
        _ad.Modulate = Kale.Renk(o.Color);
    }

    ShaderMaterial Bez(Vector3 ust, Vector3 yon, Vector2 boy)
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/klan_sancak.gdshader") };
        mat.SetShaderParameter("boy", boy);
        mat.SetShaderParameter("gecis", 1f);
        yon = yon.Normalized();
        var b = new Basis(Vector3.Up.Cross(yon), Vector3.Up, yon);
        _kok.AddChild(new MeshInstance3D { Mesh = KaleSahnesi.Bez(boy), MaterialOverride = mat, Transform = new Transform3D(b, ust + yon * 0.09f), ExtraCullMargin = 1f, VisibilityRangeEnd = 320f });
        _kok.AddChild(new MeshInstance3D { Mesh = KaleSahnesi.Kol(), Transform = new Transform3D(b * Basis.FromScale(new Vector3(boy.X * 1.02f, 1.2f, 1.2f)), ust), VisibilityRangeEnd = 260f });
        return mat;
    }

    void Kur()
    {
        AddChild(_kok = new Node3D());
        _mat = new ShaderMaterial[4];
        for (int i = 0; i < 2; i++) _mat[i] = Bez(Kapi[i].ust, Kapi[i].yon, KapiBoy);
        for (int i = 0; i < 2; i++)
        {
            var dip = MeydanOrta + Vector3.Right * (i * 2 - 1) * Aralik;
            dip.Y = WorldBuilder.GroundHeight(dip.X, dip.Z) - 0.1f;
            _kok.AddChild(new MeshInstance3D { Mesh = KaleSahnesi.Direk(), Position = dip, Scale = new Vector3(1.15f, 8f, 1.15f), VisibilityRangeEnd = 320f });
            _mat[2 + i] = Bez(dip + new Vector3(0, 7.6f, 0.17f), Vector3.Back, MeydanBoy);
        }
        // Direklerin arasında iki satır: "Kalenin sahibi" ve klanın adı.
        Label3D Yazi(string s, int fs, float y, Color c)
        {
            var l = new Label3D
            {
                Text = s, FontSize = fs, OutlineSize = fs / 4, PixelSize = 0.011f, Modulate = c, OutlineModulate = new Color(0, 0, 0, 0.8f),
                Billboard = BaseMaterial3D.BillboardModeEnum.FixedY, VisibilityRangeEnd = 90f,
                Position = MeydanOrta + Vector3.Up * (WorldBuilder.GroundHeight(MeydanOrta.X, MeydanOrta.Z) + y),
            };
            _kok.AddChild(l);
            return l;
        }
        Yazi("Kalenin sahibi", 44, 6.0f, HudArt.Gold);
        _ad = Yazi("", 72, 5.2f, Colors.White);
    }
}
