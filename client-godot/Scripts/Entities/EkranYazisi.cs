// Dünyadaki bir noktaya bağlı yazılar (ad, unvan, klan, konuşma balonu, kontrol simgesi, hasar sayısı) ekranın kendi
// çözünürlüğünde, 3B görüntünün üstüne çizilir (Yavuz, 24.12.2026: Düşük'te adlar bulanıktı). Önceden Label3D'ydiler:
// 3B ölçek 0,67'ye, akıcılık koruması altında daha da aşağı inince yazı da aynı oranda bozuluyordu.
//   - Boy eskisiyle aynı: Label3D'nin FixedSize kuralı (uzaklıktan bağımsız, PikselBoy = PixelSize).
//   - Derinlik burada yok; duvar, kaya ve tepe arkasındaki ad KameraEngel ışını ve arazi yüksekliğiyle gizlenir.
//   - Yazı yalnız değişince çizilir, her karede yalnız yeri güncellenir.

using System;
using System.Collections.Generic;
using Godot;

/// Tek bir yazı kümesi. Sahibi sahnedeyken ve görünürken ekranda durur; sahibi silinince kendisi de silinir.
public partial class EkranYazisi : Node2D
{
    public const float PikselBoy = 0.0007f;   // Label3D.PixelSize karşılığı: 1 etiket pikselinin 1 m uzaklıktaki boyu (m)

    public Node3D Sahip;
    public float Yukari;             // sahibin bu kadar üstünde (m)
    public float Kaydir;             // ekranda yukarı kayma (etiket pikseli); değişince yeniden çizilmez
    public float Menzil = 45f;       // kameraya bundan uzakta çizilmez (m)
    public bool Engelli = true;      // duvar ve tepe arkasında gizlenir
    public Action<CanvasItem, float> Boya;   // (tuval, bir etiket pikselinin ekrandaki boyu)
    /// Çizecek bir şey var mı.
    public bool Dolu;

    internal float K;                // son çizimdeki piksel boyu
    internal bool Acik = true;       // önünde engel yok
    internal double Bak;             // engele yeniden bakılacak an
    internal float Alfa = -1f;
    internal int Sira = int.MinValue;
    internal bool Gorunen;           // Visible'ın kopyası: her karede motora sorulmasın
    internal double Uyku;            // uzakta ya da ekran dışında kapandı: bu ana kadar bakılmaz
    internal Vector2 Yer = new(float.NaN, 0);

    /// Karakter adları: kalabalıkta üst üste binenlerden yakındaki kalır, arkadaki solar (hedef ve kendi adın hep kalır).
    public Func<Vector2> AdBoyu;     // yazının boyu, etiket pikseli (null: seyreltilmez)
    public bool Oncelikli;
    internal bool Aday, Ortulu;      // ekranda ve önü açık · yakındaki bir ad örtüyor
    internal float Uzak;
    internal Vector2 Nokta;

    public override void _Draw() => Boya?.Invoke(this, K);

    /// İçerik değişti.
    public void Yenile(bool dolu)
    {
        Dolu = dolu;
        QueueRedraw();
    }

    // ------------------------------------------------------------ çizim yardımcıları (ölçüler etiket pikseli)

    public enum Dikey { Alt, Orta, Ust }   // yazının noktaya göre yeri: alt kenarı, ortası, üst kenarı noktada

    public static int Punto(int punto, float k) => Mathf.Max(6, Mathf.RoundToInt(punto * k));

    /// Yatayda ortalı, dış çizgili yazı. y: yukarı doğru kayma.
    public static void Yaz(CanvasItem ci, float k, string metin, int punto, int cizgi, Color renk, Color cizgiRengi,
        Dikey dikey = Dikey.Orta, float x = 0, float y = 0, float genislik = -1)
    {
        if (string.IsNullOrEmpty(metin)) return;
        var f = UiYazi.Kalin;
        int fs = Punto(punto, k);
        // Label3D'de OutlineSize iki yana toplam kalınlıktı; DrawStringOutline'da da öyle.
        int cz = Mathf.Max(1, Mathf.RoundToInt(cizgi * k));
        float g = genislik > 0 ? genislik * k : -1;
        var boy = g > 0 ? f.GetMultilineStringSize(metin, HorizontalAlignment.Center, g, fs)
                        : f.GetStringSize(metin, HorizontalAlignment.Left, -1, fs);
        if (g > 0) boy.X = g;
        float ust = dikey switch { Dikey.Alt => -boy.Y, Dikey.Orta => -boy.Y * 0.5f, _ => 0f } - y * k;
        var p = new Vector2(x * k - boy.X * 0.5f, ust + f.GetAscent(fs));
        if (g > 0)
        {
            ci.DrawMultilineStringOutline(f, p, metin, HorizontalAlignment.Center, g, fs, -1, cz, cizgiRengi);
            ci.DrawMultilineString(f, p, metin, HorizontalAlignment.Center, g, fs, -1, renk);
            return;
        }
        ci.DrawStringOutline(f, p, metin, HorizontalAlignment.Left, -1, fs, cz, cizgiRengi);
        ci.DrawString(f, p, metin, HorizontalAlignment.Left, -1, fs, renk);
    }

