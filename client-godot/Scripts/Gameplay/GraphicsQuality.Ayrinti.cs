// Ayrıntılı grafik ayarları (Menü → Ayarlar → Ayrıntılı ayarlar; Yavuz, 24.12.2026): hazır kademe temel kalır, oyuncu
// istediği satırı tek tek değiştirir. Örnek: Orta kademe + gölge kapalı.
//   - Bir satırın seçenekleri değerini yine kademe tablosundan (Profiller) kopyalar: tabloya dokunan burayı da günceller.
//     Tabloya yeni alan eklenince bir satırın Kopyala'sına da eklenir (--grafik-ayrinti denemesi unutulanı bulur).
//   - Kayıtta yalnız kademeden farklı satırlar durur (Settings.GrafikOzel). Hazır kademe seçilince hepsi silinir.
//   - Akıcılık koruması ve ısınma sınırı bunun üstünde çalışır: geçici azaltır, seçimi değiştirmez.
//   - Fotoğraf modu, ilk giriş ölçümü ve görsel ölçüm kademeyi olduğu gibi dener (Apply(Level)): özel seçim o sırada yok.
// Kare hızı sınırı (Settings.FpsSiniri) kademeden bağımsızdır, kademe değişince kalır.

using System;
using Godot;

public static partial class GraphicsQuality
{
    /// Ayrıntılı ayarların bir satırı.
    public sealed class Satir
    {
        public string Kod, Ad, Not;
        public string[] Secenekler;
        /// Profile seçeneği yazar.
        public Action<Profil, int> Yaz;
        /// Kademenin kendi değeri hangi seçenek (-1: hiçbiri).
        public Func<Profil, Level, int> Kademeden = (_, q) => (int)q;
    }

    static readonly float[] Olcekler = { 0.7f, 0.8f, 0.85f, 1f };

    static Satir UcKademe(string kod, string ad, string not, string ilk, string son, Action<Profil, Profil> kopyala) => new()
    {
        Kod = kod, Ad = ad, Not = not, Secenekler = new[] { ilk, "Orta", son },
        Yaz = (p, i) => kopyala(p, Profiller[i]),
    };

    public static readonly Satir[] Satirlar =
    {
        new Satir
        {
            Kod = "cozunurluk", Ad = "Çözünürlük", Not = "Kasarsa ilk bunu düşür",
            Secenekler = Array.ConvertAll(Olcekler, o => $"%{o * 100:0}"),
            Yaz = (p, i) => p.Olcek3D = Olcekler[i],
            Kademeden = (p, _) => Array.FindIndex(Olcekler, o => Mathf.IsEqualApprox(o, p.Olcek3D)),
        },
        UcKademe("golge", "Gölgeler", "Telefonu en çok yoran ayarlardan", "Kapalı", "Yüksek", (p, k) =>
        {
            p.Golge = k.Golge; p.GolgeParca = k.GolgeParca; p.GolgeMesafe = k.GolgeMesafe; p.YaratikGolge = k.YaratikGolge; p.GolgeDokusu = k.GolgeDokusu;
            p.GolgeYumusak = k.GolgeYumusak; p.GolgeGecis = k.GolgeGecis; p.KumeGolge = k.KumeGolge;
        }),
        new Satir
        {
            Kod = "kenar", Ad = "Kenar yumuşatma", Not = "Kapalıyken kenarlar tırtıklı görünür",
            Secenekler = new[] { "Kapalı", "Açık" },
            Yaz = (p, i) => p.Msaa = i == 1,
            Kademeden = (p, _) => p.Msaa ? 1 : 0,
        },
        UcKademe("efekt", "Efektler", "Skill ve hava parçacıkları", "Az", "Çok", (p, k) =>
        {
            p.Efekt = k.Efekt; p.HavaParcacik = k.HavaParcacik;
        }),
        UcKademe("doga", "Çimen ve süsler", "Sıklığı ve ne kadar uzaktan görüneceği", "Az", "Çok", (p, k) =>
        {
            p.SusKucuk = k.SusKucuk; p.SusAgac = k.SusAgac; p.SusKenar = k.SusKenar;
            p.KumeOran = k.KumeOran; p.KumeKucukler = k.KumeKucukler;
            p.CimenSiklik = k.CimenSiklik; p.CimenMesafe = k.CimenMesafe; p.CimenYaprak = k.CimenYaprak; p.CimenAyrinti = k.CimenAyrinti;
        }),
        UcKademe("isik", "Işık ve sis", "Parlama, ışık huzmeleri, sis", "Az", "Çok", (p, k) =>
        {
            p.YukseklikSisi = k.YukseklikSisi; p.GunesParlama = k.GunesParlama; p.HavaPerspektif = k.HavaPerspektif;
            p.Huzme = k.Huzme; p.Glow = k.Glow; p.Debanding = k.Debanding;
        }),
        UcKademe("ayrinti", "Karakter ve zemin", "Zırh ve zemin dokusunun ayrıntısı", "Az", "Çok", (p, k) =>
        {
            p.MalzemeAyrinti = k.MalzemeAyrinti; p.KarakterAyrinti = k.KarakterAyrinti; p.ZeminNormal = k.ZeminNormal; p.Aniso = k.Aniso; p.LodEsik = k.LodEsik;
            p.YuruyusKatmani = k.YuruyusKatmani; p.Keskin = k.Keskin;
        }),
    };

