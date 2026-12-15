// Pazar meydanındaki oyuncu tezgâhı (pazar karakteri). Sunucu, pazarda ilanı olan her oyuncu için
// meydanda bir tezgâh kurar; oyuncu oyundan çıksa da tezgâh durur (server/internal/game/stalls.go).
// Görünüş: satıcının kendi sınıfındaki karakteri tezgâhın arkasında durur, önünde tahta tezgâh ve üstünde
// mallar, tepede renkli tente (renk satıcının adından: her tezgâh kendi renginde), önde tabela.
// Tezgâha dokununca o satıcının malları açılır (HudScreen.OpenStall).

using Godot;
using Mmo.Net.Proto;

public partial class StallView : Node3D
{
    /// Tentelerin renkleri; satıcının adından biri seçilir.
    static readonly Color[] Awnings =
    {
        new Color(0.78f, 0.2f, 0.18f), new Color(0.15f, 0.45f, 0.75f), new Color(0.2f, 0.6f, 0.3f),
        new Color(0.85f, 0.6f, 0.15f), new Color(0.55f, 0.25f, 0.6f), new Color(0.1f, 0.55f, 0.55f),
        new Color(0.8f, 0.35f, 0.55f), new Color(0.45f, 0.35f, 0.2f),
    };

    public float Height => 3.1f;
    public CharacterView Seller { get; private set; }

    Node3D _props;
    Label3D _sign;
    string _key;

    public void Setup(string sellerName, CharacterClass cls, string title, int listings, Faction race = Faction.First)
    {
        string key = $"{sellerName}|{cls}|{title}|{listings}|{race}";
        if (key == _key) return;
        _key = key;
        _props?.QueueFree();
        _props = new Node3D { Name = "Tezgah" };
        AddChild(_props);

        uint h = Hash(sellerName);
        var cloth = Awnings[h % Awnings.Length];
        var stripe = Mat.Solid(new Color(0.95f, 0.92f, 0.85f));
        var clothM = Mat.Solid(cloth);
        var wood = Mat.Solid(new Color(0.45f, 0.3f, 0.17f));
        var woodDark = Mat.Solid(new Color(0.32f, 0.21f, 0.12f));

        // Tezgâh (önde, +Z): tahta masa ve önünü örten kumaş.
        Mat.Part(_props, new BoxMesh { Size = new Vector3(2.4f, 0.12f, 0.9f) }, wood, new Vector3(0, 0.95f, 0.75f));
        Mat.Part(_props, new BoxMesh { Size = new Vector3(2.4f, 0.85f, 0.06f) }, clothM, new Vector3(0, 0.5f, 1.18f));
        foreach (int sx in new[] { -1, 1 })
            Mat.Part(_props, new BoxMesh { Size = new Vector3(0.1f, 0.9f, 0.8f) }, woodDark, new Vector3(sx * 1.15f, 0.45f, 0.75f));

        // Mallar: ilan sayısı kadar (en fazla 6) küçük sandık / küp / küre.
        var rng = new RandomNumberGenerator { Seed = h };
        int goods = Mathf.Clamp(listings, 1, 6);
        for (int i = 0; i < goods; i++)
        {
            float x = goods == 1 ? 0 : -0.9f + i * 1.8f / (goods - 1);
            var c = Color.FromHsv(rng.Randf(), 0.55f, 0.85f);
            Mesh m = (i % 3) switch
            {
                0 => new BoxMesh { Size = new Vector3(0.28f, 0.2f, 0.22f) },
                1 => new SphereMesh { Radius = 0.12f, Height = 0.24f },
                _ => new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.11f, Height = 0.3f },
            };
            Mat.Part(_props, m, Mat.Solid(c, 0.5f), new Vector3(x, 1.12f, 0.7f + (i % 2) * 0.12f));
        }

        // Tente: dört direk ve çizgili örtü.
        foreach (int sx in new[] { -1, 1 })
            foreach (float z in new[] { -0.6f, 1.15f })
                Mat.Part(_props, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 2.6f }, woodDark,
                    new Vector3(sx * 1.25f, 1.3f, z));
        for (int i = 0; i < 5; i++)
        {
            var mat = i % 2 == 0 ? clothM : stripe;
            float x = -1.12f + i * 0.56f;
            Mat.Part(_props, new BoxMesh { Size = new Vector3(0.56f, 0.04f, 2.0f) }, mat, new Vector3(x, 2.65f, 0.28f), new Vector3(-10, 0, 0));
        }
        // Tente saçağı (önde sarkan kısa kumaş)
        Mat.Part(_props, new BoxMesh { Size = new Vector3(2.8f, 0.3f, 0.03f) }, clothM, new Vector3(0, 2.38f, 1.28f));

        // Tabela: tentenin önünde, satıcının tabelası (yoksa "Tezgâh").
        var board = Mat.Part(_props, new BoxMesh { Size = new Vector3(1.7f, 0.42f, 0.05f) }, Mat.Solid(new Color(0.55f, 0.38f, 0.2f)),
            new Vector3(0, 2.0f, 1.32f));
        board.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _sign = new Label3D
        {
            Text = string.IsNullOrWhiteSpace(title) ? "Tezgâh" : title,
            FontSize = 40,
            OutlineSize = 8,
            PixelSize = 0.0045f,
            Modulate = new Color(1f, 0.93f, 0.7f),
            OutlineModulate = new Color(0.2f, 0.12f, 0.05f),
            Position = new Vector3(0, 2.0f, 1.36f),
            DoubleSided = false,
            VisibilityRangeEnd = 40f,
        };
        _sign.FitWithinBoard(1.6f);
        _props.AddChild(_sign);

        // Satıcı: tezgâhın arkasında, kendi sınıfının karakteri.
        if (Seller == null)
        {
            Seller = new CharacterView { Name = "Satici", Position = new Vector3(0, 0, -0.15f) };
            AddChild(Seller);
        }
        Seller.Setup(cls, race);
    }

    static uint Hash(string s)
    {
        uint h = 2166136261;
        foreach (char ch in s ?? "") h = (h ^ ch) * 16777619;
        return h;
    }
}

static class Label3DFit
{
    /// Uzun tabela yazısı tahtadan taşmasın: yazıyı tahtanın genişliğine sığacak kadar küçült.
    public static void FitWithinBoard(this Label3D l, float boardWidth)
    {
        int n = Mathf.Max(1, l.Text.Length);
        float approx = n * l.FontSize * 0.55f * l.PixelSize; // kabaca yazının metre cinsinden genişliği
        if (approx > boardWidth) l.PixelSize *= boardWidth / approx;
    }
}