    static readonly Vector2[] Kenar = { new(-1, 0), new(1, 0), new(0, -1), new(0, 1) };

    /// Ortası (x, y yukarı) noktasında kare simge.
    public static void Simge(CanvasItem ci, float k, Texture2D doku, float boy, Color renk, float x, float y)
    {
        if (doku == null) return;
        float b = boy * k, g = Mathf.Max(1f, 2.5f * k);
        var r = new Rect2(x * k - b * 0.5f, -y * k - b * 0.5f, b, b);
        // Koyu kenar: açık gökyüzünün önünde de seçilsin (aynı doku, tek çizimde birleşir).
        var koyu = new Color(0, 0, 0, 0.6f * renk.A);
        foreach (var o in Kenar) ci.DrawTextureRect(doku, r with { Position = r.Position + o * g }, false, koyu);
        ci.DrawTextureRect(doku, r, false, renk);
    }
}

/// Bütün ekran yazılarının katmanı: 3B görüntünün üstünde, oyun arayüzünün (10) altında.
public partial class EkranYazilari : CanvasLayer
{
    static EkranYazilari _ben;
    readonly List<EkranYazisi> _hepsi = new();
    double _an;

    const double BakAralik = 0.2;      // engele bakma aralığı (sn)
    const double SeyrekAralik = 0.15;  // binen adlara bakma aralığı (sn)
    const float SeyrekGizle = 0.12f, SeyrekAc = 0.05f;   // örtülen pay: bundan çoksa gizlenir, bundan azsa geri gelir
    double _seyrekAn;
    readonly List<EkranYazisi> _adlar = new();
    readonly List<Rect2> _kutular = new();

    const double UykuSn = 0.1;         // görünmeyen yazıya yeniden bakma aralığı (sn)

    public static EkranYazisi Ekle(EkranYazisi y)
    {
        if (_ben == null || !IsInstanceValid(_ben))
        {
            _ben = new EkranYazilari { Name = "EkranYazilari", Layer = 1, ProcessPriority = 1000 };   // kamera ve varlıklardan sonra
            ((SceneTree)Engine.GetMainLoop()).Root.CallDeferred(Node.MethodName.AddChild, _ben);
        }
        y.Visible = false;
        y.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;   // simgeler 128 pikselden küçülür
        // Aynı anda beliren onlarca ad aynı karede ışın atmasın.
        y.Bak = _ben._an + _ben._hepsi.Count % 8 * (BakAralik / 8);
        _ben._hepsi.Add(y);
        _ben.AddChild(y);
        return y;
    }

