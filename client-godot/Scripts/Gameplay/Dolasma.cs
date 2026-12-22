// Dokunulan hedefe (NPC, sandık, canavar) yürürken önünde bina, sur ya da kaya varsa çevresinden dolaşma.
// Önü açıksa düz yürünür; kapalıysa yol arka planda hesaplanır (World/YolBul.cs) ve onun noktaları izlenir.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

public class Dolasma
{
    const double BakmaAraligi = 0.25;   // önü açık mı: saniyede 4 kez bakılır
    const float HedefKaydi = 3f;        // hedef bu kadar yer değiştirdiyse yol yeniden hesaplanır (m)

    readonly List<Vector2> _yol = new();
    Node3D _hedef;
    Vector2 _hedefYeri;
    double _bak;
    bool _acik = true, _hesaplaniyor;
    int _istek;

    /// Şu an dolaşarak mı yürünüyor (testler için).
    public bool Dolasiyor => !_acik && _yol.Count > 0;

    public void Birak()
    {
        _hedef = null;
        _yol.Clear();
        _hesaplaniyor = false;
        _acik = true;
        _istek++;
    }

    /// Hedefe giderken şimdi yürünecek nokta; yol hesaplanırken null (bir an bekle).
    public Vector2? Nokta(Vector2 ben, Node3D hedef, float dur, double dt)
    {
        var h = new Vector2(hedef.GlobalPosition.X, hedef.GlobalPosition.Z);
        if (hedef != _hedef) { Birak(); _hedef = hedef; _bak = 0; }
        _bak -= dt;
        if (_bak <= 0)
        {
            _bak = BakmaAraligi;
            var t = Terrain.At(ben.X, ben.Y);
            // Hedefin kendisi kapalı bir karede durabilir (tezgâh, bina önü): duracağımız yere kadar bakılır.
            float uzak = ben.DistanceTo(h);
            var son = uzak <= dur ? ben : ben + (h - ben) * ((uzak - dur) / uzak);
            _acik = t == null || !t.Ready || YolBul.Serbest(t, ben, son);
            if (_acik) _yol.Clear();
            else if (!_hesaplaniyor && (_yol.Count == 0 || h.DistanceTo(_hedefYeri) > HedefKaydi)) Hesapla(t, ben, h);
        }
        if (_acik) return h;
        while (_yol.Count > 1 && ben.DistanceTo(_yol[0]) < 0.8f) _yol.RemoveAt(0);
        // Yolun sonu (kapalı hedefin en yakını) bitti: kalanı düz dene.
        if (_yol.Count == 1 && ben.DistanceTo(_yol[0]) < 0.5f) return h;
        if (_yol.Count > 0) return _yol[0];
        return _hesaplaniyor ? null : h;
    }

    async void Hesapla(TerrainMap t, Vector2 ben, Vector2 h)
    {
        int istek = ++_istek;
        _hesaplaniyor = true;
        _hedefYeri = h;
        List<Vector2> yol = null;
        try { yol = await Task.Run(() => YolBul.Bul(t, ben, h)); }
        catch (Exception e) { GD.PushWarning("[Yol] " + e); }
        if (istek != _istek) return;
        _hesaplaniyor = false;
        _yol.Clear();
        if (yol != null) _yol.AddRange(yol);
    }
}
