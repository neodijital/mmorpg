using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

/// Kalabalık dövüşte canavarlar iç içe girmesin: sunucu her canavarı hedefine düz çizgide yürütür, aynı yönden gelenler
/// aynı noktada durur. Burada yalnız GÖRÜNEN yerleri aralanır (en çok EnCok metre); sunucudaki yer ve denge değişmez.
/// Dövüşen canavar hedefinin ÇEVRESİNDE kayar, uzaklığı aynı kalır: menzil hesapları (PlayerCombat) sunucuyla uyuşur.
/// Hesap saniyede 10 kez yapılır, kayma RemoteEntity'de yumuşatılır.
public static class YaratikYeri
{
    const float EnCok = 2.4f;      // bir canavarın en çok kayacağı yol (m)
    const float Uzak = 45f;        // bundan uzaktaki canavar için hesaplanmaz
    const float Pay = 0.22f;       // gövde yarıçapına eklenen boşluk (kol, silah, kuyruk)
    const float DovusUzagi = 5f;   // oyuncuya bu kadar yakın canavar onun çevresinde kayar
    const int Sinir = 48;          // en çok bu kadar canavar (kalabalık etkinliklerde kareyi yormasın)

    struct Kayit
    {
        public RemoteEntity E;
        public Vector2 Yer, Kayma;     // sunucudaki yer, hesaplanan kayma
        public Vector2 Hedef;          // çevresinde döndüğü oyuncu
        public float Uzaklik, R;       // hedefe uzaklık (0 = dövüşmüyor), yarıçap
        public bool Olu;
    }

    static readonly List<Kayit> _liste = new();
    static readonly List<Vector2> _oyuncular = new();
    static double _sayac;

    static Vector2 Duz(Vector3 v) => new(v.X, v.Z);

    public static void Guncelle(double delta, IEnumerable<RemoteEntity> varliklar)
    {
        _sayac += delta;
        if (_sayac < 0.1) return;
        _sayac = 0;
        if (LocalPlayer.Instance is not { } ben || !GodotObject.IsInstanceValid(ben)) return;
        var m = Duz(ben.GlobalPosition);
        _liste.Clear();
        _oyuncular.Clear();
        _oyuncular.Add(m);
        foreach (var e in varliklar)
        {
            if (!GodotObject.IsInstanceValid(e)) continue;
            if (e.Kind == EntityKind.Player && !e.Dead) _oyuncular.Add(Duz(e.SunucuYeri));
            if (e.Kind != EntityKind.Monster) continue;
            var y = Duz(e.SunucuYeri);
            if (y.DistanceSquaredTo(m) > Uzak * Uzak || _liste.Count >= Sinir) { if (!e.Dead) e.KaymaHedefi(Vector2.Zero, 0f); continue; }
            _liste.Add(new Kayit { E = e, Yer = y, Kayma = e.Dead ? e.Kayma : e.KaymaIstenen * 0.94f, R = e.Radius + Pay, Olu = e.Dead });
        }
        for (int i = 0; i < _liste.Count; i++)
        {
            var k = _liste[i];
            float en = DovusUzagi;
            foreach (var o in _oyuncular)
            {
                float d = o.DistanceTo(k.Yer);
                if (d < en && d > 0.3f) { en = d; k.Hedef = o; k.Uzaklik = d; }
            }
            _liste[i] = k;
        }
        for (int tur = 0; tur < 3; tur++) Arala();
        foreach (var k in _liste)
        {
            if (k.Olu) continue;   // ceset yerinden oynamaz
            float aci = 0f;
            if (k.Uzaklik > 0)     // hedefe bakmaya devam etsin
            {
                Vector2 a = k.Hedef - k.Yer, b = k.Hedef - k.Yer - k.Kayma;
                aci = -a.AngleTo(b);   // xz düzleminde açı artışı, yaw'ın tersi
            }
            k.E.KaymaHedefi(k.Kayma, aci);
        }
    }

    static void Arala()
    {
        for (int i = 0; i < _liste.Count; i++)
            for (int j = i + 1; j < _liste.Count; j++)
            {
                var a = _liste[i];
                var b = _liste[j];
                if (a.Olu || b.Olu) continue;
                Vector2 fark = a.Yer + a.Kayma - b.Yer - b.Kayma;
                float gerek = a.R + b.R, d = fark.Length();
                if (d >= gerek) continue;
                float acik = gerek - d, agirA = a.R * a.R, agirB = b.R * b.R;
                float payA = agirB / (agirA + agirB);   // küçük olan daha çok çekilir
                // Tam üst üsteyse yön kimliğe göre: iki ekranda ve her karede aynı kalsın.
                Vector2 yon = d > 0.05f ? fark / d : Vector2.Right.Rotated((a.E.EntityId * 2.4f + b.E.EntityId) % Mathf.Tau);
                a.Kayma += Yonel(a, yon) * acik * payA;
                b.Kayma += Yonel(b, -yon) * acik * (1f - payA);
                a.Kayma = Sinirla(a);
                b.Kayma = Sinirla(b);
                _liste[i] = a;
                _liste[j] = b;
            }
    }

    /// Dövüşen canavarda itme yönü hedefin çevresine çevrilir (yan yön); arka arkaya duranlar da yana açılır.
    static Vector2 Yonel(in Kayit k, Vector2 yon)
    {
        if (k.Uzaklik <= 0) return yon;
        Vector2 r = k.Yer + k.Kayma - k.Hedef;
        if (r.LengthSquared() < 0.01f) return yon;
        Vector2 yan = r.Normalized().Orthogonal();
        float t = yan.Dot(yon);
        if (Mathf.Abs(t) < 0.15f) t = yan.Dot(k.Kayma) is var es && Mathf.Abs(es) > 0.05f ? Mathf.Sign(es) : (k.E.EntityId % 2 == 0 ? 1f : -1f);
        return yan * Mathf.Sign(t);
    }

    static Vector2 Sinirla(in Kayit k)
    {
        Vector2 kayma = k.Kayma;
        if (k.Uzaklik > 0)
        {
            Vector2 r = k.Yer + kayma - k.Hedef;
            if (r.LengthSquared() > 0.01f) kayma = k.Hedef + r.Normalized() * k.Uzaklik - k.Yer;
        }
        return kayma.LimitLength(EnCok);
    }
}