    public override void _Process(double delta)
    {
        _an += delta;
        var vp = GetViewport();
        var cam = vp.GetCamera3D();
        var boy = vp.GetVisibleRect().Size;
        var kt = cam?.GlobalTransform ?? Transform3D.Identity;
        var ters = kt.AffineInverse();
        float odak = cam == null ? 1f : boy.Y * 0.5f / Mathf.Tan(Mathf.DegToRad(cam.Fov) * 0.5f);   // 1 m'nin 1 m uzakta ekrandaki boyu
        float k = odak * EkranYazisi.PikselBoy;
        float yakin = cam?.Near ?? 0.05f;
        // Yazı tam ekran pikseline otursun: harfler yarım pikselde yumuşamasın.
        float ekran = Mathf.Max(vp.GetScreenTransform().Scale.X, 0.01f);
        for (int i = _hepsi.Count - 1; i >= 0; i--)
        {
            var y = _hepsi[i];
            if (_an < y.Uyku) continue;
            y.Aday = false;
            if (!IsInstanceValid(y.Sahip))
            {
                _hepsi[i] = _hepsi[^1];
                _hepsi.RemoveAt(_hepsi.Count - 1);
                y.QueueFree();
                continue;
            }
            if (!y.Dolu || cam == null || !y.Sahip.IsVisibleInTree()) { Kapat(y); continue; }
            var dunya = y.Sahip.GlobalPosition + new Vector3(0, y.Yukari, 0);
            var p = ters * dunya;
            float uzak = -p.Z;
            if (uzak < yakin || p.LengthSquared() > y.Menzil * y.Menzil) { Kapat(y); y.Uyku = _an + UykuSn; continue; }
            var yer = new Vector2(boy.X * 0.5f + p.X / uzak * odak, boy.Y * 0.5f - p.Y / uzak * odak - y.Kaydir * k);
            // Ekranın epey dışındaysa çizme (en geniş yazı ~600 birim).
            if (yer.X < -300 || yer.X > boy.X + 300 || yer.Y < -100 || yer.Y > boy.Y + 200) { Kapat(y); y.Uyku = _an + UykuSn; continue; }
            if (y.Engelli && _an >= y.Bak)
            {
                y.Bak = _an + BakAralik;
                y.Acik = Acik(dunya, kt.Origin);
            }
            bool acik = y.Acik || !y.Engelli;
            if (y.AdBoyu != null) (y.Aday, y.Uzak, y.Nokta) = (acik, uzak, yer);
            float hedef = acik && !y.Ortulu ? 1f : 0f;
            float alfa = !y.Gorunen && y.Alfa < 0 ? hedef : Mathf.MoveToward(Mathf.Max(y.Alfa, 0f), hedef, (float)delta * 8f);
            if (alfa != y.Alfa) { y.Alfa = alfa; y.SelfModulate = new Color(1, 1, 1, alfa); }
            if (alfa <= 0f) { Goster(y, false); continue; }
            if (Mathf.Abs(y.K - k) > k * 0.01f) { y.K = k; y.QueueRedraw(); }
            yer = (yer * ekran).Round() / ekran;
            if (yer != y.Yer) y.Position = y.Yer = yer;
            int sira = 4000 - (int)Mathf.Min(uzak * 40f, 4000f);   // yakındaki üstte
            if (sira != y.Sira) y.ZIndex = y.Sira = sira;
            Goster(y, true);
        }
        if (_an < _seyrekAn) return;
        _seyrekAn = _an + SeyrekAralik;
        Seyrelt(k);
    }

    /// Ekrandaki adları önce öncelikli, sonra yakından uzağa dizer; önceki adların örttüğü ad gizlenir.
    void Seyrelt(float k)
    {
        _adlar.Clear();
        _kutular.Clear();
        foreach (var y in _hepsi)
            if (y.AdBoyu == null) continue;
            else if (y.Aday) _adlar.Add(y);
            else y.Ortulu = false;
        _adlar.Sort((a, b) => a.Oncelikli != b.Oncelikli ? (a.Oncelikli ? -1 : 1) : a.Uzak.CompareTo(b.Uzak));
        foreach (var y in _adlar)
        {
            var boy = y.AdBoyu() * k;
            var kutu = new Rect2(y.Nokta - boy * 0.5f, boy);
            float ortulen = 0;
            if (!y.Oncelikli)
                foreach (var o in _kutular) ortulen = Mathf.Max(ortulen, kutu.Intersection(o).Area);
            y.Ortulu = ortulen > kutu.Area * (y.Ortulu ? SeyrekAc : SeyrekGizle);
            if (!y.Ortulu) _kutular.Add(kutu);
        }
    }

    static void Kapat(EkranYazisi y)
    {
        y.Alfa = -1f;     // yeniden belirince solmadan açılır
        Goster(y, false);
    }

    static void Goster(EkranYazisi y, bool gorunsun)
    {
        if (y.Gorunen != gorunsun) y.Visible = y.Gorunen = gorunsun;
    }

    /// Yazının noktası kameradan görünüyor mu (arazi ve büyük süsler; ağaç ve karakterler sayılmaz).
    static bool Acik(Vector3 nokta, Vector3 kamera)
    {
        for (int i = 1; i < 8; i++)
        {
            var q = nokta.Lerp(kamera, i / 8f);
            if (WorldBuilder.GroundHeight(q.X, q.Z) > q.Y + 0.1f) return false;
        }
        return KameraEngel.Gorunur(nokta, kamera);
    }

    /// Fotoğraf modu kareyi kendi görüntüsünde yeniden çizer: ekrandaki yazılar oraya aynı yerde, oranla büyütülüp kopyalanır.
    public static void Kopyala(SubViewport hedef)
    {
        if (_ben == null || !IsInstanceValid(_ben)) return;
        float oran = hedef.Size.Y / _ben.GetViewport().GetVisibleRect().Size.Y;
        foreach (var y in _ben._hepsi)
            if (y.Visible)
                hedef.AddChild(new EkranYazisi
                {
                    Boya = y.Boya, K = y.K * oran, Position = y.Position * oran, ZIndex = y.ZIndex, Modulate = y.Modulate,
                    SelfModulate = y.SelfModulate, TextureFilter = y.TextureFilter,
                });
    }
}
