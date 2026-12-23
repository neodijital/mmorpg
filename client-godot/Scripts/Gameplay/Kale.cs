// Klan Kale Savaşı'nın istemcideki durumu (sunucu: server/internal/game/castle.go ve castle_war.go).
// Savaşta dostluk ırka değil klana bağlıdır: EntityInfo.team dolu oyuncular birbirine takım numarasıyla bakar.
// Takım renkleri dört tanedir ve her biri bayrakta kendi armasıyla gelir (rengi ayırt edemeyen armadan tanısın).
//   KaleSahnesi.cs (surlar, kapılar, sancaklar, halkalar), KalePanel.cs (puan şeridi), KalePencere.cs (kayıt, kadro).

using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public static class Kale
{
    static GameClient Client => NetworkManager.Instance?.Client;

    /// Kalenin yerleşimi (giriş verisiyle gelir; eski sunucuda null).
    public static CastleLayout Yer => Client?.Data?.Castle;
    /// Savaşın son durumu; savaşta değilken null.
    public static CastleState Durum => Client?.Castle;
    public static bool Savasta => Client?.InCastle ?? false;
    public static int Takimim => Durum?.MyTeam ?? 0;

    /// Takım renkleri: kızıl, lacivert, zümrüt, altın (sancak bezi). 0: sahipsiz.
    static readonly Color[] Bez =
    {
        new(0.42f, 0.40f, 0.37f), new(0.50f, 0.045f, 0.05f), new(0.05f, 0.13f, 0.44f), new(0.03f, 0.29f, 0.14f), new(0.40f, 0.205f, 0.018f),
    };
    /// Aynı renklerin yazı ve göstergede okunan açık hâli.
    static readonly Color[] Yazi =
    {
        new(0.80f, 0.78f, 0.72f), new(1f, 0.42f, 0.36f), new(0.47f, 0.68f, 1f), new(0.42f, 0.88f, 0.53f), new(1f, 0.80f, 0.33f),
    };

    static int Sira(int takim) => takim >= 1 && takim <= 4 ? takim : 0;
    public static Color BezRengi(int takim) => Bez[Sira(takim)];
    public static Color Renk(int takim) => Yazi[Sira(takim)];

    public static CastleTeam Takim(int id)
    {
        var d = Durum;
        if (d != null) foreach (var t in d.Teams) if (t.Id == id) return t;
        return null;
    }

    public static string TakimAdi(int id) => Takim(id)?.Name ?? "";

    /// İki oyuncu savaşta aynı klandan mı. İkisinden biri savaşta değilse null: ırka bakılır.
    public static bool? Dost(int a, int b) => a == 0 && b == 0 ? null : a == b;

    /// Oyuncu e bize dost mu: savaşta klan, başka yerde ırk.
    public static bool Dostum(RemoteEntity e)
    {
        if (Dost(e.Team, Takimim) is { } d) return d;
        var my = Client?.World?.Character?.Faction ?? Faction.None;
        return my == Faction.None || e.Faction == Faction.None || e.Faction == my;
    }

    /// Savaşta vurulabilen kapı mı: kapalı ve tahtı biz tutmuyoruz.
    public static bool KapiVurulur(RemoteEntity e) =>
        e.TypeId == KapiTuru && !e.Dead && Durum is { Active: true, Phase: 1 } d && d.Throne.Owner != d.MyTeam;

    public const string KapiTuru = "kale_kapisi";

    // ---------------------------------------------------------------- yürüme (sunucudaki castleAllows'un eşi)

    static bool Icinde(CastleLayout l, int us, float x, float z)
    {
        if (us == 0) return x >= l.InnerMin.X && z >= l.InnerMin.Z && x <= l.InnerMax.X && z <= l.InnerMax.Z;
        if (us > l.Camps.Count) return false;
        var c = l.Camps[us - 1];
        float dx = x - c.X, dz = z - c.Z;
        return dx * dx + dz * dz <= l.CampRadius * l.CampRadius;
    }

    /// (x, z) kendi güvenli yerimiz mi (kamp ya da iç avlu): orada vuruşulmaz.
    public static bool Guvende(Vector3 p) => Savasta && Yer is { } l && Takim(Takimim) is { } t && Icinde(l, t.Base, p.X, p.Z);

    /// Savaşta bu adım atılabilir mi: kapalı kapı, başkasının kampı ve iç avlusu, başlamadan kamptan çıkış.
    public static bool Gecilir(Vector3 a, Vector3 b)
    {
        if (!Savasta || Yer is not { } l) return true;
        var d = Durum;
        var ben = Takim(d.MyTeam);
        if (ben == null) return true;
        if (d.Phase == 0 && Icinde(l, ben.Base, a.X, a.Z) && !Icinde(l, ben.Base, b.X, b.Z)) return false;
        foreach (var t in d.Teams)
            if (t.Id != ben.Id && Icinde(l, t.Base, b.X, b.Z) && !Icinde(l, t.Base, a.X, a.Z)) return false;
        if (d.Throne.Owner == d.MyTeam) return true;
        for (int i = 0; i < d.Gates.Count && i < l.GateAngles.Count; i++)
        {
            if (d.Gates[i].Open) continue;
            float r = Mathf.DegToRad(l.GateAngles[i]);
            var n = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
            var g = new Vector2(l.Center.X, l.Center.Z) + n * l.Apothem;
            var pa = new Vector2(a.X, a.Z) - g;
            var pb = new Vector2(b.X, b.Z) - g;
            float d0 = pa.Dot(n), d1 = pb.Dot(n);
            if (d0 >= 0 == d1 >= 0) continue;
            var m = pa.Lerp(pb, d0 / (d0 - d1));
            if (Mathf.Abs(m.X * n.Y - m.Y * n.X) <= l.GateHalf) return false;
        }
        return true;
    }
}
