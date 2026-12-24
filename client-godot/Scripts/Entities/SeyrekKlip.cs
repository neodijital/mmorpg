// Uzaktaki karakter ve yaratığın klibi her karede değil, saniyede 28 ya da 18 kez ilerler. Klip ilerlemeyen karede
// kemik hesabı, iskelet düzelticileri (AyakZemin, UstGovde, OmuzAc) ve ekran kartındaki deri hesabı da yapılmaz; kalabalık
// şehirde işlemcinin en büyük payı buydu. Konum ve dönüş yine her karede akar (RemoteEntity).
//   - Yakındakiler, seçili hedef ve kendi karakterimiz her karede oynar.
//   - Ekran 28 FPS'in altındaysa orta uzaklıkta hiçbir kare atlanmaz: aralık kare sayısı değil süredir.
//   - Kalabalıkta (ekranda Kalabalik'tan çok) sınırlar yaklaşır.
// Kapatmak (karşılaştırma için): "-- --her-kare-klip".

using System.Collections.Generic;
using Godot;

public static class SeyrekKlip
{
    const float Orta = 18f, Uzak = 32f;             // kameradan uzaklık (m): bundan ötesi seyrek / çok seyrek
    const float OrtaKalabalik = 11f, UzakKalabalik = 22f;
    const int Kalabalik = 20;
    const double OrtaAralik = 1 / 28.0, UzakAralik = 1 / 18.0;   // sn
    const double BakAralik = 0.25;                  // uzaklığa yeniden bakma (sn)

    sealed class Kayit
    {
        public AnimationPlayer Klip;
        public Node3D Sahip;            // görünüş düğümü (CharacterView, MonsterView, NpcView)
        public RemoteEntity Varlik;
        public Skeleton3D Iskelet;      // düzelticisi olan iskelet; yoksa null
        public bool Baglandi;
        public double Aralik, Birikim, Bak;
    }

    static readonly List<Kayit> _hepsi = new();
    static int _ekranda, _sayilan;
    static readonly bool _kapali = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--her-kare-klip") >= 0;

    /// Şu an seyrek oynayan klip sayısı (ölçüm için).
    public static int Seyrek { get; private set; }

    /// Görünüş klibini kurunca çağırır. Dünyadaki bir varlığa ait olmayanlar (vitrin, kendi karakterimiz) kendiliğinden elenir.
    public static void Ekle(AnimationPlayer klip, Node3D sahip)
    {
        if (klip == null || _kapali) return;
        foreach (var k in _hepsi) if (k.Klip == klip) return;
        _hepsi.Add(new Kayit { Klip = klip, Sahip = sahip, Bak = _hepsi.Count % 8 * (BakAralik / 8) });
    }

    /// Kare başına bir kez (WorldView).
    public static void Guncelle(double delta, Camera3D kamera)
    {
        if (_hepsi.Count == 0 || kamera == null) return;
        var goz = kamera.GlobalPosition;
        _sayilan = _ekranda;
        _ekranda = 0;
        int seyrek = 0;
        for (int i = _hepsi.Count - 1; i >= 0; i--)
        {
            var k = _hepsi[i];
            if (!GodotObject.IsInstanceValid(k.Klip) || !GodotObject.IsInstanceValid(k.Sahip) || (!k.Baglandi && !Bagla(k)))
            {
                _hepsi[i] = _hepsi[^1];
                _hepsi.RemoveAt(_hepsi.Count - 1);
                continue;
            }
            if (!k.Baglandi) continue;                                   // henüz sahnede değil
            if (!k.Varlik.Ekranda) { k.Birikim = 0; k.Bak = 0; continue; }   // ekran dışında klip zaten durur
            _ekranda++;
            k.Bak -= delta;
            if (k.Bak <= 0)
            {
                k.Bak = BakAralik;
                float u = goz.DistanceSquaredTo(k.Varlik.GlobalPosition);
                bool cok = _sayilan > Kalabalik;
                float orta = cok ? OrtaKalabalik : Orta, uzak = cok ? UzakKalabalik : Uzak;
                AralikKoy(k, k.Varlik.Selected || u < orta * orta ? 0 : u < uzak * uzak ? OrtaAralik : UzakAralik);
            }
            if (k.Aralik <= 0) continue;
            seyrek++;
            k.Birikim += delta;
            if (k.Birikim < k.Aralik - delta * 0.5) continue;            // en yakın karede ilerlesin
            k.Klip.Advance(k.Birikim);
            if (k.Iskelet != null && GodotObject.IsInstanceValid(k.Iskelet)) k.Iskelet.Advance(k.Birikim);
            k.Birikim = 0;
        }
        Seyrek = seyrek;
    }

    /// Sahibin dünyadaki varlığını bulur; false: varlığa ait değil, listeden çıkar.
    static bool Bagla(Kayit k)
    {
        if (!k.Sahip.IsInsideTree()) return true;
        if (k.Sahip.GetParent() is not RemoteEntity v) return false;
        k.Varlik = v;
        k.Baglandi = true;
        k.Iskelet = Iskelet(k.Sahip);
        return true;
    }

    static Skeleton3D Iskelet(Node n)
    {
        if (n is Skeleton3D s)
            foreach (var c in s.GetChildren())
                if (c is SkeletonModifier3D) return s;
        foreach (var c in n.GetChildren())
            if (Iskelet(c) is { } b) return b;
        return null;
    }

    static void AralikKoy(Kayit k, double aralik)
    {
        if (k.Aralik == aralik) return;
        bool once = k.Aralik > 0, sonra = aralik > 0;
        k.Aralik = aralik;
        if (once == sonra) return;
        k.Birikim = 0;
        k.Klip.CallbackModeProcess = sonra ? AnimationMixer.AnimationCallbackModeProcess.Manual : AnimationMixer.AnimationCallbackModeProcess.Idle;
        if (k.Iskelet != null && GodotObject.IsInstanceValid(k.Iskelet))
            k.Iskelet.ModifierCallbackModeProcess = sonra ? Skeleton3D.ModifierCallbackModeProcessEnum.Manual : Skeleton3D.ModifierCallbackModeProcessEnum.Idle;
    }
}