    static int[] _ozel;         // satır başına seçim, -1 kademeden
    static bool _ozelYok;       // son Apply kademeyi olduğu gibi denedi
    static Profil _ozelAsil, _ozelProfil;

    static int[] Ozel => _ozel ??= Array.ConvertAll(Satirlar, s =>
    {
        int v = Settings.GrafikOzel(s.Kod);
        return v < s.Secenekler.Length ? v : -1;
    });

    /// Kademeden farklı satır sayısı.
    public static int OzelSayisi
    {
        get
        {
            int n = 0;
            foreach (int v in Ozel) if (v >= 0) n++;
            return n;
        }
    }

    /// Satırda şu an seçili seçenek (oyuncunun seçimi, yoksa kademeninki).
    public static int Secili(int satir) =>
        Ozel[satir] >= 0 ? Ozel[satir] : Satirlar[satir].Kademeden(Profiller[(int)Current], Current);

    /// Satır kademeden farklı mı?
    public static bool OzelMi(int satir) => Ozel[satir] >= 0;

    /// Oyuncu satırda bir seçenek seçti: kaydedilir ve hemen uygulanır. Kademenin kendi değeri seçilirse satır kademeye döner.
    public static void OzelSec(int satir, int secenek)
    {
        var s = Satirlar[satir];
        Ozel[satir] = s.Kademeden(Profiller[(int)Current], Current) == secenek ? -1 : secenek;
        Settings.SetGrafikOzel(s.Kod, Ozel[satir]);
        _ozelAsil = null;
        Set(Current, ozelKalsin: true);   // kademeyi de kaydeder: ilk giriş ölçümü artık onu değiştirmez
    }

    static void OzelSil()
    {
        for (int i = 0; i < Ozel.Length; i++)
        {
            if (Ozel[i] < 0) continue;
            Ozel[i] = -1;
            Settings.SetGrafikOzel(Satirlar[i].Kod, -1);
        }
        _ozelAsil = null;
    }

    /// Kademe değerleri + oyuncunun satırları.
    static Profil Ozellestir(Profil p)
    {
        if (_ozelYok || OzelSayisi == 0) return p;
        if (_ozelAsil == p) return _ozelProfil;
        var o = p.Kopya();
        for (int i = 0; i < Satirlar.Length; i++)
            if (Ozel[i] >= 0) Satirlar[i].Yaz(o, Ozel[i]);
        _ozelAsil = p;
        return _ozelProfil = o;
    }

    // ------------------------------------------------------------ kare hızı sınırı

    /// Seçilebilen kare hızları: 60'ın üstü yalnız ekran o hızda çalışıyorsa.
    public static readonly int[] FpsSecenekleri = { 30, 60, 90, 120 };

    public static bool FpsSecilebilir(int fps) => fps <= 60 || fps == Settings.FpsSiniri || DisplayServer.ScreenGetRefreshRate() >= fps - 2;

    /// Kare hızı sınırını kaydeder ve uygular. İlk giriş ölçümü sürüyorsa ölçüm bitince geçerli olur.
    public static void FpsSec(int fps)
    {
        Settings.FpsSiniri = fps;
        if (GrafikIzleyici.Instance?.OlcumAktif == true || PilEkrani.Acik) return;
        GrafikIzleyici.Instance?.AkiciSifirla();
        Engine.MaxFps = EtkinFps;
    }
}
